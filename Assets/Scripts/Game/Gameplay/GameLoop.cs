using System;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The single owner of run state (Title → Select → Running ⇄ Paused, Running → Draft ⇄ Paused, Draft → Running,
    /// → Won/Lost → restart), the run's Wallet, <see cref="RunUpgrades"/>, <see cref="Loadout"/> (shields, bombs) and
    /// <see cref="Shop"/>. After each cleared wave (but the last) it cashes leftover SHIFT into $, heals, restocks
    /// shields/bombs, pays interest, then opens the between-waves screen (time stopped): draft a card, shop with $,
    /// and picking a card starts the next wave after a short get-ready beat. HUD, audio and feel subscribe to
    /// <see cref="StateChanged"/>.
    /// <para>Two modes (<see cref="Mode"/>): the story (9 waves, Σ on wave 10, a win) and endless (<see cref="EndlessRules"/>: waves
    /// until you fall, Σ every 10th). Every run keeps a <see cref="Score"/>; a finished run (not test mode) goes to
    /// <see cref="Records"/> (<see cref="LastRecord"/> says what it beat). A won story can carry on in endless
    /// (<see cref="ContinueInEndless"/>), build and all.</para>
    /// Restart reloads the scene; this class holds no statics, so nothing leaks between runs.
    /// </summary>
    public sealed class GameLoop : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private PowerUpSpawner powerUps;
        [SerializeField] private WaveDirector waves;
        [SerializeField] private CharacterRoster roster;
        [SerializeField] private bool autoStart;
        [SerializeField, Min(0f)] private float endScreenInputDelay = 0.6f;
        [Tooltip("Game seconds between clearing a wave and the draft screen opening (the CLEAR moment).")]
        [SerializeField, Min(0f)] private float draftDelay = 0.9f;

        private InputAction _pause, _restart, _testMode;
        private float _stateEnteredAt;
        private float _draftAt = float.MaxValue;
        private System.Random _draftRng = new System.Random(1);
        private readonly List<UpgradeDef> _offer = new List<UpgradeDef>();
        private bool _pausedFromDraft;
        private int _seenShieldCharges, _seenBombsPerWave;
        /// <summary>Bombs were unlocked when the build was last looked at (the unlock pays its bombs once).</summary>
        private bool _seenBombsUnlocked;
        /// <summary>Autosave: seconds of play toward the next bomb.</summary>
        private float _autosaveT;
        private int _normalKeys = -1;
        private bool _countsForRecords, _recorded;

        public RunState State { get; private set; } = RunState.Title;
        /// <summary>
        /// Story or endless. Milestone 12: the title only starts the story; endless is the story's win carried on
        /// (<see cref="ContinueInEndless"/>), or <see cref="StartEndlessRun"/> for tests and tools.
        /// </summary>
        public RunMode Mode { get; private set; } = RunMode.Story;
        /// <summary>
        /// Milestone 24: the regular mode, or HARD once it's unlocked (picked on character select; multipliers on the same
        /// content, wave by wave: <see cref="DifficultyRules"/>). The select screen always opens on the regular mode
        /// (<see cref="EnterSelect()"/>); RESTART keeps the run's. Set it before a run starts; the run keeps it (and CONTINUE
        /// IN ENDLESS). The sandbox and the LAB play FLAT.
        /// </summary>
        public Difficulty Difficulty
        {
            get => _difficulty;
            set
            {
                if (State != RunState.Title && State != RunState.Select) return;
                _difficulty = value;
            }
        }

        private Difficulty _difficulty = DifficultyRules.Default;
        public bool IsEndless => Mode == RunMode.Endless;
        /// <summary>This run's score so far (kills by wave, Σ kills); <see cref="ScoreNow"/> adds the $ held.</summary>
        public RunScore Score { get; private set; } = new RunScore();
        public int ScoreNow => Score.Total(Wallet != null ? Wallet.Money : 0);
        /// <summary>The score the run ended with (set on the end screen).</summary>
        public int FinalScore { get; private set; }
        /// <summary>What the finished run beat (only for runs that count: not test mode / sandbox).</summary>
        public RecordResult LastRecord { get; private set; }
        /// <summary>The finished run was written to <see cref="Records"/>.</summary>
        public bool RecordSubmitted => _recorded;
        /// <summary>The run carried on from a story win into endless.</summary>
        public bool ContinuedInEndless { get; private set; }
        public float RunTime { get; private set; }
        /// <summary>Sandbox started with T on the title: empty arena, debug hotkeys, clearing it doesn't win.</summary>
        public bool IsTestMode { get; private set; }
        /// <summary>The power-up sandbox (TEST MODE's LAB, milestone 12): a test-mode run with the card list and the live numbers.</summary>
        public bool IsLab { get; private set; }
        /// <summary>The run's counters for the results screen (damage taken by source, kills, money in and out, SHIFT, shots).</summary>
        public RunStats RunStats { get; private set; }
        /// <summary>Measures the build you have (the results screen's and the LAB's power numbers). Made on first use (views
        /// may ask before this loop's Awake has run).</summary>
        public BuildBench Bench => _bench != null ? _bench : (_bench = BuildBench.For(this));
        private BuildBench _bench;
        /// <summary>The build changed outside a pick (the LAB toggled, re-stacked or swapped it): views read it again.</summary>
        public event Action BuildChanged;
        public int EnemiesTotal => spawner != null ? spawner.TotalSpawned : 0;
        public Wallet Wallet { get; private set; }
        /// <summary>This run's upgrades and the stats they add up to (the player reads <see cref="RunUpgrades.Stats"/>).</summary>
        public RunUpgrades Upgrades { get; private set; }
        /// <summary>This run's shield charges and bombs (the player uses them).</summary>
        public Loadout Loadout { get; private set; }
        /// <summary>This run's shop: purchase counts (prices climb), rerolls this screen, HEAD START.</summary>
        public Shop Shop { get; private set; }
        /// <summary>The pause menu was opened from the between-waves screen (resume returns there).</summary>
        public bool PausedFromDraft => State == RunState.Paused && _pausedFromDraft;
        /// <summary>The cards on the between-waves screen (empty outside <see cref="RunState.Draft"/>, and once one is picked).</summary>
        public IReadOnlyList<UpgradeDef> Offer => _offer;
        /// <summary>
        /// Milestone 13: which between-waves screen is up (cards → shop → START WAVE). Meaningful in <see cref="RunState.Draft"/>
        /// (and while paused over it); it opens on <see cref="DraftStage.Cards"/>.
        /// </summary>
        public DraftStage Stage { get; private set; } = DraftStage.Cards;
        /// <summary>The screen changed (<see cref="Stage"/>); the state stays <see cref="RunState.Draft"/>.</summary>
        public event Action<DraftStage> StageChanged;
        /// <summary>The next wave as it will spawn (START WAVE's preview); null on a test-mode draft (no wave follows).</summary>
        public WavePreview NextWave { get; private set; }
        /// <summary>
        /// Milestone 17: a run opens on the START WAVE screen with its first wave previewed (every mode: the story, an endless run,
        /// a start straight at Σ), as before every other wave. Tests that want wave 1 at once (the old way) set it false; test
        /// mode and the LAB never open on it.
        /// </summary>
        public bool OpeningPreview { get; set; } = true;
        /// <summary>The screen up is the one before the run's first wave (no cards, no shop: START WAVE only).</summary>
        public bool IsOpeningScreen { get; private set; }

        /// <summary>The card picked on this between-waves screen (null before the pick, or when the offer was empty).</summary>
        public UpgradeDef PickedThisScreen { get; private set; }
        /// <summary>The wave whose clear opened the current draft (0 for a debug draft).</summary>
        public int DraftWave { get; private set; }
        /// <summary>What the last cleared wave paid out: unused SHIFT, interest and the heal.</summary>
        public int LastShiftPayout { get; private set; }
        /// <summary>How many SHIFT keys' worth of meter that payout was for ("+$9 · 3 unused SHIFT keys").</summary>
        public int LastUnusedKeys { get; private set; }
        public int LastInterest { get; private set; }
        public int LastHeal { get; private set; }
        /// <summary>Shields / bombs restocked after the last cleared wave (from upgrades).</summary>
        public int LastShieldRestock { get; private set; }
        public int LastBombRestock { get; private set; }
        public float DraftDelay { get => draftDelay; set => draftDelay = value; }
        /// <summary>The draft opens once the CLEAR moment has played (a wave is cleared, the screen is coming).</summary>
        public bool DraftPending => _draftAt < float.MaxValue;
        public PowerUpSpawner PowerUps => powerUps;
        public WaveDirector Waves => waves;
        public CharacterRoster Roster => roster;
        public int EnemiesRemaining => spawner != null ? spawner.AliveCount : 0;
        /// <summary>This wave's numbers (the HUD's "LEFT 5/12"): still to delete (broods' eggs included) / in the wave.</summary>
        public int WaveLeft => (spawner != null ? spawner.WaveLeft : 0) + (waves != null ? waves.PendingPushNumbers : 0);
        public int WaveTotal => (spawner != null ? spawner.WaveTotal : 0) + (waves != null ? waves.PendingPushNumbers : 0);
        public PlayerController Player => player;
        public EnemySpawner Spawner => spawner;

        public event Action<RunState> StateChanged;
        /// <summary>Leftover SHIFT was turned into $ (amount).</summary>
        public event Action<int> ShiftCashedOut;
        /// <summary>A card was taken from the draft (or granted by a debug tool).</summary>
        public event Action<UpgradeDef> UpgradeTaken;
        /// <summary>Something was bought in the shop (item, price paid).</summary>
        public event Action<ShopItem, int> Purchased;
        /// <summary>The cards on offer changed (a reroll).</summary>
        public event Action OfferChanged;
        /// <summary>
        /// The combo moment (a combo was picked: it plays as the next wave's get-ready beat starts): banner, flash, slow-mo,
        /// fanfare. Also <see cref="RevealCombo"/> for debug grants and screenshots.
        /// </summary>
        public event Action<UpgradeDef> ComboRevealed;
        /// <summary>The last combo revealed, and how many reveals this run.</summary>
        public UpgradeDef LastComboRevealed { get; private set; }
        public int ComboReveals { get; private set; }
        /// <summary>A combo was picked and its moment plays when the screen closes.</summary>
        public UpgradeDef PendingCombo => _pendingCombo;
        /// <summary>Combos that have been on offer this run (the codex marks them).</summary>
        public bool ComboSeen(string id) => id != null && _combosSeen.Contains(id);
        /// <summary>Shift+4: $ bombs paid this run.</summary>
        public int CashBombPaid { get; private set; }

        /// <summary>Slow-mo of the combo moment: time scale, real seconds held, real seconds easing back.</summary>
        public const float ComboSlowScale = 0.25f, ComboSlowHold = 0.55f, ComboSlowEase = 0.6f;

        private UpgradeDef _pendingCombo;
        private readonly HashSet<string> _combosSeen = new HashSet<string>();

        /// <summary>Set by the shell: while it returns true (e.g. options open), Esc doesn't toggle pause.</summary>
        public Func<bool> BlockPauseToggle;
        private bool _restarting;

        /// <summary>
        /// A retry asked for on the results screen (PLAY AGAIN / R): the reloaded scene starts a new run of this kind (a story
        /// run, or the sandbox again) with this letter at once instead of the title. The one thing carried across the reload, read once in <see cref="Start"/>.
        /// </summary>
        private static (RetryKind kind, LetterCharacter letter, Difficulty difficulty)? s_retry;

        private enum RetryKind { Story, TestMode, Lab }

        /// <summary>The run started straight from a retry (R on the end screen), not from the title.</summary>
        public bool StartedFromRetry { get; private set; }

        private void Awake()
        {
            Time.timeScale = 1f;
            BenchMode.Active = false; // a bench a scene reload cut short never leaves the next run quiet
            RunStats = new RunStats();
            Wallet = new Wallet { Ledger = RunStats.Money };
            Upgrades = new RunUpgrades();
            Upgrades.Taken += OnUpgradeTaken;
            Upgrades.Rebuilt += OnUpgradesRebuilt;
            if (player.TryGetComponent(out Weapon gun)) gun.Tally = RunStats;
            _ = Bench;
            Loadout = new Loadout();
            Shop = new Shop();
            player.Stats = Upgrades.Stats;
            player.Loadout = Loadout;
            player.WaveOver = () => waves.InBreak;
            spawner.Configure(player, Wallet);
            Wallet.Changed += (money, _) => UpdateWealth();
            _pause = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            _pause.AddBinding("<Gamepad>/select");
            _restart = new InputAction("Restart", InputActionType.Button, "<Keyboard>/r");
            _testMode = new InputAction("TestMode", InputActionType.Button, "<Keyboard>/t");
            if (powerUps != null) _normalKeys = powerUps.MaxActive;
        }

        /// <summary>The player's Damageable, found once (it can be gone before this loop is, on a scene unload).</summary>
        private Damageable _body;

        private void OnEnable()
        {
            _pause.Enable();
            _restart.Enable();
            _testMode.Enable();
            spawner.AllDefeated += OnFieldCleared;
            spawner.EnemyKilled += OnEnemyKilled;
            spawner.EnemySpawned += OnEnemySpawned;
            spawner.BossSpawned += OnBossSpawned;
            if (powerUps != null) powerUps.AnyCollected += OnKeyCollected;
            waves.AllCleared += Win;
            waves.WaveCleared += OnWaveCleared;
            waves.WaveStarted += OnWaveStarted;
            waves.WaveIncoming += OnWaveMusic;
            waves.WaveStarted += OnWaveMusic;
            player.Died += Lose;
            player.BombUsed += OnBombUsed;
            player.Shifted += OnPlayerShifted;
            spawner.EnemyHurt += OnEnemyHurt;
            if (_body == null) _body = player.GetComponent<Damageable>();
            Damageable body = _body;
            body.Damaged += OnPlayerHurt;
            body.Blocked += OnPlayerBlocked;
            body.Dodged += OnPlayerDodged;
            body.Glanced += OnPlayerShrugged;
            body.Resisted += OnPlayerShrugged;
        }

        private void OnDisable()
        {
            _pause.Disable();
            _restart.Disable();
            _testMode.Disable();
            spawner.AllDefeated -= OnFieldCleared;
            spawner.EnemyKilled -= OnEnemyKilled;
            spawner.EnemySpawned -= OnEnemySpawned;
            spawner.BossSpawned -= OnBossSpawned;
            if (Boss != null) Boss.StateChanged -= OnBossState;
            if (MiniBoss != null) MiniBoss.StateChanged -= OnMiniBossState;
            if (powerUps != null) powerUps.AnyCollected -= OnKeyCollected;
            waves.AllCleared -= Win;
            waves.WaveCleared -= OnWaveCleared;
            waves.WaveStarted -= OnWaveStarted;
            waves.WaveIncoming -= OnWaveMusic;
            waves.WaveStarted -= OnWaveMusic;
            player.Died -= Lose;
            player.BombUsed -= OnBombUsed;
            player.Shifted -= OnPlayerShifted;
            spawner.EnemyHurt -= OnEnemyHurt;
            Damageable body = _body;
            if ((object)body != null)
            {
                body.Damaged -= OnPlayerHurt;
                body.Blocked -= OnPlayerBlocked;
                body.Dodged -= OnPlayerDodged;
                body.Glanced -= OnPlayerShrugged;
                body.Resisted -= OnPlayerShrugged;
            }
        }

        // ---------- The run's counters (milestone 12: the results screen) ----------

        private void OnPlayerHurt(DamageInfo info) => RunStats.Took(info.From, info.Amount);
        private void OnPlayerBlocked(DamageInfo _) => RunStats.Blocked();
        private void OnPlayerDodged(DamageInfo _) => RunStats.Dodged();
        private void OnPlayerShrugged(DamageInfo _) => RunStats.Shrug();
        private void OnPlayerShifted(bool caps) => RunStats.Shifted(caps);
        private void OnEnemyHurt(EnemyController e, DamageInfo info)
        {
            // Σ swallowing its own summons (a phase change, its death) isn't your damage.
            if (info.From.Kind == SourceKind.Sigma) return;
            RunStats.Dealt(info.Amount, info.Hit, player.CapsLocked, Dealers.Current);
        }

        /// <summary>The wave a card picked now counts for: the one the between-waves screen leads into, else the one on.</summary>
        private int PickWave => State == RunState.Draft ? DraftWave + 1 : Mathf.Max(1, waves.CurrentWave);

        private void OnDestroy()
        {
            _pause.Dispose();
            _restart.Dispose();
            _testMode.Dispose();
            Time.timeScale = 1f;
        }

        private void Start()
        {
            player.ControlsEnabled = false;
            Set(RunState.Title);
            if (s_retry.HasValue)
            {
                (RetryKind kind, LetterCharacter letter, Difficulty difficulty) = s_retry.Value;
                s_retry = null;
                StartedFromRetry = true;
                Mode = RunMode.Story;
                _difficulty = difficulty;
                if (letter != null) player.SetCharacter(letter);
                if (kind == RetryKind.Lab) StartLab();
                else if (kind == RetryKind.TestMode) StartTestMode();
                else
                {
                    EnterSelect();
                    _difficulty = difficulty; // the mode you were on stays chosen
                }
                // 2026-11-30: PLAY AGAIN goes to PICK A LETTER (same difficulty), not straight into a run
                return;
            }
            if (autoStart) StartRun();
        }

        private void Update()
        {
            switch (State)
            {
                case RunState.Title:
                    // The title menu (ShellController) handles PLAY / OPTIONS; T is the test-mode shortcut.
                    if (_testMode.WasPressedThisFrame()) StartTestMode();
                    break;
                case RunState.Select:
                    if (_pause.WasPressedThisFrame()) Set(RunState.Title);
                    break;
                case RunState.Running:
                    RunTime += Time.deltaTime;
                    if (player.CapsLocked && !BenchMode.Active) RunStats.InCaps(Time.deltaTime);
                    TickAutosave(Time.deltaTime);
                    if (powerUps != null) powerUps.Paused = waves.InBreak;
                    // Any key or click skips Σ's intro once it has landed (and that press does nothing else).
                    if (BossIntroPlaying && AnySkipPressed() && SkipBossIntro()) break;
                    if (Time.time >= _draftAt) OpenDraft(DraftWave);
                    else if (_pause.WasPressedThisFrame()) Pause();
                    else if (_restart.WasPressedThisFrame()) Restart();
                    break;
                case RunState.Draft:
                    // Cards and shop input belong to DraftView. Esc opens the pause menu over it (resume comes back
                    // here); R is ignored so nobody fumbles a run away from the shop. Not while the codex is open over it.
                    if (_pause.WasPressedThisFrame() && !(BlockPauseToggle?.Invoke() ?? false)) Pause();
                    break;
                case RunState.Paused:
                    if (_pause.WasPressedThisFrame() && !(BlockPauseToggle?.Invoke() ?? false)) Resume();
                    else if (_restart.WasPressedThisFrame()) Restart();
                    break;
                case RunState.Won:
                case RunState.Lost:
                    // The results screen (UI/ResultsView) has the buttons (CONTINUE IN ENDLESS after a story win, PLAY AGAIN,
                    // TITLE) for Enter and clicks; R is PLAY AGAIN from anywhere on it.
                    if (GameClock.UnscaledTime - _stateEnteredAt < endScreenInputDelay) break;
                    if (_restart.WasPressedThisFrame()) Retry();
                    break;
            }
        }

        /// <summary>Test mode: an empty sandbox run for trying things out with the debug hotkeys (see DebugTools).</summary>
        public void StartTestMode()
        {
            if (State != RunState.Title && State != RunState.Select) return;
            IsTestMode = true;
            StartRun(spawnRoster: false);
        }

        /// <summary>
        /// Show the character-select screen (CharacterSelectView drives it) for a story run. Milestone 24: PLAY is always the
        /// 10-wave game; endless is the win screen's CONTINUE IN ENDLESS MODE (<see cref="ContinueInEndless"/>). A fresh endless
        /// run from the title is only there with OPTIONS ▸ UNLOCK ALL (the tester's switch).
        /// </summary>
        public void EnterSelect() => EnterSelect(RunMode.Story);

        public void EnterSelect(RunMode mode)
        {
            if (State != RunState.Title) return;
            Mode = mode;
            // Milestone 24: the menu always comes back on the regular mode (HARD is picked again each visit).
            _difficulty = DifficultyRules.Default;
            AudioService.Play(SfxId.UiClick);
            Set(RunState.Select);
        }

        /// <summary>
        /// TEST MODE's LAB (milestone 12): the power-up sandbox — a test-mode run in god mode where UI/LabView lists every card
        /// and combo to switch on and off, puts up targets and shows the live numbers.
        /// </summary>
        public void StartLab()
        {
            if (State != RunState.Title && State != RunState.Select) return;
            IsLab = true;
            StartTestMode();
            player.Damageable.GodMode = true;
        }

        /// <summary>
        /// Tests / tools: an endless run right away (no select screen), from <paramref name="startWave"/>. Nothing in the menus
        /// calls it any more (milestone 12).
        /// </summary>
        public void StartEndlessRun(int startWave = 1)
        {
            if (State != RunState.Title && State != RunState.Select) return;
            Mode = RunMode.Endless;
            StartRun(true, startWave);
        }

        /// <summary>Called by the select screen: become this letter and start.</summary>
        public void ChooseCharacter(LetterCharacter character)
        {
            if (State != RunState.Select && State != RunState.Title) return;
            player.SetCharacter(character);
            StartRun();
        }

        /// <summary>
        /// Begin play (from Title or Select). <paramref name="spawnRoster"/> false gives a sandbox: empty arena, no waves,
        /// no power-ups (tests); spawn things yourself, and clearing everything you spawned wins.
        /// </summary>
        public void StartRun(bool spawnRoster = true, int startWave = 1)
        {
            if (State != RunState.Title && State != RunState.Select) return;
            int seed = spawner.RunSeed();
            spawner.ResetRandom(seed);
            // Milestone 16: the engine's dice too (crits, damage rolls, effects), so a seeded run plays the same every time
            // (the soaks compare a run at 1x in the Editor with the same run fast in batch mode).
            UnityEngine.Random.InitState(seed);
            FxRandom.Seed(seed ^ 0x1F2E3D4C);
            _draftRng = new System.Random(seed ^ 0x2545F491);
            waves.HoldBetweenWaves = !IsTestMode; // story runs wait for the draft; test mode keeps its timer
            waves.Difficulty = spawner.Difficulty = IsTestMode ? Difficulty.Flat : _difficulty;
            if (IsTestMode) Mode = RunMode.Story;
            waves.Endless = Mode == RunMode.Endless && spawnRoster;
            _countsForRecords = spawnRoster && !IsTestMode;
            NewFastestBoss = false;
            _recorded = false;
            if (_countsForRecords && player.Character != null) Records.MarkPlayed(player.Character.letter);
            RunTime = 0f;
            player.ControlsEnabled = true;
            AudioService.Play(SfxId.UiClick);
            Set(RunState.Running); // before spawning, so wave-1 listeners see a live run
            if (spawnRoster)
            {
                bool opening = OpeningPreview && !IsTestMode && waves.HoldBetweenWaves;
                if (opening) waves.BeginHeld(seed, startWave);
                else waves.Begin(seed, startWave);
                // The keys come with the first wave (on the opening screen they'd shine through it from the empty arena).
                _keysSeed = seed ^ 0x5f3759df;
                if (powerUps != null && !opening) powerUps.Begin(player.transform, _keysSeed);
                if (opening) OpenOpeningScreen();
            }
        }

        /// <summary>
        /// Milestone 17: the run's first START WAVE screen (time stopped, the first wave previewed; wave 1's teaches the basics).
        /// START WAVE plays the get-ready beat and the wave, as after any other screen.
        /// </summary>
        private void OpenOpeningScreen()
        {
            _draftAt = float.MaxValue;
            _offer.Clear();
            Shop.NewScreen();
            Time.timeScale = 0f;
            player.ControlsEnabled = false;
            DraftWave = 0;
            NextWave = waves.PreviewNext();
            PickedThisScreen = null;
            IsOpeningScreen = true;
            Stage = DraftStage.Start;
            Set(RunState.Draft);
        }

        /// <summary>Open the pause menu: from a live run, or over the between-waves screen (time is already stopped).</summary>
        public void Pause()
        {
            if (BenchMode.Active) return; // the bench owns time while it measures
            if (State == RunState.Draft)
            {
                _pausedFromDraft = true;
                Set(RunState.Paused);
                return;
            }
            if (State != RunState.Running) return;
            _pausedFromDraft = false;
            Time.timeScale = 0f;
            player.ControlsEnabled = false;
            Set(RunState.Paused);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            if (_pausedFromDraft)
            {
                // Back to the same cards and shop: nothing is rerolled or lost.
                _pausedFromDraft = false;
                Set(RunState.Draft);
                return;
            }
            Time.timeScale = 1f;
            player.ControlsEnabled = !BossIntroPlaying;
            Set(RunState.Running);
        }

        /// <summary>Debug / tests / tools: start a story run straight at the boss wave (Σ, wave 10).</summary>
        public void StartBossRun()
        {
            if (State != RunState.Title && State != RunState.Select) return;
            Mode = RunMode.Story;
            StartRun(true, WavePlan.BossWave);
        }

        // ---------- Endless after a story win ----------

        /// <summary>The win screen can carry this run on into endless (a story win, not yet continued).</summary>
        public bool CanContinueEndless => State == RunState.Won && Mode == RunMode.Story && BossDefeated && !IsTestMode && _countsForRecords;

        /// <summary>
        /// CONTINUE IN ENDLESS on the story's win screen: the same run (build, $, HP, score) carries on as endless mode. The
        /// between-waves screen opens as after any wave (restock, interest), then waves 11, 12 … (Σ next returns at 20).
        /// </summary>
        public bool ContinueInEndless()
        {
            if (!CanContinueEndless) return false;
            if (Bench != null) Bench.Abort(); // still measuring behind the results: put the letter back first
            if (!waves.ContinueAsEndless()) return false;
            Mode = RunMode.Endless;
            ContinuedInEndless = true;
            _recorded = false; // the endless part gets its own record when it ends
            if (powerUps != null)
            {
                powerUps.MaxActive = _normalKeys > 0 ? _normalKeys : powerUps.MaxActive;
                powerUps.Resume();
            }
            Time.timeScale = 1f;
            AudioService.Play(SfxId.UiClick);
            Set(RunState.Running);
            PlayerStats stats = Upgrades.Stats;
            LastShiftPayout = 0;
            LastUnusedKeys = 0;
            LastHeal = 0;
            (LastShieldRestock, LastBombRestock) = Loadout.Restock(stats);
            LastInterest = Economy.Interest(Wallet.Money, stats);
            Wallet.Add(LastInterest, MoneySource.Interest);
            return OpenDraft(waves.CurrentWave);
        }

        // ---------- The boss ----------

        /// <summary>The boss of this run once it has appeared (null before; stays set after it dies).</summary>
        public SigmaBoss Boss { get; private set; }
        /// <summary>Its intro (or the subtotal's) is playing: your controls wait (the camera is looking at it).</summary>
        public bool BossIntroPlaying => Boss != null && Boss.State == SigmaState.Intro || MiniBossIntroPlaying;
        /// <summary>The subtotal's intro is playing.</summary>
        public bool MiniBossIntroPlaying => MiniBoss != null && MiniBoss.State == SigmaState.Intro;
        /// <summary>The Σ whose intro is playing now (the final one or the subtotal), or null.</summary>
        private SigmaBoss IntroBoss => MiniBossIntroPlaying ? MiniBoss : Boss != null && Boss.State == SigmaState.Intro ? Boss : null;

        // ---------- Milestone 21: the mini-Σ, THE SUBTOTAL ----------

        /// <summary>The subtotal of this run's latest mini-boss wave (null before; stays set after it dies). Not <see cref="Boss"/>.</summary>
        public SigmaBoss MiniBoss { get; private set; }
        /// <summary>Subtotals deleted this run, and how long the last fight took.</summary>
        public int MiniBossKills { get; private set; }
        public float MiniBossKillSeconds { get; private set; }
        /// <summary>The subtotal appeared (after <see cref="BossAppeared"/>, which the boss bar listens to for both).</summary>
        public event Action<SigmaBoss> MiniBossAppeared;
        /// <summary>Σ was deleted this run, and how long the fight took (game seconds from the end of its intro).</summary>
        public bool BossDefeated { get; private set; }
        public float BossKillSeconds { get; private set; }
        /// <summary>This run's kill of Σ beat <see cref="Records.FastestBoss"/>.</summary>
        public bool NewFastestBoss { get; private set; }
        /// <summary>Σ appeared (the HUD's bar and banner listen).</summary>
        public event Action<SigmaBoss> BossAppeared;
        /// <summary>Σs deleted this run (endless brings it back every 10th wave).</summary>
        public int BossKills { get; private set; }

        /// <summary>
        /// Any key, mouse button or pad button pressed this frame. Polled per control (not an "any key" action): a key held
        /// from before (WASD) would keep an any-key action down and swallow the next press.
        /// </summary>
        private static bool AnySkipPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
                foreach (UnityEngine.InputSystem.Controls.KeyControl k in kb.allKeys)
                    if (k != null && k.wasPressedThisFrame) return true;
            Mouse m = Mouse.current;
            if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
            Gamepad g = Gamepad.current;
            if (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame ||
                              g.buttonNorth.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) return true;
            return false;
        }

        /// <summary>A key or click during Σ's intro: skips the rest once <see cref="SigmaRules.IntroSkippableAfter"/> has played.</summary>
        public bool SkipBossIntro() => State == RunState.Running && IntroBoss != null && IntroBoss.TrySkipIntro();

        private void OnBossSpawned(EnemyController e)
        {
            if (e == null || e.Boss == null) return;
            if (e.Boss.IsMini)
            {
                // The subtotal: a boss bar and an intro like Σ's, but not this run's Σ (Boss, BossDefeated stay Σ's).
                if (MiniBoss != null) MiniBoss.StateChanged -= OnMiniBossState;
                MiniBoss = e.Boss;
                MiniBoss.StateChanged += OnMiniBossState;
                if (State == RunState.Running && MiniBoss.State == SigmaState.Intro) player.ControlsEnabled = false;
                if (powerUps != null) powerUps.MaxActive = SigmaRules.KeysOnField;
                BossAppeared?.Invoke(MiniBoss);
                MiniBossAppeared?.Invoke(MiniBoss);
                return;
            }
            if (Boss != null) Boss.StateChanged -= OnBossState;
            Boss = e.Boss;
            BossDefeated = false; // this one isn't (yet): endless brings it back
            Boss.StateChanged += OnBossState;
            if (State == RunState.Running && Boss.State == SigmaState.Intro) player.ControlsEnabled = false;
            if (powerUps != null) powerUps.MaxActive = SigmaRules.KeysOnField;
            BossAppeared?.Invoke(Boss);
        }

        private void OnBossState(SigmaState s)
        {
            switch (s)
            {
                case SigmaState.Fighting:
                    if (State == RunState.Running && !player.Damageable.IsDead) player.ControlsEnabled = true;
                    break;
                case SigmaState.Dead:
                    BossDefeated = true;
                    BossKills++;
                    BossKillSeconds = Boss != null ? Boss.FightSeconds : 0f;
                    // 2026-12-02: the quickest kill is a record of its own (story runs that count).
                    NewFastestBoss = _countsForRecords && !IsEndless && Records.SubmitBossKill(BossKillSeconds, waves.Difficulty);
                    // Its death plays out before the win: nothing can touch you meanwhile.
                    player.Damageable.GrantInvulnerability(SigmaRules.OutroSeconds + 3f);
                    break;
            }
        }

        private void OnMiniBossState(SigmaState s)
        {
            switch (s)
            {
                case SigmaState.Fighting:
                    if (State == RunState.Running && !player.Damageable.IsDead) player.ControlsEnabled = true;
                    break;
                case SigmaState.Dead:
                    MiniBossKills++;
                    MiniBossKillSeconds = MiniBoss != null ? MiniBoss.FightSeconds : 0f;
                    player.Damageable.GrantInvulnerability(SigmaProfile.Subtotal.OutroSeconds + 1.5f);
                    break;
            }
        }

        /// <summary>
        /// Between waves: keys vanish and leftover SHIFT is cashed into $ (the meter empties, so nobody banks power
        /// across rounds), HP is patched up, interest is paid; then the draft opens after <see cref="DraftDelay"/>.
        /// </summary>
        private void OnWaveCleared(int wave)
        {
            if (powerUps != null) powerUps.ClearAll();
            PlayerStats stats = Upgrades.Stats;
            bool more = wave < waves.TotalWaves;
            LastShiftPayout = LastInterest = LastHeal = LastUnusedKeys = 0;
            if (more)
            {
                // Only the meter you hadn't spent pays (a SHIFT or CAPS LOCK still running when the wave ends pays nothing).
                float unused = player.UnusedShift;
                LastUnusedKeys = Economy.KeysWorth(unused, player.Character != null ? player.Character.shiftPerPickup : ShiftRules.KeyMeter);
                LastShiftPayout = Economy.ShiftPayout(unused, stats);
                if (LastShiftPayout > 0)
                {
                    int plain = Mathf.Min(LastShiftPayout, Economy.ShiftPayout(unused, null));
                    Wallet.Add(plain, MoneySource.UnusedShift);
                    Wallet.Add(LastShiftPayout - plain, MoneySource.Upgrades);
                    ShiftCashedOut?.Invoke(LastShiftPayout);
                }
            }
            player.ResetShift();
            LastShieldRestock = LastBombRestock = 0;
            if (player.Damageable.Health.Current > 0)
                LastHeal = player.Damageable.Health.Heal(HealBetweenWaves + Mathf.Max(0, stats.RegenPerWave));
            if (!more) return;
            (LastShieldRestock, LastBombRestock) = Loadout.Restock(stats);
            LastInterest = Economy.Interest(Wallet.Money, stats);
            Wallet.Add(LastInterest, MoneySource.Interest);
            if (waves.AwaitingContinue)
            {
                DraftWave = wave;
                _draftAt = Time.time + draftDelay;
            }
        }

        /// <summary>HP patched up after each cleared wave, so a long run is a climb rather than pure attrition.</summary>
        public const int HealBetweenWaves = PlayerHp.HealBetweenWaves;

        /// <summary>The letter as the draft sees it: what kind of moveset, and what it has built in.</summary>
        public UpgradeFor DraftCharacter => player.Character == null ? UpgradeFor.Shooter : player.Character.moveset switch
        {
            MovesetKind.Roller => UpgradeFor.Roller,
            MovesetKind.Turret => UpgradeFor.Turret,
            _ => UpgradeFor.Shooter,
        };

        private IEnumerable<string> Innate()
        {
            // The O's shift already sends a shockwave: it counts as owning Carriage Return.
            if (player.Character != null && player.Character.shiftRipple) yield return "carriage_return";
        }

        /// <summary>The draft as it stands: what you own, your letter, and the wave it leads into (0 for a debug draft).</summary>
        public DraftContext CurrentDraftContext() => Upgrades.Context(DraftCharacter, Innate(), DraftWave > 0 ? DraftWave + 1 : 0);

        /// <summary>
        /// Open the between-waves screen: roll 3 cards, stop time, hand input to the draft view. Called by the wave flow
        /// (and by DebugTools in test mode, where <paramref name="wave"/> is 0). Returns false if not in a live run.
        /// </summary>
        public bool OpenDraft(int wave = 0)
        {
            _draftAt = float.MaxValue;
            if (State != RunState.Running) return false;
            DraftWave = wave;
            _offer.Clear();
            // Spare cards top up the offer when the pool is spent (long endless runs): always three cards.
            _offer.AddRange(UpgradeDraft.Offer(UpgradeCatalog.All, CurrentDraftContext(), _draftRng, UpgradeDraft.DefaultCount, null,
                UpgradeCatalog.Fallbacks));
            NoteCombosSeen();
            Shop.NewScreen();
            ClearShots();
            Time.timeScale = 0f;
            player.ControlsEnabled = false;
            AudioService.Play(SfxId.FormUp, 0.8f, 0f);
            // The next wave is decided now (and spawns exactly so): START WAVE previews it.
            NextWave = waves.AwaitingContinue ? waves.PreviewNext() : null;
            PickedThisScreen = null;
            Stage = DraftStage.Cards;
            Set(RunState.Draft);
            return true;
        }

        /// <summary>
        /// Take card <paramref name="index"/> of the offer (the card screen only) and move on to the shop. Milestone 13: the
        /// wave no longer starts here; the shop and START WAVE follow (<see cref="LeaveShop"/>, <see cref="StartNextWave"/>).
        /// </summary>
        public bool PickUpgrade(int index)
        {
            if (State != RunState.Draft || Stage != DraftStage.Cards || index < 0 || index >= _offer.Count) return false;
            UpgradeDef def = _offer[index];
            Upgrades.Take(def);
            AudioService.Play(SfxId.PowerUp, 1f, 0f);
            if (def.IsCombo) _pendingCombo = def; // its moment plays as the wave starts
            PickedThisScreen = def;
            _offer.Clear();
            OfferChanged?.Invoke();
            SetStage(DraftStage.Shop);
            return true;
        }

        /// <summary>Leave the card screen without a card (only when the offer is empty): on to the shop.</summary>
        public bool SkipDraft()
        {
            if (State != RunState.Draft || Stage != DraftStage.Cards || _offer.Count > 0) return false;
            SetStage(DraftStage.Shop);
            return true;
        }

        /// <summary>Done shopping: START WAVE with the next wave's preview (a test-mode draft goes straight back to the sandbox).</summary>
        public bool LeaveShop()
        {
            if (State != RunState.Draft || Stage != DraftStage.Shop) return false;
            if (NextWave == null) CloseDraft();
            else SetStage(DraftStage.Start);
            return true;
        }

        /// <summary>From START WAVE back to the shop (nothing is lost: the wave waits).</summary>
        public bool BackToShop()
        {
            if (State != RunState.Draft || Stage != DraftStage.Start || IsOpeningScreen) return false;
            SetStage(DraftStage.Shop);
            return true;
        }

        /// <summary>START WAVE: close the between-waves screens and start the next wave (the shop or START WAVE; not before a pick).</summary>
        public bool StartNextWave()
        {
            if (State != RunState.Draft || Stage == DraftStage.Cards) return false;
            CloseDraft();
            return true;
        }

        /// <summary>
        /// Tests and bots: the whole between-waves sequence in one go: pick card <paramref name="index"/> (or skip an empty
        /// offer), leave the shop, start the wave. False if the card can't be picked.
        /// </summary>
        public bool PickAndStart(int index = 0)
        {
            if (State != RunState.Draft) return false;
            if (Stage == DraftStage.Cards && !(_offer.Count == 0 ? SkipDraft() : PickUpgrade(index))) return false;
            if (Stage == DraftStage.Shop) LeaveShop();
            if (State == RunState.Draft && Stage == DraftStage.Start) StartNextWave();
            return true;
        }

        private void SetStage(DraftStage stage)
        {
            if (Stage == stage) return;
            Stage = stage;
            AudioService.Play(SfxId.UiClick, 0.6f, 0f);
            StageChanged?.Invoke(stage);
        }

        private int _keysSeed;

        private void CloseDraft()
        {
            if (IsOpeningScreen && powerUps != null) powerUps.Begin(player.transform, _keysSeed);
            IsOpeningScreen = false;
            _offer.Clear();
            NextWave = null;
            Stage = DraftStage.Cards;
            Time.timeScale = 1f;
            player.ControlsEnabled = true;
            if (Shop.ConsumeHeadStart()) player.FillShift(ShopCatalog.HeadStartMeter);
            Set(RunState.Running);
            // Before the boss: a calm beat (long enough for a combo's moment to play before Σ's intro takes the screen).
            waves.BossGetReadySeconds = _pendingCombo != null ? 2.7f : 0.6f;
            waves.Continue(); // the get-ready beat, then the wave
            if (_pendingCombo != null)
            {
                UpgradeDef combo = _pendingCombo;
                _pendingCombo = null;
                RevealCombo(combo);
            }
        }

        /// <summary>
        /// The combo moment: a fanfare, a big shake, slow motion, the HUD's gold banner and flash ("COMBO: FIRESTORM") and a
        /// burst of gold off your letter. Plays as the next wave's get-ready beat starts after picking a combo; call it
        /// directly after a debug grant (or for a screenshot).
        /// </summary>
        public void RevealCombo(UpgradeDef combo)
        {
            if (combo == null || State != RunState.Running) return;
            LastComboRevealed = combo;
            ComboReveals++;
            AudioService.Play(SfxId.Combo, 1f, 0f);
            Feel.FeelService.Shake(1.1f);
            Feel.FeelService.SlowMo(ComboSlowScale, ComboSlowHold, ComboSlowEase);
            if (player.Combos != null) player.Combos.Celebrate(combo);
            ComboRevealed?.Invoke(combo);
        }

        private void NoteCombosSeen()
        {
            foreach (UpgradeDef d in _offer)
                if (d.IsCombo) _combosSeen.Add(d.Id);
        }

        // ---------- The shop (between-waves screen) ----------

        /// <summary>What the till sees right now: $, HP, shields, bombs, whether there are cards to reroll.</summary>
        public ShopContext CurrentShopContext()
        {
            Health h = player.Damageable.Health;
            PlayerStats s = Upgrades.Stats;
            return new ShopContext
            {
                Money = Wallet.Money,
                Hp = h != null ? h.Current : 0,
                MaxHp = h != null ? h.Max : 0,
                Shields = Loadout.Shields,
                ShieldCap = Loadout.ShieldCap(s),
                Bombs = Loadout.Bombs,
                BombCap = Loadout.BombCap(s),
                HasCards = _offer.Count > 0,
                // Endless inflation: the screen before wave N prices for N.
                PriceMul = IsEndless ? EndlessRules.PriceMul(waves.CurrentWave + 1) : 1f,
            };
        }

        /// <summary>
        /// Price and availability of a shop item now. Milestone 13: REROLL belongs to the card screen, everything else to the
        /// shop screen; Closed anywhere else (and outside the between-waves screens).
        /// </summary>
        public ShopVerdict CheckShop(ShopItem item)
        {
            bool open = State == RunState.Draft && (item == ShopItem.Reroll ? Stage == DraftStage.Cards : Stage == DraftStage.Shop);
            return open ? Shop.Check(item, CurrentShopContext(), Upgrades.Stats)
                : new ShopVerdict(item, Shop.PriceOf(item, Upgrades.Stats), ShopBlock.Closed, "CLOSED");
        }

        /// <summary>
        /// Buy a shop item (only on the between-waves screen): pays, applies the effect (PATCH heals 30, +10 MAX HP, a
        /// SHIELD charge, a BOMB, HEAD START for the next wave, or REROLL the cards) and raises <see cref="Purchased"/>.
        /// Returns the verdict: <see cref="ShopVerdict.CanBuy"/> false (and nothing changes) if it can't be bought.
        /// </summary>
        public ShopVerdict Buy(ShopItem item)
        {
            ShopVerdict closed = CheckShop(item);
            if (closed.Block == ShopBlock.Closed && closed.Reason == "CLOSED") return closed;
            PlayerStats s = Upgrades.Stats;
            ShopVerdict v = Shop.TryBuy(item, CurrentShopContext(), s);
            if (!v.CanBuy)
            {
                AudioService.Play(SfxId.Deny, 0.8f, 0f);
                return v;
            }
            Wallet.TrySpend(v.Price, item);
            switch (item)
            {
                case ShopItem.Patch:
                    player.Damageable.Health.Heal(ShopCatalog.PatchHeal);
                    break;
                case ShopItem.MaxHp:
                    s.MaxHpAdd += ShopCatalog.MaxHpGain;
                    player.ApplyStats(); // raising max heals the gain
                    break;
                case ShopItem.Shield:
                    Loadout.AddShields(1, s);
                    break;
                case ShopItem.Bomb:
                    Loadout.AddBombs(1, s);
                    break;
                case ShopItem.Reroll:
                    RerollOffer();
                    break;
                case ShopItem.HeadStart:
                    break; // armed by the shop; paid out when the next wave starts (CloseDraft)
            }
            AudioService.Play(SfxId.Buy, 1f, 0.03f);
            Purchased?.Invoke(item, v.Price);
            return v;
        }

        // ---------- Milestone 27: power-up levels in the shop ----------

        /// <summary>A power-up's level was bought (the card, the price paid).</summary>
        public event Action<UpgradeDef, int> LevelBought;

        /// <summary>The power-ups whose next level the shop sells now, in pick order (<see cref="ShopLevels.Offers"/>).</summary>
        public List<UpgradeDef> LevelOffers(int most = int.MaxValue) => ShopLevels.Offers(Upgrades, DraftCharacter, most);

        /// <summary>Price and availability of <paramref name="card"/>'s next level (Closed outside the shop screen).</summary>
        public LevelVerdict CheckLevel(UpgradeDef card)
        {
            int have = card != null ? Upgrades.StackOf(card.Id) : 0;
            LevelVerdict v = ShopLevels.Check(card, have, CurrentShopContext(), Upgrades.Stats);
            bool open = State == RunState.Draft && Stage == DraftStage.Shop;
            return open ? v : new LevelVerdict(card, have, v.Price, ShopBlock.Closed, "CLOSED");
        }

        /// <summary>Buy <paramref name="card"/>'s next level (the shop screen only): pays and takes the level (<see cref="UpgradeLevels"/>).</summary>
        public LevelVerdict BuyLevel(UpgradeDef card)
        {
            LevelVerdict closed = CheckLevel(card);
            if (closed.Block == ShopBlock.Closed) return closed;
            LevelVerdict v = Shop.TryBuyLevel(card, Upgrades.StackOf(card.Id), CurrentShopContext(), Upgrades.Stats);
            if (!v.CanBuy)
            {
                AudioService.Play(SfxId.Deny, 0.8f, 0f);
                return v;
            }
            Wallet.TrySpend(v.Price, ShopItem.Level);
            Upgrades.Take(card);
            AudioService.Play(SfxId.Buy, 1f, 0.03f);
            AudioService.Play(SfxId.PowerUp, 0.6f, 0f);
            LevelBought?.Invoke(card, v.Price);
            return v;
        }

        /// <summary>Tests, recordings, the console: buy a level by card id.</summary>
        public bool BuyLevel(string id) => UpgradeCatalog.TryGet(id, out UpgradeDef d) && BuyLevel(d).CanBuy;

        /// <summary>REROLL from the shop: three new cards (avoiding the current ones while the pool allows).</summary>
        public bool Reroll() => Buy(ShopItem.Reroll).CanBuy;

        private void RerollOffer()
        {
            var old = new List<UpgradeDef>(_offer);
            _offer.Clear();
            _offer.AddRange(UpgradeDraft.Offer(UpgradeCatalog.All, CurrentDraftContext(), _draftRng, UpgradeDraft.DefaultCount, old,
                UpgradeCatalog.Fallbacks));
            NoteCombosSeen();
            OfferChanged?.Invoke();
        }

        /// <summary>Debug / tests / screenshots: replace the cards on the between-waves screen with these (unknown ids skipped).</summary>
        public bool DebugSetOffer(params string[] ids)
        {
            if (State != RunState.Draft || Stage != DraftStage.Cards || ids == null) return false;
            _offer.Clear();
            foreach (string id in ids)
                if (UpgradeCatalog.TryGet(id, out UpgradeDef d) && !_offer.Contains(d)) _offer.Add(d);
            NoteCombosSeen();
            OfferChanged?.Invoke();
            return true;
        }

        /// <summary>Debug / tests: give an upgrade by id right now (counts as a pick). False if unknown or maxed.</summary>
        public bool GrantUpgrade(string id) => UpgradeCatalog.TryGet(id, out UpgradeDef def) && Upgrades.Take(def);

        private void OnUpgradeTaken(UpgradeDef def)
        {
            // Spare Change: a spare card that pays (stats can't hold money).
            if (def.CashGrant > 0) Wallet.Add(def.CashGrant, MoneySource.Cards);
            RunStats.Picked(def.Id, PickWave);
            // The codex remembers what you've ever picked (real runs only: the sandbox would spoil it).
            if (_countsForRecords) Discoveries.Discover(def.Id);
            player.ApplyStats();
            CatchUpLoadout(Upgrades.Stats);
            UpdateWealth();
            UpgradeTaken?.Invoke(def);
        }

        /// <summary>
        /// The LAB re-stacked or swapped the build (<see cref="RunUpgrades.Rebuilt"/>): max HP and size catch up, shields and
        /// bombs follow their new caps, and the views hear about it.
        /// </summary>
        private void OnUpgradesRebuilt()
        {
            player.ApplyStats();
            CatchUpLoadout(Upgrades.Stats);
            UpdateWealth();
            BuildChanged?.Invoke();
        }

        /// <summary>
        /// Per-wave shields and bombs from a new upgrade arrive now, not a wave late; unlocking bombs (milestone 14: Ctrl+Alt+Del,
        /// or any card of its branch) hands over <see cref="Loadout.UnlockBombs"/> at once. Locked again (the LAB took it away):
        /// the bombs go too.
        /// </summary>
        private void CatchUpLoadout(PlayerStats s)
        {
            if (s.ShieldCharges > _seenShieldCharges) Loadout.AddShields(s.ShieldCharges - _seenShieldCharges, s);
            if (s.BombsUnlocked && !_seenBombsUnlocked)
            {
                Loadout.AddBombs(Loadout.UnlockBombs, s);
                BombsUnlockedAt = RunTime;
            }
            else if (!s.BombsUnlocked && _seenBombsUnlocked) Loadout.ClearBombs();
            if (s.BombsUnlocked && s.BombsPerWave > _seenBombsPerWave) Loadout.AddBombs(s.BombsPerWave - _seenBombsPerWave, s);
            _seenShieldCharges = s.ShieldCharges;
            _seenBombsPerWave = s.BombsPerWave;
            _seenBombsUnlocked = s.BombsUnlocked;
        }

        /// <summary>When this run's bombs were unlocked (run seconds; -1 = still locked).</summary>
        public float BombsUnlockedAt { get; private set; } = -1f;

        /// <summary>Bombs Autosave has handed back this run.</summary>
        public int AutosavedBombs { get; private set; }

        /// <summary>Autosave: while a wave is on and your pockets have room, a bomb comes back every so often.</summary>
        private void TickAutosave(float dt)
        {
            PlayerStats s = Upgrades.Stats;
            if (s.BombRechargeSeconds <= 0f || !s.BombsUnlocked || BenchMode.Active || waves.InBreak) return;
            if (Loadout.Bombs >= Loadout.BombCap(s))
            {
                _autosaveT = 0f;
                return;
            }
            _autosaveT += dt;
            if (_autosaveT < s.BombRechargeSeconds) return;
            _autosaveT = 0f;
            if (Loadout.AddBombs(1, s) <= 0) return;
            AutosavedBombs++;
            Feel.FeelService.Pop((Vector2)player.transform.position + Vector2.up * 1.1f, "+1 BOMB  SAVED", Palette.Accent, 0.85f);
            AudioService.Play(SfxId.PowerUp, 0.5f, 0.05f);
        }

        /// <summary>Midas Touch: the damage bonus follows the $ you hold (every change to the wallet).</summary>
        private void UpdateWealth()
        {
            if (Upgrades == null || Wallet == null) return;
            Upgrades.Stats.WealthBonus = Economy.MidasBonus(Wallet.Money, Upgrades.Stats);
        }

        /// <summary>Shift+4: once the blast has rolled out, the bomb pays for every shot it erased and every number it hit.</summary>
        private void OnBombUsed(Vector2 at)
        {
            PlayerStats s = Upgrades.Stats;
            if (!s.Has(Combo.CashBomb)) return;
            int erased = player.LastBombErased;
            ShiftRipple blast = player.LastBomb;
            ComboEffects.After(0.45f, () =>
            {
                // The blast has finished (and destroyed itself) by now: read what it hit straight off the object.
                int pay = Economy.CashBombPayout(erased, !ReferenceEquals(blast, null) ? blast.HitCount : 0, s);
                if (pay <= 0 || State == RunState.Lost) return;
                Wallet.Add(pay, MoneySource.CashBomb);
                CashBombPaid += pay;
                Vector2 p = player.transform.position;
                Feel.FeelService.Pop(p + Vector2.up * 1.1f, $"+${pay}", Palette.Coin, 1.3f);
                Feel.FeelService.Burst(p, Palette.Coin, 16, 8f);
                AudioService.Play(SfxId.Cash, 0.8f, 0.03f);
            });
        }

        /// <summary>Shots in flight don't carry over into the next wave (or hit you while you shop).</summary>
        private static void ClearShots()
        {
            foreach (Projectile p in new List<Projectile>(Projectile.Active))
                if (p != null) Destroy(p.gameObject);
        }

        /// <summary>
        /// A number was deleted: Run-On / Paragraph (the player counts it), and Drop Cap may leave a SHIFT key where it died
        /// (not for the last one: the wave is over).
        /// </summary>
        private void OnEnemyKilled(EnemyController e)
        {
            if (State != RunState.Running || e == null) return;
            if (e.IsMiniBoss) Score.AddMiniBoss(e.BossScaling.Level);
            else if (e.IsBoss) Score.AddBoss(e.BossScaling.Level);
            else Score.AddKill(Mathf.Max(1, waves.CurrentWave));
            if (e.LastHitFrom.Kind != SourceKind.Sigma) RunStats.Killed(e.KillKey); // not the summons Σ takes back
            Vector2 at = e.transform.position;
            player.NotifyKill(at);
            PlayerStats s = Upgrades.Stats;
            // (Milestone 14: Midas' kill coins and Shift+4's bomb for every 25 kills went with the combos' stat bundles.)
            // Drop Cap, and affixed numbers (more often with Bounty Hunter), may leave a key.
            float drop = AffixRules.KeyDropChance(s.KeyDropChance, e.Affixes, s.AffixKeyDrop);
            if (drop > 0f && powerUps != null && spawner.AliveCount > 0 && UnityEngine.Random.value < drop)
            {
                powerUps.SpawnDrop(at);
                KeyDrops++;
            }
        }

        /// <summary>Keys dropped by deleted numbers this run (tests).</summary>
        public int KeyDrops { get; private set; }

        /// <summary>Affixes that have appeared on the field this run (each is introduced once, see <see cref="AffixIntroduced"/>).</summary>
        public EnemyAffix AffixesSeen { get; private set; }

        /// <summary>
        /// An affix appeared for the first time this run (one call per affix): the HUD shows its intro toast
        /// ("NEW: FROST · its hits slow you").
        /// </summary>
        public event Action<EnemyAffix> AffixIntroduced;

        private void OnEnemySpawned(EnemyController e)
        {
            if (e == null) return;
            EnemyAffix fresh = e.Affixes & ~AffixesSeen;
            if (fresh == EnemyAffix.None) return;
            AffixesSeen |= fresh;
            foreach (EnemyAffix a in AffixRules.Each(fresh)) AffixIntroduced?.Invoke(a);
        }

        /// <summary>Master Key: every key you grab pays $.</summary>
        private void OnKeyCollected(PowerUp key, IPowerUpCollector by)
        {
            if (!(by is PlayerController)) return;
            RunStats.KeyCollected();
            if (Upgrades.Stats.KeyGold <= 0) return;
            int pay = Economy.KeyReward(Upgrades.Stats);
            if (pay <= 0) return;
            Wallet.Add(pay, MoneySource.KeyGold);
            Feel.FeelService.Pop((Vector2)player.transform.position + Vector2.up * 0.9f, $"+${pay}", Palette.Coin, 0.7f);
        }

        /// <summary>Every level has its own loop, from its get-ready beat. A boss wave keeps the last one until the boss track.</summary>
        private void OnWaveMusic(int wave)
        {
            if (!waves.IsBossWave(wave)) AudioService.SetWaveMusic(wave);
        }

        private void OnWaveStarted(int wave)
        {
            // Endless past the story: every hit on you is worth more each wave.
            player.EnemyDamageMul = (IsEndless ? EndlessRules.DamageMul(wave) : 1f) * DifficultyRules.DamageMul(waves.Difficulty, wave);
            if (wave > 1 && player.Moveset is TurretMoveset turrets) turrets.ClearForNewWave();
            if (powerUps == null) return;
            // SYMBOL RUSH: every number is a symbol already, but the keys are still yours.
            powerUps.FeedSymbols = waves.CurrentTheme == WaveTheme.SymbolRush;
            // After an endless Σ the field holds its usual keys again.
            if (!waves.BossWaveNow && _normalKeys > 0) powerUps.MaxActive = _normalKeys;
            if (wave > 1) powerUps.Refill();
        }

        private void OnFieldCleared()
        {
            if (!waves.IsRunning && !IsTestMode) Win(); // sandbox runs end when everything spawned is gone
        }

        public void Win()
        {
            if (State != RunState.Running) return;
            _draftAt = float.MaxValue;
            player.ControlsEnabled = false;
            if (powerUps != null) powerUps.Stop();
            waves.Stop();
            SubmitRecord(true);
            AudioService.Play(SfxId.Win, 1f, 0f);
            Set(RunState.Won);
        }

        public void Lose()
        {
            if (State != RunState.Running) return;
            _draftAt = float.MaxValue;
            player.ControlsEnabled = false;
            if (powerUps != null) powerUps.Stop();
            SubmitRecord(false);
            waves.Stop();
            AudioService.PlayDeathMusic();
            AudioService.Play(SfxId.Lose, 1f, 0f);
            Set(RunState.Lost);
        }

        /// <summary>The end of a run that counts: its score, and the records it beat (before the end screen reads them).</summary>
        private void SubmitRecord(bool won)
        {
            FinalScore = ScoreNow;
            LastRecord = default;
            if (!_countsForRecords || _recorded) return;
            _recorded = true;
            char letter = player.Character != null ? player.Character.letter : '\0';
            LastRecord = Records.Submit(new RunSummary(Mode, letter, waves.CurrentWave, RunTime, FinalScore, won, waves.Difficulty));
        }

        /// <summary>The results screen's PLAY AGAIN (and R) can start a new run right away (any finished run).</summary>
        public bool CanRetry => State == RunState.Lost || State == RunState.Won;

        /// <summary>
        /// RESTART / R on the results screen: reload and start a new STORY run at once with the same letter in the same mode
        /// (regular or HARD; after an endless run too: endless comes from a story win). The sandbox goes again as itself (test
        /// mode, the LAB).
        /// </summary>
        public void Retry()
        {
            if (!CanRetry || _restarting) return;
            s_retry = (IsLab ? RetryKind.Lab : IsTestMode ? RetryKind.TestMode : RetryKind.Story, player.Character, _difficulty);
            Restart();
        }

        /// <summary>The results screen's TITLE: reload to the title.</summary>
        public void ToTitle() => Restart();

        public void Restart()
        {
            if (_restarting) return;
            _restarting = true;
            Time.timeScale = 1f;
            string scene = gameObject.scene.name;
            if (UI.ScreenFader.Instance != null) UI.ScreenFader.Instance.FadeOutThen(() => SceneManager.LoadScene(scene));
            else SceneManager.LoadScene(scene);
        }

        private void Set(RunState s)
        {
            State = s;
            _stateEnteredAt = GameClock.UnscaledTime;
            // The music quietens for the between-waves screens; a pause keeps whichever level it had.
            if (s != RunState.Paused) AudioService.SetMusicDucked(s == RunState.Draft);
            StateChanged?.Invoke(s);
        }
    }
}
