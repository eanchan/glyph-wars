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

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 9 (balance + trim) in the arena: the build beside the pause menu, the per-wave LEFT counter (brood eggs
    /// counted up front), a volatile blast after the wave spares you, simultaneous affix intros collapse into one toast, Σ
    /// braces against CAPS LOCK, armour glances small hits, R after an endless death goes again, RESET RECORDS asks first.
    /// </summary>
    public class BalancePlayTests : ArenaTestBase
    {
        private Hud Hud => Object.FindFirstObjectByType<Hud>();
        private BuildView Build => Object.FindFirstObjectByType<BuildView>();
        private BossHud BossView => Object.FindFirstObjectByType<BossHud>();
        private ShellController Shell => Object.FindFirstObjectByType<ShellController>();

        private void KillAll()
        {
            for (int pass = 0; pass < 10 && Spawner.AliveCount > 0; pass++)
                foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                    if (e != null) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
        }

        // ---------- The build in the pause menu ----------

        [UnityTest]
        public IEnumerator PauseMenu_ShowsTheBuild_CombosFirst_WithStacksAndStats()
        {
            Loop.StartRun();
            yield return null;
            foreach (string id in new[] { "bold", "hot_type", "bold", "page_break", "firestorm", "ctrl_c", "exclamation" })
                Assert.IsTrue(Loop.GrantUpgrade(id), id);
            Assert.IsFalse(Build.Visible, "not while playing");
            Loop.Pause();
            yield return null;
            Assert.IsTrue(Build.Visible, "the build sits beside the pause menu");
            Assert.AreEqual(6, Build.Listed, "distinct upgrades");
            Assert.AreEqual(1, Build.CombosListed);
            string[] lines = Build.OwnedText.Split('\n').Where(l => l.Length > 0).ToArray();
            StringAssert.Contains("* FIRESTORM", lines[0], "combos first, in gold");
            StringAssert.Contains(ColorUtility.ToHtmlStringRGB(Palette.Combo), lines[0]);
            StringAssert.Contains("Bold", lines[1], "then in pick order");
            StringAssert.Contains("x2", lines[1], "with stacks");
            // Milestone 24: no rarity colours. Each name wears its family's colour (lifted toward white to read as text).
            UpgradeDef pageBreak = UpgradeCatalog.Get("page_break");
            StringAssert.Contains(ColorUtility.ToHtmlStringRGB(Color.Lerp(Palette.ForFamily(UpgradeFamilies.Of(pageBreak)), Palette.Text, 0.35f)),
                Build.OwnedText, "Page Break in its family's colour");
            StringAssert.DoesNotContain(ColorUtility.ToHtmlStringRGB(Palette.ForTier(2)), Build.OwnedText, "not the old rare cyan");
            StringAssert.Contains("7 PICKS", Build.OwnedHeader);
            StringAssert.Contains("1 COMBO", Build.OwnedHeader);
            string stats = Build.StatsText;
            StringAssert.Contains("DAMAGE 1.4 a hit", stats, "Bold at level 2: x1.375 on the pellet (milestone 27)");
            StringAssert.Contains("FIRE RATE x1", stats);
            StringAssert.Contains("SHOTS 2 a volley", stats, "Ctrl+C");
            StringAssert.Contains("CRIT 10%", stats);
            StringAssert.Contains($"MAX HP {Player.Damageable.Health.Max}", stats);
            StringAssert.Contains($"$ {Loop.Wallet.Money}", stats);
            StringAssert.Contains("BURN", stats);
            Loop.Resume();
            yield return null;
            Assert.IsFalse(Build.Visible, "gone when the run resumes");
        }

        [UnityTest]
        public IEnumerator PauseOverTheDraft_ShowsTheBuild_AndTheDraftLineIsColoured()
        {
            Loop.StartRun();
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("dingbats"));
            Loop.DraftDelay = 0.05f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "the draft");
            Loop.Pause();
            yield return null;
            Assert.IsTrue(Build.Visible);
            StringAssert.Contains("Dingbats", Build.OwnedText);
            StringAssert.Contains("DAGGERS 2", Build.StatsText);
            Loop.Resume();
            yield return null;
            Assert.AreEqual(RunState.Draft, Loop.State);
            Assert.IsFalse(Build.Visible);
        }

        // ---------- LEFT: per wave ----------

        [UnityTest]
        public IEnumerator LeftCounter_IsPerWave_NotARunningTotal()
        {
            Loop.StartRun();
            yield return null;
            int first = Spawner.AliveCount;
            Assert.AreEqual(WavePlan.Size(0), first);
            Assert.AreEqual($"LEFT {first}", Hud.EnemiesText, "M13: one number, what's left");
            Spawner.Alive[0].Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return null;
            Assert.AreEqual($"LEFT {first - 1}", Hud.EnemiesText);
            Loop.DraftDelay = 0.05f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "the draft");
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.Waves.CurrentWave == 2 && !Loop.Waves.InBreak && Spawner.AliveCount > 0, 4f, "wave 2");
            yield return null;
            int second = Spawner.AliveCount;
            Assert.AreEqual($"LEFT {second}", Hud.EnemiesText, "wave 2 counts its own numbers");
            Assert.AreEqual(first + second, Loop.EnemiesTotal, "the run's total is still kept (the end screen's 'deleted')");
        }

        [UnityTest]
        public IEnumerator LeftCounter_CountsABroodsEggs_FromTheStart()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Spawner.BeginWaveCount();
            EnemyController brood = Spawner.SpawnEnemy(6, PlayerPos + Vector2.right * 6f, -1, EnemyAffix.Brood);
            Spawner.SpawnEnemy(3, PlayerPos + Vector2.left * 6f);
            yield return null;
            Assert.AreEqual(4, Loop.WaveTotal, "a brood counts as itself and its two eggs");
            Assert.AreEqual(4, Loop.WaveLeft);
            Assert.AreEqual("LEFT 4", Hud.EnemiesText);
            brood.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return null;
            Assert.AreEqual(3, Spawner.AliveCount, "two hatchlings and the 3");
            Assert.AreEqual(4, Loop.WaveTotal, "the total doesn't grow when it hatches");
            Assert.AreEqual(3, Loop.WaveLeft);
            Assert.AreEqual("LEFT 3", Hud.EnemiesText);
        }

        // ---------- A volatile blast after the wave ----------

        [UnityTest]
        public IEnumerator VolatileBlast_AfterTheLastNumber_SparesYou()
        {
            Loop.StartRun();
            yield return null;
            Loop.DraftDelay = 2f; // the blast goes off during the CLEAR moment
            EnemyController v = Spawner.SpawnEnemy(4, PlayerPos + Vector2.right * 1.2f, -1, EnemyAffix.Volatile);
            v.Pattern = new HoldStill();
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != v) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            Assert.AreEqual(1, Spawner.AliveCount);
            Player.Damageable.ApplyDamage(3, Team.Enemy, Vector2.up);
            Player.Damageable.EndInvulnerability();
            int blasts = VolatileBlast.Count, hits = VolatileBlast.PlayerHits;
            v.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return null;
            Assert.IsTrue(Loop.Waves.InBreak, "the wave is cleared (and the heal is in)");
            int healed = Player.Damageable.Health.Current;
            yield return WaitUntil(() => VolatileBlast.Count > blasts, 2f, "the blast");
            yield return null;
            Assert.AreEqual(hits, VolatileBlast.PlayerHits, "it didn't hit you");
            Assert.AreEqual(healed, Player.Damageable.Health.Current, "no HP lost after the heal");
        }

        // ---------- Affix intros ----------

        [UnityTest]
        public IEnumerator ManyNewAffixesAtOnce_CollapseIntoOneSummaryToast()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Spawner.SpawnEnemy(4, PlayerPos + Vector2.right * 6f, -1, EnemyAffix.Frost | EnemyAffix.Swift);
            Spawner.SpawnEnemy(5, PlayerPos + Vector2.left * 6f, -1, EnemyAffix.Armored | EnemyAffix.Shielded);
            yield return null;
            Assert.AreEqual(1, Hud.AffixSummaryToasts, "four new at once: one toast");
            Assert.AreEqual(1, Hud.AffixToastsVisible);
            Assert.AreEqual(0, Hud.AffixToastsQueued, "nothing waits in a queue");
            // Milestone 11: names only, no "NEW:" and no explanation.
            StringAssert.Contains("FROST", Hud.AffixToastText);
            StringAssert.Contains("SHIELDED", Hud.AffixToastText);
            // One more on its own later: its own toast, as before.
            Spawner.SpawnEnemy(6, PlayerPos + Vector2.up * 6f, -1, EnemyAffix.Volatile);
            yield return null;
            Assert.AreEqual("VOLATILE", Hud.AffixToastText);
            Assert.AreEqual(1, Hud.AffixSummaryToasts);
        }

        [UnityTest]
        public IEnumerator ALateEndlessStart_IntroducesEveryAffixInOneToast()
        {
            Loop.StartEndlessRun(25);
            yield return null;
            yield return null;
            Assert.That(AffixRules.Count(Loop.AffixesSeen), Is.GreaterThan(2));
            Assert.AreEqual(1, Hud.AffixSummaryToasts);
            Assert.AreEqual(0, Hud.AffixToastsQueued, "no 18 s of toasts queued up");
        }

        // ---------- Σ braces against CAPS LOCK ----------

        [UnityTest]
        public IEnumerator Sigma_TakesCapsLockHitsInFull_NoMoreBracing()
        {
            // Milestone 11: the designer didn't like Σ bracing (x0.25) against CAPS LOCK; CAPS LOCK is shorter instead.
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            boss.SkipIntro();
            yield return null;
            Assert.AreEqual(SigmaState.Fighting, boss.State);
            int hp = boss.Hp;
            boss.Body.Damageable.ApplyDamage(20, Team.Player, Vector2.up, DamageKind.Shot);
            Assert.AreEqual(hp - 20, boss.Hp, "a normal hit lands in full");
            Player.FillShift(Player.ShiftBars);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            hp = boss.Hp;
            boss.Body.Damageable.ApplyDamage(20, Team.Player, Vector2.up, DamageKind.Shot);
            Assert.AreEqual(20, hp - boss.Hp, "in full, CAPS LOCK or not");
            yield return null;
            StringAssert.DoesNotContain("BRACING", BossView.StatusText);
        }

        // ---------- Armour ----------

        [UnityTest]
        public IEnumerator Armour_GlancesSomeOfTheSmallHits_AndBluntsTheBigOnes()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Player.Stats.Armor = 2; // 8 off a hit: half the 4-damage hits glance off (milestone 11's 100-point HP)
            Health h = Player.Damageable.Health;
            int landed = 0;
            for (int i = 0; i < 30; i++)
            {
                h.Heal(99);
                Player.Damageable.EndInvulnerability();
                int before = h.Current;
                Assert.IsTrue(Player.Damageable.ApplyDamage(4, Team.Enemy, Vector2.up), "a glance still counts as landed (shots stop)");
                if (h.Current < before) landed++;
            }
            Assert.That(landed, Is.InRange(1, 29), $"some land, some glance ({landed}/30 landed)");
            Assert.AreEqual(30 - landed, Player.GlancedHits);
            h.Heal(99);
            Player.Damageable.EndInvulnerability();
            int full = h.Current;
            Player.Damageable.ApplyDamage(20, Team.Enemy, Vector2.up);
            Assert.AreEqual(full - 12, h.Current, "a big hit is blunted by the armour (8), never glanced");
        }

        [UnityTest]
        public IEnumerator ArmouredNumbers_ShrugOffSomePellets()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            EnemyController e = Spawner.SpawnEnemy(9, PlayerPos + Vector2.right * 6f, -1, EnemyAffix.Armored);
            e.Pattern = new HoldStill();
            int hp = e.Damageable.Health.Current;
            for (int i = 0; i < 24; i++) e.Damageable.ApplyDamage(1, Team.Player, Vector2.up, DamageKind.Shot);
            int taken = hp - e.Damageable.Health.Current;
            Assert.That(taken, Is.InRange(8, 23), $"about three in four pellets land ({taken}/24)");
            yield return null;
        }

        // ---------- R on the results screen (milestone 12: PLAY AGAIN is a new story run) ----------

        [UnityTest]
        public IEnumerator EndlessDeath_R_StartsANewStoryRun_WithTheSameLetter()
        {
            LetterCharacter o = Loop.Roster.entries.Select(x => x.character).First(c => c != null && c.displayName == "O");
            Player.SetCharacter(o);
            Loop.StartEndlessRun(1);
            yield return null;
            Player.Damageable.ApplyDamage(999, Team.Enemy, Vector2.up);
            yield return WaitUntil(() => Loop.State == RunState.Lost, 2f, "the end");
            Assert.IsTrue(Loop.CanRetry);
            Loop.Retry();
            GameLoop old = Loop;
            // 2026-11-30 (playtest: "restart should take you to the selection screen"): PICK A LETTER, the same letter chosen.
            yield return WaitUntil(() =>
            {
                GameLoop now = Object.FindFirstObjectByType<GameLoop>();
                return now != null && now != old && now.State == RunState.Select;
            }, 6f, "the reload and PICK A LETTER");
            Loop = Object.FindFirstObjectByType<GameLoop>();
            Assert.IsTrue(Loop.StartedFromRetry, "from RESTART: no title");
            Loop.StartRun();
            yield return null;
            Assert.IsFalse(Loop.IsEndless, "endless only comes from a story win");
            Assert.AreEqual("O", Loop.Player.Character.displayName, "the same letter");
            Assert.AreEqual(1, Loop.NextWave.Number);
            Assert.IsTrue(Loop.PickAndStart());
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual(1, Loop.Waves.CurrentWave);
        }

        [UnityTest]
        public IEnumerator StoryDeath_TitleButton_GoesToTheTitle()
        {
            Loop.StartRun();
            yield return null;
            Player.Damageable.ApplyDamage(999, Team.Enemy, Vector2.up);
            yield return WaitUntil(() => Loop.State == RunState.Lost, 2f, "the end");
            ResultsView results = Object.FindFirstObjectByType<ResultsView>();
            yield return null;
            Assert.AreEqual(2, results.ButtonCount, "a loss: PLAY AGAIN and TITLE");
            Assert.AreEqual(ResultsView.RestartLabel, results.ButtonLabel(0));
            Assert.AreEqual(ResultsView.MenuLabel, results.ButtonLabel(1));
            GameLoop old = Loop;
            Assert.IsTrue(results.Press(ResultsView.MenuLabel));
            yield return WaitUntil(() =>
            {
                GameLoop now = Object.FindFirstObjectByType<GameLoop>();
                return now != null && now != old && now.State == RunState.Title;
            }, 6f, "the title");
            Loop = Object.FindFirstObjectByType<GameLoop>();
            Assert.IsFalse(Loop.StartedFromRetry);
        }

        // ---------- RESET RECORDS ----------

        [UnityTest]
        public IEnumerator Options_ResetRecords_AsksFirst_ThenErases()
        {
            Records.Submit(new RunSummary(RunMode.Endless, 'a', 14, 300f, 9000, false));
            Assert.AreEqual(14, Records.BestWave());
            yield return null;
            ShellController shell = Shell;
            shell.OpenOptions(shell.TitleMenu);
            yield return null;
            int item = Enumerable.Range(0, shell.OptionsMenu.Count).First(i => shell.OptionsMenu.LabelAt(i).StartsWith("RESET RECORDS"));
            shell.OptionsMenu.Select(item);
            shell.OptionsMenu.Activate();
            Assert.IsTrue(shell.ResetRecordsArmed);
            StringAssert.Contains("PRESS AGAIN", shell.OptionsMenu.LabelAt(item));
            Assert.AreEqual(14, Records.BestWave(), "nothing erased on the first press");
            shell.OptionsMenu.Activate();
            Assert.AreEqual(0, Records.BestWave(), "erased");
            Assert.AreEqual("RECORDS ERASED", shell.OptionsMenu.LabelAt(item));
            shell.CloseOptions();
            shell.OpenOptions(shell.TitleMenu);
            Assert.AreEqual("RESET RECORDS", shell.OptionsMenu.LabelAt(item), "fresh each time the options open");
        }
    }
}
