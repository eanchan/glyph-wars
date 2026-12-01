using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Audio;
using GameOff.Game.Data;
using GameOff.Game.Editor;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// "Content lint": cheap checks that generated assets, prefabs and the Arena scene are wired correctly.
    /// These catch the class of bug that compiles fine but breaks at runtime (missing scripts, null refs, wrong font).
    /// </summary>
    public class ContentValidationTests
    {
        /// <summary>Fields that may legitimately be empty (they have a runtime fallback).</summary>
        private static readonly HashSet<string> OptionalFields = new HashSet<string>
        {
            "PlayerInputReader.aimCamera", // falls back to Camera.main; wired in the scene
        };

        private static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(a, $"Missing asset {path}. Run GameOff ▸ Rebuild All Content.");
            return a;
        }

        [Test]
        public void UiFont_IsBaked_WithEveryCharacterTheUiPrints_AndSpaceMonoAsItsFallback()
        {
            var font = Load<TMP_FontAsset>(GameContentBuilder.FontAssetPath);
            StringAssert.StartsWith(GameContentBuilder.UiFontName, font.name);
            Assert.AreEqual(TMPro.AtlasPopulationMode.Static, font.atlasPopulationMode, "a baked atlas (no font file at runtime)");
            string missing = new string(Core.UiFont.Characters.Where(ch => !font.HasCharacter(ch)).ToArray());
            Assert.AreEqual("", missing, "every character the UI prints is in the atlas (nothing renders as a box)");
            Assert.IsNotNull(font.atlasTexture, "the atlas texture is saved in the asset");
            Assert.That(font.fallbackFontAssetTable, Is.Not.Null.And.Count.EqualTo(1));
            StringAssert.StartsWith("SpaceMono", font.fallbackFontAssetTable[0].name, "Space Mono covers anything it lacks");
            // Milestone 14: Chakra Petch's * is small and raised; the atlas leaves it out so Space Mono's big, centred one is drawn.
            foreach (char ch in Core.UiFont.FromFallback)
            {
                Assert.IsFalse(font.HasCharacter(ch), $"'{ch}' left to the fallback");
                Assert.IsTrue(font.fallbackFontAssetTable[0].HasCharacter(ch), $"the fallback has '{ch}'");
                Assert.IsTrue(Core.UiFont.Has(ch), "and texts may still print it");
            }
            Assert.IsTrue(System.IO.File.Exists("Assets/Fonts/ChakraPetch-OFL.txt"), "the font's licence ships with it");
        }

        [Test]
        public void EveryCard_HasAPicture()
        {
            var art = Load<CardArt>(GameContentBuilder.CardArtAssetPath);
            var missing = Core.UpgradeCatalog.All.Concat(Core.UpgradeCatalog.Fallbacks).Where(d => art.For(d.Id) == null).Select(d => d.Id).ToList();
            CollectionAssert.IsEmpty(missing, "run python3 Tools/gen_card_art.py, then rebuild content");
            Sprite s = art.For("bold");
            Assert.That(s.texture.width, Is.GreaterThanOrEqualTo(256), "big enough to read on a card");
            Assert.AreNotEqual(art.For("bold"), art.For("extra_bold"), "each card its own picture");
        }

        [Test]
        public void CharacterA_HasLowerAndUpperForms_WithGlyphsAndWeapon()
        {
            var a = Load<LetterCharacter>($"{GameContentBuilder.DataDir}/Character_A.asset");
            Assert.IsNotNull(a.lowerForm);
            Assert.IsNotNull(a.upperForm);
            Assert.AreNotSame(a.lowerForm, a.upperForm);
            foreach (var f in new[] { a.lowerForm, a.upperForm })
            {
                Assert.IsNotNull(f.sprite, $"{f.name} sprite");
                Assert.IsNotNull(f.weapon, $"{f.name} weapon");
                Assert.IsNotNull(f.weapon.projectilePrefab, $"{f.name} projectile");
                Assert.That(f.muzzleOffset, Is.GreaterThan(0f));
            }
            Assert.AreEqual("a", a.lowerForm.displayName);
            Assert.AreEqual("A", a.upperForm.displayName);
            Assert.That(a.upperForm.sprite.bounds.size.y, Is.GreaterThan(a.lowerForm.sprite.bounds.size.y),
                "Uppercase A should be taller than lowercase a");
            Assert.That(a.maxHealth, Is.GreaterThan(0));
        }

        [Test]
        public void DigitGlyphs_AreTenDistinctSprites()
        {
            var set = Load<GlyphSet>($"{GameContentBuilder.DataDir}/GlyphSet_Digits.asset");
            Assert.AreEqual(10, set.digits.Length);
            Assert.IsTrue(set.digits.All(s => s != null));
            Assert.AreEqual(10, set.digits.Distinct().Count());
            for (int d = 0; d < 10; d++) StringAssert.EndsWith($"_{d}", set.digits[d].name);
        }

        [Test]
        public void SymbolGlyphs_MatchTheShiftRow()
        {
            var set = Load<GlyphSet>($"{GameContentBuilder.DataDir}/GlyphSet_Digits.asset");
            Assert.AreEqual(10, set.symbols.Length);
            for (int d = 0; d < 10; d++)
            {
                Assert.IsNotNull(set.symbols[d], $"symbol for {d}");
                Assert.AreEqual(Core.SymbolRules.SpriteName(Core.SymbolRules.SymbolForDigit(d)), set.symbols[d].name);
            }
        }

        [Test]
        public void LowercasePellets_AreSmallerAndWeakerThanUppercaseBolts()
        {
            var a = Load<LetterCharacter>($"{GameContentBuilder.DataDir}/Character_A.asset");
            WeaponDefinition lower = a.lowerForm.weapon, upper = a.upperForm.weapon;
            Assert.AreNotSame(lower, upper);
            Assert.That(upper.damage, Is.GreaterThan(lower.damage));
            Assert.That(upper.projectileScale, Is.GreaterThan(lower.projectileScale));
            Assert.That(upper.projectilesPerShot, Is.GreaterThan(lower.projectilesPerShot), "SHIFTed A fires a spread");
            Assert.That(a.shiftPerPickup, Is.InRange(0.05f, 0.5f), "a key should be a small top-up");
            Assert.That(a.capsLockSeconds, Is.GreaterThan(a.shiftSeconds), "CAPS LOCK lasts longer");
            Assert.IsFalse(a.shiftRipple, "A's shift has no shockwave");
            Assert.IsNotNull(a.upperForm.capsWeapon, "CAPS LOCK A has its own weapon");
            Assert.That(a.upperForm.capsWeapon.damage, Is.GreaterThan(upper.damage));
            Assert.That(a.upperForm.capsWeapon.projectilesPerShot, Is.GreaterThan(upper.projectilesPerShot));
            Assert.IsFalse(string.IsNullOrWhiteSpace(a.blurb));
        }

        [Test]
        public void Roster_HasAThenOThenT_AndTheRestLocked()
        {
            var roster = Load<CharacterRoster>($"{GameContentBuilder.DataDir}/CharacterRoster.asset");
            Assert.That(roster.entries.Length, Is.GreaterThanOrEqualTo(4));
            Assert.AreEqual("A", roster.entries[0].character.displayName);
            Assert.AreEqual("O", roster.entries[1].character.displayName);
            Assert.AreEqual("T", roster.entries[2].character.displayName, "milestone 22: the turret letter");
            for (int i = 3; i < roster.entries.Length; i++) Assert.IsFalse(roster.entries[i].Unlocked);
        }

        [Test]
        public void CharacterT_DropsTurrets_ItsFormsCarryTheTurretsGuns()
        {
            var t = Load<LetterCharacter>($"{GameContentBuilder.DataDir}/Character_T.asset");
            Assert.AreEqual(MovesetKind.Turret, t.moveset);
            Assert.IsFalse(t.shiftRipple, "no shockwave built in (Carriage Return is its card)");
            Assert.IsNotNull(t.lowerForm.weapon, "t: the turrets' pellet");
            Assert.IsNotNull(t.upperForm.weapon, "T: the heavy bolt");
            Assert.IsNotNull(t.upperForm.capsWeapon, "CAPS LOCK: the storm");
            Assert.Greater(t.upperForm.weapon.damage, t.lowerForm.weapon.damage);
            Assert.Greater(t.upperForm.weapon.fireInterval, t.lowerForm.weapon.fireInterval, "heavy is slower");
            Assert.IsNotNull(t.lowerForm.turretSprite);
            Assert.IsNotNull(t.upperForm.turretSprite);
            Assert.Greater(t.upperForm.turretScale, t.lowerForm.turretScale);
        }

        [Test]
        public void CharacterO_IsARoller_WithNoGun_AndUppercaseHitsHarder()
        {
            var o = Load<LetterCharacter>($"{GameContentBuilder.DataDir}/Character_O.asset");
            Assert.AreEqual(MovesetKind.Roller, o.moveset);
            Assert.IsNull(o.lowerForm.weapon);
            Assert.IsNull(o.upperForm.weapon);
            Assert.IsNotNull(o.lowerForm.sprite);
            Assert.IsNotNull(o.upperForm.sprite);
            Assert.That(o.upperForm.ramDamage, Is.GreaterThanOrEqualTo(o.lowerForm.ramDamage * 1.5f));
            Assert.That(o.upperForm.moveSpeed, Is.GreaterThan(o.lowerForm.moveSpeed));
            Assert.IsTrue(o.shiftRipple, "o → O sends a shockwave");
            Assert.That(o.lowerForm.chargeMin, Is.GreaterThan(0f), "small o must load up");
            Assert.AreEqual(0f, o.upperForm.chargeMin, "big O launches instantly");
            Assert.IsFalse(o.lowerForm.passThrough);
            Assert.IsTrue(o.upperForm.passThrough);
        }

        [Test]
        public void AudioLibrary_HasEveryClip()
        {
            var lib = Load<AudioLibrary>($"{GameContentBuilder.DataDir}/AudioLibrary.asset");
            foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
            {
                if (id == SfxId.None) continue;
                Assert.IsNotNull(lib.Get(id), $"clip for {id}");
                Assert.That(lib.Get(id).length, Is.GreaterThan(0f));
            }
            Assert.IsNotNull(lib.ambientBed);
        }

        [TestCase("Player", typeof(PlayerController))]
        [TestCase("Enemy", typeof(EnemyController))]
        [TestCase("Projectile", typeof(Projectile))]
        [TestCase("PowerUp_Shift", typeof(PowerUp))]
        public void Prefabs_HaveTheirScripts_AndNoMissingReferences(string prefab, System.Type main)
        {
            var go = Load<GameObject>($"{GameContentBuilder.PrefabDir}/{prefab}.prefab");
            Assert.IsNotNull(go.GetComponent(main), $"{prefab} lacks {main.Name}");
            AssertNoBrokenComponents(go.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject));
        }

        [Test]
        public void ArenaScene_IsFirstInBuild_AndFullyWired()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.IsNotEmpty(scenes);
            Assert.AreEqual(GameContentBuilder.ArenaScenePath, scenes[0].path);
            Assert.IsTrue(scenes[0].enabled);

            Scene scene = SceneManager.GetSceneByPath(GameContentBuilder.ArenaScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(GameContentBuilder.ArenaScenePath, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();
                AssertNoBrokenComponents(all);

                Assert.AreEqual(1, all.Count(g => g.GetComponent<GameLoop>()), "exactly one GameLoop");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<PlayerController>()), "exactly one player");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<AudioListener>()), "exactly one AudioListener");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<PowerUpSpawner>()), "power-up spawner");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<WaveDirector>()), "wave director");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.ShellController>()), "menus");
                Assert.AreEqual(3, all.Count(g => g.GetComponent<UI.MenuList>()), "title, pause and options (milestone 12: the results screen has its own buttons)");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.ResultsView>()), "the results screen");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.LabView>()), "the LAB");
                Assert.AreEqual(2, all.Count(g => g.GetComponent<UnityEngine.Rendering.Volume>()), "post-processing + bomb glow volumes");
                Assert.IsFalse(all.Any(g => g.name == "PlaceholderLabel"), "no placeholder label any more");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.CharacterSelectView>()), "character select");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.DraftView>()), "between waves: the card screen");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.ShopView>()), "between waves: the shop screen (milestone 13)");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.StartWaveView>()), "between waves: START WAVE (milestone 13)");
                Assert.AreEqual(3, all.Count(g => g.GetComponent<UI.BetweenWavesScreen>()), "three between-waves screens");
                Assert.AreEqual(1, all.Count(g => g.GetComponent<UI.OffscreenIndicators>()), "off-screen indicators");
                Assert.IsTrue(all.Any(g => g.GetComponent<Camera>() && g.CompareTag("MainCamera")), "main camera");

                // Milestone 13: every text in the UI font (GameContentBuilder.UiFontName, one line to change it).
                foreach (var text in all.Select(g => g.GetComponent<TMP_Text>()).Where(t => t != null))
                    StringAssert.StartsWith(GameContentBuilder.UiFontName, text.font != null ? text.font.name : "null", $"{text.name} font");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>No missing scripts, no dangling references, and no unset object fields on our own components.</summary>
        private static void AssertNoBrokenComponents(IEnumerable<GameObject> objects)
        {
            var problems = new List<string>();
            foreach (GameObject go in objects)
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (missing > 0) problems.Add($"{go.name}: {missing} missing script(s)");

                foreach (Component c in go.GetComponents<Component>())
                {
                    if (c == null) continue;
                    bool ours = c.GetType().Namespace?.StartsWith("GameOff") == true;
                    var so = new SerializedObject(c);
                    SerializedProperty p = so.GetIterator();
                    while (p.NextVisible(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0)
                            problems.Add($"{go.name}/{c.GetType().Name}.{p.propertyPath}: dangling reference");
                        else if (ours && p.objectReferenceValue == null && p.propertyPath != "m_Script" &&
                                 !OptionalFields.Contains($"{c.GetType().Name}.{p.propertyPath}"))
                            problems.Add($"{go.name}/{c.GetType().Name}.{p.propertyPath}: not assigned");
                    }
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
