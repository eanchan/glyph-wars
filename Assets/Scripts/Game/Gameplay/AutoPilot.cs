using System.Collections.Generic;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// The bot that plays the game (soaks, tests, scripted playtests). Milestone 16 gives it a <see cref="BotPersona"/>: how fast it
    /// reacts, how well it aims and dodges shots, how it moves (its distance and aggression), when it uses SHIFT and bombs, how
    /// it picks cards and shops. It plays every letter (the O charges and launches, and holds a charge to tank a hit when it's
    /// good; milestone 22: the T walks a loop dropping turrets and focuses its target). It keeps off the walls, comes at a cornered number from the open side, and notices a stall (nothing landing for a
    /// few seconds) and changes its approach. Everything it decides is seeded (its own random stream from the pick seed), so a
    /// persona and a seed always play the same run under <see cref="SoakClock"/>.
    /// On the between-waves screens it picks a card in its style (a gold combo always), shops (<see cref="ShopBot"/>) and starts
    /// the wave, a beat on each. Attach it and call <see cref="Bind"/>.
    /// </summary>
    public sealed class AutoPilot : MonoBehaviour, IPlayerInput
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private EnemySpawner spawner;

        private BotPersona _persona = BotPersonas.Classic;
        private uint _personaHash = 2166136261u;
        private float _kite = 5f;
        private float _strafeSign = 1f;
        private float _nextStrafeFlip;
        private GameLoop _loop;
        private System.Random _pickRng = new System.Random(7);
        private System.Random _rng = new System.Random(77);
        private float _draftSeenAt = -1f;
        private int _draftSeenFrame;
        private DraftStage _stageSeen;
        private readonly List<string> _picks = new List<string>();
        private readonly List<string> _purchases = new List<string>();
        private readonly List<IReadOnlyList<string>> _offers = new List<IReadOnlyList<string>>();
        private bool _shopped;
        private bool _bombLast, _dashLast;
        private float _nextBombAt;
        // Perception (reaction delay): what it has noticed, and when.
        private float _nextThinkAt;
        private EnemyController _lockedTarget;
        private readonly Dictionary<Projectile, float> _firstSeen = new Dictionary<Projectile, float>();
        private float _nextPruneAt;
        // Aim error, re-rolled a few times a second.
        private float _aimErr, _nextAimRollAt;
        // Stalls: nothing landing for a while.
        private readonly StallWatch _stall = new StallWatch();
        private float _breakUntil = -1f;
        private EnemyController _closeInOn;
        private float _breakAngle;
        // The O.
        private float _chargeWant = 1f;
        /// <summary>Its own frame count and game clock, from the run's start (decisions never depend on what ran before).</summary>
        private int _ticks;
        private float _clock;

        /// <summary>Bomb when at least this many enemy shots are within <see cref="BombDangerRadius"/> (the classic bot).</summary>
        public const int BombShotThreshold = 4;
        public const float BombDangerRadius = 4.5f;
        /// <summary>Soaks can switch off the panic button and the shopping, to measure raw exposure (milestone 10).</summary>
        public bool UsesBombs { get; set; } = true;
        public bool Shops { get; set; } = true;

        /// <summary>How it plays (milestone 16). Setting it also sets its distance (<see cref="PreferredDistance"/>).</summary>
        public BotPersona Persona
        {
            get => _persona;
            set
            {
                _persona = value ?? BotPersonas.Classic;
                _kite = _persona.Kite;
                _personaHash = 2166136261u;
                foreach (char c in _persona.Id) _personaHash = (_personaHash ^ c) * 16777619u;
                _stall.Seconds = _persona.StallSeconds > 0f ? _persona.StallSeconds : 3.5f;
            }
        }

        /// <summary>Names of the cards picked this run, in order.</summary>
        public IReadOnlyList<string> Picks => _picks;
        /// <summary>Shop items bought this run, in order.</summary>
        public IReadOnlyList<string> Purchases => _purchases;
        /// <summary>The card ids it was offered, one list a screen (rerolls included), in order (the balance report's offer rate).</summary>
        public IReadOnlyList<IReadOnlyList<string>> Offers => _offers;
        public int BombsDropped { get; private set; }
        /// <summary>Real seconds to "read" each between-waves screen before acting (0 = at once; frames under the soak clock).</summary>
        public float PickDelay { get; set; } = 0.15f;
        /// <summary>Between-waves screens the bot went through (cards, shop, START WAVE each count; tests).</summary>
        public int ScreensSeen { get; private set; }
        /// <summary>Power-up levels bought in the shop this run (milestone 27).</summary>
        public int LevelsBought { get; private set; }

        public Vector2 Move { get; private set; }
        public Vector2 AimWorld { get; private set; }
        public bool FireHeld { get; private set; }
        public bool BombHeld { get; private set; }
        public bool DashHeld { get; private set; }
        public bool ShiftHeld { get; private set; }

        /// <summary>Frames the bot spent on Σ's moves (tests, tuning): racing for its key, in a safe box, in a sweep's gap, off a link.</summary>
        public int RaceFrames { get; private set; }
        public int SafeBoxFrames { get; private set; }
        public int GapFrames { get; private set; }
        /// <summary>Frames the bot spent stepping out of Σ's dash line (tests, tuning).</summary>
        public int DashDodges { get; private set; }
        /// <summary>Frames it stepped out of a shot's path (milestone 16).</summary>
        public int Dodges { get; private set; }
        /// <summary>Stalls it noticed and broke out of (nothing landing for <see cref="BotPersona.StallSeconds"/>).</summary>
        public int StallsBroken => _stall.Stalls;
        /// <summary>Game seconds it spent in a corner (within 2.5 of two walls).</summary>
        public float CornerSeconds { get; private set; }
        /// <summary>Launches the O let go (tests).</summary>
        public int Launches { get; private set; }
        public EnemyController Target { get; private set; }
        public float PreferredDistance { get => _kite; set => _kite = value; }

        public void Bind(PlayerController p, EnemySpawner s, GameLoop loop = null, int pickSeed = 7)
        {
            player = p;
            spawner = s;
            _loop = loop != null ? loop : FindFirstObjectByType<GameLoop>();
            _pickRng = new System.Random(pickSeed);
            _rng = new System.Random(pickSeed * 7919 + 13);
            player.SetInput(this);
        }

        private bool IsRoller => player != null && player.Moveset is RollerMoveset;
        private bool IsTurret => player != null && player.Moveset is TurretMoveset;
        private float _loopSign = 1f;

        private void Update()
        {
            if (player == null || spawner == null) return;
            // Nothing before the run (the title, character select): its clocks start with the run, so a seed plays the same
            // whenever the run began.
            if (_loop != null && _loop.State != RunState.Running && _loop.State != RunState.Draft) return;
            _ticks++;
            if (_loop != null && _loop.State == RunState.Draft)
            {
                PickACard();
                return;
            }
            _clock += Time.deltaTime;
            _draftSeenAt = -1f;
            _draftSeenFrame = -1;
            _shopped = false;
            float now = _clock;
            float dt = Time.deltaTime;
            Vector2 me = player.transform.position;
            Rect bounds = spawner.Bounds;
            if (BotSteering.InCorner(me, bounds)) CornerSeconds += dt;
            PruneSeen(now);

            // Stalls: numbers alive, a wave on, nothing landing.
            bool fighting = _loop != null && _loop.State == RunState.Running && !_loop.Waves.InBreak && !_loop.Waves.Incoming &&
                            !_loop.BossIntroPlaying && spawner.AliveCount > 0 && !SigmaInShell;
            long dealt = _loop != null ? _loop.RunStats.DamageDealt : 0;
            if (_stall.Tick(dt, dealt, fighting)) BreakStall(me, bounds, now);

            UpdateTarget(me, now);
            DashHeld = false;
            if (Target == null)
            {
                // Nothing to shoot: drift back toward the middle (never park against a wall waiting).
                Vector2 home = bounds.center - me;
                Move = home.sqrMagnitude > 4f ? Vector2.ClampMagnitude(home * 0.2f, 0.6f) + BotSteering.WallPush(me, bounds) : BotSteering.WallPush(me, bounds);
                Move = Vector2.ClampMagnitude(Move, 1f);
                FireHeld = false;
                ShiftHeld = false;
                UpdateBomb(me, now);
                return;
            }

            SigmaBoss boss = Target.Boss;
            Vector2 tp = Target.transform.position;
            Vector2 to = tp - me;
            float dist = to.magnitude;
            Vector2 dir = dist > 1e-3f ? to / dist : Vector2.up;

            // Aim: where it is, give or take this persona's error.
            if (now >= _nextAimRollAt)
            {
                _nextAimRollAt = now + 0.3f + (float)_rng.NextDouble() * 0.25f;
                _aimErr = Gaussian() * _persona.AimError;
            }
            AimWorld = me + AimMath.Rotate(to, _aimErr);
            // Milestone 25: the T's turrets fire at the cursor point and don't lead: it puts the cursor a little ahead.
            if (IsTurret && Target.Body != null) AimWorld = me + AimMath.Rotate(to + Target.Body.linearVelocity * 0.25f, _aimErr);

            if (now >= _nextStrafeFlip)
            {
                _strafeSign = -_strafeSign;
                _nextStrafeFlip = now + 1f + (float)_rng.NextDouble() * 1.5f;
            }

            // Where to stand: its distance from the target, on the open side of it; closer in once it has stalled on it.
            float keep = boss != null ? BossDistance(boss) : _kite;
            bool closeIn = _closeInOn != null && _closeInOn == Target;
            if (closeIn) keep = Mathf.Min(keep, 3f);
            if (IsRoller) keep = Mathf.Min(keep, RollerKeep());
            Vector2 spot = BotSteering.StandOff(me, tp, bounds, keep);
            Vector2 toSpot = spot - me;
            float approachGain = 0.35f + 0.35f * _persona.Aggression;
            Vector2 approach = Vector2.ClampMagnitude(toSpot * approachGain, 1f);
            float strafeW = (boss != null ? 0.85f : _persona.Strafe) * Mathf.Clamp01(1.2f - toSpot.magnitude / 6f);
            Vector2 strafe = new Vector2(-dir.y, dir.x) * _strafeSign * strafeW;
            Vector2 walls = BotSteering.WallPush(me, bounds);
            Vector2 sep = Separation(me);
            Vector2 baseMove = approach + strafe + walls + sep;
            // Milestone 22: the T walks a loop instead (its turrets drop behind it and keep the field up). Against Σ (and the
            // subtotal) it keeps the A's stand-off and strafe: circling Σ, which hovers beside you, walked it into Σ's touch and
            // shots (the soak: 4x the A's damage from THE SUM); strafing at its distance still drops turrets in reach of it.
            if (IsTurret && boss == null) baseMove = TurretLoop(me, tp, bounds) + walls + sep;
            if (now < _breakUntil)
            {
                // Breaking a stall: swing round the target to a fresh angle (toward the open side), then come in again.
                Vector2 around = tp + AimMath.Rotate((bounds.center - tp).sqrMagnitude > 1e-3f ? (bounds.center - tp).normalized : Vector2.up, _breakAngle) * Mathf.Max(2.5f, keep);
                baseMove = Vector2.ClampMagnitude((around - me) * 0.6f, 1f) + walls;
            }

            // The O is untouchable while it charges or launches: nothing to dodge then.
            float soonest = float.MaxValue;
            Vector2 dodge = IsRoller && player.Moveset.DamageImmune ? Vector2.zero : DodgeShots(me, now, out soonest);
            float urgency = Mathf.Clamp01(dodge.magnitude);
            Move = Vector2.ClampMagnitude(baseMove * (1f - 0.7f * urgency) + dodge * 1.6f, 1f);
            if (urgency > 0.05f) Dodges++;
            // A shot it can't step out of in time: dash through it (Space Bar's dash is untouchable).
            if (_persona.Dashes && soonest < 0.22f && urgency > 0.5f && player.Stats.DashLevel > 0 && player.DashesLeft > 0 && !_dashLast)
            {
                DashHeld = true;
                if (dodge.sqrMagnitude > 1e-4f) Move = dodge.normalized;
            }
            _dashLast = DashHeld;

            // Race the digits to a nearby SHIFT key (unless it would mean walking into the target).
            PowerUp pu = PowerUp.Nearest(me, _persona.KeyChase);
            if (pu != null && !player.IsUpper && dist > 2.5f && (boss == null || !boss.DashAiming) && urgency < 0.5f)
                Move = Vector2.ClampMagnitude(((Vector2)pu.transform.position - me).normalized + walls * 0.5f, 1f);
            if (boss != null) DodgeDash(boss, me);
            AvoidBrackets(me);
            AvoidCarets(me);

            SigmaBoss sigma = SigmaBoss.Current;
            bool sigmaFight = sigma != null && sigma.State == SigmaState.Fighting;
            Vector2? sigmaAim = sigmaFight ? SigmaAim(sigma, me) : null;
            if (IsRoller)
            {
                // Milestone 18: against Σ the O charges and lines up for what it's actually going to ram (a flashing number, a
                // copy, a key, a turret), not for its target: it used to charge for Σ beside it and launch at a number 10 away.
                if (sigmaAim.HasValue)
                {
                    Vector2 at = sigmaAim.Value - me;
                    AimWorld = me + AimMath.Rotate(at, _aimErr);
                    float d = at.magnitude;
                    RollerBrain(me, sigmaAim.Value, d, d > 1e-3f ? at / d : dir, urgency);
                }
                else RollerBrain(me, tp, dist, dir, urgency);
            }
            else
            {
                // Σ is big: a rougher aim still lands.
                Vector2 aimDir = ((Vector2)AimWorld - me).normalized;
                FireHeld = Vector2.Dot(player.Facing, aimDir) > (boss != null ? 0.93f : 0.97f) && dist < 14f;
            }
            ShiftHeld = WantsShift(me, dist);
            UpdateBomb(me, now);
            if (sigmaFight) SigmaBrain(sigma, me, sigmaAim);
        }

        // ---------- Seeing ----------

        /// <summary>The nearest number (Σ first unless a summon is in the way), re-chosen every reaction beat.</summary>
        private void UpdateTarget(Vector2 me, float now)
        {
            bool lost = _lockedTarget == null || !_lockedTarget.IsAlive;
            if (!lost && now < _nextThinkAt)
            {
                Target = _lockedTarget;
                return;
            }
            _nextThinkAt = now + Mathf.Max(0f, _persona.Reaction);
            EnemyController best = null;
            float bestD = float.MaxValue;
            foreach (EnemyController e in spawner.Alive)
            {
                if (e == null || !e.IsAlive) continue;
                float d = ((Vector2)e.transform.position - me).sqrMagnitude;
                if (e.IsBoss)
                {
                    float bd = Mathf.Max(0f, Mathf.Sqrt(d) - 4.5f);
                    d = bd * bd;
                }
                if (d < bestD)
                {
                    bestD = d;
                    best = e;
                }
            }
            // A slow player keeps shooting what it was shooting until it notices the better target.
            if (!lost && best != _lockedTarget && _persona.Reaction > 0f && (float)_rng.NextDouble() < 0.35f) best = _lockedTarget;
            _lockedTarget = best;
            Target = best;
        }

        /// <summary>Shots it has noticed (seen at least its reaction time ago) that are heading for it: the step out of their way.</summary>
        private Vector2 DodgeShots(Vector2 me, float now, out float soonest)
        {
            soonest = float.MaxValue;
            float skill = _persona.Dodge;
            if (skill <= 0f) return Vector2.zero;
            float look = 0.25f + 0.65f * skill;
            float radius = 2.5f + 5.5f * skill;
            float r2 = radius * radius;
            float body = player.BodyRadius;
            Vector2 sum = Vector2.zero;
            foreach (Projectile p in Projectile.Active)
            {
                if (p == null || p.Team == Team.Player || p.Spent) continue;
                Vector2 pp = p.transform.position;
                if ((pp - me).sqrMagnitude > r2) continue;
                if (!_firstSeen.TryGetValue(p, out float seen))
                {
                    _firstSeen[p] = now;
                    seen = now;
                }
                if (now - seen < _persona.Reaction) continue;
                float reach = body + 0.18f * Mathf.Max(0.5f, p.Scale) + 0.3f + 0.25f * skill;
                Vector2 step = BotSteering.Dodge(me, pp, p.Velocity, reach, look, out float impact);
                if (step == Vector2.zero) continue;
                sum += step;
                soonest = Mathf.Min(soonest, impact);
            }
            return sum * (0.5f + 0.7f * skill);
        }

        private void PruneSeen(float now)
        {
            if (now < _nextPruneAt || _firstSeen.Count == 0) return;
            _nextPruneAt = now + 1f;
            var dead = new List<Projectile>();
            foreach (KeyValuePair<Projectile, float> kv in _firstSeen)
                if (kv.Key == null || kv.Key.Spent) dead.Add(kv.Key);
            foreach (Projectile p in dead) _firstSeen.Remove(p);
        }

        /// <summary>Keeping clear of the numbers' touch (more for a careful player).</summary>
        private Vector2 Separation(Vector2 me)
        {
            float care = Mathf.Clamp01(0.25f + _persona.Dodge * 0.8f - _persona.Aggression * 0.2f);
            if (care <= 0f) return Vector2.zero;
            bool immune = player.ContactImmune;
            if (immune) return Vector2.zero;
            Vector2 push = Vector2.zero;
            foreach (EnemyController e in spawner.Alive)
            {
                if (e == null || e.IsBoss || !e.IsAlive) continue;
                Vector2 away = me - (Vector2)e.transform.position;
                float d = away.magnitude;
                float reach = 2.2f + e.transform.lossyScale.x * 0.4f;
                if (d >= reach || d < 1e-3f) continue;
                push += away / d * (1f - d / reach);
            }
            return push * care * 1.4f;
        }

        /// <summary>A rough normal deviate (sum of uniforms), from the bot's own stream.</summary>
        private float Gaussian()
        {
            double s = 0;
            for (int i = 0; i < 4; i++) s += _rng.NextDouble();
            return (float)((s - 2.0) * 1.732);
        }

        // ---------- Stalls ----------

        /// <summary>Nothing has landed for a while: swing round the target to a new angle and close in on it (and keep off the walls).</summary>
        private void BreakStall(Vector2 me, Rect bounds, float now)
        {
            _loopSign = -_loopSign; // the T: the other way round
            _breakUntil = now + 1.4f;
            _closeInOn = Target;
            _breakAngle = ((float)_rng.NextDouble() < 0.5f ? -1f : 1f) * (40f + (float)_rng.NextDouble() * 60f);
            _nextThinkAt = 0f; // look again
            _stall.Rearm();
        }

        // ---------- SHIFT, bombs ----------

        private bool WantsShift(Vector2 me, float dist)
        {
            if (player == null || SigmaShelled) return false;
            switch (_persona.Shift)
            {
                case BotShift.Never: return false;
                case BotShift.Asap:
                    return !player.IsShifted && player.ShiftMeter >= 1f && dist < 8f;
                case BotShift.Save:
                {
                    if (player.IsShifted) return false;
                    if (!player.CapsLockReady)
                    {
                        // Not full: a bar spent on a crowd that's on top of it (the shockwave clears it), or to get out of trouble.
                        if (player.ShiftMeter < 1f) return false;
                        int close = 0;
                        foreach (EnemyController e in spawner.Alive)
                            if (e != null && !e.IsBoss && ((Vector2)e.transform.position - me).sqrMagnitude < 4.5f * 4.5f) close++;
                        Health hp = player.Damageable.Health;
                        return close >= 4 || (hp != null && hp.Current * 10 < hp.Max * 3 && close >= 2);
                    }
                    SigmaBoss s = SigmaBoss.Current;
                    if (s != null && s.State == SigmaState.Fighting && (!s.Shelled || s.Divided) &&
                        Vector2.Distance(s.transform.position, me) < 9f) return true;
                    int near = 0;
                    foreach (EnemyController e in spawner.Alive)
                        if (e != null && !e.IsBoss && ((Vector2)e.transform.position - me).sqrMagnitude < 7f * 7f) near++;
                    if (near >= 4) return true;
                    Health h = player.Damageable.Health;
                    return h != null && h.Current * 3 < h.Max && near >= 2; // to get out of trouble
                }
                default:
                    return player.CapsLockReady || (player.ShiftMeter > 0.3f && Target != null && (Target.IsSymbol || Target.IsBoss) &&
                                                    dist < (Target.IsBoss ? 6.5f : 5f));
            }
        }

        /// <summary>Σ is in its shell (nothing lands on it: waiting it out isn't a stall).</summary>
        private static bool SigmaInShell
        {
            get
            {
                SigmaBoss s = SigmaBoss.Current;
                return s != null && s.State == SigmaState.Fighting && s.Shelled && !s.Divided;
            }
        }

        /// <summary>Σ is fighting with its shell up (and not in pieces): SHIFTing now would be wasted on it.</summary>
        private static bool SigmaShelled
        {
            get
            {
                SigmaBoss s = SigmaBoss.Current;
                return s != null && s.State == SigmaState.Fighting && s.Shelled && !s.Divided && s.DarkKeys.Count == 0;
            }
        }

        /// <summary>Press (one frame) the bomb when this persona would.</summary>
        private void UpdateBomb(Vector2 me, float now)
        {
            bool want = false;
            // Milestone 14: bombs are locked until a bomb card (Ctrl+Alt+Del) unlocks them.
            if (UsesBombs && _persona.Bomb != BotBomb.Never && player.Stats.BombsUnlocked && player.Loadout != null &&
                player.Loadout.Bombs > 0 && !_bombLast && now >= _nextBombAt)
            {
                if (_persona.Bomb == BotBomb.Panic)
                {
                    int near = 0;
                    float r2 = BombDangerRadius * BombDangerRadius;
                    foreach (Projectile p in Projectile.Active)
                        if (p != null && p.Team != Team.Player && !p.Spent && ((Vector2)p.transform.position - me).sqrMagnitude < r2) near++;
                    want = near >= Mathf.Max(1, _persona.BombShots);
                }
                else want = SmartBomb(me);
            }
            if (want)
            {
                BombsDropped++;
                _nextBombAt = now + (_persona.Bomb == BotBomb.Smart ? 1.5f : 0f);
            }
            BombHeld = want;
            _bombLast = want;
        }

        /// <summary>Shots that would land soon, or low HP and boxed in, or a crowd on it.</summary>
        private bool SmartBomb(Vector2 me)
        {
            int landing = 0, near = 0;
            float body = player.BodyRadius;
            foreach (Projectile p in Projectile.Active)
            {
                if (p == null || p.Team == Team.Player || p.Spent) continue;
                Vector2 pp = p.transform.position;
                if ((pp - me).sqrMagnitude > 4.5f * 4.5f) continue;
                near++;
                if (BotSteering.Dodge(me, pp, p.Velocity, body + 0.35f, 0.5f, out _) != Vector2.zero) landing++;
            }
            int crowd = 0;
            foreach (EnemyController e in spawner.Alive)
                if (e != null && !e.IsBoss && ((Vector2)e.transform.position - me).sqrMagnitude < 3.5f * 3.5f) crowd++;
            Health h = player.Damageable.Health;
            bool low = h != null && h.Current * 5 < h.Max * 2;
            return landing >= Mathf.Max(2, _persona.BombShots) || (low && (landing >= 1 || near >= 3 || crowd >= 3)) || crowd >= 6;
        }

        // ---------- The T (milestone 22) ----------

        /// <summary>How far round the loop's middle the T walks (its turrets drop on this circle, about 4 apart).</summary>
        public const float TurretLoopRadius = 4f;
        /// <summary>Frames it walked its loop (tests).</summary>
        public int LoopFrames { get; private set; }

        /// <summary>
        /// The T: walk a loop to keep turrets dropping round the fight: round a middle between the arena's centre and the
        /// closest number (the field follows the fight), and kite the numbers that come close through the turrets behind it
        /// (against Σ it stands off and strafes like the A). It never stops for long (standing still drops nothing). Its aim is
        /// the shooting code's: the cursor on its target (a little ahead), the button held, so every turret fires there (milestone 25).
        /// </summary>
        private Vector2 TurretLoop(Vector2 me, Vector2 tp, Rect bounds)
        {
            LoopFrames++;
            Vector2 c = Vector2.Lerp(bounds.center, tp, 0.55f);
            float r = TurretLoopRadius;
            c.x = Mathf.Clamp(c.x, bounds.xMin + r + 1.5f, bounds.xMax - r - 1.5f);
            c.y = Mathf.Clamp(c.y, bounds.yMin + r + 1.5f, bounds.yMax - r - 1.5f);
            Vector2 off = me - c;
            float d = off.magnitude;
            Vector2 radial = d > 1e-3f ? off / d : Vector2.right;
            Vector2 tangent = new Vector2(-radial.y, radial.x) * _loopSign;
            Vector2 move = tangent * 0.85f + radial * Mathf.Clamp((r - d) * 0.6f, -1f, 1f);
            // Kite: numbers closer than it likes push it on (they follow it past the turrets).
            float keep = Mathf.Clamp(_kite * 0.6f, 2.5f, 4.5f);
            foreach (EnemyController e in spawner.Alive)
            {
                if (e == null || e.IsBoss || !e.IsAlive) continue;
                Vector2 away = me - (Vector2)e.transform.position;
                float m = away.magnitude;
                if (m >= keep || m < 1e-3f) continue;
                move += away / m * (1f - m / keep) * (0.6f + 0.8f * _persona.Dodge);
            }
            return Vector2.ClampMagnitude(move, 1f);
        }

        // ---------- The O ----------

        /// <summary>How far the O likes to be from its target: a launch's reach, a little less.</summary>
        private float RollerKeep() => player.IsUpper ? 3.5f : 4.5f;

        /// <summary>
        /// The O: charge while lined up on a target in reach, let go when the charge is where it wants it (fuller for a far
        /// target), aimed at where the target is. A good player also starts a charge when a shot or a number is about to reach
        /// it and launches as soon as it can (milestone 27: the wind-up can be hit; only the launch is untouchable).
        /// </summary>
        private void RollerBrain(Vector2 me, Vector2 tp, float dist, Vector2 dir, float urgency)
        {
            var roller = (RollerMoveset)player.Moveset;
            if (roller.IsLaunching)
            {
                FireHeld = false;
                return;
            }
            bool threatened = urgency > 0.25f || NearestNumberDistance(me) < 2f;
            bool guard = threatened && _persona.ChargeGuard > 0f && Hash01(_ticks / 20) < _persona.ChargeGuard;
            Vector2 aimDir = ((Vector2)AimWorld - me).normalized;
            bool lined = Vector2.Dot(aimDir, dir) > 0.9f;
            if (!roller.IsCharging && roller.RecoverSeconds > 0f && !player.ContactImmune)
            {
                // Bounced off a number: the shield is down until it can charge again. Back off from what's close (a good
                // player does at once; a newcomer hangs about).
                FireHeld = true; // charge the moment it can
                Vector2 away = Vector2.zero;
                foreach (EnemyController e in spawner.Alive)
                {
                    if (e == null || !e.IsAlive) continue;
                    Vector2 d = me - (Vector2)e.transform.position;
                    float m = d.magnitude;
                    if (m < 4f && m > 1e-3f) away += d / m * (1f - m / 4f);
                }
                if (away.sqrMagnitude > 1e-4f && _persona.Dodge > 0f)
                    Move = Vector2.ClampMagnitude(away.normalized * (0.6f + 0.6f * _persona.Dodge) + BotSteering.WallPush(me, spawner.Bounds), 1f);
                return;
            }
            if (!roller.IsCharging)
            {
                // Charge to go: a fuller charge for a farther target (more speed, more power; the launch is also the O's
                // quickest way across the arena).
                _chargeWant = Mathf.Clamp01((dist - 3f) / 12f) * 0.9f + 0.1f;
                // Milestone 27: a charge is no shelter any more; threatened, it steps aside first (the dodge) and charges when lined up.
                FireHeld = lined;
                return;
            }
            // Charging. Let go once charged enough and lined up (or a newcomer lets go as soon as it can).
            bool ready = roller.ChargeReady && (roller.ChargeFraction >= _chargeWant || _persona.ChargeGuard <= 0f);
            bool escape = guard && roller.ChargeReady; // something's about to land: go now
            FireHeld = !(escape || (ready && lined) || (roller.ChargeFraction >= 1f && lined));
            if (!FireHeld)
            {
                Launches++;
                // Milestone 28: an escape goes away from what's on top of it, not into it. It used to launch wherever it was
                // pointing, which was usually the number in its face: a point-blank ram that bounced off it (it lives), the
                // shield down beside it, then the next short charge there too. The soak: the competent O, which escapes most,
                // took a third of its damage in that beat and won fewer Σ fights than the casual one.
                if (escape && !(ready && lined) && EscapeAway(me, roller, out Vector2 away)) AimWorld = me + away * 5f;
            }
        }

        /// <summary>
        /// Milestone 28: where an escape launch should go: away from the numbers close by, if the one it's aimed at is close and
        /// would bounce it off (a ram that doesn't delete it, not one of Σ's flashing numbers).
        /// </summary>
        private bool EscapeAway(Vector2 me, RollerMoveset roller, out Vector2 away)
        {
            away = Vector2.zero;
            Vector2 aim = ((Vector2)AimWorld - me).normalized;
            bool bounce = false;
            foreach (EnemyController e in spawner.Alive)
            {
                if (e == null || !e.IsAlive) continue;
                Vector2 d = me - (Vector2)e.transform.position;
                float m = d.magnitude;
                if (e.IsBoss || m > 4f || m < 1e-3f) continue;
                away += d / m * (1f - m / 4f);
                if (m < 2.5f && Vector2.Dot(-d / m, aim) > 0.7f && !RollerMoveset.BreaksOnShield(e) &&
                    e.Damageable.Health != null && e.Damageable.Health.Current > roller.RamDamage)
                    bounce = true;
            }
            if (!bounce || away.sqrMagnitude < 1e-4f) return false;
            away = (away.normalized + BotSteering.WallPush(me, spawner.Bounds)).normalized;
            EscapeLaunches++;
            return true;
        }

        /// <summary>Launches it sent away from what was on top of it instead of into it (milestone 28).</summary>
        public int EscapeLaunches { get; private set; }

        private float NearestNumberDistance(Vector2 me)
        {
            float best = float.MaxValue;
            foreach (EnemyController e in spawner.Alive)
            {
                if (e == null || e.IsBoss) continue;
                best = Mathf.Min(best, Vector2.Distance(e.transform.position, me));
            }
            return best;
        }

        /// <summary>A stable 0..1 from a number (the bot's coin flips that must not depend on how many frames ran).</summary>
        private float Hash01(int n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u ^ _personaHash;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        // ---------- Σ ----------

        /// <summary>
        /// Milestone 15: Σ's moves, played like a decent (not superhuman) player: shoot what can be hurt (Σ when open, else its
        /// dark keys, copies, turrets or numbers), race it for the big key, stand in a safe box, slip through a sweep's gap,
        /// keep off the copies' links. Shots are dodged as the persona dodges.
        /// </summary>
        private void SigmaBrain(SigmaBoss s, Vector2 me, Vector2? aim)
        {
            // The O's aim is already on it (and an escape launch may have turned it away: milestone 28).
            if (aim.HasValue && !IsRoller)
            {
                Vector2 to = aim.Value - me;
                AimWorld = me + AimMath.Rotate(to, _aimErr);
                FireHeld = to.sqrMagnitude < 18f * 18f && Vector2.Dot(player.Facing, ((Vector2)AimWorld - me).normalized) > 0.9f;
            }
            SigmaMoves(s, me);
        }

        /// <summary>What to shoot (or ram) at Σ: a flashing number first, then its copies, its dark keys, its turrets, its numbers.</summary>
        private Vector2? SigmaAim(SigmaBoss s, Vector2 me)
        {
            Vector2? aim = null;
            // Milestone 17: its numbers flash before they SHIFT by themselves: one that has been flashing a reaction's while
            // and is in range goes first (the nearest to turning), as a player heeding the warning would.
            float soonest = float.MaxValue;
            foreach (EnemyController e in s.Summons)
            {
                if (e == null || !e.IsAlive || e.Fuse == null) continue;
                float flashing = SigmaRules.SummonShiftSeconds - e.Fuse.Left;
                if (flashing < _persona.Reaction || ((Vector2)e.transform.position - me).sqrMagnitude > 13f * 13f) continue;
                if (e.Fuse.Left < soonest)
                {
                    soonest = e.Fuse.Left;
                    aim = e.transform.position;
                }
            }
            if (aim.HasValue) FlashTargets++;
            else if (s.Anchored)
            {
                // Its four pieces: the nearest one.
                float best = float.MaxValue;
                foreach (SigmaAnchor a in s.Anchors)
                {
                    float d = ((Vector2)a.transform.position - me).sqrMagnitude;
                    if (d < best) { best = d; aim = a.transform.position; }
                }
            }
            else if (s.Divided)
            {
                float best = float.MaxValue;
                foreach (SigmaCopy c in s.Copies)
                {
                    float d = ((Vector2)c.transform.position - me).sqrMagnitude;
                    if (d < best) { best = d; aim = c.transform.position; }
                }
            }
            else if (s.DarkKeys.Count > 0)
            {
                // The key closest to reaching Σ first (if it's in range).
                float best = float.MaxValue;
                foreach (DarkShiftKey k in s.DarkKeys)
                {
                    if (k == null || !k.IsAlive) continue;
                    Vector2 kp = k.transform.position;
                    if ((kp - me).sqrMagnitude > 16f * 16f) continue;
                    float d = (kp - (Vector2)s.transform.position).sqrMagnitude;
                    if (d < best) { best = d; aim = kp; }
                }
            }
            if (aim == null)
            {
                // Its turrets are the shots coming at you: down with them first, if one's in range.
                float best = (s.Shelled ? 16f : 13f) * (s.Shelled ? 16f : 13f);
                foreach (SigmaTurret t in s.Turrets)
                {
                    float d = ((Vector2)t.transform.position - me).sqrMagnitude;
                    if (d < best) { best = d; aim = t.transform.position; }
                }
            }
            if (aim == null && s.Shelled)
            {
                float best = 16f * 16f;
                if (Target != null && Target.IsBoss)
                    foreach (EnemyController e in spawner.Alive)
                    {
                        if (e == null || e.IsBoss) continue;
                        float d = ((Vector2)e.transform.position - me).sqrMagnitude;
                        if (d < best) { best = d; aim = e.transform.position; }
                    }
            }
            return aim;
        }

        /// <summary>Σ's moves: race it for the big key, stand in a safe box, slip through a sweep's gap, keep off the links and blades.</summary>
        private void SigmaMoves(SigmaBoss s, Vector2 me)
        {
            Rect b = spawner.Bounds;
            float r = player.BodyRadius;
            if (s.BigKey != null && !s.BigKey.Taken)
            {
                RaceFrames++;
                Move = ((Vector2)s.BigKey.transform.position - me).normalized;
            }
            else if (s.HighlightOn && s.HighlightSelection != null)
            {
                // The nearest box that won't burn.
                bool[] sel = s.HighlightSelection;
                float best = float.MaxValue;
                Vector2 safe = me;
                for (int i = 0; i < sel.Length; i++)
                {
                    if (sel[i]) continue;
                    Vector2 c = SigmaRules.CellRect(b, i).center;
                    float d = (c - me).sqrMagnitude;
                    if (d < best) { best = d; safe = c; }
                }
                Vector2 go = safe - me;
                Move = go.sqrMagnitude > 0.25f ? go.normalized : Vector2.zero;
                if (!sel[SigmaRules.CellOf(b, me)]) SafeBoxFrames++;
            }
            else if (s.SweepActive)
            {
                SigmaSweepPlan p = s.SweepPlan;
                if (!p.InGap(me, r + 0.25f))
                {
                    // Slide along the line's length into the gap's lane before it reaches you.
                    float lane = p.Vertical ? me.y : me.x;
                    float dir = Mathf.Sign(p.GapCenter - lane);
                    Vector2 slide = p.Vertical ? new Vector2(0f, dir) : new Vector2(dir, 0f);
                    Move = Vector2.ClampMagnitude(slide + Move * 0.25f, 1f);
                }
                else GapFrames++;
            }
            if (s.Divided)
            {
                // Off the links: step away from any beam that's close.
                foreach ((Vector2 a, Vector2 z) in s.LinkBeams)
                {
                    if (Geometry2D.DistanceToSegment(me, a, z) > 2.2f) continue;
                    Vector2 ab = (z - a).normalized;
                    Vector2 n = new Vector2(-ab.y, ab.x);
                    if (Vector2.Dot(n, me - a) < 0f) n = -n;
                    Move = Vector2.ClampMagnitude(n * 1.2f + Move * 0.4f, 1f);
                }
            }
            if (s.Phase == 2 && !s.Divided)
            {
                // Outside the blades' reach while it gathers.
                Vector2 away = me - (Vector2)s.transform.position;
                if (away.magnitude < SigmaRules.BladeReach + 1.8f && s.BladesOut) Move = Vector2.ClampMagnitude(away.normalized + Move * 0.3f, 1f);
            }
        }

        /// <summary>Frames it aimed at one of Σ's flashing numbers before it could SHIFT (milestone 17).</summary>
        public int FlashTargets { get; private set; }
        /// <summary>Frames it stepped off a bracket's beam or out of a ) charge's lane (milestone 17).</summary>
        public int BracketDodges { get; private set; }

        /// <summary>
        /// Milestone 17: the brackets. Off any beam that's close (live, or about to be), round the nearer end of a fence that's
        /// coming, and out of a ) charge's lane once it has started winding up. A careful player does it sooner and harder.
        /// </summary>
        private void AvoidBrackets(Vector2 me)
        {
            if (BracketAbility.AllBrackets.Count == 0) return;
            float skill = Mathf.Clamp01(0.35f + 0.65f * _persona.Dodge);
            float reach = player.BodyRadius + 1.2f + 1.6f * skill;
            Vector2 step = Vector2.zero;
            foreach (BracketNet.Beam b in BracketNet.Beams)
            {
                if (b.A == null || b.B == null || b.Armed < 0.4f) continue;
                step += BotSteering.OffBeam(me, b.A.Position, b.B.Position, reach);
            }
            foreach (BracketAbility br in BracketAbility.AllBrackets)
            {
                // 2026-12-01: a powered )'s pulses: out of the way of one that's coming.
                if (!(br is ChargerAbility c) || !c.Ready) continue;
                foreach ((Vector2 at, Vector2 dir, float half, float left) in c.FlyingPulses)
                    step += BotSteering.OutOfLane(me, at, dir, left + 0.5f, half * 1.4f + player.BodyRadius + 0.4f * skill) * 1.2f;
            }
            if (step.sqrMagnitude < 1e-6f) return;
            BracketDodges++;
            Move = Vector2.ClampMagnitude(Move * (1f - 0.6f * skill) + step * (0.6f + skill), 1f);
        }

        /// <summary>Frames it stepped out of a ^'s line while it flashed or dashed (milestone 21).</summary>
        public int CaretDodges { get; private set; }

        /// <summary>
        /// Milestone 21: the ^. Once it has flashed a reaction's while (and while it dashes), a sidestep out of its line, as hard as
        /// the persona dodges, the way the bots already read a )'s wind-up and Σ's dash line. They never looked at the ^ before (it
        /// was the casual A's wall on wave 5 in M19).
        /// </summary>
        private void AvoidCarets(Vector2 me)
        {
            float skill = Mathf.Clamp01(0.35f + 0.65f * _persona.Dodge);
            Vector2 step = Vector2.zero;
            foreach (EnemyController e in spawner.Alive)
            {
                if (e == null || !(e.Ability is DasherAbility d)) continue;
                if (d.Aiming)
                {
                    if (d.AimTime < _persona.Reaction) continue;
                    Vector2 from = e.transform.position;
                    float len = Vector2.Distance(from, me) + d.Overshoot;
                    step += BotSteering.OutOfLane(me, from, d.Heading, len, player.BodyRadius + 1.1f + 0.6f * skill) * 1.4f;
                }
                else if (d.IsDashing)
                    step += BotSteering.OutOfLane(me, d.DashStart, d.Heading, d.DashLength, player.BodyRadius + 1.1f) * 1.4f;
            }
            if (step.sqrMagnitude < 1e-6f) return;
            CaretDodges++;
            Move = Vector2.ClampMagnitude(Move * (1f - 0.6f * skill) + step * (0.6f + skill), 1f);
        }

        /// <summary>How far to keep from Σ: outside its blades in phase 2, a comfortable gap otherwise.</summary>
        private static float BossDistance(SigmaBoss boss) => boss.Phase == 2 && !boss.IsMini ? SigmaRules.BladeReach + 2.4f : 8f;

        /// <summary>Frames it ran out of BIG SWING's reach while the blade wound up (milestone 19).</summary>
        public int SwingDodges { get; private set; }

        /// <summary>Σ is lining up a dash (or dashing): step sideways off the line, hard.</summary>
        private void DodgeDash(SigmaBoss boss, Vector2 me)
        {
            // Milestone 19: BIG SWING reaches 13 now: run out of its reach while it winds up.
            if (boss.BigSwingWinding || boss.BigSwingSwinging)
            {
                Vector2 away = me - (Vector2)boss.transform.position;
                if (away.magnitude < boss.SwingReach + 1.5f)
                {
                    Vector2 outv = away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.up;
                    Move = Vector2.ClampMagnitude(outv + BotSteering.WallPush(me, spawner.Bounds) * 0.8f, 1f);
                    SwingDodges++;
                }
                return;
            }
            if (!boss.DashAiming && !boss.Dashing) return;
            Vector2 from = boss.DashAiming ? (Vector2)boss.transform.position : boss.DashFrom;
            Vector2 line = boss.DashTo - from;
            if (line.sqrMagnitude < 1e-4f) return;
            if (Geometry2D.DistanceToSegment(me, from, boss.DashTo) > 3.2f) return;
            Vector2 n = Vector2.Perpendicular(line.normalized);
            float side = Mathf.Sign(Vector2.Dot(me - from, n));
            if (side == 0f) side = _strafeSign;
            Move = Vector2.ClampMagnitude(n * side + BotSteering.WallPush(me, spawner.Bounds) * 0.5f, 1f);
            DashDodges++;
        }

        // ---------- Between waves ----------

        /// <summary>
        /// Between waves: shop in the persona's style (<see cref="ShopBot"/>: the sensible one patches when hurt, carries a
        /// shield and a bomb, turns spare $ into max HP, then tops up), so soaks don't hoard thousands.
        /// </summary>
        private void GoShopping()
        {
            _shopped = true;
            int levels = 0;
            var verdicts = new List<LevelVerdict>();
            for (int i = 0; i < ShopBot.MaxPerScreen && Shops; i++)
            {
                // Milestone 27: power-up levels are bought here too (the draft no longer deals a card you own).
                verdicts.Clear();
                foreach (UpgradeDef d in _loop.LevelOffers(ShopLevels.BotLooksAt)) verdicts.Add(_loop.CheckLevel(d));
                ShopPick next = ShopBot.NextPick(_loop.CurrentShopContext(), _loop.CheckShop, verdicts, levels, _persona.Shop);
                if (next.None) break;
                if (next.IsLevel)
                {
                    if (!_loop.BuyLevel(next.Level).CanBuy) break;
                    levels++;
                    LevelsBought++;
                    _purchases.Add("LV " + next.Level.Name);
                    continue;
                }
                if (!_loop.Buy(next.Item.Value).CanBuy) break;
                _purchases.Add(ShopCatalog.Get(next.Item.Value).Name);
            }
        }

        /// <summary>Has the screen been read? Real seconds in play; frames under the soak clock (the same every run).</summary>
        private bool Read()
        {
            if (SoakClock.Active) return Time.frameCount - _draftSeenFrame >= Mathf.CeilToInt(PickDelay * 60f);
            return Time.unscaledTime - _draftSeenAt >= PickDelay;
        }

        /// <summary>
        /// The between-waves screens, one at a time like a player: read the cards and pick one, then shop, then press START
        /// WAVE (each after <see cref="PickDelay"/>).
        /// </summary>
        private void PickACard()
        {
            Move = Vector2.zero;
            FireHeld = false;
            BombHeld = false;
            DashHeld = false;
            ShiftHeld = false;
            _bombLast = false;
            DraftStage stage = _loop.Stage;
            if (_draftSeenAt < 0f || stage != _stageSeen)
            {
                _draftSeenAt = Time.unscaledTime;
                _draftSeenFrame = Time.frameCount;
                _stageSeen = stage;
                ScreensSeen++;
                if (stage == DraftStage.Cards)
                {
                    var ids = new List<string>(_loop.Offer.Count);
                    foreach (UpgradeDef d in _loop.Offer) ids.Add(d.Id);
                    _offers.Add(ids);
                }
            }
            if (!Read()) return;
            switch (stage)
            {
                case DraftStage.Cards:
                    int n = _loop.Offer.Count;
                    if (n == 0)
                    {
                        _loop.SkipDraft();
                        return;
                    }
                    int i = BotPicker.Choose(_loop.Offer, _loop.CurrentDraftContext(), UpgradeCatalog.All, _persona.Pick, _pickRng);
                    if (i < 0 || i >= n) i = 0;
                    string name = _loop.Offer[i].Name;
                    if (_loop.PickUpgrade(i)) _picks.Add(name);
                    break;
                case DraftStage.Shop:
                    if (!_shopped) GoShopping();
                    _loop.LeaveShop();
                    break;
                case DraftStage.Start:
                    _loop.StartNextWave();
                    break;
            }
        }
    }
}
