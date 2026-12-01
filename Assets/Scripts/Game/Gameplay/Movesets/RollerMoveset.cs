using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// O's moveset: no gun. WASD rolls a bouncy body with momentum. Hold the button to CHARGE (a ring closes in until
    /// the launch is ready; holding longer launches harder), release to LAUNCH toward the cursor with a shield arc on
    /// the front. The shield does the damage: small o bounces off what it hits (and rolls on through what it deletes, milestone
    /// 18); big O smashes straight through.
    /// A soft marker always shows where a launch would go, and streaks trail behind at speed.
    /// Upgrades add sparks (a ring on launch: <see cref="PlayerStats.LaunchShots"/>; a spray off walls:
    /// <see cref="PlayerStats.BounceSparks"/>) and crits on rams (<see cref="PlayerStats.CritChance"/>).
    /// </summary>
    public sealed class RollerMoveset : LetterMoveset
    {
        private const float Friction = 1.6f;          // per second, when not steering
        private const float ChargingSpeedFactor = 0.6f;
        private const float RelaunchDelay = 0.15f;
        private const float ImmunityGrace = 0.3f;
        /// <summary>After bouncing off a number: seconds until a charge can start again (open for the last 0.1 s of it).</summary>
        public const float BounceRecover = 0.4f;
        /// <summary>Slowest wall hit that still sprays sparks, and the gap between sprays.</summary>
        public const float SparkMinSpeed = 4f;
        public const float SparkCooldown = 0.2f;
        /// <summary>Fan of the wall-bounce spray, centred on the wall's normal.</summary>
        public const float SparkFanDegrees = 110f;

        private static PhysicsMaterial2D _bouncy;

        private readonly HashSet<EnemyController> _hitThisLaunch = new HashSet<EnemyController>();
        private readonly List<Collider2D> _ignored = new List<Collider2D>();

        private GameObject _root;
        private RollerExtras _extras;
        private SpriteRenderer _marker, _ring, _arc;
        private TrailRenderer _trail;

        private Vector2 _aimDir = Vector2.up;
        private Vector2 _pendingLaunch, _launchVelocity;
        private bool _charging;
        private float _chargeT;
        private float _launchUntil = float.MinValue, _immuneUntil = float.MinValue, _readyAt;
        private float _nextSparkAt = float.MinValue;
        // Home Key (milestone 10): where the launch began, and whether this launch is the roll back.
        private Vector2 _launchFrom;
        private bool _homeReturning, _wasLaunching;

        /// <summary>Launches that rolled back home (Home Key).</summary>
        public int HomeReturns { get; private set; }
        public bool Returning => _homeReturning && IsLaunching;
        public Vector2 LaunchOrigin => _launchFrom;

        public int Launches { get; private set; }
        /// <summary>Numbers hit by launches, all run (the results screen: hits per launch, the O's "hit %").</summary>
        public int LaunchHits { get; private set; }
        /// <summary>SHIFTed (and CAPS LOCK): no charge, a click launches, again and again, this far apart at the least.</summary>
        public const float RapidLaunchGap = 0.14f;
        /// <summary>Aim assist: a launch bends to the nearest number within this many degrees of your aim, this far out.</summary>
        public const float AssistDegrees = 14f, AssistRange = 11f;
        private bool _fireHeldLast;
        private float _rapidAt;
        /// <summary>Pinball Wizard: bounces this launch has taken (each adds damage and keeps it going).</summary>
        public int PinballBounces => _pinball;
        private int _pinball;
        private bool Pinball => Player.Stats.Has(Combo.PinballWizard);
        /// <summary>Smash straight through numbers: the big O, or any O with Wrecking Ball.</summary>
        private bool Smashes => Player.CurrentForm.passThrough || Player.Stats.Has(Combo.WreckingBall);
        public int Hits { get; private set; }
        public int CritHits { get; private set; }
        public int WallSprays { get; private set; }
        public float Speed { get; private set; }
        public bool IsCharging => _charging;
        public float ChargeTime => _chargeT;
        /// <summary>0 until the minimum charge is reached, then rises to 1 at full charge.</summary>
        public float ChargeFraction
        {
            get
            {
                float min = ChargeMin, max = ChargeMax;
                if (!_charging || _chargeT < min) return 0f;
                return max <= min ? 1f : Mathf.Clamp01((_chargeT - min) / (max - min));
            }
        }
        public bool ChargeReady => _charging && _chargeT >= ChargeMin;
        /// <summary>Seconds until a charge can start again (after a launch, or a bounce off a number cut it short).</summary>
        public float RecoverSeconds => _charging || IsLaunching ? 0f : Mathf.Max(0f, _readyAt - Time.time);
        /// <summary>Minimum hold before a release launches (form value x the run's charge-time upgrades).</summary>
        public float ChargeMin => Player.CurrentForm.chargeMin * ChargeTimeScale;
        /// <summary>Hold for the strongest launch.</summary>
        public float ChargeMax => Mathf.Max(0.05f, Player.CurrentForm.chargeMax * ChargeTimeScale);
        private float ChargeTimeScale => Mathf.Clamp(Player.Stats.ChargeTimeMul, 0.1f, 3f);
        /// <summary>Shield damage of the current launch before rounding (form ram x launch power x damage upgrades).</summary>
        public float RamDamage => DamageMath.Scale(Player.CurrentForm.ramDamage, Player.Stats) * Player.Stats.RamDamageMul * LastLaunchPower
                                  * (1f + ComboEffects.PinballDamagePerBounce * _pinball);
        public bool IsLaunching => Time.time < _launchUntil;
        public float LastLaunchPower { get; private set; } = 1f;
        public Vector2 AimDirection => _aimDir;
        public SpriteRenderer ShieldArc => _arc;
        public SpriteRenderer ChargeRing => _ring;
        public SpriteRenderer AimMarker => _marker;
        /// <summary>Shifted O powers through contact entirely; small o only while launching (+ a beat after).</summary>
        public override bool ContactImmune => DamageImmune || Player.IsShifted;
        /// <summary>
        /// Untouchable while launching and a beat after. Milestone 27 (the designer): no longer while charging: the wind-up can be hit.
        /// </summary>
        public override bool DamageImmune => IsLaunching || Time.time < _immuneUntil;

        // ---------- Milestone 27: shots slow a launch ----------

        /// <summary>The launch's speed now, as a share of what it set off at (1 = untouched; shots take it down).</summary>
        public float LaunchSpeedShare => IsLaunching ? _speedShare : 1f;
        /// <summary>Enemy shots launches have run into (erased, or a HEAVY one ploughed through), and launches they stopped.</summary>
        public int ShotsCaught { get; private set; }
        public int LaunchesStopped { get; private set; }
        private float _speedShare = 1f, _launchSpeed;

        /// <summary>What this launch counts for against shots: its hit (<see cref="RamDamage"/>), doubled in CAPS LOCK.</summary>
        public float ShotPush => RollerRules.Push(RamDamage, Player.CapsLocked);

        /// <summary>
        /// An enemy shot reached the O mid-launch: the launch erases it (a HEAVY one rolls on) and loses speed for its damage
        /// against the launch's own hit (<see cref="RollerRules.AfterShot"/>); slowed below <see cref="RollerRules.LaunchStopBelow"/>
        /// it stops, the shield dropping as after a bounce. Wrecking Ball ploughs through. Not launching: the shot is a hit as usual.
        /// </summary>
        public override bool CatchShot(Projectile shot)
        {
            if (shot == null || !IsLaunching) return false;
            Vector2 at = shot.transform.position;
            bool heavy = shot.Heavy;
            bool ploughs = Player.Stats.Has(Combo.WreckingBall);
            _speedShare = RollerRules.AfterShot(_speedShare, shot.Damage, ShotPush, heavy, ploughs);
            shot.Erase();
            ShotsCaught++;
            Color col = Player.CurrentForm.color;
            FeelService.Burst(at, Color.Lerp(col, Palette.Flash, 0.4f), 5, 4.5f);
            if (ploughs) return true;
            Vector2 dir = _launchVelocity.sqrMagnitude > 1e-6f ? _launchVelocity.normalized : _aimDir;
            _launchVelocity = dir * (_launchSpeed * _speedShare);
            Player.Body.linearVelocity = _launchVelocity;
            _pendingLaunch = _launchVelocity;
            if (RollerRules.Stopped(_speedShare)) StopLaunch(at);
            else AudioService.PlayPitched(SfxId.Hit, 0.3f, 0.7f + 0.5f * _speedShare, 0.02f);
            return true;
        }

        /// <summary>Shots stopped the launch: it ends where it is, the shield dropping as after a bounce.</summary>
        private void StopLaunch(Vector2 at)
        {
            LaunchesStopped++;
            _launchUntil = Time.time;
            _immuneUntil = Time.time + ImmunityGrace;
            _readyAt = Mathf.Min(_readyAt, Time.time + BounceRecover);
            _pendingLaunch = Vector2.zero;
            Player.Body.linearVelocity = _launchVelocity;
            FeelService.Ring(Player.transform.position, 1.1f, Palette.Danger, 0.2f, 0.2f);
            FeelService.Shake(0.15f);
            AudioService.PlayPitched(SfxId.Deny, 0.5f, 0.8f, 0.03f);
        }
        public override float DamageMultiplier => (Player.CapsLocked ? 0.5f : 1f) * (_charging ? RollerRules.ChargeDamageMul : 1f);

        protected override void OnAttach()
        {
            if (_bouncy == null) _bouncy = new PhysicsMaterial2D("Bouncy") { friction = 0f };
            _bouncy.bounciness = Player.CurrentForm.bounciness;
            Player.SetPhysicsMaterial(_bouncy);
            BuildVisuals();
        }

        /// <summary>Milestone 18: the O's own cards (Swash, Tab, Dot Leader) at work.</summary>
        public RollerExtras Extras => _extras;

        public override void Detach()
        {
            _extras?.Clear();
            EndLaunch();
            Player.SetPhysicsMaterial(null);
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>Numbers drawn in by the last charge tick (tests).</summary>
        public int Pulled { get; private set; }

        /// <summary>Pull Quote: while the launch charges, numbers near the O slide toward it (Σ and its kind don't).</summary>
        private void PullIn(Vector2 pos)
        {
            Pulled = 0;
            foreach (Collider2D c in Physics2D.OverlapCircleAll(pos, RollerRules.PullRadius))
            {
                var e = c.GetComponentInParent<EnemyController>();
                if (e == null || !e.IsAlive || e.IsBoss) continue;
                Vector2 to = pos - (Vector2)e.transform.position;
                if (to.magnitude < RollerRules.PullStop) continue;
                e.Shove(to.normalized * RollerRules.PullSpeed);
                Pulled++;
            }
        }

        public override void Tick(IPlayerInput input, float deltaTime)
        {
            var form = Player.CurrentForm;
            Vector2 pos = Player.transform.position;
            Vector2 toAim = input.AimWorld - pos;
            if (toAim.sqrMagnitude > 1e-4f) _aimDir = toAim.normalized;

            if (IsLaunching == false && _ignored.Count > 0) EndLaunch();
            bool launching = IsLaunching;
            if (_wasLaunching && !launching && !_homeReturning && Player.Stats.HomeKey && Player.ControlsEnabled) ReturnHome();
            _wasLaunching = IsLaunching;

            bool held = input.FireHeld;
            bool pressed = held && !_fireHeldLast;
            _fireHeldLast = held;
            if (Player.IsShifted && pressed && Time.time >= _rapidAt && Player.ControlsEnabled)
            {
                // UPPERCASE: every click is a launch at once, even out of the last one.
                if (IsLaunching) EndLaunch();
                _charging = true;
                _chargeT = ChargeMin;
                Launch(form);
                _charging = false;
                _rapidAt = Time.time + RapidLaunchGap;
            }
            else if (held && !_charging && !IsLaunching && Time.time >= _readyAt && !Player.IsShifted)
            {
                _charging = true;
                _chargeT = 0f;
            }
            if (_charging)
            {
                bool wasReady = ChargeReady;
                _chargeT += deltaTime;
                if (Player.Stats.PullQuote) PullIn(pos);
                if (!wasReady && ChargeReady && ChargeMin > 0f) AudioService.Play(SfxId.UiClick, 0.7f, 0f);
                if (!held)
                {
                    if (ChargeReady) Launch(form);
                    _charging = false; // released too early: fizzles
                }
            }

            UpdateVisuals(pos);
            _extras?.Tick();
        }

        /// <summary>The launch direction, bent to the nearest number close to where you aim (a little help, not a lock).</summary>
        private Vector2 Assisted(Vector2 aim)
        {
            Vector2 pos = Player.transform.position;
            EnemyController best = null;
            float bestScore = float.MaxValue;
            foreach (Collider2D c in Physics2D.OverlapCircleAll(pos, AssistRange))
            {
                var e = c.GetComponentInParent<EnemyController>();
                if (e == null || !e.IsAlive) continue;
                Vector2 to = (Vector2)e.transform.position - pos;
                float angle = Vector2.Angle(aim, to);
                if (angle > AssistDegrees) continue;
                float score = angle + to.magnitude * 0.5f;
                if (score < bestScore) { bestScore = score; best = e; }
            }
            return best != null ? ((Vector2)best.transform.position - pos).normalized : aim;
        }

        private void Launch(Data.LetterForm form)
        {
            float frac = ChargeFraction;
            _aimDir = Assisted(_aimDir);
            LastLaunchPower = 1f + form.launchPowerBonus * frac;
            _pendingLaunch = _aimDir * (form.dashSpeed * LastLaunchPower * Mathf.Max(0.1f, Player.Stats.LaunchSpeedMul));
            _launchVelocity = _pendingLaunch;
            _launchSpeed = _pendingLaunch.magnitude;
            _speedShare = 1f;
            _launchUntil = Time.time + form.launchSeconds * (1f + 0.5f * frac);
            _readyAt = _launchUntil + RelaunchDelay;
            _immuneUntil = _launchUntil + ImmunityGrace;
            _hitThisLaunch.Clear();
            _pinball = 0;
            Launches++;
            _launchFrom = Player.transform.position;
            _homeReturning = false;
            if (Smashes) IgnoreEnemies();
            // Asterism: a ring of sparks bursts out as you go.
            int ring = Player.Stats.LaunchShots;
            if (ring > 0) Player.FireSparks(_aimDir, ring, 360f * (ring - 1) / ring);
            AudioService.Play(SfxId.Dash, 0.9f, 0.05f);
            FeelService.Shake(0.1f + 0.15f * frac);
            if (Player.Punch != null) Player.Punch.Punch(-0.2f);
        }

        /// <summary>
        /// Home Key: the launch is over, so roll back to where it began, as a launch (shield up, ramming, untouchable): a
        /// boomerang through whatever you just went through.
        /// </summary>
        private void ReturnHome()
        {
            Vector2 pos = Player.transform.position;
            Vector2 back = _launchFrom - pos;
            float d = back.magnitude;
            if (d < 1.5f) return;
            var form = Player.CurrentForm;
            float speed = Mathf.Max(8f, form.dashSpeed * LastLaunchPower * Mathf.Max(0.1f, Player.Stats.LaunchSpeedMul) * 0.95f);
            _homeReturning = true;
            _pendingLaunch = back / d * speed;
            _launchVelocity = _pendingLaunch;
            _launchSpeed = speed;
            _speedShare = 1f;
            _launchUntil = Time.time + Mathf.Min(d / speed, 1f);
            _readyAt = _launchUntil + RelaunchDelay;
            _immuneUntil = _launchUntil + ImmunityGrace;
            _hitThisLaunch.Clear();
            if (Smashes) IgnoreEnemies();
            HomeReturns++;
            FeelService.Ring(_launchFrom, 0.8f, Player.CurrentForm.color, 0.25f, 0.2f);
            FeelService.Stream(pos, back / d * 5f, Player.CurrentForm.color, 5, 0.2f);
            AudioService.PlayPitched(SfxId.Dash, 0.7f, 1.25f, 0.05f);
        }

        public override Vector2 Velocity(IPlayerInput input, Vector2 current, float deltaTime, bool controlsEnabled)
        {
            var form = Player.CurrentForm;
            Vector2 v = current;
            Vector2 steer = controlsEnabled && input != null ? Vector2.ClampMagnitude(input.Move, 1f) : Vector2.zero;
            v += steer * (form.acceleration * deltaTime);

            if (_pendingLaunch != Vector2.zero)
            {
                v = _pendingLaunch;
                _pendingLaunch = Vector2.zero;
            }

            float max = form.moveSpeed * Player.SpeedMultiplier * (_charging ? ChargingSpeedFactor : 1f);
            if (!IsLaunching)
            {
                if (v.magnitude > max) v = Vector2.MoveTowards(v, v.normalized * max, form.acceleration * 2f * deltaTime);
                if (steer == Vector2.zero) v *= Mathf.Max(0f, 1f - Friction * deltaTime);
            }
            else if (Smashes)
            {
                SmashThrough(form);
            }

            Speed = v.magnitude;
            float radius = Mathf.Max(0.1f, Player.BodyRadius);
            float sign = v.x >= 0f ? -1f : 1f;
            Player.FacingDegrees += sign * Speed * deltaTime / radius * Mathf.Rad2Deg;
            return v;
        }

        /// <summary>Small o: the shield hits and the o bounces off (physics handles the bounce).</summary>
        public override void OnCollision(Collision2D collision)
        {
            var enemy = collision.collider.GetComponentInParent<EnemyController>();
            if (enemy == null)
            {
                if (IsLaunching && Pinball && !collision.collider.isTrigger && collision.contactCount > 0) WallBumper(collision);
                WallSparks(collision);
                return;
            }
            if (!IsLaunching || Smashes) return;
            Vector2 dir = ((Vector2)enemy.transform.position - (Vector2)Player.transform.position).normalized;
            if (HitWithShield(enemy, dir)) FeelService.Burst(collision.GetContact(0).point, Player.CurrentForm.color, 8, 6f);
            if (!enemy.IsAlive)
            {
                // Milestone 18: the shield rolls on through a number it deletes, at full speed and still launching (only what's
                // left standing bounces you off). Soaks: nearly every hit the o took came in the beat after a bounce.
                RollThrough(collision.collider);
                return;
            }
            // The o is heavier than a number, so physics alone would plough on: bounce it off explicitly.
            Vector2 off = Vector2.Reflect(_launchVelocity, -dir);
            if (Pinball && _pinball < ComboEffects.PinballMaxBounces)
            {
                // Pinball Wizard: off the number like a bumper, still launching, harder.
                Bumper(collision.GetContact(0).point, off);
                return;
            }
            Player.Body.linearVelocity = off * 0.7f;
            _launchUntil = Time.time; // shield drops after the bounce
            _immuneUntil = Time.time + ImmunityGrace;
            // Milestone 16: after a bounce the next charge can start BounceRecover later, always (it used to wait for the rest of
            // the cut-short launch: anything from 0.3 to 0.7 s with the shield down right beside the number you'd just hit,
            // depending on how long the launch would have been). The shield lingers ImmunityGrace, so ramming something
            // still leaves you open for a beat (BounceRecover - ImmunityGrace): the price of a hit. Soaks: with no gap at all,
            // holding the button made the O untouchable (every bot persona reached THE SUM, even on HARD).
            _readyAt = Mathf.Min(_readyAt, Time.time + BounceRecover);
        }

        /// <summary>
        /// Milestone 18: rams hit THE SUM (and its copies) this many times as hard. Soaks: with Σ open the O dealt it 8 damage a
        /// second to the A's 26 (the A's CAPS LOCK storm alone was 45% of its damage there), so its fights lasted three or four
        /// times as long and it met three times the summons. x2 overshot for the casual O; x1.5 too, once the O had its own cards.
        /// </summary>
        public const float SigmaRamMul = 2.5f; // milestone 27: 1.25 → 2 (the wind-up can be hit now: a shorter Σ fight); M28: 2 → 2.5 (it dealt Σ 11-13 a second to the A's 14-19)

        /// <summary>Σ's flashing numbers the shield broke in one hit (milestone 18).</summary>
        public int FlashBreaks { get; private set; }

        /// <summary>One of Σ's numbers, still flashing (its fuse lit, not yet a symbol): one ram deletes it.</summary>
        public static bool BreaksOnShield(EnemyController e) =>
            e != null && e.IsAlive && !e.IsSymbol && !e.IsBoss && e.Fuse != null && e.Fuse.Left > 0f;

        /// <summary>Launches that rolled on through a number they deleted (milestone 18).</summary>
        public int RollThroughs { get; private set; }

        private void RollThrough(Collider2D deleted)
        {
            RollThroughs++;
            Collider2D me = Player.BodyCollider;
            if (me != null && deleted != null)
            {
                Physics2D.IgnoreCollision(me, deleted, true);
                _ignored.Add(deleted);
            }
            Player.Body.linearVelocity = _launchVelocity;
            _pendingLaunch = _launchVelocity; // the next physics step keeps it (the contact already slowed the body)
        }

        /// <summary>Pinball Wizard: a wall bounce mid-launch keeps the launch going, at full speed, off the wall.</summary>
        private void WallBumper(Collision2D collision)
        {
            if (_pinball >= ComboEffects.PinballMaxBounces) return;
            ContactPoint2D contact = collision.GetContact(0);
            Vector2 away = (Vector2)Player.transform.position - contact.point;
            Vector2 normal = contact.normal;
            if (Vector2.Dot(normal, away) < 0f) normal = -normal;
            Vector2 v = _launchVelocity;
            Vector2 off = Vector2.Dot(v, normal) < 0f ? Vector2.Reflect(v, normal) : v;
            Bumper(contact.point, off);
        }

        private void Bumper(Vector2 point, Vector2 direction)
        {
            _pinball++;
            ComboEffects.PinballBounces++;
            float speed = Mathf.Max(_launchVelocity.magnitude, 1f);
            Vector2 v = (direction.sqrMagnitude > 1e-6f ? direction.normalized : -_launchVelocity.normalized) * speed;
            _launchVelocity = v;
            Player.Body.linearVelocity = v;
            _pendingLaunch = v; // the next physics step keeps it (the moveset sees last step's velocity)
            _launchUntil = Mathf.Max(_launchUntil, Time.time + PinballExtend);
            _readyAt = _launchUntil + RelaunchDelay;
            _immuneUntil = _launchUntil + ImmunityGrace;
            _hitThisLaunch.Clear(); // it can hit the same numbers again
            Color c = Color.Lerp(Player.CurrentForm.color, Palette.Combo, 0.5f);
            FeelService.Ring(point, 0.9f + 0.1f * _pinball, c, 0.2f, 0.2f);
            FeelService.Glow(point, 2f, new Color(c.r, c.g, c.b, 0.6f), 0.15f);
            FeelService.Burst(point, c, 10, 8f);
            FeelService.Pop(point + Vector2.up * 0.5f, $"x{1f + ComboEffects.PinballDamagePerBounce * _pinball:0.#}", Palette.Combo, 0.8f);
            FeelService.Shake(0.2f);
            AudioService.PlayPitched(SfxId.Pinball, 0.55f, 1f + 0.1f * _pinball, 0.03f);
        }

        /// <summary>Seconds each Pinball Wizard bounce adds to the launch.</summary>
        public const float PinballExtend = 0.35f;

        /// <summary>Hard Return: hitting a wall at speed sprays sparks back off it.</summary>
        private void WallSparks(Collision2D collision)
        {
            int n = Player.Stats.BounceSparks;
            if (n <= 0 || collision.collider.isTrigger || collision.collider.GetComponentInParent<Damageable>() != null) return;
            if (Time.time < _nextSparkAt || collision.relativeVelocity.magnitude < SparkMinSpeed || collision.contactCount == 0) return;
            _nextSparkAt = Time.time + SparkCooldown;
            ContactPoint2D contact = collision.GetContact(0);
            Vector2 away = (Vector2)Player.transform.position - contact.point;
            Vector2 normal = contact.normal;
            if (Vector2.Dot(normal, away) < 0f) normal = -normal;
            if (Player.FireSparks(normal, n, SparkFanDegrees) > 0) WallSprays++;
            FeelService.Burst(contact.point, Palette.Spark, 6, 6f);
        }

        /// <summary>Big O: everything it rolls over takes the hit; it doesn't stop.</summary>
        private void SmashThrough(Data.LetterForm form)
        {
            float r = Player.BodyRadius + 0.35f;
            foreach (Collider2D c in Physics2D.OverlapCircleAll(Player.transform.position, r))
            {
                var enemy = c.GetComponentInParent<EnemyController>();
                if (enemy == null || _hitThisLaunch.Contains(enemy)) continue;
                Vector2 away = ((Vector2)enemy.transform.position - (Vector2)Player.transform.position).normalized;
                Vector2 side = Vector2.Perpendicular(Player.Body.linearVelocity.normalized);
                if (Vector2.Dot(side, away) < 0f) side = -side;
                HitWithShield(enemy, (away + side).normalized);
            }
        }

        private bool HitWithShield(EnemyController enemy, Vector2 dir)
        {
            if (!_hitThisLaunch.Add(enemy)) return false;
            LaunchHits++;
            int damage = DamageMath.Roll(RamDamage * (enemy.IsBoss ? SigmaRamMul : 1f), Random.value);
            Vector2 at = enemy.transform.position;
            // Milestone 18: a number Σ has just put down, still flashing before it SHIFTs by itself, breaks on the shield in one
            // hit (the A shoots them down; the O couldn't get one in two seconds, and they were what killed it at Σ).
            bool breaks = BreaksOnShield(enemy);
            if (breaks)
            {
                damage = Mathf.Max(damage, enemy.Damageable.Health.Current);
                FlashBreaks++;
                FeelService.Ring(at, 1.3f, Palette.Flash, 0.18f, 0.25f);
            }
            Dealer was = Dealers.Push(Dealer.Ram);
            bool rammed = Blast.PlayerHit(enemy.Damageable, damage, Player.Stats, dir, out bool crit, out damage);
            Dealers.Pop(was);
            if (!rammed) return false;
            Hits++;
            if (crit) CritHits++;
            _extras?.OnRamHit(enemy, damage, dir);
            // Wrecking Ball: every hit sends a shockwave through the crowd.
            if (Player.Stats.Has(Combo.WreckingBall))
                ComboEffects.WreckShock(at, damage, Player.RingSprite, Color.Lerp(Player.CurrentForm.color, Palette.Combo, 0.35f), Player.SizeScale);
            FeelService.Shake(0.15f + 0.02f * damage);
            FeelService.HitStop(0.03f);
            return true;
        }

        private void IgnoreEnemies()
        {
            Collider2D me = Player.BodyCollider;
            if (me == null) return;
            foreach (EnemyController e in Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            foreach (Collider2D c in e.GetComponents<Collider2D>())
            {
                Physics2D.IgnoreCollision(me, c, true);
                _ignored.Add(c);
            }
        }

        private void EndLaunch()
        {
            Collider2D me = Player != null ? Player.BodyCollider : null;
            foreach (Collider2D c in _ignored)
                if (c != null && me != null) Physics2D.IgnoreCollision(me, c, false);
            _ignored.Clear();
        }

        // ---------- Visuals ----------

        private void BuildVisuals()
        {
            // Not parented to the player: the body rolls, but the marker/arc/ring must keep their own orientation.
            _root = new GameObject("RollerFX");

            _marker = MakeSprite("AimMarker", Player.ArrowSprite, 9);
            _ring = MakeSprite("ChargeRing", Player.RingSprite, 11);
            _arc = MakeSprite("ShieldArc", Player.ArcSprite, 12);
            _ring.enabled = false;
            _arc.enabled = false;

            var trailGo = new GameObject("Streaks");
            trailGo.transform.SetParent(_root.transform, false);
            _trail = trailGo.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = Player.TrailMaterial;
            _trail.time = 0.22f;
            _trail.minVertexDistance = 0.05f;
            _trail.sortingOrder = 8;
            _trail.emitting = false;
            _extras = new RollerExtras(this, Player, _root.transform);
        }

        private SpriteRenderer MakeSprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void UpdateVisuals(Vector2 pos)
        {
            if (_root == null) return;
            var form = Player.CurrentForm;
            Color col = form.color;
            float radius = Player.BodyRadius;

            // Aim marker: a soft chevron just outside the body, pointing where a launch would go.
            float charge = _charging ? (ChargeReady ? 0.6f + 0.4f * ChargeFraction : 0.35f) : 0.18f;
            float markerDist = radius + 0.45f + (_charging ? 0.35f * ChargeFraction : 0f);
            _marker.transform.SetPositionAndRotation(pos + _aimDir * markerDist, Quaternion.FromToRotation(Vector3.up, _aimDir));
            _marker.transform.localScale = Vector3.one * (0.45f + 0.35f * (_charging ? ChargeFraction : 0f));
            _marker.color = new Color(col.r, col.g, col.b, charge);
            _marker.enabled = !IsLaunching;

            // Charge ring: closes in on the o until the launch is ready, then pulses brighter as it fills.
            _ring.enabled = _charging;
            if (_charging)
            {
                float closing = ChargeMin > 0f ? Mathf.Clamp01(_chargeT / ChargeMin) : 1f;
                float size = Mathf.Lerp(radius * 2f + 2.2f, radius * 2f + 0.35f, closing);
                _ring.transform.SetPositionAndRotation(pos, Quaternion.identity);
                _ring.transform.localScale = Vector3.one * size;
                Color rc = ChargeReady
                    ? Color.Lerp(col, Palette.Flash, 0.3f + 0.4f * ChargeFraction * (0.5f + 0.5f * Mathf.Sin(Time.time * 18f)))
                    : new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.35f + 0.4f * closing);
                _ring.color = rc;
            }

            // Shield arc: on the front, in the direction of travel, while launching.
            _arc.enabled = IsLaunching;
            if (IsLaunching)
            {
                Vector2 v = Player.Body.linearVelocity;
                Vector2 dir = v.sqrMagnitude > 0.01f ? v.normalized : _aimDir;
                float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg; // arc sprite bulges toward +x
                float size = radius * 2f + 0.5f;
                _arc.transform.SetPositionAndRotation(pos + dir * 0.08f, Quaternion.Euler(0f, 0f, ang));
                _arc.transform.localScale = Vector3.one * size;
                _arc.color = form.passThrough ? Color.Lerp(col, Palette.Flash, 0.4f) : new Color(col.r, col.g, col.b, 0.9f);
            }

            // Streaks behind when actually moving fast.
            _trail.transform.position = pos;
            _trail.emitting = Speed > 3f;
            _trail.widthMultiplier = radius * (IsLaunching ? 1.6f : 1.1f);
            _trail.startColor = new Color(col.r, col.g, col.b, IsLaunching ? 0.7f : 0.35f);
            _trail.endColor = new Color(col.r, col.g, col.b, 0f);
        }
    }
}
