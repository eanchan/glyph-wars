using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 26 (playtest, E5: "a hidden ease at low health"): as your HP drops below <see cref="Start"/> of the maximum,
    /// enemies (Σ and the subtotal too) fire a little less often, hit a little less and move a little slower. It scales in
    /// linearly and is full from <see cref="Full"/> down: 20% fewer shots, 20% lighter hits, 10% slower. Never shown.
    /// </summary>
    public static class LowHealthEase
    {
        /// <summary>The ease starts below this share of your HP and is full at <see cref="Full"/> and below.</summary>
        public const float Start = 0.5f, Full = 0.2f;
        /// <summary>At full ease: this much less often they fire, this much less their hits do, this much slower they move.</summary>
        public const float FireCut = 0.2f, DamageCut = 0.2f, MoveCut = 0.1f;

        /// <summary>0 at <see cref="Start"/> of your HP and above, 1 at <see cref="Full"/> and below, linear between.</summary>
        public static float Amount(float hpFraction)
        {
            if (float.IsNaN(hpFraction)) return 0f;
            return Mathf.Clamp01((Start - hpFraction) / (Start - Full));
        }

        /// <summary>Enemy fire rate x this (1 to 0.8): their shot timers run this fast.</summary>
        public static float FireRateMul(float hpFraction) => 1f - FireCut * Amount(hpFraction);
        /// <summary>An enemy hit on you x this (1 to 0.8).</summary>
        public static float DamageMul(float hpFraction) => 1f - DamageCut * Amount(hpFraction);
        /// <summary>Enemy movement x this (1 to 0.9).</summary>
        public static float MoveMul(float hpFraction) => 1f - MoveCut * Amount(hpFraction);
    }
}
