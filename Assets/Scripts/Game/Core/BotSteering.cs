using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The bot's steering maths (milestone 16; pure, EditMode-tested): keep off the walls and out of the corners, stand off a
    /// target from the open side (so it never herds the last number into a corner), step out of a shot's path, and notice when
    /// nothing is landing (a stall) so it changes its approach.
    /// </summary>
    public static class BotSteering
    {
        /// <summary>Walls start pushing this far out.</summary>
        public const float WallMargin = 3.4f;

        /// <summary>
        /// A push back toward the middle, growing smoothly as you near a wall (0 past <paramref name="margin"/>, about 1.6 at
        /// the wall); in a corner both walls push, and a little extra goes toward the centre so it slides out rather than along.
        /// </summary>
        public static Vector2 WallPush(Vector2 p, Rect bounds, float margin = WallMargin)
        {
            Vector2 push = Vector2.zero;
            float l = p.x - bounds.xMin, r = bounds.xMax - p.x, b = p.y - bounds.yMin, t = bounds.yMax - p.y;
            push.x += Ramp(l, margin) - Ramp(r, margin);
            push.y += Ramp(b, margin) - Ramp(t, margin);
            if (Mathf.Abs(push.x) > 0.05f && Mathf.Abs(push.y) > 0.05f)
            {
                Vector2 toCenter = bounds.center - p;
                if (toCenter.sqrMagnitude > 1e-4f) push += toCenter.normalized * 0.6f;
            }
            return push;
        }

        private static float Ramp(float distance, float margin)
        {
            if (distance >= margin) return 0f;
            float k = 1f - Mathf.Max(0f, distance) / margin;
            return 1.6f * k * k;
        }

        /// <summary>0 in the open, rising to 1 against a wall (the larger of the two axes' closeness).</summary>
        public static float WallCloseness(Vector2 p, Rect bounds, float margin = WallMargin)
        {
            float dx = Mathf.Min(p.x - bounds.xMin, bounds.xMax - p.x), dy = Mathf.Min(p.y - bounds.yMin, bounds.yMax - p.y);
            float d = Mathf.Min(dx, dy);
            return Mathf.Clamp01(1f - d / margin);
        }

        /// <summary>In a corner: within <paramref name="margin"/> of two walls at once.</summary>
        public static bool InCorner(Vector2 p, Rect bounds, float margin = 2.5f) =>
            Mathf.Min(p.x - bounds.xMin, bounds.xMax - p.x) < margin && Mathf.Min(p.y - bounds.yMin, bounds.yMax - p.y) < margin;

        /// <summary>
        /// Where to stand to shoot <paramref name="target"/> from <paramref name="keep"/> away: on your side of it, swung toward
        /// the arena's middle the closer it is to a wall (so you come at a cornered number from the open side, and you're never
        /// the one against the wall), kept inside the arena.
        /// </summary>
        public static Vector2 StandOff(Vector2 me, Vector2 target, Rect bounds, float keep)
        {
            Vector2 fromTarget = me - target;
            Vector2 mine = fromTarget.sqrMagnitude > 1e-4f ? fromTarget.normalized : Vector2.up;
            Vector2 toMiddle = bounds.center - target;
            Vector2 open = toMiddle.sqrMagnitude > 1e-4f ? toMiddle.normalized : mine;
            float w = WallCloseness(target, bounds, WallMargin + 1.5f);
            Vector2 dir = Vector2.Lerp(mine, open, Mathf.Clamp01(w * 1.1f));
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : open;
            Vector2 spot = target + dir * keep;
            const float inset = 1.6f;
            spot.x = Mathf.Clamp(spot.x, bounds.xMin + inset, bounds.xMax - inset);
            spot.y = Mathf.Clamp(spot.y, bounds.yMin + inset, bounds.yMax - inset);
            return spot;
        }

        /// <summary>
        /// One shot's threat: if it keeps flying it passes within <paramref name="reach"/> of you within <paramref name="lookahead"/>
        /// seconds. Returns the step that takes you out of its path (perpendicular to it, away from where it will pass), sized
        /// by how close and how soon (0 when it's no threat). <paramref name="impact"/>: seconds until its closest pass.
        /// </summary>
        public static Vector2 Dodge(Vector2 me, Vector2 shot, Vector2 velocity, float reach, float lookahead, out float impact)
        {
            impact = float.MaxValue;
            float v2 = velocity.sqrMagnitude;
            if (v2 < 1e-4f) return Vector2.zero;
            Vector2 rel = shot - me;
            float t = -Vector2.Dot(rel, velocity) / v2;
            if (t < 0f || t > lookahead) return Vector2.zero;
            Vector2 pass = rel + velocity * t; // where it will be, relative to you, at its closest
            float miss = pass.magnitude;
            if (miss >= reach) return Vector2.zero;
            impact = t;
            Vector2 side = new Vector2(-velocity.y, velocity.x).normalized;
            // Step to the side it won't be on (if it's dead on, either side: pick by the shot's own heading).
            float s = Vector2.Dot(pass, side);
            Vector2 away = s > 0.02f ? -side : s < -0.02f ? side : side;
            float urgency = (1f - miss / reach) * (1f - t / lookahead * 0.6f);
            return away * urgency;
        }

        /// <summary>
        /// Milestone 17: a step off a beam from <paramref name="a"/> to <paramref name="b"/> when it's within <paramref name="reach"/>:
        /// away from its line on the side you're on, and along it toward the nearer end (round it, not just back from a fence that
        /// keeps coming). Zero when it's farther. Scaled by how close it is (0-1, a little over 1 on the line).
        /// </summary>
        public static Vector2 OffBeam(Vector2 me, Vector2 a, Vector2 b, float reach)
        {
            float d = Geometry2D.DistanceToSegment(me, a, b);
            if (d >= reach || reach <= 0f) return Vector2.zero;
            Vector2 ab = b - a;
            float len = ab.magnitude;
            if (len < 1e-4f) return (me - a).sqrMagnitude > 1e-6f ? (me - a).normalized : Vector2.up;
            Vector2 along = ab / len;
            Vector2 n = new Vector2(-along.y, along.x);
            if (Vector2.Dot(n, me - a) < 0f) n = -n;
            float t = Vector2.Dot(me - a, along) / len; // 0 at a, 1 at b
            Vector2 toEnd = t < 0.5f ? -along : along;
            float urgency = 1f - d / reach;
            return (n + toEnd * 0.8f).normalized * (urgency + 0.2f);
        }

        /// <summary>
        /// Milestone 17: out of a charge's lane (from <paramref name="from"/> along <paramref name="dir"/>, <paramref name="length"/>
        /// long, <paramref name="halfWidth"/> either side): a step to the side you're already on. Zero outside it.
        /// </summary>
        public static Vector2 OutOfLane(Vector2 me, Vector2 from, Vector2 dir, float length, float halfWidth)
        {
            if (dir.sqrMagnitude < 1e-6f) return Vector2.zero;
            dir = dir.normalized;
            Vector2 rel = me - from;
            float along = Vector2.Dot(rel, dir);
            if (along < -0.5f || along > length) return Vector2.zero;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float off = Vector2.Dot(rel, side);
            if (Mathf.Abs(off) >= halfWidth) return Vector2.zero;
            return (off >= 0f ? side : -side) * (1f - Mathf.Abs(off) / halfWidth * 0.5f);
        }
    }

    /// <summary>
    /// Notices a stall (milestone 16): numbers on the field, a wave going on, and nothing landing for <see cref="Seconds"/>.
    /// Pure: feed it the time, the damage dealt so far and whether it's a fight. <see cref="Stalled"/> fires once a stall;
    /// any damage resets it.
    /// </summary>
    public sealed class StallWatch
    {
        public float Seconds { get; set; } = 3.5f;
        public float SinceProgress { get; private set; }
        public int Stalls { get; private set; }
        public bool InStall { get; private set; }

        private long _seen = -1;

        /// <summary>Returns true on the frame a stall starts.</summary>
        public bool Tick(float dt, long damageDealt, bool fighting)
        {
            if (damageDealt != _seen || !fighting)
            {
                _seen = damageDealt;
                SinceProgress = 0f;
                InStall = false;
                return false;
            }
            SinceProgress += dt;
            if (InStall || SinceProgress < Seconds) return false;
            InStall = true;
            Stalls++;
            return true;
        }

        /// <summary>Start counting again (the bot changed its approach: give it a fresh window).</summary>
        public void Rearm()
        {
            SinceProgress = 0f;
            InStall = false;
        }
    }
}
