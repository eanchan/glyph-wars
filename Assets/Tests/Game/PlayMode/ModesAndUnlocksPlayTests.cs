using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 24 on the screens: the title has no ENDLESS (only with the tester's UNLOCK ALL); character select starts
    /// with the A alone, opens the O and HARD after a win and the T after a win as the O, and always comes back on the
    /// regular mode; a run plays its mode's wave-by-wave numbers; the win screen is mostly one big CONTINUE IN ENDLESS MODE
    /// with a smaller RESTART and MAIN MENU, the loss screen RESTART and MAIN MENU; RESTART keeps the letter and the mode.
    /// </summary>
    public class ModesAndUnlocksPlayTests : ArenaTestBase
    {
        private ShellController Shell => Object.FindFirstObjectByType<ShellController>();
        private CharacterSelectView Select => Object.FindFirstObjectByType<CharacterSelectView>();
        private ResultsView Results => Object.FindFirstObjectByType<ResultsView>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();

        private static List<string> Labels(MenuList menu) => Enumerable.Range(0, menu.Count).Select(menu.LabelAt).ToList();

        private IEnumerator Reloaded(GameLoop old, RunState state, string what)
        {
            yield return WaitUntil(() =>
            {
                GameLoop now = Object.FindFirstObjectByType<GameLoop>();
                return now != null && now != old && now.State == state;
            }, 8f, what);
            Loop = Object.FindFirstObjectByType<GameLoop>();
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        // ---------- The title and the options ----------

        [UnityTest]
        public IEnumerator Title_IsPlayTestModeLabOptionsQuit_NoEndless_NoCaptions_AndUnlockAllBringsEndlessBack()
        {
            yield return null;
            MenuList title = Shell.TitleMenu;
            CollectionAssert.AreEqual(new[] { "PLAY", "TEST MODE", "LAB", "OPTIONS", "QUIT" }, Labels(title));
            for (int i = 0; i < title.Count; i++) Assert.AreEqual("", title.CaptionAt(i), "no captions under the items");
            // One short controls line on the title, nothing else.
            Assert.LessOrEqual(Hud.HintText.Length, 60, Hud.HintText);
            StringAssert.Contains("WASD", Hud.HintText);

            // OPTIONS ▸ UNLOCK ALL (off by default): ENDLESS is back on the title, every letter and HARD on character select.
            Shell.OpenOptions(title);
            MenuList options = Shell.OptionsMenu;
            int at = Labels(options).FindIndex(l => l.StartsWith("UNLOCK ALL"));
            Assert.GreaterOrEqual(at, 0, "OPTIONS has UNLOCK ALL");
            StringAssert.EndsWith("OFF", options.LabelAt(at), "off by default");
            for (int i = 0; i < options.Count; i++) Assert.AreEqual("", options.CaptionAt(i), "no captions in the options either");
            options.Select(at);
            options.Activate();
            Assert.IsTrue(GameSettings.UnlockAll);
            StringAssert.EndsWith("ON", options.LabelAt(at));
            Shell.CloseOptions();
            CollectionAssert.AreEqual(new[] { "PLAY", "ENDLESS", "TEST MODE", "LAB", "OPTIONS", "QUIT" }, Labels(title));
            title.Select(1);
            title.Activate();
            Assert.AreEqual(RunState.Select, Loop.State);
            Assert.AreEqual(RunMode.Endless, Loop.Mode, "the tester's ENDLESS: a fresh endless run");
            yield return null;
            for (int i = 0; i < 3; i++) Assert.IsTrue(Select.CardOpen(i), $"letter {i} is open");
            Assert.IsTrue(Select.HardShown, "and HARD");
        }

        [UnityTest]
        public IEnumerator Play_IsAlwaysTheTenWaveGame()
        {
            yield return null;
            Shell.TitleMenu.Select(0);
            Shell.TitleMenu.Activate();
            Assert.AreEqual(RunState.Select, Loop.State);
            Assert.AreEqual(RunMode.Story, Loop.Mode);
            yield return null;
            Assert.IsTrue(Select.Confirm());
            Assert.IsFalse(Loop.IsEndless);
            Assert.AreEqual(WavePlan.StoryWaves, Loop.Waves.TotalWaves);
            Assert.AreEqual(Difficulty.Regular, Loop.Waves.Difficulty, "the regular mode");
        }

        // ---------- Character select: unlocks ----------

        [UnityTest]
        public IEnumerator CharacterSelect_ANewPlayer_HasTheAOnly_TheRestAreDimQuestionMarksWithAFewWords()
        {
            Loop.EnterSelect();
            yield return null;
            CharacterSelectView view = Select;
            Assert.AreEqual(4, view.CardCount);
            Assert.IsTrue(view.CardOpen(0), "the A");
            Assert.AreEqual("aA", view.CardGlyph(0));
            Assert.AreEqual(0, view.SelectedIndex);
            string[] hints = { "", Unlocks.Hint('O'), Unlocks.Hint('T'), "soon" };
            for (int i = 1; i < 4; i++)
            {
                Assert.IsFalse(view.CardOpen(i), $"slot {i} is locked");
                Assert.AreEqual("?", view.CardGlyph(i), "a locked letter is a \"?\"");
                Assert.AreEqual(hints[i], view.CardLabel(i), "with a few words on how to open it");
                Assert.LessOrEqual(view.CardLabel(i).Split(' ').Length, 4);
                view.Select(i);
                Assert.IsFalse(view.Confirm(), "and can't be played");
                Assert.AreEqual(RunState.Select, Loop.State);
            }
            Assert.IsFalse(view.HardShown, "no mode to pick: one regular mode");
            view.StepDifficulty(1);
            Assert.AreEqual(Difficulty.Regular, view.SelectedDifficulty, "W/S do nothing while HARD is locked");
            view.SetDifficulty(Difficulty.Hard);
            Assert.AreEqual(Difficulty.Regular, view.SelectedDifficulty);
            Assert.AreEqual("", Hud.HintText, "no line of key hints at the bottom");
            view.Select(0);
            Assert.LessOrEqual(view.BlurbText.Split(' ').Length, 4, $"the letter's line is a few words: {view.BlurbText}");
            Assert.IsTrue(view.Confirm());
            Assert.AreEqual('A', char.ToUpperInvariant(Player.Character.letter));
        }

        [UnityTest]
        public IEnumerator CharacterSelect_AWinOpensTheOAndHard_AWinAsTheOOpensTheT_AndItAlwaysComesBackOnNormal()
        {
            Records.MarkSigmaBeaten('A');
            Loop.EnterSelect();
            yield return null;
            CharacterSelectView view = Select;
            Assert.IsTrue(view.CardOpen(1), "the O is open");
            Assert.AreEqual("oO", view.CardGlyph(1));
            Assert.IsFalse(view.CardOpen(2), "the T isn't");
            Assert.AreEqual(Unlocks.Hint('T'), view.CardLabel(2));
            Assert.IsTrue(view.HardShown, "HARD shows");
            CollectionAssert.AreEqual(new[] { "NORMAL", "HARD" }, view.DifficultyLabels.ToArray());
            Assert.AreEqual(Difficulty.Regular, view.SelectedDifficulty, "it opens on the regular mode");
            view.StepDifficulty(1);
            Assert.AreEqual(Difficulty.Hard, view.SelectedDifficulty);
            view.StepDifficulty(1);
            Assert.AreEqual(Difficulty.Hard, view.SelectedDifficulty, "stops at HARD");

            // Back to the title and in again: NORMAL again (HARD isn't remembered).
            Loop.Restart();
            yield return Reloaded(Loop, RunState.Title, "the title again");
            Assert.AreEqual(Difficulty.Regular, Loop.Difficulty);
            Loop.EnterSelect();
            yield return null;
            view = Select;
            Assert.AreEqual(Difficulty.Regular, view.SelectedDifficulty, "the menu comes back on the regular mode");
            Assert.IsTrue(view.HardShown);

            // A win as the O: the T.
            Records.MarkSigmaBeaten('O');
            view.Refresh();
            Assert.IsTrue(view.CardOpen(2), "the T is open");
            Assert.AreEqual("tT", view.CardGlyph(2));
            view.Select(2);
            Assert.IsTrue(view.Confirm());
            Assert.AreEqual('T', char.ToUpperInvariant(Player.Character.letter));
        }

        // ---------- A run at each mode ----------

        [UnityTest]
        public IEnumerator TheRegularMode_StartsAsTheOldEasy_AndHardStartsHarder_TheHudSaysHard()
        {
            Records.MarkSigmaBeaten('A');
            Loop.EnterSelect();
            yield return null;
            Assert.IsTrue(Select.Confirm());
            Assert.AreEqual(Difficulty.Regular, Loop.Waves.Difficulty);
            yield return WaitUntil(() => Spawner.AliveCount > 0, 5f, "wave 1");
            Assert.AreEqual(DifficultyRules.Count(WavePlan.Size(0), Difficulty.Regular, 1), Spawner.WaveTotal, "the regular mode's wave 1");
            Assert.Less(Spawner.WaveTotal, WavePlan.Size(0), "fewer numbers than the plan (the old EASY)");
            EnemyController e = Spawner.Alive.First(x => x != null);
            Assert.AreEqual(WavePlan.HpMultiplier(0) * DifficultyRules.EasyHp, e.HpMultiplier, 1e-4f, "softer numbers");
            Assert.AreEqual(DifficultyRules.EasyDamage, Player.EnemyDamageMul, 1e-4f, "hits hurt less");
            StringAssert.DoesNotContain("NORMAL", Loop.Waves.WaveLabel(1), "the regular mode says nothing on the HUD");
            // Σ at the regular mode: almost the old HARD's.
            Assert.AreEqual(SigmaRules.MaxHp(SigmaScaling.Story) * DifficultyRules.SigmaHpMul(Difficulty.Regular, WavePlan.BossWave),
                SigmaRules.MaxHp(Loop.Waves.BossScalingFor(WavePlan.BossWave)), 1f);
            Assert.Greater(SigmaRules.MaxHp(Loop.Waves.BossScalingFor(WavePlan.BossWave)), SigmaRules.MaxHp(SigmaScaling.Story));

            // HARD.
            Loop.Restart();
            yield return Reloaded(Loop, RunState.Title, "the title again");
            Loop.OpeningPreview = false;
            Loop.Waves.PushesEnabled = false;
            Loop.EnterSelect();
            yield return null;
            Select.SetDifficulty(Difficulty.Hard);
            Assert.IsTrue(Select.Confirm());
            Assert.AreEqual(Difficulty.Hard, Loop.Waves.Difficulty);
            yield return WaitUntil(() => Spawner.AliveCount > 0, 5f, "wave 1");
            Assert.AreEqual(DifficultyRules.Count(WavePlan.Size(0), Difficulty.Hard, 1), Spawner.WaveTotal, "HARD's wave 1");
            Assert.GreaterOrEqual(Spawner.WaveTotal, WavePlan.Size(0));
            e = Spawner.Alive.First(x => x != null);
            Assert.AreEqual(WavePlan.HpMultiplier(0) * DifficultyRules.HpMul(Difficulty.Hard, 1), e.HpMultiplier, 1e-4f, "tougher numbers");
            Assert.AreEqual(DifficultyRules.DamageMul(Difficulty.Hard, 1), Player.EnemyDamageMul, 1e-4f, "hits hurt more");
            Assert.Greater(Player.EnemyDamageMul, 1.1f, "more than the old HARD's wave 1");
            StringAssert.Contains("HARD", Loop.Waves.WaveLabel(1), "HARD says so on the HUD");
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up);
            Assert.AreEqual(RunState.Lost, Loop.State);
            yield return null;
            StringAssert.Contains("HARD", Results.SubLine, "and on the end screen");
        }

        [UnityTest]
        public IEnumerator TheSandboxAndTheLab_PlayFlat_AndAreNeverLocked()
        {
            Loop.Difficulty = Difficulty.Hard;
            Loop.StartLab();
            yield return null;
            Assert.AreEqual(Difficulty.Flat, Loop.Waves.Difficulty, "the LAB is x1 everywhere");
            // L switches letter in the sandbox whatever is unlocked.
            Assert.IsFalse(Unlocks.Letter('O'));
            var tools = Object.FindFirstObjectByType<DebugTools>();
            tools.SwitchLetter();
            Assert.AreEqual('O', char.ToUpperInvariant(Player.Character.letter), "the LAB has every letter");
        }

        // ---------- The end screens ----------

        [UnityTest]
        public IEnumerator WinScreen_IsMostlyOneBigContinueInEndlessMode_WithASmallerRestartAndMainMenu_OnTheRight()
        {
            Loop.StartBossRun();
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("bold"));
            Loop.Waves.BossOutroSeconds = 0.2f;
            Loop.Boss.SkipIntro();
            yield return null;
            Loop.Boss.DebugKill();
            yield return WaitUntil(() => Loop.State == RunState.Won, 6f, "the win");
            yield return null;
            ResultsView r = Results;
            Assert.IsTrue(r.Visible);
            Assert.AreEqual(3, r.ButtonCount);
            Assert.AreEqual("CONTINUE IN ENDLESS MODE", r.ButtonLabel(0));
            Assert.AreEqual("RESTART", r.ButtonLabel(1));
            Assert.AreEqual("MAIN MENU", r.ButtonLabel(2));
            Assert.AreEqual(0, r.SelectedButton, "CONTINUE is the one selected");
            Rect big = ScreenRect(r.ButtonRect(0)), restart = ScreenRect(r.ButtonRect(1)), menu = ScreenRect(r.ButtonRect(2));
            Rect list = ScreenRect(r.ListRect);
            Assert.Greater(big.height, restart.height * 3f, "one big button");
            Assert.Greater(big.height, (restart.height + menu.height) * 1.5f, "the column is mostly it");
            Assert.AreEqual(restart.height, menu.height, 1f, "RESTART and MAIN MENU: the same, smaller");
            // (The screen is laid out for 16:9 / 16:10; a batch run's 4:3 window is narrower than its tiles row.)
            bool wide = Screen.width >= Screen.height * 1.59f;
            foreach (Rect b in new[] { big, restart, menu })
            {
                Assert.Greater(b.xMin, list.xMax, "the buttons are a column to the right of the lists");
                if (wide) Assert.Less(b.xMax, Screen.width, "on the screen");
                Assert.Greater(b.yMin, 0f);
            }
            Assert.Greater(big.yMin, restart.yMax, "RESTART under it");
            Assert.Greater(restart.yMin, menu.yMax, "MAIN MENU under that");
            // Keys still pick: right / Tab step down the column, and back round.
            r.SelectButton(1);
            Assert.AreEqual(1, r.SelectedButton);

            // CONTINUE carries the same run and build on.
            int money = Loop.Wallet.Money;
            Assert.IsTrue(r.Press(ResultsView.ContinueLabel));
            Assert.IsTrue(Loop.IsEndless && Loop.ContinuedInEndless);
            Assert.AreEqual(RunState.Draft, Loop.State);
            Assert.IsTrue(Loop.Upgrades.Owns("bold"), "the build carries on");
            Assert.GreaterOrEqual(Loop.Wallet.Money, money);

            // Endless's own end screen: RESTART and MAIN MENU.
            Loop.Waves.GetReadySeconds = 0.05f;
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.State == RunState.Running && Loop.Waves.CurrentWave == 11, 6f, "wave 11");
            Player.Damageable.GodMode = false;
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(99999, Team.Enemy, Vector2.up);
            Assert.AreEqual(RunState.Lost, Loop.State);
            yield return null;
            CollectionAssert.AreEqual(new[] { "RESTART", "MAIN MENU" }, new[] { r.ButtonLabel(0), r.ButtonLabel(1) });
            Assert.AreEqual(2, r.ButtonCount);
        }

        [UnityTest]
        public IEnumerator LossScreen_HasRestartAndMainMenu_RestartKeepsTheLetterAndTheMode_MainMenuGoesBackToNormal()
        {
            Records.MarkSigmaBeaten('A');
            Player.SetCharacter(Loop.Roster.entries[1].character);
            Loop.Difficulty = Difficulty.Hard;
            Loop.StartRun();
            yield return null;
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up);
            Assert.AreEqual(RunState.Lost, Loop.State);
            yield return null;
            ResultsView r = Results;
            Assert.AreEqual(2, r.ButtonCount, "no CONTINUE on a loss");
            Assert.AreEqual("RESTART", r.ButtonLabel(0));
            Assert.AreEqual("MAIN MENU", r.ButtonLabel(1));
            Assert.Greater(ScreenRect(r.ButtonRect(0)).xMin, ScreenRect(r.ListRect).xMax, "in the right-hand column");
            Assert.Greater(ScreenRect(r.ButtonRect(0)).yMin, ScreenRect(r.ButtonRect(1)).yMax);

            // RESTART: a fresh run, the same letter, the same mode.
            GameLoop old = Loop;
            Assert.IsTrue(r.Press(ResultsView.RestartLabel));
            // 2026-11-30: RESTART goes to PICK A LETTER (the letter and the mode still chosen), and the run starts from there.
            yield return Reloaded(old, RunState.Select, "PICK A LETTER");
            Assert.IsTrue(Loop.StartedFromRetry);
            Assert.AreEqual('O', char.ToUpperInvariant(Player.Character.letter), "the same letter");
            Assert.AreEqual(Difficulty.Hard, Loop.Difficulty, "the same mode");
            Loop.StartRun();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 4f, "a new run (its START WAVE)");
            Assert.AreEqual(Difficulty.Hard, Loop.Waves.Difficulty, "the same mode");
            Assert.AreEqual(0, Loop.Upgrades.Picks, "a new build");

            // MAIN MENU from the next end screen: the title, and the select screen is back on NORMAL.
            Assert.IsTrue(Loop.StartNextWave());
            yield return WaitUntil(() => Loop.State == RunState.Running, 4f, "the wave");
            yield return null;
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up);
            yield return null;
            old = Loop;
            Assert.IsTrue(Results.Press(ResultsView.MenuLabel));
            yield return Reloaded(old, RunState.Title, "the title");
            Loop.EnterSelect();
            yield return null;
            Assert.AreEqual(Difficulty.Regular, Select.SelectedDifficulty);
        }
    }
}
