using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 23: the retro TV screen's shape, in one place (the shaders get these numbers from
    /// <c>Feel/CrtScreen</c>, so the picture, the glass over the UI and the mouse all agree). Coordinates: screen pixels,
    /// or "centred" (-1..1 across each axis, 0 in the middle).
    /// <para>The picture is bent like a tube's (the separable barrel of Timothy Lottes' CRT shader): a point at centred
    /// (x, y) shows the picture at (x·(1 + WarpX·y²), y·(1 + WarpY·x²)). The middle row and column are left alone, the edges'
    /// midpoints stay on the screen's edges, and the corners are pulled in, so the picture's border bows out like a tube's
    /// and rounds into a dark bezel.</para>
    /// </summary>
    public static class CrtRules
    {
        /// <summary>How far the picture's sides bend in at the top and bottom (a corner is pulled in 1/(1+WarpX) of half the width).</summary>
        public const float WarpX = 0.025f;
        /// <summary>How far its top and bottom bend in at the sides.</summary>
        public const float WarpY = 0.03f;
        /// <summary>The picture's rounded corners: their radius as a fraction of the screen's height.</summary>
        public const float CornerRadius = 0.03f;
        /// <summary>The picture's edge fades into the bezel over this fraction of the screen's height (about 1.5 px at 720p).</summary>
        public const float EdgeSoftness = 0.002f;

        /// <summary>OPTIONS ▸ CRT STRENGTH: the default (milestone 24: 2 of 10, "very low"; it was 6), and the lowest the slider goes (1 of 10).</summary>
        public const float DefaultStrength = 0.2f;
        public const float MinStrength = 0.1f;

        /// <summary>The bend, in centred coordinates: where the screen at <paramref name="c"/> shows the picture.</summary>
        public static Vector2 Warp(Vector2 c) =>
            new Vector2(c.x * (1f + WarpX * c.y * c.y), c.y * (1f + WarpY * c.x * c.x));

        /// <summary>The inverse of <see cref="Warp"/> (Newton's method; four steps are exact to 1e-6 on the screen).</summary>
        public static Vector2 Unwarp(Vector2 picture)
        {
            Vector2 c = picture;
            for (int i = 0; i < 6; i++)
            {
                Vector2 w = Warp(c) - picture;
                float a = 1f + WarpX * c.y * c.y, b = 2f * WarpX * c.x * c.y;
                float d = 2f * WarpY * c.x * c.y, e = 1f + WarpY * c.x * c.x;
                float det = a * e - b * d;
                if (Mathf.Abs(det) < 1e-6f) break;
                c -= new Vector2((e * w.x - b * w.y) / det, (a * w.y - d * w.x) / det);
            }
            return c;
        }

        public static Vector2 ToCentred(Vector2 screen, Vector2 size) =>
            new Vector2(screen.x / size.x * 2f - 1f, screen.y / size.y * 2f - 1f);

        public static Vector2 FromCentred(Vector2 c, Vector2 size) =>
            new Vector2((c.x + 1f) * 0.5f * size.x, (c.y + 1f) * 0.5f * size.y);

        /// <summary>
        /// The mouse: the screen pixel <paramref name="screen"/> shows the picture (the game world) at the pixel this returns, so
        /// aim there.
        /// </summary>
        public static Vector2 ScreenToPicture(Vector2 screen, Vector2 size) =>
            size.x < 1f || size.y < 1f ? screen : FromCentred(Warp(ToCentred(screen, size)), size);

        /// <summary>Where on the screen a picture pixel (a world point's camera position) is drawn: for UI pinned to the world.</summary>
        public static Vector2 PictureToScreen(Vector2 picture, Vector2 size) =>
            size.x < 1f || size.y < 1f ? picture : FromCentred(Unwarp(ToCentred(picture, size)), size);

        /// <summary>
        /// How many pixels the screen pixel <paramref name="screen"/> lies inside the picture's rounded edge (negative: on the
        /// bezel). The same rounded box the shaders cut: <c>CrtCommon.hlsl</c>'s <c>CrtEdgeDistance</c>.
        /// </summary>
        public static float InsideBy(Vector2 screen, Vector2 size)
        {
            Vector2 p = Warp(ToCentred(screen, size));
            Vector2 px = new Vector2(Mathf.Abs(p.x) * 0.5f * size.x, Mathf.Abs(p.y) * 0.5f * size.y);
            float r = CornerRadius * size.y;
            Vector2 q = px - (size * 0.5f - new Vector2(r, r));
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
            return -outside;
        }

        /// <summary>
        /// The scanlines' spacing in screen pixels: a whole number (no moiré), about 240 lines down the screen (3 px at 720p
        /// and 800p, 4 at 1080p, 7 on a 1600-pixel retina screen).
        /// </summary>
        public static int LinePeriod(int screenHeight) => Mathf.Max(2, Mathf.RoundToInt(screenHeight / 240f));
    }
}
