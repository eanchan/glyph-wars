using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The numbers of one volley, after run modifiers: what <c>Weapon</c> fires and each <c>Projectile</c> carries.
    /// Built from a weapon's base numbers (<see cref="Of"/>) and then <see cref="Modified"/> by <see cref="PlayerStats"/>
    /// at the moment of firing. Also carries the per-shot behaviours (pierce, wall bounces, ricochets, homing, split,
    /// explosion, crit, knockback) and the burst size; the maths lives in <see cref="ShotRules"/>.
    /// And the run's elements (<see cref="Elements"/>: burn, chill, shock, poison), which fragments inherit (rolled at
    /// half the chance) and explosions pass on.
    /// </summary>
    public struct ShotStats
    {
        /// <summary>Degrees of fan each extra projectile adds, so copies don't overlap a single-shot weapon.</summary>
        public const float FanPerExtraProjectile = 7f;
        public const float MaxSpread = 300f;

        /// <summary>Exact damage per hit; fractions are rolled per projectile (<see cref="RollDamage"/>).</summary>
        public float Damage;
        public float Speed;
        public float Scale;
        public float Lifetime;
        public int Count;
        public float SpreadDegrees;
        public float FireInterval;
        public bool ClearsShots;
        /// <summary>
        /// An enemy's heavy shot (deep endless, milestone 10): no shot of yours can cancel it (it soaks them up); only a SHIFT
        /// shockwave or a bomb clears it, and your orbiting daggers pass through it.
        /// </summary>
        public bool Heavy;

        // ---- Per-shot behaviours ----
        /// <summary>Extra numbers this shot passes through.</summary>
        public int Pierce;
        public int WallBounces;
        public int Ricochets;
        /// <summary>Walls this shot wraps through to the opposite one (Word Wrap; Infinite Scroll: many).</summary>
        public int Wraps;
        /// <summary>Degrees per second the shot may turn toward a number ahead of it (0 = straight).</summary>
        public float Homing;
        /// <summary>Fragments per hit (0 = none).</summary>
        public int Split;
        /// <summary>Fraction of the shot's damage each fragment deals.</summary>
        public float FragmentDamage;
        /// <summary>Blast radius on hit, already scaled by the shot's size (0 = none).</summary>
        public float ExplodeRadius;
        /// <summary>Fraction of the hit the blast deals to everyone else.</summary>
        public float ExplodeDamage;
        public float CritChance;
        public float CritMul;
        /// <summary>Extra shove speed on hit.</summary>
        public float Knockback;
        /// <summary>A fragment of a split shot (never splits again).</summary>
        public bool IsFragment;
        /// <summary>Volleys per trigger pull (1 = no burst).</summary>
        public int Burst;
        /// <summary>Elements each hit may apply (chances and strengths; see <see cref="StatusRules"/>).</summary>
        public ElementPayload Elements;

        public static ShotStats Of(int damage, float speed, float scale, float lifetime, int count, float spreadDegrees,
            float fireInterval, bool clearsShots) => new ShotStats
        {
            Damage = damage,
            Speed = speed,
            Scale = scale,
            Lifetime = lifetime,
            Count = Math.Max(1, count),
            SpreadDegrees = spreadDegrees,
            FireInterval = fireInterval,
            ClearsShots = clearsShots,
            ExplodeDamage = ShotRules.ExplodeDamageFraction,
            FragmentDamage = ShotRules.FragmentDamageFraction,
            CritMul = ShotRules.BaseCritMul,
            Burst = 1,
        };

        /// <summary>True if any per-shot behaviour is on (plain shots skip the extra work).</summary>
        public bool HasBehaviours => Pierce > 0 || WallBounces > 0 || Ricochets > 0 || Wraps > 0 || Homing > 0f || Split > 0 ||
                                     ExplodeRadius > 0f || CritChance > 0f || Knockback > 0f || Elements.Any;

        /// <summary>This volley with the run's modifiers applied (null = unchanged).</summary>
        public ShotStats Modified(PlayerStats s)
        {
            if (s == null) return this;
            ShotStats r = this;
            r.Damage = DamageMath.Scale(Damage, s);
            r.Count = Math.Max(1, Count + s.ExtraProjectiles);
            float spread = SpreadDegrees + FanPerExtraProjectile * Math.Max(0, r.Count - Count);
            r.SpreadDegrees = Math.Min(MaxSpread, Math.Max(0f, spread * s.SpreadMul + s.SpreadAdd));
            r.Speed = Speed * Math.Max(0.1f, s.ShotSpeedMul);
            r.Scale = Scale * Math.Max(0.1f, s.ShotSizeMul);
            r.Lifetime = Lifetime * Math.Max(0.1f, s.RangeMul);
            r.ClearsShots = ClearsShots || s.ShotsClearShots;

            r.Pierce = Pierce + Math.Max(0, s.Pierce);
            r.WallBounces = WallBounces + Math.Max(0, s.WallBounces);
            r.Ricochets = Ricochets + Math.Max(0, s.Ricochets);
            r.Wraps = Wraps + Math.Max(0, s.WrapShots);
            // Infinite Scroll: up to 6 laps (milestone 14: no more +2 pierce; every lap renews the shot's own pierce instead).
            if (r.Wraps > 0 && s.Has(Core.Combo.InfiniteScroll)) r.Wraps = Math.Max(r.Wraps, TypingRules.ScrollWraps);
            if (s.ScrollLock && s.Locked) r.Pierce += TypingRules.LockPierce;
            r.Homing = Homing + Math.Max(0f, s.Homing);
            r.Split = Split + Math.Max(0, s.SplitOnHit);
            r.FragmentDamage = ShotRules.FragmentDamageFraction * Math.Max(0f, s.FragmentDamageMul);
            r.ExplodeRadius = Math.Max(ExplodeRadius, ShotRules.ExplosionRadius(s.ExplodeRadius, r.Scale));
            r.ExplodeDamage = ShotRules.ExplodeDamageFraction * Math.Max(0f, s.ExplodeDamageMul);
            r.CritChance = Math.Min(1f, Math.Max(0f, CritChance + s.CritChance));
            r.CritMul = Math.Max(1f, s.CritMul);
            r.Knockback = Knockback + Math.Max(0f, s.Knockback);
            r.Burst = Math.Max(1, Burst + Math.Max(0, s.BurstCount));
            r.FireInterval = FireInterval / Math.Max(0.1f, s.FireRateMul) * ShotRules.BurstIntervalMul(s.BurstCount);
            if (s.ScrollLock && s.Locked) r.FireInterval /= 1f + TypingRules.LockFireRate;
            r.Elements = ElementPayload.From(s);
            return r;
        }

        /// <summary>
        /// What a split hit throws out: <see cref="FragmentDamage"/> of the damage (half to begin with; at least 1), smaller, slower, short-lived, and plain apart from crits,
        /// gentler homing and knockback, and the elements (rolled at half the chance on hit). Fragments never pierce, bounce,
        /// ricochet, explode or split again.
        /// </summary>
        public ShotStats Fragment()
        {
            ShotStats f = this;
            f.Damage = Math.Max(1f, Damage * FragmentDamage);
            f.Speed = Speed * ShotRules.FragmentSpeed;
            f.Scale = Scale * ShotRules.FragmentScale;
            f.Lifetime = Math.Min(Lifetime, ShotRules.FragmentLifetime);
            f.Count = 1;
            f.SpreadDegrees = 0f;
            f.ClearsShots = false;
            f.Heavy = false;
            f.Pierce = f.WallBounces = f.Ricochets = f.Split = f.Wraps = 0;
            f.ExplodeRadius = 0f;
            f.Homing = Homing * 0.5f;
            f.Knockback = Knockback * 0.5f;
            f.Burst = 1;
            f.IsFragment = true;
            return f;
        }

        /// <summary>Integer damage for one projectile; <paramref name="roll01"/> in [0, 1) decides the fraction.</summary>
        public int RollDamage(float roll01) => DamageMath.Roll(Damage, roll01);
    }

    /// <summary>Damage arithmetic shared by shots, the O's ram and anything else the player hits with.</summary>
    public static class DamageMath
    {
        /// <summary>(base + flat) x multiplier (x the Midas Touch bonus from your $, if any).</summary>
        public static float Scale(float baseDamage, PlayerStats s) =>
            s == null ? baseDamage : Math.Max(0f, (baseDamage + s.DamageFlat) * s.DamageMul * (1f + Math.Max(0f, s.WealthBonus)));

        /// <summary>
        /// Stochastic rounding: 1.25 deals 1 three times in four and 2 once in four, so +25% on a 1-damage pellet is a
        /// real +25% on average. Never below 1.
        /// </summary>
        public static int Roll(float damage, float roll01)
        {
            if (damage <= 1f) return 1;
            int whole = (int)Math.Floor(damage);
            float frac = damage - whole;
            return Math.Max(1, whole + (frac > 1e-4f && roll01 < frac ? 1 : 0));
        }
    }
}
