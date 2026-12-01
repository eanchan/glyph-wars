using System;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Core.Movement;
using NUnit.Framework;
using UnityEngine;

namespace GameOff.Game.Tests
{
    public class SymbolRulesTests
    {
        [TestCase(1, '!', SymbolKind.Bat)]
        [TestCase(2, '@', SymbolKind.Vortex)]
        [TestCase(3, '#', SymbolKind.Summoner)]
        [TestCase(4, '$', SymbolKind.Thief)]
        [TestCase(5, '%', SymbolKind.Orbit)]
        [TestCase(6, '^', SymbolKind.Dasher)]
        [TestCase(7, '&', SymbolKind.Splitter)]
        [TestCase(8, '*', SymbolKind.Star)]
        [TestCase(9, '(', SymbolKind.Fence)]
        [TestCase(0, ')', SymbolKind.Charger)]
        public void Digit_ShiftsToItsKeyboardSymbol(int digit, char symbol, SymbolKind kind)
        {
            Assert.AreEqual(symbol, SymbolRules.SymbolForDigit(digit));
            Assert.AreEqual(kind, SymbolRules.KindForDigit(digit));
        }

        [Test]
        public void EverySymbol_HasADistinctSpriteName()
        {
            var names = new HashSet<string>();
            foreach (char c in SymbolRules.ShiftRow) Assert.IsTrue(names.Add(SymbolRules.SpriteName(c)), c.ToString());
            Assert.Throws<ArgumentOutOfRangeException>(() => SymbolRules.SpriteName('x'));
        }

        [Test]
        public void Symbols_AreTougher_AndWorthMore()
        {
            for (int d = 0; d <= 9; d++)
            {
                if (d != 5) Assert.That(SymbolRules.SymbolMaxHp(d), Is.GreaterThan(DigitRules.HpForDigit(d)));
                Assert.That(SymbolRules.KillReward(d, true), Is.GreaterThan(SymbolRules.KillReward(d, false)));
            }
        }

        [Test]
        public void NineAndZero_AreDifferentKinds_BothBrackets()
        {
            Assert.AreNotEqual(SymbolRules.KindForDigit(9), SymbolRules.KindForDigit(0));
            Assert.IsTrue(SymbolRules.IsBracket(SymbolKind.Fence) && SymbolRules.IsBracket(SymbolKind.Charger));
            for (int d = 1; d <= 8; d++) Assert.IsFalse(SymbolRules.IsBracket(SymbolRules.KindForDigit(d)), d.ToString());
            Assert.AreEqual(10, Enum.GetValues(typeof(SymbolKind)).Length, "one kind per key of the shift row");
        }

        [Test]
        public void Blurbs_SayWhatEachSymbolReallyDoes()
        {
            var seen = new HashSet<string>();
            foreach (SymbolKind k in Enum.GetValues(typeof(SymbolKind)))
            {
                string b = SymbolRules.Blurb(k);
                Assert.IsFalse(string.IsNullOrEmpty(b), k.ToString());
                Assert.IsTrue(UiFont.HasAll(b), $"{k}: {b}");
                Assert.IsTrue(seen.Add(b), $"{k} has its own line");
            }
            // The $ pays back only part of what it stole (milestone 17: it said "pays it back").
            string thief = SymbolRules.Blurb(SymbolKind.Thief);
            Assert.AreEqual(0.5f, Economy.ThiefRefund, "the words below assume half");
            StringAssert.Contains("half", thief);
            StringAssert.DoesNotContain("pays it back", thief);
            // The % wears a whole ring of o's that stop shots (not two o's).
            StringAssert.Contains("ring", SymbolRules.Blurb(SymbolKind.Orbit));
            StringAssert.DoesNotContain("two", SymbolRules.Blurb(SymbolKind.Orbit));
            // The & splits twice; the 9 and the 0 do different things.
            StringAssert.Contains("again", SymbolRules.Blurb(SymbolKind.Splitter));
            StringAssert.Contains("spread", SymbolRules.Blurb(SymbolKind.Fence));
            StringAssert.Contains("pulses", SymbolRules.Blurb(SymbolKind.Charger));
        }

