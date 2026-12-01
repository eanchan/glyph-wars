using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GameOff.Game.Editor
{
    /// <summary>
    /// Rebuilds all generated content from code: import settings, data assets, prefabs and the Arena scene.
    /// Run from the menu (GameOff ▸ Rebuild All Content) or headless:
    ///   unity command script eval 'GameOff.Game.Editor.GameContentBuilder.BuildAll(); return "ok";'
    /// Idempotent: assets keep their GUIDs, prefabs and the scene are regenerated in place.
    /// Hand-tuned values belong in this file (or move to the assets once a designer owns them).
    /// </summary>
    public static class GameContentBuilder
    {
        public const string ArenaScenePath = "Assets/Scenes/Arena.unity";
        public const string GlyphDir = "Assets/Art/Glyphs";
        public const string DataDir = "Assets/Data";
        public const string PrefabDir = "Assets/Prefabs";
        public const string AudioDir = "Assets/Audio";
        /// <summary>
        /// Milestone 13: THE UI font, in one place. Every text in the game (HUD, menus, cards, damage pops) uses the TMP asset
        /// baked from <c>Assets/Fonts/&lt;UiFontName&gt;.ttf</c> (made on the first build if it's missing; delete it to bake again),
        /// with Space Mono's atlas as its fallback. Another pick = drop its .ttf (and OFL text) in Assets/Fonts and change this
        /// line. (Space Mono Bold until M12: the designer found its W, M and N too alike.)
        /// </summary>
        public const string UiFontName = "ChakraPetch-Bold";
        public const string UiFontFile = "Assets/Fonts/" + UiFontName + ".ttf";
        public const string FontAssetPath = "Assets/Fonts/" + UiFontName + " SDF.asset";
        /// <summary>The big banners' material (milestone 10): the font's atlas on the full SDF shader with a dark outline and a soft underlay.</summary>
        public const string BannerMaterialPath = "Assets/Fonts/" + UiFontName + " SDF Banner.mat";
        /// <summary>The fallback for any character the UI font lacks (and the in-world glyphs' font).</summary>
        public const string FallbackFontAssetPath = "Assets/Fonts/SpaceMono-Bold SDF.asset";
        /// <summary>Milestone 13: the cards' pictures (Tools/gen_card_art.py) and the asset that maps card ids to them.</summary>
        public const string CardArtDir = "Assets/Art/Cards";
        /// <summary>Pictures drawn by hand at the art desk (Tools/art_tool.py): card_&lt;id&gt;.png here wins over <see cref="CardArtDir"/>.</summary>
        public const string DrawnArtDir = "Assets/Art/Drawn";
        public const string CardArtAssetPath = DataDir + "/CardArt.asset";
        public const string VolumeProfilePath = "Assets/Settings/ArenaVolumeProfile.asset";
        public const string FlashProfilePath = "Assets/Settings/FlashVolumeProfile.asset";
        public const string TrailMaterialPath = "Assets/Art/Materials/SpriteUnlit.mat";
        /// <summary>Milestone 23: the retro TV screen (Feel/CrtScreen): the picture pass's and the glass's shaders and materials, and the renderer they run on.</summary>
        public const string CrtShaderPath = "Assets/Art/Shaders/CrtScreen.shader";
        public const string CrtGlassShaderPath = "Assets/Art/Shaders/CrtGlass.shader";
        public const string CrtMaterialPath = "Assets/Art/Materials/CrtScreen.mat";
        public const string CrtGlassMaterialPath = "Assets/Art/Materials/CrtGlass.mat";
        public const string CrtBezelMaterialPath = "Assets/Art/Materials/CrtBezel.mat";
        public const string RendererDataPath = "Assets/Settings/Renderer2D.asset";
        /// <summary>The glass's canvas: over every other canvas (the HUD is 10), the fader included.</summary>
        public const int CrtCanvasOrder = 32000;

        public static readonly Vector2 ArenaSize = new Vector2(48f, 28f);
        private const float GlyphPixelsPerUnit = 160f;
        /// <summary>Milestone 26: the ¢ shot's size (was 0.36 with the bare glyph).</summary>
        private const float CentScale = 0.56f;

        private sealed class Content
        {
            public Projectile Projectile;
            public WeaponDefinition Weapon;
            public WeaponDefinition Pellet;
            public WeaponDefinition EnemyPellet;
            public WeaponDefinition HeavyShot;
            public WeaponDefinition SigmaShot;
            public WeaponDefinition CapsWeapon;
            public WeaponDefinition Cent;
            public CharacterRoster Roster;
            public GameObject PowerUpPrefab;
            public LetterCharacter CharacterA;
            public LetterCharacter CharacterO;
            public LetterCharacter CharacterT;
            public GlyphSet Digits;
            public AudioLibrary Audio;
            public TMP_FontAsset Font;
            public CardArt CardArt;
            public VolumeProfile Volume;
            public VolumeProfile FlashVolume;
            public WeaponDefinition Spark;
            public Material TrailMaterial;
            public Material CrtScreenMaterial;
            public Material CrtGlassMaterial;
            public Material CrtBezelMaterial;
            public GameObject PlayerPrefab;
            public GameObject EnemyPrefab;
        }

        [MenuItem("GameOff/Rebuild All Content")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode before rebuilding content.");

            EnsureFolder(DataDir);
            EnsureFolder(PrefabDir);
            EnsureFolder("Assets/Art/Materials");

            ConfigureSpriteImports();
            var c = new Content();
            c.TrailMaterial = BuildTrailMaterial();
            c.Font = BuildFontAsset();
            c.CardArt = BuildCardArt();
            c.Volume = BuildVolumeProfile();
            c.FlashVolume = BuildFlashProfile();
            c.CrtScreenMaterial = BuildCrt(out c.CrtGlassMaterial, out c.CrtBezelMaterial);
            c.Audio = BuildAudioLibrary();
            c.Digits = BuildGlyphSet();
            c.Projectile = BuildProjectilePrefab(c);
            BuildWeapons(c);
            c.CharacterA = BuildCharacterA(c);
            c.CharacterO = BuildCharacterO();
            c.CharacterT = BuildCharacterT(c);
            c.Roster = BuildRoster(c);
            c.EnemyPrefab = BuildEnemyPrefab(c);
            c.PowerUpPrefab = BuildPowerUpPrefab();
            c.PlayerPrefab = BuildPlayerPrefab(c);
            AssetDatabase.SaveAssets();
            BuildArenaScene(c);
            AssetDatabase.SaveAssets();
            Debug.Log("[GameOff] Content rebuilt.");
        }

        // ---------- Imports ----------

        private static void ConfigureSpriteImports()
        {
            ConfigureCardArtImports();
            foreach (string path in Directory.GetFiles(GlyphDir, "*.png"))
            {
                string p = path.Replace('\\', '/');
                string name = Path.GetFileNameWithoutExtension(p);
                var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.filterMode = name == "shape_pixel" ? FilterMode.Point : FilterMode.Bilinear;
                imp.wrapMode = name == "shape_grid" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                s.spriteMeshType = name.StartsWith("shape_") ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
                s.spriteAlignment = (int)SpriteAlignment.Center;
                s.spritePixelsPerUnit = name switch
                {
                    "shape_pixel" => 4f,
                    "shape_grid" => 64f,
                    "shape_bolt" => 100f,
                    "shape_dot" => 64f,
                    "shape_shift" => 128f,
                    "shape_shift_fill" => 128f,
                    "shape_shift_dark" => 128f,
                    "shape_arrow" => 64f,
                    "shape_ring" => 256f,
                    "shape_arc" => 128f,
                    "shape_swirl" => 256f,
                    "shape_glow" => 128f,
                    "shape_diamond" => 64f,
                    // A heavy shot: 96 px bullseye = 0.75 units at scale 1.
                    "shape_heavy_shot" => 128f,
                    // Affix markers: 96 px ~ 0.32 units, a superscript beside the number.
                    "shape_affix_ring" => 256f,
                    _ when name.StartsWith("shape_affix_") => 300f,
                    // The boss's Σ is drawn at 2x: same size as a digit glyph at scale 1 (Σ is scaled up in play), crisp.
                    "glyph_sym_sigma" => GlyphPixelsPerUnit * 2f,
                    _ => GlyphPixelsPerUnit,
                };
                imp.SetTextureSettings(s);
                imp.SaveAndReimport();
            }
        }

        /// <summary>The cards' pictures: UI sprites, mipmapped so they stay clean at 1280x720.</summary>
        private static void ConfigureCardArtImports()
        {
            if (!Directory.Exists(CardArtDir)) return;
            var files = new List<string>(Directory.GetFiles(CardArtDir, "card_*.png"));
            // The pictures drawn at the art desk (Tools/art_tool.py): the same import.
            if (Directory.Exists(DrawnArtDir)) files.AddRange(Directory.GetFiles(DrawnArtDir, "*.png"));
            foreach (string path in files)
            {
                string p = path.Replace('\\', '/');
                var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                if (imp == null) continue;
                bool dirty = imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single ||
                             !imp.mipmapEnabled || !imp.alphaIsTransparency || imp.textureCompression != TextureImporterCompression.Uncompressed ||
                             !Mathf.Approximately(imp.spritePixelsPerUnit, 100f);
                if (!dirty) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = true;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.filterMode = FilterMode.Trilinear;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.spritePixelsPerUnit = 100f;
                imp.SaveAndReimport();
            }
        }

        /// <summary>Card id → picture, for every card and combo that has one in <see cref="CardArtDir"/>.</summary>
        private static CardArt BuildCardArt()
        {
            var art = LoadOrCreate<CardArt>(CardArtAssetPath);
            var ids = new List<string>();
            var sprites = new List<Sprite>();
            foreach (UpgradeDef d in UpgradeCatalog.All.Concat(UpgradeCatalog.Fallbacks))
            {
                if (ids.Contains(d.Id)) continue;
                // A picture drawn at the art desk replaces the one in Assets/Art/Cards.
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>($"{DrawnArtDir}/card_{d.Id}.png");
                if (s == null) s = AssetDatabase.LoadAssetAtPath<Sprite>($"{CardArtDir}/card_{d.Id}.png");
                if (s == null) continue;
                ids.Add(d.Id);
                sprites.Add(s);
            }
            art.ids = ids.ToArray();
            art.sprites = sprites.ToArray();
            EditorUtility.SetDirty(art);
            return art;
        }

        // ---------- Assets ----------

        private static Material BuildTrailMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            mat = new Material(shader) { name = "SpriteUnlit" };
            AssetDatabase.CreateAsset(mat, TrailMaterialPath);
            return mat;
        }

        /// <summary>
        /// The combo banner's material: the font atlas on "TextMeshPro/Distance Field" (the font's own material is the Mobile
        /// shader, whose outline never showed: M5's known issue), with a thick dark outline and a soft dark underlay so gold
        /// reads over a gold blast.
        /// </summary>
        private static Material BuildBannerMaterial(TMP_FontAsset font)
        {
            Shader sdf = Shader.Find("TextMeshPro/Distance Field");
            if (font == null || font.material == null || sdf == null) return null;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(BannerMaterialPath);
            if (mat == null)
            {
                mat = new Material(font.material) { name = UiFontName + " SDF Banner" };
                AssetDatabase.CreateAsset(mat, BannerMaterialPath);
            }
            else mat.CopyPropertiesFromMaterial(font.material);
            mat.shader = sdf;
            mat.SetTexture("_MainTex", font.material.GetTexture("_MainTex"));
            mat.SetFloat("_OutlineWidth", 0.22f);
            mat.SetColor("_OutlineColor", new Color(0.03f, 0.03f, 0.07f, 1f));
            mat.SetFloat("_OutlineSoftness", 0.05f);
            mat.SetFloat("_FaceDilate", 0.12f);
            mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.85f));
            mat.SetFloat("_UnderlayDilate", 0.55f);
            mat.SetFloat("_UnderlaySoftness", 0.6f);
            mat.SetFloat("_UnderlayOffsetX", 0f);
            mat.SetFloat("_UnderlayOffsetY", -0.25f);
            mat.EnableKeyword("OUTLINE_ON");
            mat.EnableKeyword("UNDERLAY_ON");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The UI font's TMP asset (baked from <see cref="UiFontFile"/> if missing), Space Mono's as its fallback.</summary>
        private static TMP_FontAsset BuildFontAsset()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            // Missing, baked before a character joined UiFont.Characters, or still holding one Space Mono should draw (M14: *).
            if (font == null || UiFont.Characters.Any(ch => !font.HasCharacter(ch)) || UiFont.FromFallback.Any(ch => font.HasCharacter(ch)))
                font = BakeUiFont();
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontAssetPath);
            if (fallback != null && fallback != font &&
                (font.fallbackFontAssetTable == null || font.fallbackFontAssetTable.Count != 1 || font.fallbackFontAssetTable[0] != fallback))
            {
                font.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
                EditorUtility.SetDirty(font);
            }
            return font;
        }

        /// <summary>
        /// Bakes <see cref="UiFontFile"/> into a static SDF atlas (printable ASCII + <see cref="UiFont.Extras"/>) at
        /// <see cref="FontAssetPath"/>. Throws if the font lacks any of them. Menu: GameOff ▸ Bake UI Font.
        /// </summary>
        [MenuItem("GameOff/Bake UI Font")]
        public static TMP_FontAsset BakeUiFont()
        {
            Font ttf = AssetDatabase.LoadAssetAtPath<Font>(UiFontFile) ?? throw new FileNotFoundException($"{UiFontFile} missing.");
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) != null) AssetDatabase.DeleteAsset(FontAssetPath);
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 2048, 1024, AtlasPopulationMode.Dynamic, false);
            font.name = UiFontName + " SDF";
            font.TryAddCharacters(UiFont.Characters, out string missing);
            if (!string.IsNullOrEmpty(missing)) throw new InvalidOperationException($"{UiFontFile} lacks or couldn't fit: '{missing}'");
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, FontAssetPath);
            Texture2D atlas = font.atlasTexture;
            atlas.name = font.name + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, font);
            Material mat = font.material;
            mat.name = font.name + " Material";
            AssetDatabase.AddObjectToAsset(mat, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        }

        private static VolumeProfile BuildVolumeProfile()
        {
            var profile = LoadOrCreate<VolumeProfile>(VolumeProfilePath);
            T Get<T>() where T : VolumeComponent
            {
                if (profile.TryGet(out T comp)) return comp;
                comp = profile.Add<T>(true);
                AssetDatabase.AddObjectToAsset(comp, profile);
                return comp;
            }
            var bloom = Get<Bloom>();
            bloom.active = true;
            bloom.threshold.Override(0.68f);
            bloom.intensity.Override(1.5f);
            bloom.scatter.Override(0.7f);
            // Milestone 23: more vignette ("add more vignette", was 0.32): darker, rounder corners like a TV's, the court's
            // middle untouched. With the CRT screen on, the glass adds its own falloff into the bezel on top.
            var vignette = Get<Vignette>();
            vignette.active = true;
            vignette.intensity.Override(VignetteIntensity);
            vignette.smoothness.Override(VignetteSmoothness);
            vignette.rounded.Override(VignetteRounded);
            var chroma = Get<ChromaticAberration>();
            chroma.active = true;
            chroma.intensity.Override(0.12f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Milestone 23: the arena's vignette (was 0.32 / 0.55, not rounded).</summary>
        public const float VignetteIntensity = 0.48f;
        public const float VignetteSmoothness = 0.45f;
        public const bool VignetteRounded = false;

        /// <summary>
        /// Milestone 23: the retro TV screen. The picture: URP's full-screen pass (<see cref="CrtScreenFeature"/>, a
        /// FullScreenPassRendererFeature after post-processing) on the Renderer2D with the GlyphWar/CrtScreen material. The glass:
        /// the GlyphWar/CrtGlass material, on a top-most canvas in the scene (<see cref="BuildCrtGlass"/>). Both shaders read their
        /// numbers from globals (Feel/CrtScreen), so the materials hold nothing that changes.
        /// </summary>
        private static Material BuildCrt(out Material glass, out Material bezel)
        {
            EnsureFolder("Assets/Art/Materials");
            Material Mat(string path, string shaderPath)
            {
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath)
                                ?? throw new FileNotFoundException("CRT shader missing", shaderPath);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
                return mat;
            }
            Material screen = Mat(CrtMaterialPath, CrtShaderPath);
            glass = Mat(CrtGlassMaterialPath, CrtGlassShaderPath);
            glass.SetFloat("_Lip", 0f);
            glass.SetFloat("_SrcBlend", (float)BlendMode.DstColor); // a 2x multiply
            glass.SetFloat("_DstBlend", (float)BlendMode.SrcColor);
            // The bezel's lip: the same shader adding a faint line of light just outside the picture.
            bezel = Mat(CrtBezelMaterialPath, CrtGlassShaderPath);
            bezel.SetFloat("_Lip", 1f);
            bezel.SetFloat("_SrcBlend", (float)BlendMode.One);
            bezel.SetFloat("_DstBlend", (float)BlendMode.One);

            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererDataPath)
                       ?? throw new FileNotFoundException("Renderer2D missing", RendererDataPath);
            CrtScreenFeature feature = data.rendererFeatures.OfType<CrtScreenFeature>().FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<CrtScreenFeature>();
                feature.name = "CRT Screen";
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
            }
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.None;
            feature.bindDepthStencilAttachment = false;
            feature.passMaterial = screen;
            feature.passIndex = 0;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets(); // the feature has its local id in the file now

            // The renderer's map of its features' local ids (what URP's inspector keeps beside the list).
            var so = new SerializedObject(data);
            SerializedProperty map = Prop(so, "m_RendererFeatureMap");
            map.arraySize = data.rendererFeatures.Count;
            for (int i = 0; i < data.rendererFeatures.Count; i++)
            {
                long id = 0;
                if (data.rendererFeatures[i] != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.rendererFeatures[i], out _, out id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            EditorUtility.SetDirty(data);
            return screen;
        }

        /// <summary>
        /// Milestone 23: the CRT's glass in the scene: its own Screen Space Overlay canvas above every other (the HUD's, the
        /// fader's), one full-screen RawImage with the glass material and one with the bezel's lip over it (neither takes the
        /// mouse), and <see cref="CrtScreen"/>, which switches the TV look with OPTIONS ▸ CRT SCREEN.
        /// </summary>
        private static void BuildCrtGlass(Content c)
        {
            var go = new GameObject("CRT Screen", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CrtCanvasOrder;
            var glassGo = new GameObject("Glass", typeof(RectTransform));
            glassGo.transform.SetParent(go.transform, false);
            Stretch((RectTransform)glassGo.transform);
            var glass = glassGo.AddComponent<RawImage>();
            glass.material = c.CrtGlassMaterial;
            glass.color = Color.white;
            glass.raycastTarget = false;
            var bezelGo = new GameObject("Bezel", typeof(RectTransform));
            bezelGo.transform.SetParent(go.transform, false);
            Stretch((RectTransform)bezelGo.transform);
            var bezel = bezelGo.AddComponent<RawImage>();
            bezel.material = c.CrtBezelMaterial;
            bezel.color = Color.white;
            bezel.raycastTarget = false;
            var crt = go.AddComponent<CrtScreen>();
            SetRef(crt, "glass", glass);
            SetRef(crt, "bezel", bezel);
        }

        /// <summary>The bomb's glow: blended in at weight 1 and faded out by the HUD (bloom on everything + exposure).</summary>
        private static VolumeProfile BuildFlashProfile()
        {
            var profile = LoadOrCreate<VolumeProfile>(FlashProfilePath);
            T Get<T>() where T : VolumeComponent
            {
                if (profile.TryGet(out T comp)) return comp;
                comp = profile.Add<T>(true);
                AssetDatabase.AddObjectToAsset(comp, profile);
                return comp;
            }
            var bloom = Get<Bloom>();
            bloom.active = true;
            bloom.threshold.Override(0.15f);
            bloom.intensity.Override(7f);
            bloom.scatter.Override(0.85f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.72f));
            var color = Get<ColorAdjustments>();
            color.active = true;
            color.postExposure.Override(1.1f);
            color.saturation.Override(25f);
            var chroma = Get<ChromaticAberration>();
            chroma.active = true;
            chroma.intensity.Override(0.6f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static AudioLibrary BuildAudioLibrary()
        {
            var lib = LoadOrCreate<AudioLibrary>($"{DataDir}/AudioLibrary.asset");
            lib.shoot = Clip("sfx_shoot");
            lib.hit = Clip("sfx_hit");
            lib.enemyDie = Clip("sfx_enemy_die");
            lib.playerHurt = Clip("sfx_player_hurt");
            lib.formUp = Clip("sfx_form_up");
            lib.formDown = Clip("sfx_form_down");
            lib.uiClick = Clip("sfx_ui_click");
            lib.win = Clip("sfx_win");
            lib.lose = Clip("sfx_lose");
            lib.symbol = Clip("sfx_symbol");
            lib.swing = Clip("sfx_swing");
            lib.zap = Clip("sfx_zap");
            lib.coin = Clip("sfx_coin");
            lib.steal = Clip("sfx_steal");
            lib.dash = Clip("sfx_dash");
            lib.summon = Clip("sfx_summon");
            lib.burst = Clip("sfx_burst");
            lib.powerUp = Clip("sfx_powerup");
            lib.bomb = Clip("sfx_bomb");
            lib.shieldBreak = Clip("sfx_shield_break");
            lib.buy = Clip("sfx_buy");
            lib.deny = Clip("sfx_deny");
            lib.crit = Clip("sfx_crit");
            lib.explode = Clip("sfx_explode");
            lib.ricochet = Clip("sfx_ricochet");
            lib.ignite = Clip("sfx_ignite");
            lib.freeze = Clip("sfx_freeze");
            lib.shatter = Clip("sfx_shatter");
            lib.shock = Clip("sfx_shock");
            lib.poison = Clip("sfx_poison");
            lib.dodge = Clip("sfx_dodge");
            lib.combo = Clip("sfx_combo");
            lib.firestorm = Clip("sfx_firestorm");
            lib.thunder = Clip("sfx_thunder");
            lib.bulletHell = Clip("sfx_bullet_hell");
            lib.horizon = Clip("sfx_horizon");
            lib.rapture = Clip("sfx_rapture");
            lib.plague = Clip("sfx_plague");
            lib.morse = Clip("sfx_morse");
            lib.midas = Clip("sfx_midas");
            lib.capsForever = Clip("sfx_caps_forever");
            lib.absoluteZero = Clip("sfx_absolute_zero");
            lib.thornShell = Clip("sfx_thorn_shell");
            lib.tesla = Clip("sfx_tesla");
            lib.heatWave = Clip("sfx_heat_wave");
            lib.cash = Clip("sfx_cash");
            lib.pinball = Clip("sfx_pinball");
            lib.wreck = Clip("sfx_wreck");
            lib.clank = Clip("sfx_clank");
            lib.hexCrack = Clip("sfx_hex_crack");
            lib.fuse = Clip("sfx_fuse");
            lib.regen = Clip("sfx_regen");
            lib.drink = Clip("sfx_drink");
            lib.hatch = Clip("sfx_hatch");
            lib.frostHit = Clip("sfx_frost_hit");
            lib.affixAlert = Clip("sfx_affix_alert");
            lib.bossIntro = Clip("sfx_boss_intro");
            lib.bossRoar = Clip("sfx_boss_roar");
            lib.bossBeam = Clip("sfx_boss_beam");
            lib.bossCharge = Clip("sfx_boss_charge");
            lib.bossDeath = Clip("sfx_boss_death");
            lib.bossSum = Clip("sfx_boss_sum");
            lib.bossPulse = Clip("sfx_boss_pulse");
            lib.heavyCharge = Clip("sfx_heavy_charge");
            lib.heavyFire = Clip("sfx_heavy_fire");
            lib.heavySoak = Clip("sfx_heavy_soak");
            lib.sigmaShot = Clip("sfx_sigma_shot");
            lib.spaceDash = Clip("sfx_space_dash");
            lib.wordWrap = Clip("sfx_word_wrap");
            lib.cursorZap = Clip("sfx_cursor_zap");
            lib.toggleCase = Clip("sfx_toggle_case");
            lib.deadKey = Clip("sfx_dead_key");
            lib.scrollLock = Clip("sfx_scroll_lock");
            lib.paste = Clip("sfx_paste");
            lib.cutPaste = Clip("sfx_cut_paste");
            lib.liveWire = Clip("sfx_live_wire");
            lib.redacted = Clip("sfx_redacted");
            lib.infiniteScroll = Clip("sfx_infinite_scroll");
            lib.turretDrop = Clip("sfx_turret_drop");
            lib.turretFold = Clip("sfx_turret_fold");
            lib.ambientBed = Clip("amb_bed");
            // The boss track (2026-11-29; Σ and the mini-boss): Roger's piece, 140 BPM, cut in two on a bar line.
            // music_boss_head is its first 44 bars (75.444 s: the build, two sections and the breakdown), played once;
            // music_boss_loop is its last 16 bars (27.429 s) and goes round until the boss is deleted.
            // Not from Tools/gen_sfx.py (music_loop / music_boss are that script's old synth loops, unused).
            // The levels: one loop each (music_wave_NN, cut from the shared beats on a section the beat itself repeats, so
            // each wraps clean), slowest first; endless goes round them again. music_wave_NN_dead is the same loop muffled
            // (mono, 22 kHz) for the death cut, and music_boss_dead the boss loop's. music_title is the title's loop.
            lib.music = Clip("music_title");
            var waveLoops = new System.Collections.Generic.List<AudioClip>();
            var deadLoops = new System.Collections.Generic.List<AudioClip>();
            for (int i = 1; File.Exists($"{AudioDir}/music_wave_{i:00}.wav"); i++)
            {
                waveLoops.Add(Clip($"music_wave_{i:00}"));
                deadLoops.Add(Clip($"music_wave_{i:00}_dead"));
            }
            lib.waveMusic = waveLoops.ToArray();
            lib.waveMusicDead = deadLoops.ToArray();
            lib.bossMusicDead = Clip("music_boss_dead");
            // Optional, chosen in the music editor (Tools/music_tool.py): shop music (general, or a level's own part)
            // and the clip for the moment a boss is beaten. Missing files are simply not used.
            lib.shopMusic = OptionalClip("music_shop");
            lib.waveShopMusic = new AudioClip[waveLoops.Count];
            for (int i = 0; i < waveLoops.Count; i++) lib.waveShopMusic[i] = OptionalClip($"music_shop_{i + 1:00}");
            lib.bossMusicEnd = OptionalClip("music_boss_end");
            // Also from the editor: a level's lead-in (once, then its loop), one piece for every death, the mini-boss's own.
            lib.waveMusicIntro = new AudioClip[waveLoops.Count];
            for (int i = 0; i < waveLoops.Count; i++) lib.waveMusicIntro[i] = OptionalClip($"music_wave_{i + 1:00}_intro");
            lib.deathMusic = OptionalClip("music_death");
            lib.miniBossMusic = OptionalClip("music_miniboss");
            lib.miniBossMusicHead = OptionalClip("music_miniboss_intro");
            lib.miniBossMusicDead = OptionalClip("music_miniboss_dead");
            lib.bossMusic = Clip("music_boss_loop");
            lib.bossMusicHead = OptionalClip("music_boss_head");
            EditorUtility.SetDirty(lib);
            return lib;
        }

        private static GlyphSet BuildGlyphSet()
        {
            var set = LoadOrCreate<GlyphSet>($"{DataDir}/GlyphSet_Digits.asset");
            set.digits = Enumerable.Range(0, 10).Select(d => Sprite($"glyph_digit_{d}")).ToArray();
            set.symbols = Enumerable.Range(0, 10).Select(d => Sprite(SymbolRules.SpriteName(SymbolRules.SymbolForDigit(d)))).ToArray();
            set.orbiter = Sprite("glyph_lower_o");
            set.cent = Sprite("glyph_sym_cent");
            set.sigma = Sprite("glyph_sym_sigma");
            // Milestone 15: the boss rework's pieces.
            set.plus = Sprite("glyph_sym_plus");
            set.shiftKey = Sprite("shape_shift");
            set.shiftFill = Sprite("shape_shift_fill");
            set.shiftDark = Sprite("shape_shift_dark");
            set.pixel = Sprite("shape_pixel");
            EditorUtility.SetDirty(set);
            return set;
        }

        private static void BuildWeapons(Content c)
        {
            // Lowercase a: small, quick pellets.
            var pellet = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_aPellet.asset");
            pellet.projectilePrefab = c.Projectile;
            pellet.damage = 1;
            pellet.projectileSpeed = 20f;
            pellet.fireInterval = 0.11f;
            pellet.lifetime = 1.1f;
            pellet.projectilesPerShot = 1;
            pellet.projectileScale = 0.6f;
            pellet.projectileColor = Palette.Bolt;
            pellet.spreadDegrees = 0f;
            pellet.recoil = 0.08f;
            pellet.fireSfx = SfxId.Shoot;
            EditorUtility.SetDirty(pellet);
            c.Pellet = pellet;

            // Uppercase A (SHIFT power-up): big, heavy bolts.
            var bolt = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_ABolt.asset");
            bolt.projectilePrefab = c.Projectile;
            // Milestone 11: SHIFT is briefer and hits harder (was 2 damage every 0.13 s).
            bolt.damage = ShiftRules.BoltDamage;
            bolt.clearsShots = true;
            bolt.projectileSpeed = 19f;
            bolt.fireInterval = ShiftRules.BoltInterval;
            bolt.lifetime = 1.4f;
            bolt.projectilesPerShot = 3;
            bolt.projectileScale = 1.5f;
            bolt.projectileColor = Palette.BoltBig;
            bolt.spreadDegrees = 16f;
            bolt.recoil = 0.2f;
            bolt.fireSfx = SfxId.Shoot;
            EditorUtility.SetDirty(bolt);
            c.Weapon = bolt;

            // Enemy shots (the * star's rings).
            var enemy = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_EnemyPellet.asset");
            enemy.projectilePrefab = c.Projectile;
            enemy.damage = PlayerHp.Pellet;
            enemy.toughness = 2; // milestone 11: it takes two of your pellets to stop one (it cracks on the first)
            enemy.projectileSpeed = 7f;
            enemy.fireInterval = 1f;
            enemy.lifetime = 2.5f;
            enemy.projectilesPerShot = 1;
            enemy.projectileScale = 1f;
            enemy.projectileColor = Palette.EnemyShot;
            enemy.recoil = 0f;
            enemy.fireSfx = SfxId.Burst;
            EditorUtility.SetDirty(enemy);
            c.EnemyPellet = enemy;

            // Deep endless (milestone 10): a Heavy number's shot. A big slow rose bullseye your shots can't cancel.
            var heavy = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_HeavyShot.asset");
            heavy.projectilePrefab = c.Projectile;
            heavy.projectileSprite = Sprite("shape_heavy_shot");
            heavy.damage = AffixRules.HeavyDamage;
            heavy.projectileSpeed = AffixRules.HeavyShotSpeed;
            heavy.fireInterval = AffixRules.HeavyInterval;
            heavy.lifetime = AffixRules.HeavyShotLifetime;
            heavy.projectilesPerShot = 1;
            heavy.projectileScale = AffixRules.HeavyShotScale;
            heavy.projectileColor = Palette.AffixHeavy;
            heavy.recoil = 0f;
            heavy.fireSfx = SfxId.HeavyFire;
            EditorUtility.SetDirty(heavy);
            c.HeavyShot = heavy;

            // Σ's signature shot (milestone 10): a spinning + glyph in its phase colour (tinted per shot), with the old pellet's
            // hitbox so the fight is as hard as before.
            var plus = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_SigmaShot.asset");
            plus.projectilePrefab = c.Projectile;
            plus.projectileSprite = Sprite("glyph_sym_plus");
            plus.damage = SigmaRules.ShotDamage;
            plus.projectileSpeed = SigmaRules.StarShotSpeed;
            plus.fireInterval = 1f;
            plus.lifetime = SigmaRules.ShotLifetime;
            plus.projectilesPerShot = 1;
            plus.projectileScale = 1f;
            plus.projectileColor = Palette.Sigma;
            plus.hitRadius = SigmaRules.SignatureHitRadius;
            plus.spin = SigmaRules.SignatureSpin;
            plus.recoil = 0f;
            plus.fireSfx = SfxId.SigmaShot;
            EditorUtility.SetDirty(plus);
            c.SigmaShot = plus;

            // CAPS LOCK A: gold, five bolts, harder and faster.
            var caps = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_ACaps.asset");
            caps.projectilePrefab = c.Projectile;
            // Milestone 11: CAPS LOCK is 7 s (was 15) but a denser, harder storm (was 3 damage every 0.14 s).
            caps.damage = ShiftRules.CapsBoltDamage;
            caps.clearsShots = true;
            caps.projectileSpeed = 21f;
            caps.fireInterval = ShiftRules.CapsInterval;
            caps.lifetime = 1.4f;
            caps.projectilesPerShot = 5;
            caps.projectileScale = 1.8f;
            caps.projectileColor = Palette.Accent;
            caps.spreadDegrees = 26f;
            caps.recoil = 0.22f;
            caps.fireSfx = SfxId.Shoot;
            EditorUtility.SetDirty(caps);
            c.CapsWeapon = caps;

            // The O's sparks (launch ring, wall-bounce spray): small, quick, short-lived lime shots.
            var spark = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_oSpark.asset");
            spark.projectilePrefab = c.Projectile;
            spark.damage = 2;
            spark.projectileSpeed = 15f;
            spark.fireInterval = 0.2f;
            spark.lifetime = 0.55f;
            spark.projectilesPerShot = 1;
            spark.projectileScale = 0.55f;
            spark.projectileColor = Palette.Spark;
            spark.recoil = 0f;
            spark.fireSfx = SfxId.Burst;
            EditorUtility.SetDirty(spark);
            c.Spark = spark;

            // The $'s cents: the ¢ glyph itself, flying at you.
            var cent = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_Cent.asset");
            cent.projectilePrefab = c.Projectile;
            // Milestone 26 (E1): a bigger ¢ with a dark outline and a soft halo, so a cent reads as a cent (Tools/gen_glyphs.py).
            cent.projectileSprite = Sprite("glyph_coin_cent");
            cent.damage = PlayerHp.Cent;
            cent.projectileSpeed = 9.5f;
            cent.fireInterval = 1f;
            cent.lifetime = 2f;
            cent.projectilesPerShot = 1;
            cent.projectileScale = CentScale;
            // The hitbox stays about what it was (a 0.1 collider at the old x0.36), 15% wider at most.
            cent.hitRadius = 0.1f * 0.36f * 1.15f / CentScale;
            cent.projectileColor = new Color(1f, 0.96f, 0.65f); // lighter than the HUD money
            cent.recoil = 0f;
            cent.fireSfx = SfxId.Burst;
            EditorUtility.SetDirty(cent);
            c.Cent = cent;
        }

        private static LetterCharacter BuildCharacterO()
        {
            var lower = LoadOrCreate<LetterForm>($"{DataDir}/Form_LowerO.asset");
            lower.displayName = "o";
            lower.sprite = Sprite("glyph_lower_o");
            lower.color = Palette.PlayerO;
            lower.moveSpeed = 7.7f;
            lower.colliderRadius = 0.34f;
            lower.muzzleOffset = 0.36f;
            lower.weapon = null;
            lower.acceleration = 21f;
            lower.ramDamage = 7; // milestone 18: was 5 (the O cleared every wave about half as fast as the A, and Σ four times slower); 8 before its own cards
            lower.dashSpeed = 14f;
            lower.chargeMin = 0.35f;      // small o has to load up before it can go
            lower.chargeMax = 1.2f;
            lower.launchPowerBonus = 0.8f;
            lower.launchSeconds = 0.5f;
            lower.passThrough = false;    // shield hits, o bounces off
            lower.bounciness = 0.85f;
            EditorUtility.SetDirty(lower);

            var upper = LoadOrCreate<LetterForm>($"{DataDir}/Form_UpperO.asset");
            upper.displayName = "O";
            upper.sprite = Sprite("glyph_upper_o");
            upper.color = Palette.PlayerOUpper;
            upper.moveSpeed = 10.2f;
            upper.colliderRadius = 0.46f;
            upper.muzzleOffset = 0.48f;
            upper.weapon = null;
            upper.acceleration = 28f;
            upper.ramDamage = 12; // milestone 11: the SHIFTed O hits harder (its SHIFT is briefer), was 8; milestone 18: was 10
            upper.dashSpeed = 17f;
            upper.chargeMin = 0f;         // big O launches instantly; holding still adds power
            upper.chargeMax = 0.8f;
            upper.launchPowerBonus = 0.7f;
            upper.launchSeconds = 0.6f;
            upper.passThrough = true;     // smashes straight through
            upper.capsColor = Palette.Accent;
            upper.bounciness = 0.9f;
            EditorUtility.SetDirty(upper);

            var ch = LoadOrCreate<LetterCharacter>($"{DataDir}/Character_O.asset");
            ch.letter = 'o';
            ch.displayName = "O";
            ch.blurb = "roll, charge, ram"; // milestone 24: a few words (wave 1's lesson shows the rest)
            ch.moveset = MovesetKind.Roller;
            ch.shiftRipple = true;
            ch.rippleDamage = ShiftRules.RippleDamageO;
            ch.capsRippleDamage = ShiftRules.CapsRippleDamageO;
            ch.shiftPerPickup = ShiftRules.KeyMeter;
            ch.shiftSeconds = ShiftRules.FullShiftSeconds;
            ch.capsLockSeconds = ShiftRules.CapsSeconds;
            ch.lowerForm = lower;
            ch.upperForm = upper;
            ch.maxHealth = PlayerHp.Base;
            ch.hurtInvulnerability = 0.9f;
            EditorUtility.SetDirty(ch);
            return ch;
        }

        /// <summary>
        /// Milestone 22: the T (docs/LETTER_T.md). It never shoots: its turrets fire its forms' weapons, small quick t pellets,
        /// the heavy T's double bolt, and the golden storm in CAPS LOCK ("All Tabs"). Glyphs t / T and its turrets come from
        /// Tools/gen_glyphs.py (Chakra Petch).
        /// </summary>
        private static LetterCharacter BuildCharacterT(Content c)
        {
            var pellet = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_tPellet.asset");
            pellet.projectilePrefab = c.Projectile;
            pellet.damage = 1;
            pellet.projectileSpeed = 18f;
            pellet.fireInterval = 0.22f;
            pellet.lifetime = 0.75f;
            pellet.projectilesPerShot = 1;
            pellet.projectileScale = 0.6f;
            pellet.projectileColor = Palette.Bolt;
            pellet.spreadDegrees = 0f;
            pellet.recoil = 0f;
            pellet.fireSfx = SfxId.Shoot;
            EditorUtility.SetDirty(pellet);

            var heavy = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_THeavy.asset");
            heavy.projectilePrefab = c.Projectile;
            heavy.damage = 3;
            heavy.clearsShots = true;
            heavy.projectileSpeed = 17f;
            heavy.fireInterval = 0.3f;
            heavy.lifetime = 0.85f;
            heavy.projectilesPerShot = 2;
            heavy.projectileScale = 1.3f;
            heavy.projectileColor = Palette.BoltBig;
            heavy.spreadDegrees = 10f;
            heavy.recoil = 0f;
            heavy.fireSfx = SfxId.Shoot;
            EditorUtility.SetDirty(heavy);

            var storm = LoadOrCreate<WeaponDefinition>($"{DataDir}/Weapon_TStorm.asset");
            storm.projectilePrefab = c.Projectile;
            storm.damage = 4;
            storm.clearsShots = true;
            storm.projectileSpeed = 20f;
            storm.fireInterval = 0.2f;
            storm.lifetime = 0.8f;
            storm.projectilesPerShot = 3;
            storm.projectileScale = 1.5f;
            storm.projectileColor = Palette.Accent;
            storm.spreadDegrees = 18f;
            storm.recoil = 0f;
            storm.fireSfx = SfxId.Shoot;
            EditorUtility.SetDirty(storm);

            var lower = LoadOrCreate<LetterForm>($"{DataDir}/Form_LowerT.asset");
            lower.displayName = "t";
            lower.sprite = Sprite("glyph_lower_t");
            lower.color = Palette.PlayerT;
            lower.moveSpeed = 6.2f;
            lower.colliderRadius = 0.32f;
            lower.muzzleOffset = 0.42f;
            lower.weapon = pellet;
            lower.capsWeapon = null;
            lower.turretSprite = Sprite("glyph_turret_lower_t");
            lower.turretScale = 0.68f;
            EditorUtility.SetDirty(lower);

            var upper = LoadOrCreate<LetterForm>($"{DataDir}/Form_UpperT.asset");
            upper.displayName = "T";
            upper.sprite = Sprite("glyph_upper_t");
            upper.color = Palette.PlayerTUpper;
            upper.moveSpeed = 6.2f;
            upper.colliderRadius = 0.42f;
            upper.muzzleOffset = 0.48f;
            upper.weapon = heavy;
            upper.capsWeapon = storm;
            upper.capsColor = Palette.Accent;
            upper.turretSprite = Sprite("glyph_turret_upper_t");
            upper.turretScale = 0.85f;
            EditorUtility.SetDirty(upper);

            var ch = LoadOrCreate<LetterCharacter>($"{DataDir}/Character_T.asset");
            ch.letter = 't';
            ch.displayName = "T";
            ch.blurb = "run, drop turrets, aim";
            ch.moveset = MovesetKind.Turret;
            ch.shiftRipple = false;
            ch.rippleDamage = ShiftRules.RippleDamageA;
            ch.capsRippleDamage = ShiftRules.CapsRippleDamageA;
            ch.shiftPerPickup = ShiftRules.KeyMeter;
            ch.shiftSeconds = ShiftRules.FullShiftSeconds;
            ch.capsLockSeconds = ShiftRules.CapsSeconds;
            ch.lowerForm = lower;
            ch.upperForm = upper;
            ch.maxHealth = PlayerHp.Base;
            ch.hurtInvulnerability = 0.9f;
            EditorUtility.SetDirty(ch);
            return ch;
        }

        private static CharacterRoster BuildRoster(Content c)
        {
            var roster = LoadOrCreate<CharacterRoster>($"{DataDir}/CharacterRoster.asset");
            roster.entries = new[]
            {
                new CharacterRoster.Entry { character = c.CharacterA },
                new CharacterRoster.Entry { character = c.CharacterO },
                new CharacterRoster.Entry { character = c.CharacterT },
                new CharacterRoster.Entry { lockedHint = "soon" },
            };
            EditorUtility.SetDirty(roster);
            return roster;
        }

        private static LetterCharacter BuildCharacterA(Content c)
        {
            // Glyph sizes at 160 PPU: "a" is ~0.71 units tall, "A" ~0.95. Radii/muzzles follow the glyphs.
            var lower = LoadOrCreate<LetterForm>($"{DataDir}/Form_LowerA.asset");
            lower.displayName = "a";
            lower.sprite = Sprite("glyph_lower_a");
            lower.color = Palette.Player;
            lower.moveSpeed = 5.6f;
            lower.colliderRadius = 0.33f;
            lower.muzzleOffset = 0.36f;
            lower.weapon = c.Pellet;
            EditorUtility.SetDirty(lower);

            var upper = LoadOrCreate<LetterForm>($"{DataDir}/Form_UpperA.asset");
            upper.displayName = "A";
            upper.sprite = Sprite("glyph_upper_a");
            upper.color = Palette.PlayerUpper;
            upper.moveSpeed = 5.6f;
            upper.colliderRadius = 0.42f;
            upper.muzzleOffset = 0.48f;
            upper.weapon = c.Weapon;
            upper.capsWeapon = c.CapsWeapon;
            upper.capsColor = Palette.Accent;
            EditorUtility.SetDirty(upper);

            var ch = LoadOrCreate<LetterCharacter>($"{DataDir}/Character_A.asset");
            ch.letter = 'a';
            ch.displayName = "A";
            ch.blurb = "aim and shoot";
            ch.moveset = MovesetKind.Shooter;
            ch.shiftRipple = false;
            ch.rippleDamage = ShiftRules.RippleDamageA;
            ch.capsRippleDamage = ShiftRules.CapsRippleDamageA;
            ch.shiftPerPickup = ShiftRules.KeyMeter;
            ch.shiftSeconds = ShiftRules.FullShiftSeconds;
            ch.capsLockSeconds = ShiftRules.CapsSeconds;
            ch.lowerForm = lower;
            ch.upperForm = upper;
            ch.maxHealth = PlayerHp.Base;
            ch.hurtInvulnerability = 0.9f;
            EditorUtility.SetDirty(ch);
            return ch;
        }

        // ---------- Prefabs ----------

        private static Projectile BuildProjectilePrefab(Content c)
        {
            var go = new GameObject("Projectile");
            go.transform.localScale = new Vector3(0.8f, 1.5f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite("shape_bolt");
            sr.color = Palette.Bolt;
            sr.sortingOrder = 6;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.1f;

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(go.transform, false);
            var trail = trailGo.AddComponent<TrailRenderer>();
            trail.sharedMaterial = c.TrailMaterial;
            trail.time = 0.07f;
            trail.startWidth = 0.16f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.startColor = Palette.Bolt;
            trail.endColor = new Color(Palette.Bolt.r, Palette.Bolt.g, Palette.Bolt.b, 0f);
            trail.sortingOrder = 5;

            go.AddComponent<Projectile>();
            return SavePrefab(go, $"{PrefabDir}/Projectile.prefab").GetComponent<Projectile>();
        }

        private static GameObject BuildEnemyPrefab(Content c)
        {
            var go = new GameObject("Enemy");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.42f;
            var dmg = go.AddComponent<Damageable>();
            SetEnum(dmg, "team", (int)Team.Enemy);
            var weapon = go.AddComponent<Weapon>();
            SetEnum(weapon, "team", (int)Team.Enemy);

            var bar = new GameObject("HpBar");
            bar.transform.SetParent(go.transform, false);
            bar.transform.localPosition = new Vector3(0f, -0.66f, 0f);
            bar.transform.localScale = new Vector3(0.8f, 0.07f, 1f);
            var barSr = bar.AddComponent<SpriteRenderer>();
            barSr.sprite = Sprite("shape_pixel");
            barSr.sortingOrder = 1;
            barSr.enabled = false;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = c.Digits.GetDigit(1);
            sr.sortingOrder = 0;
            var punch = visual.AddComponent<ScalePunch>();

            go.AddComponent<StatusEffects>();
            // Affixes (milestone 6): the superscript markers (AffixRules.All order), the hex shield's sides, eggs/backings.
            var affixes = go.AddComponent<EnemyAffixes>();
            var aso = new SerializedObject(affixes);
            string[] markerNames = { "frost", "armor", "swift", "volatile", "regen", "shield", "vamp", "brood", "heavy" };
            var mp = Prop(aso, "markers");
            mp.arraySize = markerNames.Length;
            for (int i = 0; i < markerNames.Length; i++) mp.GetArrayElementAtIndex(i).objectReferenceValue = Sprite($"shape_affix_{markerNames[i]}");
            Prop(aso, "pixelSprite").objectReferenceValue = Sprite("shape_pixel");
            Prop(aso, "dotSprite").objectReferenceValue = Sprite("shape_dot");
            Prop(aso, "ringSprite").objectReferenceValue = Sprite("shape_affix_ring");
            aso.ApplyModifiedPropertiesWithoutUndo();
            var enemy = go.AddComponent<EnemyController>();
            SetRef(enemy, "glyphs", c.Digits);
            SetRef(enemy, "glyph", sr);
            SetRef(enemy, "punch", punch);
            SetRef(enemy, "hpBar", barSr);
            SetRef(enemy, "pellet", c.EnemyPellet);
            SetRef(enemy, "heavyShot", c.HeavyShot);
            SetRef(enemy, "sigmaShot", c.SigmaShot);
            SetRef(enemy, "cent", c.Cent);
            SetRef(enemy, "lineMaterial", c.TrailMaterial);
            SetRef(enemy, "ringSprite", Sprite("shape_ring"));
            SetRef(enemy, "swirlSprite", Sprite("shape_swirl"));
            SetRef(enemy, "dotSprite", Sprite("shape_dot"));
            return SavePrefab(go, $"{PrefabDir}/Enemy.prefab");
        }

        private static GameObject BuildPowerUpPrefab()
        {
            var go = new GameObject("PowerUp_Shift");
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.55f;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite("shape_shift");
            sr.color = Palette.PowerUp;
            sr.sortingOrder = 3;
            var pu = go.AddComponent<PowerUp>();
            SetRef(pu, "visual", visual.transform);
            return SavePrefab(go, $"{PrefabDir}/PowerUp_Shift.prefab");
        }

        private static GameObject BuildPlayerPrefab(Content c)
        {
            var go = new GameObject("Player");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.mass = 4f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = c.CharacterA.lowerForm.colliderRadius;
            var dmg = go.AddComponent<Damageable>();
            SetEnum(dmg, "team", (int)Team.Player);
            var weapon = go.AddComponent<Weapon>();
            SetEnum(weapon, "team", (int)Team.Player);
            go.AddComponent<PlayerInputReader>();

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = c.CharacterA.lowerForm.sprite;
            sr.color = c.CharacterA.lowerForm.color;
            sr.sortingOrder = 10;
            var punch = visual.AddComponent<ScalePunch>();

            var pc = go.AddComponent<PlayerController>();
            SetRef(pc, "character", c.CharacterA);
            SetRef(pc, "glyph", sr);
            SetRef(pc, "bodyCollider", col);
            SetRef(pc, "punch", punch);
            SetRef(pc, "rippleSprite", Sprite("shape_ring"));
            SetRef(pc, "arrowSprite", Sprite("shape_arrow"));
            SetRef(pc, "arcSprite", Sprite("shape_arc"));
            SetRef(pc, "trailMaterial", c.TrailMaterial);
            SetRef(pc, "daggerSprite", Sprite("glyph_sym_dagger"));
            SetRef(pc, "sparkWeapon", c.Spark);
            SetRef(pc, "comboGemSprite", Sprite("shape_diamond"));
            SetRef(pc, "swirlSprite", Sprite("shape_swirl"));
            SetRef(pc, "pixelSprite", Sprite("shape_pixel"));
            return SavePrefab(go, $"{PrefabDir}/Player.prefab");
        }

        // ---------- Scene ----------

        private static void BuildArenaScene(Content c)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Opening a scene in Single mode unloads unreferenced assets, which turns the objects held in `c`
            // into destroyed ("fake null") references. Assigning those silently leaves fields empty, so reload all.
            c = ReloadFromDisk();

            // Camera + Cinemachine brain
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Background;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();

            // Arena: floor grid, walls, camera bounds
            var arena = new GameObject("Arena");
            var floor = new GameObject("Floor");
            floor.transform.SetParent(arena.transform, false);
            var floorSr = floor.AddComponent<SpriteRenderer>();
            floorSr.sprite = Sprite("shape_grid");
            floorSr.drawMode = SpriteDrawMode.Tiled;
            floorSr.size = ArenaSize;
            floorSr.color = Palette.Grid;
            floorSr.sortingOrder = -10;

            float hw = ArenaSize.x / 2f, hh = ArenaSize.y / 2f;
            MakeWall(arena.transform, "Wall_Top", new Vector2(0f, hh + 0.5f), new Vector2(ArenaSize.x + 2f, 1f));
            MakeWall(arena.transform, "Wall_Bottom", new Vector2(0f, -hh - 0.5f), new Vector2(ArenaSize.x + 2f, 1f));
            MakeWall(arena.transform, "Wall_Left", new Vector2(-hw - 0.5f, 0f), new Vector2(1f, ArenaSize.y));
            MakeWall(arena.transform, "Wall_Right", new Vector2(hw + 0.5f, 0f), new Vector2(1f, ArenaSize.y));

            var bounds = new GameObject("CameraBounds");
            bounds.transform.SetParent(arena.transform, false);
            var poly = bounds.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            float bx = hw + 1.5f, by = hh + 1.5f;
            poly.points = new[] { new Vector2(-bx, -by), new Vector2(bx, -by), new Vector2(bx, by), new Vector2(-bx, by) };

            // Player
            var player = (GameObject)PrefabUtility.InstantiatePrefab(c.PlayerPrefab, scene);
            player.transform.position = Vector3.zero;
            SetRef(player.GetComponent<PlayerInputReader>(), "aimCamera", cam);

            // Follow camera
            var vcamGo = new GameObject("FollowCam");
            vcamGo.transform.position = new Vector3(0f, 0f, -10f);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Follow = player.transform;
            LensSettings lens = LensSettings.Default;
            lens.OrthographicSize = 7f;
            lens.NearClipPlane = 0.1f;
            lens.FarClipPlane = 50f;
            vcam.Lens = lens;
            var composer = vcamGo.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            composer.Damping = new Vector3(0.35f, 0.35f, 0f);
            var confiner = vcamGo.AddComponent<CinemachineConfiner2D>();
            confiner.BoundingShape2D = poly;
            vcamGo.AddComponent<CinemachineImpulseListener>();

            // Systems
            var spawnerGo = new GameObject("EnemySpawner");
            var spawner = spawnerGo.AddComponent<EnemySpawner>();
            SetRef(spawner, "enemyPrefab", c.EnemyPrefab.GetComponent<EnemyController>());
            SetVector2(spawner, "arenaSize", ArenaSize);

            var powerGo = new GameObject("PowerUps");
            var powerUps = powerGo.AddComponent<PowerUpSpawner>();
            SetRef(powerUps, "prefab", c.PowerUpPrefab.GetComponent<PowerUp>());
            SetRef(powerUps, "arena", spawner);

            var feelGo = new GameObject("Feel");
            var impulse = feelGo.AddComponent<CinemachineImpulseSource>();
            impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            impulse.ImpulseDefinition.ImpulseDuration = 0.15f;
            var feel = feelGo.AddComponent<FeelService>();
            SetRef(feel, "impulse", impulse);
            SetRef(feel, "debrisSprite", Sprite("shape_dot"));
            SetRef(feel, "ringSprite", Sprite("shape_ring"));
            SetRef(feel, "glowSprite", Sprite("shape_glow"));
            SetRef(feel, "popFont", c.Font);
            SetRef(feel, "lineMaterial", c.TrailMaterial);

            var audioGo = new GameObject("Audio");
            SetRef(audioGo.AddComponent<AudioService>(), "library", c.Audio);

            var loopGo = new GameObject("GameLoop");
            var loop = loopGo.AddComponent<GameLoop>();
            SetRef(loop, "player", player.GetComponent<PlayerController>());
            SetRef(loop, "spawner", spawner);
            SetRef(loop, "powerUps", powerUps);
            var wavesGo = new GameObject("Waves");
            var waves = wavesGo.AddComponent<WaveDirector>();
            SetRef(waves, "spawner", spawner);
            SetRef(loop, "waves", waves);
            SetRef(loop, "roster", c.Roster);

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = c.Volume;

            // The bomb's glow (the HUD pulses its weight).
            var flashVolGo = new GameObject("Flash Volume");
            var flashVol = flashVolGo.AddComponent<Volume>();
            flashVol.isGlobal = true;
            flashVol.priority = 2f;
            flashVol.weight = 0f;
            flashVol.sharedProfile = c.FlashVolume;

            // Faint drifting type behind the court.
            var backdropGo = new GameObject("GlyphBackdrop");
            var backdrop = backdropGo.AddComponent<GlyphBackdrop>();
            SetRef(backdrop, "viewCamera", cam);
            var bso = new SerializedObject(backdrop);
            // Letters only: background digits/symbols could be mistaken for enemies.
            var glyphList = new[] { Sprite("glyph_lower_a"), Sprite("glyph_upper_a"), Sprite("glyph_lower_o"), Sprite("glyph_upper_o"), Sprite("glyph_sym_question") };
            var gp = Prop(bso, "glyphs");
            gp.arraySize = glyphList.Length;
            for (int i = 0; i < glyphList.Length; i++) gp.GetArrayElementAtIndex(i).objectReferenceValue = glyphList[i];
            var tp = Prop(bso, "tints");
            Color[] tints = { Palette.Grid, Palette.Wall };
            tp.arraySize = tints.Length;
            for (int i = 0; i < tints.Length; i++) tp.GetArrayElementAtIndex(i).colorValue = tints[i];
            bso.ApplyModifiedPropertiesWithoutUndo();

            var debugGo = new GameObject("DebugTools");
            var debug = debugGo.AddComponent<DebugTools>();
            SetRef(debug, "loop", loop);

            TMP_Text help = BuildHud(loop, c, cam, flashVol);
            SetRef(debug, "helpText", help);
            BuildCrtGlass(c);

            EditorSceneManager.SaveScene(scene, ArenaScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ArenaScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ArenaScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Content ReloadFromDisk()
        {
            T L<T>(string path) where T : Object =>
                AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
            return new Content
            {
                Projectile = L<GameObject>($"{PrefabDir}/Projectile.prefab").GetComponent<Projectile>(),
                Weapon = L<WeaponDefinition>($"{DataDir}/Weapon_ABolt.asset"),
                Pellet = L<WeaponDefinition>($"{DataDir}/Weapon_aPellet.asset"),
                EnemyPellet = L<WeaponDefinition>($"{DataDir}/Weapon_EnemyPellet.asset"),
                CapsWeapon = L<WeaponDefinition>($"{DataDir}/Weapon_ACaps.asset"),
                Cent = L<WeaponDefinition>($"{DataDir}/Weapon_Cent.asset"),
                Roster = L<CharacterRoster>($"{DataDir}/CharacterRoster.asset"),
                PowerUpPrefab = L<GameObject>($"{PrefabDir}/PowerUp_Shift.prefab"),
                CharacterA = L<LetterCharacter>($"{DataDir}/Character_A.asset"),
                Digits = L<GlyphSet>($"{DataDir}/GlyphSet_Digits.asset"),
                Audio = L<AudioLibrary>($"{DataDir}/AudioLibrary.asset"),
                Font = L<TMP_FontAsset>(FontAssetPath),
                CardArt = L<CardArt>(CardArtAssetPath),
                Volume = L<VolumeProfile>(VolumeProfilePath),
                FlashVolume = L<VolumeProfile>(FlashProfilePath),
                Spark = L<WeaponDefinition>($"{DataDir}/Weapon_oSpark.asset"),
                TrailMaterial = L<Material>(TrailMaterialPath),
                CrtScreenMaterial = L<Material>(CrtMaterialPath),
                CrtGlassMaterial = L<Material>(CrtGlassMaterialPath),
                CrtBezelMaterial = L<Material>(CrtBezelMaterialPath),
                PlayerPrefab = L<GameObject>($"{PrefabDir}/Player.prefab"),
                EnemyPrefab = L<GameObject>($"{PrefabDir}/Enemy.prefab"),
            };
        }

        private static void MakeWall(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite("shape_pixel");
            sr.color = Palette.Wall;
            sr.sortingOrder = -5;
            go.AddComponent<BoxCollider2D>();
        }

        private static TMP_Text BuildHud(GameLoop loop, Content c, Camera cam, Volume flashVolume)
        {
            TMP_FontAsset font = c.Font;
            var canvasGo = new GameObject("HUD", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var scrimGo = new GameObject("Scrim", typeof(RectTransform));
            scrimGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)scrimGo.transform);
            var scrim = scrimGo.AddComponent<Image>();
            scrim.color = new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0f);
            scrim.raycastTarget = false;

            var run = new GameObject("Run", typeof(RectTransform));
            run.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)run.transform);
            var runGroup = run.AddComponent<CanvasGroup>();
            runGroup.interactable = false;
            runGroup.blocksRaycasts = false;

            // Milestone 13: the vitals (HP bar, $, shields, bombs) in their own group, so they stay up over the between-waves
            // screens while the rest of the run HUD steps aside.
            var vitals = new GameObject("Vitals", typeof(RectTransform));
            vitals.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)vitals.transform);
            var vitalsGroup = vitals.AddComponent<CanvasGroup>();
            vitalsGroup.interactable = false;
            vitalsGroup.blocksRaycasts = false;

            var health = Text(vitals.transform, "Health", font, new Vector2(0f, 1f), new Vector2(40f, -28f), new Vector2(700f, 64f), 46, TextAlignmentOptions.TopLeft, Palette.Text);
            var enemies = Text(run.transform, "Enemies", font, new Vector2(1f, 1f), new Vector2(-40f, -28f), new Vector2(800f, 64f), 40, TextAlignmentOptions.TopRight, Palette.Text);
            var timer = Text(run.transform, "Timer", font, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(400f, 64f), 40, TextAlignmentOptions.Top, Palette.Text);

            // Bomb / shield-break flash: over the live HUD, under titles and menus.
            var flashGo = new GameObject("Flash", typeof(RectTransform));
            flashGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)flashGo.transform);
            var flash = flashGo.AddComponent<Image>();
            flash.color = new Color(1f, 1f, 1f, 0f);
            flash.raycastTarget = false;
            var title = Text(canvasGo.transform, "Title", font, new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(1800f, 220f), 160, TextAlignmentOptions.Center, Palette.Accent);
            title.characterSpacing = 14f;
            var subtitle = Text(canvasGo.transform, "Subtitle", font, new Vector2(0.5f, 0.42f), Vector2.zero, new Vector2(1800f, 90f), 40, TextAlignmentOptions.Center, Palette.Text);
            subtitle.characterSpacing = 6f;
            var hint = Text(canvasGo.transform, "Hint", font, new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(1880f, 60f), 28, TextAlignmentOptions.Bottom, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.7f));

            var money = Text(vitals.transform, "Money", font, new Vector2(0f, 1f), new Vector2(40f, -86f), new Vector2(500f, 56f), 40, TextAlignmentOptions.TopLeft, Palette.Coin);
            var moneyGain = Text(vitals.transform, "MoneyGain", font, new Vector2(0f, 1f), new Vector2(250f, -92f), new Vector2(500f, 50f), 30, TextAlignmentOptions.TopLeft, Palette.Coin);
            var wave = Text(run.transform, "Wave", font, new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(600f, 50f), 32, TextAlignmentOptions.Top, Palette.Text);
            var gear = Text(vitals.transform, "Gear", font, new Vector2(0f, 1f), new Vector2(40f, -138f), new Vector2(800f, 46f), 30, TextAlignmentOptions.TopLeft, Palette.Text);
            gear.characterSpacing = 2f;
            // Bombs on the row under the shields (milestone 13), only once they're unlocked.
            var bombs = Text(vitals.transform, "Bombs", font, new Vector2(0f, 1f), new Vector2(40f, -172f), new Vector2(800f, 46f), 30, TextAlignmentOptions.TopLeft, Palette.Text);
            bombs.characterSpacing = 2f;

            // SHIFT meter (bottom centre): label, track, fill (scaled in x by the Hud).
            var upper = Text(run.transform, "ShiftLabel", font, new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(1000f, 50f), 30, TextAlignmentOptions.Bottom, Palette.PowerUp);
            var track = new GameObject("ShiftTrack", typeof(RectTransform));
            track.transform.SetParent(run.transform, false);
            var trackRt = (RectTransform)track.transform;
            trackRt.anchorMin = trackRt.anchorMax = trackRt.pivot = new Vector2(0.5f, 0f);
            trackRt.anchoredPosition = new Vector2(0f, 46f);
            trackRt.sizeDelta = new Vector2(560f, 20f);
            var trackImg = track.AddComponent<Image>();
            trackImg.color = new Color(Palette.Grid.r, Palette.Grid.g, Palette.Grid.b, 0.8f);
            trackImg.raycastTarget = false;
            var fillGo = new GameObject("ShiftFill", typeof(RectTransform));
            fillGo.transform.SetParent(track.transform, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
            fillRt.localScale = new Vector3(0f, 1f, 1f);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = Palette.PowerUp;
            fillImg.raycastTarget = false;

            // The boss's bar, intro banner and win line (built at runtime by the view).
            var bossGo = new GameObject("BossHud", typeof(RectTransform));
            bossGo.transform.SetParent(run.transform, false);
            Stretch((RectTransform)bossGo.transform);
            var bossHud = bossGo.AddComponent<BossHud>();
            SetRef(bossHud, "loop", loop);
            SetRef(bossHud, "font", font);
            SetRef(bossHud, "sigmaSprite", Sprite("glyph_sym_sigma"));
            SetRef(bossHud, "pipSprite", Sprite("shape_diamond"));

            // Milestone 20: the SHIFT push (bar pulse, keycaps, callouts) and the dash-ready cue (built at runtime by the views).
            // Milestone 24: the "COMBO IN REACH" box is gone (the draft card that completes a combo keeps its mark).
            var cuesGo = new GameObject("Cues", typeof(RectTransform));
            cuesGo.transform.SetParent(run.transform, false);
            Stretch((RectTransform)cuesGo.transform);
            var shiftPrompt = cuesGo.AddComponent<ShiftPrompt>();
            SetRef(shiftPrompt, "loop", loop);
            SetRef(shiftPrompt, "font", font);
            SetRef(shiftPrompt, "worldCamera", cam);
            SetRef(shiftPrompt, "track", trackRt);
            SetRef(shiftPrompt, "arrowSprite", Sprite("shape_shift"));
            SetRef(shiftPrompt, "glowSprite", Sprite("shape_glow"));
            var dashCue = cuesGo.AddComponent<DashCue>();
            SetRef(dashCue, "loop", loop);
            SetRef(dashCue, "font", font);
            SetRef(dashCue, "worldCamera", cam);
            SetRef(dashCue, "ringSprite", Sprite("shape_ring"));

            // Off-screen enemy arrows
            var arrows = new GameObject("Indicators", typeof(RectTransform));
            arrows.transform.SetParent(run.transform, false);
            Stretch((RectTransform)arrows.transform);
            var ind = arrows.AddComponent<OffscreenIndicators>();
            SetRef(ind, "loop", loop);
            SetRef(ind, "worldCamera", cam);
            SetRef(ind, "container", (RectTransform)arrows.transform);
            SetRef(ind, "arrowSprite", Sprite("shape_arrow"));

            // Character select
            var select = new GameObject("CharacterSelect", typeof(RectTransform));
            select.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)select.transform);
            var selectGroup = select.AddComponent<CanvasGroup>();
            selectGroup.alpha = 0f;
            selectGroup.interactable = false;
            selectGroup.blocksRaycasts = false;
            var row = new GameObject("Cards", typeof(RectTransform));
            row.transform.SetParent(select.transform, false);
            var rowRt = (RectTransform)row.transform;
            rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = new Vector2(0.5f, 0.36f);
            rowRt.sizeDelta = Vector2.zero;
            var blurb = Text(select.transform, "Blurb", font, new Vector2(0.5f, 0.14f), Vector2.zero, new Vector2(1500f, 110f), 30, TextAlignmentOptions.Center, Palette.Text);
            blurb.textWrappingMode = TextWrappingModes.Normal;
            var view = select.AddComponent<CharacterSelectView>();
            SetRef(view, "loop", loop);
            SetRef(view, "group", selectGroup);
            SetRef(view, "cardRow", rowRt);
            SetRef(view, "font", font);
            SetRef(view, "blurb", blurb);

            var hud = canvasGo.AddComponent<Hud>();
            SetRef(hud, "loop", loop);
            SetRef(hud, "health", health);
            SetRef(hud, "enemies", enemies);
            SetRef(hud, "timer", timer);
            SetRef(hud, "title", title);
            SetRef(hud, "subtitle", subtitle);
            SetRef(hud, "hint", hint);
            SetRef(hud, "runGroup", runGroup);
            SetRef(hud, "scrim", scrim);
            SetRef(hud, "money", money);
            SetRef(hud, "moneyGain", moneyGain);
            SetRef(hud, "upperTimer", upper);
            SetRef(hud, "shiftFill", fillRt);
            SetRef(hud, "shiftFillImage", fillImg);
            SetRef(hud, "wave", wave);
            SetRef(hud, "gear", gear);
            SetRef(hud, "bombs", bombs);
            SetRef(hud, "vitalsGroup", vitalsGroup);
            SetRef(hud, "flash", flash);
            SetRef(hud, "flashVolume", flashVolume);
            SetRef(hud, "bannerMaterial", BuildBannerMaterial(font));

            // Menus: title, pause, options (ShellController wires them to the run).
            MenuList MakeMenu(string menuName)
            {
                var m = new GameObject(menuName, typeof(RectTransform));
                m.transform.SetParent(canvasGo.transform, false);
                var mrt = (RectTransform)m.transform;
                mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, 0.5f);
                mrt.pivot = new Vector2(0.5f, 1f);           // items hang down from just under the title
                mrt.anchoredPosition = new Vector2(0f, -70f); // leaves the live arena's letter visible between title and menu
                mrt.sizeDelta = new Vector2(900f, 300f);
                var list = m.AddComponent<MenuList>();
                SetRef(list, "font", font);
                return list;
            }
            var titleMenu = MakeMenu("TitleMenu");
            var pauseMenu = MakeMenu("PauseMenu");
            var optionsMenu = MakeMenu("OptionsMenu");
            var shell = canvasGo.AddComponent<ShellController>();
            SetRef(shell, "loop", loop);
            SetRef(shell, "titleMenu", titleMenu);
            SetRef(shell, "pauseMenu", pauseMenu);
            SetRef(shell, "optionsMenu", optionsMenu);

            // The run's build beside the pause menu (owned upgrades, key stats; BuildView builds it at runtime).
            var buildGo = new GameObject("BuildPanel", typeof(RectTransform));
            buildGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)buildGo.transform);
            var buildView = buildGo.AddComponent<BuildView>();
            SetRef(buildView, "loop", loop);
            SetRef(buildView, "font", font);
            SetRef(buildView, "cardArt", c.CardArt); // milestone 24: the hovered power-up's card box

            BetweenWavesScreen[] between = BuildBetweenWaves(canvasGo.transform, loop, c);
            CodexView codex = BuildCodex(canvasGo.transform, loop, font);
            SetRef(shell, "codex", codex);
            foreach (BetweenWavesScreen screen in between) SetRef(screen, "codex", codex);

            // Milestone 12: the power-up sandbox's panels (TEST MODE's LAB) and the results screen, both built at runtime by
            // their views. The results screen is opaque and sits over everything but the fader (the bench runs behind it).
            var labGo = new GameObject("Lab", typeof(RectTransform));
            labGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)labGo.transform);
            var lab = labGo.AddComponent<LabView>();
            SetRef(lab, "loop", loop);
            SetRef(lab, "font", font);
            var resultsGo = new GameObject("Results", typeof(RectTransform));
            resultsGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)resultsGo.transform);
            var results = resultsGo.AddComponent<ResultsView>();
            SetRef(results, "loop", loop);
            SetRef(results, "font", font);
            SetRef(results, "sigmaSprite", Sprite("glyph_sym_sigma"));
            SetRef(results, "cardArt", c.CardArt);

            // Test-mode help (DebugTools fills it in).
            var help = Text(canvasGo.transform, "DebugHelp", font, new Vector2(0f, 0f), new Vector2(24f, 130f), new Vector2(560f, 420f), 24,
                TextAlignmentOptions.BottomLeft, new Color(1f, 1f, 1f, 0.8f));
            help.textWrappingMode = TextWrappingModes.Normal;

            // Fader on top of everything.
            var fadeGo = new GameObject("Fader", typeof(RectTransform));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)fadeGo.transform);
            var fadeImg = fadeGo.AddComponent<Image>();
            fadeImg.color = Palette.Background;
            fadeImg.raycastTarget = false;
            SetRef(fadeGo.AddComponent<ScreenFader>(), "overlay", fadeImg);
            return help;
        }

        /// <summary>
        /// Milestone 13: the three between-waves screens, in order: the cards (DraftView: title, payout line, a row for 3 tall
        /// cards and REROLL), the shop (ShopView: a row of tiles and NEXT WAVE) and START WAVE (StartWaveView: the next wave's
        /// preview and the big button). Each fills itself in at runtime; the HUD's vitals stay up above them.
        /// </summary>
        private static BetweenWavesScreen[] BuildBetweenWaves(Transform canvas, GameLoop loop, Content c)
        {
            TMP_FontAsset font = c.Font;
            Color dim = new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.7f);

            GameObject Screen(string name, out CanvasGroup group)
            {
                var root = new GameObject(name, typeof(RectTransform));
                root.transform.SetParent(canvas, false);
                Stretch((RectTransform)root.transform);
                group = root.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
                return root;
            }

            RectTransform Row(Transform parent, string name, float y)
            {
                var row = new GameObject(name, typeof(RectTransform));
                row.transform.SetParent(parent, false);
                var rt = (RectTransform)row.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, y);
                rt.sizeDelta = Vector2.zero;
                return rt;
            }

            // These screens' texts hang from their middle (the HUD's helper pins the pivot to the anchor).
            TextMeshProUGUI Mid(TextMeshProUGUI t)
            {
                t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                return t;
            }

            void Common(BetweenWavesScreen view, CanvasGroup group)
            {
                SetRef(view, "loop", loop);
                SetRef(view, "group", group);
                SetRef(view, "font", font);
            }

            // 1. Cards
            GameObject cards = Screen("CardScreen", out CanvasGroup cardsGroup);
            var cTitle = Mid(Text(cards.transform, "Title", font, new Vector2(0.5f, 0.93f), Vector2.zero, new Vector2(1400f, 110f), 76, TextAlignmentOptions.Center, Palette.Accent));
            cTitle.characterSpacing = 12f;
            var cSub = Mid(Text(cards.transform, "Earnings", font, new Vector2(0.5f, 0.868f), Vector2.zero, new Vector2(1300f, 44f), 26, TextAlignmentOptions.Center, dim));
            cSub.characterSpacing = 2f;
            cSub.richText = true;
            RectTransform cardRow = Row(cards.transform, "Cards", 0.49f);
            var cHint = Text(cards.transform, "Hint", font, new Vector2(0.5f, 0.03f), Vector2.zero, new Vector2(1880f, 44f), 22, TextAlignmentOptions.Center,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f));
            var draft = cards.AddComponent<DraftView>();
            Common(draft, cardsGroup);
            SetRef(draft, "title", cTitle);
            SetRef(draft, "subtitle", cSub);
            SetRef(draft, "cardRow", cardRow);
            SetRef(draft, "hint", cHint);
            SetRef(draft, "cardArt", c.CardArt);

            // 2. Shop
            GameObject shop = Screen("ShopScreen", out CanvasGroup shopGroup);
            var sTitle = Mid(Text(shop.transform, "Title", font, new Vector2(0.5f, 0.93f), Vector2.zero, new Vector2(1400f, 110f), 76, TextAlignmentOptions.Center, Palette.Coin));
            sTitle.characterSpacing = 16f;
            var sSub = Mid(Text(shop.transform, "Subtitle", font, new Vector2(0.5f, 0.868f), Vector2.zero, new Vector2(1300f, 44f), 26, TextAlignmentOptions.Center, dim));
            sSub.richText = true;
            RectTransform tileRow = Row(shop.transform, "Tiles", 0.52f);
            var sHint = Text(shop.transform, "Hint", font, new Vector2(0.5f, 0.03f), Vector2.zero, new Vector2(1880f, 44f), 22, TextAlignmentOptions.Center,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f));
            var shopView = shop.AddComponent<ShopView>();
            Common(shopView, shopGroup);
            SetRef(shopView, "title", sTitle);
            SetRef(shopView, "subtitle", sSub);
            SetRef(shopView, "tileRow", tileRow);
            SetRef(shopView, "hint", sHint);

            // 3. START WAVE
            GameObject start = Screen("StartWaveScreen", out CanvasGroup startGroup);
            var wTitle = Mid(Text(start.transform, "Title", font, new Vector2(0.5f, 0.895f), Vector2.zero, new Vector2(1400f, 150f), 110, TextAlignmentOptions.Center, Palette.Accent));
            wTitle.characterSpacing = 14f;
            var wSub = Mid(Text(start.transform, "Subtitle", font, new Vector2(0.5f, 0.8f), Vector2.zero, new Vector2(1400f, 50f), 32, TextAlignmentOptions.Center, dim));
            wSub.characterSpacing = 4f;
            var wHint = Text(start.transform, "Hint", font, new Vector2(0.5f, 0.03f), Vector2.zero, new Vector2(1880f, 44f), 22, TextAlignmentOptions.Center,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f));
            var startView = start.AddComponent<StartWaveView>();
            Common(startView, startGroup);
            SetRef(startView, "title", wTitle);
            SetRef(startView, "subtitle", wSub);
            SetRef(startView, "hint", wHint);
            SetRef(startView, "glyphs", c.Digits);
            SetRef(startView, "ringSprite", Sprite("shape_ring"));
            SetRef(startView, "dotSprite", Sprite("shape_dot"));
            var sso = new SerializedObject(startView);
            string[] markerNames = { "frost", "armor", "swift", "volatile", "regen", "shield", "vamp", "brood", "heavy" };
            var mp = Prop(sso, "affixSprites");
            mp.arraySize = markerNames.Length;
            for (int i = 0; i < markerNames.Length; i++) mp.GetArrayElementAtIndex(i).objectReferenceValue = Sprite($"shape_affix_{markerNames[i]}");
            sso.ApplyModifiedPropertiesWithoutUndo();
            return new BetweenWavesScreen[] { draft, shopView, startView };
        }

        /// <summary>
        /// The codex (C on the between-waves screen, CODEX in the pause menu): a dark panel over everything, what you own on
        /// the left, every combo for your letter with its recipe on the right (CodexView fills them in).
        /// </summary>
        private static CodexView BuildCodex(Transform canvas, GameLoop loop, TMP_FontAsset font)
        {
            var root = new GameObject("Codex", typeof(RectTransform));
            root.transform.SetParent(canvas, false);
            Stretch((RectTransform)root.transform);
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var back = root.AddComponent<Image>();
            // Opaque: UI blends in linear light, so even 5% of a bright card behind would show at ~25% brightness.
            back.color = Palette.Background;
            back.raycastTarget = false;

            var title = Text(root.transform, "Title", font, new Vector2(0.5f, 0.93f), Vector2.zero, new Vector2(1800f, 100f), 72, TextAlignmentOptions.Center, Palette.Combo);
            title.characterSpacing = 14f;
            var subtitle = Text(root.transform, "Subtitle", font, new Vector2(0.5f, 0.865f), Vector2.zero, new Vector2(1800f, 44f), 26, TextAlignmentOptions.Center,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.75f));
            subtitle.characterSpacing = 4f;
            var owned = Text(root.transform, "Owned", font, new Vector2(0f, 1f), new Vector2(70f, -190f), new Vector2(470f, 800f), 22, TextAlignmentOptions.TopLeft, Palette.Text);
            owned.rectTransform.pivot = new Vector2(0f, 1f);
            owned.textWrappingMode = TextWrappingModes.Normal;
            var combos = Text(root.transform, "Combos", font, new Vector2(0f, 1f), new Vector2(560f, -190f), new Vector2(1320f, 800f), 18, TextAlignmentOptions.TopLeft, Palette.Text);
            combos.rectTransform.pivot = new Vector2(0f, 1f);
            combos.textWrappingMode = TextWrappingModes.Normal;
            combos.enableAutoSizing = true; // a page of combos (9, two lines each) or the affixes: shrink rather than spill
            combos.fontSizeMin = 13f;
            combos.fontSizeMax = 23f;
            var hint = Text(root.transform, "Hint", font, new Vector2(0.5f, 0.04f), Vector2.zero, new Vector2(1800f, 44f), 24, TextAlignmentOptions.Center,
                new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.7f));

            var view = root.AddComponent<CodexView>();
            SetRef(view, "loop", loop);
            SetRef(view, "group", group);
            SetRef(view, "title", title);
            SetRef(view, "subtitle", subtitle);
            SetRef(view, "ownedText", owned);
            SetRef(view, "combosText", combos);
            SetRef(view, "hint", hint);
            return view;
        }

        private static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, Vector2 anchor,
            Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            if (t.font != font) throw new InvalidOperationException($"HUD text '{name}' did not take font {font}.");
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.text = "";
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // ---------- Helpers ----------

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        private static Sprite Sprite(string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{GlyphDir}/{name}.png")
            ?? throw new FileNotFoundException($"Sprite {name} not found in {GlyphDir}. Run Tools/gen_glyphs.py.");

        private static AudioClip OptionalClip(string name) =>
            File.Exists($"{AudioDir}/{name}.wav") ? AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{name}.wav") : null;

        private static AudioClip Clip(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{name}.wav")
            ?? throw new FileNotFoundException($"Clip {name} not found in {AudioDir}. Run Tools/gen_sfx.py.");

        private static GameObject SavePrefab(GameObject go, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static SerializedProperty Prop(SerializedObject so, string name) =>
            so.FindProperty(name) ?? throw new MissingFieldException(so.targetObject.GetType().Name, name);

        private static void SetRef(Object target, string field, Object value)
        {
            if (value == null) throw new ArgumentNullException(field, $"{target.GetType().Name}.{field}: value is null or destroyed");
            var so = new SerializedObject(target);
            Prop(so, field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetVector2(Object target, string field, Vector2 value)
        {
            var so = new SerializedObject(target);
            Prop(so, field).vector2Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
