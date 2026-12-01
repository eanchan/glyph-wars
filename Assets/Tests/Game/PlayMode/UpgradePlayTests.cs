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
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>The between-waves draft and upgrades doing their thing in the arena.</summary>
    public class UpgradePlayTests : ArenaTestBase
    {
        private DraftView View => Object.FindFirstObjectByType<DraftView>();
        private DebugTools Tools => Object.FindFirstObjectByType<DebugTools>();

        private void KillAll()
        {
            // A few passes: a brood number's hatchlings (wave 8 affixes) join the field as it goes.
            for (int pass = 0; pass < 4 && Spawner.AliveCount > 0; pass++)
                foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                    if (e != null) e.Damageable.ApplyDamage(999, Team.Player, Vector2.up);
        }

        private IEnumerator ClearWaveIntoDraft()
        {
            Loop.DraftDelay = 0.1f;
            KillAll();
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "draft screen");
        }

        private int PlayerShots() => Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Count(p => p.Team == Team.Player && !p.Spent);

        private IEnumerator FireOnce(Vector2 dir)
        {
            Input.AimWorld = PlayerPos + dir * 5f;
            yield return null;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
        }

        // ---------- The draft screen ----------

        [UnityTest]
        public IEnumerator ClearingAWave_OpensTheDraft_WithThreeCards_AndStopsTime()
        {
            Loop.StartRun();
            yield return null;
            yield return ClearWaveIntoDraft();
            Assert.AreEqual(0f, Time.timeScale, "time stops while you choose");
            Assert.IsFalse(Player.ControlsEnabled);
            Assert.IsTrue(Loop.Waves.AwaitingContinue);
            Assert.AreEqual(1, Loop.Waves.CurrentWave, "the next wave waits for the pick");
            Assert.AreEqual(3, Loop.Offer.Count);
            Assert.AreEqual(3, Loop.Offer.Distinct().Count());
            Assert.IsTrue(Loop.Offer.All(u => u.For != UpgradeFor.Roller), "the A only sees A cards");

            yield return null;
            Assert.IsTrue(View.Visible);
            Assert.AreEqual(3, View.CardCount);
            StringAssert.Contains("WAVE 1 CLEAR", View.TitleText);
            for (int i = 0; i < 3; i++) Assert.AreEqual(Loop.Offer[i].Name, View.CardName(i));

            Vector2 start = PlayerPos;
            Input.Move = Vector2.right;
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(Vector2.Distance(start, PlayerPos), Is.LessThan(0.01f), "nothing moves behind the screen");
            Assert.AreEqual(0, Spawner.AliveCount);
        }

        [UnityTest]
        public IEnumerator PickingACard_AppliesIt_ThenTheShop_ThenStartWave_StartsTheNextWave()
        {
            // Milestone 13: three screens in order: cards -> shop -> START WAVE -> the wave.
            Loop.StartRun();
            yield return null;
            yield return ClearWaveIntoDraft();
            UpgradeDef chosen = Loop.Offer[1];
            yield return null;
            Assert.AreEqual(DraftStage.Cards, Loop.Stage);
            Assert.IsTrue(View.Choose(1));
            Assert.IsTrue(Loop.Upgrades.Owns(chosen.Id), "the card applies at once");
            Assert.AreEqual(RunState.Draft, Loop.State, "still between waves");
            Assert.AreEqual(DraftStage.Shop, Loop.Stage, "on to the shop");
            Assert.AreEqual(0f, Time.timeScale, "time still stopped");
            Assert.IsFalse(View.Choose(0), "one card a screen");
            yield return null;
            var shop = Object.FindFirstObjectByType<ShopView>();
            var start = Object.FindFirstObjectByType<StartWaveView>();
            Assert.IsTrue(shop.Visible);
            Assert.IsFalse(View.Visible);
            Assert.IsTrue(shop.Next());
            Assert.AreEqual(DraftStage.Start, Loop.Stage, "START WAVE");
            yield return null;
            Assert.IsTrue(start.Visible);
            Assert.AreEqual("WAVE 2", start.TitleText);
            Assert.IsTrue(start.Back(), "back to the shop");
            Assert.AreEqual(DraftStage.Shop, Loop.Stage);
            Assert.IsTrue(shop.Next());
            Assert.AreEqual(1, Loop.Waves.CurrentWave, "the wave waits for the button");
            Assert.IsTrue(start.StartWave());
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(Player.ControlsEnabled);
            Assert.AreEqual(1, Loop.Upgrades.Picks);
            Assert.IsTrue(Loop.Upgrades.Owns(chosen.Id));
            Assert.AreEqual(2, Loop.Waves.CurrentWave);
            Assert.IsTrue(Loop.Waves.Incoming, "wave 2 is on its way (get ready)");
            Assert.IsEmpty(Loop.Offer);
            yield return null;
            Assert.IsFalse(View.Visible);
            yield return WaitUntil(() => Spawner.AliveCount > 0, 3f, "wave 2");
            Assert.AreEqual(WavePlan.Size(1), Spawner.AliveCount, "wave 2 spawned after the get-ready beat");
        }

        [UnityTest]
        public IEnumerator EveryClearedWave_ButTheLast_OffersADraft()
        {
            // Wave 8 (the last of the numbers) still drafts: the boss comes after it.
            Loop.StartRun(startWave: WavePlan.Count);
            yield return null;
            yield return ClearWaveIntoDraft();
            Assert.AreEqual(WavePlan.Count, Loop.DraftWave);
            Assert.IsTrue(Loop.PickAndStart(0));
            Assert.AreEqual(WavePlan.BossWave, Loop.Waves.CurrentWave);
            yield return WaitUntil(() => Loop.Boss != null, 3f, "the boss (the last wave)");
            Loop.Waves.BossOutroSeconds = 0.2f;
            Loop.Boss.DebugKill();
            yield return WaitUntil(() => Loop.State != RunState.Running, 3f, "the run to end");
            Assert.AreEqual(RunState.Won, Loop.State, "the last wave wins instead of drafting");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(RunState.Won, Loop.State);
        }

        [UnityTest]
        public IEnumerator LeftoverShift_PaysOut_WhenTheWaveIsCleared()
        {
            Loop.StartRun();
            yield return null;
            int kills = Spawner.Alive.Sum(e => Economy.KillReward(e.Reward, Player.Stats));
            Player.FillShift(0.5f);
            yield return ClearWaveIntoDraft();
            Assert.AreEqual(12, Loop.LastShiftPayout, "round(0.5 x 24)");
            Assert.AreEqual(4, Loop.LastUnusedKeys, "half a bar is 4 keys");
            Assert.AreEqual(kills + 12, Loop.Wallet.Money);
            Assert.AreEqual(0f, Player.ShiftMeter, "the meter is cashed in");
            StringAssert.Contains("+12 unused SHIFT", View.SubtitleText, "the clear screen says what it paid for");
            StringAssert.DoesNotContain("$", View.SubtitleText, "$ appears once: the HUD's");
            StringAssert.Contains("+$ 12 UNUSED SHIFT", Object.FindFirstObjectByType<Hud>().MoneyGainText);
        }

        [UnityTest]
        public IEnumerator ARunningShiftOrCapsLock_PaysNothing_OnlyUnusedMeterDoes()
        {
            // Milestone 11: it used to pay 2 per CAPS second still draining (+51 at a clear, which nobody could read).
            Loop.StartRun();
            yield return null;
            Player.FillShift(1f);
            Assert.IsTrue(Player.ActivateShift() && Player.CapsLocked);
            Assert.AreEqual(0f, Player.UnusedShift, "CAPS LOCK spends it all");
            yield return ClearWaveIntoDraft();
            Assert.AreEqual(0, Loop.LastShiftPayout, "a CAPS LOCK still running is not unused SHIFT");
            StringAssert.DoesNotContain("unused SHIFT", View.SubtitleText);
        }

        [UnityTest]
        public IEnumerator Regen_AndInterest_PayAfterTheWave()
        {
            Loop.StartRun();
            yield return null;
            Assert.IsTrue(Loop.GrantUpgrade("bulletproof")); // +10 heal after each wave (and armour, +30 max HP)
            Assert.IsTrue(Loop.GrantUpgrade("compound"));
            Player.Damageable.ApplyDamage(64, Team.Enemy, Vector2.up); // 60 after the armour: room for the whole heal
            int hp = Player.Damageable.Health.Current;
            yield return ClearWaveIntoDraft();
            Assert.AreEqual(hp + GameLoop.HealBetweenWaves + PlayerHp.RegenStep, Player.Damageable.Health.Current);
            int before = Loop.Wallet.Money - Loop.LastInterest;
            Assert.AreEqual(Mathf.Min(30, Mathf.FloorToInt(before * 0.1f)), Loop.LastInterest);
        }

        [UnityTest]
        public IEnumerator TestMode_DraftHotkey_OpensTheScreen_AndPickingReturnsToTheSandbox()
        {
            Loop.StartTestMode();
            yield return null;
            Assert.IsTrue(Tools.OpenDraft());
            Assert.AreEqual(RunState.Draft, Loop.State);
            Assert.AreEqual(3, Loop.Offer.Count);
            Assert.IsTrue(Loop.PickAndStart(2));
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsFalse(Loop.Waves.IsRunning, "still a sandbox");
            Assert.AreEqual(0, Spawner.AliveCount);
            Assert.AreEqual(1, Loop.Upgrades.Picks);
        }

        [UnityTest]
        public IEnumerator DraftHotkey_IsTestModeOnly_ButGrantWorksAnywhere()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            Assert.IsFalse(Tools.OpenDraft());
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.IsTrue(Tools.GrantUpgrade("bold"));
            Assert.IsFalse(Tools.GrantUpgrade("no_such_upgrade"));
            Assert.AreEqual(1.25f, Player.Stats.DamageMul, 1e-5f);
        }

        // ---------- Upgrades in play ----------

        [UnityTest]
        public IEnumerator ExtraBold_MakesEachShotHitHarder()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnStill(9, Vector2.right * 5f);
            int hp = e.Damageable.Health.Current;
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(1, Player.Weapon.LastProjectile.Damage, "a pellet does 1");
            yield return WaitUntil(() => e.Damageable.Health.Current < hp, 2f, "first hit");
            Assert.AreEqual(hp - 1, e.Damageable.Health.Current);

            Assert.IsTrue(Loop.GrantUpgrade("extra_bold"));
            hp = e.Damageable.Health.Current;
            yield return new WaitForSeconds(0.2f);
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(2, Player.Weapon.LastProjectile.Damage);
            yield return WaitUntil(() => e.Damageable.Health.Current < hp, 2f, "second hit");
            Assert.AreEqual(hp - 2, e.Damageable.Health.Current, "the upgraded pellet does 2");
        }

        [UnityTest]
        public IEnumerator CtrlC_FiresTwinPellets_SideBySide_StraightWhereYouAim()
        {
            // Milestone 11: the main line of fire stays where you aim: two pellets fly as twins, not fanned off the aim.
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("ctrl_c"));
            int before = PlayerShots();
            yield return FireOnce(Vector2.up);
            Projectile[] shots = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Where(p => p.Team == Team.Player).ToArray();
            Assert.AreEqual(before + 2, shots.Length, "two pellets per click");
            Vector2 a = shots[0].GetComponent<Rigidbody2D>().linearVelocity.normalized;
            Vector2 b = shots[1].GetComponent<Rigidbody2D>().linearVelocity.normalized;
            Assert.That(Vector2.Angle(a, b), Is.LessThan(0.5f), "parallel");
            Assert.That(Vector2.Angle(a, Player.Facing), Is.LessThan(0.5f), "straight ahead");
            Vector2 apart = (Vector2)(shots[0].transform.position - shots[1].transform.position);
            Assert.That(Mathf.Abs(Vector2.Dot(apart, new Vector2(-a.y, a.x))), Is.GreaterThan(0.1f), "side by side, not stacked");
        }

        [UnityTest]
        public IEnumerator Autorepeat_ShootsFaster_Italic_ShootsFasterAndTighter_Backspace_Farther()
        {
            Loop.StartRun(spawnRoster: false);
            WeaponDefinition pellet = Player.CurrentForm.weapon;
            Loop.GrantUpgrade("autorepeat");
            Loop.GrantUpgrade("autorepeat");
            Loop.GrantUpgrade("italic");
            Loop.GrantUpgrade("backspace");
            Loop.GrantUpgrade("ctrl_c"); // a fan, for Italic to tighten
            yield return FireOnce(Vector2.up);
            ShotStats s = Player.Weapon.LastShot;
            Assert.AreEqual(pellet.fireInterval / 1.45f, s.FireInterval, 1e-4f, "milestone 27: level 2 adds half of level 1 (+20%, +10%), and Italic +15%");
            Assert.AreEqual(pellet.projectileSpeed * 1.3f, Player.Weapon.LastProjectile.Speed, 1e-3f, "faster shots go further too");
            Assert.AreEqual(pellet.lifetime * 1.15f, Player.Weapon.LastProjectile.Lifetime, 1e-3f);
            Assert.AreEqual((pellet.spreadDegrees + ShotStats.FanPerExtraProjectile) * 0.75f, s.SpreadDegrees, 1e-3f, "Italic tightens the fan");
        }

        [UnityTest]
        public IEnumerator Autocomplete_PullsANearbyKeyToYou()
        {
            Loop.StartRun(spawnRoster: false);
            PowerUp near = Loop.PowerUps.SpawnAt(PlayerPos + Vector2.right * 2.6f);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(near != null, "without a magnet a key just sits there");
            Assert.AreEqual(0f, Player.ShiftMeter);

            Assert.IsTrue(Loop.GrantUpgrade("autocomplete"));
            yield return WaitUntil(() => near == null, 2f, "the key to fly in");
            Assert.That(Player.ShiftMeter, Is.GreaterThan(0f));
            PowerUp far = Loop.PowerUps.SpawnAt(PlayerPos + Vector2.left * 6f);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(far != null, "keys outside the radius stay put");
        }

        [UnityTest]
        public IEnumerator NumLock_StopsADigitGrabbingAFreshKey_UntilTheLockRunsOut()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("num_lock"));
            PowerUp key = Loop.PowerUps.SpawnAt(PlayerPos + new Vector2(8f, 0f));
            Assert.IsTrue(key.LockedForEnemies);
            EnemyController digit = SpawnStill(1, new Vector2(8f, 0f)); // right on top of it
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(digit.IsSymbol, "the lock keeps the key away from the number");
            Assert.IsTrue(key != null);

            key.EnemyLockedUntil = Time.time; // fast-forward the lock
            yield return WaitUntil(() => digit.IsSymbol, 2f, "the digit takes the key once it unlocks");
        }

        [UnityTest]
        public IEnumerator Leading_AndSmallCaps_ChangeMaxHpAndSize()
        {
            Loop.StartRun(spawnRoster: false);
            Health h = Player.Damageable.Health;
            int max = h.Max;
            Player.Damageable.ApplyDamage(3, Team.Enemy, Vector2.up);
            int cur = h.Current;
            float radius = Player.BodyCollider.radius;
            Assert.IsTrue(Loop.GrantUpgrade("leading"));
            Assert.AreEqual(max + 20, h.Max);
            Assert.AreEqual(cur + 20, h.Current, "healed by the gain");
            Assert.IsTrue(Loop.GrantUpgrade("small_caps"));
            Assert.AreEqual(max + 10, h.Max);
            Assert.AreEqual(radius * 0.8f, Player.BodyCollider.radius, 1e-4f);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0.8f, Player.Glyph.transform.localScale.x, 0.02f, "the glyph shrinks too");
        }

        [UnityTest]
        public IEnumerator CarriageReturn_GivesTheAAShockwave_AndImpactMakesItHitHarder()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("carriage_return"));
            Assert.IsTrue(Loop.GrantUpgrade("impact"));
            EnemyController e = SpawnStill(9, Vector2.right * 3f);
            int hp = e.Damageable.Health.Current;
            Player.FillShift(0.4f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsNotNull(Player.LastRipple, "A's shift now has a shockwave");
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(hp - Mathf.RoundToInt(Player.Character.rippleDamage * 1.5f), e.Damageable.Health.Current);
        }

        [UnityTest]
        public IEnumerator SharpSerifs_HurtNumbersThatTouchYou()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("sharp_serifs"));
            EnemyController e = Spawner.SpawnEnemy(9, PlayerPos + Vector2.right * 2f);
            e.Pattern = new Charge();
            int hp = e.Damageable.Health.Current;
            yield return WaitUntil(() => e.Damageable.Health.Current < hp, 3f, "thorns");
            Assert.AreEqual(hp - Player.Stats.Thorns, e.Damageable.Health.Current);
            Assert.AreEqual(6, Player.Stats.Thorns, "milestone 16: 6 a touch");
        }

        [UnityTest]
        public IEnumerator SlabSerif_TakesFourOffAHit_ButNeverToZero()
        {
            Loop.StartRun(spawnRoster: false);
            Assert.IsTrue(Loop.GrantUpgrade("slab_serif"));
            Health h = Player.Damageable.Health;
            int hp = h.Current;
            // Milestone 11 (100-point HP): a point of armour takes 4 off, never down to nothing that way. (The M10 version
            // asserted a 1-damage hit always lands, which M9's glance made flaky.)
            Assert.AreEqual(PlayerHp.Base + PlayerHp.MaxHpStep, h.Max, "+10 max HP");
            Assert.IsTrue(Player.Damageable.ApplyDamage(20, Team.Enemy, Vector2.up));
            Assert.AreEqual(hp - 16, h.Current);
            yield return new WaitForSeconds(Player.Character.hurtInvulnerability + 0.1f);
            hp = h.Current;
            Assert.IsTrue(Player.Damageable.ApplyDamage(5, Team.Enemy, Vector2.up));
            Assert.AreEqual(hp - 1, h.Current, "a 5 is blunted to 1, not to nothing");
        }

        [UnityTest]
        public IEnumerator Password_AndRoyalties_PayMorePerKill()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.GrantUpgrade("password"); // +$1 a kill
            Loop.GrantUpgrade("royalties");
            EnemyController e = SpawnStill(3, Vector2.up * 6f);
            SpawnStill(5, Vector2.down * 6f); // keeps the sandbox run alive
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.up);
            yield return null;
            int plain = SymbolRules.KillReward(3, false);
            Assert.AreEqual((int)System.Math.Round((plain + 1) * 1.25, System.MidpointRounding.AwayFromZero), Loop.Wallet.Money, "(+$1) x1.25");
            Assert.Greater(Loop.Wallet.Money, plain);
        }

        [UnityTest]
        public IEnumerator StickyKeys_AllCaps_AndEmSpace_ReadAtTheMomentOfUse()
        {
            Loop.StartRun(spawnRoster: false);
            Loop.GrantUpgrade("sticky_keys");
            Loop.GrantUpgrade("all_caps"); // SHIFT +20% (and CAPS LOCK +30%)
            Loop.GrantUpgrade("em_space");
            Loop.PowerUps.SpawnAt(PlayerPos);
            yield return WaitUntil(() => Player.ShiftMeter > 0f, 1f, "key");
            Assert.AreEqual(Player.Character.shiftPerPickup * 1.3f, Player.ShiftMeter, 1e-4f);
            Assert.IsTrue(Player.ActivateShift());
            Assert.AreEqual(Player.ShiftMeter * Player.Character.shiftSeconds * 1.2f, Player.UpperTimeRemaining, 0.05f);
            Assert.AreEqual(1.12f, Player.SpeedMultiplier, 1e-4f);
        }

        [UnityTest]
        public IEnumerator TheO_GetsHarderRamsFasterLaunchesAndQuickerCharges()
        {
            LetterCharacter o = Loop.Roster.entries.Select(x => x.character).First(c => c != null && c.displayName == "O");
            Player.SetCharacter(o);
            Loop.StartRun(spawnRoster: false);
            yield return new WaitForFixedUpdate();
            var roller = (RollerMoveset)Player.Moveset;
            float chargeMin = roller.ChargeMin;
            float ram = roller.RamDamage;
            Assert.AreEqual(UpgradeFor.Roller, Loop.DraftCharacter);
            Assert.IsTrue(Loop.GrantUpgrade("full_stop"));
            Assert.IsTrue(Loop.GrantUpgrade("hotkey"));
            Assert.IsTrue(Loop.GrantUpgrade("bullet_point"));
            Assert.AreEqual(ram * 1.25f, roller.RamDamage, 1e-3f);
            Assert.AreEqual(chargeMin * 0.7f, roller.ChargeMin, 1e-4f);

            // A launch: hold past the (shorter) minimum, release toward the right.
            Input.AimWorld = PlayerPos + Vector2.right * 6f;
            Input.FireHeld = true;
            yield return new WaitForSeconds(roller.ChargeMin + 0.05f);
            Input.FireHeld = false;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float expected = Player.CurrentForm.dashSpeed * roller.LastLaunchPower * 1.25f;
            Assert.That(Player.Body.linearVelocity.magnitude, Is.EqualTo(expected).Within(expected * 0.15f));
        }

        [UnityTest]
        public IEnumerator EveryUpgradeAtOnce_StillPlays_AsA() => EveryUpgradeAtOnce("A");

        [UnityTest]
        public IEnumerator EveryUpgradeAtOnce_StillPlays_AsO() => EveryUpgradeAtOnce("O");

        /// <summary>Every upgrade at max stacks at once must not break a fight (no exceptions, sane numbers).</summary>
        private IEnumerator EveryUpgradeAtOnce(string letter)
        {
            LetterCharacter c = Loop.Roster.entries.Select(x => x.character).First(x => x != null && x.displayName == letter);
            Player.SetCharacter(c);
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = true;
            foreach (UpgradeDef u in UpgradeCatalog.All)
                for (int i = 0; i < u.MaxStacks; i++) Loop.GrantUpgrade(u.Id);
            Assert.That(Player.Damageable.Health.Max, Is.GreaterThan(Player.Character.maxHealth));
            // Tanky targets: with every bullet behaviour, pattern and combo at once (frozen x3, crits, fragments, rings...),
            // even 3000x digits melt in under two seconds and clearing the sandbox would end the run.
            Spawner.CurrentHpMultiplier = 1000000f;
            for (int i = 0; i < 4; i++) SpawnStill(i + 2, new Vector2(i % 2 == 0 ? 4f : -4f, i < 2 ? 3f : -3f));
            Loop.PowerUps.SpawnAt(PlayerPos + Vector2.right * 2f);
            Input.AimWorld = PlayerPos + Vector2.right * 5f;
            Input.FireHeld = true;
            yield return new WaitForSeconds(0.6f);
            Player.FillShift(1f);
            Input.ShiftHeld = true;
            yield return new WaitForSeconds(0.2f);
            Input.ShiftHeld = false;
            Input.Move = Vector2.up;
            yield return new WaitForSeconds(1f);
            Input.FireHeld = false;
            Assert.AreEqual(RunState.Running, Loop.State, "still fighting");
            Assert.IsTrue(Player.IsShifted);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
