using System;

namespace GameOff.Game.Core
{
    /// <summary>A simple "ready every N seconds" gate for weapons and abilities.</summary>
    public sealed class Cooldown
    {
        private float _remaining;

        public Cooldown(float interval) { Interval = interval; }

        public float Interval { get; set; }
        public float Remaining => _remaining;
        public bool Ready => _remaining <= 0f;

        public void Tick(float deltaTime)
        {
            if (_remaining > 0f) _remaining = Math.Max(0f, _remaining - deltaTime);
        }

        /// <summary>If ready, starts the cooldown and returns true.</summary>
        public bool TryConsume()
        {
            if (!Ready) return false;
            _remaining = Interval;
            return true;
        }

        public void Reset() => _remaining = 0f;
    }
}
