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
    /// <summary>Milestone 10 in the arena: deep endless's HEAVY numbers and their shots that your shots can't cancel.</summary>
    public class DeepEndlessPlayTests : ArenaTestBase
    {
        private EnemyController SpawnAffixed(int digit, Vector2 offset, EnemyAffix affixes)
        {
            EnemyController e = Spawner.SpawnEnemy(digit, PlayerPos + offset, -1, affixes);
            e.Pattern = new HoldStill();
            return e;
        }

        private static Projectile HeavyInFlight() =>
            Projectile.Active.FirstOrDefault(p => p != null && p.Heavy && !p.Spent);

        [TearDown]
        public void RestoreDeep() => AffixRules.DeepEnabled = true;

        [UnityTest]
        public IEnumerator Heavy_WindsUp_Fires_YourShotsCantCancelIt_ItHitsForTwo()
        {
            Loop.StartRun(spawnRoster: false);
            SpawnAffixed(9, Vector2.left * 16f, EnemyAffix.None); // keeps the sandbox going
            EnemyController gunner = SpawnAffixed(9, Vector2.right * 9f, EnemyAffix.Heavy);
            gunner.Damageable.Health.SetMax(999);
            gunner.Damageable.Health.Heal(999);
            Assert.AreEqual(1, gunner.AffixState.MarkersVisible, "its bullseye marker");
            yield return WaitUntil(() => gunner.AffixState.HeavyWindup >= 0f, AffixRules.HeavyInterval + 1f, "the wind-up");
            Assert.IsNull(HeavyInFlight(), "it warns before it fires");
            yield return WaitUntil(() => HeavyInFlight() != null, 2f, "a heavy shot");
            Projectile heavy = HeavyInFlight();
            Assert.AreEqual(AffixRules.HeavyDamage, heavy.Damage);
            Assert.Less(Vector2.Dot(heavy.Velocity, Vector2.right), 0f, "aimed at you");

            // Fire straight into it: your pellets splash on it and it keeps coming.
            int soaked = Projectile.HeavySoaked;
            int hp = Player.Damageable.Health.Current;
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            yield return WaitUntil(() => Player.Damageable.Health.Current < hp, 3f, "the heavy shot landing");
            Input.FireHeld = false;
            Assert.Greater(Projectile.HeavySoaked, soaked, "it soaked up your shots");
            Assert.AreEqual(hp - AffixRules.HeavyDamage, Player.Damageable.Health.Current, "2 damage");
            Assert.That(Spawner.AliveCount, Is.EqualTo(2), "the gunner is still up (your shots never reached it)");
        }

        [UnityTest]
        public IEnumerator Heavy_ABombOrTheShiftShockwaveClearsIt_YourDaggersDont()
        {
            Loop.StartRun(spawnRoster: false);
            SpawnAffixed(9, Vector2.left * 16f, EnemyAffix.None);
            EnemyController gunner = SpawnAffixed(9, Vector2.right * 12f, EnemyAffix.Heavy);
            gunner.Damageable.Health.SetMax(999);
            gunner.Damageable.Health.Heal(999);
            Assert.IsTrue(Loop.GrantUpgrade("dingbats"));
            yield return WaitUntil(() => HeavyInFlight() != null, AffixRules.HeavyInterval + 2f, "a heavy shot");
            Projectile heavy = HeavyInFlight();
            UnlockBombs();
            Assert.IsTrue(Player.TryBomb(), "a bomb");
            yield return null;
            Assert.IsTrue(heavy == null || heavy.Spent, "the bomb erased it");

            // The SHIFT shockwave clears them too.
            Assert.IsTrue(Loop.GrantUpgrade("carriage_return"));
            yield return WaitUntil(() => HeavyInFlight() != null && Vector2.Distance(HeavyInFlight().transform.position, PlayerPos) < 5f,
                AffixRules.HeavyInterval + 4f, "the next heavy shot, close");
            heavy = HeavyInFlight();
            Player.FillShift(1f);
            Assert.IsTrue(Player.ActivateShift());
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(heavy == null || heavy.Spent, "the shockwave cleared it");
            Player.ResetShift();

            // Daggers don't: the next one flies through the ring and lands.
            int blocked = Player.Orbit.ShotsBlocked;
            int hp = Player.Damageable.Health.Current;
            yield return WaitUntil(() => Player.Damageable.Health.Current < hp, AffixRules.HeavyInterval + 5f, "a heavy shot through the daggers");
            Assert.AreEqual(blocked, Player.Orbit.ShotsBlocked, "the daggers didn't stop it");
        }

        [UnityTest]
        public IEnumerator Heavy_AStunnedNumberCantFire()
        {
            Loop.StartRun(spawnRoster: false);
            SpawnAffixed(9, Vector2.left * 16f, EnemyAffix.None);
            EnemyController gunner = SpawnAffixed(9, Vector2.right * 10f, EnemyAffix.Heavy);
            gunner.Damageable.Health.SetMax(999);
            gunner.Damageable.Health.Heal(999);
            gunner.Status.Shock(30f); // a long stun: it can't act
            int before = EnemyAffixes.HeavyVolleys;
            yield return new WaitForSeconds(AffixRules.HeavyInterval + AffixRules.HeavyWindup + 0.5f);
            Assert.AreEqual(before, EnemyAffixes.HeavyVolleys, "stunned: no shots");
        }

        [UnityTest]
        public IEnumerator EndlessWave13_HasNoHeavyNumbers()
        {
            Loop.StartEndlessRun(AffixRules.HeavyFromWave - 1);
            yield return null;
            Assert.Greater(Spawner.AliveCount, 0);
            Assert.That(Spawner.Alive.Count(e => e.HasAffix(EnemyAffix.Heavy)), Is.EqualTo(0), "none on wave 13");
        }

        [UnityTest]
        public IEnumerator EndlessWave14_HasHeavyNumbers_WithTheirIntro()
        {
            var introduced = new List<EnemyAffix>();
            Loop.AffixIntroduced += a => introduced.Add(a);
            Loop.StartEndlessRun(AffixRules.HeavyFromWave);
            yield return null;
            int size = Spawner.AliveCount;
            int heavy = Spawner.Alive.Count(e => e.HasAffix(EnemyAffix.Heavy));
            Assert.AreEqual(AffixRules.HeavyNumbers(AffixRules.HeavyFromWave, size), heavy, "three Heavy numbers on wave 14 (milestone 11: was 19)");
            CollectionAssert.Contains(introduced, EnemyAffix.Heavy, "HEAVY gets its intro");
            EnemyController h = Spawner.Alive.First(e => e.HasAffix(EnemyAffix.Heavy));
            Assert.IsNotNull(h.AffixState.MarkerFor(EnemyAffix.Heavy), "its marker");
            Assert.IsNotNull(Object.FindFirstObjectByType<Hud>());
        }

        [UnityTest]
        public IEnumerator Heavy_OffSwitch_ForTheBench()
        {
            AffixRules.DeepEnabled = false;
            Loop.StartEndlessRun(25);
            yield return null;
            Assert.AreEqual(0, Spawner.Alive.Count(e => e.HasAffix(EnemyAffix.Heavy)));
        }
    }
}
