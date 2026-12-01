using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 23: OPTIONS ▸ CRT SCREEN switches the TV look (URP's full-screen pass on the picture and the glass over the
    /// UI) live and saves it; CRT STRENGTH feeds the shaders; with a graphics device the picture really is cut into a rounded
    /// screen with a black bezel.
    /// </summary>
    public class CrtScreenPlayTests : ArenaTestBase
    {
        private bool _on;
        private float _strength;
        private ShellController Shell => Object.FindFirstObjectByType<ShellController>();

        [SetUp]
        public void RememberSettings()
        {
            _on = GameSettings.CrtScreen;
            _strength = GameSettings.CrtStrength;
        }

        [TearDown]
        public void RestoreSettings()
        {
            GameSettings.CrtScreen = _on;
            GameSettings.CrtStrength = _strength;
        }

        private static bool HasGraphics => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        private int ItemIndex(string label) =>
            Enumerable.Range(0, Shell.OptionsMenu.Count).First(i => Shell.OptionsMenu.LabelAt(i).StartsWith(label));

        [UnityTest]
        public IEnumerator Options_CrtToggle_SwitchesThePictureAndTheGlass_Live_AndSaves()
        {
            GameSettings.CrtScreen = true;
            GameSettings.CrtStrength = 0.6f;
            yield return null;
            CrtScreen crt = CrtScreen.Instance;
            Assert.IsNotNull(crt, "the Arena has the CRT screen");
            Assert.IsTrue(CrtScreen.Active);
            Assert.IsTrue(crt.Glass.enabled, "the glass is up");
            Assert.IsTrue(crt.Bezel.enabled, "and the bezel's lip");
            Assert.IsTrue(CrtScreenFeature.RunsFor(CameraType.Game, null), "the picture pass runs for the game camera");
            Assert.IsFalse(CrtScreenFeature.RunsFor(CameraType.SceneView, null), "never the Scene view");
            var panel = new RenderTexture(16, 16, 0);
            Assert.IsFalse(CrtScreenFeature.RunsFor(CameraType.Game, panel), "never the end screen's live bench (the camera drawing into the panel)");
            Object.Destroy(panel);
            Assert.AreEqual(1f, CrtScreen.Params.w, "the shaders are on");
            Assert.AreEqual(0.6f, CrtScreen.Params.x, 1e-4f, "at the set strength");
            Assert.AreEqual(CrtRules.LinePeriod(Screen.height), CrtScreen.Params.z, 1e-4f, "scanlines spaced for this screen");
            if (HasGraphics)
            {
                yield return new WaitForEndOfFrame();
                Assert.GreaterOrEqual(CrtScreenFeature.LastFrameRun, Time.frameCount - 1, "the pass ran this frame");
            }

            Shell.OpenOptions(Shell.TitleMenu);
            int toggle = ItemIndex("CRT SCREEN");
            int strength = ItemIndex("CRT STRENGTH");
            Assert.Greater(toggle, ItemIndex("SCREEN SHAKE"), "after SCREEN SHAKE");
            Assert.AreEqual(toggle + 1, strength);
            StringAssert.EndsWith("ON", Shell.OptionsMenu.LabelAt(toggle));

            Shell.OptionsMenu.Select(strength);
            Shell.OptionsMenu.Adjust(-1);
            Assert.AreEqual(0.5f, GameSettings.CrtStrength, 1e-4f, "one bar down");
            yield return null;
            Assert.AreEqual(0.5f, CrtScreen.Params.x, 1e-4f, "the shaders follow the slider");
            for (int i = 0; i < 12; i++) Shell.OptionsMenu.Adjust(-1);
            Assert.AreEqual(CrtRules.MinStrength, GameSettings.CrtStrength, 1e-4f, "one bar at least");

            Shell.OptionsMenu.Select(toggle);
            Shell.OptionsMenu.Adjust(1);
            Assert.IsFalse(GameSettings.CrtScreen, "off");
            Assert.AreEqual(0, PlayerPrefs.GetInt("gameoff.crt", -1), "saved");
            StringAssert.EndsWith("OFF", Shell.OptionsMenu.LabelAt(toggle));
            Assert.IsFalse(Shell.OptionsMenu.EnabledAt(strength), "CRT STRENGTH greys out while it's off");
            Assert.IsFalse(CrtScreen.Active);
            Assert.IsFalse(crt.Glass.enabled, "the glass is gone");
            Assert.IsFalse(crt.Bezel.enabled, "and the lip");
            Assert.IsFalse(CrtScreenFeature.RunsFor(CameraType.Game, null), "the picture pass is skipped");
            yield return null;
            Assert.AreEqual(0f, CrtScreen.Params.w, "the shaders pass the image through");
            var p = new Vector2(30f, 40f);
            Assert.AreEqual(p, CrtScreen.ScreenToPicture(p), "the mouse isn't bent");
            if (HasGraphics)
            {
                yield return new WaitForEndOfFrame();
                int last = CrtScreenFeature.LastFrameRun;
                yield return null;
                yield return new WaitForEndOfFrame();
                Assert.AreEqual(last, CrtScreenFeature.LastFrameRun, "no pass while it's off");
            }
            Shell.OptionsMenu.Select(strength);
            Shell.OptionsMenu.Adjust(1);
            Assert.AreEqual(CrtRules.MinStrength, GameSettings.CrtStrength, 1e-4f, "the strength is left alone while it's off");

            Shell.OptionsMenu.Select(toggle);
            Shell.OptionsMenu.Activate(); // Enter on a toggle flips it too
            Assert.IsTrue(GameSettings.CrtScreen);
            Assert.IsTrue(CrtScreen.Active);
            Assert.IsTrue(crt.Glass.enabled);
            Shell.CloseOptions();
        }

        [UnityTest]
        public IEnumerator Aim_PointsAtWhatTheBentPictureShowsUnderTheCursor()
        {
            GameSettings.CrtScreen = true;
            yield return null;
            var size = new Vector2(Screen.width, Screen.height);
            Vector2 corner = new Vector2(size.x * 0.1f, size.y * 0.9f);
            Vector2 picture = CrtScreen.ScreenToPicture(corner);
            Assert.AreEqual(CrtRules.ScreenToPicture(corner, size), picture);
            Assert.Greater((picture - corner).magnitude, 0.5f, "away from the middle cross the picture is bent");
            Assert.Less((CrtScreen.PictureToScreen(picture) - corner).magnitude, 0.05f, "UI pinned to the world lands where it's drawn");
            Vector2 middle = size * 0.5f;
            Assert.Less((CrtScreen.ScreenToPicture(middle) - middle).magnitude, 1e-3f, "the middle isn't moved");
        }

        /// <summary>
        /// The title's six items and two captions ran into the hint line (M19's ENDLESS), and the options have seven now: long
        /// menus close up so their last item ends above the hint and inside the screen's rounded edge.
        /// </summary>
        [UnityTest]
        public IEnumerator LongMenus_EndAboveTheHint_AndInsideTheScreen()
        {
            GameSettings.CrtScreen = true;
            yield return null;
            var hint = GameObject.Find("/HUD/Hint").GetComponent<RectTransform>();
            var hintText = hint.GetComponent<TMPro.TMP_Text>();
            hintText.ForceMeshUpdate();
            float hintTop = RectTransformUtility.WorldToScreenPoint(null, hint.TransformPoint(new Vector3(0f, hintText.textBounds.max.y, 0f))).y;
            Assert.Greater(hintTop, 0f, "the hint has text");

            foreach (MenuList menu in new[] { Shell.TitleMenu, Shell.OptionsMenu })
            {
                if (menu == Shell.OptionsMenu) Shell.OpenOptions(Shell.TitleMenu);
                yield return null;
                RectTransform last = menu.ItemRect(menu.Count - 1);
                var text = last.GetComponent<TMPro.TMP_Text>();
                text.ForceMeshUpdate();
                Vector2 bottom = RectTransformUtility.WorldToScreenPoint(null, last.TransformPoint(new Vector3(0f, text.textBounds.min.y, 0f)));
                Assert.Greater(bottom.y, hintTop, $"{menu.name}'s last item ({menu.LabelAt(menu.Count - 1)}) ends above the hint");
                Assert.Greater(CrtRules.InsideBy(bottom, new Vector2(Screen.width, Screen.height)), 10f, "inside the screen's edge");
            }
            Shell.CloseOptions();
        }

        /// <summary>Needs a graphics device (the Editor; skipped in a -nographics batch run).</summary>
        [UnityTest]
        public IEnumerator Picture_IsCutIntoARoundedScreen_WithABlackBezel_OverTheUiToo()
        {
            if (!HasGraphics) Assert.Ignore("needs a graphics device");
            GameSettings.CrtScreen = true;
            GameSettings.CrtStrength = 0.6f;
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Color corner = shot.GetPixel(1, 1), corner2 = shot.GetPixel(shot.width - 2, shot.height - 2);
                Assert.Less(corner.maxColorComponent, 0.01f, "a corner is bezel: black, over the game and the UI");
                Assert.Less(corner2.maxColorComponent, 0.01f);
                float brightest = 0f;
                for (int x = shot.width / 4; x < shot.width * 3 / 4; x += 7)
                    brightest = Mathf.Max(brightest, shot.GetPixel(x, shot.height * 2 / 3).maxColorComponent);
                Assert.Greater(brightest, 0.2f, "the title shows through the glass");
            }
            finally
            {
                Object.Destroy(shot);
            }
        }
    }
}
