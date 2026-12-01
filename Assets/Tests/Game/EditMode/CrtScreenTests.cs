using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Editor;
using GameOff.Game.Feel;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 23: the retro TV screen. Its setting saves and loads; the bend's maths (the mouse, UI pinned to the world, the
    /// bezel's edge) agree with the shaders' and keep the HUD clear of the bezel; the content builder sets up URP's full-screen
    /// pass on the Renderer2D with the picture's material and puts the glass on the top-most canvas.
    /// </summary>
    public class CrtScreenTests
    {
        // ---------- The setting ----------

        [Test]
        public void Setting_SavesAndLoads_OnAndStrength()
        {
            bool on = GameSettings.CrtScreen;
            float strength = GameSettings.CrtStrength;
            try
            {
                GameSettings.CrtScreen = false;
                GameSettings.CrtStrength = 0.3f;
                Assert.AreEqual(0, PlayerPrefs.GetInt("gameoff.crt", -1), "saved: off");
                Assert.AreEqual(0.3f, PlayerPrefs.GetFloat("gameoff.crtStrength", -1f), 1e-4f, "saved: strength");

                GameSettings.Reload();
                Assert.IsFalse(GameSettings.CrtScreen, "loads off");
                Assert.AreEqual(0.3f, GameSettings.CrtStrength, 1e-4f, "loads the strength");

                GameSettings.CrtScreen = true;
                GameSettings.Reload();
                Assert.IsTrue(GameSettings.CrtScreen, "loads on");
            }
            finally
            {
                GameSettings.CrtScreen = on;
                GameSettings.CrtStrength = strength;
            }
        }

        [Test]
        public void Setting_OnByDefault_AndTheStrengthStepsInTenths_NeverToNothing()
        {
            Assert.AreEqual(0.2f, CrtRules.DefaultStrength, 1e-6f, "milestone 24: 2 of 10 (it was 6)");
            Assert.AreEqual(0.1f, GameSettings.ClampStrength(0f), 1e-6f, "1 bar at least: OFF is the toggle's job");
            Assert.AreEqual(0.1f, GameSettings.ClampStrength(-2f), 1e-6f);
            Assert.AreEqual(1f, GameSettings.ClampStrength(1.7f), 1e-6f);
            Assert.AreEqual(0.3f, GameSettings.ClampStrength(0.31f), 1e-6f);
            for (int s = 1; s <= 10; s++)
                Assert.AreEqual(s, GameSettings.ToSteps(GameSettings.ClampStrength(GameSettings.FromSteps(s))), "the slider's bars round-trip");

            // A player who never touched it gets it on: a fresh key reads the default.
            const string probe = "gameoff.crt.__probe";
            PlayerPrefs.DeleteKey(probe);
            Assert.AreEqual(1, PlayerPrefs.GetInt(probe, 1));
        }

        // ---------- The bend ----------

        private static readonly Vector2 Hd = new Vector2(1280f, 720f), Itch = new Vector2(1280f, 800f);

        [Test]
        public void Warp_LeavesTheMiddleCrossAlone_AndPullsTheCornersIn()
        {
            Assert.AreEqual(Vector2.zero, CrtRules.Warp(Vector2.zero));
            for (float t = -1f; t <= 1f; t += 0.25f)
            {
                Assert.AreEqual(t, CrtRules.Warp(new Vector2(t, 0f)).x, 1e-6f, "the middle row");
                Assert.AreEqual(t, CrtRules.Warp(new Vector2(0f, t)).y, 1e-6f, "the middle column");
            }
            Vector2 corner = CrtRules.Warp(Vector2.one);
            Assert.Greater(corner.x, 1f, "a corner of the screen looks past the picture's edge: the bezel");
            Assert.Greater(corner.y, 1f);
            Assert.Less(corner.x, 1.05f, "gentle");
            Assert.Less(corner.y, 1.05f, "gentle");
        }

        [Test]
        public void Unwarp_UndoesTheWarp_EverywhereOnTheScreen()
        {
            for (float x = -1f; x <= 1.001f; x += 0.1f)
            for (float y = -1f; y <= 1.001f; y += 0.1f)
            {
                var c = new Vector2(x, y);
                Vector2 back = CrtRules.Unwarp(CrtRules.Warp(c));
                Assert.Less((back - c).magnitude, 1e-5f, $"at {c}");
            }
            foreach (Vector2 size in new[] { Hd, Itch })
            {
                var p = new Vector2(97f, 655f);
                Vector2 picture = CrtRules.ScreenToPicture(p, size);
                Assert.AreNotEqual(p, picture, "off the middle cross the mouse is moved");
                Assert.Less((CrtRules.PictureToScreen(picture, size) - p).magnitude, 0.01f, "and moved back");
                Assert.AreEqual(size * 0.5f, CrtRules.ScreenToPicture(size * 0.5f, size), "the middle stays");
            }
        }

        [Test]
        public void TheEdge_IsInsideInTheMiddle_OnTheBezelAtTheCorners_AndOnTheEdgeAtTheSidesMiddles()
        {
            foreach (Vector2 size in new[] { Hd, Itch })
            {
                Assert.Greater(CrtRules.InsideBy(size * 0.5f, size), 300f, "the middle");
                Assert.Less(CrtRules.InsideBy(new Vector2(0.5f, 0.5f), size), -5f, "a corner pixel is bezel");
                Assert.Less(CrtRules.InsideBy(new Vector2(size.x - 0.5f, size.y - 0.5f), size), -5f);
                Assert.AreEqual(0.5f, CrtRules.InsideBy(new Vector2(size.x - 0.5f, size.y * 0.5f), size), 0.01f, "the right side's middle reaches the screen's edge");
                Assert.AreEqual(0.5f, CrtRules.InsideBy(new Vector2(size.x * 0.5f, 0.5f), size), 0.01f, "the bottom's middle too");
            }
        }

        /// <summary>
        /// The HUD sits 40 x 28 units in from the top corners of the 1920x1080 reference canvas (match 0.5): its HP bar and
        /// LEFT count must stay clear of the bezel at 1280x720 and in the 1280x800 itch embed, and so must the bottom of the
        /// screen's SHIFT bar and hints.
        /// </summary>
        [Test]
        public void TheHud_StaysClearOfTheBezel_At720pAndInTheItchEmbed()
        {
            foreach (Vector2 size in new[] { Hd, Itch, new Vector2(1920f, 1080f) })
            {
                float scale = Mathf.Sqrt(size.x / 1920f * (size.y / 1080f));
                Vector2[] corners =
                {
                    new Vector2(40f * scale, size.y - 28f * scale),          // HP bar, top left
                    new Vector2(size.x - 40f * scale, size.y - 28f * scale), // LEFT, top right
                    new Vector2(24f * scale, 130f * scale),                  // test mode's key list, bottom left
                    new Vector2(size.x * 0.5f - 280f * scale, 46f * scale),  // the SHIFT bar's left end
                };
                foreach (Vector2 p in corners)
                    Assert.Greater(CrtRules.InsideBy(p, size), 6f * scale, $"{p} at {size} is clear of the bezel");
            }
        }

        [Test]
        public void Scanlines_AreAWholeNumberOfPixelsApart_AboutTwoHundredFortyDownTheScreen()
        {
            Assert.AreEqual(3, CrtRules.LinePeriod(720));
            Assert.AreEqual(3, CrtRules.LinePeriod(800));
            Assert.AreEqual(4, CrtRules.LinePeriod(1080));
            Assert.AreEqual(7, CrtRules.LinePeriod(1600));
            Assert.AreEqual(2, CrtRules.LinePeriod(100), "never under two");
        }

        [Test]
        public void TheFeature_RunsOnlyForAGameCameraDrawingToTheScreen_WhileTheScreenIsOn()
        {
            Assert.IsFalse(CrtScreen.Active, "no CRT screen in an edit-mode test");
            Assert.IsFalse(CrtScreenFeature.RunsFor(CameraType.Game, null), "nothing runs without the screen");
            Assert.AreEqual(new Vector2(123f, 456f), CrtScreen.ScreenToPicture(new Vector2(123f, 456f)), "the mouse is left alone while it's off");
        }

        // ---------- The content ----------

        [Test]
        public void TheBuilder_PutsUrpsFullScreenPassOnTheRenderer2D_WithThePictureMaterial()
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(GameContentBuilder.RendererDataPath);
            Assert.IsNotNull(data, "Renderer2D");
            Assert.AreEqual("Renderer2DData", data.GetType().Name, "the 2D renderer");
            Assert.Greater(QualitySettings.count, 0);
            for (int q = 0; q < QualitySettings.count; q++)
            {
                var urp = (QualitySettings.GetRenderPipelineAssetAt(q) ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
                Assert.IsNotNull(urp, $"quality level {q} draws with URP");
                Assert.AreSame(data, urp.rendererDataList[0], $"quality level {q} draws with this renderer");
            }

            CrtScreenFeature[] features = data.rendererFeatures.OfType<CrtScreenFeature>().ToArray();
            Assert.AreEqual(1, features.Length, "one CRT pass");
            CrtScreenFeature f = features[0];
            Assert.IsInstanceOf<FullScreenPassRendererFeature>(f, "URP's built-in full-screen pass");
            Assert.IsTrue(f.isActive);
            Assert.AreEqual(FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing, f.injectionPoint, "bloom, vignette and aberration bend with the picture");
            Assert.IsTrue(f.fetchColorBuffer, "it reads the frame");
            Assert.AreEqual(0, f.passIndex);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(GameContentBuilder.CrtMaterialPath);
            Assert.AreSame(mat, f.passMaterial);
            Assert.AreEqual("GlyphWar/CrtScreen", mat.shader.name);
            Assert.IsTrue(mat.shader.isSupported, "the picture's shader compiles here");
            Assert.IsFalse(ShaderUtil.ShaderHasError(mat.shader), "no shader errors");

            var so = new SerializedObject(data);
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            Assert.AreEqual(data.rendererFeatures.Count, map.arraySize, "URP's feature map matches its list");
            for (int i = 0; i < map.arraySize; i++) Assert.AreNotEqual(0L, map.GetArrayElementAtIndex(i).longValue, $"feature {i} mapped");
        }

        [Test]
        public void TheScene_HasTheGlassOnTheTopMostCanvas_NeverTakingTheMouse()
        {
            var glassMat = AssetDatabase.LoadAssetAtPath<Material>(GameContentBuilder.CrtGlassMaterialPath);
            Assert.IsNotNull(glassMat);
            Assert.AreEqual("GlyphWar/CrtGlass", glassMat.shader.name);
            Assert.IsTrue(glassMat.shader.isSupported);
            Assert.IsFalse(ShaderUtil.ShaderHasError(glassMat.shader), "no shader errors");

            Scene scene = SceneManager.GetSceneByPath(GameContentBuilder.ArenaScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(GameContentBuilder.ArenaScenePath, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();
                CrtScreen[] screens = all.Select(g => g.GetComponent<CrtScreen>()).Where(c => c != null).ToArray();
                Assert.AreEqual(1, screens.Length, "one CRT screen");
                Canvas canvas = screens[0].GetComponent<Canvas>();
                Assert.IsNotNull(canvas);
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
                foreach (Canvas other in all.Select(g => g.GetComponent<Canvas>()).Where(c => c != null && c != canvas))
                    Assert.Greater(canvas.sortingOrder, other.sortingOrder, $"over {other.name}");
                Assert.IsNull(canvas.GetComponent<GraphicRaycaster>(), "the glass never takes a click");

                var glass = screens[0].Glass as RawImage;
                Assert.IsNotNull(glass, "the glass is a RawImage");
                Assert.AreSame(glassMat, glass.material);
                Assert.IsFalse(glass.raycastTarget);
                var rt = (RectTransform)glass.transform;
                Assert.AreEqual(Vector2.zero, rt.anchorMin);
                Assert.AreEqual(Vector2.one, rt.anchorMax, "full screen");

                var bezelMat = AssetDatabase.LoadAssetAtPath<Material>(GameContentBuilder.CrtBezelMaterialPath);
                var bezel = screens[0].Bezel as RawImage;
                Assert.IsNotNull(bezel, "the bezel's lip");
                Assert.AreSame(bezelMat, bezel.material);
                Assert.AreSame(glassMat.shader, bezelMat.shader, "one shader, two blends");
                Assert.AreEqual(1f, bezelMat.GetFloat("_Lip"));
                Assert.AreEqual((float)BlendMode.One, bezelMat.GetFloat("_DstBlend"), "it adds light");
                Assert.AreEqual((float)BlendMode.DstColor, glassMat.GetFloat("_SrcBlend"), "the glass multiplies");
                Assert.Greater(bezel.transform.GetSiblingIndex(), glass.transform.GetSiblingIndex(), "the lip over the glass");
                Assert.IsFalse(bezel.raycastTarget);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void TheVignette_IsStrongerThanBefore()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GameContentBuilder.VolumeProfilePath);
            Assert.IsTrue(profile.TryGet(out Vignette v));
            Assert.IsTrue(v.active);
            Assert.That(v.intensity.value, Is.InRange(0.45f, 0.5f), "was 0.32");
            Assert.AreEqual(GameContentBuilder.VignetteIntensity, v.intensity.value, 1e-6f);
            Assert.IsTrue(profile.TryGet(out Bloom bloom) && bloom.active, "bloom stays");
            Assert.IsTrue(profile.TryGet(out ChromaticAberration ca) && ca.active, "chromatic aberration stays");
        }
    }
}
