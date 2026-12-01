using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameOff.Game.Core;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 14: the hidden tech tree (docs/TECH_TREE.md), bombs behind Ctrl+Alt+Del and its branch, the dash cards, Shift
    /// Lock's CAPS time, combos that carry only their signature, and the codex's discoveries.
    /// </summary>
    public class TechTreeTests
    {
        private static IReadOnlyList<UpgradeDef> All => UpgradeCatalog.All;
        private static readonly string[] OInnate = { "carriage_return" };

        private static DraftContext Ctx(UpgradeFor letter, params string[] ids)
        {
            var stacks = new Dictionary<string, int>();
            foreach (string id in ids) stacks[id] = stacks.TryGetValue(id, out int n) ? n + 1 : 1;
            return new DraftContext(stacks, ids.Length, letter, letter == UpgradeFor.Roller ? OInnate : null);
        }

        // ---------- The tree ----------


        [Test]
        public void ShockwaveBuild_IsOfferedTheBombUnlockMoreOften()
        {
            UpgradeDef bombs = UpgradeCatalog.Get(UpgradeDraft.BombUnlockId);
            int plain = UpgradeDraft.CardWeight(bombs, Ctx(UpgradeFor.Shooter, "bold"), All);
            int ripple = UpgradeDraft.CardWeight(bombs, Ctx(UpgradeFor.Shooter, "carriage_return"), All);
            Assert.AreEqual(plain + UpgradeDraft.BombForRippleWeight, ripple);
        }

        [Test]
        public void PullQuote_IsTheOsOnly_AndSwitchesThePullOn()
        {
            UpgradeDef pull = UpgradeCatalog.Get("pull_quote");
            Assert.AreEqual(UpgradeFor.Roller, pull.For);
            var st = new PlayerStats();
            pull.Apply(st, 1);
            Assert.IsTrue(st.PullQuote);
        }
        [Test]
        public void EveryGate_NamesRealCards_WithoutLoops_AndEveryFamilyGateHasRootsToCount()
        {
            foreach (UpgradeDef d in All)
            {
                foreach (string id in d.Requires.Concat(d.RequiresAny))
                {
                    Assert.IsTrue(UpgradeCatalog.TryGet(id, out UpgradeDef root), $"{d.Id} waits for '{id}'");
                    Assert.IsFalse(root.IsCombo, $"{d.Id}: a combo can't be a root");
                    Assert.AreNotEqual(d.Id, id, d.Id);
                }
                // No loops: following the named roots always ends at a root.
                Assert.IsFalse(Loops(d, new HashSet<string>()), $"{d.Id}: the tree loops back on itself");
                if (d.NeedPicks > 0)
                    Assert.IsTrue(All.Any(r => !r.IsGated && !r.IsCombo && UpgradeFamilies.Of(r) == d.NeedFamily),
                        $"{d.Id} counts {d.NeedFamily} picks: that family needs roots");
            }
        }

        private static bool Loops(UpgradeDef d, HashSet<string> path)
        {
            if (!path.Add(d.Id)) return true;
            foreach (string id in d.Requires.Concat(d.RequiresAny))
                if (Loops(UpgradeCatalog.Get(id), path)) return true;
            path.Remove(d.Id);
            return false;
        }

        [Test]
        public void EveryFamily_KeepsAFewRoots_AndMostDeeperCardsWait()
        {
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                var byFamily = All.Where(d => !d.IsCombo && UpgradeDraft.FitsCharacter(d, letter)).GroupBy(UpgradeFamilies.Of);
                foreach (IGrouping<UpgradeFamily, UpgradeDef> g in byFamily)
                {
                    int roots = g.Count(d => !d.IsGated), commonRoots = g.Count(d => !d.IsGated && d.Tier == 1 && d.FromWave == 0); // affix counters wait for their wave instead
                    Assert.That(roots, Is.GreaterThanOrEqualTo(1), $"{letter} {g.Key}: something to start it");
                    if (g.Count() >= 6)
                        Assert.That(commonRoots, Is.InRange(1, Math.Max(3, g.Count() / 2)), $"{letter} {g.Key}: a few roots ({commonRoots} of {g.Count()})");
                }
            }
            int gated = All.Count(d => !d.IsCombo && d.IsGated);
            Assert.That(gated, Is.GreaterThanOrEqualTo(40), "a real tree: most deeper cards wait for their roots");
            foreach (UpgradeDef epic in All.Where(d => d.Tier == 3))
                Assert.IsTrue(epic.IsGated, $"{epic.Id}: every epic sits deeper in the tree");
        }

        [Test]
        public void ADeepCard_IsNeverOffered_WithoutItsRoots()
        {
            UpgradeDef press = UpgradeCatalog.Get("printing_press");
            var filler = new[] { "bold", "leading", "italic", "em_space" };
            Assert.IsFalse(UpgradeDraft.IsEligible(press, Ctx(UpgradeFor.Shooter, filler), All), "four picks, but no Ctrl+V");
            Assert.IsFalse(UpgradeDraft.IsEligible(press, Ctx(UpgradeFor.Shooter, "ctrl_c", "bold", "leading"), All), "Ctrl+C alone isn't enough");
            Assert.IsTrue(UpgradeDraft.IsEligible(press, Ctx(UpgradeFor.Shooter, "ctrl_c", "ctrl_v", "bold"), All), "copy, paste, print");
            Assert.IsTrue(UpgradeDraft.IsNextStep(press, Ctx(UpgradeFor.Shooter, "ctrl_c", "ctrl_v")));

            UpgradeDef paragraph = UpgradeCatalog.Get("paragraph");
            Assert.IsFalse(UpgradeDraft.IsEligible(paragraph, Ctx(UpgradeFor.Shooter, "sticky_keys", "bold"), All), "one SHIFT pick");
            Assert.IsTrue(UpgradeDraft.IsEligible(paragraph, Ctx(UpgradeFor.Shooter, "sticky_keys", "sticky_keys"), All), "two (stacks count)");
            Assert.IsTrue(UpgradeDraft.IsEligible(paragraph, Ctx(UpgradeFor.Shooter, "sticky_keys", "all_caps"), All));
            Assert.IsFalse(UpgradeDraft.IsNextStep(paragraph, Ctx(UpgradeFor.Shooter, "sticky_keys", "all_caps")),
                "a family count opens it, but it isn't anyone's next step");

            // A gate on any one of several cards (the catalog helper; a made-up card).
            UpgradeDef either = new UpgradeDef("either_test", "Either", "test", 1, UpgradeTag.Damage, (s, _) => { }).AfterAny("bold", "italic");
            var pool = new List<UpgradeDef>(All) { either };
            Assert.IsFalse(UpgradeDraft.IsEligible(either, Ctx(UpgradeFor.Shooter, "leading"), pool));
            Assert.IsTrue(UpgradeDraft.IsEligible(either, Ctx(UpgradeFor.Shooter, "italic"), pool));
            Assert.IsTrue(UpgradeDraft.IsNextStep(either, Ctx(UpgradeFor.Shooter, "italic")));
        }

        [Test]
        public void TheThirdStepOfAPath_IsDealt_OnTheScreenRightAfterItsSecond_ThenBackToItsWeight()
        {
            // Milestone 18: Ctrl+C → Ctrl+V → Printing Press, Backspace → Cross-Reference → Chain Letter, Ctrl+Alt+Del →
            // Bigger Pockets or Letter Bomb → Autosave.
            (UpgradeFor letter, string[] path)[] paths =
            {
                (UpgradeFor.Shooter, new[] { "ctrl_c", "ctrl_v", "printing_press" }),
                (UpgradeFor.Shooter, new[] { "backspace", "cross_reference", "chain_letter" }),
                (UpgradeFor.Shooter, new[] { "ctrl_alt_del", "bigger_pockets", "autosave" }),
                (UpgradeFor.Roller, new[] { "ctrl_alt_del", "letter_bomb", "autosave" }),
            };
            foreach ((UpgradeFor letter, string[] path) in paths)
            {
                UpgradeDef third = UpgradeCatalog.Get(path[2]);
                for (int seed = 0; seed < 40; seed++)
                {
                    var run = new RunUpgrades();
                    run.Take(UpgradeCatalog.Get(path[0]));
                    run.Take(UpgradeCatalog.Get("bold"));
                    run.Take(UpgradeCatalog.Get(path[1]));
                    string[] innate = letter == UpgradeFor.Roller ? OInnate : null;
                    DraftContext ctx = run.Context(letter, innate, 5);
                    Assert.AreEqual(path[1], ctx.LastPick);
                    Assert.IsTrue(UpgradeDraft.FinishesPath(third, ctx, All), $"{path[2]} finishes {path[0]} → {path[1]}");
                    List<UpgradeDef> offer = UpgradeDraft.Offer(All, ctx, new Random(seed), UpgradeDraft.DefaultCount, null, UpgradeCatalog.Fallbacks);
                    Assert.AreEqual(3, offer.Count);
                    CollectionAssert.Contains(offer, third, $"{letter} seed {seed}: the screen after {path[1]} deals {path[2]}");
                    // Kept through a reroll, as a combo is.
                    CollectionAssert.Contains(UpgradeDraft.Offer(All, ctx, new Random(seed + 1000), UpgradeDraft.DefaultCount, offer,
                        UpgradeCatalog.Fallbacks), third, "a reroll keeps it");
                    // Pass on it: the next screen is back to its weight (another pick came in between).
                    run.Take(UpgradeCatalog.Get("leading"));
                    Assert.IsFalse(UpgradeDraft.FinishesPath(third, run.Context(letter, innate, 6), All));
                }
            }
            // Only a third step: the second step after its root isn't guaranteed, nor is a two-card path's next card.
            var two = new RunUpgrades();
            two.Take(UpgradeCatalog.Get("ctrl_c"));
            Assert.IsFalse(UpgradeDraft.FinishesPath(UpgradeCatalog.Get("ctrl_v"), two.Context(UpgradeFor.Shooter), All));
            var o = new RunUpgrades();
            o.Take(UpgradeCatalog.Get("full_stop"));
            Assert.IsFalse(UpgradeDraft.FinishesPath(UpgradeCatalog.Get("heavy_metal"), o.Context(UpgradeFor.Roller, OInnate), All));
        }

        [Test]
        public void TheO_HasItsOwnCards_ASwash_ATab_AndDotLeadersAfterTheSwash()
        {
            // Milestone 18 (playtest: "are there powerups that only work for the O?"): three O-only cards, in the O's family.
            foreach (string id in new[] { "swash", "tab", "dot_leader" })
            {
                UpgradeDef d = UpgradeCatalog.Get(id);
                Assert.AreEqual(UpgradeFor.Roller, d.For, id);
                Assert.AreEqual(UpgradeFamily.Roller, UpgradeFamilies.Of(d), id);
                Assert.IsFalse(UpgradeDraft.FitsCharacter(d, UpgradeFor.Shooter), $"{id}: never dealt to the A");
                Assert.That(d.Description.Length, Is.LessThanOrEqualTo(80), id);
            }
            var s = new PlayerStats();
            UpgradeCatalog.Get("swash").Apply(s, 1);
            UpgradeCatalog.Get("tab").Apply(s, 1);
            UpgradeCatalog.Get("dot_leader").Apply(s, 1);
            Assert.AreEqual(1, s.SwashLevel);
            Assert.AreEqual(1, s.TabLevel);
            Assert.AreEqual(1, s.DotLeaderLevel);
            // Tab is a ram card: a root, and a way into the O's ram combos without Full Stop.
            UpgradeDef tab = UpgradeCatalog.Get("tab");
            Assert.IsFalse(tab.IsGated);
            Assert.IsTrue((tab.Tags & UpgradeTag.Ram) != 0);
            DraftContext withTab = Ctx(UpgradeFor.Roller, "tab", "headline");
            Assert.IsTrue(UpgradeDraft.IsEligible(UpgradeCatalog.Get("wrecking_ball"), withTab, All), "Size + Ram");
            // The dots come after the swash (the streak breaks up into dots).
            UpgradeDef dots = UpgradeCatalog.Get("dot_leader");
            Assert.IsFalse(UpgradeDraft.IsEligible(dots, Ctx(UpgradeFor.Roller, "bold", "leading"), All));
            Assert.IsTrue(UpgradeDraft.IsEligible(dots, Ctx(UpgradeFor.Roller, "swash", "leading"), All));
            Assert.IsTrue(UpgradeDraft.IsNextStep(dots, Ctx(UpgradeFor.Roller, "swash")));
            // The numbers: longer at level 2, harder at level 2, one more dot a level.
            Assert.AreEqual(0f, RollerRules.SwashSeconds(0));
            Assert.Greater(RollerRules.SwashSeconds(2), RollerRules.SwashSeconds(1));
            Assert.Greater(RollerRules.TabShare(2), RollerRules.TabShare(1));
            Assert.Greater(RollerRules.TabStunSeconds(2), RollerRules.TabStunSeconds(1));
            Assert.AreEqual(4, RollerRules.DotsPerLaunch(1));
            Assert.AreEqual(5, RollerRules.DotsPerLaunch(2));
            Assert.AreEqual(0, RollerRules.DotsPerLaunch(0));
            Assert.Greater(RollerRules.TabShove, 10f, "far harder than a shot's shove");
        }

        [TestCase(UpgradeFor.Shooter)]
        [TestCase(UpgradeFor.Roller)]
        public void RandomRuns_NeverSeeACardBeforeItsRoots_AndEveryScreenHasThreeCards(UpgradeFor letter)
        {
            int offers = 0, gatedOffered = 0;
            for (int seed = 0; seed < 150; seed++)
            {
                var run = new RunUpgrades();
                var rng = new Random(seed);
                for (int screen = 0; screen < 14; screen++)
                {
                    DraftContext ctx = run.Context(letter, letter == UpgradeFor.Roller ? OInnate : null, screen + 2);
                    List<UpgradeDef> offer = UpgradeDraft.Offer(All, ctx, rng, UpgradeDraft.DefaultCount, null, UpgradeCatalog.Fallbacks);
                    Assert.AreEqual(3, offer.Count, $"{letter} seed {seed} screen {screen}: three cards, always");
                    Assert.AreEqual(3, offer.Distinct().Count());
                    foreach (UpgradeDef d in offer)
                    {
                        if (d.IsFallback) continue;
                        Assert.IsTrue(UpgradeDraft.RequirementsMet(d, ctx), $"{d.Id} offered before its roots (seed {seed})");
                        if (d.IsGated) gatedOffered++;
                    }
                    offers++;
                    // A reroll keeps to the tree as well.
                    foreach (UpgradeDef d in UpgradeDraft.Offer(All, ctx, rng, UpgradeDraft.DefaultCount, offer, UpgradeCatalog.Fallbacks))
                        if (!d.IsFallback) Assert.IsTrue(UpgradeDraft.RequirementsMet(d, ctx), $"{d.Id} rerolled in before its roots");
                    UpgradeDef pick = offer.Find(c => c.IsCombo) ?? offer[rng.Next(offer.Count)];
                    run.Take(pick);
                }
            }
            Assert.Greater(gatedOffered, offers / 4, "deeper cards do turn up once their roots are in");
        }

        [Test]
        public void TheFirstScreen_IsRootsOnly()
        {
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
                for (int seed = 0; seed < 60; seed++)
                {
                    DraftContext ctx = new RunUpgrades().Context(letter, letter == UpgradeFor.Roller ? OInnate : null, 2);
                    foreach (UpgradeDef d in UpgradeDraft.Offer(All, ctx, new Random(seed)))
                        Assert.IsTrue(!d.IsGated || d.Requires.All(r => ctx.Innate.Contains(r)) && d.NeedPicks == 0,
                            $"{letter}: {d.Id} on the first screen");
                }
        }

        [Test]
        public void NothingOnACard_SaysWhatItUnlocks()
        {
            foreach (UpgradeDef d in All)
            {
                string text = (d.Name + " " + d.Description + " " + UpgradeText.Short(d)).ToLowerInvariant();
                foreach (string word in new[] { "unlocks ", "requires", "opens ", "tree" })
                    if (d.Id != "ctrl_alt_del" || word != "unlocks ") // bombs themselves are what it unlocks
                        StringAssert.DoesNotContain(word, text, $"{d.Id} hints at the tree");
            }
        }

        // ---------- Bombs ----------

        [Test]
        public void Bombs_AreLocked_UntilCtrlAltDel_AndEveryBombCardWaitsForIt()
        {
            Assert.IsFalse(new PlayerStats().BombsUnlocked, "a run starts without bombs");
            Assert.AreEqual(0, new Loadout().Bombs);
            Assert.AreEqual(2, Loadout.UnlockBombs, "the root's +2 bombs now");

            UpgradeDef root = UpgradeCatalog.Get("ctrl_alt_del");
            Assert.AreEqual(1, root.Tier);
            Assert.IsFalse(root.IsGated, "a root anyone can draw");
            Assert.AreEqual(UpgradeFamily.Gear, UpgradeFamilies.Of(root));
            var s = new PlayerStats();
            root.Apply(s, 1);
            Assert.IsTrue(s.BombsUnlocked);

            List<UpgradeDef> branch = All.Where(d => !d.IsCombo && d.HasTag(UpgradeTag.Bomb) && d != root).ToList();
            Assert.That(branch.Count, Is.InRange(4, 6), "a real avenue of bomb cards: " + string.Join(", ", branch.Select(b => b.Id)));
            foreach (UpgradeDef d in branch)
            {
                Assert.IsTrue(LabRules.WithRequirements(d).Contains(root), $"{d.Id} sits under Ctrl+Alt+Del");
                Assert.IsFalse(UpgradeDraft.IsEligible(d, Ctx(UpgradeFor.Shooter, "bold", "leading", "italic", "outline"), All), $"{d.Id} before the root");
                var t = new PlayerStats();
                d.Apply(t, 1);
                Assert.IsTrue(t.BombsUnlocked, $"{d.Id} unlocks bombs on its own too (the LAB switches cards on alone)");
            }
            Assert.IsTrue(UpgradeDraft.IsEligible(UpgradeCatalog.Get("bigger_pockets"), Ctx(UpgradeFor.Shooter, "ctrl_alt_del"), All));
            Assert.IsTrue(UpgradeDraft.IsEligible(UpgradeCatalog.Get("letter_bomb"), Ctx(UpgradeFor.Shooter, "ctrl_alt_del", "bold"), All));
            Assert.IsTrue(UpgradeDraft.IsEligible(UpgradeCatalog.Get("autosave"), Ctx(UpgradeFor.Shooter, "ctrl_alt_del", "bigger_pockets"), All));
            Assert.IsTrue(UpgradeDraft.IsEligible(UpgradeCatalog.Get("autosave"), Ctx(UpgradeFor.Shooter, "ctrl_alt_del", "letter_bomb"), All));
            Assert.IsFalse(UpgradeDraft.IsEligible(UpgradeCatalog.Get("autosave"), Ctx(UpgradeFor.Shooter, "ctrl_alt_del", "bold"), All), "a step deeper");
            // The bomb combos come through the root too.
            Assert.IsTrue(UpgradeDraft.IsEligible(UpgradeCatalog.Get("shift_4"), Ctx(UpgradeFor.Shooter, "ctrl_alt_del", "royalties"), All));

            // Letter Bomb and Autosave stack.
            var lb = new RunUpgrades();
            lb.Take(UpgradeCatalog.Get("letter_bomb"));
            Assert.AreEqual(4, lb.Stats.LetterBombs);
            lb.Take(UpgradeCatalog.Get("letter_bomb"));
            Assert.AreEqual(6, lb.Stats.LetterBombs);
            var au = new RunUpgrades();
            au.Take(UpgradeCatalog.Get("autosave"));
            Assert.AreEqual(25f, au.Stats.BombRechargeSeconds);
            au.Take(UpgradeCatalog.Get("autosave"));
            Assert.AreEqual(15f, au.Stats.BombRechargeSeconds);

            // The LAB's rebuilds (no root in the build any more: locked again).
            var run = new RunUpgrades();
            run.Take(root);
            Assert.IsTrue(run.Stats.BombsUnlocked);
            run.SetStacks(root, 0);
            Assert.IsFalse(run.Stats.BombsUnlocked);
            var a = new BuildBasics { Shooter = true, BaseDamage = 1f, BaseShots = 1, BaseInterval = 0.11f, MaxHp = 100 };
            Assert.AreEqual("BOMBS - -> 3", UpgradePreview.Line(UpgradePreview.Changes(new PlayerStats(), root, 1, a)));
        }

        // ---------- The dash cards ----------

        [Test]
        public void EveryDashCard_WorksThroughSpaceBar_AndEachFeelsDifferent()
        {
            Assert.IsFalse(UpgradeCatalog.TryGet("hyphen", out _), "Hyphenate stays the split card (hyphenation, not a dash)");
            foreach (string id in new[] { "em_dash", "en_dash" })
            {
                UpgradeDef d = UpgradeCatalog.Get(id);
                CollectionAssert.Contains(d.Requires, "space_bar", $"{id}: there's no dash without Space Bar");
                Assert.IsTrue(d.HasTag(UpgradeTag.Dash), id);
                Assert.AreEqual(UpgradeFor.Any, d.For, $"{id}: the O can dash too");
            }
            var em = new PlayerStats { DashLevel = 1 };
            UpgradeCatalog.Get("em_dash").Apply(em, 1);
            Assert.AreEqual(0f, em.Knockback, "Em Dash no longer pushes with every shot");
            Assert.AreEqual(1, em.EmDash);
            Assert.That(TypingRules.DashDistanceFor(1), Is.EqualTo(TypingRules.DashDistance * 1.4f).Within(1e-3f), "an em longer");
            Assert.That(TypingRules.EmDashHits(1), Is.GreaterThan(1f));
            Assert.That(TypingRules.EmDashShove(2), Is.GreaterThan(TypingRules.EmDashShove(1)));
            // Bowled to the side it stood on, and a little ahead.
            Vector2 left = TypingRules.EmDashFling(Vector2.right, new Vector2(0f, 1f));
            Vector2 right = TypingRules.EmDashFling(Vector2.right, new Vector2(0f, -1f));
            Assert.Greater(left.y, 0.5f);
            Assert.Less(right.y, -0.5f);
            Assert.Greater(left.x, 0f);

            var en = new PlayerStats { DashLevel = 1 };
            UpgradeCatalog.Get("en_dash").Apply(en, 1);
            Assert.AreEqual(2, TypingRules.DashCharges(en.ExtraDashes), "two dashes in a row");
            Assert.AreEqual(1, TypingRules.DashCharges(0));
            Assert.AreEqual(TypingRules.DashDistance, TypingRules.DashDistanceFor(0), 1e-4f, "the same length as Space Bar's");

            UpgradeDef morse = UpgradeCatalog.Get("morse_code");
            Assert.IsTrue(morse.Recipe.Parts.Any(p => p.Tag == UpgradeTag.Dash), "Morse Code's dash is the dash");
            Assert.IsFalse(UpgradeDraft.IsEligible(morse, Ctx(UpgradeFor.Shooter, "autorepeat", "ellipsis", "exclamation"), All), "crits aren't a dash");
            Assert.IsTrue(UpgradeDraft.IsEligible(morse, Ctx(UpgradeFor.Shooter, "autorepeat", "ellipsis", "space_bar"), All));
        }

        // ---------- Shift Lock: CAPS time from keys ----------

        [Test]
        public void ShiftLock_KeysInCapsLockAddTime_MoreWithStacks_AndCapsForeverIsSomethingElse()
        {
            UpgradeDef shiftLock = UpgradeCatalog.Get("shift_lock");
            Assert.AreEqual(UpgradeFamily.Shift, UpgradeFamilies.Of(shiftLock));
            Assert.IsTrue(shiftLock.HasTag(UpgradeTag.Caps), "it counts as a Caps part");
            CollectionAssert.Contains(shiftLock.Requires, "all_caps");
            var run = new RunUpgrades();
            Assert.AreEqual(0f, run.Stats.CapsKeySeconds, "without it, keys can't be taken in CAPS LOCK");
            run.Take(shiftLock);
            Assert.AreEqual(0.4f, run.Stats.CapsKeySeconds, 1e-5f, "+0.4 s a key");
            run.Take(shiftLock);
            Assert.AreEqual(0.7f, run.Stats.CapsKeySeconds, 1e-5f);
            run.Take(shiftLock);
            Assert.AreEqual(1.0f, run.Stats.CapsKeySeconds, 1e-5f, "a second a key at three");
            Assert.IsFalse(run.Take(shiftLock), "three at most");

            UpgradeDef caps = UpgradeCatalog.Get("caps_forever");
            Assert.IsTrue(caps.Recipe.Parts.Any(p => p.Id == "run_on"), "Caps Forever is kills (Run-On), not keys");
            Assert.IsFalse(caps.Recipe.Parts.Any(p => p.Id == "autocomplete"));
            var s = new PlayerStats();
            caps.Apply(s, 1);
            Assert.AreEqual(0f, s.CapsKeySeconds, "the keys are Shift Lock's");
            Assert.IsTrue(UpgradeDraft.IsEligible(caps, Ctx(UpgradeFor.Shooter, "all_caps", "shift_lock", "run_on"), All));
        }

        // ---------- Combos: the signature only ----------

        private static readonly FieldInfo[] StatFields = typeof(PlayerStats).GetFields(BindingFlags.Instance | BindingFlags.Public);

        [Test]
        public void EveryCombo_AddsItsSignatureOnly_NoStatBundle()
        {
            var fresh = new PlayerStats();
            foreach (UpgradeDef c in All.Where(d => d.IsCombo))
            {
                var s = new PlayerStats();
                c.Apply(s, 1);
                Assert.AreEqual(c.ComboFlag, s.Combos, $"{c.Id} sets its own flag");
                foreach (FieldInfo f in StatFields)
                {
                    if (f.Name == nameof(PlayerStats.Combos)) continue;
                    Assert.AreEqual(f.GetValue(fresh), f.GetValue(s), $"{c.Id} changes {f.Name}: a combo's power comes from its parts");
                }
                // Applied on top of a real build, it still adds nothing but the flag.
                var build = new RunUpgrades();
                foreach (UpgradeDef d in LabRules.Ingredients(c, c.For == UpgradeFor.Roller ? UpgradeFor.Roller : c.For == UpgradeFor.Turret ? UpgradeFor.Turret : UpgradeFor.Shooter,
                             c.For == UpgradeFor.Roller ? OInnate : null))
                    if (!d.IsCombo) build.Take(d);
                PlayerStats before = build.Stats.Clone();
                build.Take(c);
                foreach (FieldInfo f in StatFields)
                    if (f.Name != nameof(PlayerStats.Combos))
                        Assert.AreEqual(f.GetValue(before), f.GetValue(build.Stats), $"{c.Id} on its build changes {f.Name}");
                Assert.That(c.Description.Length, Is.LessThanOrEqualTo(80), c.Id);
            }
        }

        // ---------- The codex's discoveries ----------

        [Test]
        public void Discoveries_PersistInTheRecordStore_AndSurviveARecordsReset()
        {
            var store = new MemoryRecordStore();
            Records.Store = store;
            try
            {
                Assert.IsFalse(Discoveries.Found("bold"));
                Assert.IsTrue(Discoveries.Discover("bold"), "the first pick finds it");
                Assert.IsFalse(Discoveries.Discover("bold"), "once");
                Assert.IsTrue(Discoveries.Found("bold"));
                Assert.IsTrue(store.HasKey("gameoff.codex.bold"), "kept in the store beside the records");
                Assert.That(store.Saves, Is.GreaterThan(0), "and saved");
                Assert.IsFalse(Discoveries.Discover("no_such_card"));
                Assert.IsFalse(Discoveries.Discover(null));
                Assert.IsTrue(Discoveries.Discover("firestorm"), "combos too");

                // A new session reading the same saves (the store is checked and migrated again): still there.
                Records.Store = store;
                Assert.IsTrue(Discoveries.Found("bold"));
                Assert.IsTrue(Discoveries.Found("firestorm"));
                Records.ResetAll();
                Assert.IsTrue(Discoveries.Found("bold"), "RESET RECORDS keeps the codex");
                Assert.AreEqual(2, Discoveries.Count(All));

                Discoveries.ResetAll();
                Assert.IsFalse(Discoveries.Found("bold"));
                Assert.AreEqual(0, Discoveries.Count(All));
            }
            finally
            {
                Records.Store = null;
            }
        }
    }
}
