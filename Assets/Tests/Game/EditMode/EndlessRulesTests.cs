using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>Milestone 8: endless waves (sizes, scaling, Σ every 10th, themes, determinism) and the draft's spare cards.</summary>
    public class EndlessRulesTests
    {
        private static readonly int[] Seeds = Enumerable.Range(0, 60).ToArray();

        private static List<Wave> Run(int seed, int waves)
        {
            var rng = new Random(seed);
            var affixRng = new Random(seed ^ 0x6A09E667);
            int themeSeed = (seed ^ 0x3C6EF372) & 0x7FFFFFFF;
            var list = new List<Wave>();
            for (int w = 1; w <= waves; w++)
                if (!EndlessRules.IsBossWave(w)) list.Add(EndlessRules.Build(w, rng, affixRng, themeSeed));
            return list;
        }

        private static string Key(Wave w) =>
            $"{w.Number}:{w.Theme}:{string.Join(",", w.Digits)}:{string.Join(",", w.Affixes ?? new EnemyAffix[0])}:{w.HpMultiplier:0.###}:{w.Power:0.###}";

        // ---------- Waves 1-9 are the story's ----------

        [Test]
        public void Waves1To9_AreExactlyTheStorys()
        {
            foreach (int seed in Seeds)
            {
                var a = new Random(seed);
                var aa = new Random(seed + 1);
                var b = new Random(seed);
                var bb = new Random(seed + 1);
                for (int w = 1; w <= WavePlan.Count; w++)
                    Assert.AreEqual(Key(WavePlan.Build(w - 1, a, aa)), Key(EndlessRules.Build(w, b, bb, seed)), $"seed {seed} wave {w}");
            }
        }

        // ---------- Sizes and scaling ----------

        [Test]
        public void GeneratedWaves_Grow_ButNeverPastTheCap()
        {
            Assert.AreEqual(FirstSize(), EndlessRules.BaseSize(EndlessRules.FirstGeneratedWave));
            Assert.Greater(EndlessRules.BaseSize(11), WavePlan.Size(WavePlan.Count - 1), "wave 11 is bigger than the story's wave 9");
            for (int w = 9; w < 200; w++)
                Assert.GreaterOrEqual(EndlessRules.BaseSize(w + 1), EndlessRules.BaseSize(w), $"wave {w}");
            Assert.AreEqual(EndlessRules.MaxNumbers, EndlessRules.BaseSize(60), "reaches the cap");
            foreach (int seed in Seeds.Take(20))
            foreach (Wave w in Run(seed, 120))
            {
                Assert.LessOrEqual(w.Digits.Count, EndlessRules.MaxNumbers, $"seed {seed} wave {w.Number} ({w.Theme})");
                Assert.GreaterOrEqual(w.Digits.Count, 4);
                if (w.Affixes != null) Assert.AreEqual(w.Digits.Count, w.Affixes.Count);
            }
        }

        [Test]
        public void Hp_EasesIn_ThenClimbsFast_SoWave20To25GetsReallyHard()
        {
            // Milestone 9: x1.07 for four waves, then x1.12. Milestone 11 ("scale up quickly, feel really difficult"): x1.1 for two
            // waves past the story, then x1.15 a wave.
            float last = WavePlan.HpMultiplier(WavePlan.Count - 1);
            float early = EndlessRules.HpMultiplier(11) / EndlessRules.HpMultiplier(10);
            float late = EndlessRules.HpMultiplier(20) / EndlessRules.HpMultiplier(19);
            Assert.AreEqual(EndlessRules.HpGrowthEarly, early, 1e-4f);
            Assert.AreEqual(EndlessRules.HpGrowth, late, 1e-4f);
            Assert.Greater(late, early);
            Assert.That(EndlessRules.HpMultiplier(20) / last, Is.GreaterThan(4f), "wave 20: over x4 the story's last wave");
            Assert.That(EndlessRules.HpMultiplier(25) / last, Is.GreaterThan(8f), "wave 25: over x8");
        }

        [Test]
        public void HitsOnYou_GrowThroughEndless_NotTheStory()
        {
            for (int w = 1; w <= WavePlan.StoryWaves; w++) Assert.AreEqual(1f, EndlessRules.DamageMul(w), 1e-5f, $"wave {w}");
            Assert.AreEqual(1f + EndlessRules.DamageGrowth, EndlessRules.DamageMul(11), 1e-5f);
            // Milestone 19: +7% a wave (was +5%): wave 20 x1.7, wave 25 x2.05.
            Assert.AreEqual(1.7f, EndlessRules.DamageMul(20), 1e-4f);
            Assert.AreEqual(2.05f, EndlessRules.DamageMul(25), 1e-4f);
            Assert.AreEqual(EndlessRules.MaxDamageMul, EndlessRules.DamageMul(200), 1e-4f, "capped");
        }

        private static int FirstSize() => Math.Min(EndlessRules.MaxNumbers, WavePlan.Size(WavePlan.Count - 1) + 1);

        [Test]
        public void Scaling_ClimbsEveryWave_FromWhereTheStoryEnds()
        {
            float story9Hp = WavePlan.HpMultiplier(WavePlan.Count - 1), story9Power = WavePlan.Power(WavePlan.Count - 1);
            Assert.AreEqual(story9Hp * EndlessRules.HpGrowthEarly * EndlessRules.HpGrowthEarly, EndlessRules.HpMultiplier(11), 1e-4f);
            Assert.AreEqual(story9Power * EndlessRules.PowerGrowth * EndlessRules.PowerGrowth, EndlessRules.Power(11), 1e-4f);
            for (int w = 8; w < 120; w++)
            {
                Assert.Greater(EndlessRules.HpMultiplier(w + 1), EndlessRules.HpMultiplier(w), $"HP, wave {w}");
                Assert.GreaterOrEqual(EndlessRules.Power(w + 1), EndlessRules.Power(w), $"power, wave {w}");
                Assert.LessOrEqual(EndlessRules.Power(w), EndlessRules.MaxPower);
                Assert.GreaterOrEqual(EndlessRules.AffixDepth(w + 1), EndlessRules.AffixDepth(w));
            }
            Assert.AreEqual(EndlessRules.MaxPower, EndlessRules.Power(100), 1e-4f, "power tops out");
            Assert.AreEqual(0, EndlessRules.AffixDepth(9));
            Assert.AreEqual(0, EndlessRules.AffixDepth(10));
            Assert.AreEqual(1, EndlessRules.AffixDepth(11));
            Assert.AreEqual(1, EndlessRules.AffixDepth(13));
            Assert.AreEqual(2, EndlessRules.AffixDepth(14));
            Assert.AreEqual(3, EndlessRules.AffixDepth(17));
            // The generated waves carry it.
            Wave w20 = EndlessRules.Build(21, new Random(3), null, 0);
            Assert.AreEqual(EndlessRules.HpMultiplier(21), w20.HpMultiplier, 1e-5f);
            Assert.AreEqual(EndlessRules.Power(21), w20.Power, 1e-5f);
        }

        [Test]
        public void Affixes_DeepenWithTheWaves_AndKeepTheirCaps()
        {
            float Share(int wave)
            {
                int n = 0, affixes = 0;
                foreach (int seed in Seeds)
                {
                    Wave w = EndlessRules.Build(wave, new Random(seed), new Random(seed * 7 + 1), 0);
                    int cap = AffixRules.MaxPerEnemy(wave - 1, EndlessRules.AffixDepth(wave));
                    for (int i = 0; i < w.Digits.Count; i++)
                    {
                        Assert.LessOrEqual(AffixRules.Count(w.AffixAt(i)), cap, $"wave {wave}");
                        n++;
                        affixes += AffixRules.Count(w.AffixAt(i));
                    }
                }
                return affixes / (float)n;
            }
            float w9 = Share(9), w19 = Share(19), w31 = Share(31);
            Assert.Greater(w19, w9 * 1.2f, "more affixes later");
            Assert.Greater(w31, w19);
            Assert.Greater(AffixRules.MaxPerEnemy(30, EndlessRules.AffixDepth(31)), AffixRules.MaxPerEnemy(8, EndlessRules.AffixDepth(9)), "the cap rises");
        }

        // ---------- The boss ----------

        [Test]
        public void Sigma_ReturnsEveryTenthWave_StrongerEachTime()
        {
            for (int w = 1; w <= 100; w++)
                Assert.AreEqual(w % 10 == 0, EndlessRules.IsBossWave(w), $"wave {w}");
            Assert.IsFalse(EndlessRules.IsBossWave(9), "wave 9 is a wave of numbers in endless");
            // Milestone 11: wave 10 is the story's own Σ (level 0), then the returns: 20 → level 1, 30 → 2 …
            Assert.AreEqual(0, EndlessRules.BossLevel(10));
            Assert.AreEqual(1, EndlessRules.BossLevel(20));
            Assert.AreEqual(4, EndlessRules.BossLevel(50));
            Assert.AreEqual(SigmaScaling.Story.HpMul, EndlessRules.BossScaling(10).HpMul, 1e-5f);
            Assert.AreEqual(SigmaRules.ForLevel(1).HpMul, EndlessRules.BossScaling(20).HpMul, 1e-5f);
            Assert.Greater(SigmaRules.MaxHp(EndlessRules.BossScaling(30)), SigmaRules.MaxHp(EndlessRules.BossScaling(20)));
            Assert.Greater(SigmaRules.MaxHp(EndlessRules.BossScaling(20)), SigmaRules.MaxHp(SigmaScaling.Story));
            Assert.AreEqual(10, EndlessRules.NextBossWave(3));
            Assert.AreEqual(20, EndlessRules.NextBossWave(10));
            Assert.AreEqual(20, EndlessRules.NextBossWave(11), "a run carried on from the story's Σ meets it again at 20");
        }

        // ---------- Themes ----------

        [Test]
        public void ThemedWaves_ComeEveryFewWaves_NeverOnABossOrBeforeWave12()
        {
            foreach (int seed in Seeds)
            {
                WaveTheme last = WaveTheme.None;
                var firstFour = new List<WaveTheme>();
                for (int w = 1; w <= 100; w++)
                {
                    WaveTheme t = EndlessRules.ThemeFor(w, seed);
                    if (w <= 11 || EndlessRules.IsBossWave(w)) Assert.AreEqual(WaveTheme.None, t, $"wave {w}");
                    Assert.AreEqual(EndlessRules.IsThemedWave(w), t != WaveTheme.None, $"wave {w}");
                    if (t == WaveTheme.None) continue;
                    Assert.AreNotEqual(last, t, $"seed {seed}: two {t} in a row (wave {w})");
                    last = t;
                    if (firstFour.Count < 4) firstFour.Add(t);
                }
                CollectionAssert.AreEquivalent(EndlessRules.Themes, firstFour, "all four come round");
            }
            Assert.IsTrue(EndlessRules.IsThemedWave(12));
            Assert.IsTrue(EndlessRules.IsThemedWave(15));
            Assert.IsTrue(EndlessRules.IsThemedWave(18));
            Assert.IsFalse(EndlessRules.IsThemedWave(13));
            // The seed picks where the rotation starts.
            var starts = new HashSet<WaveTheme>(Seeds.Select(s => EndlessRules.ThemeFor(12, s)));
            Assert.AreEqual(4, starts.Count);
        }

        [Test]
        public void Themes_ShapeTheirWaves()
        {
            foreach (int seed in Seeds)
            for (int w = 12; w <= 48; w++)
            {
                WaveTheme t = EndlessRules.ThemeFor(w, seed);
                if (t == WaveTheme.None || EndlessRules.IsBossWave(w)) continue;
                Wave wave = EndlessRules.Build(w, new Random(seed), new Random(seed + 99), seed);
                Assert.AreEqual(t, wave.Theme);
                int baseSize = EndlessRules.BaseSize(w);
                switch (t)
                {
                    case WaveTheme.Swarm:
                        Assert.IsTrue(wave.Digits.All(d => d == 1), "a swarm of 1s");
                        for (int i = 0; i < wave.Digits.Count; i++)
                            Assert.LessOrEqual(AffixRules.Count(wave.AffixAt(i)), EndlessRules.SwarmAffixes, "a crowd, not elites");
                        if (baseSize < EndlessRules.MaxNumbers) Assert.Greater(wave.Digits.Count, baseSize, "bigger than a plain wave");
                        break;
                    case WaveTheme.Brackets:
                        // Milestone 17: 9s and 0s (( fences and ) chargers), the 9s last as a group.
                        Assert.IsTrue(wave.Digits.All(d => d == 9 || d == 0), "nothing but brackets");
                        Assert.That(wave.Digits.Count(d => d == 0), Is.GreaterThanOrEqualTo(1), "some 0s");
                        Assert.That(wave.Digits.Count(d => d == 9), Is.GreaterThan(wave.Digits.Count(d => d == 0)), "mostly 9s");
                        Assert.AreEqual(9, wave.Digits[wave.Digits.Count - 1]);
                        break;
                    case WaveTheme.SymbolRush:
                        Assert.IsTrue(wave.Shifted, "they arrive shifted");
                        Assert.Less(wave.Digits.Count, baseSize, "fewer: symbols are tougher");
                        break;
                    case WaveTheme.Elite:
                        Assert.Less(wave.Digits.Count, baseSize);
                        // Every one affixed: two or more where the wave allows it (a themed affix wave carries one kind, one each).
                        int want = Math.Min(EndlessRules.EliteAffixes, AffixRules.MaxPerEnemy(w - 1, EndlessRules.AffixDepth(w)));
                        for (int i = 0; i < wave.Digits.Count; i++)
                            Assert.GreaterOrEqual(AffixRules.Count(wave.AffixAt(i) & ~EnemyAffix.Heavy), want, $"elite {i} of wave {w}");
                        break;
                }
                if (t != WaveTheme.SymbolRush) Assert.IsFalse(wave.Shifted);
            }
        }

        [Test]
        public void PlainWaves_MixEveryDigit_AndEndWithAGroupOf9s()
        {
            var seen = new HashSet<int>();
            foreach (int seed in Seeds)
            {
                Wave w = EndlessRules.Build(11, new Random(seed), new Random(seed), seed);
                Assert.AreEqual(WaveTheme.None, w.Theme);
                Assert.AreEqual(EndlessRules.NineGroup, w.GroupedAtEnd);
                for (int i = w.Digits.Count - EndlessRules.NineGroup; i < w.Digits.Count; i++) Assert.AreEqual(9, w.Digits[i]);
                foreach (int d in w.Digits) seen.Add(d);
            }
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 10), seen, "every digit, 0 included");
        }

        [Test]
        public void SameSeed_SameEndlessRun_DifferentSeed_Different()
        {
            foreach (int seed in Seeds.Take(15))
            {
                string a = string.Join("|", Run(seed, 45).Select(Key));
                string b = string.Join("|", Run(seed, 45).Select(Key));
                Assert.AreEqual(a, b, $"seed {seed}");
                Assert.AreNotEqual(a, string.Join("|", Run(seed + 1000, 45).Select(Key)));
            }
        }

        [Test]
        public void ThemeNames_AreInTheFont()
        {
            foreach (WaveTheme t in EndlessRules.Themes)
            foreach (string text in new[] { EndlessRules.ThemeName(t), EndlessRules.ThemeTag(t), EndlessRules.ThemeBlurb(t) })
            {
                Assert.IsNotEmpty(text, t.ToString());
                Assert.IsTrue(text.All(c => c >= 32 && c < 127), $"{t}: '{text}' is ASCII");
            }
        }

        // ---------- Spare cards: the draft never runs dry ----------

        [Test]
        public void SpareCards_AreRepeatable_Unique_AndOutOfTheNormalPool()
        {
            Assert.GreaterOrEqual(UpgradeCatalog.Fallbacks.Count, UpgradeDraft.DefaultCount, "enough to fill an offer alone");
            var names = new HashSet<string>(UpgradeCatalog.All.Select(u => u.Name));
            var ids = new HashSet<string>(UpgradeCatalog.All.Select(u => u.Id));
            foreach (UpgradeDef d in UpgradeCatalog.Fallbacks)
            {
                Assert.IsTrue(d.IsFallback);
                Assert.IsTrue(names.Add(d.Name), $"{d.Name} is unique");
                Assert.IsTrue(ids.Add(d.Id), $"{d.Id} is unique");
                Assert.GreaterOrEqual(d.MaxStacks, 100, "repeatable");
                Assert.AreEqual(UpgradeFor.Any, d.For, "every letter");
                Assert.IsFalse(UpgradeCatalog.All.Contains(d), "not in the pool");
                Assert.IsTrue(UpgradeCatalog.TryGet(d.Id, out UpgradeDef found) && found == d, "grantable by id");
                foreach (string text in new[] { d.Name, d.Description, d.Icon })
                    Assert.IsTrue(text.All(c => c >= 32 && c < 127), $"{d.Id}: ASCII");
                // Each one does something, every time.
                var stats = new PlayerStats();
                var before = new PlayerStats();
                for (int stack = 1; stack <= 3; stack++) d.Apply(stats, stack);
                Assert.IsTrue(d.CashGrant > 0 || stats.MaxHpAdd != before.MaxHpAdd || !stats.DamageMul.Equals(before.DamageMul), $"{d.Id} changes something");
            }
            Assert.AreEqual(25, UpgradeCatalog.Get("spare_change").CashGrant);
            Assert.IsFalse(UpgradeCatalog.All.Any(u => u.IsFallback));
        }

        [Test]
        public void SpareCards_NeverShowWhileThePoolCanFillAnOffer()
        {
            var ctx = new DraftContext(null, 0, UpgradeFor.Shooter);
            for (int seed = 0; seed < 400; seed++)
            {
                List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(seed), 3, null, UpgradeCatalog.Fallbacks);
                Assert.AreEqual(3, offer.Count);
                Assert.IsFalse(offer.Any(u => u.IsFallback), $"seed {seed}");
            }
        }

        [Test]
        public void ExhaustedPool_DealsThreeSpareCards()
        {
            foreach (UpgradeFor who in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                var maxed = UpgradeCatalog.All.ToDictionary(u => u.Id, u => u.MaxStacks);
                var ctx = new DraftContext(maxed, 999, who);
                Assert.AreEqual(0, UpgradeDraft.PoolLeft(UpgradeCatalog.All, ctx), "everything owned");
                Assert.IsEmpty(UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(1)), "no spares asked for: none dealt");
                for (int seed = 0; seed < 50; seed++)
                {
                    List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(seed), 3, null, UpgradeCatalog.Fallbacks);
                    Assert.AreEqual(3, offer.Count, $"{who} seed {seed}");
                    Assert.IsTrue(offer.All(u => u.IsFallback));
                    Assert.AreEqual(3, offer.Distinct().Count(), "no duplicates");
                    // A reroll of spares is still a full offer.
                    List<UpgradeDef> again = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(seed + 1), 3, offer, UpgradeCatalog.Fallbacks);
                    Assert.AreEqual(3, again.Count);
                }
            }
        }

        [Test]
        public void AlmostExhaustedPool_TopsUpWithSpares()
        {
            // Everything owned but Bold (milestone 27: an owned card never comes back): Bold + two spares.
            var stacks = UpgradeCatalog.All.ToDictionary(u => u.Id, u => 1);
            stacks.Remove("bold");
            var ctx = new DraftContext(stacks, 999, UpgradeFor.Shooter);
            List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, new Random(4), 3, null, UpgradeCatalog.Fallbacks);
            Assert.AreEqual(3, offer.Count);
            Assert.AreEqual(1, offer.Count(u => u.Id == "bold"));
            Assert.AreEqual(2, offer.Count(u => u.IsFallback));
        }

        [Test]
        public void ALongEndlessRun_AlwaysGetsThreeCards_AndRunsIntoSpares()
        {
            foreach (UpgradeFor who in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                var run = new RunUpgrades();
                var rng = new Random(77);
                int spares = 0;
                for (int pick = 0; pick < 450; pick++)
                {
                    List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, run.Context(who, null, pick + 2), rng, 3, null,
                        UpgradeCatalog.Fallbacks);
                    Assert.AreEqual(3, offer.Count, $"{who} pick {pick}");
                    Assert.AreEqual(3, offer.Distinct().Count());
                    UpgradeDef card = offer[rng.Next(offer.Count)];
                    Assert.IsTrue(run.Take(card), $"{card} can be taken");
                    if (card.IsFallback) spares++;
                }
                Assert.Greater(spares, 0, $"{who}: 450 picks spend the pool");
            }
        }
    }
}
