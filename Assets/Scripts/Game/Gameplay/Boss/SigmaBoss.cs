using System;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameOff.Game.Gameplay
{
    /// <summary>Where Σ's fight is: its intro, a phase, a phase change, dead.</summary>
    public enum SigmaState { Intro, Fighting, Transition, Dead }

    /// <summary>
    /// The final boss Σ "THE SUM" (milestone 15 rework; design: docs/BOSS_SIGMA.md): the fight on top of an
    /// <see cref="EnemyController"/> made big by <see cref="EnemyController.InitBoss"/> (so every upgrade, element, combo and
    /// affix rule works on it as on a number). Rules, numbers and placement are <see cref="SigmaRules"/>; this runs them.
    /// <list type="bullet">
    /// <item><b>Shelled or open</b>: during its big moves the SHIELDED hexagon sits round it, big, and your shots bounce off;
    /// between them it's open and every hit lands in full (<see cref="SigmaRules.Shelled"/>).</item>
    /// <item><b>Phase 1, ADD</b>: "3 + 7 = 10", star volleys, the race for a big SHIFT key (win it and it reels; lose it and
    /// it SHIFTs: its signature), a strikethrough sweep with one gap.</item>
    /// <item><b>Phase 2, GATHER</b>: dark SHIFT keys drift in from the walls; each it absorbs adds to the total over its head;
    /// the total breaks into a sum and those numbers come out; shoot the keys and they come to you, freed. Blades, the dash.</item>
    /// <item><b>Phase 3, PAGE</b> (enraged, Swift): teleports, + turrets on the walls, highlighted boxes that burn, the
    /// signature on its loop.</item>
    /// <item><b>Phase 4, DIVIDE</b>: three copies linked by beams drift apart and back; delete them all to delete it.</item>
    /// <item><b>The signature</b>: it plucks a ring digit, does a boss-sized version of its symbol's power, throws other ring
    /// digits out as numbers and SHIFT keys after them (<c>SigmaBoss.Signature.cs</c>).</item>
    /// </list>
    /// Partial: this file is the state, damage, shell, the move runner, intro, phase changes, death and the look; the moves
    /// live in SigmaBoss.Attacks / .Add / .Gather / .Page / .Divide / .Signature.
    /// </summary>
    public sealed partial class SigmaBoss : SymbolAbility
    {
        private const float MuzzleRadius = 1.45f;
        private const int TracePoints = 12;

        /// <summary>The Σ on the field (null when there is none).</summary>
        public static SigmaBoss Current { get; private set; }

        public SigmaState State { get; private set; } = SigmaState.Intro;
        /// <summary>1-4 (it changes at the start of a phase change's roar).</summary>
        public int Phase { get; private set; } = 1;
        /// <summary>The move it's on (see <see cref="SigmaRules.Loop"/>).</summary>
        public SigmaAct Act { get; private set; } = SigmaAct.Summon;
        public SigmaScaling Scaling => Enemy != null ? Enemy.BossScaling : SigmaScaling.Story;
        public EnemyController Body => Enemy;
        /// <summary>Σ's own HP (while divided, its copies hold it: see <see cref="Hp"/>).</summary>
        public int BodyHp => Enemy != null && Enemy.Damageable.Health != null ? Enemy.Damageable.Health.Current : 0;
        /// <summary>What's left of it: its HP, or while divided the sum of its copies'.</summary>
        public int Hp => Divided ? CopiesHp : BodyHp;
        public int MaxHp => Enemy != null && Enemy.Damageable.Health != null ? Enemy.Damageable.Health.Max : 1;
        public float HpFraction => MaxHp > 0 ? Mathf.Clamp01((float)Hp / MaxHp) : 0f;
        /// <summary>No hit can land on Σ itself (the intro, a phase change, a shelled move, divided into copies).</summary>
        public bool Invulnerable => Enemy != null && Enemy.Damageable.IsInvulnerable;
        /// <summary>The shell is up (its hexagon round it; your shots bounce off).</summary>
        public bool Shelled => _shellOn;
        /// <summary>A window: fighting, the shell down, hits land (on it, or on its copies).</summary>
        public bool Open => State == SigmaState.Fighting && (!_shellOn || Divided && Act == SigmaAct.Drift);
        /// <summary>0..1 through the intro (1 once it fights).</summary>
        public float IntroProgress => State == SigmaState.Intro ? Mathf.Clamp01(_stateT / Profile.IntroSeconds) : 1f;
        /// <summary>Game seconds since the intro ended (until it died).</summary>
        public float FightSeconds => _fightStart < 0f ? 0f : (_diedAt >= 0f ? _diedAt : Time.time) - _fightStart;
        /// <summary>Seconds into the current phase on Σ's own clock (slowed by chill/freeze, sped up by Swift).</summary>
        public float PhaseClock => _phaseClock;
        /// <summary>Seconds into the current move on Σ's clock.</summary>
        public float MoveClock => _moveT;
        /// <summary>It's enraged (phase 3 on): red, Swift.</summary>
        public bool Enraged => Phase >= Profile.EnragedFrom;
        public string PhaseName => (Profile.Mini ? MiniPhaseNames : PhaseNames)[Mathf.Clamp(Phase, 1, Profile.Phases) - 1];
        private static readonly string[] PhaseNames = { "ADD", "GATHER", "PAGE", "DIVIDE" };
        private static readonly string[] MiniPhaseNames = { "ADD", "SWING" };
        /// <summary>Fight seconds when each phase began (index 1-4; -1 if not reached).</summary>
        public float PhaseStartedAt(int phase) => phase >= 1 && phase <= Profile.Phases ? _phaseStarted[phase - 1] : -1f;

        /// <summary>
        /// Milestone 21: which Σ this is: THE SUM (<see cref="SigmaProfile.Sum"/>, the final boss) or THE SUBTOTAL (the mini-Σ
        /// after wave 5). Set before <see cref="Begin"/>; its size, HP, phases, loops, summons, volleys, BIG SWING and colours.
        /// </summary>
        public SigmaProfile Profile { get; set; } = SigmaProfile.Sum;
        /// <summary>The mini-Σ, THE SUBTOTAL.</summary>
        public bool IsMini => Profile.Mini;
        /// <summary>Its phase colour now (Σ's violet → white-hot; the subtotal's amber → orange).</summary>
        private Color PhaseColor => Palette.ForBossPhase(Profile.Mini, Phase);
        /// <summary>Its first colour (the intro's slam, the bar).</summary>
        private Color BaseColorOfProfile => Profile.Mini ? Palette.Subtotal : Palette.Sigma;
        /// <summary>Its size against Σ's (1 for Σ, 0.55 for the subtotal): its intro, roar and muzzle scale with it.</summary>
        private float SizeK => Profile.Scale / SigmaRules.Scale;
        /// <summary>You play the O (how many numbers it keeps on the field depends on your letter: <see cref="SigmaProfile.MaxSummonsAlive"/>).</summary>
        private bool AgainstRoller => Player != null && Player.Moveset is RollerMoveset;
        /// <summary>The most of its numbers on the field at once, against your letter.</summary>
        public int MaxSummons => Profile.MaxSummonsAlive(AgainstRoller);
        /// <summary>BIG SWING's reach (Σ 13, the subtotal 9): the bot keeps out of it.</summary>
        public float SwingReach => Profile.SwingReach;
        /// <summary>One of its hits under its own name: Σ's, or (the subtotal) the same hit named as the subtotal's.</summary>
        private DamageSource Own(DamageSource s) => Profile.Mini ? s.AsSubtotal() : s;
        private readonly float[] _phaseStarted = { -1f, -1f, -1f, -1f };

        // Counters (tests, tuning).
        public int Volleys { get; private set; }
        public int SummonWaves { get; private set; }
        public int Summoned { get; private set; }
        public int Dashes { get; private set; }
        public int Slams { get; private set; }
        public int BladeHits { get; private set; }
        public int Rings { get; private set; }
        public int ShotsFired { get; private set; }
        public int Transitions { get; private set; }
        public int ShotsCleared { get; private set; }
        /// <summary>Hits cut short by a phase floor (damage never skips a phase).</summary>
        public int ClampedHits { get; private set; }
        /// <summary>Your shots that bounced off its shell.</summary>
        public int Deflected { get; private set; }
        /// <summary>Times the shell came up / went down.</summary>
        public int ShellsUp { get; private set; }
        public int ShellsDown { get; private set; }
        /// <summary>Seconds it spent shelled / open while fighting (tuning).</summary>
        public float ShelledSeconds { get; private set; }
        public float OpenSeconds { get; private set; }

        /// <summary>A phase change began (the new phase).</summary>
        public event Action<int> PhaseChanged;
        /// <summary>Any Σ roared (a phase change): the HUD flashes its colour (milestone 10 juice).</summary>
        public static event Action<Color> Roared;
        public int Roars { get; private set; }
        public event Action<SigmaState> StateChanged;
        /// <summary>It started a move.</summary>
        public event Action<SigmaAct> ActChanged;

        protected override float ChaseSpeed => SigmaRules.ChaseSpeedPhase1;
        protected override float StopDistance => SigmaRules.StopDistancePhase1;

        private float _stateT;
        private float _fightStart = -1f, _diedAt = -1f;
        private float _phaseClock, _moveT;
        private int _loopIndex;
        private System.Random _rng;
        private Func<int, DamageKind, Team, int> _innerAdjust;
        private bool _shellOn;
        private Transform _arena; // world-space parent of its hazards (not scaled with Σ)
        private PowerUpSpawner _keys;

        // Look
        private SpriteRenderer _aura;
        private Transform _halo;
        private SpriteRenderer[] _haloDigits;
        private readonly float[] _ringBackAt = new float[SigmaRules.RingDigits];
        private float _haloSpinBoost;
        private readonly List<SpriteRenderer> _incoming = new List<SpriteRenderer>();
        private bool _slammedIn;
        private Transform _shell;
        private readonly List<SpriteRenderer> _shellSides = new List<SpriteRenderer>();
        private float _shellFlash = -1f, _shellChangedAt = -10f;
        /// <summary>Milestone 26 (E8): its own boxed read-outs: the running total in its middle, its summons' sums over it.</summary>
        private SigmaReadout _readout, _sumBox;

        // ---------- Setup ----------

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            Current = this;
            _rng = new System.Random(enemy.Spawner != null ? enemy.Spawner.RunSeed() ^ 0x51A3 : 7);
            _keys = FindFirstObjectByType<PowerUpSpawner>();
            Damageable d = enemy.Damageable;
            _innerAdjust = d.AdjustIncoming;
            d.AdjustIncoming = AdjustBossHit;
            d.Damaged += OnDamaged;
            d.DeflectWhenInvulnerable = true;
            d.Deflected += OnDeflected;
            _arena = new GameObject("SigmaArena").transform;
            BuildLook();
            SetState(SigmaState.Intro);
            d.GrantInvulnerability(Profile.IntroSeconds + 0.1f);
            SetShell(true, quiet: true);
            Visual.localScale = Vector3.zero; // the digits add up to it first
            Visual.localRotation = Quaternion.identity;
            StartIntroDigits();
            FeelService.FocusCamera(transform, 2.3f);
            FeelService.ZoomCamera(SigmaRules.CameraSize, 1.4f);
            AudioService.Play(SfxId.BossIntro, 1f, 0f);
            AudioService.SetBossMusic(true, IsMini);
            AudioService.SetMusicIntensity(0);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            // A scene being unloaded takes everything with it, in no particular order: nothing to tidy.
            if (!gameObject.scene.isLoaded) return;
            foreach (SpriteRenderer s in _incoming)
                if (s != null) Destroy(s.gameObject);
            SetPassThroughPlayer(false);
            ClearField(absorbNumbers: false);
            if (_arena != null) Destroy(_arena.gameObject);
            if (Enemy != null && Enemy.Damageable != null)
            {
                Enemy.Damageable.Damaged -= OnDamaged;
                Enemy.Damageable.Deflected -= OnDeflected;
            }
        }

        private void SetState(SigmaState s)
        {
            State = s;
            _stateT = 0f;
            StateChanged?.Invoke(s);
        }

        // ---------- Damage: only when open, never past a phase line ----------

        private int AdjustBossHit(int amount, DamageKind kind, Team attacker)
        {
            int a = _innerAdjust != null ? _innerAdjust(amount, kind, attacker) : amount;
            if (attacker != Team.Player || a <= 0) return a;
            // Milestone 15: no damage multipliers of any kind. It's shelled (nothing lands, see Damageable.IsInvulnerable) or
            // open (all of it lands), and a hit never takes it past its phase's line.
            Health h = Enemy.Damageable.Health;
            int floor = Profile.HitFloor(Phase, h.Max);
            int landed = SigmaRules.ClampHit(a, h.Current, floor);
            if (landed < a) ClampedHits++;
            return landed;
        }

        private void OnDamaged(DamageInfo info) => CheckHp();

        private void OnDeflected(Vector2 at)
        {
            Deflected++;
            _shellFlash = Time.time;
        }

        /// <summary>Crossed a phase line? Start the phase change.</summary>
        private void CheckHp()
        {
            if (State != SigmaState.Fighting || Enemy == null || Enemy.Damageable.IsDead || Divided) return;
            Health h = Enemy.Damageable.Health;
            int phase = Profile.PhaseFor(h.Current, h.Max);
            if (phase <= Phase || _anchored) return;
            // The last line: its four pieces go out to the corners first (SigmaBoss.Anchors).
            if (TryStartAnchors(phase)) return;
            StartTransition(phase);
        }

        // ---------- The shell ----------

        /// <summary>Should the shell be up right now?</summary>
        private bool WantShell => State == SigmaState.Intro || State == SigmaState.Transition ||
                                  State == SigmaState.Fighting && (ShelledAct || Divided || _anchored);

        /// <summary>
        /// Its move shells it (<see cref="SigmaRules.Shelled"/>). Milestone 21: the subtotal's shell is short: its signature is
        /// shelled only while it plucks the digit and winds up the swing, open while the blade swings and after.
        /// </summary>
        private bool ShelledAct => Profile.ShortShell && Act == SigmaAct.Signature
            ? _sigStep == 0 || _sigStep == 1 && _powerT < Profile.SwingWindup
            : SigmaRules.Shelled(Act);

        private void UpdateShell()
        {
            if (State == SigmaState.Dead) return;
            bool want = WantShell;
            Damageable d = Enemy.Damageable;
            if (want) d.GrantInvulnerability(0.3f);
            else if (d.IsInvulnerable) d.EndInvulnerability();
            if (want != _shellOn) SetShell(want);
            if (State == SigmaState.Fighting)
            {
                if (_shellOn) ShelledSeconds += Time.deltaTime;
                else OpenSeconds += Time.deltaTime;
            }
        }

        /// <summary>Up: the hexagon's sides snap in round it. Down: they fly off ("SHIELD DOWN") and it glows: your window.</summary>
        private void SetShell(bool on, bool quiet = false)
        {
            if (_shellOn == on && !quiet) return;
            _shellOn = on;
            _shellChangedAt = Time.time;
            Damageable d = Enemy.Damageable;
            if (on) d.GrantInvulnerability(0.3f);
            else d.EndInvulnerability();
            if (quiet) return;
            Vector2 c = transform.position;
            if (on)
            {
                ShellsUp++;
                FeelService.Ring(c, ShellWorldRadius * 1.15f, Palette.SigmaShell, 0.22f, 1.5f);
                AudioService.Play(SfxId.HexCrack, 0.45f, 0.05f, 0.05f);
            }
            else
            {
                ShellsDown++;
                if (Divided) return;
                FeelService.Burst(c, Palette.SigmaShell, 16, 9f);
                FeelService.Ring(c, ShellWorldRadius * 1.3f, Palette.SigmaShell, 0.3f, 0.6f);
                // Milestone 19: no "SHIELD DOWN" ("I don't like it saying things like... shelled"): the sides flying off say it.
                AudioService.Play(SfxId.ShieldBreak, 0.7f, 0.05f, 0.05f);
                if (Enemy.Glyph != null && Enemy.Glyph.TryGetComponent(out ScalePunch p)) p.Punch(0.18f);
            }
        }

        /// <summary>Its glyph's transform, or null once it's gone (cleanup can run after the body is destroyed).</summary>
        private Transform SafeVisual => Enemy != null && Enemy.Glyph != null ? Enemy.Glyph.transform : null;

        private float ShellWorldRadius => ShellRadius * transform.lossyScale.x;

        /// <summary>
        /// Where to show something "over its head" <paramref name="offset"/> away: always above it, but kept on screen under the
        /// HUD's top band (milestone 16: it used to flip under Σ when Σ was high). When there's no room above, it slides down to
        /// the band's edge and out beside Σ toward the middle of the screen, so it never sits on Σ itself.
        /// </summary>
        private Vector2 OverHead(float offset)
        {
            Vector2 c = transform.position;
            Vector2 at = c + Vector2.up * offset;
            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic) return at;
            float top = cam.ViewportToWorldPoint(new Vector3(0.5f, SigmaRules.OverHeadTopViewport, 0f)).y;
            if (at.y <= top) return at;
            at.y = top;
            float room = at.y - c.y; // how far above its middle the text now sits
            float body = ShellWorldRadius + 0.6f;
            if (room < body)
            {
                float mid = cam.transform.position.x;
                float side = c.x > mid ? -1f : 1f;
                at.x = c.x + side * (body + 1.6f);
            }
            return at;
        }
        private const float ShellRadius = 1.0f; // in Σ's local units (it's scaled x3.4): round its ring of digits

        /// <summary>Where the total sits over its head now (tests: it stays above Σ and on screen).</summary>
        public Vector2 OverHeadAnchor => OverHead(ShellWorldRadius + 1.1f);
        /// <summary>The shell's radius in the world (tests).</summary>
        public float ShellReach => ShellWorldRadius;

        // ---------- Debug / tests ----------

        /// <summary>
        /// Debug/tests: set HP to <paramref name="fraction"/> of max right now (no damage events; a phase change starts as if it
        /// had been hit there). Only lowers HP; not while divided.
        /// </summary>
        public void ForceHpFraction(float fraction)
        {
            if (Divided) return;
            Health h = Enemy.Damageable.Health;
            int target = Mathf.Clamp(Mathf.CeilToInt(h.Max * Mathf.Clamp01(fraction)), 1, h.Max);
            if (target < h.Current) h.TakeDamage(h.Current - target);
            Enemy.RefreshLook();
            if (State == SigmaState.Intro) EndIntro();
            CheckHp();
        }

        /// <summary>Debug/tests/the LAB: go to the top of <paramref name="phase"/> (HP to its line) and play its phase change.</summary>
        public bool JumpToPhase(int phase)
        {
            phase = Mathf.Clamp(phase, 1, Profile.Phases);
            if (phase <= Phase || State == SigmaState.Dead || Divided) return false;
            if (State == SigmaState.Intro) EndIntro();
            if (State == SigmaState.Transition) EndTransition();
            Health h = Enemy.Damageable.Health;
            int target = Mathf.Max(1, Mathf.FloorToInt(h.Max * Profile.PhaseTop(phase)));
            if (target < h.Current) h.TakeDamage(h.Current - target);
            Enemy.RefreshLook();
            StartTransition(phase);
            return true;
        }

        /// <summary>Debug/tests: start <paramref name="act"/> now (in the current phase).</summary>
        public void ForceAct(SigmaAct act)
        {
            if (State == SigmaState.Intro) EndIntro();
            if (State != SigmaState.Fighting) return;
            StartMove(act);
        }

        public void SkipIntro()
        {
            if (State == SigmaState.Intro) EndIntro();
        }

        public float IntroElapsed => State == SigmaState.Intro ? _stateT : Profile.IntroSeconds;
        public bool CanSkipIntro => State == SigmaState.Intro && _stateT >= SigmaRules.IntroSkippableAfter;
        public bool IntroSkipped { get; private set; }

        public bool TrySkipIntro()
        {
            if (!CanSkipIntro) return false;
            IntroSkipped = true;
            EndIntro();
            return true;
        }

        /// <summary>Debug/tests: delete Σ now (its death sequence plays; in a story run the win follows).</summary>
        public void DebugKill()
        {
            if (Enemy == null || Enemy.Damageable.IsDead) return;
            if (Divided) Undivide(transform.position, silent: true);
            Phase = Profile.Phases;
            if (State != SigmaState.Fighting) SetState(SigmaState.Fighting);
            _shellOn = false;
            Enemy.Damageable.EndInvulnerability();
            Enemy.Damageable.ApplyDamage(Enemy.Damageable.Health.Current + 99999, Team.Player, Vector2.up, DamageKind.Other);
        }

        // ---------- The clock ----------

        private void Update()
        {
            if (Enemy == null || State == SigmaState.Dead) return;
            float gdt = Time.deltaTime;
            float pdt = Dt * SigmaRules.PatternRate(Power);
            _stateT += gdt;
            switch (State)
            {
                case SigmaState.Intro:
                    UpdateIntro();
                    break;
                case SigmaState.Fighting:
                    Fight(pdt);
                    break;
                case SigmaState.Transition:
                    if (_stateT >= Profile.TransitionSeconds) EndTransition();
                    break;
            }
            if (State == SigmaState.Dead) return;
            // The gather drives the blades itself, and BIG SWING draws its own (milestone 19: this used to switch the big swing's
            // blade off every frame after it was drawn, so it never showed: only its wedge did).
            if (!(State == SigmaState.Fighting && Act == SigmaAct.Gather) && !BigSwingDrawing) Blades(pdt, false);
            UpdateSummon();
            UpdatePullLook(pdt);
            UpdateStreak();
            UpdateHazards(pdt);
            UpdateShell();
            Look(gdt);
        }

        /// <summary>It hovers beside you (the screen is wide, the HUD sits along the top), keeping its side.</summary>
        private void Flank()
        {
            if (Chase == null || Player == null || Enemy.Spawner == null) return;
            float stop = Profile.StopDistance(Phase);
            Vector2 me = transform.position, p = Player.transform.position;
            float dx = me.x - p.x;
            if (_side == 0f || Mathf.Abs(dx) > 2.5f && Mathf.Sign(dx) != _side) _side = Mathf.Sign(dx == 0f ? 1f : dx);
            _side = SigmaRules.FlankSide(Enemy.Spawner.Bounds, p, _side, stop, 1.5f);
            Chase.Offset = new Vector2(_side * stop, 0f);
            Chase.StopDistance = 0.6f;
        }

        private float _side;

        private void Fight(float pdt)
        {
            CheckHp();
            if (State != SigmaState.Fighting) return;
            Flank();
            _phaseClock += pdt;
            _moveT += pdt;
            switch (Act)
            {
                case SigmaAct.Summon:
                    Volleying(pdt, 1f);
                    if (_moveT >= SigmaRules.Seconds(SigmaAct.Summon)) NextMove();
                    break;
                case SigmaAct.Volley:
                    Volleying(pdt, 1f);
                    if (_moveT >= SigmaRules.Seconds(SigmaAct.Volley)) NextMove();
                    break;
                case SigmaAct.Race:
                    UpdateRace();
                    break;
                case SigmaAct.Denied:
                    if (_moveT >= SigmaRules.DeniedSeconds) NextMove();
                    break;
                case SigmaAct.Sweep:
                    Volleying(pdt, SigmaRules.SweepVolleyMul);
                    if (UpdateSweepMove(pdt)) NextMove();
                    break;
                case SigmaAct.Signature:
                    if (UpdateSignature(pdt)) NextMove();
                    break;
                case SigmaAct.Gather:
                    UpdateGather(pdt);
                    break;
                case SigmaAct.Equation:
                    if (UpdateEquation()) NextMove();
                    break;
                case SigmaAct.Cracked:
                    if (_moveT >= _crackedFor) NextMove();
                    break;
                case SigmaAct.Dash:
                    UpdateDash(pdt);
                    if (_dash == DashStep.None && _moveT > 0.1f) NextMove();
                    break;
                case SigmaAct.Teleport:
                    if (UpdateTeleport()) NextMove();
                    break;
                case SigmaAct.Landed:
                    if (_moveT < SigmaRules.LandedSpiralSeconds) Spiral(pdt);
                    if (_moveT >= SigmaRules.LandedSeconds) NextMove();
                    break;
                case SigmaAct.Turrets:
                    if (_moveT >= SigmaRules.TurretPlantSeconds) NextMove();
                    break;
                case SigmaAct.Highlight:
                    if (UpdateHighlightMove()) NextMove();
                    break;
                case SigmaAct.Split:
                    if (UpdateSplit()) StartMove(SigmaAct.Drift);
                    break;
                case SigmaAct.Drift:
                    UpdateDrift(pdt);
                    break;
                case SigmaAct.Merge:
                    if (UpdateMerge()) StartMove(SigmaAct.Split);
                    break;
            }
        }

        // ---------- The move runner ----------

        /// <summary>On to the next move of the phase's loop.</summary>
        private void NextMove()
        {
            IReadOnlyList<SigmaAct> loop = Profile.Loop(Phase);
            _loopIndex = (_loopIndex + 1) % loop.Count;
            StartMove(loop[_loopIndex]);
        }

        /// <summary>Start <paramref name="act"/> (the outcome moves, Denied and Signature, slot in without moving the loop on).</summary>
        private void StartMove(SigmaAct act)
        {
            EndMove(Act);
            // An outcome (Equation after a gather, Drift after a split…) moves the loop on to it, so the next one follows it.
            IReadOnlyList<SigmaAct> loop = Profile.Loop(Phase);
            for (int k = 0; k < loop.Count; k++)
            {
                int i = (_loopIndex + k) % loop.Count;
                if (loop[i] != act) continue;
                _loopIndex = i;
                break;
            }
            Act = act;
            _moveT = 0f;
            switch (act)
            {
                case SigmaAct.Summon:
                    StartSummon();
                    break;
                case SigmaAct.Race:
                    StartRace();
                    break;
                case SigmaAct.Denied:
                    StartDenied();
                    break;
                case SigmaAct.Sweep:
                    StartSweep();
                    break;
                case SigmaAct.Signature:
                    StartSignature();
                    break;
                case SigmaAct.Gather:
                    StartGather();
                    break;
                case SigmaAct.Equation:
                    StartEquation();
                    break;
                case SigmaAct.Cracked:
                    StartCracked();
                    break;
                case SigmaAct.Dash:
                    StartDash(SigmaRules.DashAimSeconds);
                    break;
                case SigmaAct.Teleport:
                    StartTeleport();
                    break;
                case SigmaAct.Landed:
                    StartLanded();
                    break;
                case SigmaAct.Turrets:
                    PlantTurrets();
                    break;
                case SigmaAct.Highlight:
                    StartHighlight();
                    break;
                case SigmaAct.Split:
                    StartSplit();
                    break;
                case SigmaAct.Drift:
                    StartDrift();
                    break;
                case SigmaAct.Merge:
                    StartMerge();
                    break;
            }
            UpdateShell();
            ActChanged?.Invoke(act);
        }

        /// <summary>A move is over (or cut short by a phase change): put away what's only its.</summary>
        private void EndMove(SigmaAct act)
        {
            switch (act)
            {
                case SigmaAct.Race:
                    EndRace();
                    break;
                case SigmaAct.Sweep:
                    EndSweep();
                    break;
                case SigmaAct.Signature:
                    EndSignature();
                    break;
                case SigmaAct.Gather:
                    EndGather();
                    break;
                case SigmaAct.Equation:
                    HideTotal();
                    break;
                case SigmaAct.Dash:
                    AbortDash();
                    break;
                case SigmaAct.Teleport:
                    EndTeleport();
                    break;
                case SigmaAct.Highlight:
                    EndHighlight();
                    break;
            }
        }

        public override Vector2 ModifyVelocity(Vector2 desired)
        {
            if (State != SigmaState.Fighting) return Vector2.zero;
            if (_dash == DashStep.Go) return _dashDir * SigmaRules.DashSpeed;
            if (_dash != DashStep.None) return Vector2.zero;
            switch (Act)
            {
                case SigmaAct.Summon:
                case SigmaAct.Volley:
                case SigmaAct.Sweep:
                case SigmaAct.Landed:
                    return desired;
                case SigmaAct.Race:
                    return RaceVelocity();
                case SigmaAct.Gather:
                    return desired * 0.8f; // it hovers beside you, slower, while the keys come to it
                case SigmaAct.Signature:
                    return SignatureVelocity();
                default:
                    return Vector2.zero;
            }
        }

        // ---------- Intro ----------

        private void StartIntroDigits()
        {
            if (Enemy.Glyphs == null) return;
            Vector2 c = transform.position;
            for (int slot = 0; slot < SigmaRules.HaloDigits; slot++)
            {
                int d = SigmaRules.HaloDigit(slot);
                var go = new GameObject($"SigmaIntro_{d}");
                go.transform.position = c;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Enemy.Glyphs.GetDigit(d);
                sr.color = Palette.ForDigit(d);
                sr.sortingOrder = 6;
                _incoming.Add(sr);
            }
        }

        private void UpdateIntro()
        {
            Vector2 c = transform.position;
            float gather = Mathf.Min(1.2f, Profile.IntroSeconds * 0.5f);
            float k = Mathf.Clamp01(_stateT / gather);
            for (int i = 0; i < _incoming.Count; i++)
            {
                SpriteRenderer sr = _incoming[i];
                if (sr == null) continue;
                // Spiralling in from the rim: the digits add up to Σ (milestone 26: all ten, as its ring).
                float a = (SigmaRules.HaloAngle(i) + 220f * k * (1f + 0.3f * k)) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(9f * Mathf.Max(0.6f, SizeK), 0.2f, Ease.OutCubic(k) * k);
                sr.transform.position = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                sr.transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 0.6f, k) * Mathf.Max(0.7f, SizeK);
                Color col = Palette.ForDigit(SigmaRules.HaloDigit(i));
                sr.color = new Color(col.r, col.g, col.b, Mathf.Clamp01(k * 3f));
                if (Random.value < 0.25f) FeelService.Stream(sr.transform.position, (c - (Vector2)sr.transform.position) * 1.5f, col, 1, 0.1f, 0.8f);
            }
            if (!_slammedIn && _stateT >= gather) SlamIn();
            if (_slammedIn)
            {
                float s = Mathf.Clamp01((_stateT - gather) / 0.35f);
                Visual.localScale = Vector3.one * Ease.OutBack(s);
            }
            if (_stateT >= Profile.IntroSeconds) EndIntro();
        }

        private void SlamIn()
        {
            _slammedIn = true;
            foreach (SpriteRenderer s in _incoming)
                if (s != null) Destroy(s.gameObject);
            _incoming.Clear();
            Vector2 c = transform.position;
            Color col = BaseColorOfProfile;
            float k = Mathf.Max(0.6f, SizeK);
            FeelService.Shake(1.4f * k);
            FeelService.Glow(c, 14f * k, new Color(col.r, col.g, col.b, 0.85f), 0.5f, 3);
            FeelService.Glow(c, 5f * k, Palette.SigmaCore, 0.3f, 20);
            FeelService.Ring(c, 9f * k, col, 0.55f, 0.15f);
            FeelService.Ring(c, 5f * k, Palette.SigmaCore, 0.35f, 0.2f);
            FeelService.Burst(c, col, Mathf.RoundToInt(40 * k), 14f * k);
            FeelService.Burst(c, Palette.SigmaCore, 16, 9f * k);
        }

        private void EndIntro()
        {
            foreach (SpriteRenderer s in _incoming)
                if (s != null) Destroy(s.gameObject);
            _incoming.Clear();
            if (!_slammedIn) SlamIn();
            FeelService.ReleaseCameraFocus(); // back to you (already back after a full intro; at once after a skip)
            Visual.localScale = Vector3.one;
            if (Enemy.Glyph != null && Enemy.Glyph.TryGetComponent(out ScalePunch p)) p.SetBaseline(Vector3.one);
            _fightStart = Time.time;
            _phaseStarted[0] = 0f;
            _phaseClock = 0f;
            SetChase(1);
            SetState(SigmaState.Fighting);
            _loopIndex = 0;
            Act = SigmaAct.Summon;
            StartMove(Profile.Loop(1)[0]);
            UpdateShell(); // the fight starts now: open, hits land
        }

        // ---------- Phase changes ----------

        private void StartTransition(int phase)
        {
            ClearAnchors();
            EndMove(Act);
            Phase = Mathf.Clamp(phase, 1, Profile.Phases);
            Transitions++;
            _phaseStarted[Phase - 1] = FightSeconds;
            SetState(SigmaState.Transition);
            UpdateShell();
            AbortDash();
            _pulling = false;
            _pullT = -1f;
            ClearField(absorbNumbers: true);
            Roar(Profile.RoarRadius);
            Enemy.SetBossColor(PhaseColor);
            AudioService.SetMusicIntensity(Mathf.Min(2, Phase - 1));
            if (Phase >= Profile.EnragedFrom && Enemy.AffixState != null && !Enemy.HasAffix(SigmaRules.EnragedAffix))
                Enemy.AffixState.Grant(SigmaRules.EnragedAffix);
            // Milestone 19: no phase word over its head any more (the pips and its colour say the phase).
            FeelService.Ring(transform.position, 4.5f, PhaseColor, 0.4f, 0.3f);
            PhaseChanged?.Invoke(Phase);
        }

        private void EndTransition()
        {
            _phaseClock = 0f;
            _volleyT = _spiralT = 0f;
            SetChase(Phase);
            SetState(SigmaState.Fighting);
            _loopIndex = 0;
            StartMove(Profile.Loop(Phase)[0]);
            UpdateShell();
        }

        /// <summary>
        /// The roar of a phase change: a shockwave that erases your shots within <paramref name="radius"/> and shoves you off,
        /// a beat of hit-stop, a big shake, a ring, the roar.
        /// </summary>
        private void Roar(float radius)
        {
            Vector2 c = transform.position;
            Color col = PhaseColor;
            foreach (Projectile p in new List<Projectile>(Projectile.Active))
            {
                if (p == null || p.Team != Team.Player || p.Spent) continue;
                if (((Vector2)p.transform.position - c).sqrMagnitude > radius * radius) continue;
                p.Erase(col);
                ShotsCleared++;
            }
            if (PlayerAlive)
            {
                Vector2 away = (Vector2)Player.transform.position - c;
                if (away.magnitude < radius * 0.8f)
                    Player.Knockback((away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.up) * Profile.RoarPush);
            }
            if (Enemy.Glyph != null && Enemy.Glyph.TryGetComponent(out ScalePunch punch)) punch.Punch(0.35f);
            FeelService.HitStop(0.11f);
            Roars++;
            Roared?.Invoke(col);
            FeelService.Shake(1.3f);
            FeelService.Ring(c, radius, col, 0.45f, 0.15f);
            FeelService.Ring(c, radius * 0.6f, Palette.SigmaCore, 0.3f, 0.2f);
            FeelService.Glow(c, radius * 1.6f, new Color(col.r, col.g, col.b, 0.6f), 0.4f, 3);
            FeelService.Burst(c, col, 30, 12f);
            AudioService.Play(SfxId.BossRoar, 1f, 0.02f);
        }

        private void SetChase(int phase)
        {
            if (Chase == null) return;
            Chase.Speed = Profile.ChaseSpeed(phase) * GlobalSpeedScale;
            Chase.StopDistance = Profile.StopDistance(phase);
        }

        /// <summary>Summons absorbed back into it at a phase change (each phase is its own fight), and so far.</summary>
        public int Absorbed { get; private set; }

        /// <summary>
        /// A phase change (or its death) takes the field back: every number on it streams into Σ and is gone (with
        /// <paramref name="absorbNumbers"/>), and its turrets, dark keys, the big key, sweeps and highlights go. Your freed keys stay.
        /// </summary>
        private void ClearField(bool absorbNumbers)
        {
            foreach (SpawnTelegraph t in _pendingMarks)
                if (t != null) Destroy(t.gameObject);
            _pendingMarks.Clear();
            _pending.Clear();
            ClearHazards();
            if (!absorbNumbers || Enemy == null) return;
            Vector2 c = transform.position;
            var field = Enemy.Spawner != null ? new List<EnemyController>(Enemy.Spawner.Alive) : new List<EnemyController>(_summons);
            foreach (EnemyController e in field)
            {
                if (e == null || e == Enemy || !e.IsAlive) continue;
                Vector2 at = e.transform.position;
                FeelService.Stream(at, (c - at) * 2.4f, e.BaseColor, 8, 0.3f, 1.2f);
                FeelService.Burst(at, e.BaseColor, 8, 5f);
                Absorbed++;
                // Its own doing, not yours (the results screen's damage dealt skips it: DamageSource.Sigma).
                e.Damageable.ApplyDamage(99999, Team.Player, c - at, DamageKind.Other, false, DamageSource.Sigma);
            }
            _summons.Clear();
        }

        // ---------- Death ----------

        public override void OnKilled()
        {
            _diedAt = Time.time;
            SetState(SigmaState.Dead);
            EndMove(Act);
            AbortDash();
            _pending.Clear();
            Vector2 at = transform.position;
            ClearHazards();
            // Everything it made goes with it: its shots, its summons (copy first: deaths change the list).
            foreach (Projectile p in new List<Projectile>(Projectile.Active))
                if (p != null && p.Team != Team.Player && !p.Spent) p.Erase(Palette.SigmaCore);
            if (Enemy.Spawner != null)
                foreach (EnemyController e in new List<EnemyController>(Enemy.Spawner.Alive))
                    if (e != null && e != Enemy && e.IsAlive)
                        e.Damageable.ApplyDamage(99999, Team.Player, (Vector2)e.transform.position - at, DamageKind.Other, false, DamageSource.Sigma);
            HideTotal();
            SigmaDeath.Play(at, Mathf.Max(transform.lossyScale.x, 2f), Enemy.Glyphs != null ? Enemy.Glyphs.sigma : null,
                Enemy.BaseColor, Enemy.Glyphs);
            if (Current == this) Current = null;
        }

        // ---------- Hitting you, with a name ----------

        /// <summary>One of its moves hurts you, under its own name on the results screen (lands like any hit: shields, dodge, armour).</summary>
        /// <param name="share">Take the profile's share of Σ's hit (<see cref="SigmaProfile.DamageMul"/>); false: it's the profile's own.</param>
        private bool HitWith(int baseDamage, Vector2 direction, DamageKind kind, DamageSource from, bool share = true)
        {
            PlayerController p = Player;
            if (p == null || !PlayerAlive) return false;
            int dmg = SigmaRules.Damage(share ? Profile.Hit(baseDamage) : baseDamage, Power);
            // Milestone 27: the O has to come close to ram, and its wind-up can be hit now: its blades and burning boxes hit it lighter.
            if (AgainstRoller && from.Kind == SourceKind.SigmaMove && RollerRules.CloseMove((SigmaMove)from.Digit))
                dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * RollerRules.SigmaCloseMul));
            if (!p.Damageable.ApplyDamage(dmg, Team.Enemy, direction, kind, false, Own(from))) return false;
            if (!p.Damageable.LastHitBlocked) Enemy.LandedOnPlayer(p);
            return true;
        }

        // ---------- The look ----------

        private void BuildLook()
        {
            float inv = 1f / Mathf.Max(0.01f, transform.localScale.x);
            if (FeelService.GlowSprite != null)
            {
                _aura = MakeSprite("SigmaAura", transform, FeelService.GlowSprite, -4);
                _aura.transform.localScale = Vector3.one * (7.5f * inv);
            }
            // The digits it's made of circling it. Milestone 26 (E7): 0-9 in order, 0 at the top going round clockwise, evenly
            // spaced (it plucks and throws only 1-9, as before).
            if (Enemy.Glyphs != null)
            {
                _halo = new GameObject("SigmaHalo").transform;
                _halo.SetParent(transform, false);
                _haloDigits = new SpriteRenderer[SigmaRules.HaloDigits];
                for (int slot = 0; slot < SigmaRules.HaloDigits; slot++)
                {
                    int d = SigmaRules.HaloDigit(slot);
                    SpriteRenderer s = MakeSprite($"Digit{d}", _halo, Enemy.Glyphs.GetDigit(d), -1);
                    // Milestone 27: sized to the body (THE SUBTOTAL's ring wore Σ's digits on half the body and crowded it).
                    s.transform.localScale = Vector3.one * (0.48f * inv * Mathf.Clamp(0.15f + SizeK, 0.4f, 1f));
                    _haloDigits[slot] = s;
                }
            }
            // The shell: the SHIELDED number's hexagon, big.
            Sprite pixel = Enemy.Glyphs != null ? Enemy.Glyphs.pixel : null;
            if (pixel != null)
            {
                _shell = new GameObject("SigmaShell").transform;
                _shell.SetParent(transform, false);
                float apothem = ShellRadius * Mathf.Cos(30f * Mathf.Deg2Rad);
                for (int i = 0; i < 6; i++)
                {
                    float ang = i * 60f;
                    SpriteRenderer side = MakeSprite($"Side{i}", _shell, pixel, 3);
                    side.transform.localPosition = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * apothem;
                    side.transform.localRotation = Quaternion.Euler(0f, 0f, ang + 90f);
                    side.transform.localScale = new Vector3(ShellRadius * 1.04f, 0.045f, 1f);
                    side.color = Palette.SigmaShell;
                    _shellSides.Add(side);
                }
            }
            for (int b = 0; b < 2; b++)
            {
                _bladeGlow[b] = Line($"BladeGlow{b}", 0.5f, 2, 6);
                _bladeCore[b] = Line($"Blade{b}", 0.14f, 2, 8);
                _bladeTrace[b] = Line($"BladeTrace{b}", 0.35f, TracePoints, 5);
                _bladeGlow[b].enabled = _bladeCore[b].enabled = _bladeTrace[b].enabled = false;
            }
            _dashLine = Line("DashTelegraph", 0.3f, 2, 2);
            _dashLine.enabled = false;
            _streak = Line("DashStreak", 0.6f, 2, 3);
            _streak.enabled = false;
            _raceLine = Line("RaceLine", 0.12f, 2, 2);
            _raceLine.enabled = false;
            for (int i = 0; i < SigmaRules.MaxSummonsAlive + 2; i++)
            {
                LineRenderer t = Line($"SumTether{i}", 0.08f, 6, 1);
                t.enabled = false;
                _tethers.Add(t);
            }
            _swirl = MakeSprite("SigmaSwirl", transform, Enemy.SwirlSprite, -3);
            _swirl.color = new Color(1f, 1f, 1f, 0f);
            _swirl.enabled = false;
            const int specks = 14;
            _specks = new Transform[specks];
            _speckAngle = new float[specks];
            _speckRadius = new float[specks];
            for (int i = 0; i < specks; i++)
            {
                SpriteRenderer s = MakeSprite($"Speck{i}", transform, Enemy.DotSprite, -2);
                s.color = new Color(Palette.SigmaCore.r, Palette.SigmaCore.g, Palette.SigmaCore.b, 0.7f);
                s.transform.localScale = Vector3.one * (0.7f * inv);
                s.gameObject.SetActive(false);
                _specks[i] = s.transform;
                _speckAngle[i] = Random.value * 360f;
                _speckRadius[i] = Random.Range(0.3f, 1f) * SigmaRules.PullRadius;
            }
            // Milestone 26 (E8): the running total (phase 2) in a box in its middle, and its summons' sums in the same box over it.
            _readout = new SigmaReadout("SigmaTotal", _arena, pixel, 8.5f, 29);
            _sumBox = new SigmaReadout("SigmaSum", _arena, pixel, 8f, 29);
        }

        private void Look(float dt)
        {
            float t = Time.time;
            Color col = PhaseColor;
            bool rage = Enraged;
            Color body = col;
            if (rage)
            {
                // Enraged: it throbs toward white-hot.
                float k = 0.5f + 0.5f * Mathf.Sin(t * 3.2f * Mathf.PI * 2f);
                body = Color.Lerp(col, Phase >= 4 ? Palette.SigmaCore : Palette.SigmaHot, k * 0.4f);
            }
            if (State == SigmaState.Fighting && Harmless) body = Color.Lerp(body, Palette.Locked, 0.35f + 0.1f * Mathf.Sin(t * 5f));
            // Shelled: pale steel under the hexagon; open: its full colour.
            if (_shellOn && State != SigmaState.Intro) body = Color.Lerp(body, Color.Lerp(Palette.Locked, Palette.Text, 0.55f), 0.5f);
            Enemy.SetBossColor(body);
            if (_aura != null)
            {
                float breathe = 0.5f + 0.5f * Mathf.Sin(t * (rage ? 5f : 2f));
                float a = State switch
                {
                    SigmaState.Intro => _slammedIn ? 0.45f : 0.15f * Mathf.Clamp01(_stateT),
                    SigmaState.Transition => 0.55f + 0.2f * breathe,
                    _ => _shellOn ? 0.12f + 0.05f * breathe : (rage ? 0.36f : 0.28f) + 0.12f * breathe,
                };
                _aura.color = new Color(col.r, col.g, col.b, Divided ? 0f : a);
            }
            if (_halo != null)
            {
                float spin = (rage ? 120f : 40f) + _haloSpinBoost;
                _halo.Rotate(0f, 0f, spin * dt);
                bool show = (State != SigmaState.Intro || _slammedIn) && !Divided;
                float r = 0.78f + (State == SigmaState.Transition ? 0.15f * Mathf.Sin(_stateT * 20f) : 0f);
                for (int slot = 0; slot < _haloDigits.Length; slot++)
                {
                    SpriteRenderer s = _haloDigits[slot];
                    float a = SigmaRules.HaloAngle(slot) * Mathf.Deg2Rad;
                    s.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
                    s.transform.rotation = Quaternion.identity; // upright as the ring turns
                    int d = SigmaRules.HaloDigit(slot);
                    Color dc = rage ? Color.Lerp(Palette.ForDigit(d), Palette.SigmaRage, 0.6f) : Palette.ForDigit(d);
                    // A thrown or plucked digit is gone from the ring for a while, then grows back (the 0 never leaves).
                    float back = 1f;
                    if (d != 0)
                    {
                        int rs = SigmaRules.RingSlot(d);
                        back = _ringBackAt[rs] <= 0f ? 1f : Mathf.Clamp01(1f - (_ringBackAt[rs] - t) / 1.2f);
                        if (_ringBackAt[rs] > 0f && t >= _ringBackAt[rs]) _ringBackAt[rs] = 0f;
                    }
                    s.color = new Color(dc.r, dc.g, dc.b, show ? 0.62f * back : 0f);
                }
            }
            _haloSpinBoost = Mathf.MoveTowards(_haloSpinBoost, 0f, 300f * dt);
            // DENIED: it reels, wobbling; CRACKED: a stagger now and then.
            Transform v = SafeVisual;
            if (v != null && State == SigmaState.Fighting && _dash == DashStep.None && (Act == SigmaAct.Denied || Act == SigmaAct.Cracked))
                v.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * (Act == SigmaAct.Denied ? 9f : 4f)) * (Act == SigmaAct.Denied ? 12f : 6f));
            else if (v != null && _dash == DashStep.None && (Act == SigmaAct.Volley || Act == SigmaAct.Summon || Act == SigmaAct.Gather || Act == SigmaAct.Dash))
                v.localRotation = Quaternion.Slerp(v.localRotation, Quaternion.identity, dt * 8f);
            ShellLook(t);
        }

        /// <summary>A ring digit is out of the ring (plucked or thrown) until <paramref name="until"/>.</summary>
        private void TakeFromRing(int digit, float seconds) => _ringBackAt[SigmaRules.RingSlot(digit)] = Time.time + seconds;

        /// <summary>Is ring digit <paramref name="digit"/> showing (tests)?</summary>
        public bool RingShows(int digit) => _ringBackAt[SigmaRules.RingSlot(digit)] <= 0f;

        /// <summary>The digits circling it, in ring order (milestone 26: 0-9, 0 at the top, clockwise).</summary>
        public IReadOnlyList<int> RingDigitsShown
        {
            get
            {
                var list = new List<int>();
                if (_haloDigits == null) return list;
                for (int slot = 0; slot < _haloDigits.Length; slot++) list.Add(SigmaRules.HaloDigit(slot));
                return list;
            }
        }

        /// <summary>
        /// Tests: the ring's digits by where they are now, clockwise from the one nearest the top (milestone 26: each next digit
        /// clockwise is the next one up, 9 back round to 0, and they're evenly spaced).
        /// </summary>
        public IReadOnlyList<int> RingDigitsClockwise
        {
            get
            {
                var list = new List<(float, int)>();
                if (_haloDigits == null) return new List<int>();
                Vector2 c = transform.position;
                for (int slot = 0; slot < _haloDigits.Length; slot++)
                {
                    Vector2 to = (Vector2)_haloDigits[slot].transform.position - c;
                    float clockwiseFromTop = Mathf.Repeat(90f - Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg, 360f);
                    list.Add((clockwiseFromTop, SigmaRules.HaloDigit(slot)));
                }
                list.Sort((x, y) => x.Item1.CompareTo(y.Item1));
                var digits = new List<int>();
                foreach ((float, int) e in list) digits.Add(e.Item2);
                return digits;
            }
        }

        /// <summary>Tests: the angle in degrees between neighbouring ring digits now (each pair, in ring order).</summary>
        public IReadOnlyList<float> RingGaps
        {
            get
            {
                var gaps = new List<float>();
                if (_haloDigits == null) return gaps;
                Vector2 c = transform.position;
                for (int slot = 0; slot < _haloDigits.Length; slot++)
                {
                    Vector2 a = (Vector2)_haloDigits[slot].transform.position - c;
                    Vector2 b = (Vector2)_haloDigits[(slot + 1) % _haloDigits.Length].transform.position - c;
                    gaps.Add(Vector2.Angle(a, b));
                }
                return gaps;
            }
        }

        private bool Harmless => SigmaRules.Harmless(Act);

        private void ShellLook(float t)
        {
            if (_shell == null) return;
            bool show = _shellOn && !Divided && State != SigmaState.Dead && (State != SigmaState.Intro || _slammedIn);
            float since = t - _shellChangedAt;
            _shell.localRotation = Quaternion.Euler(0f, 0f, t * 24f);
            // Coming up: the sides snap in from wide; going down: they fly out and fade.
            float scale = show ? Mathf.Lerp(1.5f, 1f, Ease.OutCubic(Mathf.Clamp01(since / 0.22f)))
                : Mathf.Lerp(1f, 1.9f, Ease.OutCubic(Mathf.Clamp01(since / 0.35f)));
            float alpha = show ? Mathf.Clamp01(since / 0.12f) : Mathf.Clamp01(1f - since / 0.35f);
            if (Divided || State == SigmaState.Dead) alpha = 0f;
            _shell.localScale = Vector3.one * scale;
            float flash = _shellFlash >= 0f ? Mathf.Clamp01(1f - (t - _shellFlash) / 0.12f) : 0f;
            float breathe = 0.72f + 0.18f * Mathf.Sin(t * 4f);
            Color c = Color.Lerp(Palette.SigmaShell, Palette.Flash, flash * 0.8f);
            foreach (SpriteRenderer s in _shellSides)
            {
                s.enabled = alpha > 0.01f;
                s.color = new Color(c.r, c.g, c.b, Mathf.Clamp01((breathe + flash) * alpha));
            }
            if (show && Random.value < 0.04f)
            {
                // A glint runs round it now and then.
                float a = Random.value * Mathf.PI * 2f;
                FeelService.Burst((Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ShellWorldRadius, Palette.SigmaShell, 1, 1.5f);
            }
        }

        private LineRenderer Line(string name, float width, int points, int order, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Enemy.LineMaterial;
            lr.useWorldSpace = true;
            lr.positionCount = points;
            lr.widthMultiplier = width;
            lr.numCapVertices = 2;
            lr.sortingOrder = order;
            return lr;
        }

        private static SpriteRenderer MakeSprite(string name, Transform parent, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }
    }
}
