using System.Collections;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GameOff.Game.Tests
{
    /// <summary>The O: momentum, charge-and-release launches with a shield arc, bouncing (o) vs smashing through (O).</summary>
    public class LetterOTests : ArenaTestBase
    {
        private RollerMoveset Roller => (RollerMoveset)Player.Moveset;
        private Vector2 Velocity => Player.Body.linearVelocity;

        private IEnumerator BecomeO()
        {
            LetterCharacter o = Loop.Roster.entries.Select(e => e.character).First(c => c != null && c.displayName == "O");
            Player.SetCharacter(o);
            Loop.StartRun(spawnRoster: false);
            yield return new WaitForFixedUpdate();
        }

        private IEnumerator ChargeAndRelease(Vector2 target, float holdSeconds)
        {
            Input.AimWorld = target;
            Input.FireHeld = true;
            yield return new WaitForSeconds(holdSeconds);
            Input.FireHeld = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator O_HasNoGun_AndAShowsNoShockwaveOnShift()
        {
            yield return BecomeO();
            Input.FireHeld = true;
            yield return new WaitForSeconds(0.2f);
            Input.FireHeld = false;
            Assert.AreEqual(0, Player.Weapon.ShotsFired);
            Assert.AreEqual("glyph_lower_o", Player.Glyph.sprite.name);
        }

        [UnityTest]
        public IEnumerator O_BuildsMomentum_AndCoastsAfterLettingGo()
        {
            yield return BecomeO();
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.15f);
            float early = Velocity.x;
            yield return new WaitForSeconds(0.5f);
            float later = Velocity.x;
            Assert.That(later, Is.GreaterThan(early + 1f), "speed builds up, not snaps");
            Assert.That(later, Is.LessThanOrEqualTo(Player.CurrentForm.moveSpeed + 0.5f), "capped at top speed");
            Input.Move = Vector2.zero;
            yield return new WaitForSeconds(0.2f);
            Assert.That(Velocity.x, Is.GreaterThan(2f), "keeps rolling");
            Assert.That(Velocity.x, Is.LessThan(later), "and slows down");
        }

        [UnityTest]
        public IEnumerator O_BouncesOffWalls()
        {
            yield return BecomeO();
            Rect b = Spawner.Bounds;
            Player.Body.position = new Vector2(b.xMax - 4f, 0f);
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.45f);
            Input.Move = Vector2.zero;
            yield return WaitUntil(() => Velocity.x < -1f, 2f, "bounce back off the right wall");
        }

        [UnityTest]
        public IEnumerator AimMarker_ShowsWhereALaunchWouldGo()
        {
            yield return BecomeO();
            Input.AimWorld = PlayerPos + new Vector2(-3f, 3f);
            yield return null;
            yield return null;
            Vector2 toMarker = ((Vector2)Roller.AimMarker.transform.position - PlayerPos).normalized;
            Assert.IsTrue(Roller.AimMarker.enabled);
            Assert.That(Vector2.Dot(toMarker, new Vector2(-1f, 1f).normalized), Is.GreaterThan(0.98f));
        }

        [UnityTest]
        public IEnumerator SmallO_MustChargeBeforeItLaunches_ReleasingEarlyFizzles()
        {
            yield return BecomeO();
            float min = Player.CurrentForm.chargeMin;
            Assert.That(min, Is.GreaterThan(0.1f));
            yield return ChargeAndRelease(PlayerPos + Vector2.up * 6f, min * 0.4f);
            Assert.AreEqual(0, Roller.Launches, "too early: nothing happens");

            Input.AimWorld = PlayerPos + Vector2.up * 6f;
            Input.FireHeld = true;
            yield return null;
            Assert.IsTrue(Roller.IsCharging);
            Assert.IsTrue(Roller.ChargeRing.enabled, "the charge ring shows the timer");
            float startSize = Roller.ChargeRing.transform.localScale.x;
            yield return new WaitForSeconds(min + 0.05f);
            Assert.IsTrue(Roller.ChargeReady);
            Assert.That(Roller.ChargeRing.transform.localScale.x, Is.LessThan(startSize), "ring closes in as it loads");
            Input.FireHeld = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(1, Roller.Launches);
            Assert.IsTrue(Roller.IsLaunching);
            Assert.IsTrue(Roller.ShieldArc.enabled, "shield arc on the front");
            Assert.That(Velocity.y, Is.GreaterThan(Player.CurrentForm.dashSpeed * 0.8f));
        }

        [UnityTest]
        public IEnumerator HoldingLonger_LaunchesHarder()
        {
            yield return BecomeO();
            var form = Player.CurrentForm;
            yield return ChargeAndRelease(PlayerPos + Vector2.up * 6f, form.chargeMin + 0.03f);
            float weak = Roller.LastLaunchPower;
            yield return new WaitForSeconds(form.launchSeconds * 1.6f + 0.3f);
            yield return ChargeAndRelease(PlayerPos + Vector2.down * 6f, form.chargeMax + 0.1f);
            float strong = Roller.LastLaunchPower;
            Assert.AreEqual(2, Roller.Launches);
            Assert.That(strong, Is.GreaterThan(weak + 0.5f));
            Assert.That(strong, Is.EqualTo(1f + form.launchPowerBonus).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator SmallO_ShieldHits_AndBouncesOff_WithoutGettingHurt()
        {
            yield return BecomeO();
            int playerHp = Player.Damageable.Health.Current;
            EnemyController e = SpawnStill(0, Vector2.right * 4f);
            int hp = e.Damageable.Health.Current;
            yield return ChargeAndRelease(e.transform.position, Player.CurrentForm.chargeMax);
            yield return WaitUntil(() => e.Damageable.Health.Current < hp, 2f, "a shield hit");
            Assert.That(Roller.Hits, Is.EqualTo(1));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(Velocity.x, Is.LessThan(0.5f), "the o bounces back off");
            Assert.IsFalse(Roller.IsLaunching, "shield drops after the hit");
            Assert.AreEqual(playerHp, Player.Damageable.Health.Current);
        }

        [UnityTest]
        public IEnumerator SmallO_RollsOnThroughANumberItDeletes_AndBouncesOffTheNextOneStanding()
        {
            // Milestone 18: only what's left standing bounces the o off (soaks: nearly every hit it took came in the beat after a
            // bounce). A full charge deletes a 1 and keeps going into a 0, which it can't delete in one, and bounces off that.
            yield return BecomeO();
            Vector2 start = PlayerPos;
            EnemyController one = SpawnStill(1, Vector2.right * 2.5f);
            EnemyController zero = SpawnStill(0, Vector2.right * 6.5f);
            int zeroHp = zero.Damageable.Health.Current;
            Assert.That(Roller.RamDamage * (1f + Player.CurrentForm.launchPowerBonus), Is.GreaterThanOrEqualTo(one.Damageable.Health.Current),
                "a full charge deletes a 1");
            yield return ChargeAndRelease(zero.transform.position, Player.CurrentForm.chargeMax + 0.05f);
            yield return WaitUntil(() => zero == null || zero.Damageable.Health.Current < zeroHp, 2f, "rolled through the 1 into the 0");
            Assert.IsTrue(one == null || !one.IsAlive, "the 1 is gone");
            Assert.AreEqual(1, Roller.RollThroughs, "rolled on through the 1");
            Assert.AreEqual(2, Roller.Hits);
            Assert.That(PlayerPos.x, Is.GreaterThan(start.x + 3f), "past where the 1 stood");
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsNotNull(zero);
            Assert.That(Velocity.x, Is.LessThan(0.5f), "bounced off the 0");
            Assert.IsFalse(Roller.IsLaunching);
        }

        [UnityTest]
        public IEnumerator TheShield_BreaksAFlashingNumberInOneHit_ButNotOneThatHasTurned()
        {
            // Milestone 18: Σ's numbers flash for 2 s before they SHIFT by themselves; the O's shield breaks one in a single ram.
            yield return BecomeO();
            Spawner.CurrentHpMultiplier = 3f;
            EnemyController flashing = SpawnStill(9, Vector2.right * 3f);
            ShiftFuse.Light(flashing, 30f);
            Assert.IsTrue(RollerMoveset.BreaksOnShield(flashing));
            Assert.That(flashing.Damageable.Health.Current, Is.GreaterThan(Roller.RamDamage * 2f), "far more HP than one ram");
            yield return ChargeAndRelease(flashing.transform.position, Player.CurrentForm.chargeMin + 0.05f);
            yield return WaitUntil(() => flashing == null || !flashing.IsAlive, 2f, "one ram breaks it");
            Assert.AreEqual(1, Roller.FlashBreaks);
            Assert.AreEqual(1, Roller.RollThroughs, "and the o rolls on through");

            yield return new WaitForSeconds(1f);
            EnemyController turned = SpawnStill(7, Vector2.right * 3f);
            ShiftFuse.Light(turned, 0.05f);
            yield return WaitUntil(() => turned.IsSymbol, 1f, "it SHIFTs by itself");
            Assert.IsFalse(RollerMoveset.BreaksOnShield(turned), "a symbol is just a symbol");
            int hp = turned.Damageable.Health.Current;
            yield return ChargeAndRelease(turned.transform.position, Player.CurrentForm.chargeMin + 0.05f);
            yield return WaitUntil(() => turned.Damageable.Health.Current < hp, 2f, "an ordinary ram");
            Assert.IsTrue(turned.IsAlive, "one ram doesn't break a symbol");
        }

        // ---------- Milestone 18: the O's own cards ----------

        [UnityTest]
        public IEnumerator Swash_ALaunchLeavesABurningStreak_ThatHurtsANumberOnIt_ThenBurnsOut()
        {
            yield return BecomeO();
            Assert.IsTrue(Loop.GrantUpgrade("swash"));
            Spawner.CurrentHpMultiplier = 10f;
            yield return ChargeAndRelease(PlayerPos + Vector2.right * 12f, Player.CurrentForm.chargeMin + 0.05f);
            yield return WaitUntil(() => Roller.Extras.StreakPoints >= 10, 1f, "a streak behind the launch");
            // A number walks onto the streak (here: lands on its middle, behind the O).
            EnemyController e = Spawner.SpawnEnemy(9, Roller.Extras.StreakPoint(0.4f));
            e.Pattern = new HoldStill();
            int hp = e.Damageable.Health.Current;
            yield return WaitUntil(() => Roller.Extras.SwashHits >= 2, 2f, "the number on it burns, again");
            Assert.Less(e.Damageable.Health.Current, hp);
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Streak), 0, "counted as the streak's");
            yield return WaitUntil(() => Roller.Extras.StreakPoints == 0, RollerRules.SwashSeconds(1) + 1.5f, "it burns out");
        }

        [UnityTest]
        public IEnumerator Tab_ARamKnocksANumberIntoAnother_BothTakeASlam_AndAreStunned()
        {
            yield return BecomeO();
            Assert.IsTrue(Loop.GrantUpgrade("tab"));
            Spawner.CurrentHpMultiplier = 10f;
            EnemyController hit = SpawnStill(9, Vector2.right * 2.5f);
            EnemyController behind = SpawnStill(9, Vector2.right * 5.2f);
            int hpBehind = behind.Damageable.Health.Current;
            yield return ChargeAndRelease(hit.transform.position, Player.CurrentForm.chargeMin + 0.05f);
            yield return WaitUntil(() => Roller.Extras.Slams > 0, 2f, "knocked into the one behind it");
            Assert.Less(behind.Damageable.Health.Current, hpBehind, "the one it hit takes the slam too");
            Assert.IsFalse(hit.CanAct, "stunned");
            Assert.IsFalse(behind.CanAct, "both");
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Knock), 0);
            Assert.AreEqual(2, RollerRules.TabSlamDamage(4, 1), "at least 2");
            Assert.AreEqual(8, RollerRules.TabSlamDamage(10, 2), "3/4 at level 2");
        }

        [UnityTest]
        public IEnumerator DotLeader_ALaunchDropsDots_ThatArmAndBurstOnANumber()
        {
            yield return BecomeO();
            Assert.IsTrue(Loop.GrantUpgrade("dot_leader"));
            yield return ChargeAndRelease(PlayerPos + Vector2.right * 14f, Player.CurrentForm.chargeMax);
            yield return WaitUntil(() => !Roller.IsLaunching, 2f, "the launch");
            Assert.AreEqual(RollerRules.DotsPerLaunch(1), Roller.Extras.DotsDropped, "a row of dots behind it");
            yield return new WaitForSeconds(RollerRules.DotArmSeconds + 0.1f);
            Assert.AreEqual(0, Roller.Extras.DotBursts, "nothing set them off yet");
            // A number walked onto the first dot (spawned on top of it) sets it off.
            Spawner.CurrentHpMultiplier = 10f;
            Vector2 firstDot = Roller.Extras.DotPosition(0);
            EnemyController e = Spawner.SpawnEnemy(9, firstDot);
            e.Pattern = new HoldStill();
            int hp = e.Damageable.Health.Current;
            yield return WaitUntil(() => Roller.Extras.DotBursts > 0, 1f, "a dot bursts");
            Assert.Less(e.Damageable.Health.Current, hp);
            Assert.Greater(Loop.RunStats.DealtBy(Dealer.Mine), 0);
        }

        [UnityTest]
        public IEnumerator O_IsHurtWhileCharging_ByAHitAndByAShot_ButNotWhileLaunching()
        {
            yield return BecomeO();
            int hp = Player.Damageable.Health.Current;
            Input.AimWorld = PlayerPos + Vector2.up * 6f;
            Input.FireHeld = true;
            yield return null;
            Assert.IsTrue(Roller.IsCharging);
            // Milestone 27 (the designer): the wind-up can be hit.
            Assert.IsFalse(Roller.DamageImmune, "charging: no longer untouchable");
            Assert.IsFalse(Player.ContactImmune);
            Assert.IsTrue(Player.Damageable.ApplyDamage(8, Team.Enemy, Vector2.up), "charging: a hit lands");
            Assert.AreEqual(hp - Mathf.FloorToInt(8 * RollerRules.ChargeDamageMul), Player.Damageable.Health.Current, "braced: 3/4 of it");
            hp = Player.Damageable.Health.Current;
            // A real enemy shot too, once the hit's grace is over.
            yield return new WaitForSeconds(Player.Character.hurtInvulnerability + 0.1f);
            Assert.IsTrue(Roller.IsCharging, "still charging");
            Projectile shot = EnemyShot(PlayerPos + Vector2.right * 1.6f, Vector2.left);
            int damage = shot.Damage;
            yield return WaitUntil(() => shot == null || shot.Spent, 1f, "the shot reaches the charging O");
            Assert.AreEqual(hp - Mathf.FloorToInt(damage * RollerRules.ChargeDamageMul), Player.Damageable.Health.Current, "the shot hurt it");
            Assert.AreEqual(0, Roller.ShotsCaught, "only a launch catches shots");
            Input.FireHeld = false;
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(Roller.IsLaunching);
            hp = Player.Damageable.Health.Current;
            Assert.IsFalse(Player.Damageable.ApplyDamage(3, Team.Enemy, Vector2.up), "launching: immune");
            Assert.AreEqual(hp, Player.Damageable.Health.Current);
            yield return new WaitForSeconds(Player.CurrentForm.launchSeconds * 2f + 0.5f);
            Assert.IsTrue(Player.Damageable.ApplyDamage(1, Team.Enemy, Vector2.up), "back to normal after");
        }

        /// <summary>An enemy pellet (the plain numbers' shot) fired from <paramref name="at"/>.</summary>
        private Projectile EnemyShot(Vector2 at, Vector2 dir, bool parked = false)
        {
            WeaponDefinition pellet = _pelletDef;
            if (pellet == null)
            {
                EnemyController e = Spawner.SpawnEnemy(1, PlayerPos + Vector2.down * 30f);
                pellet = _pelletDef = e.Pellet;
                Object.Destroy(e.gameObject);
            }
            Projectile p = Object.Instantiate(pellet.projectilePrefab);
            p.Launch(at, dir, pellet, Team.Enemy);
            if (parked) p.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
            return p;
        }

        private WeaponDefinition _pelletDef;

        /// <summary>The O at the bottom of the arena, still: room above it for a launch.</summary>
        private IEnumerator ToTheBottom()
        {
            Player.Body.position = new Vector2(Spawner.Bounds.center.x, Spawner.Bounds.yMin + 2f);
            Player.Body.linearVelocity = Vector2.zero;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        /// <summary>A line of enemy shots standing in the air straight above the O, <paramref name="gap"/> apart.</summary>
        private Projectile[] ParkShots(int n, float from, float gap)
        {
            var list = new Projectile[n];
            for (int i = 0; i < n; i++) list[i] = EnemyShot(PlayerPos + Vector2.up * (from + gap * i), Vector2.down, parked: true);
            return list;
        }

        // ---------- Milestone 27: shots slow a launch ----------

        [UnityTest]
        public IEnumerator ALaunch_ErasesTheShotsItHits_EachSlowsIt_AndEnoughStopIt()
        {
            yield return BecomeO();
            yield return ToTheBottom();
            Projectile[] shots = ParkShots(10, 1.4f, 0.55f);
            yield return new WaitForFixedUpdate();
            int hp = Player.Damageable.Health.Current;
            yield return ChargeAndRelease(PlayerPos + Vector2.up * 8f, Player.CurrentForm.chargeMin + 0.03f);
            Assert.AreEqual(1, Roller.Launches);
            float lastShare = 1f;
            bool slowed = false;
            for (float t = 0f; t < 1.5f && Roller.LaunchesStopped == 0; t += Time.fixedDeltaTime)
            {
                if (Roller.IsLaunching && Roller.ShotsCaught > 0)
                {
                    Assert.LessOrEqual(Roller.LaunchSpeedShare, lastShare + 1e-4f, "it only ever slows");
                    if (Roller.LaunchSpeedShare < 0.99f) slowed = true;
                    lastShare = Roller.LaunchSpeedShare;
                }
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(slowed, "each shot took some of its speed");
            Assert.AreEqual(1, Roller.LaunchesStopped, "enough shots stopped it");
            Assert.IsFalse(Roller.IsLaunching);
            int caught = Roller.ShotsCaught;
            Assert.That(caught, Is.InRange(2, 5), "a plain small o gets through a few");
            Assert.AreEqual(caught, shots.Count(s => s == null || s.Spent), "the ones it hit are erased");
            Assert.Greater(shots.Count(s => s != null && !s.Spent), 3, "the rest are still there");
            Assert.AreEqual(hp, Player.Damageable.Health.Current, "the shots it ran into didn't hurt it");
        }

        [UnityTest]
        public IEnumerator WreckingBall_PloughsThroughShots_AndAStrongerLaunchGetsFurther()
        {
            yield return BecomeO();
            // Damage cards first: Full Stop at its top level and Heavy Metal push through more than the plain o does.
            for (int i = 0; i < UpgradeCatalog.Get("full_stop").MaxStacks; i++) Assert.IsTrue(Loop.GrantUpgrade("full_stop"));
            Assert.IsTrue(Loop.GrantUpgrade("heavy_metal"));
            yield return ToTheBottom();
            ParkShots(10, 1.6f, 0.55f);
            yield return new WaitForFixedUpdate();
            yield return ChargeAndRelease(PlayerPos + Vector2.up * 8f, Player.CurrentForm.chargeMax * 0.8f);
            yield return WaitUntil(() => !Roller.IsLaunching, 2f, "the launch ends");
            int strong = Roller.ShotsCaught;
            Assert.Greater(strong, RollerRules.ShotsToStop(PlayerHp.Pellet, Player.CurrentForm.ramDamage * 1.4f),
                "more than a plain o's few");
            foreach (Projectile p in Projectile.Active.ToList()) if (p != null) Object.Destroy(p.gameObject);
            yield return new WaitForSeconds(0.6f);

            Assert.IsTrue(Loop.GrantUpgrade("wrecking_ball"));
            yield return ToTheBottom();
            int stopped = Roller.LaunchesStopped, before = Roller.ShotsCaught;
            Projectile[] shots = ParkShots(8, 1.6f, 0.5f);
            yield return new WaitForFixedUpdate();
            yield return ChargeAndRelease(PlayerPos + Vector2.up * 8f, Player.CurrentForm.chargeMin + 0.05f);
            yield return WaitUntil(() => !Roller.IsLaunching, 2f, "the launch ends");
            Assert.AreEqual(stopped, Roller.LaunchesStopped, "nothing stops a wrecking ball");
            Assert.GreaterOrEqual(Roller.ShotsCaught - before, 6, "it ran through the line");
            Assert.GreaterOrEqual(shots.Count(s => s == null || s.Spent), 6, "erasing them");
        }

        [UnityTest]
        public IEnumerator ShiftedO_PowersThroughContact_CapsLockOTakesHalfDamage()
        {
            yield return BecomeO();
            Player.FillShift(0.5f);
            Player.ActivateShift();
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(Player.ContactImmune, "shifted O ignores touches");
            Player.ResetShift();
            Player.FillShift(1f);
            Player.ActivateShift();
            Assert.IsTrue(Player.CapsLocked);
            int hp = Player.Damageable.Health.Current;
            Assert.IsTrue(Player.Damageable.ApplyDamage(4, Team.Enemy, Vector2.up));
            Assert.AreEqual(hp - 2, Player.Damageable.Health.Current, "CAPS LOCK O takes half");
        }

        [UnityTest]
        public IEnumerator SmallToBigO_SendsAShockwave()
        {
            yield return BecomeO();
            EnemyController e = SpawnStill(9, Vector2.right * 3f);
            Player.FillShift(0.3f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsNotNull(Player.LastRipple);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(DigitRules.HpForDigit(9) - Player.Character.rippleDamage, e.Damageable.Health.Current);
        }

        [UnityTest]
        public IEnumerator BigO_LaunchesInstantly_AndSmashesThroughSeveralEnemies()
        {
            yield return BecomeO();
            Player.FillShift(0.5f);
            Player.ActivateShift();
            yield return new WaitForSeconds(0.6f); // let the ripple pass
            Assert.AreEqual(0f, Player.CurrentForm.chargeMin, "big O needs no charge");
            var a = SpawnStill(0, Vector2.up * 8.5f);
            var b = SpawnStill(0, Vector2.up * 11f);
            int hp = a.Damageable.Health.Current;
            yield return ChargeAndRelease(PlayerPos + Vector2.up * 12f, 0.02f);
            Assert.AreEqual(1, Roller.Launches, "a tap is enough");
            yield return WaitUntil(() => Roller.Hits >= 2 || !Roller.IsLaunching, 2f, "smash through");
            Assert.That(Roller.Hits, Is.GreaterThanOrEqualTo(2), "went through the first and hit the second");
            Assert.That(hp - a.Damageable.Health.Current, Is.GreaterThanOrEqualTo(8), "big hits");
            Assert.That(PlayerPos.y, Is.GreaterThan(9f), "didn't stop at the first one");
        }

        [UnityTest]
        public IEnumerator Streaks_TrailBehindAtSpeed()
        {
            yield return BecomeO();
            var trail = Object.FindFirstObjectByType<TrailRenderer>(FindObjectsInactive.Exclude);
            yield return ChargeAndRelease(PlayerPos + Vector2.right * 6f, Player.CurrentForm.chargeMin + 0.1f);
            yield return new WaitForFixedUpdate();
            yield return null;
            var streaks = Object.FindObjectsByType<TrailRenderer>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Streaks");
            Assert.IsNotNull(streaks);
            Assert.IsTrue(streaks.emitting);
        }
    }
}
