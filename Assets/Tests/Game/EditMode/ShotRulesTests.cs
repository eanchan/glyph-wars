using System;
using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    /// <summary>Bullet behaviours and shot patterns: the pure maths in <see cref="ShotRules"/> and <see cref="ShotStats"/>.</summary>
    public class ShotRulesTests
    {
        // ---------- Crits ----------

        [Test]
        public void Crit_NeverAtZero_AlwaysAtOne()
        {
            var rng = new System.Random(5);
            for (int i = 0; i < 200; i++)
            {
                float roll = (float)rng.NextDouble();
                Assert.IsFalse(ShotRules.RollCrit(0f, roll));
                Assert.IsTrue(ShotRules.RollCrit(1f, roll));
            }
        }

        [Test]
        public void CritRolls_AreDeterministicForASeed_AndHitTheirRate()
        {
            List<bool> Rolls(int seed)
            {
                var rng = new System.Random(seed);
                return Enumerable.Range(0, 5000).Select(_ => ShotRules.RollCrit(0.25f, (float)rng.NextDouble())).ToList();
            }
            List<bool> a = Rolls(42), b = Rolls(42), c = Rolls(43);
            CollectionAssert.AreEqual(a, b, "same seed, same crits");
            CollectionAssert.AreNotEqual(a, c);
            Assert.That(a.Count(x => x) / 5000f, Is.EqualTo(0.25f).Within(0.025f));
        }

        [TestCase(1, 2f, 2)]
        [TestCase(3, 2f, 6)]
        [TestCase(1, 3f, 3)]
        [TestCase(1, 1.5f, 2)]  // always at least one more
        [TestCase(2, 2.5f, 5)]
        [TestCase(4, 1f, 4)]    // x1 is no crit
        public void CritDamage_MultipliesRoundingHalfUp_AtLeastPlusOne(int damage, float mul, int expected) =>
            Assert.AreEqual(expected, ShotRules.CritDamage(damage, mul));

        [Test]
        public void RollHit_ReportsTheCrit()
        {
            Assert.AreEqual(4, ShotRules.RollHit(2, 0.5f, 2f, 0.1f, out bool crit));
            Assert.IsTrue(crit);
            Assert.AreEqual(2, ShotRules.RollHit(2, 0.5f, 2f, 0.9f, out crit));
            Assert.IsFalse(crit);
        }

        // ---------- Ricochet target ----------

        [Test]
        public void Ricochet_PicksTheNearestInRange_SkippingOnesAlreadyHit()
        {
            var pts = new List<Vector2> { new Vector2(1f, 0f), new Vector2(3f, 0f), new Vector2(0f, 2f), new Vector2(20f, 0f) };
            Assert.AreEqual(0, ShotRules.ChooseNearest(Vector2.zero, pts, 8f));
            Assert.AreEqual(2, ShotRules.ChooseNearest(Vector2.zero, pts, 8f, i => i == 0), "the one just hit is skipped");
            Assert.AreEqual(1, ShotRules.ChooseNearest(Vector2.zero, pts, 8f, i => i == 0 || i == 2));
            Assert.AreEqual(-1, ShotRules.ChooseNearest(Vector2.zero, pts, 8f, i => i != 3), "out of range");
            Assert.AreEqual(-1, ShotRules.ChooseNearest(Vector2.zero, new List<Vector2>(), 8f), "nobody left");
        }

        // ---------- Homing ----------

        [Test]
        public void Homing_OnlyLooksAhead_InItsConeAndRange()
        {
            Vector2 at = Vector2.zero, heading = Vector2.right;
            Assert.AreEqual(float.MaxValue, ShotRules.HomingScore(at, heading, new Vector2(-3f, 0f)), "behind");
            Assert.AreEqual(float.MaxValue, ShotRules.HomingScore(at, heading, new Vector2(0f, 3f)), "90 degrees off: outside the cone");
            Assert.AreEqual(float.MaxValue, ShotRules.HomingScore(at, heading, new Vector2(ShotRules.HomingRange + 1f, 0f)), "too far");
            Assert.Less(ShotRules.HomingScore(at, heading, new Vector2(4f, 1f)), float.MaxValue);

            var pts = new List<Vector2> { new Vector2(-2f, 0f), new Vector2(5f, 3f), new Vector2(5f, 0.5f) };
            Assert.AreEqual(2, ShotRules.ChooseHomingTarget(at, heading, pts), "same distance: the one nearer the heading");
            Assert.AreEqual(-1, ShotRules.ChooseHomingTarget(at, heading, new List<Vector2> { new Vector2(-2f, 0f) }));
        }

        [Test]
        public void Homing_TurnsAtMostTheLimit_AndNeverOvershoots()
        {
            Vector2 heading = Vector2.right;
            Vector2 toTarget = new Vector2(0f, 1f); // 90 degrees left
            Vector2 d = ShotRules.SteerToward(heading, toTarget, 10f);
            Assert.AreEqual(10f, Vector2.Angle(heading, d), 1e-3f, "capped turn");
            Assert.Greater(d.y, 0f, "turns the right way");
            Assert.AreEqual(1f, d.magnitude, 1e-4f);

            Vector2 right = ShotRules.SteerToward(heading, new Vector2(1f, -0.1f), 45f);
            Assert.AreEqual(0f, Vector2.Angle(right, new Vector2(1f, -0.1f)), 1e-3f, "lands exactly on a near target");

            Vector2 stepped = heading;
            for (int i = 0; i < 20; i++) stepped = ShotRules.SteerToward(stepped, toTarget, 10f);
            Assert.AreEqual(0f, Vector2.Angle(stepped, toTarget), 1e-3f, "settles on the target, no wobble");
            Assert.AreEqual(heading, ShotRules.SteerToward(heading, toTarget, 0f), "no homing, no turn");
        }

        // ---------- Splits and explosions ----------

        [Test]
        public void SplitFan_IsSymmetricAroundTheHeading_AndWidensWithCount()
        {
            Vector2 heading = new Vector2(1f, 1f).normalized;
            Assert.IsEmpty(ShotRules.SplitFan(heading, 0));
            Assert.AreEqual(0f, Vector2.Angle(heading, ShotRules.SplitFan(heading, 1)[0]), 1e-3f);
            for (int n = 2; n <= 6; n++)
            {
                List<Vector2> fan = ShotRules.SplitFan(heading, n);
                Assert.AreEqual(n, fan.Count);
                foreach (Vector2 d in fan) Assert.AreEqual(1f, d.magnitude, 1e-4f);
                Assert.AreEqual(ShotRules.SplitFanDegrees(n), Vector2.Angle(fan[0], fan[n - 1]), 0.01f, $"{n}: edge to edge");
                Assert.AreEqual(Vector2.SignedAngle(heading, fan[0]), -Vector2.SignedAngle(heading, fan[n - 1]), 0.01f, $"{n}: symmetric");
            }
            Assert.AreEqual(60f, ShotRules.SplitFanDegrees(2));
            Assert.That(ShotRules.SplitFanDegrees(3), Is.GreaterThan(60f));
            Assert.That(ShotRules.SplitFanDegrees(20), Is.LessThanOrEqualTo(160f), "never a full ring");
        }

        [Test]
        public void Explosions_GrowWithTheShot_AndDealAFractionOfTheHit()
        {
            Assert.AreEqual(1.4f, ShotRules.ExplosionRadius(1.4f, 0.6f), 1e-4f, "a pellet blasts at the base radius");
            Assert.AreEqual(1.4f * 1.6f, ShotRules.ExplosionRadius(1.4f, 1.8f), 1e-4f, "a CAPS bolt blasts bigger");
            Assert.AreEqual(2.8f, ShotRules.ExplosionRadius(1.4f, 10f), 1e-4f, "capped at 2x");
            Assert.AreEqual(0f, ShotRules.ExplosionRadius(0f, 1.8f));
            Assert.AreEqual(1, ShotRules.ExplosionDamage(1, 0.5f), "at least 1");
            Assert.AreEqual(2, ShotRules.ExplosionDamage(3, 0.5f), "1.5 rounds up");
            Assert.AreEqual(6, ShotRules.ExplosionDamage(6, 1f));
        }

        // ---------- Patterns ----------

        [Test]
        public void PatternVolleys_SendRearShotsBack_AndSideShotsOutOfEachFlank()
        {
            Assert.IsEmpty(ShotRules.PatternVolleys(Vector2.up, 0, 0));
            List<PatternVolley> rear = ShotRules.PatternVolleys(Vector2.up, 1, 0);
            Assert.AreEqual(1, rear.Count);
            Assert.AreEqual(0f, Vector2.Angle(Vector2.down, rear[0].Direction), 1e-3f);
            Assert.AreEqual(0f, rear[0].Spread);

            List<PatternVolley> both = ShotRules.PatternVolleys(Vector2.right, 3, 2);
            Assert.AreEqual(3, both.Count);
            Assert.AreEqual(0f, Vector2.Angle(Vector2.up, both[0].Direction), 1e-3f, "left of facing right is up");
            Assert.AreEqual(0f, Vector2.Angle(Vector2.down, both[1].Direction), 1e-3f);
            Assert.AreEqual(0f, Vector2.Angle(Vector2.left, both[2].Direction), 1e-3f);
            Assert.AreEqual(2, both[0].Count);
            Assert.AreEqual(ShotRules.PatternFanDegrees, both[0].Spread, 1e-4f);
            Assert.AreEqual(3, both[2].Count);
            Assert.AreEqual(2 * ShotRules.PatternFanDegrees, both[2].Spread, 1e-4f);
        }

        [Test]
        public void Burst_FiresMoreVolleys_ButBurstsComeSlower()
        {
            Assert.AreEqual(1f, ShotRules.BurstIntervalMul(0));
            Assert.AreEqual(2f, ShotRules.BurstIntervalMul(2), 1e-5f);
            ShotStats s = ShotStats.Of(1, 20f, 0.6f, 1.1f, 1, 0f, 0.1f, false).Modified(new PlayerStats { BurstCount = 2 });
            Assert.AreEqual(3, s.Burst);
            Assert.AreEqual(0.2f, s.FireInterval, 1e-5f);
            Assert.That(s.Burst / s.FireInterval, Is.GreaterThan(1f / 0.1f), "still more shots per second overall");
            Assert.That(ShotRules.BurstGap * (s.Burst - 1), Is.LessThan(s.FireInterval), "a burst ends before the next pull");
        }

        [Test]
        public void Spiral_ArmsAreEvenlySpaced_AndFasterGunsSpinOutMore()
        {
            for (int arms = 2; arms <= 4; arms++)
            {
                var dirs = Enumerable.Range(0, arms).Select(i => ShotRules.SpiralDirection(30f, i, arms)).ToList();
                for (int i = 1; i < arms; i++)
                    Assert.AreEqual(360f / arms, Vector2.Angle(dirs[i - 1], dirs[i]), 1e-3f, $"{arms} arms, gap {i}");
            }
            Assert.AreEqual(0f, Vector2.Angle(AimMath.Rotate(Vector2.right, 30f), ShotRules.SpiralDirection(30f, 0, 3)), 1e-3f);
            Assert.Less(ShotRules.SpiralIntervalFor(2f), ShotRules.SpiralIntervalFor(1f));
            Assert.AreEqual(ShotRules.SpiralInterval, ShotRules.SpiralIntervalFor(1f), 1e-6f);
        }

        [Test]
        public void OrbitOffsets_AreEvenlySpacedOnTheRadius()
        {
            const int n = 3;
            var offs = Enumerable.Range(0, n).Select(i => ShotRules.OrbitOffset(15f, i, n, 1.5f)).ToList();
            foreach (Vector2 o in offs) Assert.AreEqual(1.5f, o.magnitude, 1e-4f);
            Assert.AreEqual(120f, Vector2.Angle(offs[0], offs[1]), 1e-3f);
            Assert.AreEqual(120f, Vector2.Angle(offs[1], offs[2]), 1e-3f);
        }

        // ---------- ShotStats carry the behaviours ----------

        [Test]
        public void Modified_CarriesEveryBehaviour()
        {
            var s = new PlayerStats
            {
                Pierce = 2, WallBounces = 3, Ricochets = 1, Homing = 120f, SplitOnHit = 2, ExplodeRadius = 1.4f,
                ExplodeDamageMul = 2f, CritChance = 0.3f, CritMul = 3f, Knockback = 7f, BurstCount = 1,
            };
            ShotStats m = ShotStats.Of(1, 20f, 0.6f, 1.1f, 1, 0f, 0.11f, false).Modified(s);
            Assert.AreEqual(2, m.Pierce);
            Assert.AreEqual(3, m.WallBounces);
            Assert.AreEqual(1, m.Ricochets);
            Assert.AreEqual(120f, m.Homing);
            Assert.AreEqual(2, m.Split);
            Assert.AreEqual(1.4f, m.ExplodeRadius, 1e-4f);
            Assert.AreEqual(1f, m.ExplodeDamage, 1e-4f, "half x2 = full damage");
            Assert.AreEqual(0.3f, m.CritChance, 1e-5f);
            Assert.AreEqual(3f, m.CritMul);
            Assert.AreEqual(7f, m.Knockback);
            Assert.AreEqual(2, m.Burst);
            Assert.IsTrue(m.HasBehaviours);
        }

        [Test]
        public void PlainShots_HaveNoBehaviours_AndCritChanceIsCapped()
        {
            ShotStats plain = ShotStats.Of(1, 20f, 0.6f, 1.1f, 1, 0f, 0.11f, false);
            Assert.IsFalse(plain.HasBehaviours);
            Assert.IsFalse(plain.Modified(new PlayerStats()).HasBehaviours, "a fresh run adds nothing");
            Assert.AreEqual(1, plain.Modified(new PlayerStats()).Burst);
            Assert.AreEqual(1f, plain.Modified(new PlayerStats { CritChance = 3f }).CritChance);
        }

        [Test]
        public void Fragments_AreSmallerWeakerShortLived_AndNeverSplitAgain()
        {
            var s = new PlayerStats { Pierce = 2, WallBounces = 2, Ricochets = 2, SplitOnHit = 3, ExplodeRadius = 1.4f, Homing = 100f, CritChance = 0.2f };
            ShotStats bolt = ShotStats.Of(4, 20f, 1.5f, 1.4f, 3, 16f, 0.13f, true).Modified(s);
            ShotStats f = bolt.Fragment();
            Assert.IsTrue(f.IsFragment);
            Assert.AreEqual(2f, f.Damage, 1e-4f, "half damage");
            Assert.AreEqual(1f, ShotStats.Of(1, 20f, 0.6f, 1.1f, 1, 0f, 0.1f, false).Fragment().Damage, "never below 1");
            Assert.Less(f.Scale, bolt.Scale);
            Assert.Less(f.Speed, bolt.Speed);
            Assert.AreEqual(ShotRules.FragmentLifetime, f.Lifetime, 1e-5f);
            Assert.AreEqual(0, f.Split, "fragments don't split again");
            Assert.AreEqual(0, f.Pierce + f.WallBounces + f.Ricochets);
            Assert.AreEqual(0f, f.ExplodeRadius);
            Assert.AreEqual(1, f.Count);
            Assert.IsFalse(f.ClearsShots, "fragments are light");
            Assert.AreEqual(bolt.CritChance, f.CritChance, "crits carry over");
            Assert.AreEqual(50f, f.Homing, 1e-4f, "gentler homing");
            ShotStats fine = ShotStats.Of(4, 20f, 1.5f, 1.4f, 1, 0f, 0.13f, false).Modified(new PlayerStats { FragmentDamageMul = 2f });
            Assert.AreEqual(4f, fine.Fragment().Damage, 1e-4f, "Fine Print: fragments hit as hard as the shot");
        }
    }
}
