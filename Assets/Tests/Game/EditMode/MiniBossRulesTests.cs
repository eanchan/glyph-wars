using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 21: the mini-Σ THE SUBTOTAL (docs/BOSS_SIGMA.md, "THE SUBTOTAL"): its profile next to Σ's, where it comes
    /// (wave 5; endless 5, 15, 25 …), what it pays, its hits' names.
    /// </summary>
    public class MiniBossRulesTests
    {
        private static SigmaProfile Mini => SigmaProfile.Subtotal;
        private static SigmaProfile Sum => SigmaProfile.Sum;

        [Test]
        public void TheSubtotal_IsAMuchEasierSmallerSigma()
        {
            Assert.IsTrue(Mini.Mini);
            Assert.IsFalse(Sum.Mini);
            Assert.AreEqual("THE SUBTOTAL", Mini.Name);
            Assert.That(Mini.BaseHp, Is.InRange(400, 600), "M21's soak: 450 (600-900 made an 80-145 s fight for a casual wave-5 build)");
            Assert.That(Mini.BaseHp, Is.LessThanOrEqualTo(Sum.BaseHp / 3));
            Assert.AreEqual(0.55f, Mini.Scale / Sum.Scale, 1e-3f, "a small Σ: 0.55 of its size");
            Assert.That(Mini.Phases, Is.LessThanOrEqualTo(2), "two phases at most");
            Assert.AreEqual(4, Sum.Phases);
            for (int p = 1; p <= Mini.Phases; p++)
                Assert.Less(Mini.ChaseSpeed(p), Sum.ChaseSpeed(1) + 1e-3f, "slower");
            Assert.Less(Mini.DamageMul, 1f, "its hits are lighter");
            Assert.Less(Mini.StarArms, Sum.StarArms);
            Assert.Greater(Mini.StarInterval, Sum.StarInterval);
            Assert.Less(Mini.StarShotSpeed, Sum.StarShotSpeed);
            // One signature: a short BIG SWING.
            Assert.AreEqual(1, Mini.FixedPower, "it only ever plucks the 1: BIG SWING");
            Assert.Less(Mini.SwingReach, Sum.SwingReach);
            Assert.Less(Mini.SwingArc, Sum.SwingArc);
            Assert.Less(Mini.SwingDamage, Sum.SwingDamage);
            Assert.That(Mini.SwingWindup, Is.GreaterThanOrEqualTo(1.2f), "a telegraph you can read");
            Assert.IsTrue(Mini.ShortShell, "shelled only while it winds up");
            Assert.IsFalse(Sum.ShortShell);
            Assert.Greater(Mini.EnragedFrom, Mini.Phases, "never enraged (no Swift)");
            Assert.Less(Mini.IntroSeconds, Sum.IntroSeconds);
            Assert.Less(Mini.RoarRadius, Sum.RoarRadius);
        }

        [Test]
        public void TheSubtotal_TwoPhases_AddThenSwing_AndAHitNeverSkipsThem()
        {
            int max = Mini.MaxHp(SigmaScaling.Story);
            Assert.AreEqual(450, max);
            Assert.AreEqual(1, Mini.PhaseFor(max, max));
            Assert.AreEqual(1, Mini.PhaseFor(max / 2 + 1, max));
            Assert.AreEqual(2, Mini.PhaseFor(max / 2, max));
            Assert.AreEqual(2, Mini.PhaseFor(1, max));
            Assert.AreEqual(225, Mini.HitFloor(1, max), "phase 1 stops at half");
            Assert.AreEqual(0, Mini.HitFloor(2, max));
            CollectionAssert.AreEqual(new[] { SigmaAct.Summon, SigmaAct.Volley, SigmaAct.Signature, SigmaAct.Volley }, Mini.Loop(1).ToArray(), "a cut-down ADD");
            Assert.AreEqual(SigmaAct.Signature, Mini.Loop(2)[0], "phase 2 opens with its swing");
            CollectionAssert.DoesNotContain(Mini.Loop(2).ToArray(), SigmaAct.Summon, "it only sums in ADD (M21's soak)");
            foreach (SigmaAct a in Mini.Loop(1).Concat(Mini.Loop(2)))
                Assert.IsTrue(a == SigmaAct.Summon || a == SigmaAct.Volley || a == SigmaAct.Signature, $"{a}: none of Σ's bigger moves");
        }

        [Test]
        public void TheSumsProfile_IsSigmaRulesExactly()
        {
            int max = SigmaRules.MaxHp(SigmaScaling.Story);
            Assert.AreEqual(max, Sum.MaxHp(SigmaScaling.Story));
            for (int hp = 0; hp <= max; hp += 7)
                Assert.AreEqual(SigmaRules.PhaseFor(hp, max), Sum.PhaseFor(hp, max), $"phase at {hp}");
            for (int p = 1; p <= 4; p++)
            {
                Assert.AreEqual(SigmaRules.HitFloor(p, max), Sum.HitFloor(p, max));
                Assert.AreEqual(SigmaRules.PhaseTop(p), Sum.PhaseTop(p), 1e-6f);
                CollectionAssert.AreEqual(SigmaRules.Loop(p).ToArray(), Sum.Loop(p).ToArray());
            }
            Assert.AreEqual(SigmaRules.Reward(0), Sum.Reward(0));
            Assert.AreEqual(SigmaRules.Reward(2), Sum.Reward(2));
            Assert.AreEqual(PlayerHp.SigmaBigSwing, Sum.SwingDamage);
            Assert.AreEqual(SigmaRules.BigSwingReach, Sum.SwingReach);
            Assert.AreEqual(1f, Sum.DamageMul);
            Assert.AreEqual(0, Sum.FixedPower);
        }

        [Test]
        public void TheSubtotalsSummons_AddUpToFive_TwoAtATime()
        {
            var rng = new Random(5);
            CollectionAssert.AreEqual(new[] { 2, 3 }, Mini.Summons(rng, 2, 0), "2 + 3 = 5 first");
            Assert.AreEqual("2 + 3 = 5", SigmaRules.SumText(Mini.Summons(rng, 2, 0)));
            for (int i = 1; i < 60; i++)
            {
                int[] parts = Mini.Summons(rng, 2, i);
                Assert.AreEqual(5, parts.Sum(), "a subtotal of 5");
                Assert.AreEqual(2, parts.Length);
            }
            Assert.IsEmpty(Mini.Summons(rng, 1, 3), "no room for two: none");
            Assert.AreEqual(2, Mini.MaxSummonsAlive(true));
            Assert.AreEqual(2, Mini.MaxSummonsAlive(false));
            Assert.AreEqual(1, Mini.ThrowCount(2, true), "one digit thrown after its swing");
            CollectionAssert.AreEqual(new[] { 3, 7 }, Sum.Summons(new Random(1), 4, 0), "Σ still opens with 3 + 7 = 10");
        }

        [Test]
        public void TheSubtotal_ComesOnWave5_AndInEndlessOn15_25_BetweenSigmasReturns()
        {
            for (int w = 1; w <= 10; w++)
                Assert.AreEqual(w == 5, SigmaProfile.IsMiniWave(w, false), $"story wave {w}");
            int[] endless = Enumerable.Range(1, 60).Where(w => SigmaProfile.IsMiniWave(w, true)).ToArray();
            CollectionAssert.AreEqual(new[] { 5, 15, 25, 35, 45, 55 }, endless);
            foreach (int w in endless) Assert.IsFalse(EndlessRules.IsBossWave(w), $"{w} isn't a Σ wave");
            Assert.AreEqual(0, SigmaProfile.MiniLevel(5));
            Assert.AreEqual(1, SigmaProfile.MiniLevel(15));
            Assert.AreEqual(2, SigmaProfile.MiniLevel(25));
            // Scaled to the wave: Σ's ladder.
            int hp5 = Mini.MaxHp(SigmaProfile.MiniScaling(5)), hp15 = Mini.MaxHp(SigmaProfile.MiniScaling(15)), hp25 = Mini.MaxHp(SigmaProfile.MiniScaling(25));
            Assert.AreEqual(450, hp5);
            Assert.Greater(hp15, hp5);
            Assert.Greater(hp25, hp15);
            Assert.AreEqual(SigmaRules.ForLevel(1).HpMul, SigmaProfile.MiniScaling(15).HpMul, 1e-5f);
            Assert.Greater(SigmaProfile.MiniScaling(25).Power, SigmaProfile.MiniScaling(15).Power);
        }

        [Test]
        public void TheModes_ScaleTheSubtotal_AsTheyScaleSigma_AtItsOwnWave()
        {
            // Milestone 24: one regular mode and HARD. The subtotal comes on wave 5: it takes wave 5's share of the mode's
            // climb (the regular mode's sits a touch under x1 there), where Σ takes the mode's top.
            SigmaScaling story = SigmaProfile.MiniScaling(5);
            SigmaScaling regular = DifficultyRules.Apply(story, Difficulty.Regular, 5), hard = DifficultyRules.Apply(story, Difficulty.Hard, 5);
            Assert.LessOrEqual(Mini.MaxHp(regular), Mini.MaxHp(story), "the regular mode's subtotal: where the old NORMAL's was, or a little gentler");
            Assert.GreaterOrEqual(Mini.MaxHp(regular), Mini.MaxHp(story) * 0.88f, "milestone 27: the regular mode eases in");
            Assert.Greater(Mini.MaxHp(hard), Mini.MaxHp(story));
            Assert.AreEqual(DifficultyRules.SigmaHpMul(Difficulty.Hard, 5), hard.HpMul / story.HpMul, 1e-4f, "the same multiplier as Σ's");
            Assert.AreEqual(story.HpMul, DifficultyRules.Apply(story, Difficulty.Flat, 5).HpMul, "FLAT leaves it alone");
        }

        [Test]
        public void TheSubtotal_PaysMoreThanItsWave_LessThanSigma()
        {
            Assert.AreEqual(60, Mini.Reward(0));
            Assert.AreEqual(90, Mini.Reward(1));
            Assert.Less(Mini.Reward(0), Sum.Reward(0));
            for (int d = 0; d <= 9; d++)
                Assert.Greater(Mini.Reward(0), Economy.DigitValue(d) * 4, $"a bigger payout than a {d}");
            Assert.AreEqual(500, ScoreRules.MiniBossKillPoints(0));
            Assert.Less(ScoreRules.MiniBossKillPoints(0), ScoreRules.BossKillPoints(0));
            var score = new RunScore();
            score.AddMiniBoss(0);
            Assert.AreEqual(0, score.BossKills, "not one of the run's Σs");
            Assert.AreEqual(500, score.Total(0));
        }

        [Test]
        public void TheSubtotalsHits_HaveTheirOwnNames()
        {
            Assert.AreEqual(DamageSource.Subtotal, DamageSource.Sigma.AsSubtotal());
            Assert.AreEqual(DamageSource.SubtotalSummon, DamageSource.Summon.AsSubtotal());
            Assert.AreEqual(DamageSource.OfSubtotalPower(1), DamageSource.OfSigmaPower(1).AsSubtotal());
            Assert.AreEqual(DamageSource.OfDigit(3), DamageSource.OfDigit(3).AsSubtotal(), "anything else stays");
            Assert.AreEqual("σ SUBTOTAL SUMMONS", DamageSource.SubtotalSummon.FullLabel);
            Assert.AreEqual("σ SUBTOTAL BIG !", DamageSource.OfSubtotalPower(1).FullLabel);
            Assert.AreEqual("σ SUBTOTAL TOUCH & SHOTS", DamageSource.Subtotal.FullLabel);
            Assert.AreEqual("SUBTOTAL BIG !", DamageSource.OfSubtotalPower(1).Label);
            Assert.AreEqual("Σ BIG !", DamageSource.OfSigmaPower(1).FullLabel, "Σ's as before");
            foreach (DamageSource s in new[] { DamageSource.Subtotal, DamageSource.SubtotalSummon, DamageSource.OfSubtotalPower(1) })
            {
                Assert.IsTrue(s.IsSubtotalSide);
                Assert.IsFalse(s.IsSigmaSide, "not Σ's line");
                Assert.IsTrue(UiFont.HasAll(s.SigmaName), s.SigmaName);
                Assert.IsTrue(s.Label.All(c => c < 128), s.Label);
                DamageSource back = DamageSource.FromSlot(s.Slot);
                Assert.AreEqual(s.Kind, back.Kind);
                Assert.AreEqual(s.Digit, back.Digit);
            }
        }

        [Test]
        public void StartWave5_HintsAtTheMiniBoss()
        {
            Wave w = WavePlan.Build(4, new Random(3), new Random(4));
            WavePreview plain = WavePreview.Of(w, false);
            Assert.IsFalse(plain.MiniBoss);
            StringAssert.DoesNotContain("MINI BOSS", plain.Subtitle);
            WavePreview p = WavePreview.Of(w, false).WithMiniBoss(0, Mini.Reward(0));
            Assert.IsTrue(p.MiniBoss);
            // Milestone 24: it says only that a mini boss is coming: no name, nothing on what it does.
            StringAssert.Contains("+  MINI BOSS", p.Subtitle);
            Assert.AreEqual("+ MINI BOSS", p.MiniBossLabel);
            foreach (string text in new[] { p.Subtitle, p.MiniBossLabel, WavePreview.Of(w, true).WithMiniBoss(1, Mini.Reward(1)).Subtitle })
            {
                StringAssert.DoesNotContain("SUBTOTAL", text);
                StringAssert.DoesNotContain("phase", text.ToLowerInvariant());
                Assert.IsTrue(UiFont.HasAll(text), text);
            }
        }
    }
}
