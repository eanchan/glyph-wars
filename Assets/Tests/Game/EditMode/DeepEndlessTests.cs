using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 10: deep endless. From wave 14 (milestone 11: was 19) a few numbers a wave are HEAVY (their shots can't be cancelled); everything
    /// before stays exactly as it was, and the Heavy picks never move another affix.
    /// </summary>
    public class DeepEndlessTests
    {
        private static readonly int[] Seeds = Enumerable.Range(0, 40).ToArray();

        [TearDown]
        public void Restore() => AffixRules.DeepEnabled = true;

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

        private static int HeavyIn(Wave w) => (w.Affixes ?? new EnemyAffix[0]).Count(a => (a & EnemyAffix.Heavy) != 0);

        [Test]
        public void HeavyNumbers_StartAtWave14_GrowEveryOtherWave_Capped()
        {
            Assert.AreEqual(14, AffixRules.HeavyFromWave);
            Assert.AreEqual(0, AffixRules.HeavyNumbers(13, 18));
            Assert.AreEqual(3, AffixRules.HeavyNumbers(14, 18));
            Assert.AreEqual(3, AffixRules.HeavyNumbers(15, 18));
            Assert.AreEqual(4, AffixRules.HeavyNumbers(16, 18));
            Assert.AreEqual(6, AffixRules.HeavyNumbers(20, 18));
            Assert.AreEqual(AffixRules.MaxHeavy, AffixRules.HeavyNumbers(40, 18), "capped");
            Assert.AreEqual(2, AffixRules.HeavyNumbers(40, 4), "at most half of a small wave");
            Assert.AreEqual(1, AffixRules.HeavyNumbers(14, 1));
            AffixRules.DeepEnabled = false;
            Assert.AreEqual(0, AffixRules.HeavyNumbers(30, 18), "the bench switch turns them off");
        }

        [Test]
        public void Heavy_NeverBeforeWave14_ThenEveryPlainWaveHasThem()
        {
            foreach (int seed in Seeds)
            foreach (Wave w in Run(seed, 30))
            {
                int heavy = HeavyIn(w);
                if (w.Number < AffixRules.HeavyFromWave)
                    Assert.AreEqual(0, heavy, $"seed {seed} wave {w.Number}: no Heavy before wave 14");
                else if (w.Theme == WaveTheme.Swarm)
                {
                    // A swarm stays one affix a number: only its plain 1s go Heavy.
                    Assert.LessOrEqual(heavy, AffixRules.HeavyNumbers(w.Number, w.Digits.Count));
                    Assert.IsTrue(w.Affixes.All(a => AffixRules.Count(a) <= EndlessRules.SwarmAffixes), $"seed {seed} wave {w.Number}");
                }
                else
                    Assert.AreEqual(AffixRules.HeavyNumbers(w.Number, w.Digits.Count), heavy, $"seed {seed} wave {w.Number}");
            }
        }

        [Test]
        public void Heavy_LeavesEveryOtherAffixAndDigitAlone_SoTheWavesBeforeAreUnchanged()
        {
            foreach (int seed in Seeds)
            {
                List<Wave> with = Run(seed, 30);
                AffixRules.DeepEnabled = false;
                List<Wave> without = Run(seed, 30);
                AffixRules.DeepEnabled = true;
                Assert.AreEqual(without.Count, with.Count);
                for (int i = 0; i < with.Count; i++)
                {
                    Wave a = with[i], b = without[i];
                    CollectionAssert.AreEqual(b.Digits, a.Digits, $"seed {seed} wave {a.Number}: digits");
                    Assert.AreEqual(b.Theme, a.Theme);
                    EnemyAffix[] stripped = a.Affixes.Select(x => x & ~EnemyAffix.Heavy).ToArray();
                    CollectionAssert.AreEqual(b.Affixes, stripped, $"seed {seed} wave {a.Number}: the other affixes");
                    if (a.Number < AffixRules.HeavyFromWave) CollectionAssert.AreEqual(b.Affixes, a.Affixes, "untouched before 14");
                }
            }
        }

        [Test]
        public void AddHeavy_PrefersPlainNumbers_ThenTheLeastAffixed_AndIsSeeded()
        {
            var wave = new[] { EnemyAffix.Frost | EnemyAffix.Swift, EnemyAffix.None, EnemyAffix.Armored, EnemyAffix.None, EnemyAffix.Brood };
            var copy = (EnemyAffix[])wave.Clone();
            Assert.AreEqual(3, AffixRules.AddHeavy(wave, 14, new Random(5)), "3, at most half of 5 rounded up");
            Assert.AreEqual(EnemyAffix.Heavy, wave[1]);
            Assert.AreEqual(EnemyAffix.Heavy, wave[3]);
            Assert.AreEqual(1, new[] { wave[2], wave[4] }.Count(a => (a & EnemyAffix.Heavy) != 0), "then a single-affix one");
            Assert.AreEqual(EnemyAffix.Frost | EnemyAffix.Swift, wave[0], "the two-affix one untouched");
            AffixRules.AddHeavy(copy, 14, new Random(5));
            CollectionAssert.AreEqual(wave, copy, "same seed, same picks");

            var full = new[] { EnemyAffix.Frost, EnemyAffix.Armored | EnemyAffix.Swift, EnemyAffix.Brood, EnemyAffix.Volatile | EnemyAffix.Frost };
            Assert.AreEqual(2, AffixRules.AddHeavy(full, 14, new Random(1)), "half of 4");
            Assert.AreEqual(2, full.Count(a => a == (EnemyAffix.Frost | EnemyAffix.Heavy) || a == (EnemyAffix.Brood | EnemyAffix.Heavy)),
                "no plain numbers: the single-affix ones take it");
            Assert.AreEqual(0, AffixRules.AddHeavy(new EnemyAffix[6], 13, new Random(1)), "nothing before wave 14");
        }

        [Test]
        public void Heavy_IsADisplayAffix_NotARollableOne()
        {
            CollectionAssert.DoesNotContain(AffixRules.All, EnemyAffix.Heavy, "never in the random roll");
            CollectionAssert.AreEqual(AffixRules.All.Concat(AffixRules.Deep), AffixRules.Every);
            Assert.AreEqual(AffixRules.Every.Length - 1, AffixRules.IndexOf(EnemyAffix.Heavy));
            Assert.AreEqual(0, (int)(AffixRules.Pool(0, 9) & EnemyAffix.Heavy), "not in the endless pool either");
            Assert.AreEqual("HEAVY", AffixRules.Name(EnemyAffix.Heavy));
            Assert.That(AffixRules.Blurb(EnemyAffix.Heavy), Does.Contain("can't stop"));
            CollectionAssert.AreEqual(new[] { EnemyAffix.Frost, EnemyAffix.Heavy }, AffixRules.Each(EnemyAffix.Heavy | EnemyAffix.Frost).ToArray());
            Assert.AreEqual(EnemyAffix.Frost, AffixRules.Primary(EnemyAffix.Heavy | EnemyAffix.Frost), "the rollable one tints the glyph");
            Assert.AreEqual(EnemyAffix.Heavy, AffixRules.Primary(EnemyAffix.Heavy));
            Assert.AreEqual(AffixRules.Reward(10, EnemyAffix.Frost), AffixRules.Reward(10, EnemyAffix.Heavy), "pays like any affix");
        }

        [Test]
        public void Sigma_ReturnsMixInHeavyShots_TheStorysNever()
        {
            // Milestone 11: the story's Σ is wave 10 (level 0), its first return wave 20 (level 1): heavy from that return.
            for (int i = 0; i < 40; i++)
                Assert.IsFalse(SigmaRules.IsHeavyShot(0, i, SigmaRules.HeavyStarEvery), "story");
            int heavy = Enumerable.Range(0, 40).Count(i => SigmaRules.IsHeavyShot(1, i, SigmaRules.HeavyRingEvery));
            Assert.AreEqual(10, heavy, "one ring shot in four from its first return (wave 20)");
            Assert.AreEqual(4, SigmaRules.ShotPhase(4), "phase 4 (its copies) has its own colour");
            Assert.AreEqual(3, SigmaRules.ShotPhase(3));
            Assert.AreNotEqual(Palette.ForSigmaShot(1), Palette.ForSigmaShot(3), "phase colours differ");
            Assert.AreNotEqual(Palette.EnemyShot, Palette.ForSigmaShot(1), "not the numbers' orange");
        }

        [Test]
        public void Heavy_IsHeavyweight_ToughAndHardToShove_FiresFansLedAhead()
        {
            Assert.AreEqual(AffixRules.HeavyHpMul, AffixRules.HpMul(EnemyAffix.Heavy), 1e-5f);
            Assert.AreEqual(AffixRules.HeavyHpMul * AffixRules.ArmoredHpMul, AffixRules.HpMul(EnemyAffix.Heavy | EnemyAffix.Armored), 1e-5f);
            Assert.AreEqual(AffixRules.HeavyShoveMul, AffixRules.ShoveMul(EnemyAffix.Heavy | EnemyAffix.Frost), 1e-5f);
            Assert.AreEqual(1f, AffixRules.ShoveMul(EnemyAffix.Frost));
            Assert.AreEqual(3, AffixRules.HeavyVolley(14));
            Assert.AreEqual(4, AffixRules.HeavyVolley(20));
            Assert.AreEqual(5, AffixRules.HeavyVolley(28));
            Assert.AreEqual(0f, AffixRules.HeavySpread(1));
            Assert.Greater(AffixRules.HeavySpread(4), AffixRules.HeavySpread(3));
            Assert.Less(AffixRules.HeavyFirstVolley, AffixRules.HeavyInterval, "they open fire soon after landing");
        }

        [Test]
        public void HeavyShot_IsNeverAFragment()
        {
            ShotStats s = ShotStats.Of(2, 6f, 1f, 3f, 1, 0f, 1f, false);
            s.Heavy = true;
            Assert.IsFalse(s.Fragment().Heavy);
            Assert.IsFalse(ShotStats.Of(1, 1f, 1f, 1f, 1, 0f, 1f, true).Heavy, "plain shots aren't heavy, even clearing ones");
        }
    }
}
