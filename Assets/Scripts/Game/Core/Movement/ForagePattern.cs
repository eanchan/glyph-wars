using UnityEngine;

namespace GameOff.Game.Core.Movement
{
    /// <summary>
    /// Plain digits: wander, but head for the nearest power-up (<see cref="MoveContext.Goal"/>) once it is
    /// within <see cref="SenseRadius"/>. Digits are after the power-ups, not you.
    /// </summary>
    public sealed class ForagePattern : IMovementPattern
    {
        private readonly WanderPattern _wander;

        public ForagePattern(float speed, int seed, float senseRadius = 9f, float seekSpeedMultiplier = 1.35f)
        {
            _wander = new WanderPattern(speed, seed, aggroWeight: 0f);
            SenseRadius = senseRadius;
            SeekSpeed = speed * seekSpeedMultiplier;
        }

        public float SenseRadius { get; set; }
        public float SeekSpeed { get; set; }
        public bool Seeking { get; private set; }

        public Vector2 Step(in MoveContext ctx)
        {
            Vector2 wander = _wander.Step(ctx);
            if (ctx.HasGoal)
            {
                Vector2 to = ctx.Goal - ctx.Position;
                float d = to.magnitude;
                if (d < SenseRadius && d > 1e-3f)
                {
                    Seeking = true;
                    return to / d * SeekSpeed;
                }
            }
            Seeking = false;
            return wander;
        }
    }

    /// <summary>
    /// Powered-up symbols: head for the player (plus an optional <see cref="Offset"/>, e.g. brackets flanking),
    /// stopping at <see cref="StopDistance"/>.
    /// </summary>
    public sealed class ChasePattern : IMovementPattern
    {
        public ChasePattern(float speed, float stopDistance = 0f)
        {
            Speed = speed;
            StopDistance = stopDistance;
        }

        public float Speed { get; set; }
        public float StopDistance { get; set; }
        public Vector2 Offset { get; set; }

        public Vector2 Step(in MoveContext ctx)
        {
            if (!ctx.HasPlayer) return Vector2.zero;
            Vector2 to = ctx.PlayerPosition + Offset - ctx.Position;
            float d = to.magnitude;
            if (d <= Mathf.Max(StopDistance, 0.1f)) return Vector2.zero;
            return to / d * Speed;
        }
    }
}
