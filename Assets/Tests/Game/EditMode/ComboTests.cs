using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Editor;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 5: combo recipes, eligibility, the card hints, synergy weighting and reachability.</summary>
    public class ComboCatalogTests
    {
        private static IReadOnlyList<UpgradeDef> All => UpgradeCatalog.All;
        private static IEnumerable<UpgradeDef> Combos => All.Where(u => u.IsCombo);
        private static readonly string[] OInnate = { "carriage_return" };

        [Test]
        public void ThereAreAtLeast14Combos_EachWithItsOwnFlag_AndBothLettersGetPlenty()
        {
            Assert.That(Combos.Count(), Is.GreaterThanOrEqualTo(14));
            Assert.AreEqual(Combos.Count(), Combos.Select(c => c.ComboFlag).Distinct().Count(), "one behaviour per combo");
            foreach (UpgradeDef c in Combos)
            {
                Assert.AreEqual(1, c.MaxStacks, c.Id);
                var s = new PlayerStats();
                c.Apply(s, 1);
                Assert.IsTrue(s.Has(c.ComboFlag), $"{c.Id} switches its behaviour on");
                foreach (ComboPart p in c.Recipe.Parts)
                {
                    if (p.IsSpecific) Assert.IsTrue(UpgradeCatalog.TryGet(p.Id, out UpgradeDef d) && !d.IsCombo, $"{c.Id}: '{p.Id}'");
                    else Assert.AreNotEqual(UpgradeTag.None, p.Tag, c.Id);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(p.Label), c.Id);
                }
                StringAssert.Contains(" + ", c.Recipe.Text, c.Id);
            }
            Assert.That(ComboRules.CombosFor(UpgradeFor.Shooter, All).Count, Is.GreaterThanOrEqualTo(12), "the A");
            Assert.That(ComboRules.CombosFor(UpgradeFor.Roller, All).Count, Is.GreaterThanOrEqualTo(8), "the O");
            Assert.That(Combos.Count(c => c.For == UpgradeFor.Roller), Is.GreaterThanOrEqualTo(2), "the O's own");
        }

        /// <summary>
        /// For every combo and every letter it's for: the fewest picks that make it eligible, picking each piece as soon as
        /// the draft rules allow (tier unlocks, prerequisites) and a plain filler otherwise. Real offers are random; this
        /// proves the recipe is there to be had.
        /// </summary>
        [Test]
        public void EveryCombo_CanBeUnlocked_InAFewPicks_ForEachLetterItIsFor()
        {
            var report = new List<string>();
            foreach (UpgradeDef combo in Combos)
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                if (!UpgradeDraft.FitsCharacter(combo, letter)) continue;
                int picks = MinPicks(combo, letter, out List<string> path);
                report.Add($"{combo.Id}/{letter}: {picks} [{string.Join(", ", path)}]");
                Assert.That(picks, Is.InRange(2, 4), $"{combo.Id} for {letter}: {string.Join(", ", path)}");
            }
            UnityEngine.Debug.Log("[Combos] fastest routes:\n" + string.Join("\n", report));
        }

        private static int MinPicks(UpgradeDef combo, UpgradeFor letter, out List<string> bestPath)
        {
            string[] innate = letter == UpgradeFor.Roller ? OInnate : Array.Empty<string>();
            List<List<UpgradeDef>> options = combo.Recipe.Parts.Select(p =>
                p.IsSpecific && innate.Contains(p.Id)
                    ? new List<UpgradeDef> { null }
                    : All.Where(d => !d.IsCombo && UpgradeDraft.FitsCharacter(d, letter) && !innate.Contains(d.Id) && p.Matches(d)).ToList()).ToList();
            int best = int.MaxValue;
            bestPath = new List<string> { "unreachable" };
            foreach (List<UpgradeDef> pick in Product(options))
            {
                List<UpgradeDef> needed = pick.Where(d => d != null).Distinct().ToList();
                if (needed.Count != pick.Count(d => d != null)) continue; // each part needs its own upgrade
                int n = Simulate(combo, letter, innate, needed, out List<string> path);
                if (n < best)
                {
                    best = n;
                    bestPath = path;
                }
            }
            return best;
        }

        private static int Simulate(UpgradeDef combo, UpgradeFor letter, string[] innate, List<UpgradeDef> needed, out List<string> path)
        {
            path = new List<string>();
            var want = new List<UpgradeDef>(needed);
            foreach (UpgradeDef d in needed)
            foreach (string r in d.Requires)
                if (!innate.Contains(r) && !want.Any(w => w.Id == r)) want.Insert(0, UpgradeCatalog.Get(r));
            var stacks = new Dictionary<string, int>();
            UpgradeDef filler = UpgradeCatalog.Get("leading"); // Health: in no recipe
            for (int picks = 0; picks <= 8; picks++)
            {
                var ctx = new DraftContext(stacks, picks, letter, innate);
                if (UpgradeDraft.IsEligible(combo, ctx, All)) return picks;
                UpgradeDef next = want.FirstOrDefault(w => !stacks.ContainsKey(w.Id) && UpgradeDraft.IsEligible(w, ctx, All)) ?? filler;
                stacks[next.Id] = (stacks.TryGetValue(next.Id, out int k) ? k : 0) + 1;
                path.Add(next.Id);
            }
            return int.MaxValue;
        }

        private static IEnumerable<List<UpgradeDef>> Product(List<List<UpgradeDef>> options, int i = 0)
        {
            if (i == options.Count)
            {
                yield return new List<UpgradeDef>();
                yield break;
            }
            foreach (UpgradeDef d in options[i])
            foreach (List<UpgradeDef> rest in Product(options, i + 1))
            {
                rest.Insert(0, d);
                yield return rest;
            }
        }

        [Test]
        public void RealCatalog_Firestorm_NeedsBurnAndExplosive_ForTheA_Only()
        {
            UpgradeDef firestorm = UpgradeCatalog.Get("firestorm");
            var burnOnly = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1, ["bold"] = 1 }, 2, UpgradeFor.Shooter);
            Assert.IsFalse(UpgradeDraft.IsEligible(firestorm, burnOnly, All));
            var both = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1, ["page_break"] = 1 }, 2, UpgradeFor.Shooter);
            Assert.IsTrue(UpgradeDraft.IsEligible(firestorm, both, All));
            var asO = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1, ["page_break"] = 1 }, 2, UpgradeFor.Roller, OInnate);
            Assert.IsFalse(UpgradeDraft.IsEligible(firestorm, asO, All), "an A combo");
            for (int seed = 0; seed < 40; seed++)
                Assert.IsTrue(UpgradeDraft.Offer(All, both, new Random(seed)).Any(u => u.IsCombo), $"a combo slot, seed {seed}");
            var owned = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1, ["page_break"] = 1, ["firestorm"] = 1 }, 3, UpgradeFor.Shooter);
            Assert.IsFalse(UpgradeDraft.IsEligible(firestorm, owned, All), "once is enough");
        }

        [Test]
        public void RealCatalog_CapsForever_NeedsRunOn_AndTheOsInnateShockwaveDoesntFillARippleTag()
        {
            // Milestone 14: Caps + Run-On (it was Caps + Autocomplete; the keys in CAPS LOCK went to Shift Lock).
            UpgradeDef caps = UpgradeCatalog.Get("caps_forever");
            var keys = new DraftContext(new Dictionary<string, int> { ["all_caps"] = 1, ["autocomplete"] = 1 }, 2, UpgradeFor.Shooter);
            Assert.IsFalse(UpgradeDraft.IsEligible(caps, keys, All), "the magnet isn't Run-On");
            var runOn = new DraftContext(new Dictionary<string, int> { ["all_caps"] = 1, ["run_on"] = 1 }, 2, UpgradeFor.Shooter);
            Assert.IsTrue(UpgradeDraft.IsEligible(caps, runOn, All));

            UpgradeDef zero = UpgradeCatalog.Get("absolute_zero");
            var oChill = new DraftContext(new Dictionary<string, int> { ["cold_type"] = 1 }, 1, UpgradeFor.Roller, OInnate);
            Assert.IsFalse(UpgradeDraft.IsEligible(zero, oChill, All), "the O's built-in wave isn't a pick");
            var oChillImpact = new DraftContext(new Dictionary<string, int> { ["cold_type"] = 1, ["impact"] = 1 }, 2, UpgradeFor.Roller, OInnate);
            Assert.IsTrue(UpgradeDraft.IsEligible(zero, oChillImpact, All));
            var iceCapsAlone = new DraftContext(new Dictionary<string, int> { ["ice_caps"] = 1, ["carriage_return"] = 1 }, 2, UpgradeFor.Shooter);
            Assert.IsTrue(UpgradeDraft.IsEligible(zero, iceCapsAlone, All), "Ice Caps (chill) + Carriage Return (ripple)");
        }
    }

    public class ComboRulesTests
    {
        private static UpgradeDef U(string id, UpgradeTag tags, int tier = 1) =>
            new UpgradeDef(id, id.ToUpperInvariant(), "test", tier, tags, (s, _) => s.DamageFlat += 1);

        private static readonly UpgradeDef Burn = U("burn", UpgradeTag.Burn);
        private static readonly UpgradeDef Boom = U("boom", UpgradeTag.Explosive, 2);
        private static readonly UpgradeDef BurnBoom = U("burn_boom", UpgradeTag.Burn | UpgradeTag.Explosive, 3);
        private static readonly UpgradeDef Wave = U("wave", UpgradeTag.Ripple);
        private static readonly UpgradeDef Gold = U("gold", UpgradeTag.Gold);

        private static readonly UpgradeDef Storm = UpgradeDef.NewCombo("storm", "STORM", "test", Combo.Firestorm,
            new ComboRecipe(ComboPart.OfTag(UpgradeTag.Burn), ComboPart.OfTag(UpgradeTag.Explosive)), UpgradeTag.Burn | UpgradeTag.Explosive,
            UpgradeFor.Any, "S");
        private static readonly UpgradeDef Rich = UpgradeDef.NewCombo("rich", "RICH", "test", Combo.MidasTouch,
            new ComboRecipe(ComboPart.OfUpgrade("wave", "Wave"), ComboPart.OfTag(UpgradeTag.Gold)), UpgradeTag.Gold, UpgradeFor.Any, "R");
        private static readonly UpgradeDef OnlyA = UpgradeDef.NewCombo("only_a", "ONLY A", "test", Combo.BulletHell,
            new ComboRecipe(ComboPart.OfTag(UpgradeTag.Gold), ComboPart.OfTag(UpgradeTag.Burn)), UpgradeTag.Gold, UpgradeFor.Shooter, "A");

        private static readonly UpgradeDef[] Pool = { Burn, Boom, BurnBoom, Wave, Gold, Storm, Rich, OnlyA };

        private static DraftContext Ctx(UpgradeFor letter = UpgradeFor.Shooter, string[] innate = null, params string[] owned) =>
            new DraftContext(owned.ToDictionary(o => o, _ => 1), owned.Length, letter, innate);

        [Test]
        public void EachPart_NeedsADifferentUpgrade()
        {
            Assert.AreEqual(1, ComboRules.PartsMet(Storm, Ctx(owned: "burn_boom"), Pool), "one upgrade can't be both the Burn and the Explosive");
            Assert.IsFalse(ComboRules.RecipeMet(Storm, Ctx(owned: "burn_boom"), Pool));
            Assert.IsTrue(ComboRules.RecipeMet(Storm, Ctx(owned: new[] { "burn_boom", "burn" }), Pool), "it can be the Explosive");
            Assert.IsTrue(ComboRules.RecipeMet(Storm, Ctx(owned: new[] { "burn", "boom" }), Pool));
            var fill = new UpgradeDef[2];
            ComboRules.PartsMet(Storm, Ctx(owned: new[] { "burn_boom", "burn" }), Pool, fill);
            Assert.AreSame(Burn, fill[0]);
            Assert.AreSame(BurnBoom, fill[1], "the matching finds the assignment that fills both");
        }

        [Test]
        public void SpecificParts_TakeOnlyThatUpgrade_OrAnInnateOne()
        {
            Assert.IsFalse(ComboRules.RecipeMet(Rich, Ctx(owned: new[] { "gold", "burn" }), Pool));
            Assert.IsTrue(ComboRules.RecipeMet(Rich, Ctx(owned: new[] { "gold", "wave" }), Pool));
            Assert.IsTrue(ComboRules.RecipeMet(Rich, Ctx(UpgradeFor.Shooter, new[] { "wave" }, "gold"), Pool), "built in counts");
            // But an innate upgrade never fills a tag part.
            UpgradeDef rippleCombo = UpgradeDef.NewCombo("ripple_combo", "RIPPLE", "test", Combo.AbsoluteZero,
                new ComboRecipe(ComboPart.OfTag(UpgradeTag.Ripple), ComboPart.OfTag(UpgradeTag.Gold)), UpgradeTag.Ripple, UpgradeFor.Any, "R");
            var pool = Pool.Append(rippleCombo).ToArray();
            Assert.IsFalse(ComboRules.RecipeMet(rippleCombo, Ctx(UpgradeFor.Shooter, new[] { "wave" }, "gold"), pool));
        }

        [Test]
        public void Combos_AreNeverIngredients_AndRespectTheLetter()
        {
            Assert.AreEqual(0, ComboRules.PartsMet(OnlyA, Ctx(owned: "rich"), Pool), "a combo with the Gold tag isn't a Gold upgrade");
            Assert.IsTrue(UpgradeDraft.IsEligible(OnlyA, Ctx(owned: new[] { "gold", "burn" }), Pool));
            Assert.IsFalse(UpgradeDraft.IsEligible(OnlyA, Ctx(UpgradeFor.Roller, null, "gold", "burn"), Pool));
            CollectionAssert.AreEqual(new[] { Storm, Rich }, ComboRules.CombosFor(UpgradeFor.Roller, Pool));
        }

        [Test]
        public void Hints_SayWhichCombo_ACardAdvances_AndCompletesComeFirst()
        {
            DraftContext ctx = Ctx(owned: "burn");
            List<ComboHint> boom = ComboRules.HintsFor(Boom, ctx, Pool);
            Assert.AreEqual(1, boom.Count);
            Assert.AreSame(Storm, boom[0].Combo);
            Assert.IsTrue(boom[0].Completes);

            List<ComboHint> gold = ComboRules.HintsFor(Gold, ctx, Pool);
            Assert.AreEqual(2, gold.Count, "half of RICH, and completes ONLY A");
            Assert.AreSame(OnlyA, gold[0].Combo, "the one it completes first");
            Assert.IsTrue(gold[0].Completes);
            Assert.IsFalse(gold[1].Completes);

            Assert.IsEmpty(ComboRules.HintsFor(Burn, ctx, Pool), "levelling up what you own adds no piece");
            Assert.IsEmpty(ComboRules.HintsFor(BurnBoom, Ctx(owned: new[] { "burn", "boom", "storm" }), Pool), "storm is owned");
            Assert.IsEmpty(ComboRules.HintsFor(Storm, ctx, Pool), "combos aren't pieces");
            Assert.IsTrue(ComboRules.IsComboPiece(Wave, ctx, Pool));
            Assert.IsFalse(ComboRules.IsComboPiece(Burn, ctx, Pool));
            Assert.IsFalse(ComboRules.IsComboPiece(Wave, ctx, Pool, startedOnly: true), "RICH isn't started");
            Assert.IsTrue(ComboRules.IsComboPiece(Boom, ctx, Pool, startedOnly: true), "STORM is");
        }

        [Test]
        public void ASecondUpgradeForAFilledPart_DoesntAdvanceIt()
        {
            DraftContext ctx = Ctx(owned: "burn");
            Assert.IsFalse(ComboRules.Advances(BurnBoom, Rich, ComboRules.Owned(ctx, Pool), ctx.Innate, out _));
            Assert.IsTrue(ComboRules.Advances(BurnBoom, Storm, ComboRules.Owned(ctx, Pool), ctx.Innate, out bool completes),
                "but as the Explosive it does");
            Assert.IsTrue(completes);
        }
    }

    public class SynergyWeightingTests
    {
        private static IReadOnlyList<UpgradeDef> All => UpgradeCatalog.All;

        [Test]
        public void CardWeight_IsBase_PlusSynergy_PlusComboPiece()
        {
            var ctx = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1 }, 1, UpgradeFor.Shooter);
            Assert.AreEqual(UpgradeDraft.BaseCardWeight, UpgradeDraft.CardWeight(UpgradeCatalog.Get("leading"), ctx, All), "nothing in common");
            Assert.AreEqual(UpgradeDraft.BaseCardWeight + UpgradeDraft.SynergyWeight,
                UpgradeDraft.CardWeight(UpgradeCatalog.Get("cold_type"), ctx, All),
                "an element (shares ELEMENT); half of Absolute Zero, but that combo isn't started");
            Assert.AreEqual(UpgradeDraft.BaseCardWeight + UpgradeDraft.ComboPieceWeight,
                UpgradeDraft.CardWeight(UpgradeCatalog.Get("page_break"), ctx, All), "completes Firestorm");
            Assert.AreEqual(UpgradeDraft.BaseCardWeight + UpgradeDraft.ComboPieceWeight,
                UpgradeDraft.CardWeight(UpgradeCatalog.Get("carriage_return"), ctx, All), "completes Heat Wave");
            Assert.AreEqual(UpgradeDraft.BaseCardWeight, UpgradeDraft.CardWeight(UpgradeCatalog.Get("hot_type"), ctx, All),
                "a level-up of itself shares nothing new and fills no new part");
        }

        [Test]
        public void Offers_StayDeterministicForASeed()
        {
            var ctx = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1, ["ctrl_c"] = 1, ["bold"] = 2 }, 4, UpgradeFor.Shooter);
            for (int seed = 0; seed < 60; seed++)
            {
                string a = string.Join(",", UpgradeDraft.Offer(All, ctx, new Random(seed)).Select(u => u.Id));
                string b = string.Join(",", UpgradeDraft.Offer(All, ctx, new Random(seed)).Select(u => u.Id));
                Assert.AreEqual(a, b, $"seed {seed}");
            }
        }

        [Test]
        public void Weighting_LeansTheDraftTowardYourBuild()
        {
            // First card of a 1-card common offer: with Hot Type owned, burn/element cards and combo pieces show up more.
            // Commons plus the combos (so the weighting knows the recipes; none is eligible with one pick).
            UpgradeDef[] commons = All.Where(u => u.Tier == 1 || u.IsCombo).ToArray();
            var none = new DraftContext(null, 1, UpgradeFor.Shooter);
            var burn = new DraftContext(new Dictionary<string, int> { ["hot_type"] = 1 }, 1, UpgradeFor.Shooter);
            // Milestone 27: Hot Type itself never comes back once owned, so it doesn't count either way.
            bool Related(UpgradeDef d) => d.Id != "hot_type" &&
                                          (d.HasTag(UpgradeTag.Element) || d.HasTag(UpgradeTag.Ripple) || d.HasTag(UpgradeTag.Explosive));
            int Count(DraftContext ctx)
            {
                int n = 0;
                for (int seed = 0; seed < 3000; seed++)
                    if (Related(UpgradeDraft.Offer(commons, ctx, new Random(seed), 1)[0])) n++;
                return n;
            }
            int without = Count(none), with = Count(burn);
            Assert.That(with, Is.GreaterThan(without * 1.4f), $"{with} vs {without}");
        }
    }

    public class DraftBalanceTests
    {
        [Test]
        public void SimulatedRuns_ReachCombos_AndSeeEpics()
        {
            // 7 picks a story run (after waves 1-7). A player who goes for combos should usually land one; even picking at
            // random, some runs get there. Epics show up about once a run.
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                DraftSimulator.Stats seeker = DraftSimulator.Simulate(letter, 120, 7, DraftSimulator.Policy.ComboSeeker, 3);
                DraftSimulator.Stats random = DraftSimulator.Simulate(letter, 120, 7, DraftSimulator.Policy.Random, 3);
                UnityEngine.Debug.Log($"[Draft] {letter} seeker: {seeker}\n[Draft] {letter} random: {random}");
                Assert.That(seeker.RunsWithCombo, Is.GreaterThan(0.6), $"{letter} seeker: {seeker}");
                Assert.That(random.RunsOfferedCombo, Is.GreaterThan(0.2), $"{letter} random: {random}");
                Assert.That(random.EpicsSeen, Is.InRange(0.6, 4.0), $"{letter}: {random}");
                Assert.That(random.RaresSeen, Is.InRange(2.5, 9.0), $"{letter}: {random}");
                Assert.That(seeker.ComboTaken.Count, Is.GreaterThanOrEqualTo(5), $"{letter}: several different combos come up");
            }
        }
    }

    /// <summary>
    /// Milestone 9's balance probe (<see cref="DraftSimulator.Probe"/>: hundreds of seeded 9-draft runs, random picks, a combo
    /// whenever one is offered) as a guard: no dead cards, no combo that everyone gets, build-definers that show up early,
    /// and the O's first screen without rares.
    /// </summary>
    public class DraftProbeTests
    {
        [TestCase(UpgradeFor.Shooter)]
        [TestCase(UpgradeFor.Roller)]
        public void Probe_NoDeadCards_NoRunawayCombo_DefinersShowUpEarly(UpgradeFor letter)
        {
            DraftSimulator.ProbeResult r = DraftSimulator.Probe(letter, 300, 9, DraftSimulator.Policy.Random, 7);
            foreach (DraftSimulator.CardStats c in r.Cards.Values)
            {
                if (UpgradeCatalog.IsRetired(c.Def)) continue; // 2026-12-01: defined, never dealt
                Assert.That(c.RunsEligible, Is.GreaterThan(0), $"{c.Def.Id} can never be dealt to {letter}");
                // Endless-only counters (milestone 11: armour and healing turn up past the story) wait for the last draft or later.
                // Milestone 14: cards deeper in the tech tree wait for their roots, so only the roots must turn up often.
                if (!c.Def.IsCombo && !c.Def.IsGated && c.Def.FromWave <= WavePlan.Count)
                    Assert.That(r.RunShare(c.RunsOffered), Is.GreaterThanOrEqualTo(0.04), $"{c.Def.Id} is almost never offered");
                if (c.Def.IsCombo)
                {
                    Assert.That(r.RunShare(c.RunsOwned), Is.GreaterThan(0.0), $"{c.Def.Id} never comes together");
                    // Milestone 19: a combo piece's pair comes back on purpose, so combos come together more often (was < 22%).
                    // Milestone 27: no repeats, so every pick is a new card and recipes fill a little sooner (was < 32%; the O's
                    // Absolute Zero, with its built-in shockwave, measured 33%).
                    Assert.That(r.RunShare(c.RunsOwned), Is.LessThan(0.36), $"{c.Def.Id} comes up in too many runs");
                }
            }
            Assert.AreEqual(0.0, r.RareByDraft[0], "no rares on the first screen (the O's built-in shockwave used to open them)");
            Assert.That(r.DefinersByWave4, Is.GreaterThanOrEqualTo(2.0), "a few ways to build show up by wave 4");
            if (letter == UpgradeFor.Shooter)
                // Milestone 14: Shift+4 lost its bomb-for-25-kills refill (the bot's bomb engine), so the guard eased from 9%.
                // Milestone 19: pairs come back (the guard eased from 12%).
                Assert.That(r.RunShare(r.Of("shift_4").RunsOwned), Is.LessThan(0.17), "Shift+4 was in 13% of random runs");
            UnityEngine.Debug.Log($"[Probe] {letter}: combos/run {r.CombosPerRun:0.00}, definers by wave 4 {r.DefinersByWave4:0.0}");
        }
    }

    public class ComboEconomyTests
    {
        [Test]
        public void Midas_IsTenPercentPerTwentyDollars_CappedAt200()
        {
            var s = new PlayerStats();
            Assert.AreEqual(0f, Economy.MidasBonus(500, s), "not without the combo");
            s.Combos |= Combo.MidasTouch;
            // Milestone 11: income halved, so the step halved ($60 → $30). Milestone 19 (combos do more): $20, capped at +200%.
            Assert.AreEqual(0f, Economy.MidasBonus(19, s), 1e-5f);
            Assert.AreEqual(0.1f, Economy.MidasBonus(20, s), 1e-5f);
            Assert.AreEqual(0.9f, Economy.MidasBonus(199, s), 1e-5f);
            Assert.AreEqual(2f, Economy.MidasBonus(5000, s), 1e-5f, "+200% at most");
            s.WealthBonus = 1f;
            Assert.AreEqual(4f, DamageMath.Scale(2f, s), 1e-5f, "damage doubles at +100%");
        }

        [Test]
        public void CashBomb_PaysPerShotAndPerHit_TimesGold()
        {
            var s = new PlayerStats();
            Assert.AreEqual(0, Economy.CashBombPayout(10, 3, s));
            s.Combos |= Combo.CashBomb;
            Assert.AreEqual(10 * Economy.CashBombPerShot + 3 * Economy.CashBombPerHit, Economy.CashBombPayout(10, 3, s));
            s.GoldMul = 1.5f;
            // Milestone 19: $2 a shot, $5 a number (was $1 / $3): 35 x 1.5 = 52.5, rounded up.
            Assert.AreEqual(53, Economy.CashBombPayout(10, 3, s), "35 x 1.5 = 52.5, rounded up");
        }
    }
}
