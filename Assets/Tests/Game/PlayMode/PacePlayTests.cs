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
    /// Milestone 19, part 1 in play: waves in pushes, faster numbers, no heal after a wave, ENDLESS on the title, the linked )'s
    /// zap, beams that eat your shots, Σ with no phase words, its flashing numbers circling it, and the bigger beam sword.
    /// </summary>
    public class PacePlayTests : ArenaTestBase
    {
        private BossHud BossView => Object.FindFirstObjectByType<BossHud>();

        private void KillAll()
        {
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null && !e.IsBoss) e.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);
        }

        [UnityTest]
        public IEnumerator AWaveInPushes_TheNextComesWhenTheFieldIsClear_LeftCountsIt_AndTheWaveWaitsForTheLast()
        {
            Loop.Waves.PushesEnabled = true;
            Loop.StartRun(startWave: 3); // wave 3: two pushes
            yield return null;
            Player.Damageable.GodMode = true;
            Assert.AreEqual(2, Loop.Waves.PushesThisWave);
            int size = WavePlan.Size(2);
            int first = Spawner.AliveCount;
            Assert.That(first, Is.InRange(1, size - 1), "only the first push is out");
            Assert.AreEqual(size, Loop.WaveLeft, "LEFT counts the push still to come");
            Assert.AreEqual(size, Loop.WaveTotal);
            KillAll();
            yield return null;
            Assert.IsFalse(Loop.Waves.InBreak, "the wave isn't over");
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsTrue(Loop.Waves.PushIncoming, "the field's clear: the next push is telegraphed");
            Assert.IsTrue(SpawnTelegraph.Active.Count > 0, "at its spots");
            yield return WaitUntil(() => Spawner.AliveCount > 0, 2f, "the second push");
            Assert.AreEqual(size - first, Spawner.AliveCount);
            Assert.AreEqual(2, Loop.Waves.PushesSpawned);
            Assert.AreEqual(Loop.WaveLeft, Spawner.AliveCount);
            KillAll();
            yield return WaitUntil(() => Loop.Waves.InBreak, 2f, "the wave ends after its last push");
        }

        [UnityTest]
        public IEnumerator ThePushAlsoComes_WhenTheFieldIsntClearedInTime()
        {
            Loop.Waves.PushesEnabled = true;
            Loop.StartRun(startWave: 9); // wave 9: three pushes
            yield return null;
            Player.Damageable.GodMode = true;
            Assert.AreEqual(3, Loop.Waves.PushesThisWave);
            int first = Spawner.AliveCount;
            Time.timeScale = 4f;
            yield return WaitUntil(() => Loop.Waves.PushesSpawned >= 2, (WavePlan.PushAfterSeconds + 3f) / 4f + 2f, "the second push on its timer");
            yield return WaitUntil(() => !Loop.Waves.PushIncoming, 2f, "it lands");
            Time.timeScale = 1f;
            Assert.Greater(Spawner.AliveCount, first, "the field fills up: more numbers at once");
        }

        [UnityTest]
        public IEnumerator Digits_ForageFaster_AndSymbolsChaseFaster()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController d = Spawner.SpawnEnemy(4, PlayerPos + new Vector2(10f, 0f));
            EnemyController s = SpawnSymbol(7, new Vector2(-10f, 0f));
            yield return new WaitForSeconds(0.6f);
            Assert.That(d.Body.linearVelocity.magnitude, Is.GreaterThan(1.6f), "a digit moves at 1.5 x 1.25 (was 1.5)");
            Assert.That(s.Body.linearVelocity.magnitude, Is.GreaterThan(2.8f), "an & chases at 3 (was 2.55)");
        }

        [UnityTest]
        public IEnumerator AWaveCleared_NoHealByDefault()
        {
            Loop.StartRun(startWave: 1);
            yield return null;
            Player.Damageable.ApplyDamage(30, Team.Enemy, Vector2.up);
            int hurt = Player.Damageable.Health.Current;
            KillAll();
            yield return WaitUntil(() => Loop.Waves.InBreak, 2f, "the break");
            Assert.AreEqual(hurt, Player.Damageable.Health.Current, "no heal after a wave");
            Assert.AreEqual(0, Loop.LastHeal);
        }

        [UnityTest]
        public IEnumerator AFreshEndlessRun_StillStartsFromSelect_ThoughTheTitleNoLongerOffersIt()
        {
            var shell = Object.FindFirstObjectByType<ShellController>();
            Assert.IsNotNull(shell);
            yield return null;
            var labels = Enumerable.Range(0, shell.TitleMenu.Count).Select(i => shell.TitleMenu.LabelAt(i)).ToList();
            // Milestone 24: no ENDLESS on the title (the win screen's button, or the tester's UNLOCK ALL).
            Assert.IsFalse(labels.Contains("ENDLESS"), string.Join(", ", labels));
            Assert.AreEqual("PLAY", labels[0]);
            Loop.EnterSelect(RunMode.Endless);
            Assert.AreEqual(RunState.Select, Loop.State);
            Loop.ChooseCharacter(Loop.Roster.entries.Select(e => e.character).First(c => c != null && c.displayName == "A"));
            yield return null;
            Assert.AreEqual(RunMode.Endless, Loop.Mode);
            Assert.IsTrue(Loop.Waves.Endless);
        }

        [UnityTest]
        public IEnumerator APoweredBarrier_FacesYou_ThrowsAPulseThatReachesYou_AndGoesQuietAlone()
        {
            // 2026-12-01: the ) is a barrier now. Beside any other bracket it is powered and throws pulses; alone, nothing.
            Loop.StartRun(spawnRoster: false);
            int hp0 = Player.Damageable.Health.Current;
            EnemyController a = SpawnSymbol(0, new Vector2(6f, 0f));
            EnemyController b = SpawnSymbol(9, new Vector2(6f, 5f)); // a ( powers it as well as a ) would
            a.Pattern = b.Pattern = new HoldStill();
            var c = (ChargerAbility)a.Ability;
            c.OnScreenMargin = -30f; // "on screen" whatever the test camera's shape (batch runs have no screen)
            yield return null;
            yield return null;
            Assert.IsTrue(c.Powered, "a bracket beside it powers it");
            c.PulseNow();
            yield return WaitUntil(() => c.Telling || c.Pulses > 0, 1.5f, "it swells first");
            yield return WaitUntil(() => c.Pulses > 0, 2f, "the pulse");
            Assert.That(Vector2.Angle(c.Heading, PlayerPos - (Vector2)a.transform.position), Is.LessThan(20f), "its curve faces you");
            Assert.That(c.PulsesFlying, Is.GreaterThan(0));
            yield return WaitUntil(() => c.PulseHits > 0, 2.5f, "it reaches you (6 away, it flies 8)");
            Assert.Less(Player.Damageable.Health.Current, hp0);

            // Its partner deleted: not powered, no more pulses.
            Player.Damageable.GodMode = true;
            b.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            yield return null;
            yield return null;
            Assert.IsFalse(c.Powered, "alone again");
            int thrown = c.Pulses;
            c.PulseNow();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(thrown, c.Pulses, "a lone ) throws nothing");
        }

        [UnityTest]
        public IEnumerator ABracketBeam_EatsYourShots_ButTheBracketsStayShootable()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController a = SpawnSymbol(9, new Vector2(-3f, 5f));
            EnemyController b = SpawnSymbol(9, new Vector2(3f, 5f));
            a.Pattern = b.Pattern = new HoldStill();
            yield return WaitUntil(() => BracketNet.Beams.Any(x => x.Live), 2f, "the beam arms");
            Vector2 mid = ((Vector2)a.transform.position + (Vector2)b.transform.position) / 2f;
            int eaten = BracketAbility.ShotsEaten, hpA = a.Damageable.Health.Current, hpB = b.Damageable.Health.Current;
            Player.Weapon.FireVolley(Player.CurrentWeapon, mid + Vector2.down * 3f, Vector2.up, 1, 0f);
            yield return WaitUntil(() => BracketAbility.ShotsEaten > eaten, 1.5f, "the beam eats the shot");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(hpA, a.Damageable.Health.Current);
            Assert.AreEqual(hpB, b.Damageable.Health.Current);
            Assert.IsFalse(Projectile.Active.Any(p => p != null && p.Team == Team.Player && !p.Spent &&
                                                    ((Vector2)p.transform.position).y > mid.y + 0.5f), "nothing got through");
            // A shot straight at a bracket still lands.
            Vector2 at = a.transform.position;
            Player.Weapon.FireVolley(Player.CurrentWeapon, at + Vector2.down * 3f, Vector2.up, 1, 0f);
            yield return WaitUntil(() => a.Damageable.Health.Current < hpA, 1.5f, "the ( itself takes the hit");
        }

        [UnityTest]
        public IEnumerator Sigma_ShowsNoPhaseWords_InAnyPhase()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            Assert.IsNotNull(boss);
            Assert.AreEqual(SigmaRules.BaseHp, boss.MaxHp);
            boss.SkipIntro();
            Player.Damageable.GodMode = true;
            string[] words = { "ADD", "GATHER", "PAGE", "DIVIDE", "SHELLED", "OPEN", "CRACKED", "DENIED", "COPIES", "ENRAGED" };
            for (int p = 1; p <= 4; p++)
            {
                if (p > 1)
                {
                    Assert.IsTrue(boss.JumpToPhase(p));
                    yield return null;
                    foreach (string w in words) StringAssert.DoesNotContain(w, BossView.StatusText, $"phase {p} roar");
                    Assert.AreNotEqual(boss.PhaseName, FeelServiceLast(), "no phase name pops over it");
                    yield return WaitUntil(() => boss.State == SigmaState.Fighting, 4f, $"phase {p}");
                }
                for (int i = 0; i < 20; i++)
                {
                    yield return null;
                    foreach (string w in words) StringAssert.DoesNotContain(w, BossView.StatusText, $"phase {p}");
                }
                Assert.AreEqual(p, BossView.PipPhase, "the pips still show the phase");
            }
        }

        private static string FeelServiceLast() => GameOff.Game.Feel.FeelService.LastPopText;

        [UnityTest]
        public IEnumerator SigmasFlashingNumbers_CircleIt_ThenComeForYou()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            boss.SkipIntro();
            Player.Damageable.GodMode = true;
            yield return WaitUntil(() => boss.Summons.Any(e => e != null && e.IsAlive && e.Fuse != null), 6f, "a flashing number");
            EnemyController n = boss.Summons.First(e => e != null && e.IsAlive && e.Fuse != null);
            Vector2 c = boss.transform.position;
            float a0 = Vector2.SignedAngle(Vector2.right, (Vector2)n.transform.position - c);
            yield return new WaitForSeconds(0.8f);
            if (n != null && n.IsAlive && n.Fuse != null)
            {
                c = boss.transform.position;
                float a1 = Vector2.SignedAngle(Vector2.right, (Vector2)n.transform.position - c);
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(a0, a1)), Is.GreaterThan(5f), "it moves round Σ while it flashes");
                Assert.IsInstanceOf<GameOff.Game.Core.Movement.CirclePattern>(n.Pattern);
            }
            yield return WaitUntil(() => n == null || !n.IsAlive || n.IsSymbol, 3f, "it SHIFTs");
            if (n != null && n.IsAlive) Assert.IsNotInstanceOf<GameOff.Game.Core.Movement.CirclePattern>(n.Pattern, "then it hunts you");
        }

        [UnityTest]
        public IEnumerator BigSwing_TelegraphsLonger_ReachesFurther_AndHitsHard()
        {
            Loop.StartBossRun();
            yield return null;
            SigmaBoss boss = Loop.Boss;
            boss.SkipIntro();
            yield return null;
            Vector2 c = boss.transform.position;
            // 11 away: out of the old reach (10), inside the new one.
            Vector2 spot = c + (c.x > 0f ? Vector2.left : Vector2.right) * 11f;
            Player.Body.position = spot;
            Player.transform.position = spot;
            int hp0 = Player.Damageable.Health.Current;
            boss.ForcePower(1);
            boss.ForceAct(SigmaAct.Signature);
            yield return WaitUntil(() => boss.BigSwingWinding, 3f, "the wind-up");
            float start = Time.time;
            yield return WaitUntil(() => boss.BigSwingSwinging, 3f, "the swing");
            Assert.That(Time.time - start, Is.GreaterThan(1.1f), "a long telegraph");
            yield return WaitUntil(() => !boss.BigSwingSwinging, 3f, "the swing ends");
            Assert.That(Loop.RunStats.TakenFrom(DamageSource.OfSigmaPower(1)), Is.GreaterThanOrEqualTo(30), "BIG ! hit you, hard, at 11");
            Assert.Less(Player.Damageable.Health.Current, hp0);
        }
    }
}
