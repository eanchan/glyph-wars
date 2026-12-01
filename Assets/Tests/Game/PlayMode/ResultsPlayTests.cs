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
    /// Milestone 12: the run's counters at their chokepoints, the results screen after a loss and a win (stats filled, the
    /// buttons, the lists, scrolling), CONTINUE IN ENDLESS mid-measure, the build bench (sane, stable, quiet, everything put
    /// back) and the LAB (toggling cards changes the stats, combos, presets, targets, the DPS meter).
    /// </summary>
    public class ResultsPlayTests : ArenaTestBase
    {
        private ResultsView Results => Object.FindFirstObjectByType<ResultsView>();
        private LabView Lab => Object.FindFirstObjectByType<LabView>();

        private void Die()
        {
            Player.Damageable.GodMode = false;
            Player.Damageable.EndInvulnerability();
            Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up);
        }

        private IEnumerator Bench(float timeout = 40f)
        {
            BuildBench b = Loop.Bench;
            int runs = b.Runs;
            Assert.IsTrue(b.Measure() || b.Running, "the bench starts");
            yield return WaitUntil(() => b.Runs > runs && !b.Running, timeout, "the bench to finish");
        }

        private void Grant(params string[] ids)
        {
            foreach (string spec in ids)
            {
                string[] p = spec.Split(':');
                int n = p.Length > 1 ? int.Parse(p[1]) : 1;
                for (int i = 0; i < n; i++) Assert.IsTrue(Loop.GrantUpgrade(p[0]), spec);
            }
        }

        private LetterCharacter Letter(string name) =>
            Loop.Roster.entries.Select(e => e.character).First(ch => ch != null && ch.displayName == name);

        /// <summary>A bench build's cards the letter can take (with their roots), and its money.</summary>
        private static List<UpgradeDef> CardsFor(IEnumerable<string> ids, UpgradeFor letter, out int money)
        {
            var list = new List<UpgradeDef>();
            foreach (UpgradeDef d in LabRules.Parse(ids, out money))
            {
                if (!UpgradeDraft.FitsCharacter(d, letter)) continue;
                foreach (UpgradeDef r in LabRules.WithRequirements(d))
                    if (r != d && UpgradeDraft.FitsCharacter(r, letter) && !list.Contains(r)) list.Add(r);
                list.Add(d); // stacks repeat
            }
            return list;
        }

        /// <summary>Bench each build for the A and the O; ring DPS must never fall below single (milestone 15, the designer's ask).</summary>
        private IEnumerator RingVersusSingle(IEnumerable<(string name, string[] ids)> builds)
        {
            Loop.StartTestMode();
            yield return null;
            var failures = new List<string>();
            foreach (string letterName in new[] { "A", "O" })
            {
                LetterCharacter ch = Letter(letterName);
                Player.SetCharacter(ch);
                yield return null;
                UpgradeFor letter = Loop.DraftCharacter;
                foreach ((string name, string[] ids) in builds)
                {
                    List<UpgradeDef> cards = CardsFor(ids, letter, out int money);
                    Loop.Wallet.Add(Mathf.Max(0, money - Loop.Wallet.Money));
                    Loop.Upgrades.SetBuild(cards);
                    yield return Bench();
                    BenchResult b = Loop.Bench.Last;
                    Debug.Log($"[RingVsSingle] {letterName} {name}: ring {b.RingDps:0.0} (measured {b.RingMeasured:0.0}) single {b.SingleDps:0.0} caps {b.CapsDps:0.0}");
                    if (b.RingDps < b.SingleDps) failures.Add($"{letterName} {name}: ring {b.RingDps:0.0} < single {b.SingleDps:0.0}");
                    // What it measured may sit a hair under (a shot either side of the window's edge), never more.
                    if (b.RingMeasured < b.SingleDps * 0.97f - 0.05f)
                        failures.Add($"{letterName} {name}: measured ring {b.RingMeasured:0.0} well under single {b.SingleDps:0.0}");
                }
            }
            Assert.IsEmpty(failures, string.Join("; ", failures));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Bench_RingIsAtLeastSingle_EmptyAndPlain_ForTheAAndTheO() =>
            RingVersusSingle(new[] { ("empty", new string[0]), LabRules.BenchBuilds.First(b => b.name == "plain") });

        [UnityTest, Explicit, Timeout(900000)]
        public IEnumerator Bench_RingIsAtLeastSingle_EveryBenchBuild_ForTheAAndTheO() => RingVersusSingle(LabRules.BenchBuilds);

        // ---------- The counters ----------

        [UnityTest]
        public IEnumerator Counters_DamageTakenBySource_Kills_Shots()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            RunStats st = Loop.RunStats;
            EnemyController three = SpawnStill(3, Vector2.right * 0.9f);
            three.Pattern = new Charge();
            yield return WaitUntil(() => st.HitsTaken > 0, 3f, "the 3 bumps you");
            Assert.Greater(st.TakenFrom(DamageSource.OfDigit(3)), 0, "filed under the 3");
            Assert.AreEqual(st.DamageTaken, st.TakenFrom(DamageSource.OfDigit(3)));
            // Something stays on the field (a sandbox run ends when it's empty).
            Player.Damageable.GodMode = true;
            EnemyController target = SpawnStill(9, Vector2.up * 5f);
            target.SetMaxHp(5000);
            three.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);
            yield return null;
            Assert.AreEqual(1, st.KillsOf(DamageSource.OfDigit(3)));
            Assert.Greater(st.DamageDealt, 0);
            Assert.GreaterOrEqual(st.BiggestHit, 9999, "the biggest hit before the clamp");

            // Fire a stream at a number: bullets count once fired, once on their first hit.
            Assert.AreEqual(RunState.Running, Loop.State);
            Input.AimWorld = target.transform.position;
            Input.FireHeld = true;
            yield return new WaitForSeconds(1.2f);
            Input.FireHeld = false;
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(st.ShotsFired, 3, $"weapon pulls {Player.Weapon.ShotsFired}, projectiles {Player.Weapon.ProjectilesFired}, " +
                                             $"tally is the run's: {ReferenceEquals(Player.Weapon.Tally, st)}, paused {st.Paused}, state {Loop.State}");
            Assert.Greater(st.ShotsHit, 0);
            Assert.LessOrEqual(st.ShotsHit, st.ShotsFired);
            Assert.That(st.HitRate, Is.InRange(0.5f, 1f), "a still number straight ahead");
        }

        [UnityTest]
        public IEnumerator Counters_CentsCostMoney_AndKillsPayIntoTheLedger()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Loop.Wallet.Add(50);
            RunStats st = Loop.RunStats;
            EnemyController thief = SpawnSymbol(4, Vector2.up * 5f);
            thief.Pattern = new HoldStill();
            yield return WaitUntil(() => st.Money.LostToCents > 0, 8f, "a cent lands");
            Assert.Greater(st.TakenFrom(DamageSource.OfSymbol(4)), 0, "the $'s cents hurt as the $");
            Assert.AreEqual(st.Money.LostToCents, ((ThiefAbility)thief.Ability).Stolen);
            thief.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return null;
            Assert.Greater(st.Money.EarnedFrom(MoneySource.Kills), 0);
            Assert.Greater(st.Money.EarnedFrom(MoneySource.Thief), 0, "its bonus and half back");
            Assert.AreEqual(Loop.Wallet.Money, st.Money.Earned - st.Money.Spent - st.Money.LostToCents);
        }

        [UnityTest]
        public IEnumerator Counters_Shift_AndCapsTime()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            RunStats st = Loop.RunStats;
            Player.FillShift(0.3f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.AreEqual(1, st.Uppercase);
            yield return WaitUntil(() => !Player.IsShifted, 5f, "the SHIFT to end");
            Player.FillShift(Player.ShiftBars);
            Assert.IsTrue(Player.ActivateShift());
            Assert.AreEqual(1, st.CapsLocks);
            yield return new WaitForSeconds(1f);
            Assert.That(st.CapsSeconds, Is.InRange(0.8f, 1.3f));
        }

        // ---------- The results screen ----------

        [UnityTest]
        public IEnumerator Loss_ShowsTheResults_WithStatsFilled_AndTheBenchsNumbers()
        {
            Loop.StartRun();
            yield return null;
            Assert.IsFalse(Results.Visible);
            Grant("bold", "ctrl_c");
            foreach (EnemyController e in new System.Collections.Generic.List<EnemyController>(Spawner.Alive))
                e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            Player.Damageable.ApplyDamage(12, Team.Enemy, Vector2.up, DamageKind.Contact, false, DamageSource.OfSymbol(6));
            Vector2 at = Player.transform.position;
            Die();
            Assert.AreEqual(RunState.Lost, Loop.State);
            yield return null;
            Assert.IsTrue(Results.Visible);
            Assert.AreEqual("DELETED", Results.Headline);
            StringAssert.Contains("deleted", Results.SubLine);
            Assert.AreEqual(2, Results.ButtonCount, "PLAY AGAIN, TITLE");
            Assert.AreEqual("...", Results.TileValue("RING DPS"), "measuring...");
            Assert.AreEqual(Loop.RunStats.DamageTaken.ToString("N0"), Results.TileValue("DAMAGE TAKEN"));
            Assert.AreEqual(2, Results.ChipCount, "Bold and Ctrl+C");
            StringAssert.Contains("Bold", Results.ListText);
            StringAssert.Contains("DELETED", Results.ListText, "kills by kind");
            StringAssert.Contains("^ ", Results.ListText, "the ^ is on the damage list");
            StringAssert.Contains("KEYS COLLECTED", Results.ListText);
            StringAssert.Contains("BULLETS FIRED", Results.ListText);

            int kills = Loop.RunStats.Kills;
            long dealt = Loop.RunStats.DamageDealt;
            yield return WaitUntil(() => Loop.Bench.Runs > 0 && !Loop.Bench.Running, 40f, "the bench");
            yield return null;
            BenchResult b = Loop.Bench.Last;
            Debug.Log($"[M12] loss bench: {b}");
            Assert.IsTrue(b.Done);
            Assert.Greater(b.RingDps, 0f);
            Assert.Greater(b.CapsDps, b.RingDps, "CAPS LOCK beats normal fire");
            Assert.AreNotEqual("...", Results.TileValue("RING DPS"));
            Assert.AreEqual(BuildBench.TankinessOf(Loop).Survives.ToString(), Results.TileValue("TANKINESS"));
            // Everything put back: time, the world camera, sound, the letter (still deleted), the stats.
            Assert.AreEqual(0f, Time.captureDeltaTime);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(BenchMode.Active);
            Assert.IsFalse(Loop.RunStats.Paused);
            Assert.IsTrue(Player.Damageable.IsDead, "still deleted");
            Assert.Less(((Vector2)Player.transform.position - at).magnitude, 0.01f);
            Assert.AreEqual(0, Projectile.PlayerShots, "no shots left over");
            Assert.AreNotEqual(0, Camera.main.cullingMask, "the world draws again");
            Assert.AreEqual(kills, Loop.RunStats.Kills, "the bench's dummies count for nothing");
            Assert.AreEqual(dealt, Loop.RunStats.DamageDealt);
        }

        [UnityTest]
        public IEnumerator Win_ShowsTheResults_ContinueFirst_AndTheListScrolls()
        {
            Loop.StartBossRun();
            yield return null;
            Grant("bold:2", "ctrl_c", "hot_type", "page_break", "firestorm", "leading", "outline", "sticky_keys");
            Loop.Waves.BossOutroSeconds = 0.2f;
            Loop.Boss.SkipIntro();
            yield return null;
            Loop.Boss.DebugKill();
            yield return WaitUntil(() => Loop.State == RunState.Won, 6f, "the win");
            yield return null;
            Assert.IsTrue(Results.Visible);
            Assert.AreEqual("CLEARED", Results.Headline);
            Assert.AreEqual(3, Results.ButtonCount);
            Assert.AreEqual(ResultsView.ContinueLabel, Results.ButtonLabel(0));
            Assert.AreEqual(0, Results.SelectedButton, "Enter goes on");
            Assert.AreEqual(8, Results.ChipCount);
            StringAssert.Contains("Firestorm", Results.ListText);
            StringAssert.Contains("THE SUM", Results.ListText, "deleted: THE SUM");
            Results.SetScroll(99999f);
            Assert.AreEqual(Results.MaxScroll, Results.Scroll, "clamped to the bottom");
            Results.SetScroll(-5f);
            Assert.AreEqual(0f, Results.Scroll);
            Results.SelectButton(2);
            Assert.AreEqual(2, Results.SelectedButton);
            yield return WaitUntil(() => Loop.Bench.Runs > 0, 40f, "the bench");
        }

        [UnityTest]
        public IEnumerator ContinueInEndless_WhileMeasuring_PutsEverythingBack_AndReachesWave11()
        {
            Loop.StartBossRun();
            yield return null;
            Grant("bold", "ctrl_c");
            Loop.Waves.BossOutroSeconds = 0.2f;
            Loop.Boss.SkipIntro();
            yield return null;
            Loop.Boss.DebugKill();
            yield return WaitUntil(() => Loop.State == RunState.Won, 6f, "the win");
            Vector2 at = Player.transform.position;
            int hp = Player.Damageable.Health.Current, money = Loop.Wallet.Money;
            yield return WaitUntil(() => Loop.Bench.Running, 3f, "the bench to start behind the screen");
            yield return null;
            Assert.IsTrue(Results.Press(ResultsView.ContinueLabel));
            Assert.AreEqual(RunState.Draft, Loop.State);
            Assert.IsFalse(Loop.Bench.Running, "cut short");
            Assert.IsFalse(BenchMode.Active);
            Assert.AreEqual(0f, Time.captureDeltaTime);
            Assert.Less(((Vector2)Player.transform.position - at).magnitude, 0.01f);
            Assert.AreEqual(hp, Player.Damageable.Health.Current);
            Assert.GreaterOrEqual(Loop.Wallet.Money, money);
            Assert.IsTrue(Loop.Upgrades.Owns("bold") && Loop.Upgrades.Owns("ctrl_c"), "the build kept");
            Assert.IsFalse(Player.Damageable.GodMode);
            Loop.Waves.GetReadySeconds = 0.1f;
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.Waves.CurrentWave == 11 && Spawner.AliveCount > 0, 6f, "wave 11");
            Assert.IsTrue(Loop.IsEndless);
            Assert.IsTrue(Player.ControlsEnabled);
        }

        // ---------- The bench ----------

        [UnityTest]
        public IEnumerator Bench_IsSane_AndStable()
        {
            Loop.StartTestMode();
            yield return null;

            yield return Bench();
            BenchResult plain = Loop.Bench.Last;
            Debug.Log($"[M12] bench plain: {plain}");
            Assert.Greater(plain.SingleDps, 0f);
            Assert.Greater(plain.CapsDps, plain.RingDps, "CAPS LOCK beats normal fire");
            Assert.Less(plain.RealSeconds, 20f, "a few seconds at most (about 2 in a focused Editor)");

            yield return Bench();
            BenchResult again = Loop.Bench.Last;
            Debug.Log($"[M12] bench plain again: {again}");
            Assert.AreEqual(plain.RingDps, again.RingDps, plain.RingDps * 0.03f + 0.01f, "stable run to run");
            Assert.AreEqual(plain.SingleDps, again.SingleDps, plain.SingleDps * 0.03f + 0.01f);
            Assert.AreEqual(plain.CapsDps, again.CapsDps, plain.CapsDps * 0.03f + 0.01f);

            Grant("bold:5");
            yield return Bench();
            BenchResult bold = Loop.Bench.Last;
            Debug.Log($"[M12] bench bold x5: {bold}");
            Assert.Greater(bold.SingleDps, plain.SingleDps * 1.5f, "more Bold, more single-target damage");

            Loop.Upgrades.Clear();
            Grant("tracking:2", "ctrl_c:3", "margin_notes:2", "footnote");
            yield return Bench();
            BenchResult multi = Loop.Bench.Last;
            Debug.Log($"[M12] bench multishot: {multi}");
            Assert.Greater(multi.RingDps, multi.SingleDps, "a wide multi-shot build does more to a ring than to one number");
            Assert.IsFalse(BenchMode.Active);
            Assert.AreEqual(0f, Time.captureDeltaTime);
            Assert.AreEqual(0, Loop.RunStats.ShotsFired, "the bench's bullets never count for the run");
        }

        // ---------- The LAB ----------

        [UnityTest]
        public IEnumerator Lab_TogglingCards_ChangesTheStats_AtOnce()
        {
            Loop.StartLab();
            yield return null;
            yield return null;
            Assert.IsTrue(Loop.IsLab && Loop.IsTestMode);
            Assert.IsTrue(Lab.Visible);
            Assert.IsTrue(Player.Damageable.GodMode, "god mode on by default");
            Assert.Greater(Lab.CardRows, 90, "every card for the A");
            Assert.AreEqual(LabView.TargetMode.Ring, Lab.Targets);
            Assert.AreEqual(LabView.RingCount, Lab.TargetCount, "a ring of dummies to shoot at");

            PlayerStats s = Loop.Upgrades.Stats;
            UpgradeDef bold = UpgradeCatalog.Get("bold");
            Assert.IsTrue(Lab.SetStacks(bold, 2));
            Assert.AreEqual(1.375f, s.DamageMul, 1e-5f, "milestone 27: level 2 adds half of level 1");
            Assert.IsTrue(Lab.SetStacks(bold, 0));
            Assert.AreEqual(1f, s.DamageMul, 1e-5f, "switched off again");
            Assert.IsTrue(Lab.SetStacks(UpgradeCatalog.Get("leading"), 1));
            Assert.AreEqual(120, Player.Damageable.Health.Max, "max HP follows");

            Lab.SetSolo(0);
            Assert.AreEqual(1, Loop.Upgrades.Picks);
            StringAssert.StartsWith("SOLO 1/", Lab.SetupLabel);
            Lab.StepSolo(1);
            Assert.AreEqual(LabRules.Cards(UpgradeFor.Shooter)[1].Id, Loop.Upgrades.History[Loop.Upgrades.History.Count - 1].Id);

            Lab.SetCombo(0);
            UpgradeDef combo = LabRules.Combos(UpgradeFor.Shooter)[0];
            Assert.IsTrue(Loop.Upgrades.Owns(combo.Id));
            Assert.IsTrue(s.Has(combo.ComboFlag), "the combo is live");

            Assert.Greater(Lab.PresetCount, 15);
            for (int i = 0; i < Lab.PresetCount; i++)
            {
                Lab.SetPreset(i);
                if (Lab.PresetName(i) != "EMPTY") Assert.Greater(Loop.Upgrades.Picks, 0, Lab.PresetName(i));
            }
            Lab.ClearBuild();
            Assert.AreEqual(0, Loop.Upgrades.Picks);
            Assert.AreEqual(1f, s.DamageMul, 1e-5f);
        }

        [UnityTest]
        public IEnumerator Lab_Targets_TheDpsMeter_Caps_SlowMo_AndTheBench()
        {
            Loop.StartLab();
            yield return null;
            yield return null;
            Input.AimWorld = PlayerPos + Vector2.up * LabView.RingRadius;
            Input.FireHeld = true;
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(Lab.Dps, 0f, "the meter reads the ring's damage");
            Input.FireHeld = false;

            Lab.SetTargets(LabView.TargetMode.Single);
            Assert.AreEqual(1, Lab.TargetCount);
            Lab.SetTargets(LabView.TargetMode.Crowd);
            Assert.AreEqual(LabView.CrowdSize, Spawner.AliveCount, "a crowd of real numbers");
            Lab.SetWave(12);
            Lab.SetTargets(LabView.TargetMode.LiveWave);
            yield return WaitUntil(() => Spawner.AliveCount > 0, 5f, "the live wave");
            Assert.AreEqual(12, Loop.Waves.CurrentWave);
            Lab.SetTargets(LabView.TargetMode.None);
            Assert.AreEqual(0, Spawner.AliveCount);
            Assert.IsFalse(Loop.Waves.IsRunning);

            Lab.CapsLock();
            Assert.IsTrue(Player.CapsLocked);
            yield return new WaitForSecondsRealtime(0.3f); // CAPS LOCK's hit-stop
            Lab.SetSlow(true);
            Assert.AreEqual(0.35f, Time.timeScale, 1e-4f);
            Lab.SetSlow(false);
            Assert.AreEqual(1f, Time.timeScale, 1e-4f);

            Lab.SetTargets(LabView.TargetMode.Ring);
            Lab.SetCombo(0);
            Assert.IsTrue(Lab.BenchStale);
            Assert.IsTrue(Lab.Measure());
            Assert.IsTrue(Lab.BenchMeasuring);
            yield return WaitUntil(() => !Lab.BenchMeasuring, 40f, "the bench");
            Assert.IsFalse(Lab.BenchStale);
            Assert.IsTrue(Lab.BenchNumbers.Done);
            Assert.Greater(Lab.BenchNumbers.RingDps, 0f);
            Assert.AreEqual(LabView.RingCount, Lab.TargetCount, "the ring is back after the bench");
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsTrue(Player.ControlsEnabled);
            Assert.IsTrue(Player.Damageable.GodMode);
            yield return null;
            StringAssert.Contains("RING", Lab.InfoText);
        }
    }
}
