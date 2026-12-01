using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>Bullet behaviours and shot patterns (milestone 3) doing their thing in the arena.</summary>
    public class BulletPlayTests : ArenaTestBase
    {
        private static int Hp(EnemyController e) => e.Damageable.Health.Current;

        private IEnumerator FireOnce(Vector2 dir)
        {
            Input.AimWorld = PlayerPos + dir * 5f;
            yield return null;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
        }

        private static List<Projectile> PlayerShots() =>
            Projectile.Active.Where(p => p != null && p.Team == Team.Player && !p.Spent).ToList();

        private void Teleport(Vector2 at)
        {
            Player.Body.position = at;
            Player.transform.position = at;
        }

        private IEnumerator BecomeO()
        {
            LetterCharacter o = Loop.Roster.entries.Select(x => x.character).First(c => c != null && c.displayName == "O");
            Player.SetCharacter(o);
            Loop.StartRun(spawnRoster: false);
            yield return new WaitForFixedUpdate();
        }

        private IEnumerator Launch(Vector2 dir)
        {
            var roller = (RollerMoveset)Player.Moveset;
            Input.AimWorld = PlayerPos + dir * 6f;
            Input.FireHeld = true;
            yield return new WaitForSeconds(roller.ChargeMin + 0.05f);
            Input.FireHeld = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        // ---------- Per-shot behaviours ----------

        [UnityTest]
        public IEnumerator Pierce_HitsTwoNumbersInALine()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController a = SpawnStill(9, Vector2.right * 4f);
            EnemyController b = SpawnStill(9, Vector2.right * 7f);
            int ha = Hp(a), hb = Hp(b);
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(a) < ha, 2f, "the first number");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(hb, Hp(b), "a plain pellet stops at the first number");

            Assert.IsTrue(Loop.GrantUpgrade("strikethrough"));
            ha = Hp(a);
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(1, Player.Weapon.LastProjectile.Shot.Pierce);
            yield return WaitUntil(() => Hp(b) < hb, 2f, "the second number behind it");
            Assert.AreEqual(ha - 1, Hp(a));
            Assert.AreEqual(hb - 1, Hp(b));
        }

        [UnityTest]
        public IEnumerator WallBounce_ComesBackOffTheWall_AndHitsANumberBehindYou()
        {
            Loop.StartRun(spawnRoster: false);
            Teleport(new Vector2(20f, 0f));
            yield return new WaitForFixedUpdate();
            EnemyController behind = SpawnStill(9, Vector2.left * 6f);
            int hp = Hp(behind);
            yield return FireOnce(Vector2.right);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(hp, Hp(behind), "without bounces the shot dies on the wall");

            Assert.IsTrue(Loop.GrantUpgrade("backspace"));
            int bounces = Projectile.WallBouncesDone;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(behind) < hp, 2f, "the bounced shot to come back past you");
            Assert.That(Projectile.WallBouncesDone, Is.GreaterThan(bounces));
            Assert.AreEqual(Player.Character.maxHealth, Player.Damageable.Health.Current, "your own shot passes through you");
        }

        [UnityTest]
        public IEnumerator Ricochet_JumpsToASecondNumber()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("cross_reference"));
            EnemyController a = SpawnStill(9, Vector2.right * 5f);
            EnemyController b = SpawnStill(9, new Vector2(5f, 4f)); // off the line of fire
            int ha = Hp(a), hb = Hp(b), before = Projectile.RicochetsDone;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(b) < hb, 2f, "the ricochet to reach the second number");
            Assert.AreEqual(ha - 1, Hp(a));
            Assert.AreEqual(before + 1, Projectile.RicochetsDone);
        }

        [UnityTest]
        public IEnumerator Homing_CurvesIntoAnOffAxisNumber()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnStill(9, new Vector2(7f, 2.2f));
            int hp = Hp(e);
            yield return FireOnce(Vector2.right);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(hp, Hp(e), "a straight shot flies past");

            for (int i = 0; i < 3; i++) Assert.IsTrue(Loop.GrantUpgrade("ligature"));
            yield return FireOnce(Vector2.right);
            Projectile shot = Player.Weapon.LastProjectile;
            Assert.AreEqual(200f, shot.Shot.Homing, 1e-3f, "milestone 27: 100, then +50 a level");
            yield return new WaitForSeconds(0.12f);
            if (shot != null) Assert.Greater(shot.Velocity.y, 1f, "it bends toward the number");
            yield return WaitUntil(() => Hp(e) < hp, 2f, "the homing shot to land");
        }

        [UnityTest]
        public IEnumerator Split_FragmentsDamageANeighbour_AndDontSplitAgain()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("hyphenate"));
            EnemyController a = SpawnStill(9, Vector2.right * 4f);
            float reach = a.GetComponent<CircleCollider2D>().radius;
            Vector2 hitPoint = (Vector2)a.transform.position - Vector2.right * reach;
            // Right on the upper fragment's path (the fan for 2 is 60 degrees: +-30).
            Vector2 up = ShotRules.SplitFan(Vector2.right, 2)[1];
            EnemyController b = Spawner.SpawnEnemy(9, hitPoint + up * 2.2f);
            b.Pattern = new HoldStill();
            int ha = Hp(a), hb = Hp(b), splits = Projectile.SplitsDone;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(b) < hb, 2f, "a fragment to hit the neighbour");
            Assert.AreEqual(ha - 1, Hp(a));
            Assert.AreEqual(hb - 1, Hp(b), "a fragment does half damage, at least 1");
            Assert.AreEqual(splits + 1, Projectile.SplitsDone, "the fragment that hit b didn't split again");
        }

        [UnityTest]
        public IEnumerator Explosion_DamagesAnAdjacentNumber_NotAFarOne()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("page_break"));
            EnemyController a = SpawnStill(9, Vector2.right * 4f);
            EnemyController next = SpawnStill(9, new Vector2(4f, 1.1f));
            EnemyController far = SpawnStill(9, new Vector2(4f, 4f));
            int ha = Hp(a), hn = Hp(next), hf = Hp(far), blasts = Blast.Count;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(a) < ha, 2f, "the hit");
            yield return null;
            Assert.AreEqual(blasts + 1, Blast.Count);
            Assert.AreEqual(ha - 1, Hp(a), "the direct hit isn't hit twice");
            Assert.AreEqual(hn - 1, Hp(next), "half of 1, rounded up to 1");
            Assert.AreEqual(hf, Hp(far));
        }

        [UnityTest]
        public IEnumerator PierceAndExplode_ExplodesAtEveryNumberItPasses()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("strikethrough"));
            Assert.IsTrue(Loop.GrantUpgrade("page_break"));
            EnemyController a = SpawnStill(9, Vector2.right * 4f);
            EnemyController b = SpawnStill(9, Vector2.right * 8f);
            int hb = Hp(b), blasts = Blast.Count;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(b) < hb, 2f, "the pierced shot to reach b");
            yield return null;
            Assert.AreEqual(blasts + 2, Blast.Count, "one blast per number");
        }

        [UnityTest]
        public IEnumerator Crit_MultipliesDamage_AndPopsANumber()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("exclamation"));
            Player.Stats.CritChance = 1f; // force it
            EnemyController e = SpawnStill(9, Vector2.right * 4f);
            int hp = Hp(e), pops = FeelService.PopsShown, crits = Projectile.CritHits;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(e) < hp, 2f, "the crit");
            Assert.AreEqual(hp - 2, Hp(e), "a 1-damage pellet crits for 2");
            Assert.AreEqual(crits + 1, Projectile.CritHits);
            Assert.AreEqual(pops + 1, FeelService.PopsShown);
            Assert.AreEqual("2!", FeelService.LastPopText);

            Assert.IsTrue(Loop.GrantUpgrade("double_underline"));
            hp = Hp(e);
            yield return new WaitForSeconds(0.2f);
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(e) < hp, 2f, "the bigger crit");
            Assert.AreEqual(hp - 3, Hp(e), "Double Underline: x3");
        }

        [UnityTest]
        public IEnumerator Knockback_ShovesTheNumberFurther()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController plain = SpawnStill(9, new Vector2(4f, 0f));
            Vector2 start = plain.transform.position;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(plain) < plain.Damageable.Health.Max, 2f, "hit");
            yield return new WaitForSeconds(0.5f);
            float plainPush = Vector2.Distance(start, plain.transform.position);

            // Milestone 14: Em Dash is a dash card now (TechTreePlayTests); the shove of a hit is the Knockback stat's.
            Player.Stats.Knockback += 7f;
            EnemyController kicked = SpawnStill(9, new Vector2(0f, 4f));
            start = kicked.transform.position;
            yield return FireOnce(Vector2.up);
            yield return WaitUntil(() => Hp(kicked) < kicked.Damageable.Health.Max, 2f, "hit");
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(Vector2.Distance(start, kicked.transform.position), plainPush * 2f, "knockback shoves much further");
        }

        [UnityTest]
        public IEnumerator PiercingLightShots_StillCancelAgainstEnemyShots()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            Assert.IsTrue(Loop.GrantUpgrade("strikethrough"));
            EnemyController gun = SpawnStill(5, Vector2.right * 8f);
            gun.Weapon.FireVolley(gun.Cent, (Vector2)gun.transform.position + Vector2.left, Vector2.left, 1, 0f); // a light one
            Projectile enemyShot = gun.Weapon.LastProjectile;
            yield return FireOnce(Vector2.right);
            Projectile mine = Player.Weapon.LastProjectile;
            yield return WaitUntil(() => enemyShot == null, 1.5f, "the enemy shot to be cancelled");
            Assert.IsTrue(mine == null, "pierce is for numbers: a light shot still trades with a shot");
        }

        // ---------- Shot patterns ----------

        [UnityTest]
        public IEnumerator RearAndSideShots_FireBackAndOutOfEachSide()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("footnote"));
            Assert.IsTrue(Loop.GrantUpgrade("margin_notes"));
            yield return FireOnce(Vector2.up);
            List<Projectile> shots = PlayerShots();
            Assert.AreEqual(4, shots.Count, "forward, back, left, right");
            foreach (Vector2 dir in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                Assert.IsTrue(shots.Any(s => Vector2.Angle(s.Velocity, dir) < 5f), $"a shot heading {dir}");
        }

        [UnityTest]
        public IEnumerator Patterns_UseTheCapsLockWeapon_Too()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("footnote"));
            Player.FillShift(1f);
            Assert.IsTrue(Player.ActivateShift() && Player.CapsLocked);
            yield return new WaitForSeconds(0.1f);
            yield return FireOnce(Vector2.up);
            WeaponDefinition caps = Player.CurrentForm.capsWeapon;
            Projectile rear = PlayerShots().FirstOrDefault(s => Vector2.Angle(s.Velocity, Vector2.down) < 5f);
            Assert.IsNotNull(rear, "a rear shot");
            Assert.AreEqual(caps.damage, rear.Damage, "a CAPS LOCK bolt");
            Assert.IsTrue(rear.ClearsShots);
        }

        [UnityTest]
        public IEnumerator Burst_FiresNVolleysPerPull_ThenWaitsLonger()
        {
            Loop.StartRun(spawnRoster: false);
            WeaponDefinition pellet = Player.CurrentForm.weapon;
            Assert.IsTrue(Loop.GrantUpgrade("ellipsis"));
            int fired = Player.Weapon.ProjectilesFired;
            yield return FireOnce(Vector2.right);
            yield return new WaitForSeconds(0.3f);
            var patterns = ((ShooterMoveset)Player.Moveset).Patterns;
            Assert.AreEqual(3, Player.Weapon.ProjectilesFired - fired, "one pull = a burst of 3");
            Assert.AreEqual(2, patterns.BurstVolleys);
            Assert.AreEqual(pellet.fireInterval * ShotRules.BurstIntervalMul(2), Player.Weapon.LastShot.FireInterval, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Spiral_SpinsShotsAllAround_OnlyWhileFiring()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("spiral_bound"));
            Assert.IsTrue(Loop.GrantUpgrade("spiral_bound"));
            var patterns = ((ShooterMoveset)Player.Moveset).Patterns;
            Input.AimWorld = PlayerPos + Vector2.up * 5f;
            Input.FireHeld = true;
            yield return new WaitForSeconds(0.6f);
            Input.FireHeld = false;
            Assert.That(patterns.SpiralShotsFired, Is.GreaterThanOrEqualTo(6));
            Assert.IsTrue(PlayerShots().Any(s => s.Velocity.y < -5f), "some fly backwards: the stream goes all round");
            int fired = patterns.SpiralShotsFired;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(fired, patterns.SpiralShotsFired, "it stops when you let go");
        }

        [UnityTest]
        public IEnumerator OrbitingDaggers_HurtNumbersTheyTouch_AndBlockShots()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("dingbats"));
            yield return null;
            Assert.AreEqual(2, Player.Orbit.Count);
            EnemyController e = SpawnStill(9, Vector2.right * ShotRules.OrbitRadius);
            int hp = Hp(e);
            yield return WaitUntil(() => Hp(e) < hp, 2f, "a dagger to swing through the number");
            Assert.AreEqual(hp - 2, Hp(e), "2 damage a touch");
            Assert.That(Player.Orbit.HitsLanded, Is.GreaterThanOrEqualTo(1));

            EnemyController gun = SpawnStill(2, new Vector2(-8f, 8f));
            int blocked = Player.Orbit.ShotsBlocked;
            gun.Weapon.FireVolley(gun.Pellet, Player.Orbit.DaggerPosition(0), Vector2.up, 1, 0f);
            Projectile shot = gun.Weapon.LastProjectile;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(shot == null, "a dagger erases an enemy shot it touches");
            Assert.That(Player.Orbit.ShotsBlocked, Is.GreaterThan(blocked));
        }

        // ---------- The O ----------

        [UnityTest]
        public IEnumerator TheO_LaunchFiresARingOfSparks()
        {
            yield return BecomeO();
            Assert.IsTrue(Loop.GrantUpgrade("asterism"));
            yield return Launch(Vector2.right);
            Assert.AreEqual(6, Player.SparksFired);
            List<Projectile> sparks = PlayerShots();
            Assert.AreEqual(6, sparks.Count);
            Assert.IsTrue(sparks.Any(s => s.Velocity.x < -3f) && sparks.Any(s => s.Velocity.x > 3f), "all the way round");
        }

        [UnityTest]
        public IEnumerator TheO_SpraysSparksOffWalls()
        {
            yield return BecomeO();
            Assert.IsTrue(Loop.GrantUpgrade("hard_return"));
            Teleport(new Vector2(21.5f, 0f));
            var roller = (RollerMoveset)Player.Moveset;
            Input.Move = Vector2.right;
            yield return WaitUntil(() => roller.WallSprays > 0, 3f, "the O to hit the wall");
            Assert.AreEqual(4, Player.SparksFired);
            Assert.IsTrue(PlayerShots().All(s => s.Velocity.x < 0f), "sprayed back off the wall");
        }

        [UnityTest]
        public IEnumerator TheO_RamsCanCrit()
        {
            yield return BecomeO();
            Assert.IsTrue(Loop.GrantUpgrade("interrobang"));
            Player.Stats.CritChance = 1f;
            Spawner.CurrentHpMultiplier = 4f; // milestone 18: room for the whole crit (the ram hits harder now)
            EnemyController e = SpawnStill(9, Vector2.right * 2.5f);
            int hp = Hp(e), pops = FeelService.PopsShown;
            var roller = (RollerMoveset)Player.Moveset;
            yield return Launch(Vector2.right);
            yield return WaitUntil(() => roller.Hits > 0, 2f, "the ram");
            Assert.AreEqual(1, roller.CritHits);
            Assert.AreEqual(pops + 1, FeelService.PopsShown);
            Assert.That(hp - Hp(e), Is.GreaterThanOrEqualTo(ShotRules.CritDamage(Mathf.FloorToInt(roller.RamDamage), 2.5f)));
        }

        // ---------- Milestone-2 follow-ups ----------

        [UnityTest]
        public IEnumerator OffscreenSpawnSpots_GetEdgeArrows_DuringTheGetReadyBeat()
        {
            Loop.StartRun(spawnRoster: false);
            var indicators = Object.FindFirstObjectByType<OffscreenIndicators>();
            yield return null;
            Assert.AreEqual(0, indicators.IncomingCount);
            SpawnTelegraph.Show(PlayerPos + new Vector2(30f, 0f), null, null, Palette.ForDigit(4), 0.6f);
            SpawnTelegraph.Show(PlayerPos + new Vector2(2f, 0f), null, null, Palette.ForDigit(5), 0.6f); // on screen: no arrow
            yield return null;
            yield return null;
            Assert.AreEqual(1, indicators.IncomingCount, "one arrow, for the spot you can't see");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(0, indicators.IncomingCount, "gone once the wave pops in");
        }

        [UnityTest]
        public IEnumerator Bomb_FlashGlows_InsteadOfAGreyWash()
        {
            Loop.StartRun(spawnRoster: false);
            UnlockBombs();
            var hud = Object.FindFirstObjectByType<Hud>();
            Assert.AreEqual(0f, hud.GlowWeight);
            Assert.IsTrue(Player.TryBomb());
            yield return null;
            Assert.That(hud.GlowWeight, Is.GreaterThan(0.7f));
            Assert.That(hud.FlashAlpha, Is.LessThan(0.2f));
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(0f, hud.GlowWeight, 1e-3f, "and fades out");
        }

        // ---------- Many shots at once ----------

        [UnityTest]
        public IEnumerator AHeavyBuild_StaysUnderTheShotCap_AndThrowsNothing()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            foreach (string id in new[] { "ctrl_c", "ctrl_c", "ctrl_c", "ctrl_v", "spiral_bound", "spiral_bound", "spiral_bound",
                         "footnote", "footnote", "margin_notes", "margin_notes", "hyphenate", "hyphenate", "autorepeat",
                         "autorepeat", "dingbats", "ligature", "page_break", "strikethrough", "cross_reference", "backspace" })
                Loop.GrantUpgrade(id);
            Spawner.CurrentHpMultiplier = 30f;
            for (int i = 0; i < 10; i++) SpawnStill(i % 9 + 1, AimMath.Rotate(Vector2.right, i * 36f) * (4f + i % 3));
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            int peak = 0;
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                peak = Mathf.Max(peak, Projectile.PlayerShots);
                yield return null;
            }
            Input.FireHeld = false;
            Assert.That(peak, Is.GreaterThan(100), "a real bullet storm");
            Assert.That(peak, Is.LessThanOrEqualTo(ShotRules.MaxPlayerShots + 40), "extras stop at the cap (one volley may overshoot)");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
