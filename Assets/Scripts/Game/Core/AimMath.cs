using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>Aiming maths. Sprites are authored "point up" (+Y), so 0° means facing up.</summary>
    public static class AimMath
    {
        /// <summary>
        /// Z rotation (degrees, -180..180) that turns a sprite's local up (+Y) from <paramref name="from"/>
        /// toward <paramref name="to"/>. Returns false (and 0) when the points coincide.
        /// </summary>
        public static bool TryGetFacingAngle(Vector2 from, Vector2 to, out float degrees)
        {
            Vector2 d = to - from;
            if (d.sqrMagnitude < 1e-6f)
            {
                degrees = 0f;
                return false;
            }

            degrees = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;
            degrees = Mathf.Repeat(degrees + 180f, 360f) - 180f;
            return true;
        }

        /// <summary>The unit "up" direction of a sprite rotated by <paramref name="degrees"/> about Z.</summary>
        public static Vector2 UpFromAngle(float degrees)
        {
            float r = (degrees + 90f) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }

        /// <summary>Rotates a direction by <paramref name="degrees"/> (counter-clockwise).</summary>
        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
