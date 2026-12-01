using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>One extra volley of a shot pattern: fire <see cref="Count"/> shots fanned across <see cref="Spread"/> along <see cref="Direction"/>.</summary>
    public readonly struct PatternVolley
    {
        public PatternVolley(Vector2 direction, int count, float spread)
        {
            Direction = direction;
            Count = count;
            Spread = spread;
        }

        public Vector2 Direction { get; }
        public int Count { get; }
        public float Spread { get; }
    }

    /// <summary>
    /// The maths of bullet behaviours and shot patterns, pure and EditMode-tested: crit rolls, ricochet and homing target
    /// choice, the homing turn limit, split fans, explosion size and damage, rear/side volleys, bursts, the spiral stream
    /// and orbiting daggers. <c>Projectile</c>, <c>ShotPatterns</c> and <c>OrbitGlyphs</c> only glue these to physics.
    /// </summary>
    public static class ShotRules
    {
        // ---- Crits ----
        public const float BaseCritMul = 2f;

        // ---- Explosions ----
        /// <summary>An explosion deals this fraction of the hit (x <see cref="PlayerStats.ExplodeDamageMul"/>) to everyone else near it.</summary>
        public const float ExplodeDamageFraction = 0.5f;

        // ---- Fragments (split on hit) ----
        public const float FragmentDamageFraction = 0.5f;
        public const float FragmentScale = 0.7f;
        public const float FragmentSpeed = 0.8f;
        public const float FragmentLifetime = 0.3f;

        // ---- Homing and ricochets ----
        /// <summary>Half-angle of the cone a homing shot looks for targets in (degrees off its heading).</summary>
        public const float HomingConeDegrees = 70f;
        public const float HomingRange = 8f;
        /// <summary>How far a ricochet looks for its next number.</summary>
        public const float RicochetRange = 8f;

        // ---- Patterns ----
        /// <summary>Degrees between copies of a rear or side shot.</summary>
        public const float PatternFanDegrees = 10f;
        /// <summary>
        /// Footnote's rear shots fire at most this often (milestone 11: the designer liked it, but not on literally every shot; at the
        /// pellet's 0.11 s that's about every fourth volley).
        /// </summary>
        public const float RearShotInterval = 0.4f;
        /// <summary>Seconds between the volleys of one burst.</summary>
        public const float BurstGap = 0.055f;
        /// <summary>Each extra burst volley makes bursts this much further apart (x the fire interval).</summary>
        public const float BurstIntervalPerVolley = 0.5f;
        /// <summary>Seconds between spiral shots at fire rate x1.</summary>
        public const float SpiralInterval = 0.12f;
        public const float SpiralDegreesPerSecond = 330f;
        public const float SpiralDamageMul = 0.75f;
        public const float SpiralSpeedMul = 0.85f;

        // ---- Orbiting daggers ----
        public const float OrbitBaseDamage = 2f;
        public const float OrbitRadius = 1.55f;
        public const float OrbitDegreesPerSecond = 220f;
        /// <summary>Seconds before the daggers can hit the same number again.</summary>
        public const float OrbitHitInterval = 0.3f;

        /// <summary>Most player shots alive at once; extras (fragments, spiral, sparks) are skipped past it.</summary>
        public const int MaxPlayerShots = 320;

        // ---------- Crits ----------

        /// <summary>A crit happens when <paramref name="roll01"/> in [0, 1) falls under the chance.</summary>
        public static bool RollCrit(float chance, float roll01) => chance > 0f && roll01 < chance;

        /// <summary>Crit damage: the hit times the multiplier (rounded half up), always at least one more than the hit.</summary>
        public static int CritDamage(int damage, float mul)
        {
            if (mul <= 1f) return damage;
            return Math.Max(damage + 1, (int)Math.Floor(damage * mul + 0.5f));
        }

        /// <summary>The damage a hit deals and whether it crit (one roll).</summary>
        public static int RollHit(int damage, float critChance, float critMul, float roll01, out bool crit)
        {
            crit = RollCrit(critChance, roll01);
            return crit ? CritDamage(damage, critMul) : damage;
        }

        // ---------- Targets ----------

        /// <summary>
        /// The nearest candidate within <paramref name="range"/> of <paramref name="from"/> that isn't skipped (a ricochet's next
        /// number). Returns -1 if there is none.
        /// </summary>
        public static int ChooseNearest(Vector2 from, IReadOnlyList<Vector2> candidates, float range, Func<int, bool> skip = null)
        {
            int best = -1;
            float bestSq = range * range;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (skip != null && skip(i)) continue;
                float d = (candidates[i] - from).sqrMagnitude;
                if (d > bestSq) continue;
                bestSq = d;
                best = i;
            }
            return best;
        }

        /// <summary>
        /// How good a homing target is (lower is better), or <see cref="float.MaxValue"/> if it is out of range or outside
        /// the cone ahead of the shot. Distance counts most; being off the heading counts against it.
        /// </summary>
        public static float HomingScore(Vector2 position, Vector2 heading, Vector2 target, float coneDegrees = HomingConeDegrees,
            float range = HomingRange)
        {
            Vector2 to = target - position;
            float dist = to.magnitude;
            if (dist > range || dist < 1e-4f) return float.MaxValue;
            float angle = Vector2.Angle(heading, to);
            if (angle > coneDegrees) return float.MaxValue;
            return dist * (1f + angle / Math.Max(1f, coneDegrees));
        }

        /// <summary>The best homing target among <paramref name="candidates"/> (see <see cref="HomingScore"/>), or -1.</summary>
        public static int ChooseHomingTarget(Vector2 position, Vector2 heading, IReadOnlyList<Vector2> candidates,
            float coneDegrees = HomingConeDegrees, float range = HomingRange)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                float s = HomingScore(position, heading, candidates[i], coneDegrees, range);
                if (s >= bestScore) continue;
                bestScore = s;
                best = i;
            }
            return best;
        }

        /// <summary>
        /// Turns a unit <paramref name="heading"/> toward <paramref name="toTarget"/> by at most <paramref name="maxDegrees"/>
        /// (never past it). Returns a unit vector.
        /// </summary>
        public static Vector2 SteerToward(Vector2 heading, Vector2 toTarget, float maxDegrees)
        {
            if (toTarget.sqrMagnitude < 1e-8f || maxDegrees <= 0f) return heading.normalized;
            float signed = Vector2.SignedAngle(heading, toTarget);
            float turn = Mathf.Clamp(signed, -maxDegrees, maxDegrees);
            return AimMath.Rotate(heading.normalized, turn).normalized;
        }

        // ---------- Splits and explosions ----------

        /// <summary>Total fan of <paramref name="count"/> fragments: 60 degrees for two, wider with more, capped at 160.</summary>
        public static float SplitFanDegrees(int count) => count <= 1 ? 0f : Math.Min(160f, 60f + 30f * (count - 2));

        /// <summary>Fragment directions fanned symmetrically around <paramref name="heading"/>.</summary>
        public static List<Vector2> SplitFan(Vector2 heading, int count)
        {
            var dirs = new List<Vector2>(Math.Max(0, count));
            if (count <= 0) return dirs;
            Vector2 h = heading.sqrMagnitude > 1e-8f ? heading.normalized : Vector2.up;
            float spread = SplitFanDegrees(count);
            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : Mathf.Lerp(-spread / 2f, spread / 2f, i / (count - 1f));
                dirs.Add(AimMath.Rotate(h, offset));
            }
            return dirs;
        }

        /// <summary>Explosions grow with the shot: a pellet (0.6) blasts at the base radius, a CAPS bolt (1.8) at 1.6x, capped at 2x.</summary>
        public static float ExplosionRadius(float baseRadius, float shotScale) =>
            baseRadius <= 0f ? 0f : baseRadius * Mathf.Clamp(0.7f + 0.5f * shotScale, 1f, 2f);

        /// <summary>Damage the blast deals to everyone else: the hit times the fraction, rounded half up, at least 1.</summary>
        public static int ExplosionDamage(int hitDamage, float fraction) =>
            Math.Max(1, (int)Math.Floor(hitDamage * Math.Max(0f, fraction) + 0.5f));

        // ---------- Volleys ----------

        /// <summary>
        /// Where shot <paramref name="index"/> of a <paramref name="count"/>-shot volley goes: an angle off the aim (degrees) and a
        /// sideways offset (units, + = to the aim's left). An odd volley fans round the aim with one shot dead ahead; an even one
        /// puts its middle pair side by side, straight ahead (twin barrels <paramref name="twinGap"/> apart), the rest fanned as
        /// before. So the main line of fire is always where you aim, whatever adds projectiles (milestone 11: Ctrl+C's two
        /// pellets used to fan out either side with nothing going forward).
        /// </summary>
        public static (float angle, float side) VolleySlot(int index, int count, float spread, float twinGap)
        {
            if (count <= 1) return (0f, 0f);
            if (count % 2 == 0)
            {
                int mid = count / 2;
                if (index == mid - 1) return (0f, twinGap * 0.5f);
                if (index == mid) return (0f, -twinGap * 0.5f);
            }
            return (Mathf.Lerp(-spread / 2f, spread / 2f, index / (count - 1f)), 0f);
        }

        /// <summary>The gap between twin shots for a shot of this scale (a pellet 0.6 → 0.25 units).</summary>
        public static float TwinGap(float shotScale) => 0.13f + 0.2f * Mathf.Max(0.1f, shotScale);

        /// <summary>Does any shot of this volley fly straight along the aim (the rule above, for tests)?</summary>
        public static bool HasForwardShot(int count, float spread)
        {
            for (int i = 0; i < Math.Max(1, count); i++)
                if (Mathf.Abs(VolleySlot(i, Math.Max(1, count), spread, 0.2f).angle) < 1e-3f) return true;
            return false;
        }

        // ---------- Patterns ----------

        /// <summary>Fire interval multiplier for bursts with <paramref name="extraVolleys"/> extra volleys per pull.</summary>
        public static float BurstIntervalMul(int extraVolleys) => 1f + BurstIntervalPerVolley * Math.Max(0, extraVolleys);

        /// <summary>
        /// The extra volleys fired with every volley: <paramref name="rear"/> shots straight back (fanned), and
        /// <paramref name="perSide"/> shots out of each side (left first).
        /// </summary>
        public static List<PatternVolley> PatternVolleys(Vector2 facing, int rear, int perSide)
        {
            var list = new List<PatternVolley>(3);
            Vector2 f = facing.sqrMagnitude > 1e-8f ? facing.normalized : Vector2.up;
            if (perSide > 0)
            {
                float spread = PatternFanDegrees * (perSide - 1);
                list.Add(new PatternVolley(AimMath.Rotate(f, 90f), perSide, spread));
                list.Add(new PatternVolley(AimMath.Rotate(f, -90f), perSide, spread));
            }
            if (rear > 0) list.Add(new PatternVolley(-f, rear, PatternFanDegrees * (rear - 1)));
            return list;
        }

        /// <summary>Direction of spiral arm <paramref name="arm"/> of <paramref name="arms"/> when the stream is at <paramref name="angleDegrees"/>.</summary>
        public static Vector2 SpiralDirection(float angleDegrees, int arm, int arms) =>
            AimMath.Rotate(Vector2.right, angleDegrees + 360f * arm / Math.Max(1, arms));

        /// <summary>Seconds between spiral shots at a fire-rate multiplier (faster guns spin out more).</summary>
        public static float SpiralIntervalFor(float fireRateMul) => SpiralInterval / Mathf.Clamp(fireRateMul, 0.25f, 4f);

        /// <summary>Offset of dagger <paramref name="index"/> of <paramref name="count"/> from your centre, evenly spaced on the orbit.</summary>
        public static Vector2 OrbitOffset(float angleDegrees, int index, int count, float radius) =>
            AimMath.Rotate(Vector2.right, angleDegrees + 360f * index / Math.Max(1, count)) * radius;
    }
}
