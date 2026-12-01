using System;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Runs the <see cref="WavePlan"/>: spawn a wave, wait for it to be cleared (summons and splits included), then the
    /// break: in a story run (<see cref="HoldBetweenWaves"/>) the next wave waits for <see cref="Continue"/> (the
    /// between-waves screen calls it), which plays a short get-ready beat (<see cref="GetReadySeconds"/>: the spawn
    /// spots are telegraphed, nothing can hurt you yet) before the wave appears; otherwise (test mode) it starts after
    /// <see cref="BreakSeconds"/>. Clearing the last wave raises <see cref="AllCleared"/>.
    /// <para>The story run's last wave is the boss (<see cref="IsBossWave"/>, <see cref="WavePlan.BossWave"/>): Σ "THE SUM"
    /// spawns instead of a <see cref="WavePlan"/> wave (its intro is its get-ready beat), and deleting it holds the win for
    /// <see cref="BossOutroSeconds"/> (real time) while its death plays.</para>
    /// <para><see cref="Endless"/>: the waves never run out (<see cref="EndlessRules"/>: waves 1-10 as in the story, then
    /// generated, some themed); Σ returns every 10th wave at <see cref="EndlessRules.BossScaling"/>, and deleting it holds
    /// the break (not a win) for its death before the draft. <see cref="ContinueAsEndless"/> carries a won story run on.</para>
    /// </summary>
    public sealed class WaveDirector : MonoBehaviour
    {
        [SerializeField] private EnemySpawner spawner;
        [SerializeField, Min(0f)] private float breakSeconds = 2.5f;
        [Tooltip("After the between-waves screen: seconds of telegraphed spawn spots before the wave appears.")]
        [SerializeField, Min(0f)] private float getReadySeconds = 1f;

        private System.Random _rng = new System.Random(1);
        // Affixes roll from their own stream, so a seed's wave digits are the same with or without them.
        private System.Random _affixRng = new System.Random(2);
        private float _nextWaveAt = float.MaxValue;
        private EnemySpawner.WaveLayout _incoming;
        private bool _bossIncoming;
        private float _outroLeft = -1f;
        private bool _outroWins;
        private int _themeSeed;

        public bool IsRunning { get; private set; }
        /// <summary>1-based number of the wave in play (or about to start).</summary>
        public int CurrentWave { get; private set; }
        /// <summary>Waves in this run: 9 of numbers, then the boss on 10 (endless: no end).</summary>
        public int TotalWaves => Endless ? int.MaxValue : WavePlan.StoryWaves;
        /// <summary>Endless mode: waves keep coming (set before <see cref="Begin"/>).</summary>
        public bool Endless { get; set; }
        /// <summary>This endless run carried on from a story win (Σ died on wave 10; it carries on at wave 11).</summary>
        public bool ContinuedFromStory { get; private set; }
        public bool InBreak => IsRunning && (_nextWaveAt < float.MaxValue || AwaitingContinue || InOutro);
        /// <summary>The boss is down and its death is playing; the win comes after (real seconds, see <see cref="BossOutroSeconds"/>).</summary>
        public bool InOutro => _outroLeft >= 0f;
        /// <summary>Real seconds between deleting the boss and the win (its death sequence).</summary>
        public float BossOutroSeconds { get; set; } = SigmaRules.OutroSeconds;
        /// <summary>Seconds of calm between the draft and the boss's intro (longer when a combo's moment is playing).</summary>
        public float BossGetReadySeconds { get; set; } = 0.6f;
        /// <summary>How strong the story's Σ is (endless brings it back stronger: <see cref="BossScalingFor"/>).</summary>
        public SigmaScaling BossScaling { get; set; } = SigmaScaling.Story;
        /// <summary>Σ on wave <paramref name="number"/>: the story's, or the endless return for that wave.</summary>
        public SigmaScaling BossScalingFor(int number) =>
            DifficultyRules.Apply(Endless ? EndlessRules.BossScaling(number) : BossScaling, Difficulty, number);
        /// <summary>Milestone 16: the run's difficulty (its waves are built at it: <see cref="DifficultyRules.Apply(in Wave, Difficulty, int)"/>).</summary>
        public Difficulty Difficulty { get; set; } = Difficulty.Flat;
        /// <summary>Wave <paramref name="number"/> is the boss (the story's wave 10; endless: every 10th).</summary>
        public bool IsBossWave(int number) => Endless ? EndlessRules.IsBossWave(number) : number == WavePlan.BossWave;
        /// <summary>Endless: the twist of wave <paramref name="number"/> (None for the story, boss waves and most others).</summary>
        public WaveTheme ThemeOf(int number) => Endless && !IsBossWave(number) ? EndlessRules.ThemeFor(number, _themeSeed) : WaveTheme.None;
        /// <summary>The wave in play's theme.</summary>
        public WaveTheme CurrentTheme => ThemeOf(CurrentWave);

        /// <summary>The HUD's wave line: "WAVE 3/10", "WAVE 10/10  ·  BOSS", "WAVE 12  ·  ENDLESS  ·  SWARM", "WAVE 20  ·  ENDLESS  ·  BOSS".</summary>
        public string WaveLabel(int number)
        {
            if (number <= 0) return "";
            // HARD says so on the HUD's wave line (the regular mode says nothing).
            return Difficulty != Difficulty.Hard ? PlainLabel(number) : $"{PlainLabel(number)}  \u00b7  {DifficultyRules.Label(Difficulty)}";
        }

        private string PlainLabel(int number)
        {
            if (!Endless) return IsBossWave(number) ? $"WAVE {number}/{TotalWaves}  \u00b7  BOSS" : $"WAVE {number}/{TotalWaves}";
            if (IsBossWave(number)) return $"WAVE {number}  \u00b7  ENDLESS  \u00b7  BOSS";
            WaveTheme t = ThemeOf(number);
            return t != WaveTheme.None ? $"WAVE {number}  \u00b7  ENDLESS  \u00b7  {EndlessRules.ThemeTag(t)}" : $"WAVE {number}  \u00b7  ENDLESS";
        }

        /// <summary>The theme rotation's seed for a run seed (tests and tools can predict a run's themed waves).</summary>
        public static int ThemeSeedFor(int runSeed) => (runSeed ^ 0x3C6EF372) & 0x7FFFFFFF;

        /// <summary>The wave the director would spawn as <paramref name="number"/> (story plan, or endless).</summary>
        private Wave Build(int number) => DifficultyRules.Apply(Endless
            ? EndlessRules.Build(number, _rng, _affixRng, _themeSeed)
            : WavePlan.Build(number - 1, _rng, _affixRng), Difficulty, _themeSeed);

        // Milestone 13: the next wave is built once, when the between-waves screens open (PreviewNext), and that same wave
        // spawns: the START WAVE preview always matches. The random streams are drawn in the same order as before.
        private Wave _prepared;
        private int _preparedFor = -1;

        private Wave Prepared(int number)
        {
            if (_preparedFor != number)
            {
                _prepared = Build(number);
                _preparedFor = number;
            }
            return _prepared;
        }

        private Wave TakeWave(int number)
        {
            Wave w = Prepared(number);
            _preparedFor = -1;
            // Milestone 19: a wave in pushes spawns its first now; the rest wait (UpdatePushes).
            _pushes.Clear();
            _pushIncoming = null;
            _pushLast = Time.time;
            PushesThisWave = PushesEnabled ? w.Pushes : 1;
            PushesSpawned = 1;
            if (w.Pushes <= 1 || !PushesEnabled) return w;
            for (int p = 1; p < w.Pushes; p++)
            {
                Wave part = WavePlan.PushPart(w, p);
                if (part.Digits.Count > 0) _pushes.Add(part);
            }
            return WavePlan.PushPart(w, 0);
        }

        // ---------- Milestone 21: THE SUBTOTAL, the mini-Σ at the end of wave 5 (endless: 15, 25 …) ----------

        /// <summary>The subtotal comes at the end of its waves (tests that want wave 5 to end with its numbers switch it off).</summary>
        public bool MiniBossEnabled { get; set; } = true;
        /// <summary>Its arrival beat: the wave's last number is gone, a banner goes up and its spot is telegraphed this long.</summary>
        public float MiniBossArrivalSeconds { get; set; } = 1.4f;
        /// <summary>Real seconds between deleting it and the break (its death plays).</summary>
        public float MiniBossOutroSeconds { get; set; } = SigmaProfile.Subtotal.OutroSeconds;
        /// <summary>Wave <paramref name="number"/> ends with the subtotal (story 5; endless 5, 15, 25 …; never a Σ wave).</summary>
        public bool IsMiniBossWave(int number) => MiniBossEnabled && !IsBossWave(number) && SigmaProfile.IsMiniWave(number, Endless);
        /// <summary>How strong the subtotal on wave <paramref name="number"/> is (its level, then the difficulty, as Σ's).</summary>
        public SigmaScaling MiniBossScalingFor(int number) => DifficultyRules.Apply(SigmaProfile.MiniScaling(number), Difficulty, number);
        /// <summary>Its arrival beat is on (the wave's numbers are gone; it lands when it ends).</summary>
        public bool MiniBossIncoming => _miniAt < float.MaxValue;
        /// <summary>The subtotal came on the wave in play (it's on the field, or deleted and its death playing).</summary>
        public bool MiniBossNow => _miniSpawned;
        /// <summary>Where it lands (its arrival beat telegraphs the spot).</summary>
        public Vector2 MiniBossSpot { get; private set; }
        /// <summary>Its arrival beat began (the wave); <see cref="MiniBossStarted"/> follows when it lands.</summary>
        public event Action<int> MiniBossArriving;
        public event Action<int> MiniBossStarted;

        private float _miniAt = float.MaxValue;
        private bool _miniSpawned;

        private void ResetMiniBoss()
        {
            _miniAt = float.MaxValue;
            _miniSpawned = false;
        }

        /// <summary>The wave's last number is gone: the banner, its spot telegraphed, then it lands (<see cref="UpdateMiniBoss"/>).</summary>
        private void BeginMiniBoss()
        {
            _miniAt = Time.time + MiniBossArrivalSeconds;
            Vector2 you = spawner.Player != null ? (Vector2)spawner.Player.transform.position : spawner.Bounds.center;
            MiniBossSpot = SigmaRules.SpawnPoint(spawner.Bounds, you, SigmaRules.SpawnDistance * 0.8f);
            spawner.TelegraphBoss(MiniBossSpot, MiniBossArrivalSeconds, Palette.Subtotal);
            AudioService.Play(SfxId.AffixAlert, 0.9f, 0f);
            MiniBossArriving?.Invoke(CurrentWave);
        }

        /// <summary>Tests / screenshots: skip the rest of the arrival beat (false if none is on).</summary>
        public bool MiniBossNowPlease()
        {
            if (!MiniBossIncoming) return false;
            _miniAt = Time.time;
            return true;
        }

        private void UpdateMiniBoss()
        {
            if (!IsRunning || !MiniBossIncoming || Time.time < _miniAt) return;
            _miniAt = float.MaxValue;
            _miniSpawned = true;
            spawner.SpawnBoss(MiniBossScalingFor(CurrentWave), MiniBossSpot, SigmaProfile.Subtotal);
            MiniBossStarted?.Invoke(CurrentWave);
        }

        // ---------- Milestone 19: waves in pushes ----------

        private readonly System.Collections.Generic.List<Wave> _pushes = new System.Collections.Generic.List<Wave>();
        private EnemySpawner.WaveLayout _pushIncoming;
        private float _pushLast, _pushSpawnAt;

        /// <summary>Waves come in their pushes (tests that want a whole wave at once switch it off; play and soaks keep it on).</summary>
        public bool PushesEnabled { get; set; } = true;
        /// <summary>How many pushes the wave in play comes in, and how many have spawned (or are being telegraphed).</summary>
        public int PushesThisWave { get; private set; } = 1;
        public int PushesSpawned { get; private set; } = 1;
        /// <summary>A push is being telegraphed at its spots right now.</summary>
        public bool PushIncoming => _pushIncoming != null;
        /// <summary>Numbers of this wave still to come in later pushes (the HUD's LEFT counts them).</summary>
        public int PendingPushNumbers
        {
            get
            {
                int n = _pushIncoming != null ? _pushIncoming.Wave.Digits.Count : 0;
                foreach (Wave w in _pushes) n += w.Digits.Count;
                return n;
            }
        }
        /// <summary>A later push of the wave in play spawned (its number, 2 or 3).</summary>
        public event Action<int> PushStarted;

        /// <summary>Tests / screenshots: telegraph the next push now (false if none is waiting).</summary>
        public bool PushNow()
        {
            if (_pushes.Count == 0 || _pushIncoming != null) return false;
            BeginPush();
            return true;
        }

        private void ClearPushes()
        {
            _pushes.Clear();
            _pushIncoming = null;
            PushesThisWave = PushesSpawned = 1;
        }

        private void BeginPush()
        {
            Wave next = _pushes[0];
            _pushes.RemoveAt(0);
            PushesSpawned++;
            _pushIncoming = spawner.PlanWave(next);
            spawner.Telegraph(_pushIncoming, WavePlan.PushTelegraph);
            _pushSpawnAt = Time.time + WavePlan.PushTelegraph;
            AudioService.Play(SfxId.Summon, 0.7f, 0f);
        }

        private void UpdatePushes()
        {
            if (!IsRunning || InBreak || Incoming || BossWaveNow) return;
            if (_pushIncoming != null)
            {
                if (Time.time < _pushSpawnAt) return;
                EnemySpawner.WaveLayout layout = _pushIncoming;
                _pushIncoming = null;
                _pushLast = Time.time;
                spawner.SpawnLayout(layout, popIn: true, more: true);
                AudioService.Play(SfxId.Summon, 1f, 0f);
                Feel.FeelService.Shake(0.25f);
                PushStarted?.Invoke(PushesSpawned);
                return;
            }
            if (_pushes.Count == 0) return;
            int total = Mathf.Max(1, spawner.WaveTotal);
            if (spawner.WaveLeft <= WavePlan.PushAfter * total || Time.time - _pushLast >= WavePlan.PushAfterSeconds) BeginPush();
        }

        /// <summary>
        /// What the next wave (<see cref="CurrentWave"/> + 1) will be: built now and kept, so the wave that spawns is this
        /// one. Σ on a boss wave. Null when no run is going.
        /// </summary>
        public WavePreview PreviewNext()
        {
            if (!IsRunning) return null;
            int next = CurrentWave + 1;
            if (IsBossWave(next)) return WavePreview.ForBoss(next, Endless ? EndlessRules.BossLevel(next) : 0, Endless);
            WavePreview p = WavePreview.Of(Prepared(next), Endless);
            // Milestone 21: START WAVE hints at the subtotal ("+ A MINI BOSS").
            if (IsMiniBossWave(next)) p.WithMiniBoss(SigmaProfile.MiniLevel(next), SigmaProfile.Subtotal.Reward(SigmaProfile.MiniLevel(next)));
            return p;
        }
        /// <summary>The wave in play is the boss.</summary>
        public bool BossWaveNow => IsBossWave(CurrentWave);
        public float BreakSeconds { get => breakSeconds; set => breakSeconds = value; }
        /// <summary>Story runs: after a cleared wave, wait for <see cref="Continue"/> instead of a timer.</summary>
        public bool HoldBetweenWaves { get; set; }
        /// <summary>A wave was cleared and the next one is waiting for <see cref="Continue"/>.</summary>
        public bool AwaitingContinue { get; private set; }
        public bool IsLastWave => CurrentWave >= TotalWaves;
        public float GetReadySeconds { get => getReadySeconds; set => getReadySeconds = Mathf.Max(0f, value); }
        /// <summary>The get-ready beat: <see cref="CurrentWave"/> is about to appear at its telegraphed spots (or the boss).</summary>
        public bool Incoming => _incoming != null || _bossIncoming;

        /// <summary>A wave's get-ready beat began (number); <see cref="WaveStarted"/> follows when it spawns.</summary>
        public event Action<int> WaveIncoming;
        public event Action<int> WaveStarted;
        public event Action<int> WaveCleared;
        public event Action AllCleared;

        private void OnEnable() => spawner.AllDefeated += OnAllDefeated;
        private void OnDisable() => spawner.AllDefeated -= OnAllDefeated;

        public void Begin(int seed, int startWave = 1)
        {
            _rng = new System.Random(seed);
            _affixRng = new System.Random(seed ^ 0x6A09E667);
            _themeSeed = ThemeSeedFor(seed);
            _preparedFor = -1;
            ClearPushes();
            ResetMiniBoss();
            IsRunning = true;
            ContinuedFromStory = false;
            _outroLeft = -1f;
            StartWave(Mathf.Clamp(startWave, 1, TotalWaves));
        }

        /// <summary>
        /// Milestone 17: like <see cref="Begin"/>, but the first wave waits for <see cref="Continue"/> as if a wave before it had
        /// just been cleared: the run opens on the START WAVE screen with <paramref name="startWave"/> previewed
        /// (<see cref="PreviewNext"/>), and Continue plays its get-ready beat (or Σ's calm) and spawns it.
        /// </summary>
        public void BeginHeld(int seed, int startWave = 1)
        {
            _rng = new System.Random(seed);
            _affixRng = new System.Random(seed ^ 0x6A09E667);
            _themeSeed = ThemeSeedFor(seed);
            _preparedFor = -1;
            ClearPushes();
            ResetMiniBoss();
            IsRunning = true;
            ContinuedFromStory = false;
            _outroLeft = -1f;
            _nextWaveAt = float.MaxValue;
            _incoming = null;
            _bossIncoming = false;
            CurrentWave = Mathf.Clamp(startWave, 1, TotalWaves) - 1;
            AwaitingContinue = true;
        }

        public void Stop()
        {
            _preparedFor = -1;
            ClearPushes();
            ResetMiniBoss();
            IsRunning = false;
            AwaitingContinue = false;
            _incoming = null;
            _bossIncoming = false;
            _outroLeft = -1f;
            _nextWaveAt = float.MaxValue;
        }

        /// <summary>
        /// A won story run carries on in endless mode (keeping its build): the director becomes endless, waiting for
        /// <see cref="Continue"/> after wave 10 like after any cleared wave. Returns false unless the story was finished.
        /// </summary>
        public bool ContinueAsEndless()
        {
            if (IsRunning || Endless || CurrentWave < WavePlan.StoryWaves) return false;
            Endless = true;
            _preparedFor = -1; // built as a story wave before: endless builds differ
            ContinuedFromStory = true;
            IsRunning = true;
            _outroLeft = -1f;
            _nextWaveAt = float.MaxValue;
            AwaitingContinue = true;
            return true;
        }

        /// <summary>
        /// End of the between-waves screen: the next wave's spots are telegraphed for <see cref="GetReadySeconds"/>,
        /// then it spawns (at once if that is 0). Returns false if nothing is waiting.
        /// </summary>
        public bool Continue()
        {
            if (!IsRunning || !AwaitingContinue) return false;
            AwaitingContinue = false;
            ResetMiniBoss();
            int next = CurrentWave + 1;
            if (IsBossWave(next))
            {
                // Σ's intro is its own get-ready beat: a short calm (longer while a combo's moment plays), then it comes.
                CurrentWave = next;
                _bossIncoming = true;
                _nextWaveAt = Time.time + BossGetReadySeconds;
                WaveIncoming?.Invoke(next);
                return true;
            }
            if (getReadySeconds <= 0f)
            {
                StartWave(next);
                return true;
            }
            CurrentWave = next;
            _incoming = spawner.PlanWave(TakeWave(next));
            spawner.Telegraph(_incoming, getReadySeconds);
            _nextWaveAt = Time.time + getReadySeconds;
            AudioService.Play(SfxId.Summon, 0.6f, 0f);
            WaveIncoming?.Invoke(next);
            return true;
        }

        private void Update()
        {
            UpdatePushes();
            UpdateMiniBoss();
            if (InOutro)
            {
                // Real seconds while the game runs (the death plays in slow motion; a pause holds it).
                if (Time.timeScale > 0f) _outroLeft -= Mathf.Min(GameClock.UnscaledDeltaTime, 0.1f);
                if (_outroLeft < 0f)
                {
                    _outroLeft = -1f;
                    if (_outroWins) Finish();
                    else EnterBreak();
                }
                return;
            }
            if (!IsRunning || Time.time < _nextWaveAt) return;
            if (_bossIncoming)
            {
                _bossIncoming = false;
                StartWave(CurrentWave);
            }
            else if (_incoming != null) SpawnIncoming();
            else StartWave(CurrentWave + 1);
        }

        private void StartWave(int number)
        {
            _nextWaveAt = float.MaxValue;
            AwaitingContinue = false;
            if (number != CurrentWave) ResetMiniBoss();
            CurrentWave = number;
            spawner.BeginWaveCount();
            if (IsBossWave(number))
            {
                ClearPushes();
                spawner.SpawnBoss(BossScalingFor(number));
            }
            else
            {
                spawner.SpawnWave(TakeWave(number));
                AudioService.Play(SfxId.Summon, 1f, 0f);
            }
            WaveStarted?.Invoke(number);
        }

        private void SpawnIncoming()
        {
            EnemySpawner.WaveLayout layout = _incoming;
            _incoming = null;
            _nextWaveAt = float.MaxValue;
            spawner.BeginWaveCount();
            spawner.SpawnLayout(layout, popIn: true);
            AudioService.Play(SfxId.Summon, 1f, 0f);
            Feel.FeelService.Shake(0.3f);
            WaveStarted?.Invoke(CurrentWave);
        }

        private void OnAllDefeated()
        {
            if (!IsRunning || InBreak || MiniBossIncoming) return;
            // Milestone 19: more pushes to come: the field being clear brings the next one (UpdatePushes), not the break.
            if (!BossWaveNow && (_pushes.Count > 0 || _pushIncoming != null)) return;
            // Milestone 21: wave 5's last number is gone: the subtotal comes before the wave counts as cleared.
            if (!BossWaveNow && !_miniSpawned && IsMiniBossWave(CurrentWave))
            {
                BeginMiniBoss();
                return;
            }
            bool last = CurrentWave >= TotalWaves;
            // The boss: its death plays out first (real time), then the win (or, in endless, the break).
            if (BossWaveNow && BossOutroSeconds > 0f)
            {
                _outroWins = last;
                _outroLeft = BossOutroSeconds;
                return;
            }
            // The subtotal's death plays too, then the break (its draft and shop).
            if (_miniSpawned && MiniBossOutroSeconds > 0f)
            {
                _outroWins = last;
                _outroLeft = MiniBossOutroSeconds;
                return;
            }
            if (last)
            {
                Finish();
                return;
            }
            EnterBreak();
        }

        private void EnterBreak()
        {
            ClearPushes();
            // Enter the break before telling anyone, so listeners see InBreak / AwaitingContinue.
            if (HoldBetweenWaves) AwaitingContinue = true;
            else _nextWaveAt = Time.time + breakSeconds;
            WaveCleared?.Invoke(CurrentWave);
        }

        private void Finish()
        {
            _outroLeft = -1f;
            WaveCleared?.Invoke(CurrentWave);
            IsRunning = false;
            AllCleared?.Invoke();
        }
    }
}
