using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Core.Movement;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 19, part 1 (the designer's first itch.io playthrough): more numbers, weaker each, in pushes; no heal between waves;
    /// endless open and steeper; the ) zap and beams that eat shots; a smaller Σ with a bigger beam sword.
    /// </summary>
    public class PaceRulesTests
    {
        [Test]
        public void Waves_BringMoreNumbers_EachWeaker_SoAWaveHoldsAboutAsMuchHp()
        {
            int before = 0, after = 0;
            int[] oldSizes = { 4, 5, 5, 6, 6, 7, 7, 8, 8 };
            for (int i = 0; i < WavePlan.Count; i++)
            {
                before += oldSizes[i];
                after += WavePlan.Size(i);
                if (i > 0) Assert.Greater(WavePlan.Size(i), WavePlan.Size(i - 1), $"wave {i + 1} brings one more than the last");
            }
            float more = after / (float)before;
            Assert.That(more, Is.InRange(1.4f, 1.65f), "+40-60% numbers over the story");
            // Wave 1's HP in all is about what it was (4 numbers at x1 then, 6 at the crowd's share now).
            float hpNow = WavePlan.Size(0) * WavePlan.HpMultiplier(0), hpThen = 4f * 1f;
            Assert.That(hpNow / hpThen, Is.InRange(0.85f, 1.1f), "wave 1 holds about the HP it did");
            Assert.Less(WavePlan.HpMultiplier(0), 0.8f, "each number is weaker");
            Assert.Greater(WavePlan.HpMultiplier(8) / WavePlan.HpMultiplier(0), 1.56f, "and the ramp is a little steeper than +7% a wave");
        }

        [Test]
        public void SomeWavesComeInPushes_TheNinesTogetherInTheLast_AndThePartsMakeTheWhole()
        {
            var rng = new System.Random(5);
            int pushed = 0;
            for (int i = 0; i < WavePlan.Count; i++)
            {
                Wave w = WavePlan.Build(i, new System.Random(100 + i), new System.Random(200 + i));
                Assert.AreEqual(WavePlan.Pushes(i), w.Pushes);
                Assert.That(w.Pushes, Is.InRange(1, 3));
                if (w.Pushes > 1) pushed++;
                var all = new List<int>();
                int affixed = 0;
                for (int p = 0; p < w.Pushes; p++)
                {
                    Wave part = WavePlan.PushPart(w, p);
                    Assert.Greater(part.Digits.Count, 0, $"wave {i + 1} push {p + 1} brings someone");
                    Assert.AreEqual(1, part.Pushes);
                    Assert.AreEqual(w.HpMultiplier, part.HpMultiplier);
                    all.AddRange(part.Digits);
                    affixed += part.AffixedCount;
                    if (p < w.Pushes - 1) Assert.AreEqual(0, part.GroupedAtEnd, "the 9s don't come early");
                }
                CollectionAssert.AreEquivalent(w.Digits, all, $"wave {i + 1}: the pushes are the whole wave");
                Assert.AreEqual(w.AffixedCount, affixed, "affixes go with their numbers");
                if (w.GroupedAtEnd > 0)
                    Assert.AreEqual(w.GroupedAtEnd, WavePlan.PushPart(w, w.Pushes - 1).GroupedAtEnd, "the group comes together, last");
                // The first push is never the smallest.
                Assert.GreaterOrEqual(WavePlan.PushPart(w, 0).Digits.Count, WavePlan.PushPart(w, w.Pushes - 1).Digits.Count - w.GroupedAtEnd);
            }
            Assert.That(pushed, Is.InRange(4, 7), "some waves, not all");
            Assert.AreEqual(1, WavePlan.Pushes(0), "wave 1 (the lesson) comes at once");
            Assert.AreEqual(3, WavePlan.Pushes(WavePlan.Count - 1), "wave 9 in three");
            Assert.That(WavePlan.PushAfter, Is.InRange(0.15f, 0.5f));
            Assert.That(WavePlan.PushAfterSeconds, Is.InRange(8f, 20f));
            Assert.AreEqual(3, EndlessRules.Build(21, rng, null, 0).Pushes, "endless: every third wave in three");
        }

        [Test]
        public void ThePreview_KnowsAWaveComesInBursts()
        {
            Wave w = WavePlan.Build(8, new System.Random(3), null);
            WavePreview p = WavePreview.Of(w, false);
            Assert.AreEqual(3, p.Pushes);
            Assert.AreEqual(w.Digits.Count, p.PushSizes.Sum());
            // Milestone 24: the line under the title is just the count (the bursts show in play).
            Assert.AreEqual($"{w.Digits.Count} NUMBERS", p.Subtitle);
            Assert.IsTrue(UiFont.HasAll(p.Subtitle), p.Subtitle);
        }

        [Test]
        public void NoHealBetweenWaves_ButBulletproofStillHealsAfterAWave()
        {
            Assert.AreEqual(0, PlayerHp.HealBetweenWaves);
            var s = new PlayerStats();
            UpgradeCatalog.Get("bulletproof").Apply(s, 1);
            Assert.AreEqual(PlayerHp.RegenStep, s.RegenPerWave);
        }

        [Test]
        public void Endless_ClimbsFasterThanBefore()
        {
            Assert.That(EndlessRules.HpGrowth, Is.GreaterThan(1.15f), "was x1.15 a wave");
            Assert.That(EndlessRules.PowerGrowth, Is.GreaterThan(1.06f));
            Assert.That(EndlessRules.DamageGrowth, Is.GreaterThan(0.05f));
            Assert.Greater(EndlessRules.BaseSize(14), 8 + (5 * 3 + 1) / 4, "more numbers by wave 14 than before");
            Assert.AreEqual(EndlessRules.BaseSize(12) + 1, EndlessRules.BaseSize(13), "one more a wave");
        }

        [Test]
        public void TheLinkedChargersZap_HarderTheMoreItsLinkedTo()
        {
            Assert.AreEqual(PlayerHp.BracketZap + PlayerHp.BracketZapPerLink, BracketRules.ZapDamage(1));
            Assert.Greater(BracketRules.ZapDamage(2), BracketRules.ZapDamage(1));
            Assert.Greater(BracketRules.ZapDamage(3), BracketRules.ZapDamage(2));
            Assert.AreEqual(BracketRules.ZapDamage(1), BracketRules.ZapDamage(0), "a zap counts at least its one link");
            Assert.IsFalse(BracketRules.PrefersZap(0, 8f, true), "a lone ) never zaps");
            Assert.IsTrue(BracketRules.PrefersZap(1, 12f, false), "linked, out of charging range: it zaps");
            Assert.IsFalse(BracketRules.PrefersZap(1, BracketRules.ZapRange + 1f, true), "too far");
            Assert.IsFalse(BracketRules.PrefersZap(1, 5f, false), "close in, after a zap it charges");
            Assert.IsTrue(BracketRules.PrefersZap(1, 5f, true), "and after a charge it zaps");
            Assert.Greater(BracketRules.ZapRange, BracketRules.ChargeTrigger, "it zaps from further than it charges");
            Assert.IsTrue(BracketRules.ZapTouches(Vector2.zero, Vector2.right, new Vector2(9f, 0.3f), 0.3f));
            Assert.IsFalse(BracketRules.ZapTouches(Vector2.zero, Vector2.right, new Vector2(9f, 1.5f), 0.3f));
            Assert.IsFalse(BracketRules.ZapTouches(Vector2.zero, Vector2.right, new Vector2(BracketRules.ZapLength + 1f, 0f), 0.3f));
        }

        [Test]
        public void BeamsEatShotsThatCrossThem_ButNotAtTheirEnds()
        {
            Vector2 a = new Vector2(-4f, 0f), b = new Vector2(4f, 0f);
            Assert.IsTrue(Geometry2D.CrossesBeam(new Vector2(0f, -1f), new Vector2(0f, 1f), a, b, 0.3f, 0.1f, 0.75f), "straight through the middle");
            Assert.IsTrue(Geometry2D.CrossesBeam(new Vector2(1f, -0.2f), new Vector2(1f, 0.2f), a, b, 0.3f, 0.1f, 0.75f), "on it");
            Assert.IsFalse(Geometry2D.CrossesBeam(new Vector2(0f, 2f), new Vector2(0f, 1f), a, b, 0.3f, 0.1f, 0.75f), "not near it");
            Assert.IsFalse(Geometry2D.CrossesBeam(new Vector2(-4.3f, -1f), new Vector2(-4.3f, 1f), a, b, 0.3f, 0.1f, 0.75f),
                "a shot at the bracket at its end still gets there");
            Assert.IsTrue(Geometry2D.SegmentsCross(new Vector2(-1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f)));
            Assert.IsFalse(Geometry2D.SegmentsCross(new Vector2(-1f, -1f), new Vector2(-0.5f, -0.5f), new Vector2(-1f, 1f), new Vector2(1f, -1f)));
        }

        [Test]
        public void Sigma_HasLessHp_AndABiggerBeamSword()
        {
            Assert.That(SigmaRules.BaseHp, Is.InRange(2800, 3200), "was 4000");
            Assert.AreEqual(SigmaRules.BaseHp, SigmaRules.MaxHp(SigmaScaling.Story));
            Assert.That(SigmaRules.BigSwingReach, Is.GreaterThanOrEqualTo(12f), "longer (was 10)");
            Assert.That(SigmaRules.BigSwingWindup, Is.GreaterThanOrEqualTo(1.2f), "a stronger telegraph (was 0.8 s)");
            Assert.That(SigmaRules.PowerDamage(1), Is.GreaterThanOrEqualTo(34), "more damage (was 26)");
            Assert.That(SigmaRules.BigSwingWidth, Is.GreaterThan(SigmaRules.BladeWidth), "thicker than the gather's blades");
            Assert.That(SigmaRules.BladeReach, Is.GreaterThan(7.4f), "the gather's blades a little longer too");
        }

        [Test]
        public void TheBigKey_NeverLandsOnSigma_OrOnYou_EvenCorneredBesideIt()
        {
            var arena = new Rect(-24f, -14f, 48f, 28f);
            var rng = new System.Random(19);
            var cases = new List<(Vector2 you, Vector2 sigma)>
            {
                (Vector2.zero, new Vector2(2f, 0f)), (Vector2.zero, Vector2.zero), (new Vector2(-22f, -12f), new Vector2(-19f, -10f)),
                (new Vector2(22f, 12f), new Vector2(20f, 12f)), (new Vector2(-22f, 12f), new Vector2(-22f, 7f)), (new Vector2(5f, 5f), new Vector2(5f, -5f)),
                (new Vector2(0f, -13f), new Vector2(0f, -9f)),
            };
            for (int k = 0; k < 60; k++)
                cases.Add((new Vector2((float)rng.NextDouble() * 46f - 23f, (float)rng.NextDouble() * 26f - 13f),
                    new Vector2((float)rng.NextDouble() * 46f - 23f, (float)rng.NextDouble() * 26f - 13f)));
            foreach ((Vector2 you, Vector2 sigma) in cases)
                for (int i = 0; i < 5; i++)
                {
                    Vector2 key = SigmaRules.RaceSpot(arena, you, sigma, rng);
                    Assert.IsTrue(arena.Contains(key), $"inside: you {you} it {sigma} key {key}");
                    Assert.That(Vector2.Distance(key, sigma), Is.GreaterThanOrEqualTo(SigmaRules.RaceKeyFromSigma), $"clear of Σ: you {you} it {sigma} key {key}");
                    Assert.That(Vector2.Distance(key, you), Is.GreaterThanOrEqualTo(SigmaRules.RaceKeyFromPlayer), $"clear of you: you {you} it {sigma} key {key}");
                }
            Assert.That(SigmaRules.RaceKeyFromSigma, Is.GreaterThanOrEqualTo(6f), "beyond its hexagon and the key's own size");
        }

        [Test]
        public void SigmasFlashingNumbers_CircleIt()
        {
            Vector2 sigma = Vector2.zero;
            var p = new CirclePattern(() => sigma, SigmaRules.SummonCircleSpeed, 1f, SigmaRules.SummonCircleMin, SigmaRules.SummonCircleMax);
            var ctx = new MoveContext { Position = new Vector2(6f, 0f), Bounds = new Rect(-24f, -14f, 48f, 28f), DeltaTime = 0.02f };
            Vector2 pos = ctx.Position;
            float turned = 0f;
            for (int i = 0; i < 200; i++)
            {
                ctx.Position = pos;
                Vector2 v = p.Step(ctx);
                Vector2 next = pos + v * ctx.DeltaTime;
                turned += Vector2.SignedAngle(pos - sigma, next - sigma);
                pos = next;
            }
            Assert.Greater(turned, 60f, "it goes round Σ (anticlockwise)");
            Assert.AreEqual(6f, Vector2.Distance(pos, sigma), 0.5f, "at the radius it landed at");
            sigma = new Vector2(3f, 0f);
            for (int i = 0; i < 300; i++)
            {
                ctx.Position = pos;
                pos += p.Step(ctx) * ctx.DeltaTime;
            }
            Assert.AreEqual(6f, Vector2.Distance(pos, sigma), 0.7f, "and follows Σ when it moves");
        }
    }
}
