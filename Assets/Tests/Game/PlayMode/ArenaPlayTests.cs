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
    /// <summary>The run loop, waves, the A, the SHIFT meter, digits, HUD helpers and character select.</summary>
    public class ArenaPlayTests : ArenaTestBase
    {
        private void KillAll()
        {
            // A few passes: a brood number's hatchlings (wave 8 affixes) join the field as it goes.
            for (int pass = 0; pass < 4 && Spawner.AliveCount > 0; pass++)
                foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                    if (e != null) e.Damageable.ApplyDamage(999, Team.Player, Vector2.up);
        }

        [UnityTest]
        public IEnumerator Boots_InTitle_WithControlsLocked()
        {
            Assert.AreEqual(RunState.Title, Loop.State);
            Assert.IsFalse(Player.ControlsEnabled);
            Assert.AreEqual(0, Loop.EnemiesRemaining);
            Vector2 start = PlayerPos;
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.2f);
            Assert.That(Vector2.Distance(start, PlayerPos), Is.LessThan(0.01f), "player moved on the title screen");
        }

        [UnityTest]
        public IEnumerator StartRun_SpawnsWaveOne_AndShiftKeys_AwayFromThePlayer()
        {
            Loop.StartRun();
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual(1, Loop.Waves.CurrentWave);
            Assert.AreEqual(WavePlan.Size(0), Loop.EnemiesRemaining);
            foreach (var e in Spawner.Alive)
            {
                Assert.That(Vector2.Distance(e.transform.position, PlayerPos), Is.GreaterThan(6.5f), e.name);
                Assert.IsFalse(e.IsSymbol);
                Assert.That(e.Digit, Is.InRange(1, 3), "wave 1 uses small numbers");
            }
            Assert.AreEqual(7, Loop.PowerUps.ActiveCount);
            foreach (var p in PowerUp.Active)
                Assert.That(Vector2.Distance(p.transform.position, PlayerPos), Is.GreaterThan(4f));
        }

        /// <summary>Clear the field, wait for the between-waves draft, take the first card.</summary>
        private IEnumerator ClearAndPick()
        {
            Loop.DraftDelay = 0.1f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "draft screen");
            Assert.IsTrue(Loop.PickAndStart(0));
        }

        [UnityTest]
        public IEnumerator ClearingAWave_BringsTheNextOne_Stronger()
        {
            Loop.StartRun();
            yield return null;
            yield return ClearAndPick();
            yield return WaitUntil(() => Loop.Waves.CurrentWave == 2 && Spawner.AliveCount > 0, 3f, "wave 2");
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual(WavePlan.Size(1), Spawner.AliveCount);
            Assert.That(Spawner.Alive[0].HpMultiplier, Is.GreaterThan(WavePlan.HpMultiplier(0)), "tougher than wave 1 (milestone 19: x0.65 a number, rising)");
            Assert.That(Spawner.Alive[0].Power, Is.GreaterThan(1f));
        }

        [UnityTest]
        public IEnumerator ClearingWave9_LeadsToTheBoss_AndDeletingItWinsTheRun()
        {
            Loop.StartRun(startWave: WavePlan.Count);
            yield return null;
            Assert.AreEqual(WavePlan.Count, Loop.Waves.CurrentWave);
            Assert.AreEqual(10, Loop.Waves.TotalWaves, "9 waves of numbers, then the boss on 10");
            Assert.That(Spawner.Alive.Count(e => e.Digit == 9), Is.GreaterThanOrEqualTo(3), "wave 9 brings a group of 9s");
            Loop.DraftDelay = 0.1f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "a draft before the boss");
            Assert.IsTrue(Loop.PickAndStart(0));
            yield return WaitUntil(() => Loop.Boss != null, 3f, "the boss");
            Assert.AreEqual(WavePlan.BossWave, Loop.Waves.CurrentWave);
            Assert.IsTrue(Loop.Waves.BossWaveNow);
            Loop.Waves.BossOutroSeconds = 0.3f;
            Loop.Boss.DebugKill();
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State, "its death plays before the win");
            yield return WaitUntil(() => Loop.State == RunState.Won, 3f, "the win");
        }

        [UnityTest]
        public IEnumerator Player_MovesWithInput()
        {
            Loop.StartRun(spawnRoster: false);
            Vector2 start = PlayerPos;
            Input.Move = Vector2.right;
            yield return new WaitForSeconds(0.5f);
            Input.Move = Vector2.zero;
            Assert.That(PlayerPos.x - start.x, Is.GreaterThan(2f));
            Assert.That(Mathf.Abs(PlayerPos.y - start.y), Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator Player_PointsTopOfGlyphAtCursor_AndShotsLeaveFromTheTip()
        {
            Loop.StartRun(spawnRoster: false);
            foreach (Vector2 dir in new[] { Vector2.right, new Vector2(-1f, -1f).normalized, Vector2.up, Vector2.down })
            {
                Input.AimWorld = PlayerPos + dir * 5f;
                yield return null;
                Assert.That(Vector2.Dot(Player.Facing, dir), Is.GreaterThan(0.995f), $"aim logic {dir}");
                yield return new WaitForSeconds(0.1f); // rendered glyph follows the interpolated body
                Assert.That(Vector2.Dot(Player.transform.up, dir), Is.GreaterThan(0.995f), $"glyph facing {dir}");
            }

            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            yield return new WaitForSeconds(0.1f);
            int before = Player.Weapon.ShotsFired;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            Assert.AreEqual(before + 1, Player.Weapon.ShotsFired);
            Projectile shot = Player.Weapon.LastProjectile;
            Vector2 v = shot.GetComponent<Rigidbody2D>().linearVelocity;
            Assert.That(Vector2.Dot(v.normalized, Vector2.right), Is.GreaterThan(0.995f));
            Assert.That(shot.transform.position.x, Is.GreaterThan(PlayerPos.x + 0.2f), "shot should spawn at the glyph tip");
        }

        [UnityTest]
        public IEnumerator HoldingFire_RespectsFireRate()
        {
            Loop.StartRun(spawnRoster: false);
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            float interval = Player.CurrentForm.weapon.fireInterval;
            int before = Player.Weapon.ShotsFired;
            yield return new WaitForSeconds(1f);
            Input.FireHeld = false;
            int shots = Player.Weapon.ShotsFired - before;
            Assert.That(shots, Is.InRange(Mathf.FloorToInt(0.6f / interval), Mathf.CeilToInt(1f / interval) + 1));
        }

        [UnityTest]
        public IEnumerator ShiftedA_FiresATripleSpreadOfBigStrongBolts()
        {
            Loop.StartRun(spawnRoster: false);
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            Projectile pellet = Player.Weapon.LastProjectile;
            Assert.IsFalse(Player.IsUpper);

            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            yield return new WaitForSeconds(0.25f);
            Assert.IsTrue(Player.IsUpper);
            Assert.AreSame(Player.Character.upperForm.sprite, Player.Glyph.sprite);
            int shotsBefore = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Count(p => p.Team == Team.Player);
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            Projectile bolt = Player.Weapon.LastProjectile;
            int shotsAfter = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Count(p => p.Team == Team.Player);

            Assert.That(shotsAfter - shotsBefore, Is.EqualTo(3), "three bolts per shot");
            Assert.That(bolt.Damage, Is.GreaterThanOrEqualTo(pellet.Damage * 2), "A should hit harder");
            Assert.That(bolt.Scale, Is.GreaterThan(pellet.Scale * 2f));
        }

        [UnityTest]
        public IEnumerator ShiftKeys_FillTheMeter_PressingShiftSpendsIt_UntilItDrains()
        {
            Loop.StartRun(spawnRoster: false);
            PowerUp key = Loop.PowerUps.SpawnAt(PlayerPos + Vector2.right * 2.5f);
            Input.Move = Vector2.right;
            yield return WaitUntil(() => Player.ShiftMeter > 0f, 2f, "player to grab the SHIFT key");
            Input.Move = Vector2.zero;
            Assert.IsTrue(key == null, "collected key should be gone");
            Assert.AreEqual(Player.Character.shiftPerPickup, Player.ShiftMeter, 1e-4f);
            Assert.IsFalse(Player.IsUpper, "a key only fills the meter");

            Input.ShiftHeld = true;
            yield return null;
            Input.ShiftHeld = false;
            Assert.IsTrue(Player.IsShifted && Player.IsUpper);
            Assert.IsFalse(Player.CapsLocked);
            Assert.IsNull(Player.LastRipple, "A's shift has no shockwave");
            float expected = Player.Character.shiftPerPickup * Player.Character.shiftSeconds;
            Assert.That(Player.UpperTimeRemaining, Is.EqualTo(expected).Within(0.2f));

            yield return new WaitForSeconds(expected + 0.3f);
            Assert.IsFalse(Player.IsUpper);
            Assert.AreEqual(0f, Player.ShiftMeter, 1e-4f);
            Assert.IsFalse(Player.ActivateShift(), "can't shift on an empty meter");
        }

        [UnityTest]
        public IEnumerator WhileShifted_KeysDontTopUpTheMeter_TheyStayOnTheField()
        {
            Loop.StartRun(spawnRoster: false);
            Player.FillShift(0.4f);
            Player.ActivateShift();
            float meter = Player.ShiftMeter;
            PowerUp key = Loop.PowerUps.SpawnAt(PlayerPos);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(key != null, "key stays on the field");
            Assert.That(Player.ShiftMeter, Is.LessThanOrEqualTo(meter), "no top-up while shifted");
        }

        [UnityTest]
        public IEnumerator ClearingAWave_RemovesKeys_AndEmptiesTheMeter_ThenKeysReturn()
        {
            Loop.StartRun();
            yield return null;
            Assert.That(Loop.PowerUps.ActiveCount, Is.GreaterThan(0));
            Player.FillShift(1f);
            Player.ActivateShift();
            KillAll();
            yield return null;
            Assert.AreEqual(0, Loop.PowerUps.ActiveCount, "keys vanish when the wave ends");
            Assert.AreEqual(0f, Player.ShiftMeter, "meter back to zero");
            Assert.IsFalse(Player.IsShifted);
            yield return ClearAndPick();
            yield return WaitUntil(() => Loop.Waves.CurrentWave == 2 && !Loop.Waves.InBreak, 3f, "wave 2");
            yield return null;
            Assert.That(Loop.PowerUps.ActiveCount, Is.GreaterThan(0), "keys come back with the next wave");
        }

        [UnityTest]
        public IEnumerator Keys_StopAppearing_OnceEveryNumberHasShifted()
        {
            Loop.StartRun();
            yield return null;
            foreach (var e in Spawner.Alive.ToList()) e.BecomeSymbol();
            Loop.PowerUps.ClearAll();
            Assert.IsFalse(Loop.PowerUps.AnyoneToShift);
            Loop.PowerUps.Refill();
            Assert.AreEqual(0, Loop.PowerUps.ActiveCount);
        }

        [UnityTest]
        public IEnumerator Shots_CancelEachOther_HeavyShotsPlowThrough()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            EnemyController gun = SpawnStill(5, Vector2.right * 8f);
            int cleared = Projectile.ShotsCleared;

            // Light vs light: both vanish.
            // A light enemy shot (the ¢; the * star's take two of yours since milestone 11: CoreFeelPlayTests).
            gun.Weapon.FireVolley(gun.Cent, (Vector2)gun.transform.position + Vector2.left * 1f, Vector2.left, 1, 0f);
            Projectile enemyShot = gun.Weapon.LastProjectile;
            Input.AimWorld = gun.transform.position;
            yield return new WaitForSeconds(0.1f);
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            Projectile mine = Player.Weapon.LastProjectile;
            yield return WaitUntil(() => enemyShot == null, 1.5f, "enemy shot cancelled");
            Assert.IsTrue(mine == null, "my light shot is used up too");
            Assert.That(Projectile.ShotsCleared, Is.GreaterThanOrEqualTo(cleared + 2));

            // Heavy (shifted) vs light: the enemy shot vanishes, the bolt keeps going.
            Player.FillShift(0.5f);
            Player.ActivateShift();
            yield return new WaitForSeconds(0.2f);
            gun.Weapon.FireVolley(gun.Pellet, (Vector2)gun.transform.position + Vector2.left * 1f, Vector2.left, 1, 0f);
            enemyShot = gun.Weapon.LastProjectile;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            Projectile[] bolts = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Where(p => p.Team == Team.Player).ToArray();
            yield return WaitUntil(() => enemyShot == null, 1.5f, "enemy shot cleared");
            Assert.IsTrue(bolts.Any(b => b != null && !b.Spent), "the heavy bolts survive");
        }

        [UnityTest]
        public IEnumerator FullMeter_IsCapsLock_BiggerRipple_MuchLongerShift()
        {
            Loop.StartRun(spawnRoster: false);
            for (int i = 0; i < 10; i++) Player.FillShift(Player.Character.shiftPerPickup);
            Assert.IsTrue(Player.CapsLockReady);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            Assert.That(Player.UpperTimeRemaining, Is.EqualTo(Player.Character.capsLockSeconds).Within(0.1f));
            yield return new WaitForSeconds(0.6f);
            Assert.That(Player.UpperTimeRemaining, Is.GreaterThan(Player.Character.shiftSeconds), "outlasts a normal full shift");

            // Looks different and hits harder: gold, five bolts.
            Assert.That(Vector4.Distance(Player.Glyph.color, Player.CurrentForm.capsColor), Is.LessThan(0.6f), "gold glyph");
            int before = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Count(p => p.Team == Team.Player);
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            int after = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Count(p => p.Team == Team.Player);
            Assert.AreEqual(Player.CurrentForm.capsWeapon.projectilesPerShot, after - before);
            Assert.AreEqual(Player.CurrentForm.capsWeapon.damage, Player.Weapon.LastProjectile.Damage);
        }

        [UnityTest]
        public IEnumerator ShootingADigit_KeepsItsIdentity_ShowsAnHpBar_ThenDeletesIt_AndPays()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnStill(3, Vector2.up * 5f);
            int hp = DigitRules.HpForDigit(3);
            Input.AimWorld = e.transform.position;
            Input.FireHeld = true;
            yield return WaitUntil(() => e == null || e.Damageable.Health.Current < hp, 2f, "first hit");
            Assert.IsTrue(e != null);
            Assert.AreEqual("glyph_digit_3", e.Glyph.sprite.name, "a digit keeps its identity when hit");
            Assert.IsTrue(e.HpBar.enabled, "damage shows on the HP bar");

            yield return WaitUntil(() => e == null, 3f, "digit destroyed");
            Input.FireHeld = false;
            Assert.AreEqual(RunState.Won, Loop.State);
            Assert.AreEqual(SymbolRules.KillReward(3, false), Loop.Wallet.Money);
        }

        [UnityTest]
        public IEnumerator BiggerNumbers_HaveMoreHealth()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.AreEqual(6, SpawnStill(1, Vector2.up * 6f).Damageable.Health.Max);
            Assert.AreEqual(18, SpawnStill(9, Vector2.down * 6f).Damageable.Health.Max);
            Assert.AreEqual(20, SpawnStill(0, Vector2.left * 6f).Damageable.Health.Max);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Digits_IgnoreFriendlyFire()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnStill(4, Vector2.up * 8f);
            Assert.IsFalse(e.Damageable.ApplyDamage(1, Team.Enemy, Vector2.up));
            Assert.IsFalse(Player.Damageable.ApplyDamage(1, Team.Player, Vector2.up));
            yield return null;
            Assert.AreEqual(DigitRules.HpForDigit(4), e.Damageable.Health.Current);
        }

        [UnityTest]
        public IEnumerator Digits_WanderAround()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = Spawner.SpawnEnemy(7, PlayerPos + new Vector2(12f, 6f), patternSeed: 3);
            Vector2 start = e.transform.position;
            yield return new WaitForSeconds(1f);
            Assert.That(Vector2.Distance(start, e.transform.position), Is.GreaterThan(0.8f));
        }

        [UnityTest]
        public IEnumerator Digits_RaceToShiftKeys_AndShiftIntoTheirSymbol()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = Spawner.SpawnEnemy(1, PlayerPos + new Vector2(10f, 0f), patternSeed: 5);
            PowerUp key = Loop.PowerUps.SpawnAt(PlayerPos + new Vector2(10f, 4f));
            yield return WaitUntil(() => e.IsSymbol, 5f, "digit to reach the SHIFT key");
            Assert.IsTrue(key == null, "key should be used up");
            Assert.AreEqual('!', e.GlyphChar);
            Assert.AreEqual("glyph_sym_excl", e.Glyph.sprite.name);
            Assert.IsInstanceOf<BatAbility>(e.Ability);
        }

        [UnityTest]
        public IEnumerator TouchingADigit_HurtsThePlayer_OncePerInvulnerabilityWindow()
        {
            Loop.StartRun(spawnRoster: false);
            int max = Player.Damageable.Health.Max;
            EnemyController e = Spawner.SpawnEnemy(9, PlayerPos + Vector2.right * 2f);
            e.Pattern = new Charge();
            yield return WaitUntil(() => Player.Damageable.Health.Current < max, 3f, "contact damage");
            Assert.AreEqual(max - PlayerHp.DigitTouch, Player.Damageable.Health.Current);
            yield return new WaitForSeconds(Player.Character.hurtInvulnerability * 0.5f);
            Assert.AreEqual(max - PlayerHp.DigitTouch, Player.Damageable.Health.Current, "should be invulnerable right after a hit");
        }

        [UnityTest]
        public IEnumerator Dying_LosesTheRun_AndRestartGivesACleanRun()
        {
            Loop.StartRun();
            Loop.Wallet.Add(50);
            Player.FillShift(0.6f);
            yield return null;
            Player.Damageable.ApplyDamage(999, Team.Enemy, Vector2.up);
            Assert.AreEqual(RunState.Lost, Loop.State);
            Assert.IsFalse(Player.ControlsEnabled);

            GameLoop old = Loop;
            Loop.Restart();
            yield return WaitUntil(() => { var l = Object.FindFirstObjectByType<GameLoop>(); return l != null && l != old; }, 5f, "scene reload");
            yield return null;
            var fresh = Object.FindFirstObjectByType<GameLoop>();
            Assert.AreEqual(RunState.Title, fresh.State);
            Assert.AreEqual(0, fresh.EnemiesRemaining);
            Assert.AreEqual(0, fresh.Wallet.Money);
            Assert.AreEqual(0f, fresh.Player.ShiftMeter);
            Assert.AreEqual(fresh.Player.Damageable.Health.Max, fresh.Player.Damageable.Health.Current);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(0, PowerUp.Active.Count, "no leftover power-ups from the last run");

            fresh.OpeningPreview = false; // a new scene: in the wave at once, as before (milestone 17 opens on START WAVE)
            fresh.Difficulty = Difficulty.Flat; // and the plan's own numbers, as the test base sets it (milestone 24)
            fresh.StartRun();
            Assert.AreEqual(RunState.Running, fresh.State);
            Assert.AreEqual(1, fresh.Waves.CurrentWave);
            Assert.AreEqual(WavePlan.Size(0), fresh.EnemiesRemaining);
        }

        [UnityTest]
        public IEnumerator Pause_FreezesTheGame_AndResumeContinues()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.Pause();
            Assert.AreEqual(RunState.Paused, Loop.State);
            Assert.AreEqual(0f, Time.timeScale);
            Vector2 start = PlayerPos;
            Input.Move = Vector2.right;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(Vector2.Distance(start, PlayerPos), Is.LessThan(0.01f));
            Loop.Resume();
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual(1f, Time.timeScale);
            yield return new WaitForSeconds(0.2f);
            Assert.That(PlayerPos.x, Is.GreaterThan(start.x + 0.3f));
        }

        [UnityTest]
        public IEnumerator Walls_KeepThePlayerInTheArena()
        {
            Loop.StartRun(spawnRoster: false);
            Rect bounds = Spawner.Bounds;
            Input.Move = Vector2.left;
            Time.timeScale = 3f;
            yield return new WaitForSeconds(8f); // game seconds (≈2.7 s real at 3x): far more than crossing the arena
            Time.timeScale = 1f;
            Assert.That(PlayerPos.x, Is.GreaterThan(bounds.xMin - 0.05f));
            Assert.That(PlayerPos.x, Is.LessThan(bounds.xMin + 1.5f), "player should be pressed against the left wall");
        }

        [UnityTest]
        public IEnumerator Indicators_PointAtUnseenEnemies_OnlyWhenFewAreLeft()
        {
            Loop.StartRun(spawnRoster: false);
            var indicators = Object.FindFirstObjectByType<OffscreenIndicators>();
            Assert.AreEqual(3, indicators.ShowWhenAtMost);
            var far = new[] { new Vector2(20f, 11f), new Vector2(-20f, 11f), new Vector2(20f, -11f), new Vector2(-20f, -11f) };
            EnemyController first = null;
            foreach (Vector2 p in far)
            {
                var e = SpawnStill(2, p - PlayerPos);
                first ??= e;
            }
            yield return null;
            yield return null;
            Assert.AreEqual(0, indicators.VisibleCount, "4 left: no arrows yet");

            first.Damageable.ApplyDamage(99, Team.Player, Vector2.up);
            yield return null;
            yield return null;
            Assert.AreEqual(3, indicators.VisibleCount, "3 left, all off-screen: 3 arrows");
        }

        [UnityTest]
        public IEnumerator CharacterSelect_OffersAOAndT_LocksTheRest_AndStartsTheRun()
        {
            // Milestone 24: the O and the T are unlocks (ModesAndUnlocksPlayTests); here both are open.
            Records.MarkSigmaBeaten('O');
            Loop.EnterSelect();
            Assert.AreEqual(RunState.Select, Loop.State);
            yield return null;
            var view = Object.FindFirstObjectByType<CharacterSelectView>();
            Assert.That(view.CardCount, Is.GreaterThanOrEqualTo(4));
            Assert.AreEqual(0, view.SelectedIndex);
            Assert.AreEqual("A", view.Selected.character.displayName);

            view.Select(2);
            Assert.AreEqual("T", view.Selected.character.displayName, "milestone 22: the T in slot 3");
            Assert.IsTrue(view.CardOpen(2));
            view.Select(3);
            Assert.IsFalse(view.Selected.Unlocked);
            Assert.IsFalse(view.Confirm(), "locked letters can't be played");
            Assert.AreEqual(RunState.Select, Loop.State);

            view.Select(1);
            Assert.AreEqual("O", view.Selected.character.displayName);
            Assert.IsTrue(view.Confirm());
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual("O", Player.Character.displayName);
            Assert.IsInstanceOf<RollerMoveset>(Player.Moveset);
            // A run from the select screen plays the regular mode: wave 1 is smaller than the plan's.
            Assert.AreEqual(DifficultyRules.Count(WavePlan.Size(0), Difficulty.Regular, 1), Loop.EnemiesRemaining);
        }

        [UnityTest]
        public IEnumerator ClearingAWave_PatchesUpALittleHealth()
        {
            Loop.StartRun();
            yield return null;
            var hp = Player.Damageable.Health;
            Player.Damageable.ApplyDamage(5, Team.Enemy, Vector2.up);
            int hurt = hp.Current;
            Assert.Less(hurt, hp.Max);
            KillAll();
            yield return WaitUntil(() => Loop.Waves.InBreak, 3f, "wave cleared");
            Assert.AreEqual(Mathf.Min(hp.Max, hurt + GameLoop.HealBetweenWaves), hp.Current);
        }

        /// <summary>
        /// Soak test: the bot plays all the waves of a seeded run (and the boss) sped up (wave 1 at 4x, the rest at 2x). The run must make real progress without
        /// errors; the outcome is logged as a balance signal.
        /// </summary>
        [UnityTest, Timeout(460000)]
        public IEnumerator AutoPilot_PlaysAWholeRun()
        {
            var bot = new GameObject("AutoPilot").AddComponent<AutoPilot>();
            bot.Bind(Player, Spawner, Loop, pickSeed: 1234);
            bot.PreferredDistance = 6.5f;
            Loop.StartRun();
            Time.timeScale = 4f;
            // The run is 8 waves and the boss now. Wave 1 runs at 4x; each draft resets the time scale, so the rest runs at 2x
            // (hit-stop and slow motion stand aside off 1x). A run still going after 700 game seconds is logged as it stands.
            float end = Time.realtimeSinceStartup + 420f;
            while ((Loop.State == RunState.Running || Loop.State == RunState.Draft) && Loop.RunTime <= 700f)
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Timed out after 420s waiting for: run to end");
                if (Loop.State == RunState.Running && Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = 2f;
                yield return null;
            }
            Time.timeScale = 1f;
            int killed = Loop.EnemiesTotal - Loop.EnemiesRemaining;
            Debug.Log($"[Soak] {Loop.State} at wave {Loop.Waves.CurrentWave}/{Loop.Waves.TotalWaves} after {Loop.RunTime:0.0}s: " +
                      $"killed {killed}/{Loop.EnemiesTotal}, $ {Loop.Wallet.Money}, HP {Player.Damageable.Health.Current}/{Player.Damageable.Health.Max}, " +
                      $"keys {Player.PowerUpsCollected}, shifts {Player.ShiftsActivated}, shots {Player.Weapon.ShotsFired}; " +
                      $"bombs {Player.BombsUsed}, shields broken {Player.ShieldsBroken}, spent ${Loop.Shop.Spent}; " +
                      $"picks [{string.Join(", ", bot.Picks)}]; bought [{string.Join(", ", bot.Purchases)}]" +
                      (Loop.Boss != null
                          ? $"; THE SUM: {(Loop.BossDefeated ? $"deleted in {Loop.BossKillSeconds:0.0}s" : $"phase {Loop.Boss.Phase} at {Loop.Boss.HpFraction * 100f:0}%")}, " +
                            $"dashes {Loop.Boss.Dashes}, blade hits {Loop.Boss.BladeHits}, summoned {Loop.Boss.Summoned}, bot dash dodges {bot.DashDodges}"
                          : ""));
            // Balance is reported (above), not gated: the bot never dodges and ability randomness varies runs.
            // The gate is that a real run plays through wave 1 without errors.
            Assert.That(killed, Is.GreaterThanOrEqualTo(WavePlan.Size(0)), "bot should at least clear wave 1");
            Assert.That(bot.Picks.Count + bot.LevelsBought, Is.EqualTo(Loop.Upgrades.Picks), "every pick came from the draft or the shop's levels");
            if (Loop.Waves.CurrentWave > 1) Assert.That(bot.Picks.Count, Is.GreaterThanOrEqualTo(Loop.Waves.CurrentWave - 1), "a card per cleared wave");
        }
    }
}
