using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Traits a number can carry in later waves (milestone 6), on top of its digit/symbol. Flags: one number can carry
    /// several (up to 2 in waves 7-8, more in endless). Rules and numbers live in <see cref="AffixRules"/>; the number's
    /// <c>EnemyAffixes</c> component plays them and makes each one readable (aura ring, tint, a superscript marker).
    /// They stay through the digit → symbol SHIFT.
    /// </summary>
    [Flags]
    public enum EnemyAffix
    {
        None = 0,
        /// <summary>Its hits (touch, shots, powers) chill you: -40% move speed for 1.5 s.</summary>
        Frost = 1 << 0,
        /// <summary>+50% HP; every hit deals 1 less (never below 1); crits ignore it, a blast strips it for good.</summary>
        Armored = 1 << 1,
        /// <summary>+40% move speed and power tempo.</summary>
        Swift = 1 << 2,
        /// <summary>Explodes 0.5 s after it is deleted: hurts you and the numbers around it, erases enemy shots.</summary>
        Volatile = 1 << 3,
        /// <summary>Heals 1 HP a second after 2 s without being hit; burn or poison stop it.</summary>
        Regenerating = 1 << 4,
        /// <summary>A hex shield blocks its first 3 hits.</summary>
        Shielded = 1 << 5,
        /// <summary>Heals when it hurts you.</summary>
        Vampiric = 1 << 6,
        /// <summary>Hatches two weaker numbers of a lower digit when deleted.</summary>
        Brood = 1 << 7,
        /// <summary>
        /// Deep endless only (milestone 10, from <see cref="AffixRules.HeavyFromWave"/>): it fires heavy shots at you that your
        /// shots can't cancel (they soak bullets up); only a SHIFT shockwave or a bomb clears them. Never in the random roll.
        /// </summary>
        Heavy = 1 << 8,
    }
}
