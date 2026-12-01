using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 24, with a real mouse (queued Input System events, the CRT screen on): hovering a power-up in the pause
    /// menu's build list and in the end screen's build opens its card box (picture included); a click on an end-screen DPS tile
    /// plays that test live in the watch panel, also after the list under the tiles has been dragged (the web build's "click to
    /// watch live doesn't work": one drag of the list left a "that was a drag" flag set, and every later click on a tile or a
    /// button was thrown away until the next plain click in the list); and a click on the win screen's big button carries the
    /// run on into endless.
    /// </summary>
    public class HoverAndClickTests : InputTestFixture
    {
        private bool _crt, _unlockAll;

        public override void Setup()
        {
            base.Setup();
            Records.Store = new MemoryRecordStore();
            _crt = GameSettings.CrtScreen;
            _unlockAll = GameSettings.UnlockAll;
            GameSettings.CrtScreen = true;
            GameSettings.UnlockAll = false;
        }

        public override void TearDown()
        {
            GameSettings.CrtScreen = _crt;
            GameSettings.UnlockAll = _unlockAll;
            Records.Store = null;
            Time.timeScale = 1f;
            base.TearDown();
        }

        private static GameLoop Arena()
        {
            var loop = Object.FindFirstObjectByType<GameLoop>();
            loop.Player.SetInput(new ScriptedPlayerInput());
            loop.Spawner.Seed = 4321;
            loop.OpeningPreview = false;
            loop.Waves.PushesEnabled = false;
            loop.Waves.MiniBossEnabled = false;
            loop.Difficulty = Difficulty.Flat;
            return loop;
        }

        private static Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));

        private IEnumerator MoveTo(Mouse mouse, Vector2 at)
        {
            Move(mouse.position, at, queueEventOnly: true);
            for (int i = 0; i < 4; i++) yield return null;
        }

        private IEnumerator ClickAt(Mouse mouse, Vector2 at)
        {
            Move(mouse.position, at, queueEventOnly: true);
            yield return null;
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            yield return null;
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        private static void KillAll(GameLoop loop)
        {
            foreach (EnemyController e in new List<EnemyController>(loop.Spawner.Alive))
                if (e != null) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
        }

        private static IEnumerator Lose(GameLoop loop)
        {
            KillAll(loop);
            loop.Player.Damageable.GodMode = false;
            loop.Player.Damageable.EndInvulnerability();
            loop.Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up);
            yield return null;
        }

        // ---------- C1: the pause menu ----------

        [UnityTest]
        public IEnumerator PauseMenu_HoveringAPowerUpInTheBuildList_ShowsItsCardBox_WithItsPicture()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = Arena();
            loop.StartRun();
            yield return null;
            foreach (string id in new[] { "bold", "bold", "hot_type", "page_break", "firestorm", "leading" }) Assert.IsTrue(loop.GrantUpgrade(id), id);
            loop.Pause();
            yield return null;
            yield return null;
            var build = Object.FindFirstObjectByType<BuildView>();
            Assert.IsTrue(build.Visible, "the build beside the pause menu");
            Assert.AreEqual(5, build.Listed);
            Assert.IsNull(build.Hovered, "nothing until you hover");
            List<OwnedUpgrade> owned = BuildSummary.Owned(loop.Upgrades);

            for (int i = 0; i < owned.Count; i++)
            {
                yield return MoveTo(mouse, build.LineScreenPoint(i));
                UpgradeDef d = owned[i].Def;
                Assert.AreSame(d, build.Hovered, $"line {i}: {d.Name}'s card box");
                CardTip box = build.Tip;
                Assert.IsTrue(box.Visible);
                Assert.IsTrue(box.PictureShown, $"{d.Name}: its picture");
                StringAssert.Contains(d.Name.ToUpperInvariant(), box.PlainText.ToUpperInvariant());
                StringAssert.Contains(UpgradeFamilies.Name(UpgradeFamilies.Of(d)), box.PlainText, "its family");
                StringAssert.Contains(UiKit.Plain(UpgradeText.Detail(d)).Split('.')[0], box.PlainText, "what it does");
                foreach (string word in new[] { "COMMON", "RARE", "EPIC" }) StringAssert.DoesNotContain(word, box.PlainText, "no rarity");
                if (owned[i].Stacks > 1) StringAssert.Contains($"LEVEL {owned[i].Stacks}", box.PlainText);
                // The box sits on the screen, beside the list (never over the line it explains).
                var c = new Vector3[4];
                box.Panel.GetWorldCorners(c);
                Assert.GreaterOrEqual(c[0].x, 0f);
                Assert.LessOrEqual(c[2].x, Screen.width);
                Assert.GreaterOrEqual(c[0].y, 0f);
                Assert.LessOrEqual(c[2].y, Screen.height);
                Vector2 line = build.LineScreenPoint(i);
                Assert.IsFalse(line.x > c[0].x && line.x < c[2].x && line.y > c[0].y && line.y < c[2].y, "not over its own line");
            }
            // Off the list it closes; resuming closes it too.
            yield return MoveTo(mouse, new Vector2(Screen.width * 0.5f, 6f));
            Assert.IsNull(build.Hovered, "off the list it closes");
            yield return MoveTo(mouse, build.LineScreenPoint(0));
            Assert.IsNotNull(build.Hovered);
            loop.Resume();
            yield return null;
            Assert.IsNull(build.Hovered, "gone with the pause menu");
        }

        // ---------- C2 and C3: the end screen ----------

        [UnityTest, Timeout(240000)]
        public IEnumerator EndScreen_HoverABuildChipForItsCardBox_AndAClickOnADpsTilePlaysItLive()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = Arena();
            Assert.IsTrue(CrtScreen.Active, "the TV look is on (the glass sits over everything)");
            loop.StartRun();
            yield return null;
            foreach (string id in new[] { "bold", "ctrl_c", "hot_type" }) Assert.IsTrue(loop.GrantUpgrade(id), id);
            yield return Lose(loop);
            var results = Object.FindFirstObjectByType<ResultsView>();
            Assert.IsTrue(results.Visible, "the end screen");
            Assert.AreEqual(3, results.ChipRects);

            // C2: each power-up of the build shows its card box on hover.
            yield return new WaitForSecondsRealtime(0.6f);
            for (int i = 0; i < results.ChipRects; i++)
            {
                yield return MoveTo(mouse, Centre(results.ChipRect(i)));
                UpgradeDef d = results.ChipDef(i);
                Assert.AreSame(d, results.HoveredChip, $"chip {i}: {d.Name}'s card box");
                Assert.IsTrue(results.CardBox.PictureShown, $"{d.Name}: its picture");
                StringAssert.Contains(d.Name.ToUpperInvariant(), results.CardBox.PlainText.ToUpperInvariant());
            }
            yield return MoveTo(mouse, new Vector2(6f, 6f));
            Assert.IsNull(results.HoveredChip, "off the chips it closes");

            // C3: once the bench has measured, a click on a DPS tile plays that test live.
            float until = Time.realtimeSinceStartup + 90f;
            while ((loop.Bench.Runs == 0 || loop.Bench.Running) && Time.realtimeSinceStartup < until) yield return null;
            Assert.Greater(loop.Bench.Runs, 0, "the bench measured the build");
            yield return new WaitForSecondsRealtime(0.9f);
            yield return MoveTo(mouse, Centre(results.TileRect(0)));
            StringAssert.Contains("click to watch", results.TileTooltip);
            Assert.IsFalse(results.WatchOpen);
            yield return ClickAt(mouse, Centre(results.TileRect(0)));
            Assert.IsTrue(results.WatchOpen, "the click opened the watch panel");
            Assert.IsTrue(loop.Bench.Watching, "and the test plays live");
            StringAssert.Contains("RING DPS", results.WatchTitle);
            if (BuildBench.CanDraw) Assert.AreSame(results.WatchTexture, Camera.main.targetTexture, "the world draws into the panel");
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.Greater(loop.Bench.WatchDps, 0f, "the build hits the ring, live");
            StringAssert.Contains("LIVE", results.WatchLive);
            // A click anywhere closes it, and everything is put back.
            yield return ClickAt(mouse, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            Assert.IsFalse(results.WatchOpen, "a click closes the panel");
            Assert.IsFalse(loop.Bench.Watching);
            Assert.IsNull(Camera.main.targetTexture, "the camera draws to the screen again");
            Assert.IsTrue(results.Visible);

            // The bug itself: drag the list under the tiles, then click a tile. Before milestone 24 the drag left its flag set
            // and the click (and a click on a button) did nothing.
            Assert.Greater(results.MaxScroll, 1f, "the list is long enough to drag");
            {
                // (Dragging down moves on down the list, like a scrollbar.)
                Vector2 from = Centre(results.ListRect), to = from - new Vector2(0f, 80f);
                Move(mouse.position, from, queueEventOnly: true);
                yield return null;
                yield return null;
                Press(mouse.leftButton, queueEventOnly: true);
                yield return null;
                yield return null;
                Move(mouse.position, to, queueEventOnly: true);
                yield return null;
                yield return null;
                Release(mouse.leftButton, queueEventOnly: true);
                yield return null;
                yield return null;
                Assert.Greater(results.Scroll, 1f, "the drag scrolled the list");
            }
            yield return new WaitForSecondsRealtime(0.4f);
            yield return ClickAt(mouse, Centre(results.TileRect(2)));
            Assert.IsTrue(results.WatchOpen, "SINGLE DPS opens after a drag");
            StringAssert.Contains("SINGLE DPS", results.WatchTitle);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return ClickAt(mouse, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            Assert.IsFalse(results.WatchOpen);

            // And a click on RESTART restarts.
            int restart = results.ButtonLabel(0) == ResultsView.RestartLabel ? 0 : 1;
            yield return ClickAt(mouse, Centre(results.ButtonRect(restart)));
            float end = Time.realtimeSinceStartup + 8f;
            GameLoop now = loop;
            while (Time.realtimeSinceStartup < end)
            {
                now = Object.FindFirstObjectByType<GameLoop>();
                if (now != null && now != loop) break;
                yield return null;
            }
            Assert.AreNotSame(loop, now, "the click on RESTART started a new run");
            Assert.IsTrue(now.StartedFromRetry);
        }

        [UnityTest]
        public IEnumerator WinScreen_AClickOnTheBigButton_ContinuesInEndless()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = Arena();
            loop.StartBossRun();
            yield return null;
            Assert.IsTrue(loop.GrantUpgrade("bold"));
            loop.Waves.BossOutroSeconds = 0.2f;
            loop.Boss.SkipIntro();
            yield return null;
            loop.Boss.DebugKill();
            float until = Time.realtimeSinceStartup + 8f;
            while (loop.State != RunState.Won && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(RunState.Won, loop.State);
            yield return null;
            var results = Object.FindFirstObjectByType<ResultsView>();
            Assert.AreEqual(ResultsView.ContinueLabel, results.ButtonLabel(0));
            yield return new WaitForSecondsRealtime(1f); // the screen arms its clicks
            yield return ClickAt(mouse, Centre(results.ButtonRect(0)));
            Assert.IsTrue(loop.IsEndless, "the click on the big button carried the run on");
            Assert.IsTrue(loop.ContinuedInEndless);
            Assert.AreEqual(RunState.Draft, loop.State);
            Assert.IsTrue(loop.Upgrades.Owns("bold"), "with its build");
        }
    }
}
