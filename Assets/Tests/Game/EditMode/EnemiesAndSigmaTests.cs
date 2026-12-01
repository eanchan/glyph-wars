using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 26 (the designer's group E): each symbol empowered 2 waves after it first comes, the hidden ease at low health, the
    /// &amp;'s little shot, the * never more than its six, Σ's ring 0-9, its cents bigger.
    /// </summary>
    public class EnemiesAndSigmaTests
    {
        [Test]
        public void EachDigit_FirstComes_OnTheWaveItsRangeReaches()
        {
            int[] first = { 9, 1, 1, 2, 3, 4, 5, 6, 7, 8 }; // digit 0 … 9
            for (int d = 0; d <= 9; d++) Assert.AreEqual(first[d], WavePlan.FirstWaveOf(d), $"digit {d}");
            // And it really is in that wave's numbers' range, and in none before (the story's waves are the endless's 1-9).
            for (int d = 0; d <= 9; d++)
            {
                bool seenBefore = false;
                for (int w = 0; w < WavePlan.FirstWaveOf(d) - 1; w++)
                    for (int seed = 0; seed < 20; seed++)
                        if (WavePlan.Build(w, new System.Random(seed), null).Digits.Contains(d)) seenBefore = true;
                Assert.IsFalse(seenBefore, $"digit {d} never comes before wave {WavePlan.FirstWaveOf(d)}");
                bool seen = false;
                for (int seed = 0; seed < 40 && !seen; seed++)
                    seen = WavePlan.Build(WavePlan.FirstWaveOf(d) - 1, new System.Random(seed), null).Digits.Contains(d);
                Assert.IsTrue(seen, $"digit {d} comes on wave {WavePlan.FirstWaveOf(d)}");
            }
        }

        [Test]
        public void EachSymbol_IsEmpowered_TwoWavesAfterItFirstComes_AndAgainAfterFive()
        {
            // symbol: first wave, empowered, empowered again
            var table = new Dictionary<SymbolKind, (int first, int one, int two)>
            {
                { SymbolKind.Bat, (1, 3, 6) },
                { SymbolKind.Vortex, (1, 3, 6) },
                { SymbolKind.Summoner, (2, 4, 7) },
                { SymbolKind.Thief, (3, 5, 8) },
                { SymbolKind.Orbit, (4, 6, 9) },
                { SymbolKind.Dasher, (5, 7, 10) },
                { SymbolKind.Splitter, (6, 8, 11) },
                { SymbolKind.Star, (7, 9, 12) },
                { SymbolKind.Fence, (8, 10, 13) },
                { SymbolKind.Charger, (9, 11, 14) },
            };
            foreach (var row in table)
            {
                SymbolKind k = row.Key;
                Assert.AreEqual(row.Value.first, SymbolRules.FirstWave(k), $"{k} first");
                Assert.AreEqual(row.Value.one, SymbolRules.EmpoweredWave(k), $"{k} empowered");
                Assert.AreEqual(row.Value.two, SymbolRules.EmpoweredAgainWave(k), $"{k} again");
                for (int w = 0; w <= 30; w++)
                {
                    int want = w <= 0 ? 0 : w >= row.Value.two ? 2 : w >= row.Value.one ? 1 : 0;
                    Assert.AreEqual(want, SymbolRules.LateLevel(k, w), $"{k} on wave {w}");
                    Assert.AreEqual(want > 0, SymbolRules.Empowered(k, w));
                }
                Assert.AreEqual(k, SymbolRules.KindForDigit(SymbolRules.DigitForKind(k)));
            }
            // Not everything at once any more: on wave 6 some are empowered, some not.
            Assert.IsTrue(SymbolRules.Empowered(SymbolKind.Bat, 6) && !SymbolRules.Empowered(SymbolKind.Dasher, 6));
        }

        [Test]
        public void NoWave6Text_Anywhere_TheWordIsEmpowered()
        {
            Assert.AreEqual("EMPOWERED", SymbolRules.EmpoweredWord);
            Assert.IsTrue(UiFont.HasAll(SymbolRules.EmpoweredWord));
            for (int i = 0; i < WavePlan.Count; i++)
            {
                WavePreview p = WavePreview.Of(WavePlan.Build(i, new System.Random(7), null), false);
                foreach (PreviewUnit u in p.Units)
                {
                    StringAssert.DoesNotContain("wave 6", WavePreview.UnitTip(u, p.Number));
                    StringAssert.DoesNotContain("wave 9", WavePreview.UnitTip(u, p.Number));
                }
            }
        }

        [Test]
        public void LowHealthEase_ScalesInFromHalf_IsFullFromAFifth()
        {
            foreach (float f in new[] { 1f, 0.8f, 0.5f })
            {
                Assert.AreEqual(0f, LowHealthEase.Amount(f), 1e-5f, $"{f}: none");
                Assert.AreEqual(1f, LowHealthEase.FireRateMul(f), 1e-5f);
                Assert.AreEqual(1f, LowHealthEase.DamageMul(f), 1e-5f);
                Assert.AreEqual(1f, LowHealthEase.MoveMul(f), 1e-5f);
            }
            foreach (float f in new[] { 0.2f, 0.1f, 0f })
            {
                Assert.AreEqual(1f, LowHealthEase.Amount(f), 1e-5f, $"{f}: full");
                Assert.AreEqual(0.8f, LowHealthEase.FireRateMul(f), 1e-5f, "20% less often");
                Assert.AreEqual(0.8f, LowHealthEase.DamageMul(f), 1e-5f, "20% lighter hits");
                Assert.AreEqual(0.9f, LowHealthEase.MoveMul(f), 1e-5f, "10% slower");
            }
            // Linear between: 35% is halfway.
            Assert.AreEqual(0.5f, LowHealthEase.Amount(0.35f), 1e-4f);
            Assert.AreEqual(0.9f, LowHealthEase.FireRateMul(0.35f), 1e-4f);
            Assert.AreEqual(0.95f, LowHealthEase.MoveMul(0.35f), 1e-4f);
            // Smooth: never a step.
            float last = LowHealthEase.DamageMul(1f);
            for (float f = 1f; f >= 0f; f -= 0.01f)
            {
                float m = LowHealthEase.DamageMul(f);
                Assert.That(last - m, Is.LessThanOrEqualTo(0.2f / 30f * 1.01f + 1e-5f), $"no jump at {f}");
                Assert.That(m, Is.LessThanOrEqualTo(last + 1e-6f), "never more as you lose HP");
                last = m;
            }
            Assert.AreEqual(0f, LowHealthEase.Amount(float.NaN));
        }

        [Test]
        public void TheAmpersand_FiresALittle_EveryCoupleOfSeconds_TheWholeAndItsHalves()
        {
            // 2026-11-30 (playtest: the 7s "should do a bit more ... the weakest right now"): 3-4 s → 1.8-2.6 s, its halves fire too.
            Assert.AreEqual(1.8f, SymbolRules.SplitterShotDelay(0f), 1e-5f);
            Assert.AreEqual(2.6f, SymbolRules.SplitterShotDelay(1f), 1e-5f);
            for (float r = 0f; r < 1f; r += 0.05f)
                Assert.That(SymbolRules.SplitterShotDelay(r), Is.InRange(1.8f, 2.6f));
            Assert.IsTrue(SymbolRules.SplitterFires(0), "the whole &");
            Assert.IsTrue(SymbolRules.SplitterFires(1), "and its halves");
            Assert.IsFalse(SymbolRules.SplitterFires(2), "nor its quarters");
            Assert.Less(SymbolRules.SplitterShotSpeed, 7f, "slower than a plain enemy shot");
            Assert.Less(SymbolRules.SplitterShotScale, 1f, "and smaller");
            Assert.That(PlayerHp.SplitterShot, Is.LessThanOrEqualTo(PlayerHp.Pellet), "a little bullet");
        }

        [Test]
        public void TheStar_FiresSixAtEveryWave_EmpoweredItsShotsFlyFurther()
        {
            Assert.AreEqual(6, SymbolRules.StarShots);
            for (int w = 0; w <= 30; w++)
            {
                int level = SymbolRules.LateLevel(SymbolKind.Star, w);
                Assert.That(level, Is.InRange(0, 2));
                Assert.AreEqual(6, SymbolRules.StarShots, $"wave {w}: six");
            }
            Assert.Greater(SymbolRules.StarLateShot, 1f, "empowered: faster, further shots");
            StringAssert.DoesNotContain("between", SymbolRules.LateBlurb(SymbolKind.Star, 1));
            StringAssert.DoesNotContain("between", SymbolRules.LateBlurb(SymbolKind.Star, 2));
        }

        [Test]
        public void SigmasRing_Shows0To9_ClockwiseFromTheTop_EvenlySpaced_ItsMechanicsKeep1To9()
        {
            Assert.AreEqual(10, SigmaRules.HaloDigits);
            for (int s = 0; s < 10; s++) Assert.AreEqual(s, SigmaRules.HaloDigit(s));
            Assert.AreEqual(90f, SigmaRules.HaloAngle(0), 1e-4f, "0 at the top");
            Assert.AreEqual(54f, SigmaRules.HaloAngle(1), 1e-4f, "1 next, clockwise");
            for (int s = 0; s < 9; s++)
                Assert.AreEqual(36f, SigmaRules.HaloAngle(s) - SigmaRules.HaloAngle(s + 1), 1e-4f, "evenly spaced");
            Assert.AreEqual(9, SigmaRules.RingDigits, "what it plucks and throws: still 1-9");
            Assert.Greater(SigmaRules.BigCoinScale, 1f, "its cents bigger than a $'s");
        }
    }
}
