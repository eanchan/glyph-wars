using System;

namespace GameOff.Game.Core
{
    /// <summary>The four elements a hit can carry (flags: one hit can fire several).</summary>
    [Flags]
    public enum Element
    {
        None = 0,
        /// <summary>Damage over time; a new burn refreshes the duration.</summary>
        Burn = 1 << 0,
        /// <summary>Slows (movement and ability tempo); enough stacks freeze solid for a moment.</summary>
        Chill = 1 << 1,
        /// <summary>Lightning chains from the hit to a few numbers nearby for part of the damage.</summary>
        Shock = 1 << 2,
        /// <summary>Stacking damage over time; poisoned numbers take more damage.</summary>
        Poison = 1 << 3,
    }

    /// <summary>
    /// What elements a hit can apply and how strongly: a chance (0..1) per element plus its strength. Built from the run's
    /// <see cref="PlayerStats"/> (<see cref="From"/>) and carried by every shot's <see cref="ShotStats"/>, so fragments,
    /// explosions, orbit daggers, rams, the SHIFT shockwave and bombs can carry them too. The rules live in
    /// <see cref="StatusRules"/> / <see cref="StatusState"/>.
    /// </summary>
    public struct ElementPayload
    {
        public float BurnChance, ChillChance, ShockChance, PoisonChance;
        /// <summary>Burn damage per tick (exact; fractions carry over between ticks).</summary>
        public float BurnDamage;
        /// <summary>Chill stacks one chill adds (<see cref="StatusRules.FreezeStacks"/> freeze).</summary>
        public int ChillStacks;
        /// <summary>Numbers a shock's lightning jumps to.</summary>
        public int ShockChains;
        /// <summary>Fraction of the hit each lightning hop deals.</summary>
        public float ShockDamage;
        /// <summary>Seconds a shock stuns what it hits (0 = none; Power Surge).</summary>
        public float ShockStun;
        /// <summary>Poison stacks one poisoning adds.</summary>
        public int PoisonStacks;
        /// <summary>Poison damage per stack per tick (exact).</summary>
        public float PoisonDamage;
        /// <summary>Duration multiplier for burns, chills, freezes and poison (0 is read as 1).</summary>
        public float Duration;

        public bool Any => BurnChance > 0f || ChillChance > 0f || ShockChance > 0f || PoisonChance > 0f;
        public float DurationMul => Duration > 0f ? Duration : 1f;

        public float ChanceOf(Element e) => e switch
        {
            Element.Burn => BurnChance,
            Element.Chill => ChillChance,
            Element.Shock => ShockChance,
            Element.Poison => PoisonChance,
            _ => 0f,
        };

        /// <summary>The run's elements (strengths are always filled in, even for elements you have no chance of).</summary>
        public static ElementPayload From(PlayerStats s)
        {
            if (s == null) return Strengths(1f);
            float mul = Math.Max(0f, s.ElementChanceMul);
            ElementPayload p = Strengths(Math.Max(0.1f, s.StatusDurationMul));
            p.BurnChance = Clamp01(s.BurnChance * mul);
            p.ChillChance = Clamp01(s.ChillChance * mul);
            p.ShockChance = Clamp01(s.ShockChance * mul);
            p.PoisonChance = Clamp01(s.PoisonChance * mul);
            p.BurnDamage = StatusRules.BaseBurnDamage * Math.Max(0f, s.BurnDamageMul);
            p.ChillStacks = 1 + Math.Max(0, s.ChillStrength);
            p.ShockChains = StatusRules.BaseShockChains + Math.Max(0, s.ShockChains);
            p.ShockDamage = StatusRules.ShockDamageFraction * Math.Max(0f, s.ShockDamageMul);
            p.ShockStun = Math.Max(0f, s.ShockStun);
            p.PoisonStacks = 1 + Math.Max(0, s.PoisonStrength);
            p.PoisonDamage = StatusRules.PoisonDamagePerStack * Math.Max(0f, s.PoisonDamageMul);
            return p;
        }

        /// <summary>Base strengths, no chances (a payload that does nothing until a chance is set).</summary>
        public static ElementPayload Strengths(float duration) => new ElementPayload
        {
            BurnDamage = StatusRules.BaseBurnDamage,
            ChillStacks = 1,
            ShockChains = StatusRules.BaseShockChains,
            ShockDamage = StatusRules.ShockDamageFraction,
            PoisonStacks = 1,
            PoisonDamage = StatusRules.PoisonDamagePerStack,
            Duration = duration,
        };

        /// <summary>Every element this payload has any chance of, at 100% (the SHIFT shockwave with Highlighter, bombs).</summary>
        public ElementPayload Guaranteed()
        {
            ElementPayload p = this;
            p.BurnChance = BurnChance > 0f ? 1f : 0f;
            p.ChillChance = ChillChance > 0f ? 1f : 0f;
            p.ShockChance = ShockChance > 0f ? 1f : 0f;
            p.PoisonChance = PoisonChance > 0f ? 1f : 0f;
            return p;
        }

        /// <summary>No chances left (keeps the strengths).</summary>
        public ElementPayload WithoutChances()
        {
            ElementPayload p = this;
            p.BurnChance = p.ChillChance = p.ShockChance = p.PoisonChance = 0f;
            return p;
        }

        /// <summary>Always chills, with <paramref name="extraStacks"/> on top of any chill it already had (Ice Caps).</summary>
        public ElementPayload WithExtraChill(int extraStacks)
        {
            ElementPayload p = this;
            p.ChillStacks = (ChillChance > 0f ? ChillStacks : 0) + Math.Max(0, extraStacks);
            p.ChillChance = 1f;
            return p;
        }

        /// <summary>Only the chill part (a frozen number's shatter chills what it hits).</summary>
        public static ElementPayload ChillOnly(int stacks, float duration = 1f)
        {
            ElementPayload p = Strengths(duration);
            p.ChillChance = 1f;
            p.ChillStacks = Math.Max(1, stacks);
            return p;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
