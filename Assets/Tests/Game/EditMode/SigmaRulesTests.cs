using System.Collections.Generic;
using System.Linq;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// The boss Σ "THE SUM": milestone 7's rules, reworked in milestone 15 (docs/BOSS_SIGMA.md): four phases, shelled or open,
    /// the move loops, the race, the sweep, the gather and its sum, teleports, turrets, highlights, the split, the signature,
    /// scaling, placement, crowd control.
    /// </summary>
    public class SigmaRulesTests
    {
        private static readonly Rect Arena = new Rect(-24f, -14f, 48f, 28f);

        // ---------- The run ----------

        [Test]
        public void StoryRun_Is9WavesOfNumbers_ThenTheBossOnWave10()
        {
            Assert.AreEqual(9, WavePlan.Count);
            Assert.AreEqual(10, WavePlan.BossWave);
            Assert.AreEqual(10, WavePlan.StoryWaves);
            Assert.AreEqual(WavePlan.BossWave, SigmaRules.StoryWave);
        }

        // ---------- Phases ----------

        [Test]
        public void FourPhases_At70_45_And25Percent()
        {
            Assert.AreEqual(4, SigmaRules.Phases);
            foreach (int max in new[] { 4000, 3000, 999, 7 })
            {
                int f1 = SigmaRules.PhaseFloor(1, max), f2 = SigmaRules.PhaseFloor(2, max), f3 = SigmaRules.PhaseFloor(3, max);
                Assert.AreEqual(1, SigmaRules.PhaseFor(max, max));
                Assert.AreEqual(1, SigmaRules.PhaseFor(f1 + 1, max), $"max {max}");
                Assert.AreEqual(2, SigmaRules.PhaseFor(f1, max), $"max {max}");
                Assert.AreEqual(2, SigmaRules.PhaseFor(f2 + 1, max), $"max {max}");
                Assert.AreEqual(3, SigmaRules.PhaseFor(f2, max), $"max {max}");
                Assert.AreEqual(3, SigmaRules.PhaseFor(f3 + 1, max), $"max {max}");
                Assert.AreEqual(4, SigmaRules.PhaseFor(f3, max), $"max {max}");
                Assert.AreEqual(4, SigmaRules.PhaseFor(1, max));
                Assert.AreEqual(0, SigmaRules.PhaseFloor(4, max));
                Assert.That(f1, Is.GreaterThan(f2));
                Assert.That(f2, Is.GreaterThan(f3));
            }
            Assert.AreEqual(2800, SigmaRules.PhaseFloor(1, 4000));
            Assert.AreEqual(1800, SigmaRules.PhaseFloor(2, 4000));
            Assert.AreEqual(1000, SigmaRules.PhaseFloor(3, 4000));
            Assert.AreEqual(1, SigmaRules.PhaseFor(0.71f));
            Assert.AreEqual(2, SigmaRules.PhaseFor(0.7f));
            Assert.AreEqual(3, SigmaRules.PhaseFor(0.45f));
            Assert.AreEqual(4, SigmaRules.PhaseFor(0.25f));
            Assert.AreEqual(1f, SigmaRules.PhaseTop(1));
            Assert.AreEqual(0.25f, SigmaRules.PhaseTop(4), 1e-5f);
            for (int p = 1; p <= 4; p++)
            {
                float share = SigmaRules.PhaseTop(p) - (p < 4 ? SigmaRules.PhaseTop(p + 1) : 0f);
                Assert.That(share, Is.InRange(0.19f, 0.31f), $"phase {p} is a fair slice of the fight");
            }
        }

        [Test]
        public void AHit_NeverSkipsAPhase_AndNoDamageIsEverReduced()
        {
            const int max = 4000;
            for (int phase = 1; phase <= 3; phase++)
            {
                int top = Mathf.FloorToInt(max * SigmaRules.PhaseTop(phase));
                int floor = SigmaRules.HitFloor(phase, max);
                Assert.AreEqual(top - floor, SigmaRules.ClampHit(99999, top, floor), $"a huge hit stops on phase {phase}'s line");
                Assert.AreEqual(phase + 1, SigmaRules.PhaseFor(top - SigmaRules.ClampHit(99999, top, floor), max));
                Assert.AreEqual(7, SigmaRules.ClampHit(7, top, floor), "ordinary hits land in full");
            }
            Assert.AreEqual(0, SigmaRules.HitFloor(4, max), "the last phase has no floor");
            Assert.AreEqual(0, SigmaRules.ClampHit(10, 1000, 1000), "on the line: nothing more until the phase change");
        }

        // ---------- Shelled or open ----------

        [Test]
        public void ItsBigMovesAreShelled_ItsWindowsAreOpen()
        {
            SigmaAct[] shelled = { SigmaAct.Race, SigmaAct.Signature, SigmaAct.Gather, SigmaAct.Equation, SigmaAct.Teleport, SigmaAct.Highlight, SigmaAct.Split, SigmaAct.Merge };
            SigmaAct[] open = { SigmaAct.Summon, SigmaAct.Volley, SigmaAct.Denied, SigmaAct.Sweep, SigmaAct.Cracked, SigmaAct.Dash, SigmaAct.Landed, SigmaAct.Turrets, SigmaAct.Drift };
            foreach (SigmaAct a in shelled) Assert.IsTrue(SigmaRules.Shelled(a), a.ToString());
            foreach (SigmaAct a in open) Assert.IsFalse(SigmaRules.Shelled(a), a.ToString());
            Assert.IsTrue(SigmaRules.Harmless(SigmaAct.Denied), "you won the race: a free window");
            Assert.IsTrue(SigmaRules.Harmless(SigmaAct.Cracked), "the shell broke with the sum");
            Assert.IsFalse(SigmaRules.Harmless(SigmaAct.Volley));
            // Every phase has both: windows to hurt it, and big moves to dodge.
            for (int p = 1; p <= SigmaRules.Phases; p++)
            {
                IReadOnlyList<SigmaAct> loop = SigmaRules.Loop(p);
                bool anyOpen = loop.Any(a => !SigmaRules.Shelled(a)) || p == 1;
                Assert.IsTrue(anyOpen, $"phase {p} opens up");
                Assert.IsTrue(loop.Any(SigmaRules.Shelled) || p == 1, $"phase {p} shells up");
            }
        }

        [Test]
        public void EveryPhase_HasItsOwnLoop_OfMovesThatEachLastAWhile()
        {
            CollectionAssert.AreEqual(new[] { SigmaAct.Summon, SigmaAct.Volley, SigmaAct.Race, SigmaAct.Volley, SigmaAct.Sweep }, SigmaRules.Loop(1).ToArray(),
                "ADD: it opens by summing (3 + 7 = 10), races you for a big key, sweeps");
            CollectionAssert.AreEqual(new[] { SigmaAct.Gather, SigmaAct.Equation, SigmaAct.Cracked, SigmaAct.Dash, SigmaAct.Signature }, SigmaRules.Loop(2).ToArray(), "GATHER");
            Assert.AreEqual(3, SigmaRules.Loop(3).Count(a => a == SigmaAct.Teleport), "PAGE: it jumps three times a loop");
            Assert.AreEqual(3, SigmaRules.Loop(3).Count(a => a == SigmaAct.Landed), "and is open after every jump");
            Assert.IsTrue(SigmaRules.Loop(3).Contains(SigmaAct.Turrets) && SigmaRules.Loop(3).Contains(SigmaAct.Highlight) && SigmaRules.Loop(3).Contains(SigmaAct.Signature));
            CollectionAssert.AreEqual(new[] { SigmaAct.Split, SigmaAct.Drift, SigmaAct.Merge }, SigmaRules.Loop(4).ToArray(), "DIVIDE");
            Assert.AreEqual(SigmaRules.Loop(4), SigmaRules.Loop(9), "phases clamp");
            Assert.AreEqual(SigmaRules.Loop(1), SigmaRules.Loop(0));
            foreach (SigmaAct a in System.Enum.GetValues(typeof(SigmaAct)))
                Assert.That(SigmaRules.Seconds(a), Is.InRange(0.8f, 13f), a.ToString());
            Assert.AreEqual(1, SigmaRules.PhaseOf(SigmaAct.Race));
            Assert.AreEqual(2, SigmaRules.PhaseOf(SigmaAct.Gather));
            Assert.AreEqual(3, SigmaRules.PhaseOf(SigmaAct.Highlight));
            Assert.AreEqual(4, SigmaRules.PhaseOf(SigmaAct.Drift));
        }

        [Test]
        public void ItsMoves_ShareTheFight_BetweenShelledAndOpen()
        {
            // Nominal loop lengths: the share of each phase it spends shelled (the race and the gather end on outcomes, so
            // this is the long case: it gets the key, it gathers for the full time).
            for (int p = 2; p <= 3; p++)
            {
                float shelled = SigmaRules.Loop(p).Where(SigmaRules.Shelled).Sum(SigmaRules.Seconds);
                float all = SigmaRules.Loop(p).Sum(SigmaRules.Seconds);
                Assert.That(shelled / all, Is.InRange(0.3f, 0.7f), $"phase {p}: windows and big moves both");
            }
        }

        // ---------- Phase 1: the race, the sweep ----------

        [Test]
        public void TheBigKey_LandsWhereTheRaceIsFair()
        {
            var rng = new Random(11);
            var spots = new[] { (Vector2.zero, new Vector2(10f, 0f)), (new Vector2(-20f, 10f), new Vector2(-8f, 10f)), (new Vector2(20f, -10f), new Vector2(0f, 0f)),
                (new Vector2(-22f, -12f), new Vector2(-12f, -4f)), (new Vector2(5f, 5f), new Vector2(5f, -5f)) };
            foreach ((Vector2 you, Vector2 sigma) in spots)
                for (int i = 0; i < 20; i++)
                {
                    Vector2 k = SigmaRules.RaceSpot(Arena, you, sigma, rng);
                    Assert.IsTrue(Arena.Contains(k), "inside the arena");
                    float dp = Vector2.Distance(k, you), ds = Vector2.Distance(k, sigma);
                    Assert.That(dp, Is.GreaterThan(3f), "not under you");
                    Assert.That(ds, Is.GreaterThan(3f), "not under it");
                    Assert.That(dp, Is.LessThan(SigmaRules.RaceLongest + 4f), "a sprint, not a trek");
                    // Going at once at your speed you get there first: the race is yours to win.
                    float youTake = dp / SigmaRules.PlayerBaseSpeed + 0.25f, itTakes = ds / SigmaRules.RaceSpeed;
                    Assert.That(youTake, Is.LessThan(itTakes + 0.05f), $"you {you} it {sigma} key {k}");
                }
            Assert.AreEqual(3, SigmaRules.BigKeyKeys, "three keys of SHIFT for winning");
            Assert.Less(SigmaRules.RaceSpeed, SigmaRules.PlayerBaseSpeed);
            var a = new Random(3);
            var b = new Random(3);
            Assert.AreEqual(SigmaRules.RaceSpot(Arena, Vector2.zero, Vector2.right * 9f, a), SigmaRules.RaceSpot(Arena, Vector2.zero, Vector2.right * 9f, b), "deterministic");
        }

        [Test]
        public void TheSweep_CrossesTheWholeArena_WithAGapYouCanReach()
        {
            var rng = new Random(4);
            foreach (Vector2 you in new[] { Vector2.zero, new Vector2(-20f, 10f), new Vector2(20f, -12f), new Vector2(0f, 13f) })
                for (int i = 0; i < 8; i++)
                {
                    SigmaSweepPlan s = SigmaRules.Sweep(Arena, you, i, rng);
                    Assert.AreEqual(i % 2 == 1, s.Vertical, "it alternates");
                    float lo = s.Vertical ? Arena.xMin : Arena.yMin, hi = s.Vertical ? Arena.xMax : Arena.yMax;
                    float yourPos = s.Vertical ? you.x : you.y;
                    Assert.That(Mathf.Min(Mathf.Abs(s.To - lo), Mathf.Abs(s.To - hi)), Is.LessThan(0.5f), "on to a wall");
                    Assert.That((s.From - yourPos) * (s.To - yourPos), Is.LessThanOrEqualTo(0f), "it crosses where you are");
                    float reach = s.Vertical ? SigmaRules.ViewHalfWidth : SigmaRules.ViewHalfHeight + 2.5f;
                    Assert.That(Mathf.Abs(s.From - yourPos), Is.LessThanOrEqualTo(reach + 1e-3f), "it starts where you can see it");
                    Assert.That(Mathf.Abs(s.From - yourPos), Is.GreaterThanOrEqualTo(Mathf.Min(reach, Mathf.Min(yourPos - lo, hi - yourPos)) - 0.5f), "not on top of you");
                    float lane = s.Vertical ? you.y : you.x;
                    Assert.That(Mathf.Abs(s.GapCenter - lane), Is.LessThan(13f), "the gap is within reach");
                    float gLo = s.Vertical ? Arena.yMin : Arena.xMin, gHi = s.Vertical ? Arena.yMax : Arena.xMax;
                    Assert.That(s.GapCenter - s.Gap / 2f, Is.GreaterThan(gLo), "the gap is inside the walls");
                    Assert.That(s.GapCenter + s.Gap / 2f, Is.LessThan(gHi));
                    // In the gap's lane you're safe; out of it the line hits you.
                    Vector2 safe = s.Vertical ? new Vector2(5f, s.GapCenter) : new Vector2(s.GapCenter, 5f);
                    Vector2 hit = s.Vertical ? new Vector2(5f, s.GapCenter + s.Gap) : new Vector2(s.GapCenter + s.Gap, 5f);
                    Assert.IsFalse(SigmaRules.SweepTouches(s, 5f, safe, 0.35f));
                    Assert.IsTrue(SigmaRules.SweepTouches(s, 5f, hit, 0.35f));
                    Assert.IsFalse(SigmaRules.SweepTouches(s, 9f, hit, 0.35f), "not where the line isn't");
                }
        }

        // ---------- Phase 2: the gather ----------

        [Test]
        public void DarkKeys_ComeInFromTheWalls_AwayFromYou_EachWithADigit()
        {
            var rng = new Random(9);
            foreach (Vector2 you in new[] { Vector2.zero, new Vector2(-22f, 0f), new Vector2(0f, 12f) })
                for (int i = 0; i < 40; i++)
                {
                    Vector2 p = SigmaRules.DarkKeySpawn(Arena, you, rng);
                    float toWall = Mathf.Min(Mathf.Min(p.x - Arena.xMin, Arena.xMax - p.x), Mathf.Min(p.y - Arena.yMin, Arena.yMax - p.y));
                    Assert.That(toWall, Is.LessThan(1.2f), "from a wall");
                    Assert.IsTrue(Arena.Contains(p));
                    Assert.That(Vector2.Distance(p, you), Is.GreaterThanOrEqualTo(8f - 1e-3f), "not on top of you");
                    Assert.That(SigmaRules.DarkKeyDigit(rng), Is.InRange(2, 8));
                }
            Assert.That(SigmaRules.DarkKeyHp(0), Is.InRange(3, 6), "a few of your hits");
            Assert.Greater(SigmaRules.DarkKeyHp(2), SigmaRules.DarkKeyHp(0), "tougher on its returns");
            Assert.GreaterOrEqual(SigmaRules.DarkKeysPerGather(2), SigmaRules.DarkKeysPerGather(0));
        }

        [Test]
        public void TheTotal_BreaksIntoASum_AtTheThresholdOrInTime()
        {
            Assert.IsFalse(SigmaRules.GatherBreaks(10, 3f));
            Assert.IsTrue(SigmaRules.GatherBreaks(SigmaRules.GatherBreakAt, 3f), "at the threshold");
            Assert.IsTrue(SigmaRules.GatherBreaks(4, SigmaRules.GatherSeconds), "or out of time");
            Assert.AreEqual("4 + 6 + 9 = 19", SigmaRules.SumText(new[] { 4, 6, 9 }), "the designer's example");
            Assert.AreEqual("= 0", SigmaRules.SumText(new int[0]), "it gathered nothing");
            CollectionAssert.AreEqual(new[] { 4, 6, 9 }, SigmaRules.EquationParts(new[] { 4, 6, 9 }), "each digit it absorbed comes out as a number");
            Assert.AreEqual(SigmaRules.MostEquationParts, SigmaRules.EquationParts(Enumerable.Repeat(2, 20).ToList()).Count, "capped");
            // With digits of 2-8 a gather can't spit out more than a handful before it breaks.
            Assert.LessOrEqual(SigmaRules.GatherBreakAt / 2 + 1, SigmaRules.DarkKeysPerGather(0) + 3);
            Assert.That(SigmaRules.CrackedEmptySeconds, Is.GreaterThan(SigmaRules.CrackedSeconds), "a gather you denied completely: a longer window");
        }

        // ---------- Phase 3: teleports, turrets, highlights ----------

        [Test]
        public void Teleports_LandAwayFromYou_InsideTheArena()
        {
            var rng = new Random(21);
            foreach (Vector2 you in new[] { Vector2.zero, new Vector2(-20f, 10f), new Vector2(18f, -10f) })
                for (int i = 0; i < 30; i++)
                {
                    Vector2 cur = new Vector2(rng.Next(-15, 15), rng.Next(-8, 8));
                    Vector2 to = SigmaRules.TeleportSpot(Arena, you, cur, rng);
                    Assert.IsTrue(Arena.Contains(to));
                    Assert.That(Vector2.Distance(to, you), Is.GreaterThanOrEqualTo(SigmaRules.TeleportNearest - 3.5f), "never on top of you");
                    Assert.That(Mathf.Abs(to.y - you.y), Is.LessThanOrEqualTo(SigmaRules.ViewHalfHeight + 1e-3f), "beside you, in view");
                    Assert.That(Mathf.Abs(to.x - you.x), Is.LessThanOrEqualTo(SigmaRules.ViewHalfWidth + 1e-3f));
                }
        }

        [Test]
        public void Turrets_GoOnTheWalls_SpreadOut_FacingIn()
        {
            var rng = new Random(5);
            var placed = new List<Vector2>();
            Vector2 you = new Vector2(3f, 2f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 t = SigmaRules.TurretSpot(Arena, you, placed, rng);
                float toWall = Mathf.Min(Mathf.Min(t.x - Arena.xMin, Arena.xMax - t.x), Mathf.Min(t.y - Arena.yMin, Arena.yMax - t.y));
                Assert.That(toWall, Is.LessThan(1.5f), "on a wall");
                Assert.That(Vector2.Distance(t, you), Is.GreaterThan(6f));
                foreach (Vector2 o in placed) Assert.That(Vector2.Distance(t, o), Is.GreaterThan(6f), "spread out");
                Vector2 n = SigmaRules.WallNormal(Arena, t);
                Assert.IsTrue(Arena.Contains(t + n * 3f), "it faces into the arena");
                placed.Add(t);
            }
            Assert.AreEqual(2, SigmaRules.TurretsPerPlant(0));
            Assert.AreEqual(3, SigmaRules.TurretsPerPlant(2), "a third from its second return");
            Assert.Greater(SigmaRules.TurretHp(1), SigmaRules.TurretHp(0));
        }

        [Test]
        public void Highlights_AlwaysLeaveASafeBoxBesideYou_HalfABoxAway_AndTheSecondMovesYouOn()
        {
            var rng = new Random(13);
            int n = SigmaRules.HighlightCols * SigmaRules.HighlightRows;
            Rect cell0 = SigmaRules.CellRect(Arena, 0);
            float half = Mathf.Max(cell0.width, cell0.height) / 2f;
            for (int trial = 0; trial < 300; trial++)
            {
                Vector2 you = new Vector2((float)rng.NextDouble() * 47.8f - 23.9f, (float)rng.NextDouble() * 27.8f - 13.9f);
                int cell = SigmaRules.CellOf(Arena, you);
                Assert.IsTrue(SigmaRules.CellRect(Arena, cell).Contains(you), "the box you're in");
                bool[] a = SigmaRules.Highlight(rng, Arena, you);
                List<int> safeA = SigmaRules.SafeCells(a);
                Assert.AreEqual(SigmaRules.HighlightSafe, safeA.Count);
                Assert.IsTrue(a[cell], "where you stand burns: you have to move");
                int reach = safeA.FirstOrDefault(s => SigmaRules.Beside(s, cell));
                Assert.IsTrue(safeA.Any(s => SigmaRules.Beside(s, cell)), "a safe box beside yours");
                int col = cell % SigmaRules.HighlightCols, row = cell / SigmaRules.HighlightCols;
                bool inner = col > 0 && col < SigmaRules.HighlightCols - 1 && row > 0 && row < SigmaRules.HighlightRows - 1;
                float nearest = safeA.Min(s => SigmaRules.DistanceToCell(Arena, you, s));
                Assert.That(nearest, Is.LessThanOrEqualTo((inner ? half : 2f * half) + 1e-3f),
                    "at most half a box away (a whole one from a corner box's corner)");
                Assert.Less(nearest / SigmaRules.PlayerBaseSpeed, SigmaRules.HighlightTelegraph - 0.2f, "the A gets there in time, with a beat to react");
                Assert.That(a.Count(x => x), Is.GreaterThan(n * 3 / 4), "most of the page");
                // You step into the near safe box; the second selection covers it and leaves one beside it.
                Vector2 there = SigmaRules.CellRect(Arena, reach).center;
                bool[] b = SigmaRules.Highlight(rng, Arena, there, safeA);
                List<int> safeB = SigmaRules.SafeCells(b);
                Assert.AreEqual(SigmaRules.HighlightSafe, safeB.Count);
                foreach (int s in safeA) Assert.IsTrue(b[s], "the second covers the first's safe boxes");
                Assert.IsTrue(safeB.Any(s => SigmaRules.Beside(s, reach)), "with a safe box one over");
            }
        }

        // ---------- Phase 4: the split ----------

        [Test]
        public void TheSplit_SharesItsHp_AndTheMergeAddsItBackUp()
        {
            CollectionAssert.AreEqual(new[] { 168, 166, 166 }, SigmaRules.SplitHp(500, 3));
            Assert.AreEqual(500, SigmaRules.SplitHp(500, 3).Sum(), "nothing lost or gained");
            Assert.AreEqual(3, SigmaRules.SplitHp(2, 3).Sum(), "each copy has at least 1");
            Assert.AreEqual("120 + 95 + 60 = 275", SigmaRules.MergeText(new[] { 120, 95, 60 }), "THE SUM, adding its pieces");
            Vector2 c = SigmaRules.DriftCenter(Arena, new Vector2(20f, 10f));
            Assert.IsTrue(Arena.Contains(c));
            for (int i = 0; i < 3; i++)
            {
                Vector2 spot = SigmaRules.CopySpot(Arena, c, i, 3, 30f);
                Assert.IsTrue(Arena.Contains(spot));
            }
            Assert.That(SigmaRules.DriftRadius(0f), Is.EqualTo(SigmaRules.SplitRadius).Within(1e-3f), "they fly out");
            Assert.That(SigmaRules.DriftRadius(SigmaRules.DriftSeconds), Is.LessThan(SigmaRules.MergeRadius), "and drift back together");
            Assert.Less(SigmaRules.DriftRadius(SigmaRules.DriftSeconds * 0.7f), SigmaRules.DriftRadius(2f));
        }

        // ---------- The signature: Σ SHIFTs ----------

        [Test]
        public void TheSignature_PlucksARingDigit_NeverTheSameTwiceInARow()
        {
            var rng = new Random(8);
            int last = 0, before = 0;
            var seen = new HashSet<int>();
            for (int i = 0; i < 300; i++)
            {
                int d = SigmaRules.PickPower(rng, last, before);
                Assert.That(d, Is.InRange(1, 9), "a ring digit: 1-9, no 0");
                Assert.AreNotEqual(last, d);
                Assert.AreNotEqual(before, d);
                seen.Add(d);
                before = last;
                last = d;
            }
            Assert.AreEqual(9, seen.Count, "every power turns up");
            for (int i = 0; i < 100; i++)
            {
                int[] thrown = SigmaRules.ThrowDigits(rng, 5, 3);
                Assert.AreEqual(3, thrown.Length);
                Assert.IsFalse(thrown.Contains(5), "not the plucked one");
                Assert.AreEqual(3, thrown.Distinct().Count());
                Assert.IsTrue(thrown.All(t => t >= 1 && t <= 9));
            }
            Assert.AreEqual(2, SigmaRules.ThrowCount(1));
            Assert.AreEqual(3, SigmaRules.ThrowCount(3));
            Assert.AreEqual("BIG !", SigmaRules.PowerName(1));
            Assert.AreEqual("BIG (", SigmaRules.PowerName(9));
            Assert.AreEqual(9, SigmaRules.RingDigits, "the ring has no 0");
            Assert.AreEqual(1, SigmaRules.RingDigit(0));
            Assert.AreEqual(9, SigmaRules.RingDigit(8));
        }

        [Test]
        public void EveryMoveThatHurtsYou_HasAName_OnTheResultsScreen()
        {
            var labels = new HashSet<string>();
            foreach (SigmaMove m in System.Enum.GetValues(typeof(SigmaMove)))
            {
                DamageSource s = DamageSource.Of(m);
                Assert.IsTrue(s.IsSigma);
                Assert.AreEqual(s.Slot, DamageSource.FromSlot(s.Slot).Slot, "round trip");
                Assert.AreEqual(s.Label, DamageSource.FromSlot(s.Slot).Label);
                Assert.AreEqual("the sum", s.KindLabel);
                Assert.IsTrue(labels.Add(s.Label), $"{s.Label} is its own line");
                Assert.IsTrue(s.Label.All(ch => ch < 128), "ASCII");
            }
            CollectionAssert.IsSupersetOf(labels, new[] { "SWEEP", "TURRET", "HIGHLIGHT", "LINK BEAM", "BLADES", "DASH" });
            for (int d = 1; d <= 9; d++)
            {
                DamageSource p = DamageSource.OfSigmaPower(d);
                Assert.AreEqual(SigmaRules.PowerName(d), p.Label);
                Assert.AreEqual(p.Slot, DamageSource.FromSlot(p.Slot).Slot);
                Assert.IsTrue(labels.Add(p.Label));
                Assert.That(p.Slot, Is.LessThan(DamageSource.Slots));
            }
            Assert.IsTrue(DamageSource.Sigma.IsSigma);
            Assert.IsFalse(DamageSource.Summon.IsSigma, "its summons are their own line");
            var stats = new RunStats();
            stats.Took(DamageSource.Of(SigmaMove.Sweep), 20);
            stats.Took(DamageSource.OfSigmaPower(1), 26);
            stats.Took(DamageSource.Sigma, 10);
            Assert.AreEqual(3, stats.TakenBySource().Count, "each listed apart");
            foreach (int hit in new[] { SigmaRules.SweepDamage, SigmaRules.TurretDamage, SigmaRules.HighlightDamage, SigmaRules.LinkDamage })
                Assert.That(hit, Is.InRange(8, 30));
            // Milestone 19: BIG SWING hits for 36 (the beam sword is the big one).
            for (int d = 1; d <= 9; d++) Assert.That(SigmaRules.PowerDamage(d), Is.InRange(4, d == 1 ? 40 : 30));
        }

        // ---------- Summons (kept: 3 + 7 = 10) ----------

        [Test]
        public void Summons_AlwaysAddUpTo10_InTwoToFourDifferentDigits()
        {
            foreach (int[] sum in SigmaRules.AllSums)
            {
                Assert.AreEqual(SigmaRules.SumTarget, sum.Sum(), string.Join("+", sum));
                Assert.That(sum.Length, Is.InRange(2, 4));
                Assert.IsTrue(sum.All(d => d >= 1 && d <= 9));
                Assert.AreEqual(sum.Length, sum.Distinct().Count());
            }
            var rng = new Random(5);
            CollectionAssert.AreEqual(new[] { 3, 7 }, SigmaRules.Summons(rng, 4, 0), "the first is 3 + 7: the designer's favourite");
            for (int i = 1; i < 300; i++)
            {
                int room = 2 + i % 3;
                int[] s = SigmaRules.Summons(rng, room, i);
                Assert.AreEqual(10, s.Sum());
                Assert.That(s.Length, Is.InRange(2, room));
            }
            Assert.IsEmpty(SigmaRules.Summons(rng, 1, 3), "no room for two: none");
            Assert.AreEqual("3 + 7 = 10", SigmaRules.SumText(new[] { 3, 7 }));
        }

        [Test]
        public void SummonSpots_RingTheirCentre_BesideTheLineToYou()
        {
            for (int n = 2; n <= 4; n++)
            {
                var spots = Enumerable.Range(0, n).Select(i => SigmaRules.SummonOffset(i, n, Vector2.right)).ToList();
                Assert.IsTrue(spots.All(s => Mathf.Abs(s.magnitude - SigmaRules.SummonRadius) < 1e-3f));
                for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    Assert.That(Vector2.Distance(spots[i], spots[j]), Is.GreaterThan(2f), "spread out");
                Assert.IsFalse(spots.Any(s => Vector2.Angle(s, Vector2.right) < 20f), "none on the line to you");
            }
            for (int i = 0; i < 3; i++) Assert.IsTrue(Arena.Contains(SigmaRules.ThrowSpot(Arena, new Vector2(22f, 12f), Vector2.zero, i, 3)), "thrown digits land inside");
        }

        // ---------- Kept from milestone 7: the dash, blades, placement ----------

        [Test]
        public void Blades_TouchWhatTheyCross_NotWhatsBeyondOrInside()
        {
            Assert.IsTrue(SigmaRules.BladeTouches(Vector2.zero, 0f, 1.2f, 7f, 0.25f, new Vector2(4f, 0.3f), 0.35f));
            Assert.IsFalse(SigmaRules.BladeTouches(Vector2.zero, 0f, 1.2f, 7f, 0.25f, new Vector2(9f, 0f), 0.35f), "beyond its reach");
            Assert.IsFalse(SigmaRules.BladeTouches(Vector2.zero, 0f, 1.2f, 7f, 0.25f, new Vector2(4f, 2f), 0.35f), "beside it");
            Assert.IsFalse(SigmaRules.BladeTouches(Vector2.zero, 0f, 1.2f, 7f, 0.25f, new Vector2(-4f, 0f), 0.35f), "one-sided");
        }

        [Test]
        public void Dashes_EndInsideTheArena_AlongTheLine()
        {
            Vector2 from = new Vector2(-10f, 0f);
            Vector2 end = SigmaRules.DashEnd(Arena, from, Vector2.right);
            Assert.AreEqual(Arena.xMax - SigmaRules.DashMargin, end.x, 1e-3f);
            Assert.AreEqual(0f, end.y, 1e-3f);
            Vector2 diag = SigmaRules.DashEnd(Arena, Vector2.zero, new Vector2(1f, 1f));
            Assert.IsTrue(Arena.Contains(diag));
            Assert.AreEqual(diag.x, diag.y, 1e-3f, "along the line");
        }

        [Test]
        public void ItAppears_BesideYou_InsideTheArena_AtADistance()
        {
            foreach (Vector2 p in new[] { Vector2.zero, new Vector2(-20f, 10f), new Vector2(20f, -10f), new Vector2(-23f, -13f), new Vector2(8f, 12f), new Vector2(-3f, 0.5f) })
            {
                Vector2 at = SigmaRules.SpawnPoint(Arena, p);
                Assert.That(at.x, Is.InRange(Arena.xMin + SigmaRules.SpawnMargin - 1e-3f, Arena.xMax - SigmaRules.SpawnMargin + 1e-3f), $"player {p}");
                Assert.That(at.y, Is.InRange(Arena.yMin + SigmaRules.SpawnMargin - 1e-3f, Arena.yMax - SigmaRules.SpawnMargin + 1e-3f), $"player {p}");
                Assert.That(Vector2.Distance(at, p), Is.GreaterThanOrEqualTo(SigmaRules.SpawnDistance - 1e-3f), $"player {p}");
            }
            Assert.AreEqual(-1f, SigmaRules.FlankSide(Arena, Vector2.zero, -1f, 8f), "keeps its side");
            Assert.AreEqual(-1f, SigmaRules.FlankSide(Arena, new Vector2(18f, 0f), 1f, 8f), "no room on the right: flips");
        }

        // ---------- Scaling ----------

        [Test]
        public void Scaling_StoryIsLevel0_AndEachReturnIsTougherAndHarder()
        {
            SigmaScaling story = SigmaRules.ForLevel(0);
            Assert.AreEqual(SigmaScaling.Story.HpMul, story.HpMul);
            Assert.AreEqual(SigmaRules.BaseHp, SigmaRules.MaxHp(story));
            int lastHp = SigmaRules.MaxHp(story);
            float lastPower = story.Power;
            for (int level = 1; level <= 6; level++)
            {
                SigmaScaling s = SigmaRules.ForLevel(level);
                Assert.AreEqual(level, s.Level);
                Assert.That(SigmaRules.MaxHp(s), Is.GreaterThan(lastHp), $"level {level} HP");
                Assert.That(s.Power, Is.GreaterThan(lastPower), $"level {level} power");
                Assert.That(SigmaRules.Damage(SigmaRules.SweepDamage, s.Power), Is.GreaterThanOrEqualTo(SigmaRules.SweepDamage));
                Assert.That(SigmaRules.PatternRate(s.Power), Is.GreaterThan(1f));
                Assert.That(SigmaRules.SummonHpMultiplier(s), Is.GreaterThan(SigmaRules.SummonHpMultiplier(story)));
                Assert.That(SigmaRules.DarkKeyHp(level), Is.GreaterThan(SigmaRules.DarkKeyHp(level - 1)));
                Assert.That(SigmaRules.TurretHp(level), Is.GreaterThan(SigmaRules.TurretHp(level - 1)));
                lastHp = SigmaRules.MaxHp(s);
                lastPower = s.Power;
            }
            Assert.AreEqual(1.4f, SigmaRules.ForLevel(1).HpMul, 1e-4f, "a gentle first return");
            Assert.AreEqual(EnemyAffix.None, SigmaRules.AffixesAtSpawn(1));
            Assert.AreEqual(EnemyAffix.Armored, SigmaRules.AffixesAtSpawn(2));
            Assert.AreEqual(EnemyAffix.Swift, SigmaRules.EnragedAffix, "enraged from phase 3: faster at everything");
            Assert.AreEqual(3, SigmaRules.EnragedFrom);
        }

        // ---------- Crowd control on a boss ----------

        [Test]
        public void Resilient_FreezeIsAHeavySlow_NotAStun()
        {
            var boss = new StatusState { Resilient = true };
            Assert.IsTrue(boss.Chill(StatusRules.FreezeStacks));
            Assert.IsTrue(boss.Frozen);
            Assert.IsTrue(boss.CanAct, "a boss keeps acting while frozen");
            Assert.AreEqual(StatusRules.ResilientFrozenSpeed, boss.SpeedMul, 1e-4f);

            var number = new StatusState();
            Assert.IsTrue(number.Chill(StatusRules.FreezeStacks));
            Assert.IsFalse(number.CanAct, "a number is stopped");
        }

        [Test]
        public void Resilient_RefreezesOnlyAfterALongGrace()
        {
            var boss = new StatusState { Resilient = true };
            boss.Chill(StatusRules.FreezeStacks);
            StatusTick t = boss.Tick(StatusRules.FreezeSeconds);
            Assert.IsTrue(t.Thawed);
            Assert.IsFalse(boss.Chill(StatusRules.FreezeStacks), "no refreeze in the grace");
            boss.Tick(StatusRules.ResilientFreezeGrace + StatusRules.FreezeGrace);
            Assert.IsTrue(boss.Chill(StatusRules.FreezeStacks), "after the long grace it can freeze again");
        }
    }
}
