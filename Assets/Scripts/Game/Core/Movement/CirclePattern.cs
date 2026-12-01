using System;
using UnityEngine;

namespace GameOff.Game.Core.Movement
{
    /// <summary>
    /// Milestone 19 ("making the number move around where the sum is"): circles a moving centre (Σ) at the radius it started
    /// at, <see cref="Speed"/> units a second along the circle, easing back onto its radius, and staying inside the arena.
    /// Σ's numbers do this while they flash, until they SHIFT and come for you.
    /// </summary>
    public sealed class CirclePattern : IMovementPattern
    {
        private readonly Func<Vector2> _center;
        private float _radius = -1f;

        public CirclePattern(Func<Vector2> center, float speed, float sign, float minRadius = 3f, float maxRadius = 9f)
        {
            _center = center ?? throw new ArgumentNullException(nameof(center));
            Speed = speed;
            Sign = sign < 0f ? -1f : 1f;
            MinRadius = minRadius;
            MaxRadius = maxRadius;
        }

        public float Speed { get; set; }
        /// <summary>+1 anticlockwise, -1 clockwise.</summary>
        public float Sign { get; }
        public float MinRadius { get; }
        public float MaxRadius { get; }
        public float Radius => _radius;

        public Vector2 Step(in MoveContext ctx)
        {
            Vector2 c = _center();
            Vector2 off = ctx.Position - c;
            float d = off.magnitude;
            if (d < 1e-3f) return Vector2.right * Speed;
            if (_radius < 0f) _radius = Mathf.Clamp(d, MinRadius, MaxRadius);
            Vector2 radial = off / d;
            Vector2 tangent = new Vector2(-radial.y, radial.x) * Sign;
            // Back onto its circle, gently (it stays readable as a ring round Σ, not a swarm).
            Vector2 v = tangent * Speed + radial * Mathf.Clamp((_radius - d) * 1.5f, -Speed, Speed);
            // Inside the arena: no circling through a wall.
            Rect b = ctx.Bounds;
            const float margin = 1.2f;
            if (ctx.Position.x < b.xMin + margin && v.x < 0f) v.x = -v.x;
            if (ctx.Position.x > b.xMax - margin && v.x > 0f) v.x = -v.x;
            if (ctx.Position.y < b.yMin + margin && v.y < 0f) v.y = -v.y;
            if (ctx.Position.y > b.yMax - margin && v.y > 0f) v.y = -v.y;
            return v;
        }
    }
}
