using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 4: the elements' rules (StatusState, rolls, lightning paths) and payloads.</summary>
    public class StatusRulesTests
    {
        /// <summary>Tick in small steps for <paramref name="seconds"/>, adding up what ticked.</summary>
        private static StatusTick Run(StatusState s, float seconds, float step = 0.02f)
        {
            var total = new StatusTick();
            int n = Mathf.RoundToInt(seconds / step);
            for (int i = 0; i < n; i++)
            {
                StatusTick t = s.Tick(step);
                total.Burn += t.Burn;
                total.Poison += t.Poison;
                total.Thawed |= t.Thawed;
                total.BurnEnded |= t.BurnEnded;
                total.PoisonEnded |= t.PoisonEnded;
            }
            return total;
        }

        // ---------- Burn ----------

        [Test]
        public void Burn_TicksEveryHalfSecond_ForThreeSeconds_ThenStops()
        {
            var s = new StatusState();
            s.Burn(1f);
            Assert.IsTrue(s.Burning);
            Assert.AreEqual(0, Run(s, 0.45f).Burn, "no tick before the first interval");
            Assert.AreEqual(1, Run(s, 0.1f).Burn, "first tick at 0.5 s");
            StatusTick rest = Run(s, 3f);
            Assert.AreEqual(5, rest.Burn, "6 ticks in all over 3 s");
            Assert.IsTrue(rest.BurnEnded);
            Assert.IsFalse(s.Burning);
            Assert.AreEqual(0, Run(s, 2f).Burn, "nothing after it ends");
        }

        [Test]
        public void Burn_Refresh_RestartsTheDuration_KeepsTheTickPhase_AndTheStrongerTick()
        {
            var s = new StatusState();
            s.Burn(1f);
            Run(s, 0.3f);
            s.Burn(1f); // refresh 0.3 s in: the next tick still comes at 0.5 s
            Assert.AreEqual(1, Run(s, 0.22f).Burn);
            Assert.AreEqual(3f - 0.22f, s.BurnLeft, 0.03f, "duration restarted at the refresh");
            s.Burn(3f);
            Assert.AreEqual(3f, s.BurnDamage, 1e-4f, "a stronger burn takes over");
            s.Burn(1f);
            Assert.AreEqual(3f, s.BurnDamage, 1e-4f, "a weaker one doesn't lower it");
        }

        [Test]
        public void Burn_FractionalDamage_CarriesBetweenTicks()
        {
            var s = new StatusState();
            s.Burn(1.5f);
            var ticks = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                ticks.Add(Run(s, 0.5f, 0.05f).Burn);
            }
            CollectionAssert.AreEqual(new[] { 1, 2, 1, 2 }, ticks);
        }

        [Test]
        public void Burn_DurationMultiplier_LastsLonger()
        {
            var s = new StatusState();
            s.Burn(1f, 2f);
            Assert.AreEqual(12, Run(s, 6.5f).Burn, "12 ticks over 6 s");
        }

        // ---------- Chill / freeze ----------

        [Test]
        public void Chill_SlowsPerStack_Capped_AndWearsOff()
        {
            var s = new StatusState();
            Assert.AreEqual(1f, s.SpeedMul, 1e-5f);
            s.Chill(1);
            Assert.AreEqual(1f - StatusRules.SlowPerStack, s.SpeedMul, 1e-5f);
            s.Chill(2);
            Assert.AreEqual(1f - 3 * StatusRules.SlowPerStack, s.SpeedMul, 1e-5f);
            Assert.IsTrue(s.CanAct);
            Run(s, StatusRules.ChillSeconds + 0.1f);
            Assert.IsFalse(s.Chilled, "stacks go once nothing chills it for a while");
            Assert.AreEqual(1f, s.SpeedMul, 1e-5f);
            Assert.That(StatusRules.SlowFor(99), Is.EqualTo(StatusRules.MaxSlow));
        }

        [Test]
        public void EnoughChill_Freezes_ThenThaws_WithAGraceBeforeRefreezing()
        {
            var s = new StatusState();
            for (int i = 0; i < StatusRules.FreezeStacks - 1; i++) Assert.IsFalse(s.Chill(1));
            Assert.IsTrue(s.Chill(1), "the 5th chill freezes it");
            Assert.IsTrue(s.Frozen);
            Assert.IsFalse(s.CanAct);
            Assert.AreEqual(0f, s.SpeedMul);
            Assert.AreEqual(0, s.ChillStacks, "stacks are spent on the freeze");
            Assert.IsFalse(s.Chill(5), "frozen ignores more chill");

            StatusTick t = Run(s, StatusRules.FreezeSeconds + 0.05f);
            Assert.IsTrue(t.Thawed);
            Assert.IsFalse(s.Frozen);
            Assert.IsTrue(s.CanAct);
            Assert.IsTrue(s.InFreezeGrace);
            Assert.IsFalse(s.Chill(5), "no instant refreeze");
            Assert.AreEqual(StatusRules.FreezeStacks, s.ChillStacks, "but it is still slowed hard");

            Run(s, StatusRules.FreezeGrace + 0.05f);
            Assert.IsTrue(s.Chill(1), "after the grace a chill freezes it again");
            Assert.AreEqual(2, s.Freezes);
        }

        [Test]
        public void MultiStackChill_CanFreezeInOneHit()
        {
            var s = new StatusState();
            Assert.IsTrue(s.Chill(StatusRules.FreezeStacks));
        }

        // ---------- Poison ----------

        [Test]
        public void Poison_Stacks_TicksPerStack_AndCaps()
        {
            var s = new StatusState();
            s.Poison(2, 0.5f);
            Assert.AreEqual(2, s.PoisonStacks);
            Assert.AreEqual(1, Run(s, 1.01f).Poison, "2 stacks x 0.5 = 1 a tick");
            s.Poison(4, 0.5f);
            Assert.AreEqual(6, s.PoisonStacks);
            Assert.AreEqual(3, Run(s, 1f).Poison);
            s.Poison(50, 0.5f);
            Assert.AreEqual(StatusRules.MaxPoisonStacks, s.PoisonStacks);
        }

        [Test]
        public void Poison_MakesTheNumberTakeMoreDamage_Capped()
        {
            var s = new StatusState();
            Assert.AreEqual(1f, s.DamageTakenMul, 1e-5f);
            s.Poison(4, 0.5f);
            Assert.AreEqual(1f + 4 * StatusRules.PoisonVulnPerStack, s.DamageTakenMul, 1e-5f);
            s.Poison(StatusRules.MaxPoisonStacks, 0.5f);
            Assert.AreEqual(1f + StatusRules.MaxPoisonVuln, s.DamageTakenMul, 1e-5f);
        }

        [Test]
        public void Poison_WearsOff_AfterTheLastPoisoning()
        {
            var s = new StatusState();
            s.Poison(1, 1f);
            StatusTick t = Run(s, StatusRules.PoisonSeconds + 0.1f);
            Assert.AreEqual(4, t.Poison, "4 ticks of 1");
            Assert.IsTrue(t.PoisonEnded);
            Assert.IsFalse(s.Poisoned);
            Assert.AreEqual(1f, s.DamageTakenMul, 1e-5f);
        }

        // ---------- Shock ----------

        [Test]
        public void Shock_CracklesBriefly_AndPowerSurgeStuns()
        {
            var s = new StatusState();
            s.Shock();
            Assert.IsTrue(s.Shocked);
            Assert.IsTrue(s.CanAct, "a plain shock doesn't stop it");
            Run(s, StatusRules.ShockedSeconds + 0.05f);
            Assert.IsFalse(s.Shocked);
            s.Shock(0.5f);
            Assert.IsTrue(s.Stunned);
            Assert.IsFalse(s.CanAct);
            Assert.AreEqual(0f, s.SpeedMul);
            Run(s, 0.55f);
            Assert.IsTrue(s.CanAct);
        }

        [Test]
        public void ShockDamage_IsAShareOfTheHit_AtLeastOne()
        {
            // Milestone 19: a hop deals at least ShockMinDamage (2).
            Assert.AreEqual(StatusRules.ShockMinDamage, StatusRules.ShockDamage(1, 0.5f));
            Assert.AreEqual(3, StatusRules.ShockDamage(6, 0.5f));
            Assert.AreEqual(6, StatusRules.ShockDamage(8, 0.75f));
            Assert.AreEqual(StatusRules.ShockMinDamage, StatusRules.ShockDamage(0, 0.5f), "a lightning hop always stings");
        }

        [Test]
        public void ChainPath_HopsNearestFirst_WithinRange_NeverTwice()
        {
            var pts = new List<Vector2> { new Vector2(3f, 0f), new Vector2(1f, 0f), new Vector2(20f, 0f), new Vector2(5f, 0f) };
            var path = new List<int>();
            StatusRules.ChainPath(Vector2.zero, pts, 5, 4.5f, path);
            CollectionAssert.AreEqual(new[] { 1, 0, 3 }, path, "1 → 3 → 5, then the one at 20 is out of range");
            StatusRules.ChainPath(Vector2.zero, pts, 1, 4.5f, path);
            CollectionAssert.AreEqual(new[] { 1 }, path, "one hop");
            StatusRules.ChainPath(Vector2.zero, pts, 3, 0.5f, path);
            Assert.IsEmpty(path, "nothing near enough");
        }

        [Test]
        public void Nearest_PicksTheClosestWithinRadius()
        {
            var pts = new List<Vector2> { new Vector2(3f, 0f), new Vector2(1f, 0f), new Vector2(9f, 0f) };
            var pick = new List<int>();
            StatusRules.Nearest(Vector2.zero, pts, 2, 4f, pick);
            CollectionAssert.AreEqual(new[] { 1, 0 }, pick);
        }

        // ---------- Rolls and payloads ----------

        [Test]
        public void Roll_EachElementRollsItsOwnChance()
        {
            var p = new ElementPayload { BurnChance = 1f, ChillChance = 0f, ShockChance = 0.5f, PoisonChance = 0.25f };
            Assert.AreEqual(Element.Burn | Element.Shock | Element.Poison, StatusRules.Roll(p, 1f, 0.99f, 0f, 0.4f, 0.2f));
            Assert.AreEqual(Element.Burn, StatusRules.Roll(p, 1f, 0.99f, 0f, 0.6f, 0.3f));
            Assert.AreEqual(Element.Burn, StatusRules.Roll(p, 0.5f, 0.4f, 0f, 0.3f, 0.2f), "half chance: 0.25 and 0.125");
            Assert.AreEqual(Element.None, StatusRules.Roll(default, 1f, 0f, 0f, 0f, 0f), "no chances, nothing fires");
        }

        [Test]
        public void Roll_RateMatchesTheChance()
        {
            var rng = new System.Random(7);
            var p = new ElementPayload { ChillChance = 0.25f };
            int hits = 0;
            for (int i = 0; i < 4000; i++)
                if (StatusRules.Roll(p, 1f, 1f, (float)rng.NextDouble(), 1f, 1f) != Element.None) hits++;
            Assert.That(hits / 4000f, Is.EqualTo(0.25f).Within(0.03f));
        }

        [Test]
        public void Payload_FromStats_ScalesChances_AndFillsStrengths()
        {
            var s = new PlayerStats { BurnChance = 0.2f, ShockChance = 0.5f, ElementChanceMul = 1.5f, ChillStrength = 1, ShockChains = 2,
                PoisonStrength = 2, BurnDamageMul = 2f, StatusDurationMul = 1.4f };
            ElementPayload p = ElementPayload.From(s);
            Assert.AreEqual(0.3f, p.BurnChance, 1e-5f);
            Assert.AreEqual(0.75f, p.ShockChance, 1e-5f);
            Assert.AreEqual(0f, p.ChillChance);
            Assert.AreEqual(2, p.ChillStacks);
            Assert.AreEqual(StatusRules.BaseShockChains + 2, p.ShockChains);
            Assert.AreEqual(3, p.PoisonStacks);
            Assert.AreEqual(StatusRules.BaseBurnDamage * 2f, p.BurnDamage, 1e-5f, "milestone 19: a burn ticks 2 (was 1), doubled");
            Assert.AreEqual(1.4f, p.DurationMul, 1e-5f);
            Assert.IsTrue(p.Any);
            Assert.IsFalse(ElementPayload.From(new PlayerStats()).Any, "a fresh run has no elements");
            Assert.AreEqual(1f, ElementPayload.From(new PlayerStats { ChillChance = 0.9f, ElementChanceMul = 2f }).ChillChance, "capped at 100%");
        }

        [Test]
        public void Payload_Guaranteed_AndExtraChill()
        {
            ElementPayload p = ElementPayload.From(new PlayerStats { BurnChance = 0.1f, ChillChance = 0.2f, ChillStrength = 1 });
            ElementPayload g = p.Guaranteed();
            Assert.AreEqual(1f, g.BurnChance);
            Assert.AreEqual(1f, g.ChillChance);
            Assert.AreEqual(0f, g.ShockChance, "only what you have");
            Assert.AreEqual(2 + 3, g.WithExtraChill(3).ChillStacks, "Ice Caps adds to your own chill");
            ElementPayload none = p.WithoutChances();
            Assert.IsFalse(none.Any);
            ElementPayload ice = none.WithExtraChill(3);
            Assert.AreEqual(3, ice.ChillStacks, "without a chill of your own it is just Ice Caps");
            Assert.AreEqual(1f, ice.ChillChance);
            Assert.AreEqual(Element.Chill, StatusRules.Roll(ice, 1f, 0f, 0.99f, 0f, 0f));
        }

        [Test]
        public void ShotStats_CarryTheRunsElements_AndFragmentsKeepThem()
        {
            ShotStats shot = ShotStats.Of(1, 10f, 1f, 1f, 1, 0f, 0.2f, false).Modified(new PlayerStats { PoisonChance = 0.4f });
            Assert.AreEqual(0.4f, shot.Elements.PoisonChance, 1e-5f);
            Assert.IsTrue(shot.HasBehaviours);
            Assert.AreEqual(0.4f, shot.Fragment().Elements.PoisonChance, 1e-5f, "fragments carry them (rolled at half chance on hit)");
        }
    }

    public class DefenseRulesTests
    {
        [Test]
        public void Resist_TakesAFractionOff_RoundedStochastically()
        {
            Assert.AreEqual(2, DefenseRules.Resist(2, 0f, 0.5f));
            Assert.AreEqual(1, DefenseRules.Resist(2, 0.5f, 0.5f));
            Assert.AreEqual(1, DefenseRules.Resist(1, 0.4f, 0.5f), "0.6 left: lands when the roll is under 0.6");
            Assert.AreEqual(0, DefenseRules.Resist(1, 0.4f, 0.7f), "fully resisted otherwise");
            Assert.AreEqual(0, DefenseRules.Resist(0, 0f, 0f));
        }

        [Test]
        public void Resist_IsCapped()
        {
            Assert.AreEqual(DefenseRules.MaxResist, DefenseRules.Clamp(5f));
            // 10 damage at 99% resist still deals 2 (capped at 80%).
            Assert.AreEqual(2, DefenseRules.Resist(10, 0.99f, 0.99f));
        }

        [Test]
        public void ResistFor_PicksTheStatForTheKindOfHit()
        {
            var s = new PlayerStats { ContactResist = 0.1f, ShotResist = 0.2f, BeamResist = 0.3f };
            Assert.AreEqual(0.1f, DefenseRules.ResistFor(s, DamageKind.Contact), 1e-5f);
            Assert.AreEqual(0.2f, DefenseRules.ResistFor(s, DamageKind.Shot), 1e-5f);
            Assert.AreEqual(0.3f, DefenseRules.ResistFor(s, DamageKind.Beam), 1e-5f);
            Assert.AreEqual(0f, DefenseRules.ResistFor(s, DamageKind.Blast));
            Assert.AreEqual(0f, DefenseRules.ResistFor(null, DamageKind.Shot));
        }

        [Test]
        public void Dodge_Pull_AndStealResists()
        {
            Assert.AreEqual(DefenseRules.MaxDodge, DefenseRules.DodgeChance(new PlayerStats { Dodge = 2f }));
            Assert.AreEqual(0.6f, DefenseRules.PullScale(new PlayerStats { PullResist = 0.4f }), 1e-5f);
            Assert.AreEqual(1f, DefenseRules.PullScale(new PlayerStats()));
            Assert.AreEqual(1, DefenseRules.Steal(3, new PlayerStats { StealResist = 0.6f }, 0.5f), "3 x 0.4 = 1.2");
            Assert.AreEqual(3, DefenseRules.Steal(3, new PlayerStats(), 0.99f));
        }

        [Test]
        public void Armor_BluntsBigHits_AndGlancesSmallOnesOffSometimes()
        {
            Assert.AreEqual(3, DefenseRules.ArmorHit(3, 0, 0f), "no armour");
            Assert.AreEqual(2, DefenseRules.ArmorHit(3, 1, 0f), "a point off a big hit, no glance");
            Assert.AreEqual(1, DefenseRules.ArmorHit(3, 2, 0f));
            Assert.AreEqual(0f, DefenseRules.GlanceChance(3, 2), "it took all it could but nothing to spare");
            // A 1-damage hit against armour 1: a quarter of them glance off, the rest land for 1.
            Assert.AreEqual(0.25f, DefenseRules.GlanceChance(1, 1), 1e-5f);
            Assert.AreEqual(0, DefenseRules.ArmorHit(1, 1, 0.2f));
            Assert.AreEqual(1, DefenseRules.ArmorHit(1, 1, 0.3f));
            Assert.AreEqual(0.5f, DefenseRules.GlanceChance(1, 2), 1e-5f, "more armour, more glances");
            Assert.AreEqual(DefenseRules.MaxGlance, DefenseRules.GlanceChance(1, 9), 1e-5f, "capped: armour never makes you untouchable");
            Assert.AreEqual(0.25f, DefenseRules.GlanceChance(2, 2), 1e-5f, "a 2-hit on armour 2 is blunted to 1, and may glance");
            Assert.AreEqual(0, DefenseRules.ArmorHit(0, 3, 0f));
            int glanced = 0;
            var rng = new System.Random(5);
            for (int i = 0; i < 4000; i++)
                if (DefenseRules.ArmorHit(1, 1, (float)rng.NextDouble()) == 0) glanced++;
            Assert.That(glanced / 4000f, Is.InRange(0.22f, 0.28f), "about a quarter");
        }
    }

    public class ShiftRulesTests
    {
        [Test]
        public void Bars_AreOnePlusExtra_Capped()
        {
            Assert.AreEqual(1, ShiftRules.Bars(new PlayerStats()));
            Assert.AreEqual(2, ShiftRules.Bars(new PlayerStats { ExtraShiftBars = 1 }));
            Assert.AreEqual(ShiftRules.MaxBars, ShiftRules.Bars(new PlayerStats { ExtraShiftBars = 9 }));
            Assert.AreEqual(1, ShiftRules.Bars(null));
        }

        [Test]
        public void Caps_NeedsEveryBar()
        {
            Assert.IsTrue(ShiftRules.IsFull(1f, 1));
            Assert.IsFalse(ShiftRules.IsFull(1f, 2));
            Assert.IsTrue(ShiftRules.IsFull(2f, 2));
            Assert.IsFalse(ShiftRules.IsFull(1.99f, 2));
        }

        [Test]
        public void EachExtraBar_MakesCapsLockLongerAndHarder()
        {
            Assert.AreEqual(1f, ShiftRules.CapsDurationMul(1));
            Assert.AreEqual(1.5f, ShiftRules.CapsDurationMul(2), 1e-5f);
            Assert.AreEqual(2f, ShiftRules.CapsDamageMul(3), 1e-5f);
            Assert.That(ShiftRules.CapsRadiusMul(2), Is.GreaterThan(1f));
        }

        [TestCase(0.6f, 0f)]   // one partial bar: all of it
        [TestCase(1f, 0f)]     // exactly one bar: a whole bar
        [TestCase(1.7f, 1f)]   // the partial top bar; one stays banked
        [TestCase(2f, 1f)]     // two full bars: spend one
        [TestCase(1.02f, 0f)]  // a sliver on top takes the bar under it along
        public void Shift_SpendsTheTopBar_AndBanksTheRest(float meter, float floor) =>
            Assert.AreEqual(floor, ShiftRules.SpendFloor(meter, 0.05f), 1e-5f);

        [Test]
        public void Payout_CountsEveryBar()
        {
            Assert.AreEqual(36, Economy.ShiftPayout(1.5f, new PlayerStats()));
            Assert.AreEqual(3, Economy.KeyReward(new PlayerStats { KeyGold = 3 }));
            Assert.AreEqual(0, Economy.KeyReward(new PlayerStats()));
        }
    }

    public class ElementCatalogTests
    {
        private static IReadOnlyList<UpgradeDef> All => UpgradeCatalog.All;

        [TestCase(UpgradeTag.Burn)]
        [TestCase(UpgradeTag.Chill)]
        [TestCase(UpgradeTag.Shock)]
        [TestCase(UpgradeTag.Poison)]
        [TestCase(UpgradeTag.Element)]
        [TestCase(UpgradeTag.Resist)]
        [TestCase(UpgradeTag.Enemy)]
        [TestCase(UpgradeTag.Ripple)]
        [TestCase(UpgradeTag.Shift)]
        public void NewTags_HaveAtLeastTwoUpgrades_ForCombosToKeyOn(UpgradeTag tag) =>
            Assert.That(All.Count(u => u.HasTag(tag)), Is.GreaterThanOrEqualTo(2), tag.ToString());

        [Test]
        public void EveryElement_HasACommonWayIn_ABooster_AndAnEpic_ForEveryLetter()
        {
            foreach ((string common, string rare, string epic) in new[]
                     {
                         ("hot_type", "burn_in", "firewall"), ("cold_type", "freeze_frame", "freeze_pane"),
                         ("electrotype", "daisy_chain", "power_surge"), ("poison_pen", "malware", "going_viral"),
                     })
            {
                Assert.AreEqual(1, UpgradeCatalog.Get(common).Tier, common);
                Assert.AreEqual(2, UpgradeCatalog.Get(rare).Tier, rare);
                Assert.AreEqual(3, UpgradeCatalog.Get(epic).Tier, epic);
                CollectionAssert.Contains(UpgradeCatalog.Get(rare).Requires, common, "the booster needs the element");
                foreach (string id in new[] { common, rare, epic })
                    Assert.AreEqual(UpgradeFor.Any, UpgradeCatalog.Get(id).For, $"{id}: the O's rams and sparks carry elements too");
            }
        }

        [Test]
        public void Milestone4_AddsAtLeastTwentyUpgrades_ThatSurvivedTheTrim()
        {
            string[] ids =
            {
                "hot_type", "cold_type", "electrotype", "poison_pen", "burn_in", "freeze_frame", "daisy_chain", "malware", "cmyk",
                "firewall", "freeze_pane", "power_surge", "going_viral", "baseline", "grounding", "password", "padding",
                "invisible_ink", "input_lag", "typo", "drop_cap", "paragraph", "white_out", "run_on", "both_shifts", "ice_caps",
                "highlighter", "double_space", "condensed", "master_key",
            };
            foreach (string id in ids) Assert.IsTrue(UpgradeCatalog.TryGet(id, out _), id);
            Assert.That(ids.Length, Is.GreaterThanOrEqualTo(20));
        }

        [Test]
        public void ElementUpgrades_ChangeTheShotPayload()
        {
            var run = new RunUpgrades();
            run.Take(UpgradeCatalog.Get("hot_type"));
            run.Take(UpgradeCatalog.Get("cold_type"));
            ElementPayload p = ElementPayload.From(run.Stats);
            // Milestone 19: 25% / 30% (were 20% / 25%).
            Assert.AreEqual(0.25f, p.BurnChance, 1e-5f);
            Assert.AreEqual(0.3f, p.ChillChance, 1e-5f);
            run.Take(UpgradeCatalog.Get("cmyk"));
            p = ElementPayload.From(run.Stats);
            Assert.AreEqual((0.25f + 0.05f) * 1.3f, p.BurnChance, 1e-4f);
            Assert.AreEqual(0.05f * 1.3f, p.ShockChance, 1e-4f, "CMYK opens every element a little");
        }
    }
}
