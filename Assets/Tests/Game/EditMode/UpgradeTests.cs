using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    public class PlayerStatsTests
    {
        [Test]
        public void Defaults_AreIdentity_ShotsMoneyAndSizeUnchanged()
        {
            var s = new PlayerStats();
            ShotStats baseShot = ShotStats.Of(2, 18f, 1.5f, 1.4f, 3, 16f, 0.13f, false);
            ShotStats mod = baseShot.Modified(s);
            Assert.AreEqual(baseShot.Damage, mod.Damage);
            Assert.AreEqual(baseShot.Count, mod.Count);
            Assert.AreEqual(baseShot.SpreadDegrees, mod.SpreadDegrees, 1e-5f);
            Assert.AreEqual(baseShot.Speed, mod.Speed, 1e-5f);
            Assert.AreEqual(baseShot.Scale, mod.Scale, 1e-5f);
            Assert.AreEqual(baseShot.Lifetime, mod.Lifetime, 1e-5f);
            Assert.AreEqual(baseShot.FireInterval, mod.FireInterval, 1e-5f);
            Assert.IsFalse(mod.ClearsShots);
            Assert.AreEqual(4, Economy.KillReward(4, s));
            Assert.AreEqual(0, Economy.Interest(500, s));
            Assert.AreEqual(1f, s.SizeMul);
            Assert.AreEqual(0, s.MaxHpAdd);
            Assert.IsFalse(s.RippleOnShift);
        }

        [Test]
        public void Clone_IsIndependent()
        {
            var a = new PlayerStats { DamageMul = 2f };
            PlayerStats b = a.Clone();
            b.DamageMul = 3f;
            Assert.AreEqual(2f, a.DamageMul);
        }
    }

    public class ShotStatsTests
    {
        [Test]
        public void Modified_AppliesEveryOffenseStat()
        {
            var s = new PlayerStats
            {
                DamageFlat = 1f, DamageMul = 1.5f, FireRateMul = 2f, ExtraProjectiles = 2, ShotSpeedMul = 1.3f,
                ShotSizeMul = 1.35f, RangeMul = 1.5f, ShotsClearShots = true,
            };
            ShotStats m = ShotStats.Of(1, 20f, 0.6f, 1.1f, 1, 0f, 0.11f, false).Modified(s);
            Assert.AreEqual(3f, m.Damage, 1e-5f, "(1 + 1) x 1.5");
            Assert.AreEqual(0.055f, m.FireInterval, 1e-5f);
            Assert.AreEqual(3, m.Count);
            Assert.AreEqual(2 * ShotStats.FanPerExtraProjectile, m.SpreadDegrees, 1e-4f, "copies fan out");
            Assert.AreEqual(26f, m.Speed, 1e-4f);
            Assert.AreEqual(0.81f, m.Scale, 1e-4f);
            Assert.AreEqual(1.65f, m.Lifetime, 1e-4f);
            Assert.IsTrue(m.ClearsShots);
        }

        [Test]
        public void Spread_CanTightenAndWiden()
        {
            ShotStats bolt = ShotStats.Of(2, 19f, 1.5f, 1.4f, 3, 16f, 0.13f, true);
            Assert.AreEqual(9.6f, bolt.Modified(new PlayerStats { SpreadMul = 0.6f }).SpreadDegrees, 1e-4f);
            Assert.AreEqual(40f, bolt.Modified(new PlayerStats { SpreadAdd = 24f }).SpreadDegrees, 1e-4f);
            Assert.AreEqual(0f, bolt.Modified(new PlayerStats { SpreadAdd = -100f }).SpreadDegrees, "never negative");
        }

        [Test]
        public void RollDamage_IsStochasticRounding_NeverBelowOne()
        {
            Assert.AreEqual(2, DamageMath.Roll(1.25f, 0.1f));
            Assert.AreEqual(1, DamageMath.Roll(1.25f, 0.5f));
            Assert.AreEqual(3, DamageMath.Roll(3f, 0.99f), "whole numbers are exact");
            Assert.AreEqual(1, DamageMath.Roll(0.2f, 0f), "a hit always does something");
            var rng = new Random(3);
            double sum = 0;
            for (int i = 0; i < 20000; i++) sum += DamageMath.Roll(1.25f, (float)rng.NextDouble());
            Assert.AreEqual(1.25, sum / 20000, 0.02, "fair on average");
        }

        [Test]
        public void DamageScale_IsBasePlusFlat_TimesMultiplier()
        {
            Assert.AreEqual(9f, DamageMath.Scale(5f, new PlayerStats { DamageFlat = 1f, DamageMul = 1.5f }), 1e-5f);
            Assert.AreEqual(5f, DamageMath.Scale(5f, null));
        }
    }

    public class EconomyTests
    {
        [Test]
        public void KillReward_AddsFlat_ThenMultiplies()
        {
            Assert.AreEqual(9, Economy.KillReward(4, new PlayerStats { KillGoldFlat = 2, GoldMul = 1.5f }));
            Assert.AreEqual(4, Economy.KillReward(4, null));
        }

        // Milestone 11: only the meter you hadn't spent pays ($24 a bar = $3 a key); CAPS seconds still draining pay nothing.
        [TestCase(0f, 0)]
        [TestCase(0.5f, 12)]
        [TestCase(1f, 24)]
        [TestCase(0.375f, 9)] // three keys
        [TestCase(0.01f, 0)]
        public void ShiftPayout_IsUnusedMeterTimes24(float meter, int expected)
        {
            Assert.AreEqual(expected, Economy.ShiftPayout(meter, new PlayerStats()));
        }

        [Test]
        public void ShiftPayout_UsesGoldAndPayoutMultipliers()
        {
            Assert.AreEqual(24, Economy.ShiftPayout(0.5f, new PlayerStats { ShiftPayoutMul = 2f }));
            Assert.AreEqual(36, Economy.ShiftPayout(0.5f, new PlayerStats { ShiftPayoutMul = 2f, GoldMul = 1.5f }));
        }

        [Test]
        public void ShiftPayout_IsAKeyCount_TheClearScreenCanName()
        {
            Assert.AreEqual(3, Economy.KeysWorth(0.375f, ShiftRules.KeyMeter));
            Assert.AreEqual(8, Economy.KeysWorth(1f, ShiftRules.KeyMeter));
            Assert.AreEqual(0, Economy.KeysWorth(0f, ShiftRules.KeyMeter));
            Assert.AreEqual(3 * Economy.ShiftMeterValue / 8, Economy.ShiftPayout(3 * ShiftRules.KeyMeter, null), "$3 a key");
        }

        [Test]
        public void Compound_StartsAtAMaxOf30_AndEachLevelRaisesTheRateAndTheMax()
        {
            UpgradeDef compound = UpgradeCatalog.Get("compound");
            PlayerStats one = UpgradeLevels.At(compound, 1), two = UpgradeLevels.At(compound, 2), three = UpgradeLevels.At(compound, 3);
            Assert.AreEqual(0.1f, one.InterestRate, 1e-4f);
            Assert.AreEqual(30, one.InterestCap);
            Assert.AreEqual(0.15f, two.InterestRate, 1e-4f);
            Assert.AreEqual(45, two.InterestCap);
            Assert.AreEqual(0.2f, three.InterestRate, 1e-4f);
            Assert.AreEqual(60, three.InterestCap);
        }

        [Test]
        public void OnATouchScreen_TheDashIsNeverDealt()
        {
            UpgradeDef dash = UpgradeCatalog.Get("space_bar");
            var ctx = new DraftContext(null, 5, UpgradeFor.Shooter);
            bool was = ControlWords.Touch;
            try
            {
                ControlWords.Touch = false;
                Assert.IsTrue(UpgradeDraft.IsEligible(dash, ctx, UpgradeCatalog.All));
                ControlWords.Touch = true;
                Assert.IsFalse(UpgradeDraft.IsEligible(dash, ctx, UpgradeCatalog.All));
                foreach (UpgradeDef d in UpgradeCatalog.All)
                    if (d.HasTag(UpgradeTag.Dash)) Assert.IsFalse(UpgradeDraft.IsEligible(d, ctx, UpgradeCatalog.All), d.Id);
            }
            finally { ControlWords.Touch = was; }
        }

        [Test]
        public void Italic_AlsoFiresFaster()
        {
            var s = new PlayerStats();
            float before = s.FireRateMul;
            UpgradeCatalog.Get("italic").Apply(s, 1);
            Assert.AreEqual(before + 0.15f, s.FireRateMul, 1e-4f);
        }

        [Test]
        public void Interest_IsAFractionOfBankedMoney_Capped()
        {
            var s = new PlayerStats { InterestRate = 0.1f, InterestCap = 15 };
            Assert.AreEqual(10, Economy.Interest(100, s));
            Assert.AreEqual(4, Economy.Interest(49, s));
            Assert.AreEqual(15, Economy.Interest(400, s));
            Assert.AreEqual(0, Economy.Interest(0, s));
        }
    }

    public class UpgradeCatalogTests
    {
        private static IReadOnlyList<UpgradeDef> All => UpgradeCatalog.All;

        private static Dictionary<string, object> Snapshot(PlayerStats s) =>
            typeof(PlayerStats).GetFields(BindingFlags.Public | BindingFlags.Instance).ToDictionary(f => f.Name, f => f.GetValue(s));

        private static List<string> Diff(PlayerStats a, PlayerStats b)
        {
            Dictionary<string, object> x = Snapshot(a), y = Snapshot(b);
            return x.Keys.Where(k => !Equals(x[k], y[k])).ToList();
        }

        [Test]
        public void IdsAndNames_AreUnique()
        {
            Assert.AreEqual(All.Count, All.Select(u => u.Id).Distinct().Count(), "duplicate id");
            Assert.AreEqual(All.Count, All.Select(u => u.Name.ToLowerInvariant()).Distinct().Count(), "duplicate name");
            foreach (UpgradeDef u in All)
            {
                StringAssert.IsMatch("^[a-z0-9_]+$", u.Id, "ids are snake_case");
                Assert.AreSame(u, UpgradeCatalog.Get(u.Id));
            }
        }

        [Test]
        public void Tiers_Stacks_AndRequirements_AreValid()
        {
            foreach (UpgradeDef u in All)
            {
                Assert.That(u.Tier, Is.InRange(1, 4), u.Id);
                Assert.That(u.MaxStacks, Is.InRange(1, 10), u.Id);
                Assert.IsNotNull(u.Apply, u.Id);
                Assert.AreNotEqual(UpgradeTag.None, u.Tags, $"{u.Id} needs a tag");
                foreach (string r in u.Requires)
                {
                    Assert.IsTrue(UpgradeCatalog.TryGet(r, out _), $"{u.Id} requires unknown '{r}'");
                    Assert.AreNotEqual(u.Id, r, $"{u.Id} requires itself");
                }
                if (u.Tier == 4)
                {
                    Assert.IsNotNull(u.Recipe, $"combo {u.Id} needs a recipe");
                    Assert.That(u.Recipe.Parts.Count, Is.InRange(2, 3), $"combo {u.Id}: 2-3 parts");
                    Assert.AreNotEqual(Combo.None, u.ComboFlag, $"combo {u.Id} sets a flag");
                }
                else Assert.IsNull(u.Recipe, $"{u.Id} is not a combo");
            }
        }

        [Test]
        public void Text_IsShortAndConcrete_AndOnlyUsesCharactersTheFontHas()
        {
            foreach (UpgradeDef u in All)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(u.Name), u.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(u.Description), u.Id);
                Assert.That(u.Name.Length, Is.LessThanOrEqualTo(16), $"{u.Id} name fits a card");
                Assert.That(u.Description.Length, Is.LessThanOrEqualTo(80), $"{u.Id} description is short");
                Assert.That(u.Icon.Length, Is.InRange(1, 5), $"{u.Id} icon");
                foreach (char ch in u.Name + u.Description + u.Icon)
                    Assert.IsTrue(UiFont.Has(ch), $"{u.Id}: '{ch}' is not in the UI font's atlas");
            }
        }

        [Test]
        public void Content_HasEnoughBasics_AndSomeRares()
        {
            Assert.That(All.Count(u => u.Tier == 1), Is.GreaterThanOrEqualTo(25));
            Assert.That(All.Count(u => u.Tier == 2), Is.GreaterThanOrEqualTo(5));
            Assert.That(All.Count(u => u.Tier == 3), Is.GreaterThanOrEqualTo(1));
            Assert.That(All.Count(u => u.For == UpgradeFor.Roller), Is.GreaterThanOrEqualTo(3), "the O gets its own");
        }

        [Test]
        public void Milestone9_TheDullCardsAreGone_AndTheirMergesCarryOn()
        {
            // Cut: flat duplicates (Ultra Black = Bold x2, Turbo Key = Autorepeat x2, Full Circle = Full Stop x1.5, Autocorrect
            // = a Ligature stack, Fridge Magnets = Autocomplete + Sticky Keys, Word Count = Royalties, Spell Check, Subscript,
            // Shift+Delete) and ones you couldn't see (Kerning on a single pellet, Tab, Key Repeat, Warm Boot before frost exists).
            // (Milestone 18 brought back a Tab: the O's, and one you can see: numbers knocked flying into walls and each other.)
            foreach (string id in new[] { "kerning", "wide_margins", "word_count", "spell_check", "key_repeat", "warm_boot",
                         "spam_filter", "subscript", "shift_delete", "long_press", "ultra_black", "turbo_key", "autocorrect",
                         "fridge_magnets", "full_circle" })
                Assert.IsFalse(UpgradeCatalog.TryGet(id, out _), id);
            // Milestone 10 added 10 cards (the keyboard mechanics) and 4 combos on them.
            // Milestone 14 added 5: Ctrl+Alt+Del, Letter Bomb and Autosave (the bomb branch), En Dash, Shift Lock.
            // Milestone 18 added 3: the O's Swash, Tab and Dot Leader.
            // Milestone 25 added 1: the T's Tab Complete.
            Assert.AreEqual(94 + 10 + 5 + 3 + 7 + 1 + 3 + 1, All.Count(u => !u.IsCombo), "16 cut (M9), 10 new (M10), 5 new (M14), 3 new (M18), 7 the T's (M22), Tab Complete (M25), 3 shield + Pull Quote (2026-12-01)");
            Assert.AreEqual(UpgradeFor.Roller, UpgradeCatalog.Get("tab").For, "the new Tab is the O's");
            Assert.AreEqual(16 + 4 + 1, All.Count(u => u.IsCombo), "every combo stays, 4 new (M10), Tab Stack (M22)");
            // Merged into what was left.
            var s = new PlayerStats();
            UpgradeCatalog.Get("italic").Apply(s, 1);
            Assert.AreEqual(0.75f, s.SpreadMul, 1e-5f, "Italic took Kerning's tighter spread");
            s = new PlayerStats();
            UpgradeCatalog.Get("impact").Apply(s, 1);
            Assert.That(s.RippleRadiusMul, Is.GreaterThan(1f), "Impact took Wide Margins' radius");
            s = new PlayerStats();
            UpgradeCatalog.Get("padding").Apply(s, 1);
            Assert.That(s.ShotResist, Is.GreaterThan(0f), "Padding took Spam Filter's shots");
            s = new PlayerStats();
            UpgradeCatalog.Get("all_caps").Apply(s, 1);
            Assert.That(s.ShiftDurationMul, Is.GreaterThan(1f), "All Caps took Long Press");
            Assert.IsFalse(UpgradeCatalog.Get("coupon_code").HasTag(UpgradeTag.Gold), "saving $ isn't making it");
            CollectionAssert.Contains(UpgradeCatalog.Get("font_bomb").Requires, "ctrl_alt_del", "milestone 14: the bomb branch's root");
        }

        [Test]
        public void EveryUpgrade_AppliesWithoutThrowing_AndEveryStackChangesSomething()
        {
            foreach (UpgradeDef u in All)
            {
                var s = new PlayerStats();
                for (int stack = 1; stack <= u.MaxStacks; stack++)
                {
                    PlayerStats before = s.Clone();
                    Assert.DoesNotThrow(() => u.Apply(s, stack), u.Id);
                    Assert.IsNotEmpty(Diff(before, s), $"{u.Id} stack {stack} changed nothing");
                }
            }
        }

        [Test]
        public void Stacking_IsCumulative()
        {
            var run = new RunUpgrades();
            run.Take(UpgradeCatalog.Get("bold"));
            run.Take(UpgradeCatalog.Get("bold"));
            run.Take(UpgradeCatalog.Get("ctrl_c"));
            Assert.AreEqual(1.375f, run.Stats.DamageMul, 1e-5f, "milestone 27: a level past the first adds half of level 1");
            Assert.AreEqual(1, run.Stats.ExtraProjectiles);
        }

        [TestCase(UpgradeTag.Pierce)]
        [TestCase(UpgradeTag.Bounce)]
        [TestCase(UpgradeTag.Homing)]
        [TestCase(UpgradeTag.Split)]
        [TestCase(UpgradeTag.Explosive)]
        [TestCase(UpgradeTag.Crit)]
        [TestCase(UpgradeTag.Pattern)]
        [TestCase(UpgradeTag.Spiral)]
        [TestCase(UpgradeTag.Orbit)]
        public void BulletTags_HaveAtLeastTwoUpgrades_ForCombosToKeyOn(UpgradeTag tag) =>
            Assert.That(All.Count(u => u.HasTag(tag)), Is.GreaterThanOrEqualTo(2), tag.ToString());

        [Test]
        public void BulletBehaviours_AndPatterns_AreAllInTheCatalog()
        {
            // Each behaviour has a basic way in for the A (tier 1 or 2), and the O gets its own takes.
            foreach (string id in new[] { "strikethrough", "backspace", "cross_reference", "ligature", "hyphenate", "page_break",
                         "exclamation", "em_dash", "footnote", "margin_notes", "spiral_bound", "dingbats", "ellipsis" })
                Assert.That(UpgradeCatalog.Get(id).Tier, Is.LessThanOrEqualTo(2), id);
            Assert.That(All.Count(u => u.For == UpgradeFor.Roller && (u.HasTag(UpgradeTag.Pattern) || u.HasTag(UpgradeTag.Bounce) || u.HasTag(UpgradeTag.Crit))),
                Is.GreaterThanOrEqualTo(3), "the O's sparks and crits");
        }

        [Test]
        public void EveryEpic_CanUnlock_ForEachLetterItIsFor()
        {
            foreach (UpgradeDef epic in All.Where(u => u.Tier == 3))
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                if (!UpgradeDraft.FitsCharacter(epic, letter)) continue;
                int sharing = All.Count(o => o != epic && o.Tier < 3 && UpgradeDraft.FitsCharacter(o, letter) && o.SharesTagWith(epic));
                Assert.That(sharing, Is.GreaterThanOrEqualTo(UpgradeDraft.Tier3SharedTags), $"{epic.Id} for {letter}");
            }
        }

        [TestCase(UpgradeFor.Shooter)]
        [TestCase(UpgradeFor.Roller)]
        [TestCase(UpgradeFor.Turret)]
        public void EveryLetter_HasAFullFirstDraft(UpgradeFor letter)
        {
            var innate = letter == UpgradeFor.Roller ? new[] { "carriage_return" } : null;
            var ctx = new DraftContext(null, 0, letter, innate);
            Assert.That(UpgradeDraft.Eligible(All, ctx).Count, Is.GreaterThanOrEqualTo(12));
        }
    }

    public class UpgradeDraftTests
    {
        private static UpgradeDef U(string id, int tier, UpgradeTag tags, UpgradeFor forWho = UpgradeFor.Any, int maxStacks = 1,
            params string[] requires) =>
            new UpgradeDef(id, id.ToUpperInvariant(), "test", tier, tags, (s, _) => s.DamageFlat += 1, maxStacks, forWho, null, requires);

        // A small hand-made pool where every rule can be pinned down.
        private static readonly UpgradeDef[] Pool =
        {
            U("dmg_a", 1, UpgradeTag.Damage),
            U("rate", 1, UpgradeTag.FireRate, UpgradeFor.Shooter),
            U("ram", 1, UpgradeTag.Ram, UpgradeFor.Roller),
            U("gold", 1, UpgradeTag.Gold, maxStacks: 2),
            U("dmg_b", 1, UpgradeTag.Damage),
            U("rare", 2, UpgradeTag.Damage),
            U("rare_req", 2, UpgradeTag.Shot, UpgradeFor.Any, 1, "rate"),
            U("epic_dmg", 3, UpgradeTag.Damage),
            U("epic_gold", 3, UpgradeTag.Gold),
            U("combo", 4, UpgradeTag.Damage, UpgradeFor.Any, 1, "dmg_a", "dmg_b"),
        };

        private static DraftContext Ctx(int picks, UpgradeFor letter = UpgradeFor.Shooter, params (string id, int n)[] owned) =>
            new DraftContext(owned.ToDictionary(o => o.id, o => o.n), picks, letter);

        private static bool Eligible(string id, DraftContext ctx) =>
            UpgradeDraft.IsEligible(Pool.First(u => u.Id == id), ctx, Pool);

        [Test]
        public void Offer_IsThreeDistinctCards()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, Ctx(0), new Random(seed));
                Assert.AreEqual(3, offer.Count);
                Assert.AreEqual(3, offer.Distinct().Count(), $"seed {seed}");
            }
        }

        [Test]
        public void Offer_IsDeterministicForASeed_AndVariesAcrossSeeds()
        {
            DraftContext ctx = Ctx(3, UpgradeFor.Shooter, ("bold", 1), ("italic", 2));
            string Roll(int seed) => string.Join(",", UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(seed)).Select(u => u.Id));
            Assert.AreEqual(Roll(11), Roll(11));
            Assert.That(Enumerable.Range(0, 20).Select(Roll).Distinct().Count(), Is.GreaterThan(10));
        }

        [Test]
        public void Offer_NeverDealsACardYouOwn()
        {
            DraftContext ctx = Ctx(2, UpgradeFor.Shooter, ("gold", 2), ("dmg_a", 1));
            Assert.IsFalse(Eligible("gold", ctx));
            Assert.IsFalse(Eligible("dmg_a", ctx));
            Assert.IsFalse(Eligible("gold", Ctx(1, UpgradeFor.Shooter, ("gold", 1))), "milestone 27: its levels are in the shop");
            Assert.IsTrue(Eligible("gold", Ctx(1, UpgradeFor.Shooter, ("dmg_a", 1))));
            for (int seed = 0; seed < 200; seed++)
                Assert.IsFalse(UpgradeDraft.Offer(Pool, ctx, new Random(seed)).Any(u => u.Id == "gold" || u.Id == "dmg_a"));
        }

        [Test]
        public void Offer_OnlyShowsUpgradesForYourLetter()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                Assert.IsFalse(UpgradeDraft.Offer(UpgradeCatalog.All, Ctx(5), new Random(seed)).Any(u => u.For == UpgradeFor.Roller), "A got an O card");
                var oCtx = new DraftContext(null, 5, UpgradeFor.Roller, new[] { "carriage_return" });
                Assert.IsFalse(UpgradeDraft.Offer(UpgradeCatalog.All, oCtx, new Random(seed)).Any(u => (u.For & UpgradeFor.Roller) == 0), "O got an A card");
            }
            Assert.IsFalse(Eligible("ram", Ctx(0)));
            Assert.IsTrue(Eligible("ram", Ctx(0, UpgradeFor.Roller)));
        }

        [Test]
        public void Tier2_UnlocksAfterTwoPicks_OrRightAwayWithItsPrerequisite()
        {
            Assert.IsFalse(Eligible("rare", Ctx(0)));
            Assert.IsFalse(Eligible("rare", Ctx(1, UpgradeFor.Shooter, ("dmg_a", 1))));
            Assert.IsTrue(Eligible("rare", Ctx(2, UpgradeFor.Shooter, ("dmg_a", 1), ("gold", 1))));

            Assert.IsFalse(Eligible("rare_req", Ctx(0)));
            Assert.IsTrue(Eligible("rare_req", Ctx(1, UpgradeFor.Shooter, ("rate", 1))), "owning the prerequisite unlocks it early");
            Assert.IsFalse(Eligible("rare_req", Ctx(3, UpgradeFor.Shooter, ("gold", 2), ("dmg_a", 1))), "requirements stay hard");
        }

        [Test]
        public void Tier3_NeedsThreePicks_AndAnUpgradeSharingATag()
        {
            // Milestone 5 review: with 100+ upgrades, "4 picks + 2 sharing a tag" showed an epic in 0.3 of 21 cards a run
            // (DraftSimulator); 3 picks + 1 sharing shows ~1.4, still only for builds that lean that way.
            Assert.AreEqual(3, UpgradeDraft.Tier3Picks);
            Assert.AreEqual(1, UpgradeDraft.Tier3SharedTags);
            Assert.IsFalse(Eligible("epic_dmg", Ctx(2, UpgradeFor.Shooter, ("dmg_a", 1), ("dmg_b", 1))), "only 2 picks");
            Assert.IsFalse(Eligible("epic_dmg", Ctx(3, UpgradeFor.Shooter, ("gold", 2), ("rate", 1))), "no damage upgrade");
            Assert.IsTrue(Eligible("epic_dmg", Ctx(3, UpgradeFor.Shooter, ("dmg_a", 1), ("gold", 2))));
            Assert.IsFalse(Eligible("epic_gold", Ctx(3, UpgradeFor.Shooter, ("dmg_a", 1), ("rate", 2))), "nothing gold owned");
            Assert.IsTrue(Eligible("epic_gold", Ctx(3, UpgradeFor.Shooter, ("gold", 2), ("rate", 1))), "one gold upgrade is enough");
        }

        [Test]
        public void Combo_OnlyWithItsRecipe_AndThenItGetsAGuaranteedSlot()
        {
            Assert.IsFalse(Eligible("combo", Ctx(5, UpgradeFor.Shooter, ("dmg_a", 1), ("gold", 2), ("rate", 1))));
            DraftContext ctx = Ctx(2, UpgradeFor.Shooter, ("dmg_a", 1), ("dmg_b", 1));
            Assert.IsTrue(Eligible("combo", ctx));
            for (int seed = 0; seed < 50; seed++)
                Assert.IsTrue(UpgradeDraft.Offer(Pool, ctx, new Random(seed)).Any(u => u.Id == "combo"), $"seed {seed}");
        }

        [Test]
        public void Innate_SatisfiesRequirements_AndIsNeverOffered()
        {
            UpgradeDef impact = UpgradeCatalog.Get("impact");
            var a = new DraftContext(null, 0, UpgradeFor.Shooter);
            var o = new DraftContext(new Dictionary<string, int> { ["sticky_keys"] = 1 }, 1, UpgradeFor.Roller, new[] { "carriage_return" });
            Assert.IsFalse(UpgradeDraft.IsEligible(impact, a, UpgradeCatalog.All), "A needs Carriage Return first");
            // Milestone 14: Impact also waits for a SHIFT pick (for the A that's Carriage Return itself).
            Assert.IsFalse(UpgradeDraft.IsEligible(impact, new DraftContext(null, 0, UpgradeFor.Roller, new[] { "carriage_return" }), UpgradeCatalog.All));
            Assert.IsTrue(UpgradeDraft.IsEligible(impact, o, UpgradeCatalog.All), "the O's shift already ripples");
            var withCr = new DraftContext(new Dictionary<string, int> { ["carriage_return"] = 1 }, 1, UpgradeFor.Shooter);
            Assert.IsTrue(UpgradeDraft.IsEligible(impact, withCr, UpgradeCatalog.All));
            Assert.IsFalse(UpgradeDraft.IsEligible(UpgradeCatalog.Get("carriage_return"), withCr, UpgradeCatalog.All), "max 1");
        }

        [Test]
        public void ABuiltInPrerequisite_DoesntOpenRaresEarly()
        {
            // Milestone 9 probe: the O's built-in shockwave opened every shockwave rare on its first screen (69% saw a rare on
            // draft 1, Absolute Zero in 37% of random runs). Built in still satisfies the requirement; the tier waits.
            UpgradeDef iceCaps = UpgradeCatalog.Get("ice_caps");
            string[] o = { "carriage_return" };
            Assert.IsFalse(UpgradeDraft.IsEligible(iceCaps, new DraftContext(null, 0, UpgradeFor.Roller, o), UpgradeCatalog.All));
            Assert.IsFalse(UpgradeDraft.IsEligible(iceCaps, new DraftContext(new Dictionary<string, int> { ["bold"] = 1 }, 1, UpgradeFor.Roller, o), UpgradeCatalog.All));
            Assert.IsTrue(UpgradeDraft.IsEligible(iceCaps, new DraftContext(new Dictionary<string, int> { ["bold"] = 2 }, 2, UpgradeFor.Roller, o), UpgradeCatalog.All),
                "after two picks, like any rare");
            var tookIt = new DraftContext(new Dictionary<string, int> { ["carriage_return"] = 1 }, 1, UpgradeFor.Shooter);
            Assert.IsTrue(UpgradeDraft.IsEligible(iceCaps, tookIt, UpgradeCatalog.All), "taking the prerequisite still opens it at once");
            Assert.IsTrue(UpgradeDraft.IsNextStep(iceCaps, tookIt));
            Assert.IsFalse(UpgradeDraft.IsNextStep(iceCaps, new DraftContext(null, 2, UpgradeFor.Roller, o)), "built in isn't taken");
        }

        [Test]
        public void TheNextStepOfAnUpgradeYouTook_WeighsMore()
        {
            var ctx = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1 }, 1, UpgradeFor.Shooter);
            Assert.AreEqual(UpgradeDraft.BaseCardWeight + UpgradeDraft.SynergyWeight + UpgradeDraft.PathWeight,
                UpgradeDraft.CardWeight(UpgradeCatalog.Get("burn_in"), ctx, UpgradeCatalog.All), "Hot Type -> Burn-In (and both burn)");
            Assert.AreEqual(UpgradeDraft.BaseCardWeight + UpgradeDraft.SynergyWeight,
                UpgradeDraft.CardWeight(UpgradeCatalog.Get("cold_type"), ctx, UpgradeCatalog.All), "another element: no path");
        }

        [Test]
        public void Offer_ShrinksWhenThePoolRunsDry()
        {
            DraftContext ctx = Ctx(0, UpgradeFor.Shooter, ("dmg_a", 1), ("gold", 2), ("dmg_b", 1), ("combo", 1));
            List<UpgradeDef> offer = UpgradeDraft.Offer(Pool, ctx, new Random(1));
            CollectionAssert.AreEquivalent(new[] { "rate" }, offer.Select(u => u.Id));
            DraftContext all = Ctx(0, UpgradeFor.Shooter, ("dmg_a", 1), ("gold", 2), ("dmg_b", 1), ("combo", 1), ("rate", 1), ("rare_req", 1));
            Assert.IsEmpty(UpgradeDraft.Offer(Pool, all, new Random(1)));
        }

        [Test]
        public void TierWeights_FavourCommons()
        {
            // With everything unlocked, the first card is common ~46% of the time, rare ~33%, epic ~21% (milestone 19: was 58 / 28 / 14).
            DraftContext ctx = Ctx(4, UpgradeFor.Shooter, ("dmg_a", 1), ("dmg_b", 1));
            var counts = new int[5];
            var pool = Pool.Where(u => u.Tier < 4).ToArray();
            for (int seed = 0; seed < 3000; seed++) counts[UpgradeDraft.Offer(pool, ctx, new Random(seed), 1)[0].Tier]++;
            Assert.That(counts[1] / 3000f, Is.InRange(0.38f, 0.54f));
            Assert.That(counts[2] / 3000f, Is.InRange(0.26f, 0.40f));
            Assert.That(counts[3] / 3000f, Is.InRange(0.15f, 0.27f));
            Assert.Greater(counts[1], counts[3], "commons still come most");
        }
    }

    public class RunUpgradesTests
    {
        [Test]
        public void Take_AppliesStats_CountsPicks_AndRespectsMaxStacks()
        {
            var run = new RunUpgrades();
            UpgradeDef cr = UpgradeCatalog.Get("carriage_return");
            UpgradeDef taken = null;
            run.Taken += d => taken = d;
            Assert.IsTrue(run.Take(cr));
            Assert.AreSame(cr, taken);
            Assert.IsTrue(run.Stats.RippleOnShift);
            Assert.IsFalse(run.Take(cr), "max 1");
            Assert.AreEqual(1, run.Picks);
            Assert.AreEqual(1, run.StackOf("carriage_return"));
            Assert.IsTrue(run.Owns("carriage_return"));
            Assert.IsFalse(run.Owns("bold"));
        }

        [Test]
        public void BuildSummary_ListsCombosFirst_ThenPickOrder_WithStacks()
        {
            var run = new RunUpgrades();
            run.Take(UpgradeCatalog.Get("italic"));
            run.Take(UpgradeCatalog.Get("hot_type"));
            run.Take(UpgradeCatalog.Get("italic"));
            run.Take(UpgradeCatalog.Get("page_break"));
            run.Take(UpgradeCatalog.Get("firestorm"));
            List<OwnedUpgrade> owned = BuildSummary.Owned(run);
            CollectionAssert.AreEqual(new[] { "firestorm", "italic", "hot_type", "page_break" }, owned.Select(o => o.Def.Id).ToArray());
            Assert.AreEqual(2, owned[1].Stacks);
            Assert.AreEqual(5, run.Context(UpgradeFor.Shooter).Picks);
            Assert.IsEmpty(BuildSummary.Owned(new RunUpgrades()));
        }

        [Test]
        public void BuildSummary_StatLines_SayWhatTheBuildDoes()
        {
            var run = new RunUpgrades();
            foreach (string id in new[] { "bold", "bold", "extra_bold", "autorepeat", "ctrl_c", "footnote", "exclamation", "hot_type", "slab_serif" })
                run.Take(UpgradeCatalog.Get(id));
            var basics = new BuildBasics { Shooter = true, BaseDamage = 1f, BaseShots = 1, MaxHp = 9, Money = 340, ShieldsPerWave = 0, Bombs = 1, BombCap = 3 };
            List<StatLine> lines = BuildSummary.Lines(run.Stats, basics);
            string Value(string label) => lines.First(l => l.Label == label).Value;
            Assert.AreEqual("2.8 a hit  (x1.38 +1)", Value("DAMAGE"), "(1 + 1) x 1.375 (Bold at level 2)");
            Assert.AreEqual("x1.2", Value("FIRE RATE"));
            Assert.AreEqual("2 a volley  +1 back", Value("SHOTS"));
            Assert.AreEqual("10%  x2", Value("CRIT"));
            Assert.AreEqual("9  ·  ARMOR 1", Value("MAX HP"));
            Assert.AreEqual("340", Value("$"));
            Assert.AreEqual("BURN 25%", Value("ELEMENTS"));
            Assert.AreEqual("1/3", Value("BOMBS"));
            Assert.IsFalse(lines.Any(l => l.Label == "SHIELDS"), "no shields a wave: no line");
            // A plain O: rams, no shots, nothing it doesn't have.
            List<StatLine> o = BuildSummary.Lines(new PlayerStats(), new BuildBasics { Shooter = false, MaxHp = 8, Bombs = 1, BombCap = 3 });
            Assert.IsFalse(o.Any(l => l.Label == "SHOTS" || l.Label == "FIRE RATE" || l.Label == "CRIT" || l.Label == "ELEMENTS"));
            Assert.AreEqual("x1 a ram", o.First(l => l.Label == "DAMAGE").Value);
        }
    }

    public class HealthMaxTests
    {
        [Test]
        public void RaisingMax_HealsTheGain_LoweringItTrims_NeverToZero()
        {
            var h = new Health(8);
            h.TakeDamage(5);
            h.SetMax(10);
            Assert.AreEqual(10, h.Max);
            Assert.AreEqual(5, h.Current);
            h.SetMax(4);
            Assert.AreEqual(4, h.Current);
            h.TakeDamage(3);
            h.SetMax(2);
            Assert.AreEqual(1, h.Current, "trimming never kills");
            Assert.Throws<ArgumentOutOfRangeException>(() => h.SetMax(0));
        }
    }
}
