using GameOff.Game.Audio;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "^" — the arrowhead. Points at you, flashes for 0.45 s, then dashes in a straight line THROUGH where you were and
    /// ~16 units beyond, leaving a burning streak that hurts for a moment. Then it rests and turns around.
    /// <para>Milestone 11 (it came at you from off screen and hit for 3 of 8 HP): it only lines up a dash when it is on
    /// screen and within <see cref="TriggerRange"/> (was 10), and the dash hits for <see cref="PlayerHp.DasherDash"/>.</para>
    /// </summary>
    public sealed class DasherAbility : SymbolAbility
    {
        /// <summary>Milestone 19: 7 → 9.5 ("the ^ starts its attack from a bit further away"); milestone 21: 8.5 (<see cref="SymbolRules.DasherRange"/>).</summary>
        public float TriggerRange = SymbolRules.DasherRange;
        /// <summary>It must be this far inside the camera's view (world units) to start a dash: you see it coming.</summary>
        public float OnScreenMargin = 0.8f;
        public float Telegraph = 0.5f;
        public float DashSpeed = 19f;
        public float Overshoot = 12f;
        public float Recover = 1.2f;
        public int DashDamage = PlayerHp.DasherDash;
        public float StreakSeconds = 1.2f;
        public float StreakHalfWidth = 0.3f;
        public int StreakDamage = PlayerHp.DasherStreak;

        /// <summary>Times it was close enough but off screen, so it held its dash (tests).</summary>
        public int HeldOffScreen { get; private set; }

        private enum Phase { Chase, Aim, Dash, Recover }

        private Phase _phase;
        private float _t, _dashDuration, _aimFor = 0.5f;
        private Vector2 _dir = Vector2.up, _start;
        private LineRenderer _streak;
        private Vector2 _streakA, _streakB;
        private float _streakUntil = float.MinValue;
        private bool _passingPlayer, _hitThisDash;

        public int Dashes { get; private set; }
        /// <summary>Milestone 19: dashes left in this run of dashes (late levels dash 2 or 3 times in a row).</summary>
        private int _chainLeft;
        /// <summary>The re-aim between dashes in a row (shorter than the first).</summary>
        public const float ChainTelegraph = 0.32f;
        public bool IsDashing => _phase == Phase.Dash;
        /// <summary>It's flashing, about to dash (and for how long so far, and how long it will): the bot reads it like you would.</summary>
        public bool Aiming => _phase == Phase.Aim;
        public float AimTime => _phase == Phase.Aim ? _t : 0f;
        public float AimFor => _aimFor;
        /// <summary>Where it's pointing (it keeps turning to you until it commits).</summary>
        public Vector2 Heading => _dir;
        public bool StreakActive => Time.time < _streakUntil;
        public Vector2 DashStart => _start;
        public float DashLength { get; private set; }

        protected override float ChaseSpeed => 2.2f;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            var go = new GameObject("Streak");
            go.transform.SetParent(transform, false);
            _streak = go.AddComponent<LineRenderer>();
            _streak.sharedMaterial = enemy.LineMaterial;
            _streak.useWorldSpace = true;
            _streak.positionCount = 2;
            _streak.sortingOrder = 3;
            _streak.enabled = false;
        }

        public override Vector2 ModifyVelocity(Vector2 desired) => _phase switch
        {
            Phase.Chase => desired,
            Phase.Dash => _dir * DashSpeed,
            Phase.Recover => desired * 0.25f,
            _ => Vector2.zero,
        };

        private void Update()
        {
            _t += Dt;
            if ((_phase == Phase.Chase || _phase == Phase.Aim || _phase == Phase.Recover) && Player != null && ToPlayer.sqrMagnitude > 1e-4f)
                _dir = ToPlayer.normalized; // keeps turning to face you until it commits
            if (AimMath.TryGetFacingAngle(Vector2.zero, _dir, out float angle))
                Visual.rotation = Quaternion.Euler(0f, 0f, angle);

            switch (_phase)
            {
                case Phase.Chase:
                    if (PlayerAlive && ToPlayer.magnitude < TriggerRange)
                    {
                        if (!OnScreen())
                        {
                            HeldOffScreen++;
                            break;
                        }
                        _phase = Phase.Aim;
                        _t = 0f;
                        _chainLeft = SymbolRules.DasherDashes(LateLevel) - 1;
                        // Milestone 21: a longer first flash while it's plain (waves 1-5).
                        _aimFor = Mathf.Max(Telegraph, SymbolRules.DasherTelegraph(LateLevel));
                    }
                    break;
                case Phase.Aim:
                    Tint(Mathf.PingPong(_t * 14f, 1f) > 0.5f ? Palette.Flash : Enemy.BaseColor);
                    if (_t >= _aimFor)
                    {
                        _phase = Phase.Dash;
                        _t = 0f;
                        Dashes++;
                        _start = transform.position;
                        DashLength = ToPlayer.magnitude + Overshoot;
                        _dashDuration = DashLength / DashSpeed;
                        Enemy.ContactDamage = Scaled(DashDamage);
                        SetPassThroughPlayer(true); // it cuts straight through you instead of stopping on you
                        _hitThisDash = false;
                        ResetTint();
                        AudioService.Play(SfxId.Dash, 1f, 0.1f);
                    }
                    break;
                case Phase.Dash:
                    if (!_hitThisDash && PlayerAlive && ToPlayer.magnitude < Player.CurrentForm.colliderRadius + 0.5f &&
                        HitPlayer(Scaled(DashDamage), Vector2.Perpendicular(_dir), DamageKind.Contact))
                        _hitThisDash = true;
                    _streakA = _start;
                    _streakB = transform.position;
                    _streakUntil = Time.time + StreakSeconds;
                    if (_t >= _dashDuration || (_t > 0.15f && Enemy.Body.linearVelocity.magnitude < DashSpeed * 0.3f * Enemy.SpeedScale))
                    {
                        _phase = Phase.Recover;
                        _t = 0f;
                        Enemy.ContactDamage = PlayerHp.SymbolTouch;
                        SetPassThroughPlayer(false);
                        if (_chainLeft > 0 && PlayerAlive)
                        {
                            // Milestone 19: in later waves it turns and goes again at once (a quicker flash).
                            _chainLeft--;
                            _phase = Phase.Aim;
                            _aimFor = ChainTelegraph;
                        }
                    }
                    break;
                case Phase.Recover:
                    if (_t >= Recover) _phase = Phase.Chase;
                    break;
            }

            UpdateStreak();
        }

        /// <summary>Inside the main camera's view, <see cref="OnScreenMargin"/> in from the edges (no camera: true).</summary>
        public bool OnScreen()
        {
            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic) return true;
            Vector2 c = cam.transform.position;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector2 p = transform.position;
            return Mathf.Abs(p.x - c.x) <= halfW - OnScreenMargin && Mathf.Abs(p.y - c.y) <= halfH - OnScreenMargin;
        }

        private void SetPassThroughPlayer(bool on)
        {
            if (Player == null || Player.BodyCollider == null || _passingPlayer == on) return;
            foreach (Collider2D c in GetComponents<Collider2D>()) Physics2D.IgnoreCollision(c, Player.BodyCollider, on);
            _passingPlayer = on;
        }

        private void OnDisable() => SetPassThroughPlayer(false);

        private void UpdateStreak()
        {
            bool on = StreakActive;
            _streak.enabled = on;
            if (!on) return;
            // A hot, flickering band with sparks: clearly something you don't want to stand in.
            float life = Mathf.Clamp01((_streakUntil - Time.time) / StreakSeconds);
            float flicker = 0.75f + 0.25f * Mathf.Sin(Time.time * 40f) * Random.Range(0.5f, 1f);
            _streak.SetPosition(0, _streakA);
            _streak.SetPosition(1, _streakB);
            _streak.widthMultiplier = (0.35f + 0.3f * life) * flicker;
            Color hot = Palette.Danger, core = new Color(1f, 0.85f, 0.3f);
            _streak.startColor = new Color(hot.r, hot.g, hot.b, 0.5f * life * flicker);
            _streak.endColor = new Color(core.r, core.g, core.b, 0.95f * life * flicker);
            if (Random.value < 0.35f)
                Feel.FeelService.Burst(Vector2.Lerp(_streakA, _streakB, Random.value), hot, 1, 2.5f);

            if (!PlayerAlive) return;
            Vector2 p = Player.transform.position;
            if (Geometry2D.DistanceToSegment(p, _streakA, _streakB) <= StreakHalfWidth + Player.CurrentForm.colliderRadius)
                HitPlayer(Scaled(StreakDamage), Vector2.Perpendicular(_dir));
        }
    }
}
