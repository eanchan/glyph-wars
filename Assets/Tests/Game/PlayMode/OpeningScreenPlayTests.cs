using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 17: a run opens on START WAVE (every mode), wave 1's teaches the basics in three looping scenes, a number's
    /// tooltip shows it grabbing a SHIFT key and turning into its symbol, and character select keeps the live letter clear of
    /// the difficulty line.
    /// </summary>
    public class OpeningScreenPlayTests : ArenaTestBase
    {
        private StartWaveView StartScreen => Object.FindFirstObjectByType<StartWaveView>();

        private static List<int> Sorted(IEnumerable<int> digits) => digits.OrderBy(d => d).ToList();

        private LetterCharacter Letter(string name) =>
            Loop.Roster.entries.Select(e => e.character).First(c => c != null && c.displayName == name);

        [UnityTest]
        public IEnumerator StoryRun_OpensOnStartWave_WithWaveOnesLesson_ThenTheWaveIsWhatItShowed()
        {
            Loop.OpeningPreview = true;
            Loop.StartRun();
            yield return null;
            yield return null;
            Assert.AreEqual(RunState.Draft, Loop.State, "the run opens on a screen");
            Assert.AreEqual(DraftStage.Start, Loop.Stage, "START WAVE, no cards or shop");
            Assert.IsTrue(Loop.IsOpeningScreen);
            Assert.AreEqual(0f, Time.timeScale, "time stopped");
            Assert.AreEqual(0, Spawner.AliveCount, "nothing has spawned yet");
            Assert.IsTrue(StartScreen.Visible);
            Assert.AreEqual("WAVE 1", StartScreen.TitleText);
            WavePreview preview = Loop.NextWave;
            Assert.IsNotNull(preview);
            Assert.AreEqual(1, preview.Number);
            CollectionAssert.AreEqual(new[] { 1, 2 }, preview.Units.Select(u => u.Digit).ToArray(), "wave 1: 1s and 2s");

            // No shop behind the first screen.
            Assert.IsFalse(StartScreen.ShopButtonShown);
            Assert.IsFalse(StartScreen.Back());
            Assert.IsFalse(Loop.BackToShop());
            Assert.AreEqual(DraftStage.Start, Loop.Stage);

            // The lesson: three scenes, captioned, and they move.
            Assert.IsTrue(StartScreen.TutorialShown);
            StartTutorial lesson = StartScreen.Tutorial;
            Assert.AreEqual(3, lesson.SceneCount);
            StringAssert.Contains("SHOOT NUMBERS", lesson.Caption(0));
            StringAssert.Contains("SHIFT KEYS", lesson.Caption(1));
            StringAssert.Contains("CAPS LOCK", lesson.Caption(2));
            for (int i = 0; i < 3; i++) Assert.IsTrue(UiFont.HasAll(lesson.Caption(i)), lesson.Caption(i));
            Vector2[] before = Enumerable.Range(0, 3).Select(lesson.ActorPosition).ToArray();
            yield return new WaitForSecondsRealtime(0.5f);
            for (int i = 0; i < 3; i++)
                if (i != 0) Assert.AreNotEqual(before[i], lesson.ActorPosition(i), $"scene {i} loops");
            // Nothing on the screen covers the lesson: the units sit in the middle.
            Rect left = WorldRect(lesson.SceneRect(0));
            for (int i = 0; i < StartScreen.UnitCount; i++) Assert.IsFalse(left.Overlaps(WorldRect(StartScreen.UnitRect(i))), "units clear of it");

            // START WAVE: the get-ready beat, then exactly the wave it showed.
            Assert.IsTrue(StartScreen.StartWave());
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsFalse(Loop.IsOpeningScreen);
            Assert.AreEqual(1f, Time.timeScale);
            yield return WaitUntil(() => Spawner.AliveCount > 0, 3f, "wave 1");
            Assert.AreEqual(1, Loop.Waves.CurrentWave);
            var shown = new List<int>();
            foreach (PreviewUnit u in preview.Units) shown.AddRange(Enumerable.Repeat(u.Digit, u.Count));
            CollectionAssert.AreEqual(Sorted(shown), Sorted(Spawner.Alive.Select(e => e.Digit)), "the wave is what it showed");
        }

        [UnityTest]
        public IEnumerator ANumbersTooltip_ShowsItGrabbingAKey_AndTurningIntoItsSymbol()
        {
            Loop.OpeningPreview = true;
            Loop.StartRun();
            yield return null;
            yield return null;
            StartScreen.SetFocus(0, 1);
            yield return null;
            Assert.IsTrue(StartScreen.TooltipVisible);
            Assert.IsTrue(StartScreen.MorphShown, "the SHIFT loop is in the tooltip");
            ShiftMorph morph = StartScreen.Morph;
            int digit = StartScreen.UnitDigit(1);
            Assert.AreEqual(digit, morph.Digit, "the loop belongs to the number it's about");
            // Milestone 24: the text beside the scene is its HP and its $ (the scene shows what its symbol does).
            StringAssert.Contains("HP", StartScreen.TooltipText);
            StringAssert.DoesNotContain(SymbolRules.Blurb(SymbolRules.KindForDigit(digit)), StartScreen.TooltipText, "no sentence beside the scene");
            morph.Tick(0.3f);
            Assert.IsFalse(morph.ShowingSymbol);
            Assert.AreNotEqual(SymbolRules.SpriteName(SymbolRules.SymbolForDigit(digit)), morph.Sprite.name, "a digit first");
            morph.Tick(ShiftMorph.ShiftAt + 0.3f);
            Assert.IsTrue(morph.ShowingSymbol);
            Assert.AreEqual(SymbolRules.SpriteName(SymbolRules.SymbolForDigit(digit)), morph.Sprite.name, "then its symbol");
            morph.Tick(ShiftMorph.LoopSeconds + 0.1f);
            Assert.IsFalse(morph.ShowingSymbol, "and round again");
            // The tooltip leaves the lesson clear.
            Rect tip = WorldRect(StartScreen.TooltipPanel);
            for (int i = 0; i < StartScreen.Tutorial.SceneCount; i++)
                Assert.IsFalse(tip.Overlaps(WorldRect(StartScreen.Tutorial.SceneRect(i))), $"the tooltip clear of scene {i}");
        }

        [UnityTest]
        public IEnumerator LaterWaves_HaveNoLesson_AndTheShopIsBehindThem()
        {
            Loop.OpeningPreview = true;
            Loop.StartRun();
            yield return null;
            Assert.IsTrue(Loop.PickAndStart());
            yield return WaitUntil(() => Spawner.AliveCount > 0, 3f, "wave 1");
            Loop.DraftDelay = 0.05f;
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive)) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "the card screen");
            Assert.AreEqual(DraftStage.Cards, Loop.Stage, "after a wave: cards first, as before");
            Assert.IsFalse(Loop.IsOpeningScreen);
            Assert.IsTrue(Loop.PickUpgrade(0));
            Assert.IsTrue(Loop.LeaveShop());
            yield return null;
            Assert.IsTrue(StartScreen.Visible);
            Assert.AreEqual("WAVE 2", StartScreen.TitleText);
            Assert.IsFalse(StartScreen.TutorialShown, "wave 2 needs no lesson");
            Assert.IsTrue(StartScreen.ShopButtonShown);
            // Milestone 17: wave 2 brings 1s, 2s and 3s.
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, Loop.NextWave.Units.Select(u => u.Digit).ToArray());
            Assert.IsTrue(StartScreen.Back(), "back to the shop");
            Assert.AreEqual(DraftStage.Shop, Loop.Stage);
        }

        [UnityTest]
        public IEnumerator EveryMode_OpensOnStartWave_EndlessAndStraightAtTheSum()
        {
            Loop.OpeningPreview = true;
            Loop.StartEndlessRun(13);
            yield return null;
            Assert.AreEqual(RunState.Draft, Loop.State);
            Assert.IsTrue(Loop.IsOpeningScreen);
            Assert.AreEqual(13, Loop.NextWave.Number);
            Assert.IsTrue(Loop.NextWave.Endless);
            Assert.IsFalse(StartScreen.TutorialShown, "only wave 1 teaches");
            Assert.IsTrue(Loop.StartNextWave());
            yield return WaitUntil(() => Spawner.AliveCount > 0, 3f, "endless wave 13");
            Assert.AreEqual(13, Loop.Waves.CurrentWave);
        }

        [UnityTest]
        public IEnumerator StraightAtTheSum_OpensOnItsPreview_ThenItsIntro()
        {
            Loop.OpeningPreview = true;
            Loop.StartBossRun();
            yield return null;
            Assert.IsTrue(Loop.IsOpeningScreen);
            Assert.IsTrue(Loop.NextWave.IsBoss);
            Assert.IsTrue(StartScreen.ShowsBoss);
            Assert.IsNull(Loop.Boss, "not yet");
            Assert.IsTrue(Loop.StartNextWave());
            yield return WaitUntil(() => Loop.Boss != null, 3f, "Σ comes");
            Assert.AreEqual(WavePlan.BossWave, Loop.Waves.CurrentWave);
        }

        [UnityTest]
        public IEnumerator TheO_LearnsToRam_NotToShoot()
        {
            Player.SetCharacter(Letter("O"));
            Loop.OpeningPreview = true;
            Loop.StartRun();
            yield return null;
            yield return null;
            Assert.IsTrue(StartScreen.TutorialShown);
            StringAssert.Contains("RAM NUMBERS", StartScreen.Tutorial.Caption(0));
            StringAssert.Contains("CAPS LOCK", StartScreen.Tutorial.Caption(2));
        }

        [UnityTest]
        public IEnumerator TheBot_PressesStartWave_OnTheOpeningScreen()
        {
            Loop.OpeningPreview = true;
            var bot = new GameObject("Bot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop);
            Player.Damageable.GodMode = true;
            Loop.StartRun();
            yield return WaitUntil(() => Loop.State == RunState.Running && Spawner.AliveCount > 0, 4f, "the bot starts wave 1");
            Assert.That(bot.ScreensSeen, Is.GreaterThanOrEqualTo(1));
            Object.Destroy(bot.gameObject);
        }

        [UnityTest]
        public IEnumerator CharacterSelect_TheLiveLetter_NeverSitsOnTheModeChips()
        {
            Records.MarkSigmaBeaten('A'); // HARD is unlocked: the NORMAL / HARD chips show
            Loop.EnterSelect();
            yield return null;
            yield return null;
            var view = Object.FindFirstObjectByType<CharacterSelectView>();
            Assert.IsTrue(view.HardShown);
            for (int d = 0; d < DifficultyRules.All.Length; d++)
            {
                view.SetDifficulty(DifficultyRules.All[d]);
                yield return null;
                Rect letter = LetterScreenRect();
                Rect line = WorldRect(view.ChipRect(d));
                Assert.IsFalse(letter.Overlaps(line), $"{DifficultyRules.All[d]}: the letter {letter} and the chip {line}");
                Assert.Greater(line.yMin, letter.yMax, "the chips sit above the letter");
                for (int i = 0; i < view.CardCount; i++)
                    Assert.IsFalse(letter.Overlaps(WorldRect(view.CardRect(i))), $"card {i} clear of the letter too");
            }
        }

        /// <summary>The player's glyph on screen (pixels), from its sprite's bounds.</summary>
        private Rect LetterScreenRect()
        {
            Camera cam = Camera.main;
            Bounds b = Player.Glyph.bounds;
            Vector2 min = cam.WorldToScreenPoint(b.min), max = cam.WorldToScreenPoint(b.max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>A rect transform's rect on an overlay canvas (world = screen pixels).</summary>
        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }
    }
}
