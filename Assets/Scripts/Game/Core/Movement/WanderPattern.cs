using UnityEngine;

namespace GameOff.Game.Core.Movement
{
    /// <summary>
    /// Drifts in a random direction, picking a new one every few seconds, steering back from the arena edge,
    /// and leaning toward the player when they come within <see cref="AggroRadius"/>.
    /// </summary>
    public sealed class WanderPattern : IMovementPattern
    {
        private readonly System.Random _rng;
        private Vector2 _direction;
        private float _timer;

        public WanderPattern(float speed, int seed, float aggroRadius = 6f, float aggroWeight = 0.6f)
        {
            Speed = speed;
            AggroRadius = aggroRadius;
            AggroWeight = aggroWeight;
            _rng = new System.Random(seed);
            PickDirection();
        }

        public float Speed { get; set; }
        public float AggroRadius { get; set; }
        /// <summary>0 = ignore the player, 1 = beeline once in range.</summary>
        public float AggroWeight { get; set; }
        public float MinTurnInterval { get; set; } = 1.2f;
        public float MaxTurnInterval { get; set; } = 3f;
        public float EdgeMargin { get; set; } = 1.5f;
        public Vector2 Direction => _direction;

        public Vector2 Step(in MoveContext ctx)
        {
            _timer -= ctx.DeltaTime;
            if (_timer <= 0f) PickDirection();

            Vector2 dir = _direction;

            // Steer back toward the middle near the edges (and remember it, so we don't hug the wall).
            var inner = new Rect(ctx.Bounds.xMin + EdgeMargin, ctx.Bounds.yMin + EdgeMargin,
                ctx.Bounds.width - EdgeMargin * 2f, ctx.Bounds.height - EdgeMargin * 2f);
            if (!inner.Contains(ctx.Position))
            {
                Vector2 toCenter = ctx.Bounds.center - ctx.Position;
                if (toCenter.sqrMagnitude > 1e-6f)
                {
                    _direction = toCenter.normalized;
                    dir = _direction;
                }
            }
            else if (ctx.HasPlayer && AggroWeight > 0f)
            {
                Vector2 toPlayer = ctx.PlayerPosition - ctx.Position;
                float dist = toPlayer.magnitude;
                if (dist > 1e-3f && dist < AggroRadius)
                    dir = Vector2.Lerp(dir, toPlayer / dist, AggroWeight).normalized;
            }

            return dir * Speed;
        }

        private void PickDirection()
        {
            float angle = (float)_rng.NextDouble() * Mathf.PI * 2f;
            _direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            _timer = Mathf.Lerp(MinTurnInterval, MaxTurnInterval, (float)_rng.NextDouble());
        }
    }
}