        [Test]
        public void OutOfRangeDigit_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SymbolRules.SymbolForDigit(10));
            Assert.Throws<ArgumentOutOfRangeException>(() => SymbolRules.KindForDigit(-1));
        }
    }

    /// <summary>Milestone 17: the two brackets' rules.</summary>
    public class BracketRulesTests
    {
        [Test]
        public void Fence_LinksClose_HoldsFar()
        {
            Assert.IsTrue(BracketRules.FenceLinks(BracketRules.FenceConnect - 0.1f, false));
            Assert.IsFalse(BracketRules.FenceLinks(BracketRules.FenceConnect + 0.1f, false), "too far to connect");
            Assert.IsTrue(BracketRules.FenceLinks(BracketRules.FenceHold - 0.1f, true), "once linked it holds far longer");
            Assert.IsFalse(BracketRules.FenceLinks(BracketRules.FenceHold + 0.1f, true));
            Assert.Greater(BracketRules.FenceHold, BracketRules.FenceMaxGap + 2f, "the widest gap never breaks a link");
        }

        [Test]
        public void Fence_SpreadsApartOverTime_UpToItsLimits()
        {
            Assert.AreEqual(0f, BracketRules.FenceGap(1, 10f));
            Assert.AreEqual(BracketRules.FenceStartGap, BracketRules.FenceGap(2, 0f), 1e-4f);
            Assert.Greater(BracketRules.FenceGap(2, 2f), BracketRules.FenceGap(2, 1f), "it keeps spreading");
            Assert.AreEqual(BracketRules.FenceMaxGap, BracketRules.FenceGap(2, 60f), 1e-4f, "a pair stops at the widest gap");
            Assert.AreEqual(BracketRules.FenceMaxSpan / 2f, BracketRules.FenceGap(3, 60f), 1e-4f, "three share the span");
            Assert.LessOrEqual(BracketRules.FenceSpan(4, BracketRules.FenceGap(4, 60f)), BracketRules.FenceMaxSpan + 1e-4f);
            Assert.Less(BracketRules.FenceStartGap, BracketRules.FenceConnect, "a fresh link starts inside its link distance");
        }

        [Test]
        public void Fence_StandsAcrossTheWayToYou_AndEndsEitherSideOfYou()
        {
            var you = new Vector2(3f, -2f);
            var center = new Vector2(3f, 6f);
            Vector2 axis = BracketRules.FenceAxis(center, you, Vector2.right);
            Assert.AreEqual(0f, Vector2.Dot(axis, (you - center).normalized), 1e-4f, "across the way to you");
            Assert.AreEqual(1f, axis.magnitude, 1e-4f);
            Assert.Greater(Vector2.Dot(axis, Vector2.right), 0f, "keeps its sense: the ends never swap");
            Assert.Less(Vector2.Dot(BracketRules.FenceAxis(center, you, Vector2.left), Vector2.right), 0f);
            Assert.AreEqual(Vector2.up, BracketRules.FenceAxis(you, you, Vector2.up), "on the middle: as it was");

            // The middle creeps at you, never past you.
            Vector2 m = BracketRules.FenceMiddle(center, you);
            Assert.AreEqual(BracketRules.FenceLead, Vector2.Distance(center, m), 1e-4f);
            Assert.Less(Vector2.Distance(m, you), Vector2.Distance(center, you));
            Assert.AreEqual(you, BracketRules.FenceMiddle(you + Vector2.up * 0.5f, you), "close: the middle is you");

            // With its middle on you, the two ends stand either side of you.
            float gap = BracketRules.FenceGap(2, 10f);
            Vector2 s0 = BracketRules.FenceSlot(you, axis, 0, 2, gap), s1 = BracketRules.FenceSlot(you, axis, 1, 2, gap);
            Assert.Less(Vector2.Dot(s0 - you, axis) * Vector2.Dot(s1 - you, axis), 0f, "one each side");
            Assert.AreEqual(gap, Vector2.Distance(s0, s1), 1e-4f);
            Assert.Less(GameOff.Game.Core.Geometry2D.DistanceToSegment(you, s0, s1), 0.01f, "the beam runs across you");

            // Three: the middle stands half a gap aside, so you're on a beam between two of them, not under the middle (.
            float g3 = BracketRules.FenceGap(3, 10f);
            foreach (float lean in new[] { -2f, 3f })
            {
                Vector2 mid = you + axis * (BracketRules.FenceOddShift(lean) * g3);
                Vector2[] slots = { BracketRules.FenceSlot(mid, axis, 0, 3, g3), BracketRules.FenceSlot(mid, axis, 1, 3, g3), BracketRules.FenceSlot(mid, axis, 2, 3, g3) };
                foreach (Vector2 sl in slots) Assert.Greater(Vector2.Distance(sl, you), g3 * 0.4f, "no ( on top of you");
                Assert.IsTrue(GameOff.Game.Core.Geometry2D.DistanceToSegment(you, slots[0], slots[1]) < 0.01f ||
                              GameOff.Game.Core.Geometry2D.DistanceToSegment(you, slots[1], slots[2]) < 0.01f, "a beam crosses you");
                Assert.AreEqual(Mathf.Sign(lean), Mathf.Sign(Vector2.Dot(mid - you, axis)), "it keeps to the side it leans to");
            }
        }

        [Test]
        public void Charger_StretchesTheStraighterItComes()
        {
            Vector2 at = Vector2.right * 5f;
            Assert.AreEqual(1f, BracketRules.Stretch(Vector2.zero, at), 1e-4f, "still");
            Assert.AreEqual(1f, BracketRules.Stretch(Vector2.down * 15f, at), 1e-4f, "across");
            Assert.AreEqual(1f, BracketRules.Stretch(Vector2.left * 15f, at), 1e-4f, "away");
            float straight = BracketRules.Stretch(at.normalized * BracketRules.ChargeSpeed, at);
            Assert.AreEqual(1f + BracketRules.MaxStretch, straight, 1e-4f, "straight at you at full speed: longest");
            float off = BracketRules.Stretch(AimMath.Rotate(at.normalized, 30f) * BracketRules.ChargeSpeed, at);
            float wide = BracketRules.Stretch(AimMath.Rotate(at.normalized, 60f) * BracketRules.ChargeSpeed, at);
            Assert.That(off, Is.LessThan(straight).And.GreaterThan(wide), "the more it's off, the shorter");
            Assert.Less(BracketRules.Stretch(at.normalized * 2f, at), 1.3f, "walking: barely");
        }

        [Test]
        public void Charger_GrowsEachCharge_UpToItsLimit_AndHitsWithItsFront()
        {
            Assert.AreEqual(1f, BracketRules.GrowthAfter(0));
            Assert.Greater(BracketRules.GrowthAfter(1), 1f);
            Assert.AreEqual(BracketRules.MaxGrowth, BracketRules.GrowthAfter(50), 1e-4f);
            Assert.Greater(BracketRules.FrontHalf(2f, 1.2f), BracketRules.FrontHalf(1f, 1f));
            float half = BracketRules.FrontHalf(2.6f, 1f);
            Assert.IsTrue(BracketRules.FrontTouches(Vector2.zero, Vector2.right, half, new Vector2(0.2f, half - 0.1f), 0.38f), "on its front");
            Assert.IsFalse(BracketRules.FrontTouches(Vector2.zero, Vector2.right, half, new Vector2(0f, half + 1f), 0.38f), "past its end");
            Assert.IsFalse(BracketRules.FrontTouches(Vector2.zero, Vector2.right, half, new Vector2(2f, 0f), 0.38f), "ahead of it, not yet");
            Assert.Less(BracketRules.ChargeLock, BracketRules.ChargeWindup, "it aims a while before the aim locks");
            Assert.GreaterOrEqual(BracketRules.ChargeWindup, 0.8f, "a wind-up you can see");
        }
    }

    public class WalletTests
    {
        [Test]
        public void AddAndSteal_NeverGoesNegative()
        {
            var w = new Wallet();
            (int money, int delta) last = default;
            w.Changed += (m, d) => last = (m, d);
            w.Add(15);
            Assert.AreEqual((15, 15), last);
            Assert.AreEqual(10, w.Steal(10));
            Assert.AreEqual(5, w.Money);
            Assert.AreEqual(5, w.Steal(10));
            Assert.AreEqual(0, w.Money);
            Assert.AreEqual(0, w.Steal(10));
            w.Add(-5);
            Assert.AreEqual(0, w.Money);
        }
    }

    public class GeometryTests
    {
        [Test]
        public void DistanceToSegment_CoversMiddleAndEnds()
        {
            Vector2 a = new Vector2(-3f, 0f), b = new Vector2(3f, 0f);
            Assert.That(Geometry2D.DistanceToSegment(new Vector2(0f, 2f), a, b), Is.EqualTo(2f).Within(1e-5f));
            Assert.That(Geometry2D.DistanceToSegment(new Vector2(5f, 0f), a, b), Is.EqualTo(2f).Within(1e-5f));
            Assert.That(Geometry2D.DistanceToSegment(new Vector2(-3f, -4f), a, b), Is.EqualTo(4f).Within(1e-5f));
            Assert.That(Geometry2D.DistanceToSegment(Vector2.one, Vector2.zero, Vector2.zero), Is.EqualTo(Mathf.Sqrt(2f)).Within(1e-5f));
        }

        [Test]
        public void Indicator_HiddenOnScreen()
        {
            Assert.IsFalse(ScreenIndicator.TryGetEdge(new Vector2(0.3f, 0.8f), 0.05f, 16f / 9f, out _, out _));
        }

        [Test]
        public void Indicator_ClampsToEdge_AndPointsTowardTarget()
        {
            Assert.IsTrue(ScreenIndicator.TryGetEdge(new Vector2(3f, 0.5f), 0.05f, 16f / 9f, out Vector2 right, out float a0));
            Assert.That(right.x, Is.EqualTo(0.95f).Within(1e-4f));
            Assert.That(right.y, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(a0, Is.EqualTo(0f).Within(1e-3f));

            Assert.IsTrue(ScreenIndicator.TryGetEdge(new Vector2(0.5f, -2f), 0.05f, 16f / 9f, out Vector2 down, out float a1));
            Assert.That(down.y, Is.EqualTo(0.05f).Within(1e-4f));
            Assert.That(a1, Is.EqualTo(-90f).Within(1e-3f));

            Assert.IsTrue(ScreenIndicator.TryGetEdge(new Vector2(-3.5f, 4.5f), 0.05f, 1f, out Vector2 corner, out float a2));
            Assert.That(corner.x, Is.InRange(0.049f, 0.951f));
            Assert.That(corner.y, Is.InRange(0.049f, 0.951f));
            Assert.That(a2, Is.EqualTo(135f).Within(1e-3f));
        }
    }

    public class NewMovementTests
    {
        private static readonly Rect Arena = new Rect(-24f, -14f, 48f, 28f);

        [Test]
        public void Forager_HeadsForANearbyPowerUp_IgnoresAFarOne()
        {
            var f = new ForagePattern(2f, 3, senseRadius: 9f);
            var v = f.Step(new MoveContext { Position = Vector2.zero, HasGoal = true, Goal = new Vector2(0f, 5f), Bounds = Arena, DeltaTime = 0.02f });
            Assert.IsTrue(f.Seeking);
            Assert.That(Vector2.Dot(v.normalized, Vector2.up), Is.GreaterThan(0.999f));
            Assert.That(v.magnitude, Is.GreaterThan(2f), "seeking is faster than wandering");

            f.Step(new MoveContext { Position = Vector2.zero, HasGoal = true, Goal = new Vector2(0f, 20f), Bounds = Arena, DeltaTime = 0.02f });
            Assert.IsFalse(f.Seeking);
        }

        [Test]
        public void Forager_IgnoresThePlayer()
        {
            var f = new ForagePattern(2f, 3);
            var w = new WanderPattern(2f, 3, aggroWeight: 0f);
            var ctx = new MoveContext { Position = Vector2.zero, HasPlayer = true, PlayerPosition = new Vector2(2f, 0f), Bounds = Arena, DeltaTime = 0.02f };
            Assert.AreEqual(w.Step(ctx), f.Step(ctx));
        }

        [Test]
        public void Chaser_GoesForPlayerPlusOffset_AndStopsAtDistance()
        {
            var c = new ChasePattern(3f, stopDistance: 2f) { Offset = new Vector2(-4f, 0f) };
            var v = c.Step(new MoveContext { Position = new Vector2(-4f, -10f), HasPlayer = true, PlayerPosition = Vector2.zero, DeltaTime = 0.02f });
            Assert.That(Vector2.Dot(v.normalized, Vector2.up), Is.GreaterThan(0.999f));
            Assert.That(v.magnitude, Is.EqualTo(3f).Within(1e-4f));
            var still = c.Step(new MoveContext { Position = new Vector2(-4f, -1f), HasPlayer = true, PlayerPosition = Vector2.zero, DeltaTime = 0.02f });
            Assert.AreEqual(Vector2.zero, still);
        }

        [Test]
        public void PickPoint_KeepsAwayFromEverythingListed()
        {
            var rng = new System.Random(9);
            var avoid = new List<Vector2> { Vector2.zero, new Vector2(10f, 5f) };
            for (int i = 0; i < 50; i++)
            {
                Vector2 p = SpawnPlanner.PickPoint(Arena, 2f, avoid, 7f, rng);
                Assert.IsTrue(Arena.Contains(p));
                foreach (var q in avoid) Assert.That(Vector2.Distance(p, q), Is.GreaterThanOrEqualTo(7f));
            }
        }
    }
}
