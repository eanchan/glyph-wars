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
    /// <summary>Milestone 5: every combo doing its new thing in the arena, the combo moment, card hints and the codex.</summary>
    public class ComboPlayTests : ArenaTestBase
    {
        private DraftView View => Object.FindFirstObjectByType<DraftView>();
        private Hud Hud => Object.FindFirstObjectByType<Hud>();
        private RollerMoveset Roller => (RollerMoveset)Player.Moveset;
        private static int Hp(EnemyController e) => e != null && e.Damageable.Health != null ? e.Damageable.Health.Current : 0;
        private static void Kill(EnemyController e) => e.Damageable.ApplyDamage(9999, Team.Player, Vector2.up);

        private void Grant(params string[] ids)
        {
            foreach (string id in ids) Assert.IsTrue(Loop.GrantUpgrade(id), $"grant {id}");
        }

        /// <summary>A tough number far away, so deleting the ones under test doesn't end the sandbox run.</summary>
        private EnemyController Keeper()
        {
            float m = Spawner.CurrentHpMultiplier;
            Spawner.CurrentHpMultiplier = 100f;
            EnemyController k = SpawnStill(9, new Vector2(-15f, 10f));
            Spawner.CurrentHpMultiplier = m;
            return k;
        }

        private IEnumerator FireOnce(Vector2 dir)
        {
            Input.AimWorld = PlayerPos + dir * 5f;
            yield return null;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
        }

        private static ElementPayload Only(Element e, int stacks = 1)
        {
            ElementPayload p = ElementPayload.Strengths(1f);
            if (e == Element.Burn) p.BurnChance = 1f;
            if (e == Element.Poison)
            {
                p.PoisonChance = 1f;
                p.PoisonStacks = stacks;
            }
            return p;
        }

        // ---------- Firestorm ----------

        [UnityTest]
        public IEnumerator Firestorm_ABurningNumberErupts_IgnitingAndHurtingItsNeighbour()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("firestorm");
            Keeper();
            EnemyController a = SpawnStill(1, Vector2.right * 5f);
            EnemyController b = SpawnStill(9, new Vector2(5f, 1.6f));
            EnemyController far = SpawnStill(9, new Vector2(5f, -6f));
            ElementHits.Apply(a.Damageable, Only(Element.Burn), 1);
            Assert.IsTrue(a.Status.Burning);
            int bHp = Hp(b), eruptions = ComboEffects.Eruptions;
            Kill(a);
            yield return WaitUntil(() => ComboEffects.Eruptions > eruptions, 1f, "the eruption");
            Assert.IsTrue(b.Status.Burning, "the neighbour caught fire");
            Assert.That(bHp - Hp(b), Is.GreaterThanOrEqualTo(2), "and took the blast");
            Assert.IsFalse(far.Status.Burning, "not that far");

            // Any blast of yours sets what it catches alight.
            Blast.Explode((Vector2)far.transform.position + Vector2.left * 0.6f, 1.5f, 1, Team.Player);
            Assert.IsTrue(far.Status.Burning, "explosions ignite");
        }

        [UnityTest]
        public IEnumerator Firestorm_ChainsThroughACrowd()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("firestorm");
            Keeper();
            var row = new List<EnemyController>();
            for (int i = 0; i < 4; i++) row.Add(SpawnStill(1, new Vector2(4f + 1.8f * i, 3f)));
            int eruptions = ComboEffects.Eruptions;
            ElementHits.Apply(row[0].Damageable, Only(Element.Burn), 1);
            Kill(row[0]);
            float end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end && !row.All(e => e == null || !e.IsAlive)) yield return null;
            string state = string.Join(", ", row.Select(e => e == null || !e.IsAlive ? "gone"
                : $"hp {Hp(e)} {(e.Status.Burning ? "burning" : "")} at {e.Body.position}"));
            Assert.IsTrue(row.All(e => e == null || !e.IsAlive), $"the fire runs down the row: {state}; eruptions {ComboEffects.Eruptions - eruptions}");
            yield return new WaitForSeconds(ComboEffects.EruptionDelay + 0.1f); // the last one erupts a beat after it dies
            Assert.That(ComboEffects.Eruptions - eruptions, Is.GreaterThanOrEqualTo(4), "each one erupted in turn");
        }

        // ---------- Supercell ----------

        [UnityTest]
        public IEnumerator Supercell_FragmentHitsChainLightning()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("hyphenate", "supercell");
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController first = SpawnStill(9, Vector2.right * 4f);
            // Milestone 14: two fragments (Hyphenate's; the combo no longer adds one), so the neighbours stand on their lines.
            float reach = first.GetComponent<CircleCollider2D>().radius;
            Vector2 hit = Vector2.right * 4f - Vector2.right * reach;
            var fan = ShotRules.SplitFan(Vector2.right, 2);
            SpawnStill(9, hit + fan[0] * 2.2f);
            SpawnStill(9, hit + fan[1] * 2.2f);
            int chains = ComboEffects.SupercellChains, hops = ElementHits.ChainHops, bolts = FeelService.BoltsDrawn;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => ComboEffects.SupercellChains > chains, 2f, "a fragment to land and chain");
            Assert.Greater(ElementHits.ChainHops, hops, "lightning jumped to a number");
            Assert.Greater(FeelService.BoltsDrawn, bolts);
            Assert.AreEqual(0f, Player.Stats.ShockChance, "no shock upgrade: it's the combo");
        }

        // ---------- Bullet Hell ----------

        [UnityTest]
        public IEnumerator BulletHell_FiresRingsOfShots_WithoutPullingTheTrigger()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("bullet_hell");
            Keeper();
            int rings = ComboEffects.BulletHellRings;
            Input.FireHeld = false;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(ComboEffects.BulletHellRings, rings, "a ring went out");
            Projectile[] shots = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Where(p => p.Team == Team.Player).ToArray();
            Assert.That(shots.Length, Is.GreaterThanOrEqualTo(ComboEffects.BulletHellShots));
            Assert.IsTrue(shots.Any(p => p.Velocity.x > 1f) && shots.Any(p => p.Velocity.x < -1f) &&
                          shots.Any(p => p.Velocity.y > 1f) && shots.Any(p => p.Velocity.y < -1f), "all the way round");
            Assert.AreEqual(0, Player.Weapon.ShotsFired, "never pulled the trigger");
            yield return new WaitForSeconds(0.6f);
            Assert.That(ComboEffects.BulletHellRings - rings, Is.GreaterThanOrEqualTo(2), "and it keeps coming");
        }

        // ---------- Event Horizon ----------

        [UnityTest]
        public IEnumerator EventHorizon_DragsWhatItPierces_AndSpentShotsBecomeBlackHoles()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("strikethrough", "event_horizon"); // milestone 14: the pierce is its part's, not a bonus of its own
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController e = SpawnStill(9, Vector2.right * 4f);
            Vector2 before = e.Body.position;
            int hp = Hp(e);
            Singularity.ResetCooldown();
            int holes = Singularity.Spawned;
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(e) < hp, 2f, "the hit");
            yield return new WaitForSeconds(0.12f);
            Assert.That(e.Body.position.x - before.x, Is.GreaterThan(0.4f), "dragged along the shot's path");
            yield return WaitUntil(() => Singularity.Spawned > holes, 3f, "the spent shot to collapse into a black hole");
        }

        [UnityTest]
        public IEnumerator EventHorizon_BlackHole_PullsNumbersTogether_ThenCollapsesOnThem()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("event_horizon");
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController a = SpawnStill(9, new Vector2(4f, 4f));
            EnemyController b = SpawnStill(9, new Vector2(6.8f, 4f));
            int hpA = Hp(a), hpB = Hp(b), collapses = Singularity.Collapses;
            float d0 = Vector2.Distance(a.Body.position, b.Body.position);
            Singularity.ResetCooldown();
            Assert.IsNotNull(Singularity.TrySpawn(PlayerPos + new Vector2(5.4f, 4f), Player.Stats, Player.SwirlSprite, FeelService.RingSprite));
            yield return new WaitForSeconds(0.45f);
            Assert.Less(Vector2.Distance(a.Body.position, b.Body.position), d0 - 1f, "sucked in");
            yield return WaitUntil(() => Singularity.Collapses > collapses, 1.5f, "the collapse");
            Assert.Less(Hp(a), hpA);
            Assert.Less(Hp(b), hpB);
            Assert.That(Singularity.LastCaught, Is.GreaterThanOrEqualTo(2));
        }

        // ---------- Ricochet Rapture ----------

        [UnityTest]
        public IEnumerator RicochetRapture_EveryRicochetCritsMoreAndHarder()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("ricochet_rapture");
            Player.Stats.CritChance = 0f;
            Player.Stats.Ricochets += 4; // 4 ricochets: the last hits crit for sure (milestone 14: none from the combo)
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            foreach (Vector2 p in new[] { new Vector2(4f, 0f), new Vector2(4f, 3.5f), new Vector2(8f, 3.5f), new Vector2(8f, 0f), new Vector2(6f, -3.5f) })
                SpawnStill(9, p);
            int bounces = ComboEffects.RaptureBounces, crits = Projectile.CritHits;
            yield return FireOnce(Vector2.right);
            Projectile shot = Player.Weapon.LastProjectile;
            yield return WaitUntil(() => shot == null || shot.RaptureLevel >= 1, 2f, "the first ricochet");
            if (shot != null)
            {
                Assert.AreEqual(ComboEffects.RaptureCritChance, shot.Shot.CritChance, 1e-4f, "+25% crit chance");
                Assert.AreEqual(ShotRules.BaseCritMul + ComboEffects.RaptureCritMul, shot.Shot.CritMul, 1e-4f, "+1x crit damage");
            }
            yield return WaitUntil(() => ComboEffects.RaptureBounces - bounces >= 4, 3f, "four ricochets");
            yield return WaitUntil(() => Projectile.CritHits > crits, 2f, "a crit from a shot with no crit chance of its own");
        }

        // ---------- Plague ----------

        [UnityTest]
        public IEnumerator Plague_APoisonedDeath_LeavesAToxicCloud_ThatKeepsPoisoning()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("plague");
            Keeper();
            EnemyController a = SpawnStill(1, Vector2.right * 5f);
            EnemyController b = SpawnStill(9, new Vector2(5f, 1.5f));
            EnemyController far = SpawnStill(9, new Vector2(5f, -6f));
            ElementHits.Apply(a.Damageable, Only(Element.Poison, 4), 1);
            int clouds = ToxicCloud.Spawned;
            Kill(a);
            Assert.AreEqual(clouds + 1, ToxicCloud.Spawned, "it burst");
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(b.Status.Poisoned, "the cloud poisons its neighbour");
            int stacks = b.Status.PoisonStacks;
            yield return new WaitForSeconds(0.9f);
            Assert.Greater(b.Status.PoisonStacks, stacks, "again and again while it stands in it");
            Assert.IsFalse(far.Status.Poisoned, "not that far");
            Blast.Explode((Vector2)far.transform.position + Vector2.left * 0.6f, 1.5f, 1, Team.Player);
            Assert.IsTrue(far.Status.Poisoned, "your blasts poison");
        }

        // ---------- Morse Code ----------

        [UnityTest]
        public IEnumerator MorseCode_EveryDashTapsOutDotDotDash_AHugePiercingCrit()
        {
            // Milestone 14: Ellipsis + a dash card; the dash shot comes from Space Bar's dash, not a burst's end.
            Loop.StartRun(spawnRoster: false);
            Grant("space_bar", "ellipsis", "morse_code");
            Player.Stats.CritChance = 0f;
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController a = SpawnStill(9, Vector2.right * 3f);
            EnemyController b = SpawnStill(9, Vector2.right * 4.6f);
            EnemyController c = SpawnStill(9, Vector2.right * 6.2f);
            int hpC = Hp(c), crits = Projectile.CritHits;
            ShotPatterns patterns = ((ShooterMoveset)Player.Moveset).Patterns;
            yield return FireOnce(Vector2.right);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0, patterns.Dashes, "bursts alone fire no dash shot any more");

            Input.AimWorld = PlayerPos + Vector2.right * 6f;
            Input.Move = Vector2.left; // dash away while aiming at them: the Morse goes their way
            yield return null;
            int volleys = patterns.BurstVolleys;
            Assert.IsTrue(Player.TryDash());
            Assert.AreEqual(1, patterns.MorseSequences);
            yield return WaitUntil(() => patterns.Dashes >= 1, 1f, "the dash shot");
            Input.Move = Vector2.zero;
            Assert.AreEqual(ShotPatterns.MorseDots + 1, patterns.BurstVolleys - volleys, "dot, dot, then the dash");
            Projectile dash = patterns.LastDash;
            Assert.IsNotNull(dash);
            Assert.That(dash.Scale, Is.GreaterThan(Player.Weapon.LastShot.Scale * 2f), "a big one");
            yield return WaitUntil(() => Hp(c) < hpC, 1.5f, "the dash shot to go through all three");
            Assert.That(Projectile.CritHits - crits, Is.GreaterThanOrEqualTo(3), "and crit every one");
            Assert.AreEqual(1, patterns.Dashes, "one dash shot per dash");
        }

        // ---------- Midas Touch ----------

        [UnityTest]
        public IEnumerator MidasTouch_DamageScalesWithYourMoney_AndNothingElse()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("midas_touch");
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController e = SpawnStill(9, Vector2.right * 4f);
            // Milestone 19: a step is $20 (was $30 since M11), so $200 is +100%.
            Loop.Wallet.Add(200 - Loop.Wallet.Money);
            Assert.AreEqual(1f, Player.Stats.WealthBonus, 1e-4f, "$200: +100%");
            yield return null;
            StringAssert.Contains("DMG +100%", Hud.MoneyText);
            int hp = Hp(e);
            yield return FireOnce(Vector2.right);
            yield return WaitUntil(() => Hp(e) < hp, 2f, "the hit");
            Assert.AreEqual(2, hp - Hp(e), "a 1-damage pellet hits for 2");

            EnemyController victim = SpawnStill(3, Vector2.up * 4f);
            int money = Loop.Wallet.Money;
            int reward = Economy.KillReward(victim.Reward, Player.Stats);
            Kill(victim);
            Assert.AreEqual(money + reward, Loop.Wallet.Money, "milestone 14: a kill pays what it's worth, no coin spray on top");
        }

        // ---------- Caps Forever ----------

        [UnityTest]
        public IEnumerator CapsForever_KillsInCapsLockBurstInGold_AndThatIsAll()
        {
            // Milestone 14: the blast is the signature; the time comes from Run-On (its part), the keys from Shift Lock.
            Loop.StartRun(spawnRoster: false);
            Grant("caps_forever");
            Keeper();
            EnemyController victim = SpawnStill(1, Vector2.right * 4f);
            EnemyController near = SpawnStill(9, new Vector2(4f, 1.5f));
            Player.FillShift(Player.ShiftBars);
            Assert.IsTrue(Player.ActivateShift());
            Assert.IsTrue(Player.CapsLocked);
            yield return new WaitForSeconds(0.3f);
            float left = Player.UpperTimeRemaining;
            int blasts = ComboEffects.CapsBlasts, nearHp = Hp(near);
            Kill(victim);
            Assert.AreEqual(blasts + 1, ComboEffects.CapsBlasts);
            Assert.That(Player.UpperTimeRemaining, Is.LessThanOrEqualTo(left + 0.05f), "no time on its own any more");
            yield return new WaitForSeconds(0.4f);
            Assert.Less(Hp(near), nearHp, "the kill blasts what's next to it");
            Assert.IsFalse(Player.CanCollectPowerUps, "keys in CAPS LOCK are Shift Lock's now");
            yield return null;
            StringAssert.Contains("CAPS FOREVER", Hud.ShiftLabelText);

            Grant("run_on");
            EnemyController second = SpawnStill(1, Vector2.left * 4f);
            left = Player.UpperTimeRemaining;
            Kill(second);
            Assert.That(Player.UpperTimeRemaining, Is.GreaterThan(left + 0.3f), "with Run-On (its part) a kill stretches CAPS LOCK");
            Assert.AreEqual(blasts + 2, ComboEffects.CapsBlasts);
        }

        // ---------- Absolute Zero ----------

        [UnityTest]
        public IEnumerator AbsoluteZero_TheShockwaveFreezesEverything_AndFrozenNumbersTakeTriple()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("carriage_return", "absolute_zero");
            Spawner.CurrentHpMultiplier = 20f;
            EnemyController keeper = Keeper();
            var near = new[] { SpawnStill(9, Vector2.right * 3f), SpawnStill(5, Vector2.up * 4f), SpawnStill(3, new Vector2(-3f, -2f)) };
            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(near.All(e => e.Status.Frozen), "frozen solid, every one");
            EnemyController a = near[0];
            int hp = Hp(a);
            Assert.IsTrue(a.Damageable.ApplyDamage(2, Team.Player, Vector2.right));
            Assert.AreEqual(hp - Mathf.RoundToInt(2 * ComboEffects.AbsoluteZeroDamageMul), Hp(a), "a 2 hits a frozen number for 8 (milestone 19: 4x, was 3x)");
            int k = Hp(keeper);
            keeper.Damageable.ApplyDamage(2, Team.Player, Vector2.right);
            Assert.AreEqual(k - 2, Hp(keeper), "out of the wave: not frozen, normal damage");
        }

        // ---------- Thorn Shell ----------

        [UnityTest]
        public IEnumerator ThornShell_ABreakingShieldExplodes_AsHardAsYourThorns()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("thorn_shell");
            Assert.AreEqual(0, Loop.Loadout.Shields, "milestone 14: no shield of its own (Outline, its part, brings them)");
            Grant("outline");
            Assert.AreEqual(1, Loop.Loadout.Shields);
            Keeper();
            EnemyController a = SpawnStill(9, Vector2.right * 3f);
            EnemyController b = SpawnStill(9, Vector2.left * 4f);
            int bursts = ComboEffects.ThornBursts;
            Assert.IsTrue(Player.Damageable.ApplyDamage(1, Team.Enemy, Vector2.up));
            Assert.IsTrue(Player.Damageable.LastHitBlocked, "the shield took it");
            Assert.AreEqual(bursts + 1, ComboEffects.ThornBursts, "and exploded");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Hp(a), Is.LessThanOrEqualTo(DigitRules.HpForDigit(9) - ComboEffects.ThornBurstDamage));
            Assert.That(Hp(b), Is.LessThanOrEqualTo(DigitRules.HpForDigit(9) - ComboEffects.ThornBurstDamage));

            Grant("sharp_serifs");
            Player.Damageable.GodMode = true;
            Spawner.CurrentHpMultiplier = 10f;
            EnemyController c = Spawner.SpawnEnemy(9, PlayerPos + Vector2.down * 2.5f);
            c.Pattern = new Charge();
            int hpC = Hp(c);
            yield return WaitUntil(() => Hp(c) < hpC, 3f, "a touch");
            Assert.AreEqual(Player.Stats.Thorns, hpC - Hp(c), "thorns as they are (no more x2)");

            Assert.IsTrue(ComboEffects.ThornBurst(PlayerPos, Player.Stats, Player.RingSprite) != null);
            Assert.AreEqual(ComboEffects.ThornBurstDamage + ComboEffects.ThornBurstPerThorn * Player.Stats.Thorns, ComboEffects.LastBlast.Damage,
                "the burst grows with your thorns");
        }

        // ---------- Tesla Coil ----------

        [UnityTest]
        public IEnumerator TeslaCoil_LightningArcsFromTheDaggers_ToNumbersNearby()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("dingbats", "tesla_coil");
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController e = SpawnStill(9, Vector2.right * 3.7f);
            int hp = Hp(e), arcs = ComboEffects.TeslaArcs, bolts = FeelService.BoltsDrawn;
            yield return new WaitForSeconds(0.8f);
            Assert.Greater(ComboEffects.TeslaArcs, arcs, "arcs to the number");
            Assert.Less(Hp(e), hp, "and they hurt");
            Assert.That(FeelService.BoltsDrawn - bolts, Is.GreaterThanOrEqualTo(3), "a coil of bolts between the daggers too");
            Assert.AreEqual(0, Player.Orbit.HitsLanded, "the daggers never touched it");
        }

        // ---------- Heat Wave ----------

        [UnityTest]
        public IEnumerator HeatWave_TheShockwaveBurnsHot_AndLeavesARingOfFire()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("carriage_return", "heat_wave");
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController e = SpawnStill(9, Vector2.right * 4f);
            int rings = FireRing.Spawned;
            Player.FillShift(0.5f);
            Assert.IsTrue(Player.ActivateShift());
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(e.Status.Burning, "the wave sets it alight");
            Assert.AreEqual(StatusRules.BaseBurnDamage * ComboEffects.HeatWaveBurnMul, e.Status.State.BurnDamage, 1e-4f, "three times as hot");
            yield return WaitUntil(() => FireRing.Spawned > rings, 1f, "the ring of fire");
            FireRing ring = FireRing.Last;
            EnemyController walker = SpawnStill(9, (Vector2)ring.transform.position + Vector2.up * ring.RingRadius);
            int scorched = FireRing.Scorched;
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(walker.Status.Burning, "standing in the flames");
            Assert.Greater(FireRing.Scorched, scorched);
        }

        // ---------- Shift+4 ----------

        [UnityTest]
        public IEnumerator Shift4_BombsPayForWhatTheyErase_AndThatIsAll()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("ctrl_alt_del", "shift_4");
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController a = SpawnStill(9, Vector2.right * 3f);
            SpawnStill(9, Vector2.up * 3f);
            a.Weapon.FireVolley(a.Pellet, PlayerPos + new Vector2(6f, 2f), Vector2.left, 5, 40f);
            int money = Loop.Wallet.Money;
            Assert.IsTrue(Player.TryBomb());
            Assert.That(Player.LastBombErased, Is.GreaterThanOrEqualTo(5));
            yield return new WaitForSeconds(0.7f);
            int least = 5 * Economy.CashBombPerShot + 2 * Economy.CashBombPerHit;
            Assert.That(Loop.Wallet.Money - money, Is.GreaterThanOrEqualTo(least), "paid for the shots and the hits");
            Assert.That(Loop.CashBombPaid, Is.GreaterThanOrEqualTo(least));

            Assert.AreEqual(Loadout.UnlockBombs - 1, Loop.Loadout.Bombs);
            Spawner.CurrentHpMultiplier = 1f;
            var crowd = new List<EnemyController>();
            for (int i = 0; i < 25; i++) crowd.Add(SpawnStill(1, new Vector2(-10f + i, -8f)));
            foreach (EnemyController e in crowd) Kill(e);
            Assert.AreEqual(Loadout.UnlockBombs - 1, Loop.Loadout.Bombs, "milestone 14: kills no longer hand bombs back (Autosave does)");
        }

        // ---------- The O: Pinball Wizard, Wrecking Ball ----------

        private IEnumerator BecomeO()
        {
            LetterCharacter o = Loop.Roster.entries.Select(x => x.character).First(c => c != null && c.displayName == "O");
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
        public IEnumerator PinballWizard_AWallBounceKeepsTheLaunchGoing_HarderEachTime()
        {
            yield return BecomeO();
            Grant("pinball_wizard");
            Keeper();
            Rect b = Spawner.Bounds;
            Vector2 start = new Vector2(b.xMax - 3f, 0f);
            Player.Body.position = start;
            Player.transform.position = start;
            yield return new WaitForFixedUpdate();
            Spawner.CurrentHpMultiplier = 4f; // milestone 18: a ram that deletes it rolls on through instead of bumping off it
            EnemyController e = SpawnStill(0, new Vector2(b.xMax - 7.5f, 0f) - PlayerPos);
            int hp = Hp(e);
            float plain = Roller.RamDamage;
            yield return ChargeAndRelease(new Vector2(b.xMax + 5f, 0f), Player.CurrentForm.chargeMax);
            yield return WaitUntil(() => Roller.PinballBounces >= 1, 2f, "the wall bounce");
            Assert.IsTrue(Roller.IsLaunching, "still launching after the wall");
            Assert.That(Roller.RamDamage, Is.GreaterThan(plain * 1.4f), "+50% per bounce");
            yield return WaitUntil(() => Hp(e) < hp, 2f, "the rebound hits the number behind");
            Assert.That(Roller.PinballBounces, Is.GreaterThanOrEqualTo(2), "off the number like a bumper, too");
        }

        [UnityTest]
        public IEnumerator WreckingBall_SmashesThroughNumbers_AndEveryHitSendsAShockwave()
        {
            yield return BecomeO();
            Grant("wrecking_ball");
            Assert.AreEqual(1f, Player.SizeScale, 1e-3f, "milestone 14: no growth of its own");
            Grant("headline");
            Assert.AreEqual(1.3f, Player.SizeScale, 1e-3f, "its Size part makes the O bigger");
            Spawner.CurrentHpMultiplier = 20f;
            Keeper();
            EnemyController a = SpawnStill(0, Vector2.up * 5f);
            EnemyController side = SpawnStill(9, new Vector2(2.1f, 5f));
            int hpSide = Hp(side), shocks = ComboEffects.WreckShocks;
            yield return ChargeAndRelease(PlayerPos + Vector2.up * 12f, Player.CurrentForm.chargeMax);
            yield return WaitUntil(() => Roller.Hits >= 1, 2f, "the hit");
            Assert.Greater(ComboEffects.WreckShocks, shocks, "a shockwave from the hit");
            Assert.AreEqual(ComboEffects.WreckRadius * 1.3f, ComboEffects.LastWreckRadius, 1e-3f, "as big as the O is");
            yield return new WaitForSeconds(0.35f);
            Assert.Less(Hp(side), hpSide, "it reached the number beside");
            Assert.That(PlayerPos.y, Is.GreaterThan(5.5f), "the small o went straight through");
        }

        // ---------- The moment, the cards, the codex ----------

        private IEnumerator ClearWaveIntoDraft()
        {
            Loop.DraftDelay = 0.1f;
            foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                if (e != null) Kill(e);
            yield return WaitUntil(() => Loop.State == RunState.Draft, 3f, "draft screen");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PickingACombo_TheGoldCard_ThenBannerFlashSlowMoAndALastingAura()
        {
            Loop.StartRun();
            yield return null;
            Grant("hot_type", "page_break");
            yield return ClearWaveIntoDraft();
            int i = Loop.Offer.ToList().FindIndex(u => u.Id == "firestorm");
            Assert.That(i, Is.GreaterThanOrEqualTo(0), "the recipe is owned: Firestorm gets a guaranteed slot");
            // Milestone 13: a combo just looks special (gold border and halo, a shimmer): no recipe on its face.
            Assert.IsTrue(View.CardHasHalo(i), "gold halo");
            Assert.AreEqual(Palette.Combo.r, View.CardBorderColor(i).r, 0.15f, "a gold border");
            string face = View.CardFaceText(i);
            StringAssert.DoesNotContain("BURN", face.ToUpperInvariant(), "the recipe isn't revealed");
            StringAssert.DoesNotContain("COMBO", face, "no words for what colour says");
            Assert.IsFalse(Enumerable.Range(0, Loop.Offer.Count).Any(k => k != i && Loop.Offer[k].Tier < 2 && View.CardHasHalo(k)),
                "common cards don't glow");
            Assert.IsFalse(Player.Combos.AuraVisible, "no aura yet");

            int reveals = Loop.ComboReveals, celebrations = ComboEffects.Celebrations;
            Assert.IsTrue(View.Choose(i));
            Assert.AreEqual(reveals, Loop.ComboReveals, "the moment waits for the wave");
            Assert.IsTrue(Loop.LeaveShop());
            Assert.IsTrue(Loop.StartNextWave(), "START WAVE");
            yield return null;
            Assert.AreEqual(RunState.Running, Loop.State);
            Assert.AreEqual(reveals + 1, Loop.ComboReveals);
            Assert.AreEqual("firestorm", Loop.LastComboRevealed.Id);
            Assert.AreEqual("COMBO: FIRESTORM", Hud.ComboBannerText);
            StringAssert.Contains("BURN + EXPLOSIVE", Hud.SubtitleText);
            Assert.Less(Time.timeScale, 0.5f, "slow motion");
            Assert.AreEqual(celebrations + 1, ComboEffects.Celebrations, "gold burst off the letter");
            Assert.That(Hud.FlashAlpha, Is.GreaterThan(0.05f), "a gold flash");
            yield return null;
            Assert.IsTrue(Player.Combos.AuraVisible, "the letter glows gold");
            yield return new WaitForSecondsRealtime(2.6f);
            Assert.AreEqual(1f, Time.timeScale, 1e-4f, "back to full speed");
            Assert.AreEqual("", Hud.ComboBannerText);
            Assert.IsTrue(Player.Stats.Has(Combo.Firestorm));
            Assert.IsTrue(Player.Combos.AuraVisible, "and keeps glowing");
            Assert.AreEqual(1, Player.Combos.Count);
        }

        [UnityTest]
        public IEnumerator Cards_HintOnlyAtTheComboInReach_NeverAtOthers()
        {
            // Milestone 13 (the designer): don't reveal which cards are combo pieces. Milestone 20 (playtest: "a reminder of the combo
            // you're working toward"): the one exception is the card that finishes a combo whose piece you just took.
            Loop.StartRun();
            yield return null;
            Grant("hot_type");
            yield return ClearWaveIntoDraft();
            Assert.IsTrue(Loop.DebugSetOffer("page_break", "leading", "carriage_return"));
            yield return null;
            string[] expect = { "UNLOCKS COMBO: FIRESTORM", "", "UNLOCKS COMBO: HEAT WAVE" };
            for (int i = 0; i < 3; i++)
            {
                string face = View.CardFaceText(i).ToUpperInvariant();
                Assert.AreEqual(expect[i], View.CardTag(i), View.CardDef(i).Id);
                if (expect[i].Length == 0)
                {
                    StringAssert.DoesNotContain("COMPLETES", face);
                    StringAssert.DoesNotContain("COMBO", face);
                    StringAssert.DoesNotContain("FIRESTORM", face);
                }
                View.FocusCard(i);
                string tip = View.TooltipText.ToUpperInvariant();
                if (expect[i].Length == 0) StringAssert.DoesNotContain("COMBO", tip, "no recipe talk");
                if (expect[i].Length == 0) StringAssert.DoesNotContain("FIRESTORM", tip, "nor in a stranger's tooltip");
                else StringAssert.Contains(expect[i], tip);
            }
        }

        [UnityTest]
        public IEnumerator Codex_FromTheDraft_ListsWhatYouOwn_AndEveryComboWithItsRecipe()
        {
            Loop.StartRun();
            yield return null;
            Grant("hot_type", "page_break", "firestorm");
            Assert.IsTrue(Discoveries.Found("firestorm"), "milestone 14: picking a combo in a real run discovers it");
            Discoveries.Discover("plague"); // found in an earlier run (the test's throwaway store)
            yield return ClearWaveIntoDraft();
            CodexView codex = View.Codex;
            Assert.IsTrue(View.OpenCodex());
            Assert.IsTrue(codex.Visible);
            StringAssert.Contains("Hot Type", codex.OwnedText);
            StringAssert.Contains("FIRESTORM", codex.OwnedText, "owned combos first");
            StringAssert.Contains("[x] Burn", codex.CombosText);
            StringAssert.Contains("(Hot Type)", codex.CombosText, "which of yours fills it");
            StringAssert.Contains("ACTIVE", codex.CombosText);
            StringAssert.Contains("[ ] Poison", codex.CombosText, "Plague (found before): half there");
            StringAssert.Contains(CodexView.Unknown, codex.CombosText, "the rest are question marks");
            StringAssert.DoesNotContain("BULLET HELL", codex.CombosText, "an undiscovered combo keeps its name to itself");
            StringAssert.DoesNotContain("Spiral", codex.CombosText, "and its recipe");
            Assert.AreEqual(ComboRules.CombosFor(UpgradeFor.Shooter, UpgradeCatalog.All).Count, codex.CombosListed);
            Assert.AreEqual(1, codex.CombosActive);
            Assert.AreEqual(2, codex.CombosFound);
            Assert.IsTrue(Loop.BlockPauseToggle(), "Esc closes the codex, not the run");
            codex.Close();
            Assert.IsFalse(codex.Visible);
            Assert.AreEqual(RunState.Draft, Loop.State, "back to the same cards");
            yield return null;
            Assert.IsTrue(View.Choose(0), "and they still work");
            Assert.AreEqual(DraftStage.Shop, Loop.Stage);
        }

        [UnityTest]
        public IEnumerator Codex_FromThePauseMenu_AndBack()
        {
            Loop.StartRun(spawnRoster: false);
            Grant("cold_type");
            Discoveries.Discover("absolute_zero"); // the codex shows only combos you've found (milestone 14)
            Loop.Pause();
            yield return null;
            var shell = Object.FindFirstObjectByType<ShellController>();
            Assert.IsTrue(shell.PauseMenu.Visible);
            StringAssert.Contains("CODEX", shell.PauseMenu.LabelAt(1));
            shell.OpenCodex();
            Assert.IsTrue(shell.Codex.Visible);
            Assert.IsFalse(shell.PauseMenu.Visible, "the codex replaces the menu");
            StringAssert.Contains("[x] Chill", shell.Codex.CombosText);
            shell.Codex.Close();
            Assert.IsTrue(shell.PauseMenu.Visible, "the menu comes back");
            Assert.AreEqual(RunState.Paused, Loop.State);
            Loop.Resume();
        }
    }
}
