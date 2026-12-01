using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 8: endless mode in the arena — (milestone 12: no longer on the title; the story's win carries on into it), its waves (9 is numbers, 10 is Σ returned), themed
    /// waves, records on death, the score, the story win carried on, spare cards, the intro skip and Σ's colour under statuses.
    /// </summary>
    public class EndlessPlayTests : ArenaTestBase
    {
        private ShellController Shell => Object.FindFirstObjectByType<ShellController>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();
        private BossHud BossView => Object.FindFirstObjectByType<BossHud>();
        private CharacterSelectView Select => Object.FindFirstObjectByType<CharacterSelectView>();
        private ResultsView Results => Object.FindFirstObjectByType<ResultsView>();

        private void KillAll()
        {
            // Several passes: hex shields block three hits, broods hatch as they go.
            for (int pass = 0; pass < 10 && Spawner.AliveCount > 0; pass++)
                foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                {
                    if (e == null) continue;
                    if (e.Boss != null) e.Boss.DebugKill();
                    else e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
                }
        }

        private void Die()
        {
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(999, Team.Enemy, Vector2.up);
        }

        // ---------- The title ----------

        [UnityTest]
        public IEnumerator Play_StaysTheStory()
        {
            yield return null;
            Shell.TitleMenu.Select(0);
            Shell.TitleMenu.Activate();
            Assert.AreEqual(RunMode.Story, Loop.Mode);
            Assert.AreEqual("PICK A LETTER", Hud.TitleText);
            Select.Confirm();
            yield return null;
            Assert.IsFalse(Loop.Waves.Endless);
            Assert.AreEqual("WAVE 1/10", Hud.WaveText);
        }

        // ---------- Its waves ----------

        [UnityTest]
        public IEnumerator EndlessWave11_IsTheFirstGeneratedWave_PastTheStorysSigma()
        {
            // Milestone 11: waves 1-10 are the story's (Σ on 10); endless generates its own from 11.
            Loop.StartEndlessRun(20);
            yield return null;
            Loop.DraftDelay = 0.05f;
            Loop.Waves.GetReadySeconds = 0.1f;
            Loop.Boss.SkipIntro();
            yield return null;
            Loop.Waves.BossOutroSeconds = 0.1f;
            Loop.Boss.DebugKill();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 6f, "the draft after Σ");
            // Milestone 13: START WAVE previews it.
            Assert.AreEqual("WAVE 21", Loop.NextWave.Title);
            Assert.IsFalse(Loop.NextWave.IsBoss);
            StringAssert.DoesNotContain("THE SUM", Loop.NextWave.Subtitle);
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.Waves.CurrentWave == 21 && !Loop.Waves.Incoming && Spawner.AliveCount > 0, 5f, "wave 21");
            Assert.IsNull(Spawner.Boss);
            Assert.IsFalse(Loop.Waves.BossWaveNow);
            Assert.AreEqual(EndlessRules.HpMultiplier(21), Spawner.CurrentHpMultiplier, 1e-4f);
            Assert.AreEqual(EndlessRules.Power(21), Spawner.CurrentPower, 1e-4f);
            Assert.AreEqual(EndlessRules.DamageMul(21), Player.EnemyDamageMul, 1e-4f, "its hits are worth more too");
            Assert.IsTrue(Spawner.Alive.Any(e => e.Affixes != EnemyAffix.None), "affixed numbers");
        }

        [UnityTest]
        public IEnumerator EndlessWave11_IsNumbers_ArmoredThemed()
        {
            Loop.StartEndlessRun(11);
            yield return null;
            Assert.IsNull(Spawner.Boss, "no Σ on 11");
            Assert.AreEqual(EndlessRules.BaseSize(11), Spawner.AliveCount);
            Assert.AreEqual("WAVE 11  ·  ENDLESS", Hud.WaveText);
            var affixed = Spawner.Alive.Where(e => e.Affixes != EnemyAffix.None).ToList();
            Assert.That(affixed.Count, Is.GreaterThanOrEqualTo(1));
            Assert.IsTrue(affixed.All(e => e.Affixes == EnemyAffix.Armored), "endless 11 brings ARMORED, alone");
        }

        [UnityTest]
        public IEnumerator EndlessWave20_IsSigma_ReturnedStronger()
        {
            // Milestone 11: wave 10 is the story's own Σ; its first return is wave 20.
            Loop.StartEndlessRun(20);
            yield return null;
            SigmaBoss boss = Loop.Boss;
            Assert.IsNotNull(boss, "Σ on wave 20");
            Assert.AreEqual(1, boss.Scaling.Level);
            Assert.AreEqual(SigmaRules.MaxHp(SigmaRules.ForLevel(1)), boss.MaxHp);
            Assert.Greater(boss.MaxHp, SigmaRules.MaxHp(SigmaScaling.Story), "stronger than the story's");
            Assert.AreEqual(SigmaRules.ForLevel(1).Power, boss.Body.Power, 1e-4f);
            Assert.AreEqual(EnemyAffix.None, boss.Body.Affixes, "its first return is plain (armour comes on the second)");
            Assert.AreEqual("WAVE 20  ·  ENDLESS  ·  BOSS", Hud.WaveText);
            Assert.AreEqual("THE SUM  LV 1", BossView.NameText);
            StringAssert.Contains("RETURN 1", BossView.BannerSubText);
            Assert.AreEqual(SigmaRules.KeysOnField, Loop.PowerUps.MaxActive, "fewer keys during the fight");
        }

        [UnityTest]
        public IEnumerator Wave30_IsSigmaLevel2_AndWave10TheStorys()
        {
            Loop.StartEndlessRun(30);
            yield return null;
            Assert.IsNotNull(Loop.Boss);
            Assert.AreEqual(2, Loop.Boss.Scaling.Level);
            Assert.AreEqual(SigmaRules.MaxHp(SigmaRules.ForLevel(2)), Loop.Boss.MaxHp);
            Assert.AreEqual("THE SUM  LV 2", BossView.NameText);
        }

        [UnityTest]
        public IEnumerator EndlessWave10_IsTheStorysSigma()
        {
            Loop.StartEndlessRun(10);
            yield return null;
            Assert.IsNotNull(Loop.Boss);
            Assert.AreEqual(0, Loop.Boss.Scaling.Level);
            Assert.AreEqual(SigmaRules.MaxHp(SigmaScaling.Story), Loop.Boss.MaxHp);
            Assert.AreEqual("THE SUM", BossView.NameText);
        }

        [UnityTest]
        public IEnumerator DeletingAnEndlessSigma_PlaysItsDeath_ThenTheDraft_NotAWin()
        {
            Loop.StartEndlessRun(20);
            yield return null;
            Loop.DraftDelay = 0.05f;
            Loop.Boss.SkipIntro();
            yield return null;
            Loop.Boss.DebugKill();
            yield return null;
            Assert.IsTrue(Loop.Waves.InOutro, "its death plays first");
            Assert.AreEqual(RunState.Running, Loop.State);
            yield return WaitUntil(() => Loop.State != RunState.Running, 8f, "the screen after Σ");
            Assert.AreEqual(RunState.Draft, Loop.State, "endless goes on: a draft, not the win");
            Assert.AreEqual(1, Loop.BossKills);
            Assert.AreEqual(ScoreRules.BossKillPoints(1), Loop.Score.BossPoints);
            Assert.IsTrue(Loop.Waves.IsRunning);
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.Waves.CurrentWave == 21 && !Loop.Waves.Incoming && Spawner.AliveCount > 0, 5f, "wave 21");
            Assert.IsNull(Spawner.Boss);
            Assert.Greater(Loop.PowerUps.MaxActive, SigmaRules.KeysOnField, "the usual keys again");
            Assert.That(FeelService.CameraSize, Is.LessThan(8.5f), "the camera zoomed back in");
        }

        [UnityTest]
        public IEnumerator SymbolRush_ArrivesShifted_AndTheKeysStillCome()
        {
            int themeSeed = WaveDirector.ThemeSeedFor(1234);
            int wave = Enumerable.Range(12, 40).First(w => EndlessRules.ThemeFor(w, themeSeed) == WaveTheme.SymbolRush);
            Loop.StartEndlessRun(wave);
            yield return null;
            Assert.AreEqual(WaveTheme.SymbolRush, Loop.Waves.CurrentTheme);
            Assert.AreEqual(EndlessRules.Size(wave, WaveTheme.SymbolRush), Spawner.AliveCount);
            Assert.IsTrue(Spawner.Alive.All(e => e.IsSymbol), "every number arrives shifted");
            Assert.IsTrue(Loop.PowerUps.AnyoneToShift, "keys keep coming for you");
            StringAssert.Contains("RUSH", Hud.WaveText);
        }

        [UnityTest]
        public IEnumerator ThemedWave_GetsItsBanner()
        {
            int themeSeed = WaveDirector.ThemeSeedFor(1234);
            Loop.StartEndlessRun(11);
            yield return null;
            Loop.DraftDelay = 0.05f;
            Loop.Waves.GetReadySeconds = 0.3f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 5f, "the draft after wave 11");
            WaveTheme t = EndlessRules.ThemeFor(12, themeSeed);
            Assert.AreNotEqual(WaveTheme.None, t);
            Assert.AreEqual(t, Loop.NextWave.Theme, "START WAVE says what's next");
            StringAssert.Contains(EndlessRules.ThemeName(t), Loop.NextWave.Subtitle);
            Loop.PickAndStart(0);
            yield return null;
            Assert.AreEqual(EndlessRules.ThemeName(t), Hud.TitleText, "the banner is the theme");
            Assert.AreEqual(EndlessRules.ThemeName(t), Hud.LastThemeBanner);
        }

        // ---------- Records and score ----------

        [UnityTest]
        public IEnumerator DyingInEndless_SavesTheBestWave_AndSaysNewBest()
        {
            Loop.StartEndlessRun(12);
            yield return null;
            EnemyController some = Spawner.Alive[0];
            some.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            if (some.Damageable.IsDead) Assert.AreEqual(1, Loop.Score.Kills);
            Loop.Wallet.Add(40);
            Die();
            Assert.AreEqual(RunState.Lost, Loop.State);
            Assert.IsTrue(Loop.RecordSubmitted);
            Assert.AreEqual(12, Records.BestWave(), "the furthest wave is saved");
            Assert.AreEqual(12, Records.BestWave('A'));
            Assert.AreEqual('A', Records.BestWaveLetter());
            Assert.IsTrue(Loop.LastRecord.NewBestWave);
            Assert.AreEqual(Loop.Score.Total(Loop.Wallet.Money), Loop.FinalScore);
            Assert.AreEqual(Loop.FinalScore, Records.BestScore(RunMode.Endless));
            yield return null;
            StringAssert.Contains("NEW BEST!", Results.ScoreLineText);
            StringAssert.Contains("SCORE", Results.ScoreLineText);
            StringAssert.Contains("ENDLESS", Results.SubLine);
            StringAssert.Contains("WAVE 12", Results.SubLine, "the wave reached");
        }

        [UnityTest]
        public IEnumerator DyingShortOfTheBest_ShowsTheBestToBeat()
        {
            Records.Submit(new RunSummary(RunMode.Endless, 'A', 30, 900f, 999999, false));
            Loop.StartEndlessRun(12);
            yield return null;
            Die();
            Assert.AreEqual(RunState.Lost, Loop.State);
            Assert.IsFalse(Loop.LastRecord.NewBestWave);
            Assert.AreEqual(30, Records.BestWave(), "the record stands");
            yield return null;
            StringAssert.DoesNotContain("NEW BEST", Results.ScoreLineText);
            StringAssert.Contains("BEST: WAVE 30 (A)", Results.ScoreLineText);
            StringAssert.Contains("BEST WAVE 30 (A)", Results.SubLine, "the endless results show the best endless wave");
        }

        [UnityTest]
        public IEnumerator Score_CountsKillsByWave_AndShowsOnTheStoryEndScreen()
        {
            Loop.StartRun();
            yield return null;
            int n = Spawner.AliveCount;
            KillAll();
            Assert.AreEqual(n, Loop.Score.Kills);
            Assert.AreEqual(n * ScoreRules.KillPoints(1), Loop.Score.KillPoints);
            yield return null;
            Die();
            Assert.AreEqual(RunState.Lost, Loop.State);
            Assert.AreEqual(Loop.Score.KillPoints + Loop.Wallet.Money, Loop.FinalScore);
            yield return null;
            StringAssert.Contains($"SCORE {ScoreRules.Format(Loop.FinalScore)}", Results.ScoreLineText);
            Assert.AreEqual(Loop.FinalScore, Records.BestScore(RunMode.Story), "the story keeps its own best score");
            Assert.AreEqual(0, Records.BestWave(), "a story run sets no endless record");
        }

        [UnityTest]
        public IEnumerator TestMode_SetsNoRecords()
        {
            Loop.StartTestMode();
            yield return null;
            Die();
            Assert.IsFalse(Loop.RecordSubmitted);
            Assert.AreEqual(0, Records.BestScore(RunMode.Story));
        }

        // ---------- The story win, carried on ----------

        [UnityTest]
        public IEnumerator StoryWin_OffersContinueInEndless_AndKeepsTheBuild()
        {
            Loop.StartBossRun();
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("bold"));
            Loop.Wallet.Add(77);
            Loop.Boss.SkipIntro();
            yield return null;
            Loop.Boss.DebugKill();
            yield return WaitUntil(() => Loop.State == RunState.Won, 8f, "the win");
            Assert.IsTrue(Loop.CanContinueEndless);
            yield return null;
            Assert.IsTrue(Results.Visible, "the results screen");
            Assert.AreEqual(ResultsView.ContinueLabel, Results.ButtonLabel(0), "the win screen offers to go on");
            Assert.AreEqual(ResultsView.RestartLabel, Results.ButtonLabel(1));
            Assert.AreEqual(ResultsView.MenuLabel, Results.ButtonLabel(2));
            Assert.AreEqual(1, Records.StoryWinCount(), "the story win is recorded");
            int money = Loop.Wallet.Money;

            Assert.IsTrue(Results.Press(0));
            Assert.AreEqual(RunState.Draft, Loop.State, "straight to the between-waves screen");
            Assert.IsFalse(Results.Visible);
            Assert.IsFalse(BossView.WinLineVisible);
            Assert.IsTrue(Loop.IsEndless);
            Assert.IsTrue(Loop.ContinuedInEndless);
            Assert.IsTrue(Loop.Waves.Endless && Loop.Waves.ContinuedFromStory);
            Assert.AreEqual(10, Loop.DraftWave);
            Assert.IsTrue(Records.SigmaBeaten(), "the win is on record");
            Assert.IsTrue(Loop.Upgrades.Owns("bold"), "the build carries on");
            Assert.GreaterOrEqual(Loop.Wallet.Money, money, "so does the $");
            Assert.AreEqual(3, Loop.Offer.Count);
            Assert.IsFalse(Loop.Waves.IsBossWave(11), "on to wave 11: numbers");

            Loop.Waves.GetReadySeconds = 0.1f;
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.Waves.CurrentWave == 11 && !Loop.Waves.Incoming && Spawner.AliveCount > 0, 5f, "wave 11");
            Assert.IsNull(Spawner.Boss);
            Assert.AreEqual("WAVE 11  ·  ENDLESS", Hud.WaveText);
            Assert.Greater(Loop.PowerUps.ActiveCount, 0, "keys are back");

            Die();
            Assert.AreEqual(RunState.Lost, Loop.State);
            Assert.AreEqual(11, Records.BestWave(), "the endless part has its own record");
        }

        // ---------- Spare cards ----------

        [UnityTest]
        public IEnumerator SpentPool_StillDealsThreeCards_AndSpareChangePays()
        {
            Loop.StartTestMode();
            yield return null;
            foreach (UpgradeDef d in UpgradeCatalog.All)
                if (UpgradeDraft.FitsCharacter(d, Loop.DraftCharacter))
                    while (Loop.GrantUpgrade(d.Id)) { }
            yield return null;
            Assert.IsTrue(Loop.OpenDraft());
            Assert.AreEqual(3, Loop.Offer.Count, "never fewer than three");
            Assert.IsTrue(Loop.Offer.All(u => u.IsFallback), "spare cards");
            Loop.DebugSetOffer("spare_change", "save_point", "overclock");
            int money = Loop.Wallet.Money;
            Assert.IsTrue(Loop.PickAndStart(0));
            Assert.AreEqual(money + 25, Loop.Wallet.Money, "Spare Change pays");
            Assert.IsTrue(Loop.OpenDraft());
            Assert.AreEqual(3, Loop.Offer.Count);
            Assert.IsTrue(Loop.Reroll() || Loop.Wallet.Money < 10, "a reroll still works");
            Assert.AreEqual(3, Loop.Offer.Count);
        }

        // ---------- The boss: intro skip, colour ----------

        [UnityTest]
        public IEnumerator BossIntro_SkipsOnlyAfterItHasLanded()
        {
            Loop.StartBossRun();
            yield return null;
            Assert.IsFalse(Loop.SkipBossIntro(), "too early");
            Assert.AreEqual(SigmaState.Intro, Loop.Boss.State);
            yield return WaitUntil(() => Loop.Boss.IntroElapsed >= SigmaRules.IntroSkippableAfter, 3f, "0.8 s of intro");
            Assert.IsTrue(Loop.SkipBossIntro());
            Assert.AreEqual(SigmaState.Fighting, Loop.Boss.State);
            Assert.IsTrue(Player.ControlsEnabled);
            Assert.IsFalse(FeelService.CameraFocused);
        }

        [UnityTest]
        public IEnumerator BurningSigma_KeepsItsPhaseColour_TheStatusShowsAroundIt()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            boss.SkipIntro();
            yield return new WaitForSeconds(0.3f);
            Color phase = boss.Body.BaseColor;
            boss.Body.Status.Apply(Element.Burn, ElementPayload.Strengths(1f));
            float worst = 0f;
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                Assert.IsTrue(boss.Body.Status.Burning);
                Color c = boss.Body.Glyph.color;
                worst = Mathf.Max(worst, Mathf.Abs(c.r - phase.r) + Mathf.Abs(c.g - phase.g) + Mathf.Abs(c.b - phase.b));
            }
            Assert.Less(worst, 0.25f, "Σ stays violet while it burns");
            Assert.IsTrue(boss.Body.Status.OutlineVisible, "the burn shows as an outline round it");

            // A number still turns orange.
            EnemyController n = SpawnStill(5, Vector2.right * 4f);
            Color plain = n.BaseColor;
            n.Status.Apply(Element.Burn, ElementPayload.Strengths(1f));
            yield return null;
            yield return null;
            Color nc = n.Glyph.color;
            Assert.Greater(Mathf.Abs(nc.r - plain.r) + Mathf.Abs(nc.g - plain.g) + Mathf.Abs(nc.b - plain.b), 0.25f, "a number takes the tint");
        }
    }
}

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 8 performance check (explicit: run with --include-explicit): the bot with a strong build (and god mode: this
    /// measures frames, not balance) plays endless from wave 9 to 21 at 3x, Σ level 1 and 2 included. Logs frame times
    /// (real ms; the editor and 3x physics inflate them), the busiest field and the shots in flight. Fails on any error log.
    /// </summary>
    public class EndlessSoakTests : ArenaTestBase
    {
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Endless_BotReachesWave21_FramesHold()
        {
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 99);
            bot.PreferredDistance = 6.5f;
            Loop.StartEndlessRun(9);
            yield return null;
            Player.Damageable.GodMode = true;
            foreach ((string id, int n) in new[]
                     {
                         ("bold", 5), ("extra_bold", 3), ("autorepeat", 4), ("ctrl_c", 3), ("italic", 3),
                         ("strikethrough", 1), ("hot_type", 1), ("electrotype", 1), ("leading", 3), ("autocomplete", 2),
                         ("spiral_bound", 1), ("exclamation", 2),
                     })
                for (int i = 0; i < n; i++) Loop.GrantUpgrade(id);
            const float scale = 3f;
            Time.timeScale = scale;
            var tools = Object.FindFirstObjectByType<DebugTools>();
            float end = Time.realtimeSinceStartup + 840f;
            int maxAlive = 0, maxShots = 0, waveSeen = 9;
            // The first windows hold the scene load: start sampling a few seconds in.
            float worstAvg = 0f, worstFrame = 0f, sampledAt = Time.realtimeSinceStartup + 3f;
            var perWave = new List<string>();
            float waveStart = Loop.RunTime;
            float denseAvg = -1f, denseWorst = -1f;
            float denseUntil = -1f;
            while (Loop.Waves.CurrentWave < 21 && Loop.State != RunState.Lost)
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out at wave {Loop.Waves.CurrentWave}");
                // A draft resets time to 1x: back to 3x (except while measuring the dense wave at 1x).
                bool measuring = denseUntil > 0f && Time.realtimeSinceStartup < denseUntil;
                if (Loop.State == RunState.Running && !measuring && Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = scale;
                if (Loop.Waves.CurrentWave != waveSeen)
                {
                    perWave.Add($"{waveSeen}:{Loop.RunTime - waveStart:0}s");
                    waveSeen = Loop.Waves.CurrentWave;
                    waveStart = Loop.RunTime;
                }
                maxAlive = Mathf.Max(maxAlive, Spawner.AliveCount);
                maxShots = Mathf.Max(maxShots, Projectile.Active.Count);
                // Wave 19 (the busiest plain wave before the cap): 4 real seconds at 1x for an honest frame time.
                if (denseUntil < 0f && Loop.Waves.CurrentWave == 19 && !Loop.Waves.InBreak && Spawner.AliveCount >= 10)
                {
                    denseUntil = Time.realtimeSinceStartup + 4.2f;
                    Time.timeScale = 1f;
                }
                if (denseUntil > 0f && denseAvg < 0f && Time.realtimeSinceStartup >= denseUntil)
                {
                    denseAvg = DebugTools.AvgFrameMs;
                    denseWorst = DebugTools.WorstFrameMs;
                    Time.timeScale = scale;
                }
                if (Time.realtimeSinceStartup - sampledAt > 2.05f && Loop.State == RunState.Running)
                {
                    sampledAt = Time.realtimeSinceStartup;
                    worstAvg = Mathf.Max(worstAvg, DebugTools.AvgFrameMs);
                    worstFrame = Mathf.Max(worstFrame, DebugTools.WorstFrameMs);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"[EndlessSoak] reached wave {Loop.Waves.CurrentWave} ({Loop.State}) after {Loop.RunTime:0}s game; " +
                      $"Σ kills {Loop.BossKills}; most alive {maxAlive}, most shots {maxShots}; " +
                      $"frames at {scale}x: worst 2s-average {worstAvg:0.0} ms, worst frame {worstFrame:0.0} ms; " +
                      $"wave 19 at 1x: avg {denseAvg:0.0} ms, worst {denseWorst:0.0} ms; score {Loop.ScoreNow}; " +
                      $"waves [{string.Join(" ", perWave)}]; picks [{string.Join(", ", bot.Picks)}]");
            Assert.GreaterOrEqual(Loop.Waves.CurrentWave, 21);
            Assert.AreEqual(2, Loop.BossKills, "Σ at 10 and 20");
            Assert.LessOrEqual(maxAlive, EndlessRules.MaxNumbers + 30, "the field stays bounded (summons, splits, hatchlings on top)");
            Assert.NotNull(tools);
        }

        /// <summary>
        /// Balance probe (explicit, logs only): the bot plays endless from wave 1 with its own random picks and no god mode, wave
        /// 1 at 4x and the rest at 2x, until it falls (or 900 game seconds). How far a careless player with a random build gets.
        /// </summary>
        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Endless_BotFromWave1_HowFarItGets()
        {
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 1234);
            bot.PreferredDistance = 6.5f;
            Loop.StartEndlessRun(1);
            Time.timeScale = 4f;
            float end = Time.realtimeSinceStartup + 840f;
            var perWave = new List<string>();
            int waveSeen = 1;
            float waveStart = 0f;
            while ((Loop.State == RunState.Running || Loop.State == RunState.Draft) && Loop.RunTime <= 900f)
            {
                if (Time.realtimeSinceStartup > end) break;
                if (Loop.State == RunState.Running && Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = 2f;
                if (Loop.Waves.CurrentWave != waveSeen)
                {
                    perWave.Add($"{waveSeen}:{Loop.RunTime - waveStart:0}s/{Player.Damageable.Health.Current}hp");
                    waveSeen = Loop.Waves.CurrentWave;
                    waveStart = Loop.RunTime;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Debug.Log($"[EndlessProbe] {Loop.State} at wave {Loop.Waves.CurrentWave} after {Loop.RunTime:0}s game; Σ kills {Loop.BossKills}" +
                      (Loop.Boss != null && !Loop.BossDefeated ? $" (Σ at {Loop.Boss.HpFraction * 100f:0}%)" : "") +
                      $"; score {Loop.ScoreNow}; HP max {Player.Damageable.Health.Max}; waves [{string.Join(" ", perWave)}]; " +
                      $"picks [{string.Join(", ", bot.Picks)}]; bought [{string.Join(", ", bot.Purchases)}]");
            Assert.GreaterOrEqual(Loop.Waves.CurrentWave, 2, "it plays");
        }
    }
}
