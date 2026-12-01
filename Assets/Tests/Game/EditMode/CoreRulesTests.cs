using System;
using System.Linq;
using GameOff.Game.Core;
using GameOff.Game.Core.Movement;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    public class AimMathTests
    {
        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, 0f, -90f)]
        [TestCase(-1f, 0f, 90f)]
        [TestCase(1f, 1f, -45f)]
        public void FacingAngle_PointsSpriteUpTowardTarget(float dx, float dy, float expected)
        {
            Assert.IsTrue(AimMath.TryGetFacingAngle(new Vector2(3f, -2f), new Vector2(3f + dx, -2f + dy), out float a));
            Assert.That(a, Is.EqualTo(expected).Within(1e-3f));
        }

        [Test]
        public void FacingAngle_StraightDown_IsHalfTurn()
        {
            Assert.IsTrue(AimMath.TryGetFacingAngle(Vector2.zero, Vector2.down, out float a));
            Assert.That(Mathf.Abs(a), Is.EqualTo(180f).Within(1e-3f));
        }

        [Test]
        public void FacingAngle_SamePoint_ReturnsFalse()
        {
            Assert.IsFalse(AimMath.TryGetFacingAngle(Vector2.one, Vector2.one, out _));
        }

        [Test]
        public void UpFromAngle_RoundTripsAnyDirection()
        {
            for (int deg = 0; deg < 360; deg += 15)
            {
                float r = deg * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
                AimMath.TryGetFacingAngle(Vector2.zero, dir * 4f, out float a);
                Vector2 up = AimMath.UpFromAngle(a);
                Assert.That(Vector2.Dot(up, dir), Is.GreaterThan(0.9999f), $"dir {deg}°");
            }
        }

        [Test]
        public void UpFromAngle_MatchesUnityTransformRotation()
        {
            var go = new GameObject("aim");
            try
            {
                go.transform.rotation = Quaternion.Euler(0f, 0f, 37f);
                Assert.That(Vector2.Distance(go.transform.up, AimMath.UpFromAngle(37f)), Is.LessThan(1e-4f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Rotate_QuarterTurnCounterClockwise()
        {
            Vector2 v = AimMath.Rotate(Vector2.right, 90f);
            Assert.That(Vector2.Distance(v, Vector2.up), Is.LessThan(1e-5f));
        }
    }

    public class HealthTests
    {
        [Test]
        public void Damage_ClampsAtZero_AndFiresDiedOnce()
        {
            var h = new Health(3);
            int died = 0;
            h.Died += () => died++;
            Assert.AreEqual(2, h.TakeDamage(2));
            Assert.AreEqual(1, h.TakeDamage(5));
            Assert.AreEqual(0, h.TakeDamage(1));
            Assert.IsTrue(h.IsDead);
            Assert.AreEqual(0, h.Current);
            Assert.AreEqual(1, died);
        }

        [Test]
        public void Changed_ReportsCurrentAndDelta()
        {
            var h = new Health(5);
            (int cur, int delta) last = default;
            h.Changed += (c, d) => last = (c, d);
            h.TakeDamage(2);
            Assert.AreEqual((3, -2), last);
            h.Heal(10);
            Assert.AreEqual((5, 2), last);
        }

        [Test]
        public void NonPositiveDamage_And_HealingTheDead_AreIgnored()
        {
            var h = new Health(2);
            Assert.AreEqual(0, h.TakeDamage(0));
            Assert.AreEqual(0, h.TakeDamage(-3));
            h.TakeDamage(2);
            Assert.AreEqual(0, h.Heal(1));
            Assert.IsTrue(h.IsDead);
        }

        [Test]
        public void MaxMustBePositive()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Health(0));
        }
    }

    public class DigitRulesTests
    {
        [Test]
        public void BiggerNumbers_AreTougher_AndZeroIsToughest()
        {
            Assert.AreEqual(6, DigitRules.HpForDigit(1));
            Assert.AreEqual(18, DigitRules.HpForDigit(9));
            Assert.AreEqual(20, DigitRules.HpForDigit(0));
            for (int d = 2; d <= 9; d++) Assert.Greater(DigitRules.HpForDigit(d), DigitRules.HpForDigit(d - 1));
        }

        [Test]
        public void WaveScaling_RoundsAndNeverHitsZero()
        {
            Assert.AreEqual(6, DigitRules.Scaled(4, 1.5f));
            Assert.AreEqual(1, DigitRules.Scaled(1, 0.1f));
        }

        [Test]
        public void OutOfRange_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DigitRules.HpForDigit(10));
            Assert.Throws<ArgumentOutOfRangeException>(() => DigitRules.HpForDigit(-1));
        }

        [Test]
        public void DigitColour_GetsHotterWithTheNumber_ZeroIsOrange()
        {
            Assert.AreNotEqual(Palette.ForDigit(1), Palette.ForDigit(9));
            Assert.AreEqual(Palette.EnemyZero, Palette.ForDigit(0));
            Assert.AreNotEqual(Palette.ForDigit(9), Palette.Symbol);
        }

        [Test]
        public void Settings_VolumeSteps_RoundTrip()
        {
            for (int s = 0; s <= 10; s++) Assert.AreEqual(s, GameSettings.ToSteps(GameSettings.FromSteps(s)));
            Assert.AreEqual(1f, GameSettings.FromSteps(14));
            Assert.AreEqual(0f, GameSettings.FromSteps(-3));
        }
    }

    public class WavePlanTests
    {
        private static int Rank(int d) => d == 0 ? 10 : d;

        [Test]
        public void Waves_NeverShrink_AndToughnessAndPowerClimbInSmallSteps()
        {
            var rng = new System.Random(4);
            Wave prev = default;
            for (int i = 0; i < WavePlan.Count; i++)
            {
                Wave w = WavePlan.Build(i, rng);
                Assert.AreEqual(i + 1, w.Number);
                Assert.AreEqual(WavePlan.Size(i), w.Digits.Count);
                foreach (int d in w.Digits) Assert.That(d, Is.InRange(0, 9));
                if (i > 0)
                {
                    Assert.GreaterOrEqual(w.Digits.Count, prev.Digits.Count);
                    Assert.That(w.Digits.Count - prev.Digits.Count, Is.LessThanOrEqualTo(1), "at most one extra enemy per wave");
                    Assert.Greater(w.HpMultiplier, prev.HpMultiplier);
                    Assert.Greater(w.Power, prev.Power);
                    Assert.That(w.HpMultiplier - prev.HpMultiplier, Is.LessThanOrEqualTo(0.1f));
                    Assert.That(w.Power - prev.Power, Is.LessThanOrEqualTo(0.12f));
                }
                prev = w;
            }
        }

        [Test]
        public void Numbers_SlideUpOneStepAtATime_AndTheNewOneAlwaysAppears()
        {
            for (int seed = 0; seed < 30; seed++)
            {
                foreach (int d in WavePlan.Build(0, new System.Random(seed)).Digits) Assert.That(d, Is.InRange(1, 2));
                for (int i = 0; i < WavePlan.Count; i++)
                {
                    var w = WavePlan.Build(i, new System.Random(seed));
                    for (int k = 0; k < w.Digits.Count - w.GroupedAtEnd; k++)
                        Assert.That(Rank(w.Digits[k]), Is.InRange(WavePlan.MinDigit(i), WavePlan.MaxDigit(i)));
                    CollectionAssert.Contains(w.Digits, WavePlan.NewestDigit(i), $"seed {seed} wave {i + 1} introduces its new number");
                    foreach (int g in WavePlan.GuaranteedDigits(i)) CollectionAssert.Contains(w.Digits, g, $"seed {seed} wave {i + 1} brings {g}");
                }
                // Milestone 17: wave 1 brings 1s and 2s, wave 2 1s, 2s and 3s (on the regular mode's smaller first waves too).
                foreach (Difficulty diff in new[] { Difficulty.Regular, Difficulty.Hard, Difficulty.Flat })
                {
                    CollectionAssert.IsSubsetOf(new[] { 1, 2 }, DifficultyRules.Apply(WavePlan.Build(0, new System.Random(seed)), diff, seed).Digits, diff.ToString());
                    CollectionAssert.IsSubsetOf(new[] { 1, 2, 3 }, DifficultyRules.Apply(WavePlan.Build(1, new System.Random(seed)), diff, seed).Digits, diff.ToString());
                }
            }
            for (int i = 1; i < WavePlan.Count; i++)
            {
                Assert.GreaterOrEqual(WavePlan.MinDigit(i), WavePlan.MinDigit(i - 1));
                Assert.That(WavePlan.MaxDigit(i) - WavePlan.MaxDigit(i - 1), Is.InRange(1, 2), "range climbs gently");
            }
        }

        [Test]
        public void AverageNumber_Rises_WaveByWave()
        {
            float prevAvg = 0f;
            for (int i = 0; i < WavePlan.Count; i++)
            {
                float sum = 0f; int n = 0;
                for (int seed = 0; seed < 200; seed++)
                {
                    var w = WavePlan.Build(i, new System.Random(seed));
                    for (int k = 0; k < w.Digits.Count - w.GroupedAtEnd; k++) { sum += Rank(w.Digits[k]); n++; }
                }
                float avg = sum / n;
                Assert.That(avg, Is.GreaterThan(prevAvg), $"wave {i + 1}");
                prevAvg = avg;
            }
        }

        [Test]
        public void LastTwoWaves_BringAGroupOfNines()
        {
            for (int seed = 0; seed < 30; seed++)
            for (int i = 0; i < WavePlan.Count; i++)
            {
                var w = WavePlan.Build(i, new System.Random(seed));
                if (i < WavePlan.Count - 2) { Assert.AreEqual(0, w.GroupedAtEnd); continue; }
                Assert.That(w.GroupedAtEnd, Is.GreaterThanOrEqualTo(3));
                for (int k = w.Digits.Count - w.GroupedAtEnd; k < w.Digits.Count; k++) Assert.AreEqual(9, w.Digits[k]);
            }
        }

        [Test]
        public void SameSeed_SameWave()
        {
            CollectionAssert.AreEqual(WavePlan.Build(2, new System.Random(7)).Digits, WavePlan.Build(2, new System.Random(7)).Digits);
        }
    }

    public class CooldownTests
    {
        [Test]
        public void FiresImmediately_ThenWaitsForInterval()
        {
            var c = new Cooldown(0.5f);
            Assert.IsTrue(c.TryConsume());
            Assert.IsFalse(c.TryConsume());
            c.Tick(0.3f);
            Assert.IsFalse(c.TryConsume());
            c.Tick(0.25f);
            Assert.IsTrue(c.TryConsume());
        }

        [Test]
        public void SustainedFire_RateMatchesInterval()
        {
            var c = new Cooldown(0.1f);
            int shots = 0;
            for (int i = 0; i < 600; i++) // 10 s at 60 fps
            {
                c.Tick(1f / 60f);
                if (c.TryConsume()) shots++;
            }
            // Frame quantisation can only slow it down, never speed it up.
            Assert.That(shots, Is.InRange(80, 101));
        }
    }

    public class SpawnPlannerTests
    {
        private static readonly Rect Arena = new Rect(-24f, -14f, 48f, 28f);

        [Test]
        public void Roster_HasEachDigitOncePerCopy()
        {
            var r = SpawnPlanner.BuildRoster(2);
            Assert.AreEqual(20, r.Count);
            for (int d = 0; d <= 9; d++) Assert.AreEqual(2, r.Count(x => x == d), $"digit {d}");
        }

        [Test]
        public void Points_AreInsideArena_AndOutsideSafeRadius()
        {
            var pts = SpawnPlanner.PlanPoints(20, Arena, 1.5f, Vector2.zero, 7f, 2.5f, new System.Random(7));
            Assert.AreEqual(20, pts.Count);
            foreach (var p in pts)
            {
                Assert.IsTrue(p.x >= Arena.xMin + 1.5f && p.x <= Arena.xMax - 1.5f && p.y >= Arena.yMin + 1.5f && p.y <= Arena.yMax - 1.5f, $"{p} outside");
                Assert.That(p.magnitude, Is.GreaterThanOrEqualTo(7f), $"{p} too close to player");
            }
        }

        [Test]
        public void Points_AreSpreadOut()
        {
            var pts = SpawnPlanner.PlanPoints(20, Arena, 1.5f, Vector2.zero, 7f, 2.5f, new System.Random(3));
            for (int i = 0; i < pts.Count; i++)
            for (int j = i + 1; j < pts.Count; j++)
                Assert.That(Vector2.Distance(pts[i], pts[j]), Is.GreaterThanOrEqualTo(2.5f));
        }

        [Test]
        public void SameSeed_SameLayout()
        {
            var a = SpawnPlanner.PlanPoints(10, Arena, 1f, Vector2.zero, 5f, 2f, new System.Random(42));
            var b = SpawnPlanner.PlanPoints(10, Arena, 1f, Vector2.zero, 5f, 2f, new System.Random(42));
            CollectionAssert.AreEqual(a, b);
        }

        [Test]
        public void CrowdedArena_StillReturnsEveryPoint()
        {
            var tiny = new Rect(-3f, -3f, 6f, 6f);
            var pts = SpawnPlanner.PlanPoints(40, tiny, 0.5f, new Vector2(10f, 10f), 1f, 3f, new System.Random(1));
            Assert.AreEqual(40, pts.Count);
        }
    }

    public class WanderPatternTests
    {
        private static readonly Rect Arena = new Rect(-24f, -14f, 48f, 28f);

        [Test]
        public void Wanderer_NeverLeavesArena_OverLongSimulation()
        {
            var w = new WanderPattern(2f, 99, aggroWeight: 0f);
            Vector2 pos = new Vector2(20f, 10f);
            for (int i = 0; i < 50 * 300; i++) // 5 minutes at 50 Hz
            {
                var ctx = new MoveContext { Position = pos, Bounds = Arena, DeltaTime = 0.02f };
                pos += w.Step(ctx) * 0.02f;
                Assert.IsTrue(Arena.Contains(pos), $"left arena at step {i}: {pos}");
            }
        }

        [Test]
        public void Wanderer_ChangesDirection()
        {
            var w = new WanderPattern(2f, 5, aggroWeight: 0f);
            Vector2 first = w.Direction;
            var ctx = new MoveContext { Position = Vector2.zero, Bounds = Arena, DeltaTime = 0.02f };
            for (int i = 0; i < 200; i++) w.Step(ctx); // 4 s > max turn interval
            Assert.AreNotEqual(first, w.Direction);
        }

        [Test]
        public void Wanderer_MovesAtConfiguredSpeed()
        {
            var w = new WanderPattern(3f, 1);
            var v = w.Step(new MoveContext { Position = Vector2.zero, Bounds = Arena, DeltaTime = 0.02f });
            Assert.That(v.magnitude, Is.EqualTo(3f).Within(1e-4f));
        }

        [Test]
        public void Wanderer_LeansTowardNearbyPlayer_IgnoresFarPlayer()
        {
            var near = new WanderPattern(2f, 11, aggroRadius: 6f, aggroWeight: 1f);
            var v = near.Step(new MoveContext { Position = Vector2.zero, HasPlayer = true, PlayerPosition = new Vector2(3f, 0f), Bounds = Arena, DeltaTime = 0.02f });
            Assert.That(Vector2.Dot(v.normalized, Vector2.right), Is.GreaterThan(0.99f));

            var far = new WanderPattern(2f, 11, aggroRadius: 6f, aggroWeight: 1f);
            Vector2 wanderDir = far.Direction;
            var v2 = far.Step(new MoveContext { Position = Vector2.zero, HasPlayer = true, PlayerPosition = new Vector2(20f, 0f), Bounds = Arena, DeltaTime = 0.02f });
            Assert.That(Vector2.Dot(v2.normalized, wanderDir), Is.GreaterThan(0.99f));
        }
    }
}
