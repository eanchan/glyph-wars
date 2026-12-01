using UnityEngine;

namespace GameOff.Game.Core
{
    public static class Geometry2D
    {
        /// <summary>Shortest distance from <paramref name="p"/> to the segment a–b (used for bracket beams).</summary>
        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-8f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Do segments p–q and a–b cross (touching counts)?</summary>
        public static bool SegmentsCross(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(b - a, q - a);
            float d3 = Cross(q - p, a - p), d4 = Cross(q - p, b - p);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f) || d1 == 0f || d2 == 0f) &&
                   ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f) || d3 == 0f || d4 == 0f) &&
                   !(d1 == 0f && d2 == 0f && d3 == 0f && d4 == 0f && !Overlap(p, q, a, b));
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        private static bool Overlap(Vector2 p, Vector2 q, Vector2 a, Vector2 b) =>
            Mathf.Max(Mathf.Min(p.x, q.x), Mathf.Min(a.x, b.x)) <= Mathf.Min(Mathf.Max(p.x, q.x), Mathf.Max(a.x, b.x)) &&
            Mathf.Max(Mathf.Min(p.y, q.y), Mathf.Min(a.y, b.y)) <= Mathf.Min(Mathf.Max(p.y, q.y), Mathf.Max(a.y, b.y));

        /// <summary>
        /// Milestone 19: does a shot that moved from <paramref name="from"/> to <paramref name="to"/> (radius <paramref name="radius"/>)
        /// cross a beam a–b of half width <paramref name="halfWidth"/>, away from its ends (<paramref name="endTrim"/> each side:
        /// the brackets themselves stand there and must stay shootable)?
        /// </summary>
        public static bool CrossesBeam(Vector2 from, Vector2 to, Vector2 a, Vector2 b, float halfWidth, float radius, float endTrim)
        {
            Vector2 ab = b - a;
            float len = ab.magnitude;
            if (len <= endTrim * 2f + 1e-4f) return false;
            Vector2 dir = ab / len;
            Vector2 a2 = a + dir * endTrim, b2 = b - dir * endTrim;
            return DistanceToSegment(to, a2, b2) <= halfWidth + radius || SegmentsCross(from, to, a2, b2);
        }
    }

    /// <summary>Places off-screen indicators on the screen edge, pointing at their target.</summary>
    public static class ScreenIndicator
    {
        /// <summary>
        /// For a target at <paramref name="viewport"/> (0..1 when on screen), returns false if it is visible.
        /// Otherwise gives the viewport point on the edge (inset by <paramref name="margin"/>) along the line from the
        /// centre, and the screen-space angle (degrees, 0 = right, CCW) toward the target.
        /// </summary>
        public static bool TryGetEdge(Vector2 viewport, float margin, float aspect, out Vector2 edge, out float angleDegrees)
        {
            Vector2 d = viewport - new Vector2(0.5f, 0.5f);
            angleDegrees = Mathf.Atan2(d.y, d.x * aspect) * Mathf.Rad2Deg;
            bool inside = viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
            if (inside || d.sqrMagnitude < 1e-10f)
            {
                edge = viewport;
                return false;
            }

            float half = 0.5f - margin;
            float k = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) / half;
            edge = new Vector2(0.5f, 0.5f) + d / k;
            return true;
        }
    }
}
