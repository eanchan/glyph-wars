using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Debug hotkeys for playtesting (shown in test mode; press H anywhere in a run to toggle the list).
    /// Every action is also a public method so tests and tools can call it directly.
    /// </summary>
    public sealed class DebugTools : MonoBehaviour
    {
        public const string Help =
            "TEST MODE\n" +
            "1-9, 0   spawn that digit\n" +
            "Alt + 1-0   spawn its symbol\n" +
            "V   spawn a marked number\n" +
            "P   spawn the boss, THE SUM (Shift+P: stronger; Ctrl+P: THE SUBTOTAL, the mini boss)\n" +
            "Y   THE SUM: on to its next phase\n" +
            "K   drop a SHIFT key\n" +
            "F   fill SHIFT meter (CAPS LOCK)\n" +
            "G   god mode\n" +
            "N   next wave\n" +
            "X   clear enemies\n" +
            "L   switch letter\n" +
            "U   upgrade draft (3 cards + shop)\n" +
            "B   +1 bomb     J   +1 shield\n" +
            "M   +$100\n" +
            "H   hide this";

        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_Text helpText;
        [SerializeField, Min(1f)] private float spawnDistance = 7f;

        private readonly List<(InputAction action, System.Action run)> _keys = new List<(InputAction, System.Action)>();
        private InputAction _symbolModifier, _shiftModifier;
        private bool _helpVisible;
        private int _stateChangedFrame = -1;

        public bool GodMode => loop.Player.Damageable.GodMode;

        // Frame timing (playtests and perf checks with many shots): worst and average over the last window.
        private const float FrameWindow = 2f;
        private float _windowStart, _windowWorst, _windowSum;
        private int _windowFrames;
        /// <summary>Slowest frame (ms, real time) in the last full 2 s window.</summary>
        public static float WorstFrameMs { get; private set; }
        /// <summary>Average frame (ms, real time) in the last full 2 s window.</summary>
        public static float AvgFrameMs { get; private set; }
        public bool HelpVisible => _helpVisible;

        private void Awake()
        {
            for (int d = 0; d <= 9; d++)
            {
                int digit = d;
                Bind($"<Keyboard>/{d}", () => SpawnDigit(digit, _symbolModifier.IsPressed()));
                Bind($"<Keyboard>/numpad{d}", () => SpawnDigit(digit, _symbolModifier.IsPressed()));
            }
            Bind("<Keyboard>/v", () => SpawnNextAffix());
            // Milestone 21: Ctrl/Alt+P is THE SUBTOTAL (the mini-Σ); Shift+P an endless return of Σ.
            Bind("<Keyboard>/p", () =>
            {
                if (_symbolModifier != null && _symbolModifier.IsPressed()) SpawnMiniBoss();
                else SpawnBoss(_shiftModifier != null && _shiftModifier.IsPressed() ? 1 : 0);
            });
            Bind("<Keyboard>/y", () => SigmaNextPhase());
            Bind("<Keyboard>/k", () => DropShiftKey());
            Bind("<Keyboard>/f", FillMeter);
            Bind("<Keyboard>/g", ToggleGodMode);
            Bind("<Keyboard>/n", NextWave);
            Bind("<Keyboard>/x", ClearEnemies);
            Bind("<Keyboard>/l", SwitchLetter);
            Bind("<Keyboard>/u", () => OpenDraft());
            Bind("<Keyboard>/b", () => GiveBomb());
            Bind("<Keyboard>/j", () => GiveShield());
            Bind("<Keyboard>/m", () => GiveMoney(100));
            Bind("<Keyboard>/h", () => SetHelp(!_helpVisible));
            _symbolModifier = new InputAction("SymbolModifier", InputActionType.Button, "<Keyboard>/alt");
            _symbolModifier.AddBinding("<Keyboard>/ctrl");
            _shiftModifier = new InputAction("ShiftModifier", InputActionType.Button, "<Keyboard>/shift");
        }

        private void Bind(string path, System.Action run) =>
            _keys.Add((new InputAction(path, InputActionType.Button, path), run));

        private void OnEnable()
        {
            foreach (var k in _keys) k.action.Enable();
            _symbolModifier.Enable();
            _shiftModifier.Enable();
            loop.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            foreach (var k in _keys) k.action.Disable();
            _symbolModifier.Disable();
            _shiftModifier.Disable();
            loop.StateChanged -= OnStateChanged;
        }

        private void OnDestroy()
        {
            foreach (var k in _keys) k.action.Dispose();
            _symbolModifier.Dispose();
            _shiftModifier.Dispose();
        }

        private void Start() => SetHelp(false);

        private void OnStateChanged(RunState state)
        {
            _stateChangedFrame = Time.frameCount;
            SetHelp(state == RunState.Running && loop.IsTestMode);
        }

        private void TrackFrames()
        {
            float dt = Time.unscaledDeltaTime * 1000f;
            _windowWorst = Mathf.Max(_windowWorst, dt);
            _windowSum += dt;
            _windowFrames++;
            if (Time.unscaledTime - _windowStart < FrameWindow) return;
            WorstFrameMs = _windowWorst;
            AvgFrameMs = _windowFrames > 0 ? _windowSum / _windowFrames : 0f;
            _windowStart = Time.unscaledTime;
            _windowWorst = _windowSum = 0f;
            _windowFrames = 0;
        }

        private void Update()
        {
            TrackFrames();
            // The key that closed a screen this frame (1/2/3 picks a draft card) must not also spawn a digit; and nothing while
            // the build bench measures behind its screen.
            if (loop.State != RunState.Running || Time.frameCount == _stateChangedFrame || BenchMode.Active) return;
            foreach (var k in _keys)
                if (k.action.WasPressedThisFrame()) k.run();
        }

        public void SetHelp(bool visible)
        {
            _helpVisible = visible;
            if (helpText == null) return;
            // The LAB has its own help (H) and readout (UI/LabView): this list stays out of its way.
            helpText.text = visible && !loop.IsLab ? Help + (GodMode ? "\n\nGOD MODE ON" : "") : "";
        }

        public EnemyController SpawnDigit(int digit, bool asSymbol)
        {
            Vector2 at = RandomSpotNearPlayer();
            EnemyController e = loop.Spawner.SpawnEnemy(digit, at);
            if (asSymbol) e.BecomeSymbol();
            return e;
        }

        private int _nextAffix;

        /// <summary>A number with <paramref name="affixes"/> near you (frost, armored...; see AffixRules).</summary>
        public EnemyController SpawnAffixed(int digit, EnemyAffix affixes, bool asSymbol = false)
        {
            EnemyController e = loop.Spawner.SpawnEnemy(digit, RandomSpotNearPlayer(), -1, affixes);
            if (asSymbol) e.BecomeSymbol();
            return e;
        }

        /// <summary>V: a random digit carrying the next affix in turn (Frost, Armored, Swift, Volatile...).</summary>
        public EnemyController SpawnNextAffix()
        {
            EnemyAffix a = AffixRules.Every[_nextAffix++ % AffixRules.Every.Length];
            return SpawnAffixed(Random.Range(1, 10), a, _symbolModifier != null && _symbolModifier.IsPressed());
        }

        public PowerUp DropShiftKey() => loop.PowerUps.SpawnAt(RandomSpotNearPlayer(0.5f));

        public void FillMeter() => loop.Player.FillShift(loop.Player.ShiftBars);

        public void ToggleGodMode()
        {
            loop.Player.Damageable.GodMode = !loop.Player.Damageable.GodMode;
            SetHelp(_helpVisible);
        }

        public void ClearEnemies()
        {
            // A few passes: a brood's hatchlings join the field as their parent goes.
            for (int pass = 0; pass < 4 && loop.Spawner.AliveCount > 0; pass++)
                foreach (EnemyController e in loop.Spawner.Alive.ToList())
                {
                    if (e == null) continue;
                    if (e.Boss != null) e.Boss.DebugKill(); // a boss can't be one-shot through its phases
                    else e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
                }
        }

        /// <summary>
        /// P: Σ "THE SUM" across the arena (in any run; test mode is the place). <paramref name="level"/> 0 is the story's,
        /// 1+ an endless return (more HP and power). Only one at a time.
        /// </summary>
        public EnemyController SpawnBoss(int level = 0)
        {
            if (loop.Spawner.Boss != null) return null;
            return loop.Spawner.SpawnBoss(SigmaRules.ForLevel(level));
        }

        /// <summary>Ctrl/Alt+P: the mini-Σ THE SUBTOTAL across the arena (its story strength). Only one boss at a time.</summary>
        public EnemyController SpawnMiniBoss(int level = 0)
        {
            if (loop.Spawner.Boss != null) return null;
            return loop.Spawner.SpawnBoss(SigmaRules.ForLevel(level), null, SigmaProfile.Subtotal);
        }

        /// <summary>Y: Σ (or the subtotal) on the field skips to its next phase (its phase change plays). False without one, or in its last.</summary>
        public bool SigmaNextPhase()
        {
            SigmaBoss boss = SigmaBoss.Current != null ? SigmaBoss.Current : loop.Boss;
            return boss != null && boss.Body != null && boss.State != SigmaState.Dead && boss.JumpToPhase(boss.Phase + 1);
        }

        /// <summary>
        /// Photo mode (screenshots, tools): stop time (time scale 0) the moment <paramref name="condition"/> holds, after
        /// <paramref name="afterRealSeconds"/> more real seconds. <see cref="Frozen"/> says it happened; set the time scale
        /// back to resume.
        /// </summary>
        public void FreezeWhen(System.Func<bool> condition, float afterRealSeconds = 0f)
        {
            Frozen = false;
            StartCoroutine(FreezeRoutine(condition, afterRealSeconds));
        }

        /// <summary>The last <see cref="FreezeWhen"/> has stopped time.</summary>
        public bool Frozen { get; private set; }

        private System.Collections.IEnumerator FreezeRoutine(System.Func<bool> condition, float after)
        {
            while (condition != null && !condition()) yield return null;
            for (float t = 0f; t < after; t += Time.unscaledDeltaTime) yield return null;
            Time.timeScale = 0f;
            Frozen = true;
        }

        /// <summary>From the title (or select): a story run that starts at the boss wave (quick boss tests).</summary>
        public bool StartAtBoss()
        {
            if (loop.State != RunState.Title && loop.State != RunState.Select) return false;
            loop.StartBossRun();
            return true;
        }

        /// <summary>From the title (or select): an endless run starting at <paramref name="wave"/> (10, 20 … bring Σ back).</summary>
        public bool StartEndless(int wave = 1)
        {
            if (loop.State != RunState.Title && loop.State != RunState.Select) return false;
            loop.StartEndlessRun(wave);
            return true;
        }

        /// <summary>In a normal run: clear the field so the next wave comes. In test mode: start the next wave.</summary>
        public void NextWave()
        {
            if (loop.Waves.IsRunning)
            {
                ClearEnemies();
                return;
            }
            int next = Mathf.Clamp(loop.Waves.CurrentWave + 1, 1, loop.Waves.TotalWaves);
            loop.Waves.Begin(loop.Spawner.RunSeed(), next);
        }

        /// <summary>Test mode: open the between-waves draft right now (3 cards; picking one returns to the sandbox).</summary>
        public bool OpenDraft() => loop.IsTestMode && loop.OpenDraft();

        /// <summary>+1 bomb (up to capacity). False when full.</summary>
        public bool GiveBomb() => loop.Loadout.AddBombs(1, loop.Upgrades.Stats) > 0;

        /// <summary>+1 shield charge (up to capacity). False when full.</summary>
        public bool GiveShield() => loop.Loadout.AddShields(1, loop.Upgrades.Stats) > 0;

        public void GiveMoney(int amount) => loop.Wallet.Add(amount);

        /// <summary>Give an upgrade by id (see UpgradeCatalog), e.g. "bold" or "ctrl_c". False if unknown or maxed.</summary>
        public bool GrantUpgrade(string id) => loop.GrantUpgrade(id);

        /// <summary>Cycle through the unlocked letters on the roster.</summary>
        public void SwitchLetter()
        {
            LetterCharacter[] letters = loop.Roster.entries.Where(e => e.Unlocked).Select(e => e.character).ToArray();
            if (letters.Length < 2) return;
            int i = System.Array.IndexOf(letters, loop.Player.Character);
            bool god = GodMode;
            loop.Player.SetCharacter(letters[(i + 1) % letters.Length]);
            loop.Player.Damageable.GodMode = god;
        }

        private Vector2 RandomSpotNearPlayer(float distanceScale = 1f)
        {
            Vector2 p = loop.Player.transform.position;
            Vector2 dir = Random.insideUnitCircle.normalized;
            return p + dir * spawnDistance * distanceScale;
        }
    }
}
