using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 11 (the designer's first playtest): the 10-wave story and the endless unlock, the 100-point health scale, the
    /// briefer and harder SHIFT modes, the unused-SHIFT payout, the ¢'s cost, Footnote's rhythm and the forward line of fire.
    /// (Affix theming lives in <see cref="AffixRulesTests"/>, the endless ramp in <see cref="EndlessRulesTests"/>.)
    /// </summary>
    public class CoreFeelTests
    {
        // ---------- The story: 10 waves, Σ on 10 ----------

        [Test]
        public void Story_IsNineWavesOfNumbers_OneNewSymbolAWave_ThenSigmaOnTen()
        {
            Assert.AreEqual(9, WavePlan.Count);
            Assert.AreEqual(10, WavePlan.BossWave);
            Assert.AreEqual(10, WavePlan.StoryWaves);
            var newest = new List<int>();
            for (int i = 0; i < WavePlan.Count; i++) newest.Add(WavePlan.NewestDigit(i));
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 5, 6, 7, 8, 9, 0 }, newest, "@ # $ % ^ & * ( ): one new symbol a wave");
            // Milestone 19: more numbers, each weaker (x0.65), the ramp a little steeper (+8% a wave, was +7%).
            Assert.AreEqual(WavePlan.CrowdHpMul * 1.64f, WavePlan.HpMultiplier(WavePlan.Count - 1), 1e-4f, "the last wave: x1.64 of the crowd's HP");
            Assert.AreEqual(WavePlan.CrowdHpMul, WavePlan.HpMultiplier(0), 1e-4f);
            Assert.That(WavePlan.Size(0), Is.GreaterThanOrEqualTo(6), "wave 1 brings more numbers (was 4)");
            Assert.That(WavePlan.Size(WavePlan.Count - 1), Is.GreaterThanOrEqualTo(12), "wave 9 too (was 8)");
            Assert.That(WavePlan.Power(WavePlan.Count - 1), Is.InRange(1.65f, 1.8f));
            Assert.IsTrue(EndlessRules.IsBossWave(10), "endless meets the same Σ on wave 10");
            Assert.AreEqual(0, EndlessRules.BossLevel(10), "the story's own");
            Assert.AreEqual(1, EndlessRules.BossLevel(20), "then its first return");
        }

        // ---------- Endless opens once you beat THE SUM ----------

        [Test]
        public void AWinOverTheSum_IsOnRecord_UntilTheRecordsAreReset()
        {
            var store = new MemoryRecordStore();
            Records.Store = store;
            try
            {
                // Milestone 24: the win is what opens the O and HARD (ModesAndUnlocksTests); endless is the win screen's button.
                Assert.IsFalse(Records.SigmaBeaten(), "a fresh save");
                Records.Submit(new RunSummary(RunMode.Story, 'a', 6, 200f, 1000, false));
                Assert.IsFalse(Records.SigmaBeaten(), "losing on wave 6 isn't it");
                Records.Submit(new RunSummary(RunMode.Story, 'a', 10, 600f, 9000, true));
                Assert.IsTrue(Records.SigmaBeaten(), "beating THE SUM is");
                Assert.AreEqual(1, Records.SigmaWins('A'), "and it's the A's win");
                Records.ResetAll();
                Assert.IsFalse(Records.SigmaBeaten(), "RESET RECORDS forgets it");
                Assert.AreEqual(0, Records.SigmaWins('A'));
                Records.MarkSigmaBeaten();
                Assert.IsTrue(Records.SigmaBeaten(), "debug / tests can mark it");
            }
            finally
            {
                Records.Store = null;
            }
        }

        // ---------- Health out of 100 ----------

        private static readonly int[] HitsOnYou =
        {
            PlayerHp.DigitTouch, PlayerHp.SymbolTouch, PlayerHp.Pellet, PlayerHp.Cent, PlayerHp.BatSwing, PlayerHp.OrbitTouch,
            PlayerHp.DasherDash, PlayerHp.DasherStreak, PlayerHp.BracketBeam, PlayerHp.Volatile, PlayerHp.HeavyShot,
            PlayerHp.SigmaTouch, PlayerHp.SigmaShot, PlayerHp.SigmaBlade, PlayerHp.SigmaDash, PlayerHp.SigmaStreak,
        };

        [Test]
        public void Health_IsOutOf100_WithFinerHitsThatVary()
        {
            Assert.AreEqual(100, PlayerHp.Base);
            foreach (int hit in HitsOnYou) Assert.That(hit, Is.InRange(4, 35), "no hit is a sliver or a third of you");
            Assert.That(HitsOnYou.Distinct().Count(), Is.GreaterThanOrEqualTo(7), "variety, not a flat x10");
            Assert.Less(PlayerHp.Pellet, PlayerHp.DigitTouch, "a pellet stings less than a bump");
            Assert.Less(PlayerHp.DigitTouch, PlayerHp.SymbolTouch);
            Assert.Less(PlayerHp.DasherDash / (float)PlayerHp.Base, 3f / 8f, "the ^ hits for less than its old 3 of 8");
            Assert.Less(PlayerHp.SigmaShot, PlayerHp.SigmaDash);
            // Where the table is used.
            Assert.AreEqual(PlayerHp.SigmaTouch, SigmaRules.ContactDamage);
            Assert.AreEqual(PlayerHp.Volatile, AffixRules.VolatilePlayerDamage);
            Assert.AreEqual(PlayerHp.HeavyShot, AffixRules.HeavyDamage);
            Assert.Greater(SigmaRules.Damage(PlayerHp.SigmaShot, 1.5f), PlayerHp.SigmaShot, "Σ's power still scales its hits");
        }

        [Test]
        public void Heals_AndHpUpgrades_FollowTheScale()
        {
            Assert.AreEqual(30, ShopCatalog.PatchHeal, "PATCH: 30 of 100 (was 3 of 8)");
            Assert.AreEqual(PlayerHp.MaxHpStep, ShopCatalog.MaxHpGain);
            Assert.AreEqual(0, PlayerHp.HealBetweenWaves, "milestone 19: no heal after a wave by default (was a fifth, 20)");
            var s = new PlayerStats();
            UpgradeCatalog.Get("leading").Apply(s, 1);
            Assert.AreEqual(20, s.MaxHpAdd);
            UpgradeCatalog.Get("bulletproof").Apply(s, 1);
            Assert.AreEqual(50, s.MaxHpAdd);
            Assert.AreEqual(PlayerHp.RegenStep, s.RegenPerWave);
            UpgradeCatalog.Get("white_out").Apply(s, 1);
            Assert.AreEqual(PlayerHp.ShiftHeal, s.ShiftHeal);
            foreach (UpgradeDef d in UpgradeCatalog.All.Concat(UpgradeCatalog.Fallbacks))
            {
                var t = new PlayerStats();
                d.Apply(t, 1);
                if (t.MaxHpAdd != 0) Assert.That(System.Math.Abs(t.MaxHpAdd), Is.GreaterThanOrEqualTo(10), $"{d.Id}: +HP on the 100 scale");
            }
        }

        [Test]
        public void YourArmour_TakesFourAPoint_AndCanGlanceSmallHits()
        {
            Assert.AreEqual(12, DefenseRules.PlayerArmorHit(12, 0, 0f), "no armour");
            Assert.AreEqual(8, DefenseRules.PlayerArmorHit(12, 1, 0f), "a point takes 4 off");
            Assert.AreEqual(4, DefenseRules.PlayerArmorHit(12, 2, 0f));
            Assert.AreEqual(0f, DefenseRules.PlayerGlanceChance(12, 1), "a big hit never glances");
            Assert.AreEqual(1, DefenseRules.PlayerArmorHit(4, 1, 0.9f), "a small hit still lands most of the time...");
            Assert.AreEqual(0, DefenseRules.PlayerArmorHit(4, 1, 0.1f), "...and glances off now and then");
            Assert.That(DefenseRules.PlayerGlanceChance(6, 3), Is.LessThanOrEqualTo(DefenseRules.MaxGlance));
        }

        [Test]
        public void Danger_IsTheLastQuarter()
        {
            Assert.IsTrue(PlayerHp.InDanger(25, 100));
            Assert.IsFalse(PlayerHp.InDanger(26, 100));
            Assert.IsFalse(PlayerHp.InDanger(0, 100), "dead isn't in danger");
        }

        // ---------- SHIFT: briefer, harder ----------

        [Test]
        public void Shift_FillsSlower_AndEveryModeIsBriefer_ButHitsHarder()
        {
            Assert.AreEqual(8, ShiftRules.KeysToFill(ShiftRules.KeyMeter), "8 keys to a full bar (was 5)");
            Assert.Greater(ShiftRules.KeysToFill(ShiftRules.KeyMeter), ShiftRules.KeysToFill(0.2f));
            float perKey = ShiftRules.KeyMeter * ShiftRules.FullShiftSeconds;
            Assert.Less(perKey, 0.2f * 6f, "a key's worth of UPPERCASE is briefer (was 1.2 s)");
            Assert.Less(ShiftRules.FullShiftSeconds, 6f);
            Assert.Less(ShiftRules.CapsSeconds, 8f, "CAPS LOCK is far shorter (was 15 s)");
            Assert.Greater(ShiftRules.CapsSeconds, ShiftRules.FullShiftSeconds, "and still the longest");
            // More powerful while it lasts: damage a second.
            Assert.Greater(ShiftRules.BoltDamage / ShiftRules.BoltInterval, 2f / 0.13f, "UPPERCASE bolts");
            Assert.Greater(ShiftRules.CapsBoltDamage / ShiftRules.CapsInterval, 3f / 0.14f, "the CAPS storm");
            Assert.Greater(ShiftRules.RippleDamageA, 6);
            Assert.Greater(ShiftRules.CapsRippleDamageO, 15);
            Assert.Less(ShiftRules.RippleSeconds, 0.45f, "a sharper shockwave");
            // CAPS LOCK as a whole is weaker: its storm's total damage (5 bolts a volley) over its time.
            float before = 15f / 0.14f * 5 * 3, after = ShiftRules.CapsSeconds / ShiftRules.CapsInterval * 5 * ShiftRules.CapsBoltDamage;
            Assert.Less(after, before * 0.85f, "CAPS LOCK overall: less than before");
        }

        // ---------- Σ: no bracing, no soak (milestone 15: shelled or open, and phase lines) ----------

        [Test]
        public void Sigma_HasNoDamageReduction_OnlyPhaseLines()
        {
            // M11's burst soak (a hidden x0.25) is gone with the rework: a hit lands in full while it's open, never past the line.
            const int max = 2000;
            int floor = SigmaRules.HitFloor(1, max);
            Assert.AreEqual(300, SigmaRules.ClampHit(300, max, floor), "a CAPS LOCK storm's worth lands in full");
            Assert.AreEqual(max - floor, SigmaRules.ClampHit(99999, max, floor), "a huge hit stops on the line");
            Assert.AreEqual(max - SigmaRules.PhaseFloor(1, max), max - floor, "a phase is the most one burst can take");
        }

        // ---------- Money ----------

        [Test]
        public void Kills_PayHalfTheirHp_SymbolsDouble()
        {
            Assert.AreEqual(3, Economy.DigitValue(1), "a 1 has 6 HP: $3");
            Assert.AreEqual(9, Economy.DigitValue(9), "18 HP: $9");
            Assert.AreEqual(10, Economy.DigitValue(0));
            Assert.AreEqual(18, SymbolRules.KillReward(9, true));
            // A story run's kills: about half what they paid.
            int total = 0, before = 0;
            var rng = new System.Random(1);
            for (int i = 0; i < WavePlan.Count; i++)
            foreach (int d in WavePlan.Build(i, rng).Digits)
            {
                total += SymbolRules.KillReward(d, false);
                before += DigitRules.HpForDigit(d);
            }
            Assert.That(total, Is.InRange(before * 0.45f, before * 0.6f), $"${total} (was ${before})");
            // Numbers a # or Σ built, and an &'s splits, pay half (no farming a summoner).
            Assert.AreEqual(9, Economy.Share(SymbolRules.KillReward(9, true), Economy.SpawnedShare));
            Assert.AreEqual(1, Economy.Share(1, Economy.SpawnedShare), "never nothing");
        }

        [Test]
        public void EndlessShop_Inflates_PastTheStory()
        {
            for (int w = 1; w <= WavePlan.StoryWaves; w++) Assert.AreEqual(1f, EndlessRules.PriceMul(w), 1e-5f, $"wave {w}");
            Assert.AreEqual(1.5f, EndlessRules.PriceMul(20), 1e-4f);
            Assert.AreEqual(EndlessRules.MaxPriceMul, EndlessRules.PriceMul(400), 1e-4f);
            ShopItemDef bomb = ShopCatalog.Get(ShopItem.Bomb);
            Assert.AreEqual(35, ShopPricing.Price(bomb, 0, null, 1f));
            Assert.AreEqual(53, ShopPricing.Price(bomb, 0, null, 1.5f), "35 x 1.5 = 52.5");
            Assert.AreEqual(113, ShopPricing.Price(bomb, 10, null, 1.5f), "the cap inflates too (75 x 1.5)");
            var shop = new Shop();
            var ctx = new ShopContext { Money = 100, Hp = 50, MaxHp = 100, ShieldCap = 3, BombCap = 3, HasCards = true, PriceMul = 2f };
            Assert.AreEqual(60, shop.Check(ShopItem.Patch, ctx, null).Price, "PATCH $30 x2 deep in endless");
            Assert.AreEqual(12, shop.Check(ShopItem.Reroll, ctx, null).Price, "a reroll never inflates");
            ctx.PriceMul = 0f;
            Assert.AreEqual(30, shop.Check(ShopItem.Patch, ctx, null).Price, "an unset multiplier is the story's prices");
        }

        [Test]
        public void ACentHit_CostsMoney_AndTheThiefOnlyPaysHalfBack()
        {
            Assert.AreEqual(Economy.CentCost, Economy.CentTake(1f));
            Assert.AreEqual(3, Economy.CentTake(1.6f), "more with the wave's power");
            Assert.AreEqual(1, Economy.CentTake(0f), "always something");
            Assert.AreEqual(15 + 5, Economy.ThiefPayout(15, 10), "its bonus and half of what it took");
            Assert.AreEqual(15, Economy.ThiefPayout(15, 1));
            Assert.AreEqual(0, DefenseRules.Steal(Economy.CentTake(1f), new PlayerStats { StealResist = 0.8f }, 0.99f), "Password still keeps it");
        }

        // ---------- Footnote and the line of fire ----------

        [Test]
        public void Footnote_FiresEveryFewShots_NotEveryOne()
        {
            Assert.Greater(ShotRules.RearShotInterval, 0.11f * 3f, "slower than every third pellet");
            Assert.Less(ShotRules.RearShotInterval, 1f, "but still a steady rhythm");
            StringAssert.DoesNotContain("+1 shot fired behind you.", UpgradeCatalog.Get("footnote").Description);
        }

        [Test]
        public void EveryVolley_KeepsAShotOnTheAim()
        {
            for (int count = 1; count <= 12; count++)
            foreach (float spread in new[] { 0f, 6f, 16f, 40f, 120f })
                Assert.IsTrue(ShotRules.HasForwardShot(count, spread), $"{count} shots over {spread} degrees");
            // Two pellets (Ctrl+C) are twins: both straight ahead, side by side.
            (float a0, float s0) = ShotRules.VolleySlot(0, 2, 6f, 0.25f);
            (float a1, float s1) = ShotRules.VolleySlot(1, 2, 6f, 0.25f);
            Assert.AreEqual(0f, a0, 1e-5f);
            Assert.AreEqual(0f, a1, 1e-5f);
            Assert.AreEqual(0.25f, s0 - s1, 1e-5f, "a twin gap apart");
            // An odd volley fans round the middle shot as before.
            Assert.AreEqual(-8f, ShotRules.VolleySlot(0, 3, 16f, 0.25f).angle, 1e-4f);
            Assert.AreEqual(0f, ShotRules.VolleySlot(1, 3, 16f, 0.25f).angle, 1e-4f);
            // Four: the twins in the middle, the outer pair fanned.
            Assert.AreEqual(-12f, ShotRules.VolleySlot(0, 4, 24f, 0.25f).angle, 1e-4f);
            Assert.AreEqual(0f, ShotRules.VolleySlot(1, 4, 24f, 0.25f).angle, 1e-4f);
            Assert.AreEqual(12f, ShotRules.VolleySlot(3, 4, 24f, 0.25f).angle, 1e-4f);
        }
    }
}
