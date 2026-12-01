using GameOff.Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// Milestone 23: the retro TV screen, switched by OPTIONS ▸ CRT SCREEN (<see cref="GameSettings.CrtScreen"/>). Two layers:
    /// <list type="bullet">
    /// <item>the <b>picture</b>: URP's full-screen pass on the Renderer2D (<see cref="CrtScreenFeature"/>, shader
    /// <c>GlyphWar/CrtScreen</c>) bends the game's image like a tube's, lets bright glyphs bleed a little sideways and adds a
    /// touch of static. It runs after post-processing, so the bloom, vignette and chromatic aberration are bent with it.</item>
    /// <item>the <b>glass</b>: a full-screen image on a canvas over every other one (<see cref="glass"/>, shader
    /// <c>GlyphWar/CrtGlass</c>, a 2x multiply) lays the scanlines, the aperture grille, the falloff into the rounded dark bezel,
    /// the rolling band and the flicker over the picture and the UI alike, and <see cref="bezel"/> adds a faint lip of light just
    /// outside the picture's edge, so the screen's shape reads on the dark court. URP draws Screen Space Overlay canvases after the
    /// last full-screen pass, so the glass is how the HUD ends up on the same screen. The UI isn't bent: it stays crisp and its
    /// clicks land where it's drawn.</item>
    /// </list>
    /// This component feeds both shaders their numbers (globals: <c>_GlyphCrtParams</c> strength / time / line spacing / on,
    /// <c>_GlyphCrtShape</c> from <see cref="CrtRules"/>, <c>_GlyphCrtScreen</c>), so neither material asset changes at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrtScreen : MonoBehaviour
    {
        [Tooltip("The glass: a full-screen RawImage with the CrtGlass material on the top-most canvas.")]
        [SerializeField] private Graphic glass;
        [Tooltip("The bezel's lip: a full-screen RawImage over the glass (CrtGlass shader, additive) that draws a faint line round the picture.")]
        [SerializeField] private Graphic bezel;

        private static readonly int ParamsId = Shader.PropertyToID("_GlyphCrtParams");
        private static readonly int ShapeId = Shader.PropertyToID("_GlyphCrtShape");
        private static readonly int ScreenId = Shader.PropertyToID("_GlyphCrtScreen");

        public static CrtScreen Instance { get; private set; }

        /// <summary>The TV look is on now (the setting, in a scene that has the screen): the picture pass runs only then.</summary>
        public static bool Active { get; private set; }

        public Graphic Glass => glass;
        public Graphic Bezel => bezel;

        /// <summary>What the shaders were last given (x strength, y time, z line spacing in px, w on): for tests.</summary>
        public static Vector4 Params => Shader.GetGlobalVector(ParamsId);

        private void OnEnable()
        {
            Instance = this;
            GameSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
            if (Instance != this) return;
            Instance = null;
            Active = false;
            Shader.SetGlobalVector(ParamsId, Vector4.zero); // the shaders pass the image through untouched
        }

        private void Apply()
        {
            Active = GameSettings.CrtScreen;
            if (glass != null) glass.enabled = Active;
            if (bezel != null) bezel.enabled = Active;
            Push();
        }

        private void LateUpdate() => Push();

        private void Push()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            Shader.SetGlobalVector(ScreenId, new Vector4(w, h, 1f / w, 1f / h));
            Shader.SetGlobalVector(ShapeId, new Vector4(CrtRules.WarpX, CrtRules.WarpY, CrtRules.CornerRadius, CrtRules.EdgeSoftness));
            // Unscaled: the band and the flicker keep rolling on the paused screens. Wrapped so the shaders keep their precision.
            float t = Time.unscaledTime % 600f;
            Shader.SetGlobalVector(ParamsId, new Vector4(GameSettings.CrtStrength, t, CrtRules.LinePeriod(h), Active ? 1f : 0f));
        }

        private static Vector2 ScreenSize => new Vector2(Screen.width, Screen.height);

        /// <summary>The mouse on the bent picture: the world point under screen pixel <paramref name="screen"/> is at this camera pixel.</summary>
        public static Vector2 ScreenToPicture(Vector2 screen) => Active ? CrtRules.ScreenToPicture(screen, ScreenSize) : screen;

        /// <summary>Where a camera pixel of the world is drawn on the bent screen (UI pinned to something in the world).</summary>
        public static Vector2 PictureToScreen(Vector2 picture) => Active ? CrtRules.PictureToScreen(picture, ScreenSize) : picture;
    }
}
