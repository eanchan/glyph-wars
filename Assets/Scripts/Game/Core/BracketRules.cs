using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 17: the two brackets, made different (they were one "bracket" power: brackets in range linked by beams).
    /// <list type="bullet">
    /// <item><b>9 → "(" fences</b> (<see cref="SymbolKind.Fence"/>): a ( links with another ( once they come within
    /// <see cref="FenceConnect"/>, and the link holds out to <see cref="FenceHold"/>. Linked ('s line up as a fence across your
    /// path (the line perpendicular to the way to you), creep at you, and spread apart (<see cref="FenceGap"/>), so the beam
    /// between them gets longer and they end up either side of you, the beam sweeping across you.</item>
    /// <item><b>0 → ")" chargers</b> (<see cref="SymbolKind.Charger"/>): links with other )'s within <see cref="ChargerLinkRange"/>,
    /// and charges: it stops, swells and aims (a lane shows where it will go; the aim locks for the last
    /// <see cref="ChargeLock"/> s), then rushes along the lane. It stretches the more directly it moves at you
    /// (<see cref="Stretch"/>): sidestep and it shrinks. It grows a little with every charge (<see cref="GrowthAfter"/>).</item>
    /// </list>
    /// Every new beam arms for <see cref="ArmSeconds"/> (thin, dim, harmless) before it can hurt. Pure, EditMode-tested.
    /// </summary>
    public static class BracketRules
    {
        // ---------- Links (both kinds) ----------

        /// <summary>A new beam is thin and dim for this long before it hurts (a link formed, or two brackets became neighbours).</summary>
        public const float ArmSeconds = 0.6f;
        /// <summary>The beam's half width for hits.</summary>
        public const float BeamHalfWidth = 0.3f;

        // ---------- 0 → ) : the barrier's pulses (2026-12-01; it was the charger) ----------

        /// <summary>A powered ) throws a pulse this often with one partner; each further partner makes it sooner.</summary>
        public const float PulseEvery = 2.8f, PulseFirstDelay = 1.2f, PulseVolleyGap = 0.35f;
        /// <summary>It swells and flashes this long first.</summary>
        public const float PulseTell = 0.5f;
        /// <summary>A pulse flies this fast and this far, growing from 1 to <see cref="PulseGrow"/> times a bracket's size.</summary>
        public const float PulseSpeed = 6.5f, PulseRange = 8f, PulseGrow = 2.8f;
        /// <summary>Half a pulse's width at size 1, and how thick it is for hits.</summary>
        public const float PulseHalf = 0.55f, PulseThickness = 0.3f;
        /// <summary>A powered ) holds about this far from you.</summary>
        public const float PulseStand = 6.5f;

        public static float PulseEveryFor(int links) => PulseEvery / (1f + 0.25f * Mathf.Max(0, links - 1));
        /// <summary>A pulse's size <paramref name="k"/> (0..1) of the way along its flight.</summary>
        public static float PulseSize(float k) => Mathf.Lerp(1f, PulseGrow, Mathf.Clamp01(k));

        // ---------- 9 → ( : the fence ----------

        /// <summary>Two ('s link when they come this close...</summary>
        public const float FenceConnect = 6.5f;
        /// <summary>...and stay linked until they are this far apart.</summary>
        public const float FenceHold = 18f;
        /// <summary>The widest gap between neighbours on a fence...</summary>
        public const float FenceMaxGap = 11f;
        /// <summary>...and the longest fence end to end (three or more share it).</summary>
        public const float FenceMaxSpan = 16f;
        /// <summary>Linked, they spread apart this fast (units a second), from a little inside the link distance.</summary>
        public const float FenceSpreadRate = 1.9f;
        /// <summary>The gap a fresh link starts from.</summary>
        public const float FenceStartGap = FenceConnect * 0.75f;
        /// <summary>How far ahead of the fence's middle (toward you) its slots sit: the fence creeps at you at about the
        /// brackets' speed.</summary>
        public const float FenceLead = 1.2f;
        /// <summary>A lone ( looks this far for another one to link with (else it comes for you).</summary>
        public const float FenceSeek = 22f;

        /// <summary>Whether two ('s <paramref name="distance"/> apart are linked (hysteresis: close to connect, far to break).</summary>
        public static bool FenceLinks(float distance, bool linkedBefore) =>
            linkedBefore ? distance <= FenceHold : distance <= FenceConnect;

        /// <summary>
        /// The gap between neighbours on a fence of <paramref name="count"/> linked ('s that have been linked
        /// <paramref name="linkedSeconds"/>: it starts at <see cref="FenceStartGap"/> and spreads at <see cref="FenceSpreadRate"/>
        /// up to <see cref="FenceMaxGap"/> (and <see cref="FenceMaxSpan"/> end to end).
        /// </summary>
        public static float FenceGap(int count, float linkedSeconds, float reachMul = 1f)
        {
            if (count < 2) return 0f;
            float r = Mathf.Max(1f, reachMul);
            float cap = Mathf.Min(FenceMaxGap * r, FenceMaxSpan * r / (count - 1));
            return Mathf.Min(cap, FenceStartGap + FenceSpreadRate * r * Mathf.Max(0f, linkedSeconds));
        }

        /// <summary>
        /// The line a fence centred at <paramref name="center"/> stands along: across the way to the player at
        /// <paramref name="player"/> (unit length). With the player on the middle it keeps <paramref name="fallback"/>.
        /// </summary>
        public static Vector2 FenceAxis(Vector2 center, Vector2 player, Vector2 fallback)
        {
            Vector2 to = player - center;
            if (to.sqrMagnitude < 0.04f) return fallback.sqrMagnitude > 1e-8f ? fallback.normalized : Vector2.right;
            Vector2 axis = Vector2.Perpendicular(to.normalized);
            // Keep the same sense as before, so the members don't swap ends when the player crosses the middle.
            if (fallback.sqrMagnitude > 1e-8f && Vector2.Dot(axis, fallback) < 0f) axis = -axis;
            return axis;
        }

        /// <summary>Where the fence's middle heads: <see cref="FenceLead"/> toward the player (no further than the player).</summary>
        public static Vector2 FenceMiddle(Vector2 center, Vector2 player)
        {
            Vector2 to = player - center;
            float d = to.magnitude;
            return d < 1e-4f ? center : center + to / d * Mathf.Min(d, FenceLead);
        }

        /// <summary>Slot <paramref name="i"/> of <paramref name="count"/> (in order along the axis) on a fence centred at <paramref name="middle"/>.</summary>
        public static Vector2 FenceSlot(Vector2 middle, Vector2 axis, int i, int count, float gap) =>
            middle + axis * ((i - (count - 1) * 0.5f) * gap);

        /// <summary>
        /// An odd fence's middle stands half a gap aside from you (+0.5 or -0.5 gaps along its axis: the side the fence already
        /// leans to, <paramref name="lean"/>), so the beam between two of its ('s crosses you, not its middle ( itself.
        /// </summary>
        public static float FenceOddShift(float lean) => lean < 0f ? -0.5f : 0.5f;

        /// <summary>A fence's length end to end.</summary>
        public static float FenceSpan(int count, float gap) => count < 2 ? 0f : gap * (count - 1);

        // ---------- 0 → ) : the charger ----------

        /// <summary>Two )'s link within this distance (the old bracket rule).</summary>
        public const float ChargerLinkRange = 12f;
        /// <summary>Seconds after it SHIFTs before the first charge, and between charges.</summary>
        public const float ChargeFirstDelay = 1.4f, ChargeCooldown = 2.4f;
        /// <summary>It charges when you're this close and it's on screen.</summary>
        public const float ChargeTrigger = 10f;
        /// <summary>The wind-up (it stops, swells and aims), and how long before the end the aim locks.</summary>
        public const float ChargeWindup = 0.85f, ChargeLock = 0.3f;
        /// <summary>The rush: speed, how far, and the slide to a stop after.</summary>
        public const float ChargeSpeed = 17f, ChargeDistance = 13f, ChargeRecover = 0.7f;
        /// <summary>How much it swells while winding up (x1.3 at the end).</summary>
        public const float WindupSwell = 0.3f;
        /// <summary>It grows this much with each charge, up to <see cref="MaxGrowth"/>.</summary>
        public const float GrowPerCharge = 0.12f, MaxGrowth = 1.48f;
        /// <summary>Up to 1 + this as long when it comes straight at you at full speed.</summary>
        public const float MaxStretch = 1.6f;
        /// <summary>Half the length of its front at rest (world units, before stretch and growth): what its charge hits with.</summary>
        public const float FrontHalfLength = 0.5f;
        /// <summary>How close to the front counts as a hit (plus your body).</summary>
        public const float FrontHalfWidth = 0.35f;

        // ---------- Milestone 19: the linked ) zaps ----------

        /// <summary>
        /// A ) linked to another ) zaps you when you're within this (and it's on screen): it points at you, an aim line shows
        /// for <see cref="ZapAim"/> s (it locks for the last <see cref="ZapLock"/>), then a bolt runs <see cref="ZapLength"/> along it.
        /// Close in (within <see cref="ChargeTrigger"/>) it takes turns: a zap, then a charge.
        /// </summary>
        public const float ZapRange = 13f;
        public const float ZapAim = 0.95f, ZapLock = 0.3f, ZapLength = 15f, ZapHalfWidth = 0.32f;

        /// <summary>The zap's hit: <see cref="PlayerHp.BracketZap"/> + <see cref="PlayerHp.BracketZapPerLink"/> a link.</summary>
        public static int ZapDamage(int links) => PlayerHp.BracketZap + PlayerHp.BracketZapPerLink * Mathf.Max(1, links);

        /// <summary>
        /// Does a zap from <paramref name="from"/> along <paramref name="heading"/> catch a body at <paramref name="p"/> of radius
        /// <paramref name="body"/>?
        /// </summary>
        public static bool ZapTouches(Vector2 from, Vector2 heading, Vector2 p, float body)
        {
            if (heading.sqrMagnitude < 1e-8f) return false;
            Vector2 to = from + heading.normalized * ZapLength;
            return Geometry2D.DistanceToSegment(p, from, to) <= ZapHalfWidth + body;
        }

        /// <summary>
        /// Whether a ) at <paramref name="distance"/> from you, with <paramref name="links"/> links, should zap rather than charge:
        /// linked and in range, and either out of charging range or it charged last time.
        /// </summary>
        public static bool PrefersZap(int links, float distance, bool chargedLast) =>
            links > 0 && distance <= ZapRange && (distance > ChargeTrigger || chargedLast);

        /// <summary>
        /// How long a ) draws (x its length): 1 + <see cref="MaxStretch"/> x directness² x its share of full speed, where
        /// directness is how straight at you it moves (cos of the angle, 0 when it moves across or away).
        /// </summary>
        public static float Stretch(Vector2 velocity, Vector2 toPlayer, float fullSpeed = ChargeSpeed)
        {
            float speed = velocity.magnitude;
            if (speed < 1e-4f || toPlayer.sqrMagnitude < 1e-8f || fullSpeed <= 0f) return 1f;
            float direct = Mathf.Max(0f, Vector2.Dot(velocity / speed, toPlayer.normalized));
            float share = Mathf.Clamp01(speed / fullSpeed);
            return 1f + MaxStretch * direct * direct * share;
        }

        /// <summary>Its size after <paramref name="charges"/> charges (1, 1.12 … <see cref="MaxGrowth"/>).</summary>
        public static float GrowthAfter(int charges) => Mathf.Min(MaxGrowth, 1f + GrowPerCharge * Mathf.Max(0, charges));

        /// <summary>Half the length of its front (what hits you on a charge) at <paramref name="stretch"/> and <paramref name="growth"/>.</summary>
        public static float FrontHalf(float stretch, float growth) => FrontHalfLength * Mathf.Max(1f, stretch) * Mathf.Max(1f, growth);

        /// <summary>
        /// Does a ) at <paramref name="at"/> heading <paramref name="heading"/> with its front <paramref name="half"/> long either side
        /// touch a body at <paramref name="p"/> of radius <paramref name="body"/>? The front is the segment across its heading.
        /// </summary>
        public static bool FrontTouches(Vector2 at, Vector2 heading, float half, Vector2 p, float body)
        {
            if (heading.sqrMagnitude < 1e-8f) return Vector2.Distance(at, p) <= FrontHalfWidth + body;
            Vector2 across = Vector2.Perpendicular(heading.normalized);
            return Geometry2D.DistanceToSegment(p, at - across * half, at + across * half) <= FrontHalfWidth + body;
        }
    }
}
