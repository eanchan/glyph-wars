using GameOff.Game.Audio;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "!" — the beam sword. Comes at you with its blade out, sweeping it continuously left and right across a 60° arc
    /// centred on you, leaving a fading trace. Getting caught by the blade hurts and shoves you.
    /// </summary>
    public sealed class BatAbility : SymbolAbility
    {
        private const int TracePoints = 14;

        public float Reach = 2.6f;
        public float ArcDegrees = 60f;
        public float SweepPeriod = 0.8f; // one full left-right-left cycle
        public float HitAngle = 12f;     // how close the blade must pass to you
        public int SwingDamage = PlayerHp.BatSwing;
        public float SwingKnockback = 12f;

        private LineRenderer _blade, _trace;
        private readonly Vector3[] _tips = new Vector3[TracePoints];
        private float _phase;
        private float _lastSide;

        public int Sweeps { get; private set; }
        public int Hits { get; private set; }
        public Vector2 BladeDirection { get; private set; } = Vector2.up;

        /// <summary>
        /// Milestone 19's one soak adjustment: 2.9 (was 3.4 x the old global 0.85 = 2.89): with six numbers on wave 1 and the
        /// symbols' new x1 speed, the ! caught the casual bot on wave 1 in 5 of 34 runs. Every other symbol keeps the faster chase.
        /// </summary>
        protected override float ChaseSpeed => 2.9f;
        protected override float StopDistance => 1.6f;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            Reach *= SymbolRules.BatReachMul(LateLevel); // milestone 19: a longer blade in later waves
            _blade = MakeLine("Blade", LateLevel > 0 ? 0.16f : 0.12f, 2);
            _trace = MakeLine("Trace", 0.2f, TracePoints);
            for (int i = 0; i < TracePoints; i++) _tips[i] = transform.position;
        }

        private void Update()
        {
            if (Player == null) return;
            Vector2 pos = transform.position;
            Vector2 toPlayer = ToPlayer.sqrMagnitude > 1e-4f ? ToPlayer.normalized : Vector2.up;

            _phase += Dt / SweepPeriod;
            float side = Mathf.Sin(_phase * Mathf.PI * 2f);
            if (Mathf.Sign(side) != Mathf.Sign(_lastSide) && _lastSide != 0f)
            {
                Sweeps++;
                AudioService.Play(SfxId.Swing, 0.3f, 0.15f);
            }
            _lastSide = side;

            BladeDirection = AimMath.Rotate(toPlayer, side * ArcDegrees * 0.5f);
            if (AimMath.TryGetFacingAngle(Vector2.zero, BladeDirection, out float a))
                Visual.rotation = Quaternion.Euler(0f, 0f, a);

            Vector2 tip = pos + BladeDirection * Reach;
            _blade.SetPosition(0, pos + BladeDirection * 0.4f);
            _blade.SetPosition(1, tip);
            _blade.startColor = new Color(1f, 1f, 1f, 0.9f);
            _blade.endColor = new Color(1f, 1f, 1f, 0.5f);

            for (int i = TracePoints - 1; i > 0; i--) _tips[i] = _tips[i - 1];
            _tips[0] = pos + BladeDirection * (Reach * 0.85f);
            _trace.SetPositions(_tips);
            Color c = Palette.Symbol;
            _trace.startColor = new Color(1f, 1f, 1f, 0.6f);
            _trace.endColor = new Color(c.r, c.g, c.b, 0f);

            TryHit(pos, toPlayer);
        }

        private void TryHit(Vector2 pos, Vector2 toPlayer)
        {
            if (!PlayerAlive) return;
            Vector2 to = (Vector2)Player.transform.position - pos;
            if (to.magnitude > Reach + Player.CurrentForm.colliderRadius) return;
            if (Vector2.Angle(BladeDirection, to) > HitAngle) return;
            if (HitPlayer(Scaled(SwingDamage), toPlayer, DamageKind.Beam))
            {
                Hits++;
                Player.Knockback(toPlayer * SwingKnockback);
            }
        }

        private LineRenderer MakeLine(string name, float width, int points)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Enemy.LineMaterial;
            lr.useWorldSpace = true;
            lr.positionCount = points;
            lr.widthMultiplier = width;
            lr.sortingOrder = 7;
            return lr;
        }
    }
}
