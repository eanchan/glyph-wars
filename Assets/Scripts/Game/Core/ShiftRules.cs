using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The SHIFT meter with extra bars (pure, EditMode-tested). The meter holds <see cref="Bars"/> bars (1 + Both Shifts).
    /// A SHIFT spends only the top bar (a partial one, or one whole bar) and banks the rest; CAPS LOCK needs every bar
    /// full and spends them all, and each extra bar makes it last <see cref="CapsDurationPerBar"/> longer and its
    /// shockwave hit <see cref="CapsDamagePerBar"/> harder and reach a bit further.
    /// </summary>
    public static class ShiftRules
    {
        // ---------- Tuning (milestone 11: every SHIFT mode briefer and harder; the builder writes these onto the letters) ----------

        /// <summary>Meter a SHIFT key gives: 8 keys to a full bar (was 0.2: 5 keys). Baseline collection fills "quite a bit slower".</summary>
        public const float KeyMeter = 0.125f;
        /// <summary>Seconds a full bar of SHIFT lasts (was 6): a key's worth is ~0.56 s (was 1.2 s), its bolts hit harder.</summary>
        public const float FullShiftSeconds = 4.5f;
        /// <summary>Seconds of CAPS LOCK (was 15: "too powerful overall"). Its storm is denser and hits harder.</summary>
        public const float CapsSeconds = 7f;
        /// <summary>The A's SHIFT shockwave (Carriage Return) and CAPS shockwave damage (was 6 / 12).</summary>
        public const int RippleDamageA = 8, CapsRippleDamageA = 16;
        /// <summary>The O's (was 9 / 15).</summary>
        public const int RippleDamageO = 12, CapsRippleDamageO = 20;
        /// <summary>How long a shockwave takes to roll out (was 0.45 s): a sharper crack.</summary>
        public const float RippleSeconds = 0.32f;
        /// <summary>The UPPERCASE A's bolts and the CAPS LOCK storm (was 2 dmg / 0.13 s and 3 dmg / 0.14 s).</summary>
        public const int BoltDamage = 3, CapsBoltDamage = 4;
        public const float BoltInterval = 0.11f, CapsInterval = 0.11f;

        /// <summary>Keys for a full bar at <paramref name="perKey"/> meter a key.</summary>
        public static int KeysToFill(float perKey) => perKey <= 0f ? int.MaxValue : Mathf.CeilToInt(1f / perKey - 1e-4f);

        public const int MaxBars = 4;
        public const float CapsDurationPerBar = 0.5f;
        public const float CapsDamagePerBar = 0.5f;
        public const float CapsRadiusPerBar = 0.15f;
        /// <summary>The meter counts as full this close to the top.</summary>
        public const float FullSlack = 0.001f;

        /// <summary>Paragraph's shockwave on kills: a smaller, weaker version of the SHIFT one.</summary>
        public const float KillRippleDamage = 0.75f;
        public const float KillRippleRadius = 0.7f;
        /// <summary>Double Space: each echo follows this many seconds later, a bit wider and weaker.</summary>
        public const float EchoDelay = 0.3f;
        public const float EchoDamage = 0.75f;
        public const float EchoRadius = 1.1f;
        /// <summary>A wave with an echo behind it pushes this much (so the echo still reaches what it hit).</summary>
        public const float EchoHoldPush = 0.35f;
        /// <summary>Condensed: the wave pulls (half damage), then the slam hits the middle this hard and wide.</summary>
        public const float ImplodePassDamage = 0.5f;
        public const float SlamDamage = 1.25f;
        public const float SlamRadius = 0.45f;
        public const float SlamDelay = 0.45f;
        /// <summary>Condensed pulls numbers in to about this far from the middle (inside the slam, clear of you).</summary>
        public const float ImplodeStopDistance = 1.8f;
        /// <summary>White-Out: CAPS LOCK heals this many times the SHIFT heal.</summary>
        public const int CapsHealMul = 3;

        public static int Bars(PlayerStats s) => Mathf.Clamp(1 + (s != null ? s.ExtraShiftBars : 0), 1, MaxBars);

        public static bool IsFull(float meter, int bars) => meter >= bars - FullSlack;

        public static float CapsDurationMul(int bars) => 1f + CapsDurationPerBar * Mathf.Max(0, bars - 1);
        public static float CapsDamageMul(int bars) => 1f + CapsDamagePerBar * Mathf.Max(0, bars - 1);
        public static float CapsRadiusMul(int bars) => 1f + CapsRadiusPerBar * Mathf.Max(0, bars - 1);

        /// <summary>
        /// Where a (non-CAPS) SHIFT drains the meter down to: the top bar is spent — the partial one, or a whole bar when
        /// the meter sits on a bar line — and everything under it stays banked. A sliver under <paramref name="minSpend"/>
        /// takes the bar below with it.
        /// </summary>
        public static float SpendFloor(float meter, float minSpend)
        {
            if (meter <= 0f) return 0f;
            float floor = Mathf.Ceil(meter - 1e-4f) - 1f;
            if (floor > 0f && meter - floor < minSpend) floor -= 1f;
            return Mathf.Max(0f, floor);
        }
    }
}
