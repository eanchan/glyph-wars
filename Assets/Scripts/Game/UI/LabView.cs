using System.Collections.Generic;
using System.Text;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Core.Movement;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The LAB (milestone 12, TEST MODE's power-up sandbox; the designer's ask: "scroll through every power-up setup and test the
    /// feel of it"). Over a test-mode run in god mode:
    /// <list type="bullet">
    /// <item>the card list on the left: every card and combo for your letter, grouped by family, scrolled with the wheel; a
    /// click switches a card on or off, − / + change its stacks, and it applies at once (<see cref="RunUpgrades.SetStacks"/>
    /// rebuilds the stats). Clicks over the list don't fire (<see cref="PlayerInputReader.PointerOverUi"/>);</item>
    /// <item>fast cycling keys that keep WASD free: [ ] a card on its own, , . a combo with the styles that make it, - = presets
    /// (empty, the bench builds, random 4/8/12 picks, a whole family), Backspace clears;</item>
    /// <item>targets on demand (T): a ring of dummies, one sturdy dummy, a moving crowd, a live wave of real digits at the
    /// chosen wave (I / O), THE SUM (milestone 15: the boss fight with your build, starting in the phase I / O pick), or none;</item>
    /// <item>live numbers on the right: a rolling DPS meter over the last 3 s of game time, and the build bench's numbers
    /// (E measures: about 2 s behind a "MEASURING" screen, <see cref="BuildBench"/>);</item>
    /// <item>C fires CAPS LOCK, Z slow motion, G god mode (on by default), H the help, Tab hides the list.</item>
    /// </list>
    /// Built at runtime under the HUD canvas; only shows in the LAB.
    /// </summary>
    public sealed class LabView : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_FontAsset font;

        public const string Help =
            "THE LAB  ·  power-up sandbox\n" +
            "mouse on the list   click a style: on / off    - +  stacks    wheel  scroll\n" +
            "[  ]   previous / next style on its own\n" +
            ",  .   previous / next combo, with the cards that make it\n" +
            "-  =   previous / next preset: empty, bench builds, random 4 / 8 / 12, a whole family\n" +
            "Backspace   clear the build\n" +
            "T   targets: ring of dummies / one dummy / moving crowd / live wave / THE SUM / THE SUBTOTAL / none\n" +
            "I  O   wave number (the crowd's strength, the live wave); on THE SUM: the phase it starts in (1-4)\n" +
            "THE SUM: the boss with your build and 3 keys on the field; it comes back after it's deleted. G god mode off to feel its hits\n" +
            "E   measure the build (ring, CAPS and single DPS: about 2 s)\n" +
            "C   CAPS LOCK now     Z   slow motion     G   god mode\n" +
            "Tab   hide the list     H   this help     Esc   pause\n" +
            "and TEST MODE's keys: 1-0 digits, Alt+1-0 symbols, K key, F fill SHIFT, B bomb, J shield, M +$100, X clear, L letter";

        public enum TargetMode { Ring, Single, Crowd, LiveWave, Sigma, Subtotal, None }
        private const int TargetModes = 7;

        // M13: the list starts below the HUD's bomb row (now under the shields).
        private const float ListTop = -238f, ListBottom = 28f, ListWidth = 450f, RowHeight = 30f, Side = 24f;
        private const float InfoWidth = 520f, InfoTop = -112f;
        private const int Buckets = 60;
        private const float BucketSeconds = 0.05f, MeterSeconds = Buckets * BucketSeconds;
        private const float SlowScale = 0.35f;
        public const int RingCount = 12;
        public const float RingRadius = 6f;
        public const int RingHp = 150, SingleHp = 1000000, CrowdSize = 14;

        private CanvasGroup _group;
        private RectTransform _root, _list, _viewport, _content, _info, _helpPanel, _measurePanel;
        private TMP_Text _listHead, _dps, _infoText, _helpText, _hint;
        private readonly List<Row> _rows = new List<Row>();
        private float _scroll, _maxScroll;
        private bool _built, _visible, _listOpen = true, _helpOpen, _slow, _stale = true, _measuring;
        private UpgradeFor _letter = (UpgradeFor)(-1);
        private int _solo = -1, _combo = -1, _preset;
        private string _setup = "EMPTY";
        private TargetMode _targets = TargetMode.Ring;
        private int _wave = 8;
        private int _hovered = -1;
        private float _nextInfo;
        private readonly long[] _bucket = new long[Buckets];
        private int _bucketIndex;
        private float _bucketStart, _meterSince;
        private long _lastTotal, _dummyDamage;
        private readonly List<EnemyController> _dummies = new List<EnemyController>();
        private readonly List<Vector2> _spots = new List<Vector2>();
        private readonly List<float> _respawnAt = new List<float>();
        private readonly List<EnemyController> _crowd = new List<EnemyController>();
        private float _crowdAt = -1f;
        private int _dummyHp;
        private readonly List<(string name, List<UpgradeDef> build, int money)> _presets = new List<(string, List<UpgradeDef>, int)>();
        private InputAction _nextSolo, _prevSolo, _nextCombo, _prevCombo, _nextPreset, _prevPreset, _clear, _target, _waveDown, _waveUp,
            _caps, _slowKey, _measure, _tab, _helpKey, _click, _pageUp, _pageDown;

        private sealed class Row
        {
            public UpgradeDef Def; // null: a family header
            public UpgradeFamily Family;
            public RectTransform Rect;
            public Image Back;
            public TMP_Text Name, Stack;
        }

        // ---------- For tests and tools ----------
        public bool Visible => _visible;
        public bool ListOpen => _listOpen;
        public bool HelpOpen => _helpOpen;
        public bool SlowMotion => _slow;
        public TargetMode Targets => _targets;
        public int Wave => _wave;
        public string SetupLabel => _setup;
        public int RowCount => _rows.Count;
        public int CardRows { get; private set; }
        public float Dps { get; private set; }
        public bool BenchStale => _stale;
        public bool BenchMeasuring => _measuring;
        public BenchResult BenchNumbers => loop.Bench != null ? loop.Bench.Last : default;
        public string InfoText => _infoText != null ? _infoText.text : "";
        public int TargetCount => _dummies.Count + _crowd.Count;
        public float ListScroll => _scroll;

        private void Awake()
        {
            _nextSolo = Make("<Keyboard>/rightBracket");
            _prevSolo = Make("<Keyboard>/leftBracket");
            _nextCombo = Make("<Keyboard>/period");
            _prevCombo = Make("<Keyboard>/comma");
            _nextPreset = Make("<Keyboard>/equals", "<Keyboard>/numpadPlus");
            _prevPreset = Make("<Keyboard>/minus", "<Keyboard>/numpadMinus");
            _clear = Make("<Keyboard>/backspace");
            _target = Make("<Keyboard>/t");
            _waveDown = Make("<Keyboard>/i");
            _waveUp = Make("<Keyboard>/o");
            _caps = Make("<Keyboard>/c");
            _slowKey = Make("<Keyboard>/z");
            _measure = Make("<Keyboard>/e");
            _tab = Make("<Keyboard>/tab");
            _helpKey = Make("<Keyboard>/h");
            _click = Make("<Mouse>/leftButton");
            _pageUp = Make("<Keyboard>/pageUp");
            _pageDown = Make("<Keyboard>/pageDown");
            Build();
        }

        private static InputAction Make(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (string p in paths) a.AddBinding(p);
            return a;
        }

        private IEnumerable<InputAction> Keys() => new[]
        {
            _nextSolo, _prevSolo, _nextCombo, _prevCombo, _nextPreset, _prevPreset, _clear, _target, _waveDown, _waveUp, _caps,
            _slowKey, _measure, _tab, _helpKey, _click, _pageUp, _pageDown,
        };

        private void OnEnable()
        {
            foreach (InputAction a in Keys()) a.Enable();
            if (loop == null) return;
            loop.StateChanged += OnState;
            loop.BuildChanged += OnBuildChanged;
            loop.UpgradeTaken += OnTaken;
            if (loop.Bench != null) loop.Bench.Finished += OnBenchFinished;
        }

        private void OnDisable()
        {
            foreach (InputAction a in Keys()) a.Disable();
            PlayerInputReader.PointerOverUi = false;
            if (loop == null) return;
            loop.StateChanged -= OnState;
            loop.BuildChanged -= OnBuildChanged;
            loop.UpgradeTaken -= OnTaken;
            if (loop.Bench != null) loop.Bench.Finished -= OnBenchFinished;
        }

        private void OnDestroy()
        {
            foreach (InputAction a in Keys()) a.Dispose();
        }

        private void Start() => OnState(loop.State);

        private bool _started;

        private void OnState(RunState s)
        {
            bool show = loop.IsLab && s == RunState.Running;
            if (show && !_started)
            {
                _started = true;
                BuildPresets();
                SetTargets(TargetMode.Ring);
                ResetMeter();
            }
            Show(show);
        }

        private void Show(bool on)
        {
            _visible = on;
            if (_group != null) _group.alpha = on ? 1f : 0f;
            if (!on) PlayerInputReader.PointerOverUi = false;
        }

        private void OnBuildChanged()
        {
            _stale = true;
            RefreshRows();
        }

        private void OnTaken(UpgradeDef _) => OnBuildChanged();

        // ---------- Every frame ----------

        private void Update()
        {
            if (!loop.IsLab || !_started) return;
            if (_measuring)
            {
                // The bench's own Finished event does the rest; this only covers a bench cut short.
                if (loop.Bench == null || !loop.Bench.Running) EndMeasuring();
                return;
            }
            if (!_visible) return;
            if (_letter != loop.DraftCharacter) RebuildRows();
            if (_slow && Mathf.Approximately(Time.timeScale, 1f) && !BenchMode.Active) Time.timeScale = SlowScale;

            HandleList();
            HandleKeys();
            TickTargets();
            TickMeter();
            if (Time.unscaledTime >= _nextInfo) RefreshInfo();
        }

        private void HandleKeys()
        {
            if (_nextSolo.WasPressedThisFrame()) StepSolo(1);
            if (_prevSolo.WasPressedThisFrame()) StepSolo(-1);
            if (_nextCombo.WasPressedThisFrame()) StepCombo(1);
            if (_prevCombo.WasPressedThisFrame()) StepCombo(-1);
            if (_nextPreset.WasPressedThisFrame()) StepPreset(1);
            if (_prevPreset.WasPressedThisFrame()) StepPreset(-1);
            if (_clear.WasPressedThisFrame()) ClearBuild();
            if (_target.WasPressedThisFrame()) SetTargets((TargetMode)(((int)_targets + 1) % TargetModes));
            if (_waveDown.WasPressedThisFrame())
            {
                if (IsBossTarget) SetSigmaPhase(_sigmaPhase - 1);
                else SetWave(_wave - 1);
            }
            if (_waveUp.WasPressedThisFrame())
            {
                if (IsBossTarget) SetSigmaPhase(_sigmaPhase + 1);
                else SetWave(_wave + 1);
            }
            if (_caps.WasPressedThisFrame()) CapsLock();
            if (_slowKey.WasPressedThisFrame()) SetSlow(!_slow);
            if (_measure.WasPressedThisFrame()) Measure();
            if (_tab.WasPressedThisFrame()) SetListOpen(!_listOpen);
            if (_helpKey.WasPressedThisFrame()) SetHelp(!_helpOpen);
        }

        // ---------- The build ----------

        private List<UpgradeDef> CardsFor => LabRules.Cards(_letter);
        private List<UpgradeDef> CombosFor => LabRules.Combos(_letter);
        private ICollection<string> Innate =>
            loop.Player.Character != null && loop.Player.Character.shiftRipple ? new[] { "carriage_return" } : null;

        /// <summary>Only card <paramref name="index"/> of the letter's cards (catalog order) on, one stack.</summary>
        public void SetSolo(int index)
        {
            List<UpgradeDef> cards = CardsFor;
            if (cards.Count == 0) return;
            _solo = ((index % cards.Count) + cards.Count) % cards.Count;
            UpgradeDef d = cards[_solo];
            Apply(LabRules.WithRequirements(d, Innate), 0, $"SOLO {_solo + 1}/{cards.Count}  {d.Name.ToUpperInvariant()}");
            ScrollTo(d);
        }

        public void StepSolo(int dir) => SetSolo(_solo < 0 ? (dir > 0 ? 0 : -1) : _solo + dir);

        /// <summary>Combo <paramref name="index"/> and the fewest cards that make it.</summary>
        public void SetCombo(int index)
        {
            List<UpgradeDef> combos = CombosFor;
            if (combos.Count == 0) return;
            _combo = ((index % combos.Count) + combos.Count) % combos.Count;
            UpgradeDef c = combos[_combo];
            Apply(LabRules.Ingredients(c, _letter, Innate), 0, $"COMBO {_combo + 1}/{combos.Count}  {c.Name.ToUpperInvariant()}");
            if (loop.Player.Combos != null) loop.Player.Combos.Celebrate(c);
            ScrollTo(c);
        }

        public void StepCombo(int dir) => SetCombo(_combo < 0 ? (dir > 0 ? 0 : -1) : _combo + dir);

        public int PresetCount => _presets.Count;
        public string PresetName(int i) => i >= 0 && i < _presets.Count ? _presets[i].name : "";

        public void SetPreset(int index)
        {
            if (_presets.Count == 0) BuildPresets();
            _preset = ((index % _presets.Count) + _presets.Count) % _presets.Count;
            (string name, List<UpgradeDef> build, int money) = _presets[_preset];
            if (name.StartsWith("RANDOM"))
            {
                // A fresh roll every time you land on it.
                int n = int.Parse(name.Substring(7));
                build = LabRules.RandomBuild(n, _letter, System.Environment.TickCount, Innate);
            }
            Apply(build, money, $"PRESET {_preset + 1}/{_presets.Count}  {name}");
        }

        public void StepPreset(int dir) => SetPreset(_preset + dir);

        public void ClearBuild() => Apply(null, 0, "EMPTY");

        /// <summary>A card from the list: set it to <paramref name="stacks"/> (0 = off). Applies at once.</summary>
        public bool SetStacks(UpgradeDef d, int stacks)
        {
            if (d == null) return false;
            bool changed = loop.Upgrades.SetStacks(d, stacks);
            if (changed)
            {
                _setup = "CUSTOM";
                AudioService.Play(stacks > 0 ? SfxId.PowerUp : SfxId.FormDown, 0.45f, 0.02f);
            }
            return changed;
        }

        private void Apply(List<UpgradeDef> build, int money, string label)
        {
            loop.Upgrades.SetBuild(build);
            if (money > loop.Wallet.Money) loop.Wallet.Add(money - loop.Wallet.Money);
            _setup = label;
            AudioService.Play(SfxId.PowerUp, 0.5f, 0.02f);
            _nextInfo = 0f;
        }

        private void BuildPresets()
        {
            _presets.Clear();
            _presets.Add(("EMPTY", new List<UpgradeDef>(), 0));
            foreach ((string name, string[] ids) in LabRules.BenchBuilds)
            {
                List<UpgradeDef> b = LabRules.Parse(ids, out int money);
                _presets.Add((name.ToUpperInvariant().Replace('_', ' '), b, money));
            }
            foreach (int n in new[] { 4, 8, 12 }) _presets.Add(($"RANDOM {n}", null, 0));
            UpgradeFor letter = loop.DraftCharacter;
            foreach (UpgradeFamily f in UpgradeFamilies.Order)
            {
                if (f == UpgradeFamily.Spare) continue;
                List<UpgradeDef> b = LabRules.Family(f, letter, Innate);
                if (b.Count > 0) _presets.Add(($"ALL {UpgradeFamilies.Name(f)}", b, 0));
            }
        }

        // ---------- Toggles ----------

        public void CapsLock()
        {
            PlayerController p = loop.Player;
            if (p.IsShifted) return;
            p.FillShift(p.ShiftBars);
            p.ActivateShift();
        }

        public void SetSlow(bool on)
        {
            _slow = on;
            if (!on && Mathf.Approximately(Time.timeScale, SlowScale)) Time.timeScale = 1f;
            if (on && Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = SlowScale;
            _nextInfo = 0f;
        }

        public void SetListOpen(bool open)
        {
            _listOpen = open;
            if (_list != null) _list.gameObject.SetActive(open);
            if (!open) PlayerInputReader.PointerOverUi = false;
        }

        public void SetHelp(bool open)
        {
            _helpOpen = open;
            if (_helpPanel != null) _helpPanel.gameObject.SetActive(open);
        }

        public void SetWave(int wave)
        {
            _wave = Mathf.Clamp(wave, 1, 40);
            if (_targets == TargetMode.Crowd || _targets == TargetMode.LiveWave) SetTargets(_targets);
            _nextInfo = 0f;
        }

        // ---------- The bench ----------

        /// <summary>E: measure the build (about 2 s behind the MEASURING screen); the targets come back after.</summary>
        public bool Measure()
        {
            if (_measuring || loop.Bench == null || loop.Bench.Running) return false;
            ClearTargets();
            if (Time.timeScale < 0.99f && _slow) Time.timeScale = 1f;
            if (!loop.Bench.Measure())
            {
                SetTargets(_targets);
                return false;
            }
            _measuring = true;
            if (_measurePanel != null) _measurePanel.gameObject.SetActive(true);
            return true;
        }

        private void OnBenchFinished(BenchResult r)
        {
            if (_measuring) EndMeasuring();
        }

        private void EndMeasuring()
        {
            _measuring = false;
            _stale = false;
            if (_measurePanel != null) _measurePanel.gameObject.SetActive(false);
            SetTargets(_targets);
            ResetMeter();
            _nextInfo = 0f;
        }

        // ---------- Targets ----------

        public void SetTargets(TargetMode mode)
        {
            ClearTargets();
            _targets = mode;
            PlayerController p = loop.Player;
            Vector2 at = p.transform.position;
            switch (mode)
            {
                case TargetMode.Ring:
                    _dummyHp = RingHp;
                    for (int i = 0; i < RingCount; i++)
                    {
                        (float x, float y) = BenchRules.RingSpot(i, at.x, at.y, RingCount, RingRadius);
                        AddDummy(new Vector2(x, y));
                    }
                    break;
                case TargetMode.Single:
                    _dummyHp = SingleHp;
                    AddDummy(at + Vector2.up * 7f);
                    break;
                case TargetMode.Crowd:
                    SpawnCrowd();
                    break;
                case TargetMode.LiveWave:
                    loop.Waves.Endless = _wave > WavePlan.StoryWaves;
                    loop.Waves.Begin(loop.Spawner.RunSeed(), _wave);
                    break;
                case TargetMode.Sigma:
                case TargetMode.Subtotal:
                    StartSigma();
                    break;
            }
            _nextInfo = 0f;
        }

        // ---------- THE SUM (milestone 15) ----------

        private int _sigmaPhase = 1;
        private SigmaBoss _sigma;
        private float _sigmaAgainAt = -1f, _lastSigmaSeconds = -1f;
        private int _keysBefore = -1;
        private bool _sigmaKeys;

        /// <summary>The phase THE SUM starts in (I / O on its target).</summary>
        public int SigmaPhase => _sigmaPhase;
        public SigmaBoss Sigma => _sigma;
        /// <summary>How long the last Σ took to delete (s), or -1.</summary>
        public float LastSigmaSeconds => _lastSigmaSeconds;

        public void SetSigmaPhase(int phase)
        {
            _sigmaPhase = Mathf.Clamp(phase, 1, BossProfile.Phases);
            if (IsBossTarget) SetTargets(_targets);
            _nextInfo = 0f;
        }

        /// <summary>Milestone 21: the target is a Σ: THE SUM or THE SUBTOTAL (T cycles to it after THE SUM).</summary>
        private bool IsBossTarget => _targets == TargetMode.Sigma || _targets == TargetMode.Subtotal;
        private SigmaProfile BossProfile => _targets == TargetMode.Subtotal ? SigmaProfile.Subtotal : SigmaProfile.Sum;

        /// <summary>
        /// The boss with your build: across from you, its intro skipped (it's the LAB), jumped to the chosen phase, with the fight's
        /// three keys on the field (the LAB has none otherwise). Deleted, it comes back a few seconds later.
        /// </summary>
        private void StartSigma()
        {
            _sigmaAgainAt = -1f;
            EnemySpawner s = loop.Spawner;
            if (s.Boss != null) return;
            Vector2 at = SigmaRules.SpawnPoint(s.Bounds, loop.Player.transform.position);
            if (_sigmaPhase > BossProfile.Phases) _sigmaPhase = BossProfile.Phases;
            EnemyController e = s.SpawnBoss(SigmaRules.ForLevel(0), at, BossProfile);
            _sigma = e != null ? e.Boss : null;
            if (_sigma == null) return;
            _sigma.SkipIntro();
            if (_sigmaPhase > 1) _sigma.JumpToPhase(_sigmaPhase);
            _sigma.StateChanged += OnSigmaState;
            if (loop.PowerUps != null && !_sigmaKeys)
            {
                _sigmaKeys = true;
                if (_keysBefore < 0) _keysBefore = loop.PowerUps.MaxActive;
                loop.PowerUps.MaxActive = SigmaRules.KeysOnField;
                loop.PowerUps.Begin(loop.Player.transform, s.RunSeed() ^ 0x5f3759df);
            }
        }

        private void OnSigmaState(SigmaState st)
        {
            if (st != SigmaState.Dead || _sigma == null) return;
            _lastSigmaSeconds = _sigma.FightSeconds;
            _sigma.StateChanged -= OnSigmaState;
            _sigmaAgainAt = Time.time + 4f;
            _nextInfo = 0f;
        }

        /// <summary>Σ off the field (another target, a measure): the camera and the field go back to the LAB's.</summary>
        private void StopSigma()
        {
            if (_sigma != null) _sigma.StateChanged -= OnSigmaState;
            _sigma = null;
            _sigmaAgainAt = -1f;
            if (!_sigmaKeys || loop.PowerUps == null) return;
            _sigmaKeys = false;
            loop.PowerUps.Stop();
            loop.PowerUps.ClearAll();
            if (_keysBefore >= 0) loop.PowerUps.MaxActive = _keysBefore;
            GameOff.Game.Feel.FeelService.ResetCameraZoom(0.6f);
            AudioService.SetBossMusic(false);
        }

        private void ClearTargets()
        {
            foreach (EnemyController e in _dummies)
                if (e != null)
                {
                    e.Damageable.Damaged -= OnDummyHurt;
                    e.Killed -= OnDummyKilled;
                    e.gameObject.SetActive(false);
                    Destroy(e.gameObject);
                }
            _dummies.Clear();
            _spots.Clear();
            _respawnAt.Clear();
            _crowd.Clear();
            _crowdAt = -1f;
            if (loop.Waves.IsRunning) loop.Waves.Stop();
            StopSigma();
            loop.Spawner.DespawnAll();
        }

        private Vector2 Clamp(Vector2 p)
        {
            Rect b = loop.Spawner.Bounds;
            return new Vector2(Mathf.Clamp(p.x, b.xMin + 1f, b.xMax - 1f), Mathf.Clamp(p.y, b.yMin + 1f, b.yMax - 1f));
        }

        private void AddDummy(Vector2 at)
        {
            _spots.Add(Clamp(at));
            _dummies.Add(null);
            _respawnAt.Add(-1f);
            SpawnDummy(_dummies.Count - 1);
        }

        private void SpawnDummy(int i)
        {
            EnemyController e = loop.Spawner.SpawnDummy(BenchRules.DummyDigit, _spots[i], _dummyHp);
            e.Damageable.Damaged += OnDummyHurt;
            e.Killed += OnDummyKilled;
            e.PopIn();
            _dummies[i] = e;
            _respawnAt[i] = -1f;
        }

        private void OnDummyHurt(DamageInfo info)
        {
            if (info.Source == Team.Player) _dummyDamage += info.Amount;
        }

        private void OnDummyKilled(EnemyController e)
        {
            int i = _dummies.IndexOf(e);
            if (i < 0) return;
            _dummies[i] = null;
            _respawnAt[i] = Time.time + 0.6f;
            loop.Player.NotifyKill(e.transform.position); // Caps Forever, Run-On, Paragraph feel it like a kill
        }

        private void SpawnCrowd()
        {
            EnemySpawner s = loop.Spawner;
            s.CurrentHpMultiplier = EndlessRules.HpMultiplier(_wave);
            s.CurrentPower = EndlessRules.Power(_wave);
            Vector2 at = loop.Player.transform.position;
            for (int i = 0; i < CrowdSize; i++)
            {
                float a = i * Mathf.PI * 2f / CrowdSize;
                Vector2 p = Clamp(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (9f + (i % 2) * 1.5f));
                EnemyController e = s.SpawnEnemy(1 + i % 9, p);
                e.Pattern = new Creep();
                e.PopIn();
                _crowd.Add(e);
            }
            _crowdAt = -1f;
        }

        private sealed class Creep : IMovementPattern
        {
            public Vector2 Step(in MoveContext ctx) => ctx.HasPlayer ? (ctx.PlayerPosition - ctx.Position).normalized * 0.9f : Vector2.zero;
        }

        private void TickTargets()
        {
            for (int i = 0; i < _dummies.Count; i++)
                if (_dummies[i] == null && _respawnAt[i] >= 0f && Time.time >= _respawnAt[i]) SpawnDummy(i);
            if (IsBossTarget && _sigmaAgainAt >= 0f && Time.time >= _sigmaAgainAt)
            {
                // Its death has played: the field is cleared and it comes again.
                loop.Spawner.DespawnAll();
                _sigma = null;
                StartSigma();
            }
            if (_targets != TargetMode.Crowd) return;
            _crowd.RemoveAll(e => e == null || !e.IsAlive);
            if (_crowd.Count == 0)
            {
                if (_crowdAt < 0f) _crowdAt = Time.time + 1.2f;
                else if (Time.time >= _crowdAt) SpawnCrowd();
            }
        }

        // ---------- The DPS meter ----------

        private long DealtTotal => loop.RunStats.DamageDealt + _dummyDamage;

        private void ResetMeter()
        {
            System.Array.Clear(_bucket, 0, _bucket.Length);
            _bucketIndex = 0;
            _bucketStart = _meterSince = Time.time;
            _lastTotal = DealtTotal;
            Dps = 0f;
        }

        private void TickMeter()
        {
            float now = Time.time;
            long total = DealtTotal;
            long delta = total - _lastTotal;
            _lastTotal = total;
            if (now - _bucketStart > MeterSeconds + BucketSeconds)
            {
                System.Array.Clear(_bucket, 0, _bucket.Length);
                _bucketStart = now;
            }
            while (now - _bucketStart >= BucketSeconds)
            {
                _bucketIndex = (_bucketIndex + 1) % Buckets;
                _bucket[_bucketIndex] = 0;
                _bucketStart += BucketSeconds;
            }
            if (delta > 0) _bucket[_bucketIndex] += delta;
            long sum = 0;
            for (int i = 0; i < Buckets; i++) sum += _bucket[i];
            float window = Mathf.Clamp(now - _meterSince, BucketSeconds, MeterSeconds);
            Dps = sum / window;
        }

        // ---------- The card list ----------

        private void HandleList()
        {
            Mouse mouse = Mouse.current;
            bool over = false;
            int hovered = -1;
            if (_listOpen && mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                over = RectTransformUtility.RectangleContainsScreenPoint(_list, pos, null);
                if (over)
                {
                    float wheel = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(wheel) > 0.01f) SetListScroll(_scroll - (Mathf.Abs(wheel) > 5f ? wheel / 120f : wheel) * RowHeight * 3f);
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_content, pos, null, out Vector2 local) &&
                        RectTransformUtility.RectangleContainsScreenPoint(_viewport, pos, null))
                    {
                        int i = Mathf.FloorToInt(-local.y / RowHeight);
                        if (i >= 0 && i < _rows.Count && _rows[i].Def != null)
                        {
                            hovered = i;
                            if (_click.WasPressedThisFrame()) ClickRow(_rows[i], local.x);
                        }
                    }
                }
            }
            if (_pageDown.WasPressedThisFrame()) SetListScroll(_scroll + _viewport.rect.height * 0.8f);
            if (_pageUp.WasPressedThisFrame()) SetListScroll(_scroll - _viewport.rect.height * 0.8f);
            PlayerInputReader.PointerOverUi = over;
            if (hovered != _hovered)
            {
                if (_hovered >= 0 && _hovered < _rows.Count) PaintRow(_rows[_hovered], false);
                if (hovered >= 0) PaintRow(_rows[hovered], true);
                _hovered = hovered;
            }
        }

        /// <summary>A click on a row: the − and + at its right end change stacks, anywhere else switches it on or off.</summary>
        private void ClickRow(Row r, float x)
        {
            int have = loop.Upgrades.StackOf(r.Def.Id);
            float w = ListWidth - 24f;
            if (x > w - 40f) SetStacks(r.Def, have + 1);
            else if (x > w - 80f) SetStacks(r.Def, have - 1);
            else SetStacks(r.Def, have > 0 ? 0 : 1);
        }

        private void SetListScroll(float y)
        {
            _scroll = Mathf.Clamp(y, 0f, _maxScroll);
            if (_content != null) _content.anchoredPosition = new Vector2(0f, _scroll);
        }

        private void ScrollTo(UpgradeDef d)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Def != d) continue;
                float view = _viewport.rect.height;
                float y = i * RowHeight;
                if (y < _scroll || y > _scroll + view - RowHeight) SetListScroll(y - view * 0.35f);
                return;
            }
        }

        private void RebuildRows()
        {
            _letter = loop.DraftCharacter;
            foreach (Row r in _rows)
                if (r.Rect != null) Destroy(r.Rect.gameObject);
            _rows.Clear();
            _hovered = -1;
            CardRows = 0;
            float y = 0f;
            foreach ((UpgradeFamily family, List<UpgradeDef> cards) in LabRules.Grouped(_letter))
            {
                _rows.Add(MakeRow(null, family, y));
                y += RowHeight;
                foreach (UpgradeDef d in cards)
                {
                    _rows.Add(MakeRow(d, family, y));
                    y += RowHeight;
                    CardRows++;
                }
            }
            _content.sizeDelta = new Vector2(ListWidth - 24f, y);
            _maxScroll = Mathf.Max(0f, y - _viewport.rect.height);
            SetListScroll(_scroll);
            _listHead.text = $"STYLES  <alpha=#88>·  {CardRows}</color>";
            RefreshRows();
            if (_presets.Count > 0) BuildPresets();
        }

        private Row MakeRow(UpgradeDef d, UpgradeFamily family, float y)
        {
            var go = new GameObject(d != null ? $"Row_{d.Id}" : $"Head_{family}", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_content, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            float w = ListWidth - 24f;
            rt.sizeDelta = new Vector2(w, RowHeight);
            Image back = Img("Back", rt, Vector2.zero, new Vector2(w, RowHeight - 2f), new Color(0f, 0f, 0f, 0f));
            Color c = Palette.ForFamily(family);
            var row = new Row { Def = d, Family = family, Rect = rt, Back = back };
            if (d == null)
            {
                TMP_Text h = Text("Head", rt, new Vector2(4f, -4f), new Vector2(w, RowHeight), 18f, c);
                h.characterSpacing = 4f;
                h.text = UpgradeFamilies.Name(family);
                Img("Rule", rt, new Vector2(0f, -RowHeight + 3f), new Vector2(w, 2f), new Color(c.r, c.g, c.b, 0.4f));
                return row;
            }
            row.Name = Text("Name", rt, new Vector2(8f, 0f), new Vector2(w - 150f, RowHeight), 20f, Palette.Text, TextAlignmentOptions.MidlineLeft);
            row.Stack = Text("Stack", rt, new Vector2(w - 150f, 0f), new Vector2(150f, RowHeight), 20f, Palette.Text, TextAlignmentOptions.MidlineRight);
            return row;
        }

        private void RefreshRows()
        {
            if (loop == null) return;
            RunUpgrades run = loop.Upgrades;
            foreach (Row r in _rows)
            {
                if (r.Def == null) continue;
                int n = run.StackOf(r.Def.Id);
                Color c = Palette.ForFamily(r.Family);
                string box = n > 0 ? $"<color=#{Hex(c)}>[x]</color>" : "<alpha=#55>[ ]</color>";
                r.Name.text = $"{box} {r.Def.Name}";
                r.Name.color = n > 0 ? Palette.Text : new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f);
                string stacks = r.Def.MaxStacks > 1 ? $"{n}/{r.Def.MaxStacks}" : n > 0 ? "ON" : "";
                r.Stack.text = $"<alpha=#AA>{stacks}</color>   <color=#{Hex(Palette.Danger)}>-</color>   <color=#{Hex(Palette.PowerUp)}>+</color> ";
                PaintRow(r, _rows.IndexOf(r) == _hovered);
            }
        }

        private void PaintRow(Row r, bool hover)
        {
            if (r.Def == null || r.Back == null) return;
            bool on = loop.Upgrades.StackOf(r.Def.Id) > 0;
            Color c = Palette.ForFamily(r.Family);
            r.Back.color = hover ? new Color(c.r, c.g, c.b, 0.22f) : on ? new Color(c.r, c.g, c.b, 0.1f) : new Color(0f, 0f, 0f, 0f);
        }

        // ---------- The numbers on the right ----------

        private void RefreshInfo()
        {
            _nextInfo = Time.unscaledTime + 0.1f;
            _dps.text = $"{(Dps >= 100f ? Dps.ToString("N0") : Dps.ToString("0.#"))}<size=40%><alpha=#88>  DPS  (last 3 s)</size>";
            PlayerController p = loop.Player;
            BenchResult b = BenchNumbers;
            Tankiness tank = BuildBench.TankinessOf(loop);
            var sb = new StringBuilder();
            sb.Append($"<color=#{Hex(Palette.FamilyKeyboard)}>THE LAB</color>  <alpha=#88>\u00b7  {(p.Character != null ? p.Character.displayName : "?")}  \u00b7  dealt {DealtTotal:N0}</color>\n\n");
            if (b.Done)
            {
                sb.Append($"<alpha=#88>BENCH</color>{(_stale ? $"  <color=#{Hex(Palette.Danger)}>build changed: E</color>" : "  <alpha=#66>E to measure again</color>")}\n");
                sb.Append($"<color=#{Hex(Palette.FamilyShots)}>RING</color> {Num(b.RingDps)}   ");
                sb.Append($"<color=#{Hex(Palette.Accent)}>CAPS</color> {Num(b.CapsDps)}   ");
                sb.Append($"<color=#{Hex(Palette.FamilyOffense)}>SINGLE</color> {Num(b.SingleDps)}\n");
                string unseen = BenchRules.NotCountedLine(loop.Upgrades.Stats, loop.Player.Moveset is RollerMoveset);
                if (unseen.Length > 0) sb.Append($"<size=75%><alpha=#99>{unseen}</color></size>\n");
            }
            else sb.Append($"<alpha=#88>BENCH</color>  <color=#{Hex(Palette.Accent)}>E  measure the build</color>\n\n");
            sb.Append($"<color=#{Hex(Palette.FamilyDefense)}>TANK</color>  {tank.Survives} digit hits  <alpha=#88>\u00b7  EHP {tank.EffectiveHp}</color>\n\n");
            sb.Append($"<alpha=#88>BUILD</color>  {_setup}  <alpha=#88>({loop.Upgrades.Picks})</color>\n");
            sb.Append($"<alpha=#88>TARGETS</color>  {TargetName()}  <alpha=#66>T</color>\n");
            if (IsBossTarget)
            {
                SigmaBoss sg = _sigma != null && _sigma.Body != null ? _sigma : null;
                string state = sg == null ? (_sigmaAgainAt >= 0f ? "deleted: again in a moment" : "-")
                    : $"phase {sg.Phase} {sg.PhaseName}  {sg.Act.ToString().ToUpperInvariant()}  {sg.HpFraction * 100f:0}%";
                sb.Append($"<alpha=#88>START PHASE</color>  {_sigmaPhase}  <alpha=#66>I O</color>\n");
                sb.Append($"<color=#{Hex(BossProfile.Mini ? Palette.Subtotal : Palette.Sigma)}>{BossProfile.Name}</color>  {state}\n");
                if (_lastSigmaSeconds >= 0f) sb.Append($"<alpha=#88>LAST FIGHT</color>  {_lastSigmaSeconds:0.0}s\n");
            }
            else sb.Append($"<alpha=#88>WAVE</color>  {_wave}  <alpha=#66>I O</color>\n");
            bool god = p.Damageable.GodMode;
            sb.Append($"{(god ? $"<color=#{Hex(Palette.PowerUp)}>GOD</color>" : "<alpha=#66>GOD</color>")} <alpha=#66>G</color>    ");
            sb.Append($"{(_slow ? $"<color=#{Hex(Palette.Accent)}>SLOW-MO</color>" : "<alpha=#66>SLOW-MO</color>")} <alpha=#66>Z</color>    ");
            sb.Append($"<alpha=#88>CAPS LOCK</color> <alpha=#66>C</color>");
            _infoText.text = sb.ToString();
        }

        private string TargetName() => _targets switch
        {
            TargetMode.Ring => $"RING OF {RingCount}",
            TargetMode.Single => "ONE DUMMY",
            TargetMode.Crowd => "MOVING CROWD",
            TargetMode.LiveWave => $"LIVE WAVE {loop.Waves.CurrentWave}",
            TargetMode.Sigma => "THE SUM",
            TargetMode.Subtotal => "THE SUBTOTAL",
            _ => "NONE",
        };

        private static string Num(float dps) => dps >= 100f ? dps.ToString("N0") : dps.ToString("0.#");

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---------- Building ----------

        private void Build()
        {
            if (_built || loop == null) return;
            _built = true;
            _root = (RectTransform)transform;
            if (!TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = _group.blocksRaycasts = false;

            // The card list (left).
            _list = Panel("List", new Vector2(0f, 0f), new Vector2(0f, 1f), Palette.FamilyKeyboard);
            _list.anchorMin = new Vector2(0f, 0f);
            _list.anchorMax = new Vector2(0f, 1f);
            _list.pivot = new Vector2(0f, 1f);
            _list.offsetMin = new Vector2(Side, ListBottom);
            _list.offsetMax = new Vector2(Side + ListWidth, ListTop);
            _listHead = Text("Head", _list, new Vector2(12f, -10f), new Vector2(ListWidth - 24f, 28f), 18f, Palette.FamilyKeyboard);
            _listHead.characterSpacing = 2f;
            var vp = new GameObject("Viewport", typeof(RectTransform));
            _viewport = (RectTransform)vp.transform;
            _viewport.SetParent(_list, false);
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(12f, 10f);
            _viewport.offsetMax = new Vector2(-12f, -44f);
            vp.AddComponent<RectMask2D>();
            var content = new GameObject("Content", typeof(RectTransform));
            _content = (RectTransform)content.transform;
            _content.SetParent(_viewport, false);
            _content.anchorMin = _content.anchorMax = _content.pivot = new Vector2(0f, 1f);

            // The numbers (right).
            _info = Panel("Info", Vector2.zero, new Vector2(1f, 1f), Palette.Accent);
            _info.anchorMin = _info.anchorMax = _info.pivot = new Vector2(1f, 1f);
            _info.anchoredPosition = new Vector2(-Side, InfoTop);
            _info.sizeDelta = new Vector2(InfoWidth, 345f);
            _dps = Text("Dps", _info, new Vector2(18f, -14f), new Vector2(InfoWidth - 36f, 70f), 60f, Palette.Text);
            _infoText = Text("Info", _info, new Vector2(18f, -92f), new Vector2(InfoWidth - 36f, 248f), 19f, Palette.Text);
            _infoText.lineSpacing = 6f;
            _infoText.enableAutoSizing = true; // a long build name shrinks the block rather than wrapping it
            _infoText.fontSizeMin = 14f;
            _infoText.fontSizeMax = 19f;
            _hint = Text("Hint", _root, Vector2.zero, new Vector2(InfoWidth, 30f), 18f,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.55f), TextAlignmentOptions.BottomRight);
            RectTransform hrt = _hint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(1f, 0f);
            hrt.anchoredPosition = new Vector2(-Side, 24f);
            _hint.text = "H  help";

            // Help (H), centred.
            _helpPanel = Panel("Help", Vector2.zero, new Vector2(0.5f, 0.5f), Palette.FamilyKeyboard);
            _helpPanel.anchorMin = _helpPanel.anchorMax = _helpPanel.pivot = new Vector2(0.5f, 0.5f);
            _helpPanel.sizeDelta = new Vector2(1060f, 470f);
            _helpText = Text("Text", _helpPanel, new Vector2(30f, -24f), new Vector2(1000f, 430f), 22f, Palette.Text);
            _helpText.lineSpacing = 10f;
            _helpText.textWrappingMode = TextWrappingModes.Normal;
            _helpText.text = Help;
            _helpPanel.gameObject.SetActive(false);

            // MEASURING (an opaque screen while the bench runs behind it).
            var mp = new GameObject("Measuring", typeof(RectTransform));
            _measurePanel = (RectTransform)mp.transform;
            _measurePanel.SetParent(_root, false);
            _measurePanel.anchorMin = Vector2.zero;
            _measurePanel.anchorMax = Vector2.one;
            _measurePanel.offsetMin = _measurePanel.offsetMax = Vector2.zero;
            Img("Fill", _measurePanel, Vector2.zero, Vector2.zero, Palette.Background, stretch: true);
            TMP_Text m = Text("Text", _measurePanel, Vector2.zero, new Vector2(1400f, 200f), 54f, Palette.Accent, TextAlignmentOptions.Center);
            RectTransform mrt = m.rectTransform;
            mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0.5f, 0.5f);
            m.characterSpacing = 10f;
            m.text = "MEASURING";
            _measurePanel.gameObject.SetActive(false);
        }

        private RectTransform Panel(string name, Vector2 pos, Vector2 anchor, Color edge)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_root, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            Img("Border", rt, Vector2.zero, Vector2.zero, new Color(edge.r, edge.g, edge.b, 0.45f), stretch: true, inset: -2f);
            // Opaque: UI blends in linear light, so a see-through panel over the arena reads much brighter than its alpha.
            Img("Fill", rt, Vector2.zero, Vector2.zero, Palette.Background, stretch: true);
            return rt;
        }

        private static Image Img(string name, RectTransform parent, Vector2 pos, Vector2 size, Color color, bool stretch = false, float inset = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            if (stretch)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(inset, inset);
                rt.offsetMax = new Vector2(-inset, -inset);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TMP_Text Text(string name, RectTransform parent, Vector2 pos, Vector2 size, float fontSize, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }
    }
}
