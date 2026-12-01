using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 19, part 2: every power-up stronger (the elements, Underscore, the combos' own effects), bigger cards likelier,
    /// a combo piece's pair brought back, and every symbol's own late-wave upgrade with its line on START WAVE.
    /// </summary>
    public class PowerRulesTests
    {
        [Test]
        public void TheElements_HitHarder_ThanBefore()
        {
            Assert.That(StatusRules.BaseBurnDamage / StatusRules.BurnTick, Is.GreaterThanOrEqualTo(4f), "burn: 4 a second (was 2)");
            Assert.That(StatusRules.FreezeStacks, Is.LessThan(5), "fewer chills to freeze (was 5)");
            Assert.That(StatusRules.FreezeSeconds, Is.GreaterThan(1.6f));
            Assert.That(StatusRules.SlowPerStack, Is.GreaterThan(0.12f));
            Assert.That(StatusRules.BaseShockChains, Is.GreaterThan(2), "lightning hops further (was 2)");
            Assert.That(StatusRules.ShockDamageFraction, Is.GreaterThan(0.5f));
            Assert.AreEqual(StatusRules.ShockMinDamage, StatusRules.ShockDamage(1, StatusRules.ShockDamageFraction), "a pellet's lightning still hurts");
            Assert.That(StatusRules.PoisonDamagePerStack, Is.GreaterThan(0.5f));
            Assert.That(StatusRules.PoisonVulnPerStack, Is.GreaterThan(0.05f));
            // The cards say what they do.
            StringAssert.Contains("25% chance to burn: 4 damage a second", UpgradeCatalog.Get("hot_type").Description);
            StringAssert.Contains($"{StatusRules.FreezeStacks} chills freeze", UpgradeCatalog.Get("cold_type").Description);
            StringAssert.Contains($"arcs to {StatusRules.BaseShockChains} numbers", UpgradeCatalog.Get("electrotype").Description);
            StringAssert.Contains($"+{Mathf.RoundToInt(StatusRules.PoisonVulnPerStack * 100f)}% damage taken", UpgradeCatalog.Get("poison_pen").Description);
            foreach ((string id, float chance) in new[] { ("hot_type", 0.25f), ("cold_type", 0.3f), ("electrotype", 0.2f), ("poison_pen", 0.25f) })
            {
                var s = new PlayerStats();
                UpgradeCatalog.Get(id).Apply(s, 1);
                float got = id == "hot_type" ? s.BurnChance : id == "cold_type" ? s.ChillChance : id == "electrotype" ? s.ShockChance : s.PoisonChance;
                Assert.AreEqual(chance, got, 1e-5f, id);
                StringAssert.Contains($"{Mathf.RoundToInt(chance * 100f)}%", UpgradeCatalog.Get(id).Description, id);
            }
        }

        [Test]
        public void Underscore_DrawsALongerLine_ThatHurtsMore()
        {
            Assert.That(TypingRules.TrailSeconds(1), Is.GreaterThanOrEqualTo(2.4f), "level 1: 2.4 s (was 1.35)");
            Assert.That(TypingRules.TrailSeconds(3), Is.GreaterThan(TypingRules.TrailSeconds(2)));
            Assert.That(TypingRules.TrailBaseDamage, Is.GreaterThanOrEqualTo(2f));
            StringAssert.Contains($"take {Mathf.RoundToInt(TypingRules.TrailBaseDamage)} damage", UpgradeCatalog.Get("underscore").Description);
        }

        [Test]
        public void TheCombos_DoMore_AndTheirCardsSaySo()
        {
            Assert.That(ComboEffects.EruptionDamage, Is.GreaterThanOrEqualTo(5));
            Assert.That(ComboEffects.BulletHellDamageMul, Is.GreaterThan(0.6f));
            Assert.That(ComboEffects.TeslaDamage, Is.GreaterThan(1.5f));
            Assert.That(ComboEffects.CapsBlastDamage, Is.GreaterThan(8));
            Assert.That(ComboEffects.WreckShare, Is.GreaterThan(0.3f));
            Assert.That(TypingRules.WireDamage, Is.GreaterThan(1.5f));
            StringAssert.Contains($"Every {ComboEffects.BulletHellInterval} s", UpgradeCatalog.Get("bullet_hell").Description);
            StringAssert.Contains($"ring of {ComboEffects.BulletHellShots} shots", UpgradeCatalog.Get("bullet_hell").Description);
            StringAssert.Contains($"{ComboEffects.AbsoluteZeroDamageMul}x damage", UpgradeCatalog.Get("absolute_zero").Description);
            StringAssert.Contains($"{ComboEffects.ThornBurstDamage} damage", UpgradeCatalog.Get("thorn_shell").Description);
            StringAssert.Contains($"{TypingRules.CutDamageMul}x a hit", UpgradeCatalog.Get("cut_and_paste").Description);
            StringAssert.Contains($"up to {TypingRules.ScrollWraps} times", UpgradeCatalog.Get("infinite_scroll").Description);
            StringAssert.Contains($"for {TypingRules.RedactSeconds} s", UpgradeCatalog.Get("redacted").Description);
            StringAssert.Contains($"+{Mathf.RoundToInt(ComboEffects.PinballDamagePerBounce * 100f)}% damage per bounce", UpgradeCatalog.Get("pinball_wizard").Description);
            StringAssert.Contains($"${Economy.MidasStep}", UpgradeCatalog.Get("midas_touch").Description);
            StringAssert.Contains($"${Economy.CashBombPerHit} for every number", UpgradeCatalog.Get("shift_4").Description);
            StringAssert.Contains($"stays {FireRing.Seconds} s", UpgradeCatalog.Get("heat_wave").Description);
        }

        [Test]
        public void BiggerCards_AreLikelier()
        {
            int total = UpgradeDraft.TierWeights.Sum();
            float rareOrEpic = (UpgradeDraft.TierWeights[2] + UpgradeDraft.TierWeights[3]) / (float)total;
            Assert.That(rareOrEpic, Is.GreaterThanOrEqualTo(0.5f), "a rare or epic roll is now at least even (was 42%)");
            Assert.Greater(UpgradeDraft.TierWeights[3], 14, "epics likelier (was 14 in 100)");
        }

        private static DraftContext Ctx(IEnumerable<string> owned, IReadOnlyList<string> recent) =>
            new DraftContext(owned.ToDictionary(x => x, x => 1), owned.Count(), UpgradeFor.Shooter, null, 4, recent.LastOrDefault(), recent);

        [Test]
        public void AComboPiece_BringsItsPairBack_OnTheNextTwoScreens_MostOnTheSecond()
        {
            IReadOnlyList<UpgradeDef> pool = UpgradeCatalog.All;
            // Hot Type (Burn) starts Firestorm (Burn + Explosive) and Heat Wave (Burn + Ripple).
            var owned = new[] { "bold", "hot_type" };
            List<UpgradeDraft.PendingPair> pairs = UpgradeDraft.PendingPairs(Ctx(owned, new[] { "bold", "hot_type" }), pool);
            UpgradeDraft.PendingPair fire = pairs.FirstOrDefault(p => p.Combo.Id == "firestorm");
            Assert.IsNotNull(fire, "Firestorm is pending: " + string.Join(", ", pairs.Select(p => p.Combo.Id)));
            Assert.AreEqual("hot_type", fire.Piece.Id);
            Assert.AreEqual(1, fire.PicksAgo);
            Assert.IsTrue(fire.Pair.Any(d => d.Id == "page_break"), "an Explosive card is its pair");
            Assert.AreEqual(2, UpgradeDraft.PendingPairs(Ctx(owned, new[] { "hot_type", "bold" }), pool).First(p => p.Combo.Id == "firestorm").PicksAgo);
            Assert.IsEmpty(UpgradeDraft.PendingPairs(Ctx(owned, new[] { "hot_type", "bold", "leading" }.Skip(2).ToList()), pool),
                "three screens on: no longer pending");

            int Rate(IReadOnlyList<string> recent)
            {
                int hits = 0;
                for (int seed = 0; seed < 400; seed++)
                {
                    List<UpgradeDef> offer = UpgradeDraft.Offer(pool, Ctx(owned, recent), new System.Random(seed));
                    if (offer.Any(d => d.Tags.HasFlag(UpgradeTag.Explosive) || d.Tags.HasFlag(UpgradeTag.Ripple))) hits++;
                }
                return hits;
            }
            int none = Rate(new string[0]), next = Rate(new[] { "bold", "hot_type" }), later = Rate(new[] { "hot_type", "bold" });
            Assert.Greater(next, none + 60, $"the next screen: likelier ({next} vs {none} of 400)");
            Assert.Greater(later, next, $"the screen after: likelier still ({later} vs {next})");
            Assert.That(later, Is.GreaterThan(300), "about four in five");
        }

        [Test]
        public void EverySymbol_GrowsStronger_InItsOwnWay()
        {
            // Milestone 26: per symbol (EnemiesAndSigmaTests has the table); deep endless is the strongest for all.
            foreach (SymbolKind k in System.Enum.GetValues(typeof(SymbolKind)))
            {
                Assert.AreEqual(2, SymbolRules.LateLevel(k, 27), $"{k}: endless, the strongest");
                Assert.AreEqual(0, SymbolRules.LateLevel(k, 0), $"{k}: sandboxes and the story's Σ: plain");
                Assert.AreEqual(0, SymbolRules.LateLevel(k, SigmaRules.SummonWave(SigmaScaling.Story)));
            }
            var lines = new HashSet<string>();
            foreach (SymbolKind k in System.Enum.GetValues(typeof(SymbolKind)))
            {
                Assert.AreEqual("", SymbolRules.LateBlurb(k, 0));
                string one = SymbolRules.LateBlurb(k, 1), two = SymbolRules.LateBlurb(k, 2);
                Assert.IsNotEmpty(one, k.ToString());
                Assert.IsNotEmpty(two, k.ToString());
                Assert.AreNotEqual(one, two, $"{k}: the second step brings more");
                Assert.IsTrue(UiFont.HasAll(one + two), k.ToString());
                Assert.IsTrue(lines.Add(one), $"{k}: its own upgrade");
            }
            // The lines say the numbers.
            StringAssert.Contains($"{Mathf.RoundToInt((SymbolRules.BatReachMul(1) - 1f) * 100f)}% further", SymbolRules.LateBlurb(SymbolKind.Bat, 1));
            StringAssert.Contains($"{SymbolRules.ThiefCents(1)} cents", SymbolRules.LateBlurb(SymbolKind.Thief, 1));
            Assert.AreEqual(3, SymbolRules.DasherDashes(2));
            StringAssert.Contains("three times", SymbolRules.LateBlurb(SymbolKind.Dasher, 2));
            Assert.Greater(SymbolRules.BatReachMul(2), SymbolRules.BatReachMul(1));
            Assert.Greater(SymbolRules.BatReachMul(1), 1f);
        }

        [Test]
        public void StartWave_NeverExplainsTheLateUpgrades_ItsTilesSayEmpowered()
        {
            // Milestone 26 (E4): no "wave 6+" lines; an empowered symbol is flagged for its tile's EMPOWERED border.
            for (int i = 0; i < WavePlan.Count; i++)
            {
                Wave w = WavePlan.Build(i, new System.Random(4), null);
                WavePreview p = WavePreview.Of(w, false);
                foreach (PreviewUnit u in p.Units)
                {
                    string tip = WavePreview.UnitTip(u, p.Number);
                    StringAssert.DoesNotContain("wave", tip);
                    StringAssert.DoesNotContain("+:", tip);
                    Assert.IsTrue(UiFont.HasAll(tip), tip);
                    Assert.AreEqual(p.Number >= SymbolRules.EmpoweredWave(u.Kind), WavePreview.Empowered(u, p.Number), $"wave {p.Number}: {u.Kind}");
                }
            }
        }

        [Test]
        public void FencesStretchWider_FromWave9()
        {
            Assert.Greater(BracketRules.FenceGap(2, 100f, SymbolRules.FenceLateReach), BracketRules.FenceGap(2, 100f));
            Assert.AreEqual(BracketRules.FenceGap(2, 1f), BracketRules.FenceGap(2, 1f, 1f));
        }
    }
}
