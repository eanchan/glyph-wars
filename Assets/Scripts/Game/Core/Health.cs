using System;

namespace GameOff.Game.Core
{
    /// <summary>Integer hit points. Plain C# so it can be unit tested and shared by players, enemies and props.</summary>
    public sealed class Health
    {
        public Health(int max)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max), "Max health must be positive.");
            Max = max;
            Current = max;
        }

        public int Max { get; private set; }
        public int Current { get; private set; }
        public bool IsDead => Current <= 0;

        /// <summary>(current, delta) after every change.</summary>
        public event Action<int, int> Changed;
        public event Action Died;

        /// <summary>Applies damage, clamped to remaining health. Returns the amount actually removed.</summary>
        public int TakeDamage(int amount)
        {
            if (amount <= 0 || IsDead) return 0;
            int applied = Math.Min(amount, Current);
            Current -= applied;
            Changed?.Invoke(Current, -applied);
            if (IsDead) Died?.Invoke();
            return applied;
        }

        /// <summary>
        /// Changes max HP (upgrades). Gaining max also heals the gain; losing it trims current HP to fit (never to 0).
        /// </summary>
        public void SetMax(int max)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max), "Max health must be positive.");
            int delta = max - Max;
            if (delta == 0) return;
            Max = max;
            int before = Current;
            if (IsDead) return;
            Current = delta > 0 ? Math.Min(Max, Current + delta) : Math.Max(1, Math.Min(Current, Max));
            if (Current != before) Changed?.Invoke(Current, Current - before);
        }

        /// <summary>Restores health up to Max (no effect when dead). Returns the amount actually restored.</summary>
        public int Heal(int amount)
        {
            if (amount <= 0 || IsDead) return 0;
            int applied = Math.Min(amount, Max - Current);
            if (applied == 0) return 0;
            Current += applied;
            Changed?.Invoke(Current, applied);
            return applied;
        }
    }
}
