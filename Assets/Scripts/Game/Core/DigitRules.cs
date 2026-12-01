using System;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Digit enemies keep their identity; HP grows with the number: (digit + 3) × 1.5, so 1 → 6 HP … 9 → 18 HP,
    /// and 0 (the top of the row) is the toughest at 20. Waves scale it further with <see cref="Scaled"/>.
    /// </summary>
    public static class DigitRules
    {
        public const int BaseHp = 3;
        public const float HpScale = 1.5f;

        public static int HpForDigit(int digit)
        {
            if (digit < 0 || digit > 9) throw new ArgumentOutOfRangeException(nameof(digit));
            int raw = (digit == 0 ? 10 : digit) + BaseHp;
            return Mathf.RoundToInt(raw * HpScale);
        }

        /// <summary>HP after a wave multiplier (never below 1).</summary>
        public static int Scaled(int hp, float multiplier) => Mathf.Max(1, Mathf.RoundToInt(hp * multiplier));
    }
}
