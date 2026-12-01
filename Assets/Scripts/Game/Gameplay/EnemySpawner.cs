using System;
using System.Collections.Generic;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Owns the arena rectangle and the live enemy list. Spawns waves away from the player, pays kill rewards into
    /// the run's <see cref="Wallet"/>, and lets abilities (summons, splits) add enemies at the current wave's strength.
    /// </summary>
    public sealed class EnemySpawner : MonoBehaviour
    {
        [SerializeField] private EnemyController enemyPrefab;
        [SerializeField] private Vector2 arenaSize = new Vector2(48f, 28f);
        [SerializeField, Min(0f)] private float safeRadius = 7f;
        [SerializeField, Min(0f)] private float spacing = 4f;
        [Tooltip("0 = different layout every run.")]
        [SerializeField] private int seed;

        private readonly List<EnemyController> _alive = new List<EnemyController>();
        private bool _spawnedAny;
        private System.Random _rng = new System.Random(1);

        public IReadOnlyList<EnemyController> Alive => _alive;
        public int AliveCount => _alive.Count;
        /// <summary>Every number spawned since the scene loaded (the end screen's "N deleted").</summary>
        public int TotalSpawned { get; private set; }
        /// <summary>
        /// Numbers this wave (the HUD's "LEFT 5/12"): spawned since <see cref="BeginWaveCount"/>, with a brood's eggs
        /// counted the moment it arrives (its hatchlings don't add to it later); summons and splits do add.
        /// </summary>
        public int WaveTotal { get; private set; }
        /// <summary>Numbers still to delete this wave: the living ones plus the eggs living broods will hatch.</summary>
        public int WaveLeft
        {
            get
            {
                int n = _alive.Count;
                foreach (EnemyController e in _alive)
                    if (e != null && e.AffixState != null && e.AffixState.EggsLeft > 0) n += e.AffixState.EggsLeft;
                return n;
            }
        }
        private bool _hatching;
        /// <summary>Strength of anything spawned now (set by the current wave; summons and splits inherit it).</summary>
        public float CurrentHpMultiplier { get; set; } = 1f;
        /// <summary>Milestone 16: the run's difficulty (Σ's summons take its HP; the waves bring theirs built in).</summary>
        public Difficulty Difficulty { get; set; } = Difficulty.Flat;
        public float CurrentPower { get; set; } = 1f;
        /// <summary>
        /// Milestone 19: the wave whose numbers spawn now (0 in a sandbox; Σ's summons count as wave <see cref="SigmaRules.SummonWave"/>):
        /// symbols grow stronger in later waves (<see cref="SymbolRules.LateLevel"/>).
        /// </summary>
        public int CurrentWave { get; set; }
        /// <summary>The digits the current wave started with (what a # is allowed to build).</summary>
        public IReadOnlyList<int> CurrentWaveDigits => _waveDigits;
        private readonly List<int> _waveDigits = new List<int>();
        /// <summary>Layout seed; 0 = random each run. Set before StartRun for reproducible layouts.</summary>
        public int Seed { get => seed; set => seed = value; }
        public Rect Bounds => new Rect((Vector2)transform.position - arenaSize / 2f, arenaSize);
        /// <summary>The arena of the spawner in the scene (Word Wrap sends shots through to the opposite wall); null without one.</summary>
        public static EnemySpawner Current { get; private set; }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Awake()
        {
            Current = this;
            // Milestone 26: the spawn marks' text cursor.
            if (enemyPrefab != null && enemyPrefab.Glyphs != null && enemyPrefab.Glyphs.pixel != null) SpawnTelegraph.CursorSprite = enemyPrefab.Glyphs.pixel;
        }
        public PlayerController Player { get; private set; }
        public Wallet Wallet { get; private set; }

        /// <summary>What the last kill paid, and affixed numbers deleted since the scene loaded (tests).</summary>
        public int LastKillReward { get; private set; }
        public static int AffixedKills { get; private set; }

        /// <summary>The marker an affix wears (its intro toast shows it too).</summary>
        public Sprite AffixMarker(EnemyAffix single) =>
            enemyPrefab != null && enemyPrefab.TryGetComponent(out EnemyAffixes a) ? a.MarkerFor(single) : null;

        public event Action<int> AliveCountChanged;
        public event Action<EnemyController> EnemySpawned;
        /// <summary>Σ appeared (raised after <see cref="EnemySpawned"/>; its fight is <see cref="EnemyController.Boss"/>).</summary>
        public event Action<EnemyController> BossSpawned;

        /// <summary>The boss on the field (null when there is none).</summary>
        public EnemyController Boss => _boss != null && _boss.IsAlive ? _boss : null;
        private EnemyController _boss;
        /// <summary>A number was deleted (raised before <see cref="AllDefeated"/>; it is no longer in <see cref="Alive"/>).</summary>
        public event Action<EnemyController> EnemyKilled;
        /// <summary>You hurt a number (every hit that took HP; not the bench's dummies): the run's damage-dealt counters.</summary>
        public event Action<EnemyController, DamageInfo> EnemyHurt;

        /// <summary>A number took a hit (its own Damaged event, forwarded once for the whole field).</summary>
        public void NoteDamage(EnemyController e, in DamageInfo info)
        {
            if (info.Source == Team.Player && info.Amount > 0) EnemyHurt?.Invoke(e, info);
        }
        public event Action AllDefeated;

        public void Configure(PlayerController player, Wallet wallet)
        {
            Player = player;
            Wallet = wallet;
        }

        public int RunSeed() => seed != 0 ? seed : Environment.TickCount;

        /// <summary>A new wave begins: its own count for the HUD (called by the wave director before it spawns).</summary>
        public void BeginWaveCount() => WaveTotal = 0;

        /// <summary>A brood's hatchling: an ordinary number, already counted in <see cref="WaveTotal"/> as an egg.</summary>
        public EnemyController SpawnHatchling(int digit, Vector2 position)
        {
            _hatching = true;
            try { return SpawnEnemy(digit, position); }
            finally { _hatching = false; }
        }

        public void ResetRandom(int runSeed) => _rng = new System.Random(runSeed);

        /// <summary>A wave with its spawn points chosen (and telegraphed) ahead of time.</summary>
        public sealed class WaveLayout
        {
            public Wave Wave;
            /// <summary>One position and movement seed per digit of <see cref="Wave"/>, in order.</summary>
            public readonly List<Vector2> Points = new List<Vector2>();
            public readonly List<int> Seeds = new List<int>();
        }

        /// <summary>Spawns a wave's digits spread out and away from the player, right now.</summary>
        public int SpawnWave(Wave wave) => SpawnLayout(PlanWave(wave));

        /// <summary>
        /// Chooses where a wave's digits will appear (spread out, away from the player; the 9 group together) without
        /// spawning them, so the spots can be telegraphed first.
        /// </summary>
        public WaveLayout PlanWave(Wave wave)
        {
            var layout = new WaveLayout { Wave = wave };
            Vector2 avoid = Player != null ? (Vector2)Player.transform.position : Bounds.center;
            int grouped = Mathf.Clamp(wave.GroupedAtEnd, 0, wave.Digits.Count);
            int solo = wave.Digits.Count - grouped;
            List<Vector2> points = SpawnPlanner.PlanPoints(solo + (grouped > 0 ? 1 : 0), Bounds, 3f, avoid, safeRadius, spacing, _rng);
            for (int i = 0; i < solo; i++)
            {
                layout.Points.Add(points[i]);
                layout.Seeds.Add(_rng.Next());
            }
            // The group (the 9s) spawns together around one point.
            for (int i = 0; i < grouped; i++)
            {
                float angle = (i / (float)grouped) * Mathf.PI * 2f + (float)_rng.NextDouble();
                layout.Points.Add(points[solo] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 2.2f);
                layout.Seeds.Add(_rng.Next());
            }
            return layout;
        }

        /// <summary>
        /// Spawns a planned wave at its chosen spots. <paramref name="popIn"/> adds a burst at each (after a telegraph).
        /// <paramref name="more"/> (milestone 19): a later push of the wave in play: its digits join what a # may build.
        /// </summary>
        public int SpawnLayout(WaveLayout layout, bool popIn = false, bool more = false)
        {
            Wave wave = layout.Wave;
            CurrentHpMultiplier = wave.HpMultiplier;
            CurrentPower = wave.Power;
            CurrentWave = wave.Number;
            if (!more) _waveDigits.Clear();
            _waveDigits.AddRange(wave.Digits);
            for (int i = 0; i < wave.Digits.Count; i++)
            {
                EnemyController e = SpawnEnemy(wave.Digits[i], layout.Points[i], layout.Seeds[i], wave.AffixAt(i));
                e.WaveNumber = wave.Number;
                // SYMBOL RUSH (endless): they arrive already shifted (one SHIFT sound for the lot, not a dozen).
                if (wave.Shifted) e.BecomeSymbol(0, quiet: i > 0);
                if (popIn) e.PopIn();
            }
            return wave.Digits.Count;
        }

        /// <summary>Shows a <see cref="SpawnTelegraph"/> at each planned spot for <paramref name="seconds"/>.</summary>
        /// <summary>
        /// Milestone 21: where a boss is about to land, for <paramref name="seconds"/>: its Σ glyph in <paramref name="color"/>
        /// (the subtotal's arrival beat), <paramref name="scale"/> times a digit's mark.
        /// </summary>
        public void TelegraphBoss(Vector2 at, float seconds, Color color, float scale = 1.8f)
        {
            if (enemyPrefab == null) return;
            Sprite glyph = enemyPrefab.Glyphs != null ? enemyPrefab.Glyphs.sigma : null;
            SpawnTelegraph t = SpawnTelegraph.Show(at, glyph, enemyPrefab.RingSprite, color, seconds, Palette.SigmaWarn);
            t.transform.localScale = Vector3.one * scale;
        }

        public void Telegraph(WaveLayout layout, float seconds)
        {
            if (enemyPrefab == null) return;
            for (int i = 0; i < layout.Wave.Digits.Count; i++)
            {
                int digit = layout.Wave.Digits[i];
                // A rush telegraphs the symbols that are coming, in the symbol red.
                bool shifted = layout.Wave.Shifted;
                Sprite glyph = enemyPrefab.Glyphs == null ? null
                    : shifted ? enemyPrefab.Glyphs.GetSymbol(digit) : enemyPrefab.Glyphs.GetDigit(digit);
                // An affixed number's spot closes in its affix colour: you see what's coming.
                EnemyAffix primary = AffixRules.Primary(layout.Wave.AffixAt(i));
                Color? ring = primary != EnemyAffix.None ? Palette.ForAffix(primary) : (Color?)null;
                SpawnTelegraph.Show(layout.Points[i], glyph, enemyPrefab.RingSprite, shifted ? Palette.Symbol : Palette.ForDigit(digit), seconds, ring);
            }
        }

        /// <summary>A number at <paramref name="position"/> (clamped into the arena), at the current wave's strength.</summary>
        /// <param name="affixes">Its affixes (later waves; see <see cref="AffixRules"/>).</param>
        public EnemyController SpawnEnemy(int digit, Vector2 position, int patternSeed = -1, EnemyAffix affixes = EnemyAffix.None)
        {
            if (patternSeed < 0) patternSeed = _rng.Next();
            Rect b = Bounds;
            position = new Vector2(Mathf.Clamp(position.x, b.xMin + 0.6f, b.xMax - 0.6f), Mathf.Clamp(position.y, b.yMin + 0.6f, b.yMax - 0.6f));
            EnemyController e = Instantiate(enemyPrefab, position, Quaternion.identity, transform);
            e.name = $"Enemy_{digit}";
            e.Init(digit, this, patternSeed, CurrentHpMultiplier, CurrentPower, affixes);
            Register(e);
            return e;
        }

        /// <summary>
        /// Σ "THE SUM" (or the mini-Σ "THE SUBTOTAL") at <paramref name="scaling"/> (the story's, or an endless return): across the arena from the player
        /// unless <paramref name="at"/> says where. Its summons get wave 8's strength (more on its returns). It plays its
        /// intro, then fights (<see cref="SigmaBoss"/>).
        /// </summary>
        /// <param name="profile">Milestone 21: which Σ (null: THE SUM). THE SUBTOTAL's summons keep the wave's strength (it comes at
        /// the end of a wave: 5, 15, 25 …), where Σ's take wave 9's.</param>
        public EnemyController SpawnBoss(SigmaScaling scaling, Vector2? at = null, SigmaProfile profile = null)
        {
            profile ??= SigmaProfile.Sum;
            Vector2 player = Player != null ? (Vector2)Player.transform.position : Bounds.center;
            Vector2 position = at ?? SigmaRules.SpawnPoint(Bounds, player);
            if (!profile.Mini)
            {
                CurrentHpMultiplier = SigmaRules.SummonHpMultiplier(scaling) * DifficultyRules.HpMul(Difficulty); // Σ's waves are at the mode's top
                CurrentPower = SigmaRules.SummonPower(scaling);
                CurrentWave = SigmaRules.SummonWave(scaling);
            }
            EnemyController e = Instantiate(enemyPrefab, position, Quaternion.identity, transform);
            e.InitBoss(this, scaling, profile.MaxHp(scaling), profile);
            _boss = e;
            Register(e);
            BossSpawned?.Invoke(e);
            return e;
        }

        /// <summary>
        /// One of Σ's phase-4 copies at <paramref name="at"/> with <paramref name="hp"/> (milestone 15). Not registered: it isn't
        /// a number of the wave (no LEFT count, no reward); Σ keeps track of it.
        /// </summary>
        public SigmaCopy SpawnSigmaCopy(SigmaBoss owner, Vector2 at, int hp, int index)
        {
            if (enemyPrefab == null) return null;
            EnemyController e = Instantiate(enemyPrefab, at, Quaternion.identity, transform);
            SigmaCopy copy = e.InitSigmaCopy(this, owner, hp, index);
            e.PopIn();
            return copy;
        }

        /// <summary>One of Σ's four corner pieces (not counted in the wave, like its copies).</summary>
        public SigmaAnchor SpawnSigmaAnchor(SigmaBoss owner, Vector2 at, int hp, int index, Rect zone)
        {
            if (enemyPrefab == null) return null;
            EnemyController e = Instantiate(enemyPrefab, at, Quaternion.identity, transform);
            SigmaAnchor anchor = e.InitSigmaAnchor(this, owner, hp, index, zone);
            e.PopIn();
            return anchor;
        }

        private void Register(EnemyController e)
        {
            e.Killed += OnKilled;
            _alive.Add(e);
            _spawnedAny = true;
            TotalSpawned++;
            if (!_hatching) WaveTotal += 1 + (e.AffixState != null ? e.AffixState.EggsLeft : 0);
            EnemySpawned?.Invoke(e);
            AliveCountChanged?.Invoke(_alive.Count);
        }

        private void OnKilled(EnemyController e)
        {
            e.Killed -= OnKilled;
            _alive.Remove(e);
            int affixes = AffixRules.Count(e.Affixes);
            int pay = Economy.KillReward(e.Reward, Player != null ? Player.Stats : null, affixes);
            // The ledger splits it: the kill's own value, and what the gold upgrades added on top.
            int plain = Math.Min(pay, Economy.KillReward(e.Reward, null, affixes));
            Wallet?.Add(plain, MoneySource.Kills);
            Wallet?.Add(pay - plain, MoneySource.Upgrades);
            LastKillReward = pay;
            if (affixes > 0)
            {
                // An affixed number pays more: show it.
                AffixedKills++;
                Feel.FeelService.Pop((Vector2)e.transform.position + Vector2.up * 0.9f, $"+${pay}", Palette.Coin, 0.75f);
                Feel.FeelService.Burst(e.transform.position, Palette.Coin, 5, 5f);
            }
            EnemyKilled?.Invoke(e);
            AliveCountChanged?.Invoke(_alive.Count);
            if (_spawnedAny && _alive.Count == 0) AllDefeated?.Invoke();
        }

        // ---------- The bench's and the sandbox's targets (milestone 12) ----------

        /// <summary>
        /// A harmless, unmoving target (<see cref="EnemyController.MakeDummy"/>) at <paramref name="position"/> with <paramref name="hp"/>:
        /// not on the field's roster (no LEFT count, no reward, no wave end), but every upgrade sees it as a number
        /// (<see cref="EnemyController.Active"/>). Listen to its <see cref="EnemyController.Killed"/> yourself.
        /// </summary>
        public EnemyController SpawnDummy(int digit, Vector2 position, int hp)
        {
            EnemyController e = Instantiate(enemyPrefab, position, Quaternion.identity, transform);
            e.name = $"Dummy_{digit}";
            e.Pattern = null;
            e.Init(digit, this, 1, 1f, 1f);
            e.MakeDummy(hp);
            return e;
        }

        /// <summary>
        /// Take every number off the field quietly (the build bench clearing the arena behind the results screen): no death, no
        /// reward, no "all defeated". Returns how many.
        /// </summary>
        public int DespawnAll()
        {
            int n = _alive.Count;
            foreach (EnemyController e in new List<EnemyController>(_alive))
            {
                if (e == null) continue;
                e.Killed -= OnKilled;
                e.gameObject.SetActive(false); // leaves EnemyController.Active at once
                Destroy(e.gameObject);
            }
            _alive.Clear();
            if (_boss != null && !_boss.gameObject.activeSelf) _boss = null;
            AliveCountChanged?.Invoke(0);
            return n;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.8f, 0.6f);
            Gizmos.DrawWireCube(transform.position, arenaSize);
        }
    }
}
