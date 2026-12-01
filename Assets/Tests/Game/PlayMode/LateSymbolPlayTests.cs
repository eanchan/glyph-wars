using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 19, part 2 in play: every symbol's late-wave upgrade (the !'s longer blade, the ^'s dashes in a row, the )'s
    /// second charge, the %'s o's fired at you, the *'s faster shots (milestone 26: still only six), the #'s numbers built
    /// SHIFTed), the mark that shows it, and (milestone 26) each symbol empowered 2 waves after it first comes.
    /// </summary>
    public class LateSymbolPlayTests : ArenaTestBase
    {
        [TearDown]
        public void ForgetTheLevel() => SymbolAbility.ForceLateLevel = -1;

        private EnemyController Late(int digit, int level, Vector2 offset)
        {
            SymbolAbility.ForceLateLevel = level;
            EnemyController e = SpawnSymbol(digit, offset);
            SymbolAbility.ForceLateLevel = -1;
            return e;
        }

        [UnityTest]
        public IEnumerator ASymbol_IsEmpowered_TwoWavesAfterItFirstComes_AndAgainAfterFive_AndWearsAMark()
        {
            // Milestone 26 (E4): per symbol. The ! comes on wave 1: empowered from 3, again from 6; the & (7) comes on wave 6.
            Loop.StartRun(startWave: 3);
            yield return null;
            Player.Damageable.GodMode = true;
            EnemyController bang = SpawnSymbol(1, new Vector2(12f, 4f));
            Assert.AreEqual(1, bang.Ability.LateLevel, "the ! on wave 3: empowered");
            Assert.IsNotNull(bang.transform.Find("Late1"), "a ring shows it");
            Assert.IsNull(bang.transform.Find("Late2"));
            Spawner.CurrentWave = 6;
            EnemyController six = SpawnSymbol(1, new Vector2(12f, 0f));
            Assert.AreEqual(2, six.Ability.LateLevel, "the ! on wave 6: empowered again");
            Assert.IsNotNull(six.transform.Find("Late2"));
            Assert.AreEqual(0, SpawnSymbol(7, new Vector2(12f, -4f)).Ability.LateLevel, "the & on wave 6, its first: plain");
            Spawner.CurrentWave = 2;
            Assert.AreEqual(0, SpawnSymbol(1, new Vector2(-12f, 0f)).Ability.LateLevel, "the ! on wave 2: plain");
        }

        [UnityTest]
        public IEnumerator TheExclamation_HasALongerBlade_InLaterWaves()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            var plain = (BatAbility)SpawnSymbol(1, new Vector2(9f, 4f)).Ability;
            var late = (BatAbility)Late(1, 2, new Vector2(9f, -4f)).Ability;
            yield return null;
            Assert.AreEqual(plain.Reach * SymbolRules.BatReachMul(2), late.Reach, 1e-4f, "80% longer from wave 9");
            Assert.Greater(late.Reach, 4.5f);
        }

        [UnityTest]
        public IEnumerator TheCaret_DashesTwiceInARow_FromWave6()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController e = Late(6, 1, new Vector2(7f, 0f));
            var dash = (DasherAbility)e.Ability;
            dash.OnScreenMargin = -30f;
            yield return WaitUntil(() => dash.Dashes >= 1, 3f, "the first dash");
            yield return WaitUntil(() => !dash.IsDashing, 2f, "it ends");
            yield return WaitUntil(() => dash.Dashes >= 2, 0.8f, "straight into a second (no long rest)");
        }

        [UnityTest]
        public IEnumerator TheBarrier_ThrowsTwoPulsesAtATime_FromWave9_AndFurther()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController e = Late(0, 2, new Vector2(6f, 0f));
            EnemyController partner = Late(0, 2, new Vector2(6f, 5f));
            e.Pattern = partner.Pattern = new HoldStill();
            var c = (ChargerAbility)e.Ability;
            c.OnScreenMargin = -30f;
            Assert.AreEqual(BracketRules.PulseRange * SymbolRules.ChargerLateDistance, c.PulseRange, 1e-4f);
            Assert.Greater(c.PulseSpeed, BracketRules.PulseSpeed);
            yield return null;
            yield return null;
            c.PulseNow();
            yield return WaitUntil(() => c.Pulses >= 1, 3f, "the first pulse");
            yield return WaitUntil(() => c.Pulses >= 2, 1.5f, "a second right behind it");
        }

        [UnityTest]
        public IEnumerator ThePercent_FiresItsOsAtYou_FromWave9()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController e = Late(5, 2, new Vector2(7f, 0f));
            e.Pattern = new HoldStill();
            var o = (OrbitAbility)e.Ability;
            int left = o.OrbitersLeft;
            yield return WaitUntil(() => o.OsFired >= 2, 4f, "o's fired");
            Assert.Less(o.OrbitersLeft, left, "its ring thins as it fires");
            Assert.That(Mathf.Abs(o.RingRadius - o.OrbitRadius), Is.LessThanOrEqualTo(SymbolRules.OrbitBreath + 1e-3f));
        }

        [UnityTest]
        public IEnumerator TheStar_NeverFiresMoreThanItsSix_ItsEmpoweredShotsFlyFaster()
        {
            // Milestone 26 (E3): no shots between its arms at any level; empowered, its shots fly faster (and so further).
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            var stars = new StarAbility[3];
            var bodies = new EnemyController[3];
            Vector2[] at = { new Vector2(6f, 0f), new Vector2(-6f, 0f), new Vector2(0f, 6f) };
            for (int level = 0; level <= 2; level++)
            {
                bodies[level] = Late(8, level, at[level]);
                bodies[level].Pattern = new HoldStill();
                stars[level] = (StarAbility)bodies[level].Ability;
            }
            yield return WaitUntil(() => stars.All(s => s.Volleys >= 1), 3f, "a volley from each");
            for (int level = 0; level <= 2; level++)
            {
                StarAbility star = stars[level];
                Assert.AreEqual(6, star.LastVolleyShots, $"level {level}: six a volley");
                Assert.AreEqual(6 * star.Volleys, bodies[level].Weapon.ProjectilesFired, $"level {level}: never more than the six round it");
                if (level > 0)
                    Assert.AreEqual(stars[0].LastShotSpeed * SymbolRules.StarLateShot, star.LastShotSpeed, 1e-3f, $"level {level}: faster shots");
            }
        }

        [UnityTest]
        public IEnumerator TheHash_BuildsItsNumbersShifted_FromWave9()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            var hash = (SummonerAbility)Late(3, 2, new Vector2(9f, 0f)).Ability;
            Assert.Less(hash.Interval, 3.5f, "it builds faster");
            yield return WaitUntil(() => hash.SummonCount >= 1, 6f, "a build");
            Assert.IsTrue(Spawner.Alive.Any(x => x.IsSymbol && x.Digit != 3 && x.RewardShare < 1f), "it came out SHIFTed");
        }
    }
}
