using UnityEngine;

namespace GameOff.Game.Core.Movement
{
    /// <summary>What a movement pattern can see each physics step.</summary>
    public struct MoveContext
    {
        public Vector2 Position;
        public Vector2 PlayerPosition;
        public bool HasPlayer;
        /// <summary>Something worth moving toward (the nearest power-up), if any.</summary>
        public Vector2 Goal;
        public bool HasGoal;
        public Rect Bounds;
        public float DeltaTime;
    }

    /// <summary>
    /// Enemy movement strategy. Returns the desired velocity (units/second) for this step.
    /// Add new behaviours (orbit, dash, zig-zag, formation...) as new implementations; enemies just hold one.
    /// </summary>
    public interface IMovementPattern
    {
        Vector2 Step(in MoveContext ctx);
    }
}
