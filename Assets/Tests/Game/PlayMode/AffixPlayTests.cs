using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 6 in the arena: enemy affixes, their counters, rewards, the intro toast and the wave roll.</summary>
    public class AffixPlayTests : ArenaTestBase
    {
        private static int Hp(EnemyController e) => e.Damageable.Health.Current;
        private Hud Hud => Object.FindFirstObjectByType<Hud>();
        private DraftView View => Object.FindFirstObjectByType<DraftView>();

        private EnemyController SpawnAffixed(int digit, Vector2 offset, EnemyAffix affixes, bool still = true)
        {
            EnemyController e = Spawner.SpawnEnemy(digit, PlayerPos + offset, -1, affixes);
            if (still) e.Pattern = new HoldStill();
            return e;
        }

        private IEnumerator FireOnce(Vector2 dir)
        {
            Input.AimWorld = PlayerPos + dir * 5f;
            yield return null;
            Input.FireHeld = true;
            yield return null;
            Input.FireHeld = false;
            yield return new WaitForSeconds(0.35f); // the pellet lands; the weapon is ready again
        }

        private void Grant(string id) => Assert.IsTrue(Loop.GrantUpgrade(id), id);

        private void KillAll()
        {
            for (int pass = 0; pass < 4 && Spawner.AliveCount > 0; pass++)
                foreach (EnemyController e in new List<EnemyController>(Spawner.Alive))
                    if (e != null) e.Damageable.ApplyDamage(999, Team.Player, Vector2.up);
        }

        // ---------- Frost ----------

        [UnityTest]
        public IEnumerator Frost_ItsTouchSlowsYou_FrostShowsOnYou_ThenThaws()
        {
            Loop.StartRun(spawnRoster: false);
            SpawnAffixed(9, Vector2.left * 14f, EnemyAffix.None); // keeps the sandbox going (it ends when the field is clear)
            Assert.AreEqual(1f, Player.SpeedMultiplier, 1e-4f);
            int hp = Player.Damageable.Health.Current;
            EnemyController e = SpawnAffixed(9, Vector2.right * 2.5f, EnemyAffix.Frost, still: false);
            e.Pattern = new Charge();
            yield return WaitUntil(() => Player.Damageable.Health.Current < hp, 3f, "the frost number's touch");
            Assert.AreEqual(AffixRules.FrostSlow, Player.SlowFactor, 1e-4f, "-40% move speed");
            Assert.AreEqual(AffixRules.FrostSlow, Player.SpeedMultiplier, 1e-4f);
            Assert.That(Player.FrostHits, Is.GreaterThanOrEqualTo(1));
            yield return null;
            Assert.Greater(Player.FrostOverlay.Strength, 0.9f, "a full frost slow: thick frost");
            // (the hurt blink hides the glyph, and the frost with it, every other beat)
            yield return WaitUntil(() => Player.FrostOverlay.Visible, 0.5f, "frost on your letter");
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            // Really slower: walk for a moment (measured on the body: the transform lags a physics step).
            Vector2 from = Player.Body.position;
            Input.Move = Vector2.left;
            yield return new WaitForSeconds(0.3f);
            float slowWalk = Vector2.Distance(from, Player.Body.position);
            Input.Move = Vector2.zero;
            yield return WaitUntil(() => Player.SlowFactor >= 1f, 2f, "the thaw");
            yield return null;
            Assert.IsFalse(Player.FrostOverlay.Visible, "thawed");
            from = Player.Body.position;
            Input.Move = Vector2.left;
            yield return new WaitForSeconds(0.3f);
            float walk = Vector2.Distance(from, Player.Body.position);
            Input.Move = Vector2.zero;
            Assert.Less(slowWalk, walk * 0.8f, $"chilled you walk slower ({slowWalk:0.00} vs {walk:0.00})");
        }

        [UnityTest]
        public IEnumerator Frost_ItsShotsSlowYou_HitsRefresh_AntifreezeIgnoresIt()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Damageable.GodMode = false;
            EnemyController e = SpawnAffixed(4, Vector2.right * 5f, EnemyAffix.Frost);
            e.BecomeSymbol();
            e.Pattern = new HoldStill();
            Assert.IsTrue(e.HasAffix(EnemyAffix.Frost), "still frosty as a $");
            var thief = (ThiefAbility)e.Ability;
            yield return WaitUntil(() => thief.CentsFired >= 1, 3f, "a cent");
            Projectile cent = e.Weapon.LastProjectile;
            Assert.AreEqual(EnemyAffix.Frost, cent.SourceAffixes, "its shots carry the frost");
            Assert.AreNotEqual(e.Cent.projectileColor, cent.GetComponent<SpriteRenderer>().color, "and look icy");
            yield return WaitUntil(() => Player.FrostHits >= 1, 4f, "a frost cent to land");
            Assert.AreEqual(DamageKind.Shot, Player.Damageable.LastKind);
            Assert.AreEqual(AffixRules.FrostSlow, Player.SlowFactor, 1e-4f);
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return WaitUntil(() => Player.SlowFactor >= 1f, 2.5f, "the thaw");

            // Hits refresh the slow, they don't multiply it.
            EnemyAffixes.HitPlayer(EnemyAffix.Frost, null, Player);
            EnemyAffixes.HitPlayer(EnemyAffix.Frost, null, Player);
            Assert.AreEqual(AffixRules.FrostSlow, Player.SlowFactor, 1e-4f);
            Assert.That(Player.SlowSecondsLeft, Is.LessThanOrEqualTo(AffixRules.FrostSeconds + 1e-3f));
            yield return WaitUntil(() => Player.SlowFactor >= 1f, 2.5f, "the thaw");

            Grant("antifreeze");
            int hits = Player.FrostHits;
            EnemyAffixes.HitPlayer(EnemyAffix.Frost, null, Player);
            Assert.AreEqual(1f, Player.SlowFactor, "Antifreeze: immune");
            Assert.AreEqual(hits, Player.FrostHits);
            Assert.AreEqual(1, Player.FrostShrugged);
        }

        // ---------- Armored ----------

        [UnityTest]
        public IEnumerator Armored_HasMoreHp_TakesAPointOffEachHit_SansSerifIgnoresIt()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.DamageFlat = 1f; // pellets hit for 2
            EnemyController e = SpawnAffixed(9, Vector2.right * 4f, EnemyAffix.Armored);
            Assert.AreEqual(DigitRules.Scaled(DigitRules.HpForDigit(9), 1.5f), e.Damageable.Health.Max, "+50% HP");
            int hp = Hp(e);
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(hp - 1, Hp(e), "2 - 1 armour");
            Assert.AreEqual(1, e.AffixState.Deflected);
            Assert.IsTrue(e.AffixState.PlateVisible, "steel plating");

            Grant("sans_serif");
            hp = Hp(e);
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(hp - 2, Hp(e), "Sans Serif: full damage");
            Assert.AreEqual(1, e.AffixState.Deflected);
        }

        [UnityTest]
        public IEnumerator Armored_CritsGoThrough_AndABlastCracksThePlatingForGood()
        {
            Loop.StartRun(spawnRoster: false);
            Player.Stats.DamageFlat = 1f;
            Player.Stats.CritChance = 1f;
            EnemyController e = SpawnAffixed(9, Vector2.right * 4f, EnemyAffix.Armored);
            int hp = Hp(e);
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(hp - 4, Hp(e), "a crit (2 x 2) finds the gap");
            Player.Stats.CritChance = 0f;

            hp = Hp(e);
            Blast.Explode(e.Body.position + Vector2.left * 0.5f, 1.5f, 3, Team.Player);
            Assert.AreEqual(hp - 3, Hp(e), "a blast lands in full");
            Assert.IsFalse(e.AffixState.ArmorIntact, "and strips the armour");
            Assert.AreEqual("CRACKED", FeelService.LastPopText);
            yield return null;
            Assert.IsFalse(e.AffixState.PlateVisible, "the plate shatters off");
            hp = Hp(e);
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(hp - 2, Hp(e), "full damage from now on");
        }

        // ---------- Swift ----------

        [UnityTest]
        public IEnumerator Swift_MovesAndActs40PercentFaster_WithSpeedLines()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController plain = SpawnAffixed(9, new Vector2(12f, 4f), EnemyAffix.None, still: false);
            EnemyController swift = SpawnAffixed(9, new Vector2(12f, -4f), EnemyAffix.Swift, still: false);
            plain.Pattern = new Charge();
            swift.Pattern = new Charge();
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(4f, plain.Body.linearVelocity.magnitude, 0.25f);
            Assert.AreEqual(4f * AffixRules.SwiftSpeedMul, swift.Body.linearVelocity.magnitude, 0.3f, "+40% move speed");
            Assert.AreEqual(AffixRules.SwiftSpeedMul, swift.Tempo, 1e-4f, "and its power's tempo");
            Assert.IsTrue(swift.AffixState.TrailVisible, "speed lines");
            Assert.IsFalse(plain.AffixState.TrailVisible);
            // A swift * spins and fires faster.
            swift.BecomeSymbol();
            Assert.AreEqual(AffixRules.SwiftSpeedMul, swift.Tempo, 1e-4f, "still swift as a symbol");
        }

        // ---------- Volatile ----------

        [UnityTest]
        public IEnumerator Volatile_FlashesThenExplodes_HurtingYouAndNumbersInRange()
        {
            Loop.StartRun(spawnRoster: false);
            int hp = Player.Damageable.Health.Current;
            int blasts = VolatileBlast.Count;
            EnemyController v = SpawnAffixed(3, Vector2.right * 1.6f, EnemyAffix.Volatile);
            EnemyController near = SpawnAffixed(9, new Vector2(1.6f, 1.6f), EnemyAffix.None);
            EnemyController far = SpawnAffixed(9, Vector2.left * 6f, EnemyAffix.None);
            int nearHp = Hp(near), farHp = Hp(far);
            v.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            Assert.AreEqual(1, VolatileBlast.Live, "a fuse is burning");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(hp, Player.Damageable.Health.Current, "nothing yet: the 0.5 s flash warns you");
            Assert.AreEqual(blasts, VolatileBlast.Count);
            yield return WaitUntil(() => VolatileBlast.Count > blasts, 1f, "the blast");
            Assert.AreEqual(hp - AffixRules.VolatilePlayerDamage, Player.Damageable.Health.Current, "it hurts you in range");
            Assert.AreEqual(nearHp - AffixRules.VolatileNumberDamage, Hp(near), "and the numbers beside it");
            Assert.AreEqual(farHp, Hp(far), "not far ones");
            Assert.AreEqual(0, VolatileBlast.Live);
        }

        [UnityTest]
        public IEnumerator Volatile_OutOfRangeIsSafe_BlastShieldIgnoresIt_AndItErasesShots()
        {
            Loop.StartRun(spawnRoster: false);
            SpawnAffixed(9, Vector2.down * 9f, EnemyAffix.None); // keeps the sandbox going
            int hp = Player.Damageable.Health.Current;
            int blasts = VolatileBlast.Count;
            EnemyController v = SpawnAffixed(3, Vector2.right * 5f, EnemyAffix.Volatile);
            v.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            yield return WaitUntil(() => VolatileBlast.Count > blasts, 1f, "the blast");
            Assert.AreEqual(hp, Player.Damageable.Health.Current, "out of range: safe");

            Grant("blast_shield");
            v = SpawnAffixed(3, Vector2.left * 1.4f, EnemyAffix.Volatile);
            EnemyController near = SpawnAffixed(9, new Vector2(-1.4f, -1.2f), EnemyAffix.None);
            int nearHp = Hp(near);
            int erased = VolatileBlast.ShotsErased;
            Vector2 at = v.Body.position;
            v.Damageable.ApplyDamage(999, Team.Player, Vector2.left);
            blasts = VolatileBlast.Count;
            // An enemy shot flying through as it goes off is erased.
            yield return new WaitForSeconds(AffixRules.VolatileFuse - 0.12f);
            Projectile shot = Object.Instantiate(near.Pellet.projectilePrefab);
            shot.Launch(at + Vector2.up * 0.5f, Vector2.up, near.Pellet, Team.Enemy);
            yield return WaitUntil(() => VolatileBlast.Count > blasts, 1f, "the blast");
            Assert.AreEqual(hp, Player.Damageable.Health.Current, "Blast Shield: it can't hurt you");
            Assert.AreEqual(nearHp - 2 * AffixRules.VolatileNumberDamage, Hp(near), "and it hits numbers twice as hard");
            Assert.Greater(VolatileBlast.ShotsErased, erased, "enemy shots inside are erased");
        }

        // ---------- Regenerating ----------

        [UnityTest]
        public IEnumerator Regenerating_HealsWhenLeftAlone_BurnStopsIt_ReadOnlyToo()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnAffixed(9, Vector2.right * 5f, EnemyAffix.Regenerating);
            e.Damageable.ApplyDamage(5, Team.Player, Vector2.zero);
            int hurt = Hp(e);
            yield return new WaitForSeconds(1.6f);
            Assert.AreEqual(hurt, Hp(e), "nothing for 2 s after a hit");
            yield return WaitUntil(() => Hp(e) > hurt, 1f, "the first heal");
            Assert.AreEqual(hurt + 1, Hp(e));
            Assert.AreEqual(Palette.AffixRegen, FeelService.LastPopColor, "a green +1");
            yield return WaitUntil(() => Hp(e) > hurt + 1, 1.3f, "1 a second");

            // Burning: no regeneration while it lasts.
            ElementPayload burn = ElementPayload.Strengths(1f);
            burn.BurnChance = 1f;
            ElementHits.Apply(e.Damageable, burn, 1);
            Assert.IsTrue(e.Status.Burning);
            int healed = e.AffixState.Healed;
            int low = Hp(e);
            while (e.Status.Burning)
            {
                Assert.That(Hp(e), Is.LessThanOrEqualTo(low), "no healing while it burns");
                low = Hp(e);
                yield return null;
            }
            Assert.AreEqual(healed, e.AffixState.Healed);
            yield return WaitUntil(() => Hp(e) > low, 4.5f, "healing again once the flames are out");

            Grant("read_only");
            e.Damageable.ApplyDamage(2, Team.Player, Vector2.zero);
            int ro = Hp(e);
            yield return new WaitForSeconds(3.2f);
            Assert.AreEqual(ro, Hp(e), "Read-Only: numbers can't heal");
        }

        // ---------- Shielded ----------

        [UnityTest]
        public IEnumerator Shielded_BlocksThreeHits_ThenTakesDamage()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnAffixed(9, Vector2.right * 4f, EnemyAffix.Shielded);
            int hp = Hp(e);
            Assert.AreEqual(3, e.AffixState.ShieldLeft);
            Assert.AreEqual(6, e.AffixState.HexSidesLeft, "a hex");
            for (int i = 0; i < 3; i++)
            {
                yield return FireOnce(Vector2.right);
                Assert.AreEqual(hp, Hp(e), $"hit {i + 1} blocked");
                Assert.AreEqual(2 - i, e.AffixState.ShieldLeft);
                Assert.AreEqual(4 - 2 * i, e.AffixState.HexSidesLeft, "two sides break off a hit");
            }
            Assert.AreEqual(3, e.AffixState.Blocks);
            yield return FireOnce(Vector2.right);
            Assert.AreEqual(hp - 1, Hp(e), "the 4th hit lands");
        }

        [UnityTest]
        public IEnumerator Shielded_ClearFormattingBreaksItInOneHit_AndBurnSlipsPast()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnAffixed(9, Vector2.right * 4f, EnemyAffix.Shielded);
            int hp = Hp(e);
            ElementPayload burn = ElementPayload.Strengths(1f);
            burn.BurnChance = 1f;
            e.Status.Apply(Element.Burn, burn);
            yield return WaitUntil(() => Hp(e) < hp, 1.5f, "a burn tick");
            Assert.AreEqual(3, e.AffixState.ShieldLeft, "damage over time slips past the hex without breaking it");

            EnemyController f = SpawnAffixed(9, Vector2.left * 4f, EnemyAffix.Shielded);
            Grant("clear_formatting");
            int fhp = Hp(f);
            yield return FireOnce(Vector2.left);
            Assert.AreEqual(fhp, Hp(f), "still blocked");
            Assert.AreEqual(0, f.AffixState.ShieldLeft, "but the whole hex is gone");
            Assert.AreEqual(0, f.AffixState.HexSidesLeft);
        }

        // ---------- Vampiric / Brood ----------

        [UnityTest]
        public IEnumerator Vampiric_DrinksWhenItHurtsYou()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnAffixed(9, Vector2.right * 2.5f, EnemyAffix.Vampiric, still: false);
            e.Damageable.ApplyDamage(6, Team.Player, Vector2.zero);
            int hurt = Hp(e);
            int hp = Player.Damageable.Health.Current;
            e.Pattern = new Charge();
            yield return WaitUntil(() => Player.Damageable.Health.Current < hp, 3f, "its bite");
            Assert.AreEqual(hurt + AffixRules.VampHeal(e.Damageable.Health.Max), Hp(e), "it heals what it drank");
            Assert.AreEqual(Palette.AffixVampiric, FeelService.LastPopColor);
        }

        [UnityTest]
        public IEnumerator Brood_HatchesTwoWeakerLowerDigits()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnAffixed(5, Vector2.right * 5f, EnemyAffix.Brood);
            int full = DigitRules.Scaled(DigitRules.HpForDigit(4), 1f);
            e.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            // An affixed number may drop a SHIFT key where it dies (20% an affix), right under its hatchlings: one grabbed it and
            // shifted into a 18-HP $ about one run in five (milestone 12 caught it). Not what this test is about.
            Loop.PowerUps.ClearAll();
            yield return null;
            Assert.AreEqual(2, Spawner.AliveCount, "two hatchlings");
            foreach (EnemyController c in Spawner.Alive)
            {
                Assert.AreEqual(4, c.Digit, "one digit lower");
                Assert.AreEqual(AffixRules.BroodHp(full), c.Damageable.Health.Max,
                    $"half the HP (mul {Spawner.CurrentHpMultiplier}, full {full}, {c.name}, symbol {c.IsSymbol}, scale {c.transform.localScale.x})");
                Assert.AreEqual(EnemyAffix.None, c.Affixes, "hatchlings are plain");
                Assert.Less(c.transform.localScale.x, 1f, "and small");
            }
            Assert.AreNotEqual(RunState.Won, Loop.State, "the field isn't clear yet");
        }

        // ---------- Through the SHIFT, rewards, the intro ----------

        [UnityTest]
        public IEnumerator Affixes_SurviveTheShiftIntoASymbol()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController e = SpawnAffixed(2, Vector2.right * 5f, EnemyAffix.Armored | EnemyAffix.Swift);
            Color digitTint = e.BaseColor;
            Assert.AreNotEqual(Palette.ForDigit(2), digitTint, "tinted by its affix");
            yield return null;
            Assert.AreEqual(2, e.AffixState.MarkersVisible);
            Assert.AreEqual(2, e.AffixState.RingsVisible);
            // It grabs a SHIFT key and becomes its symbol.
            PowerUp key = Loop.PowerUps.SpawnAt(e.Body.position);
            Assert.IsNotNull(key);
            yield return WaitUntil(() => e.IsSymbol, 2f, "the shift");
            yield return null;
            Assert.AreEqual(EnemyAffix.Armored | EnemyAffix.Swift, e.Affixes);
            Assert.AreEqual(DigitRules.Scaled(SymbolRules.SymbolMaxHp(2), 1.5f), e.Damageable.Health.Max, "armoured symbol HP");
            Assert.AreEqual(AffixRules.SwiftSpeedMul, e.Tempo, 1e-4f);
            Assert.AreEqual(2, e.AffixState.MarkersVisible, "markers stay");
            Assert.AreEqual(2, e.AffixState.RingsVisible, "rings stay");
            Assert.IsTrue(e.AffixState.PlateVisible, "the plate follows the new glyph");
            Assert.AreNotEqual(Palette.Symbol, e.BaseColor, "the symbol red is tinted too");
            Assert.IsTrue(e.AffixState.ArmorIntact);
        }

        [UnityTest]
        public IEnumerator AffixedKills_PayMore_BountyHunterMoreStill()
        {
            Loop.StartRun(spawnRoster: false);
            EnemyController plain = SpawnAffixed(5, Vector2.right * 5f, EnemyAffix.None);
            EnemyController frost = SpawnAffixed(5, Vector2.left * 5f, EnemyAffix.Frost);
            EnemyController two = SpawnAffixed(5, Vector2.up * 5f, EnemyAffix.Frost | EnemyAffix.Swift);
            int baseReward = SymbolRules.KillReward(5, false);
            int money = Loop.Wallet.Money;
            plain.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            Assert.AreEqual(money + baseReward, Loop.Wallet.Money);
            money = Loop.Wallet.Money;
            frost.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            Assert.AreEqual(money + AffixRules.Reward(baseReward, EnemyAffix.Frost), Loop.Wallet.Money, "+50% for an affix");
            StringAssert.StartsWith("+$", FeelService.LastPopText, "the bigger payout pops");
            Grant("bounty_hunter");
            money = Loop.Wallet.Money;
            two.Damageable.ApplyDamage(999, Team.Player, Vector2.right);
            Assert.AreEqual(money + baseReward * 2 + 2 * 2, Loop.Wallet.Money, "two affixes: x2, and Bounty Hunter's $2 each (M11: was $4)");
            yield return null;
        }

        [UnityTest]
        public IEnumerator FirstAppearance_ShowsAToast_OncePerAffix()
        {
            Loop.StartRun(spawnRoster: false);
            yield return null;
            SpawnAffixed(3, Vector2.right * 6f, EnemyAffix.None);
            Assert.AreEqual(0, Hud.AffixToastsShown, "plain numbers: no toast");
            SpawnAffixed(3, Vector2.right * 6f, EnemyAffix.Frost);
            yield return null;
            Assert.AreEqual(1, Hud.AffixToastsShown);
            // Milestone 11: a name tag, no explanation (the look says what it does).
            Assert.AreEqual("FROST", Hud.AffixToastText);
            Assert.AreEqual(1, Hud.AffixToastsVisible);
            SpawnAffixed(4, Vector2.left * 6f, EnemyAffix.Frost);
            yield return null;
            Assert.AreEqual(1, Hud.AffixToastsShown, "only the first time in a run");
            SpawnAffixed(4, Vector2.up * 6f, EnemyAffix.Swift | EnemyAffix.Armored);
            yield return null;
            Assert.AreEqual(EnemyAffix.Frost | EnemyAffix.Swift | EnemyAffix.Armored, Loop.AffixesSeen);
            Assert.AreEqual(2, Hud.AffixToastsVisible, "two at a time");
            Assert.AreEqual(1, Hud.AffixToastsQueued, "the third waits its turn");
            yield return WaitUntil(() => Hud.AffixToastsShown == 3, 6f, "the third toast");
            yield return WaitUntil(() => Hud.AffixToastsVisible == 0, 8f, "the toasts to fade");
        }

        // ---------- The run ----------

        [UnityTest]
        public IEnumerator Wave7_IsTheShieldedWave_OneAffixANumber()
        {
            // Milestone 11: the first affix waves are themed, one kind each (wave 7: SHIELDED).
            Loop.StartRun(startWave: 7);
            yield return null;
            Assert.AreEqual(7, Loop.Waves.CurrentWave);
            List<EnemyController> affixed = Spawner.Alive.Where(e => e.Affixes != EnemyAffix.None).ToList();
            Assert.That(affixed.Count, Is.GreaterThanOrEqualTo(1), "wave 7 brings affixed numbers");
            foreach (EnemyController e in affixed) Assert.AreEqual(EnemyAffix.Shielded, e.Affixes, "one kind, one each");
            Assert.AreEqual(EnemyAffix.Shielded, Loop.AffixesSeen);
            Assert.That(Hud.AffixToastsShown, Is.GreaterThanOrEqualTo(1));
            // Waves 1-3 are plain.
        }

        [UnityTest]
        public IEnumerator Wave1_IsPlain()
        {
            Loop.StartRun();
            yield return null;
            Assert.IsTrue(Spawner.Alive.All(e => e.Affixes == EnemyAffix.None));
            Assert.AreEqual(EnemyAffix.None, Loop.AffixesSeen);
        }
    }
}
