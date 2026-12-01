using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GameOff.Game.Core;

namespace GameOff.Game.Editor
{
    /// <summary>
    /// Plays the between-waves draft on its own (no scene): thousands of seeded runs of N picks with a simple picking
    /// policy, to see how often rares, epics and combos show up and get taken. Used by the EditMode balance tests and
    /// for tuning (call <see cref="Report"/> or <see cref="ProbeReport"/> from <c>unity command script eval</c>).
    /// Drafts lead into the wave after the one just cleared (draft k → wave k + 1), so the affix counters (from wave 4) are
    /// held back as in a real run.
    /// </summary>
    public static class DraftSimulator
    {
        public enum Policy
        {
            /// <summary>Any card, at random (a combo whenever one is offered, like the bot and most players).</summary>
            Random,
            /// <summary>A combo when offered, else a card that completes or advances one, else at random.</summary>
            ComboSeeker,
        }

        public sealed class Stats
        {
            public int Runs;
            public double CombosOwned;     // average per run
            public double RunsWithCombo;   // fraction of runs that took at least one combo
            public double RunsOfferedCombo;
            public double RaresSeen, EpicsSeen, CombosSeen; // average cards shown per run
            public double FirstComboPick;  // average pick number of the first combo (runs that got one)
            public double EpicUnlockedScreens; // average screens per run where some epic was eligible
            public readonly Dictionary<string, int> ComboTaken = new Dictionary<string, int>();

            public override string ToString() =>
                $"runs {Runs}: combos owned {CombosOwned:0.00}/run, >=1 combo {RunsWithCombo:P0} (offered {RunsOfferedCombo:P0}), " +
                $"first at pick {FirstComboPick:0.0}; seen/run: rare {RaresSeen:0.0}, epic {EpicsSeen:0.0} (unlocked on {EpicUnlockedScreens:0.0} screens), combo {CombosSeen:0.0}";
        }

        /// <summary>Simulates <paramref name="runs"/> runs of <paramref name="picks"/> drafts each for one letter.</summary>
        public static Stats Simulate(UpgradeFor letter, int runs, int picks, Policy policy, int seed = 1)
        {
            IReadOnlyList<UpgradeDef> pool = UpgradeCatalog.All;
            string[] innate = Innate(letter);
            var stats = new Stats { Runs = runs };
            int withCombo = 0, offered = 0, firstSum = 0;
            long owned = 0, rares = 0, epics = 0, combos = 0, epicScreens = 0;
            for (int r = 0; r < runs; r++)
            {
                var run = new RunUpgrades();
                var draftRng = new Random(seed * 7919 + r);
                var pickRng = new Random(seed * 104729 + r * 31 + 5);
                int first = 0;
                bool sawCombo = false;
                for (int p = 0; p < picks; p++)
                {
                    DraftContext ctx = run.Context(letter, innate, p + 2);
                    if (UpgradeDraft.Eligible(pool, ctx).Any(d => d.Tier == 3)) epicScreens++;
                    List<UpgradeDef> offer = UpgradeDraft.Offer(pool, ctx, draftRng);
                    if (offer.Count == 0) break;
                    foreach (UpgradeDef d in offer)
                    {
                        if (d.Tier == 2) rares++;
                        else if (d.Tier == 3) epics++;
                        else if (d.Tier == 4) { combos++; sawCombo = true; }
                    }
                    UpgradeDef pick = Choose(offer, ctx, pool, policy, pickRng);
                    run.Take(pick);
                    if (pick.IsCombo)
                    {
                        owned++;
                        if (first == 0) first = p + 1;
                        stats.ComboTaken.TryGetValue(pick.Id, out int n);
                        stats.ComboTaken[pick.Id] = n + 1;
                    }
                }
                if (first > 0) { withCombo++; firstSum += first; }
                if (sawCombo) offered++;
            }
            stats.CombosOwned = owned / (double)runs;
            stats.RunsWithCombo = withCombo / (double)runs;
            stats.RunsOfferedCombo = offered / (double)runs;
            stats.RaresSeen = rares / (double)runs;
            stats.EpicsSeen = epics / (double)runs;
            stats.CombosSeen = combos / (double)runs;
            stats.EpicUnlockedScreens = epicScreens / (double)runs;
            stats.FirstComboPick = withCombo > 0 ? firstSum / (double)withCombo : 0;
            return stats;
        }

        private static string[] Innate(UpgradeFor letter) =>
            letter == UpgradeFor.Roller ? new[] { "carriage_return" } : Array.Empty<string>();

        private static UpgradeDef Choose(List<UpgradeDef> offer, DraftContext ctx, IReadOnlyList<UpgradeDef> pool, Policy policy, Random rng)
        {
            if (policy == Policy.ComboSeeker)
            {
                UpgradeDef combo = offer.FirstOrDefault(d => d.IsCombo);
                if (combo != null) return combo;
                UpgradeDef best = null;
                int bestScore = 0;
                foreach (UpgradeDef d in offer)
                {
                    List<ComboHint> hints = ComboRules.HintsFor(d, ctx, pool);
                    int score = hints.Count == 0 ? 0 : hints.Any(h => h.Completes) ? 2 : 1;
                    if (score > bestScore) { best = d; bestScore = score; }
                }
                if (best != null) return best;
            }
            else
            {
                // Random players (and the bot) still take a gold card when they see one.
                UpgradeDef combo = offer.FirstOrDefault(d => d.IsCombo);
                if (combo != null) return combo;
            }
            return offer[rng.Next(offer.Count)];
        }

        // ---------------- The deep-path probe (milestone 18) ----------------

        /// <summary>A three-card path's numbers for a player who walks it on purpose (<see cref="PathProbe"/>).</summary>
        public sealed class PathResult
        {
            public string Deep;
            public UpgradeFor Letter;
            public int Runs, Drafts;
            /// <summary>Runs that owned the path's second step before the last screen (so the third could still turn up).</summary>
            public int SecondOwned;
            /// <summary>Runs that were offered the third step at all / on the screen right after taking the second.</summary>
            public int Offered, OfferedNextScreen;
            public int Taken;
            /// <summary>Average draft (1-based) the second step was taken on, over runs that took it.</summary>
            public double SecondAtDraft;

            public double OfferedGivenSecond => SecondOwned > 0 ? Offered / (double)SecondOwned : 0;

            public override string ToString() =>
                $"{Deep} ({Letter}): 2nd step owned in {SecondOwned * 100.0 / Runs:0}% of runs (draft {SecondAtDraft:0.0}); 3rd offered in " +
                $"{Offered * 100.0 / Runs:0}% of runs, {OfferedGivenSecond * 100:0}% of the runs with the 2nd, " +
                $"{(SecondOwned > 0 ? OfferedNextScreen * 100.0 / SecondOwned : 0):0}% on the very next screen; taken {Taken * 100.0 / Runs:0}%";
        }

        /// <summary>The cards three steps deep in the hidden tree (a named gate whose gate has a named gate of its own).</summary>
        public static List<UpgradeDef> DeepCards(IReadOnlyList<UpgradeDef> pool)
        {
            var byId = pool.ToDictionary(d => d.Id);
            bool Gated(string id) => byId.TryGetValue(id, out UpgradeDef g) && g.HasNamedGate;
            return pool.Where(d => !d.IsCombo && (d.Requires.Any(Gated) || d.RequiresAny.Count > 0 && d.RequiresAny.All(Gated))).ToList();
        }

        /// <summary>The path to <paramref name="deep"/>: it and every card its named gates lead back through.</summary>
        public static HashSet<string> PathTo(UpgradeDef deep, IReadOnlyList<UpgradeDef> pool)
        {
            var byId = pool.ToDictionary(d => d.Id);
            var path = new HashSet<string>();
            var open = new Stack<string>();
            open.Push(deep.Id);
            while (open.Count > 0)
            {
                string id = open.Pop();
                if (!path.Add(id) || !byId.TryGetValue(id, out UpgradeDef d)) continue;
                foreach (string r in d.Requires) open.Push(r);
                foreach (string r in d.RequiresAny) open.Push(r);
            }
            return path;
        }

        /// <summary>
        /// A player who goes for <paramref name="deepId"/> on purpose: takes any card on its path when one is offered (the
        /// deepest first), else a combo, else one at random. How often does the third step turn up once the second is owned?
        /// </summary>
        public static PathResult PathProbe(UpgradeFor letter, string deepId, int runs = 500, int drafts = 9, int seed = 11)
        {
            IReadOnlyList<UpgradeDef> pool = UpgradeCatalog.All;
            UpgradeDef deep = pool.First(d => d.Id == deepId);
            HashSet<string> path = PathTo(deep, pool);
            var seconds = new HashSet<string>(deep.Requires.Concat(deep.RequiresAny));
            string[] innate = Innate(letter);
            var res = new PathResult { Deep = deepId, Letter = letter, Runs = runs, Drafts = drafts };
            long secondDraftSum = 0;
            for (int r = 0; r < runs; r++)
            {
                var run = new RunUpgrades();
                var draftRng = new Random(seed * 7919 + r);
                var pickRng = new Random(seed * 104729 + r * 31 + 5);
                int secondAt = -1;
                bool offered = false, offeredNext = false, taken = false;
                for (int k = 0; k < drafts; k++)
                {
                    DraftContext ctx = run.Context(letter, innate, k + 2);
                    List<UpgradeDef> offer = UpgradeDraft.Offer(pool, ctx, draftRng, UpgradeDraft.DefaultCount, null, UpgradeCatalog.Fallbacks);
                    if (offer.Count == 0) break;
                    if (offer.Any(d => d.Id == deepId))
                    {
                        offered = true;
                        if (secondAt == k) offeredNext = true;
                    }
                    UpgradeDef pick = offer.Where(d => path.Contains(d.Id) && run.CanTake(d))
                                          .OrderByDescending(d => d.Id == deepId ? 3 : seconds.Contains(d.Id) ? 2 : 1).FirstOrDefault()
                                      ?? offer.FirstOrDefault(d => d.IsCombo) ?? offer[pickRng.Next(offer.Count)];
                    run.Take(pick);
                    if (pick.Id == deepId) taken = true;
                    if (secondAt < 0 && seconds.Contains(pick.Id) && k < drafts - 1)
                    {
                        secondAt = k + 1; // the next screen's index
                        secondDraftSum += k + 1;
                    }
                }
                if (secondAt >= 0) res.SecondOwned++;
                if (offered) res.Offered++;
                if (offeredNext) res.OfferedNextScreen++;
                if (taken) res.Taken++;
            }
            res.SecondAtDraft = res.SecondOwned > 0 ? secondDraftSum / (double)res.SecondOwned : 0;
            return res;
        }

        /// <summary>Every deep card, for the letter that can take it, walked on purpose (script eval).</summary>
        public static string PathReport(int runs = 500, int drafts = 9, int seed = 11)
        {
            var sb = new StringBuilder();
            foreach (UpgradeDef d in DeepCards(UpgradeCatalog.All))
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
                if (UpgradeDraft.FitsCharacter(d, letter)) sb.AppendLine(PathProbe(letter, d.Id, runs, drafts, seed).ToString());
            return sb.ToString();
        }

        /// <summary>Both letters, both policies, as text (for tuning from script eval).</summary>
        public static string Report(int runs = 1000, int picks = 7)
        {
            var sb = new StringBuilder();
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            foreach (Policy policy in new[] { Policy.Random, Policy.ComboSeeker })
            {
                Stats s = Simulate(letter, runs, picks, policy);
                sb.AppendLine($"{letter} {policy}: {s}");
                sb.AppendLine("   taken: " + string.Join(", ", s.ComboTaken.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")));
            }
            return sb.ToString();
        }

        // ---------------- The balance probe (milestone 9) ----------------

        /// <summary>One card's numbers over a probe: how often it is dealt, taken, and how early.</summary>
        public sealed class CardStats
        {
            public UpgradeDef Def;
            /// <summary>Times it was on a screen (every screen it showed on counts once).</summary>
            public int Offered;
            public int Picked;
            /// <summary>Runs where it showed up at least once / by the draft before wave 4 (the first three screens).</summary>
            public int RunsOffered, RunsOfferedByWave4;
            /// <summary>Runs that owned it at the end.</summary>
            public int RunsOwned;
            /// <summary>Combos: runs whose recipe was met at some point (it then gets a guaranteed slot).</summary>
            public int RunsRecipeMet;
            /// <summary>Runs where it was eligible on some screen (prerequisites, tier and wave gates met).</summary>
            public int RunsEligible;
            /// <summary>Sum of the draft index (1-based) it was first taken on, over runs that took it.</summary>
            public long FirstPickSum;

            public double PickRate => Offered > 0 ? Picked / (double)Offered : 0;
        }

        public sealed class ProbeResult
        {
            public UpgradeFor Letter;
            public Policy Policy;
            public int Runs, Drafts;
            /// <summary>Cards this letter can ever be dealt (the pool for it).</summary>
            public int PoolSize;
            public readonly Dictionary<string, CardStats> Cards = new Dictionary<string, CardStats>();
            /// <summary>Fraction of runs that have seen a rare / epic / combo by draft k (index k - 1).</summary>
            public double[] RareByDraft, EpicByDraft, ComboByDraft;
            /// <summary>Average combos owned at the end of a run, and the share of runs with at least one.</summary>
            public double CombosPerRun, RunsWithCombo;
            /// <summary>Screens that dealt a spare card (the pool couldn't fill the offer).</summary>
            public int SpareScreens;
            /// <summary>Distinct <see cref="BuildDefiners"/> offered by the draft before wave 4 (average a run), and the share of runs with 2+.</summary>
            public double DefinersByWave4, RunsWithTwoDefiners;

            public CardStats Of(string id) => Cards.TryGetValue(id, out CardStats c) ? c : null;
            public double RunShare(int n) => Runs > 0 ? n / (double)Runs : 0;
        }

        /// <summary>
        /// The pool's "build-defining" cards: the way into each bullet behaviour, element, pattern and the money combos, as
        /// in a real run you'd want to see one by wave 4 to build around it. The probe reports how often each is offered by
        /// then (a diluted pool hides them).
        /// </summary>
        public static readonly string[] BuildDefiners =
        {
            "ctrl_c", "strikethrough", "backspace", "ligature", "hyphenate", "exclamation", "hot_type", "cold_type", "electrotype",
            "poison_pen", "carriage_return", "compound", "outline", "ctrl_alt_del", "autocomplete", "page_break", "dingbats",
            "spiral_bound", "cross_reference", "ellipsis", "full_stop", "sharp_serifs",
            // Milestone 10
            "space_bar", "word_wrap", "underscore",
        };

        /// <summary>
        /// Plays <paramref name="runs"/> seeded runs of <paramref name="drafts"/> drafts for one letter and counts, per card,
        /// how often it is dealt and taken (and by wave 4), per combo how often its recipe comes together and it is taken, and
        /// how soon rares / epics / combos show up. Deterministic for a seed.
        /// </summary>
        public static ProbeResult Probe(UpgradeFor letter, int runs = 500, int drafts = 9, Policy policy = Policy.Random, int seed = 11)
        {
            IReadOnlyList<UpgradeDef> pool = UpgradeCatalog.All;
            string[] innate = Innate(letter);
            var res = new ProbeResult
            {
                Letter = letter, Policy = policy, Runs = runs, Drafts = drafts,
                RareByDraft = new double[drafts], EpicByDraft = new double[drafts], ComboByDraft = new double[drafts],
            };
            foreach (UpgradeDef d in pool)
                if (UpgradeDraft.FitsCharacter(d, letter) && !innate.Contains(d.Id))
                    res.Cards[d.Id] = new CardStats { Def = d };
            res.PoolSize = res.Cards.Count;
            var rareRuns = new int[drafts];
            var epicRuns = new int[drafts];
            var comboRuns = new int[drafts];
            long combosOwned = 0;
            int withCombo = 0;
            for (int r = 0; r < runs; r++)
            {
                var run = new RunUpgrades();
                var draftRng = new Random(seed * 7919 + r);
                var pickRng = new Random(seed * 104729 + r * 31 + 5);
                var seen = new HashSet<string>();
                var met = new HashSet<string>();
                var eligible = new HashSet<string>();
                int definers = 0;
                var firstPick = new Dictionary<string, int>();
                bool sawRare = false, sawEpic = false, sawCombo = false;
                for (int k = 0; k < drafts; k++)
                {
                    DraftContext ctx = run.Context(letter, innate, k + 2);
                    foreach (UpgradeDef c in UpgradeDraft.Eligible(pool, ctx))
                    {
                        eligible.Add(c.Id);
                        if (c.IsCombo) met.Add(c.Id);
                    }
                    List<UpgradeDef> offer = UpgradeDraft.Offer(pool, ctx, draftRng, UpgradeDraft.DefaultCount, null, UpgradeCatalog.Fallbacks);
                    if (offer.Count == 0) break;
                    foreach (UpgradeDef d in offer)
                    {
                        if (d.IsFallback)
                        {
                            res.SpareScreens++;
                            continue;
                        }
                        if (!res.Cards.TryGetValue(d.Id, out CardStats cs)) continue;
                        cs.Offered++;
                        if (seen.Add(d.Id))
                        {
                            cs.RunsOffered++;
                            if (k < 3)
                            {
                                cs.RunsOfferedByWave4++;
                                if (Array.IndexOf(BuildDefiners, d.Id) >= 0) definers++;
                            }
                        }
                        sawRare |= d.Tier == 2;
                        sawEpic |= d.Tier == 3;
                        sawCombo |= d.Tier == 4;
                    }
                    if (sawRare) rareRuns[k]++;
                    if (sawEpic) epicRuns[k]++;
                    if (sawCombo) comboRuns[k]++;
                    UpgradeDef pick = Choose(offer, ctx, pool, policy, pickRng);
                    run.Take(pick);
                    if (res.Cards.TryGetValue(pick.Id, out CardStats ps))
                    {
                        ps.Picked++;
                        if (!firstPick.ContainsKey(pick.Id)) firstPick[pick.Id] = k + 1;
                    }
                }
                int owned = 0;
                foreach (KeyValuePair<string, int> kv in firstPick)
                {
                    CardStats cs = res.Cards[kv.Key];
                    cs.RunsOwned++;
                    cs.FirstPickSum += kv.Value;
                    if (cs.Def.IsCombo) owned++;
                }
                foreach (string id in met)
                    if (res.Cards.TryGetValue(id, out CardStats cs)) cs.RunsRecipeMet++;
                foreach (string id in eligible)
                    if (res.Cards.TryGetValue(id, out CardStats cs)) cs.RunsEligible++;
                res.DefinersByWave4 += definers / (double)runs;
                if (definers >= 2) res.RunsWithTwoDefiners += 1.0 / runs;
                combosOwned += owned;
                if (owned > 0) withCombo++;
            }
            for (int k = 0; k < drafts; k++)
            {
                res.RareByDraft[k] = rareRuns[k] / (double)runs;
                res.EpicByDraft[k] = epicRuns[k] / (double)runs;
                res.ComboByDraft[k] = comboRuns[k] / (double)runs;
            }
            res.CombosPerRun = combosOwned / (double)runs;
            res.RunsWithCombo = withCombo / (double)runs;
            return res;
        }

        /// <summary>The probe as text: tiers by draft, combos, the build-definers by wave 4, the rarest and the most taken cards.</summary>
        public static string ProbeReport(int runs = 500, int drafts = 9, int seed = 11)
        {
            var sb = new StringBuilder();
            foreach (UpgradeFor letter in new[] { UpgradeFor.Shooter, UpgradeFor.Roller, UpgradeFor.Turret })
            {
                ProbeResult res = Probe(letter, runs, drafts, Policy.Random, seed);
                ProbeResult seek = Probe(letter, runs, drafts, Policy.ComboSeeker, seed);
                Describe(sb, res, seek);
            }
            return sb.ToString();
        }

        private static void Describe(StringBuilder sb, ProbeResult res, ProbeResult seek)
        {
            string P(double x) => $"{x * 100:0}%";
            int regular = res.Cards.Values.Count(c => !c.Def.IsCombo);
            int combos = res.Cards.Values.Count(c => c.Def.IsCombo);
            sb.AppendLine($"== {res.Letter}: {res.Runs} runs x {res.Drafts} drafts, pool {regular} + {combos} combos; spare-card screens {res.SpareScreens}");
            sb.AppendLine($"   by draft 1..{res.Drafts}: rare {string.Join(" ", res.RareByDraft.Select(P))}");
            sb.AppendLine($"                  epic {string.Join(" ", res.EpicByDraft.Select(P))}");
            sb.AppendLine($"                  combo {string.Join(" ", res.ComboByDraft.Select(P))}");
            sb.AppendLine($"   combos/run random {res.CombosPerRun:0.00} (>=1 in {P(res.RunsWithCombo)}), seeker {seek.CombosPerRun:0.00} (>=1 in {P(seek.RunsWithCombo)})");
            sb.Append("   combos (recipe met / taken, random | seeker): ");
            sb.AppendLine(string.Join(", ", res.Cards.Values.Where(c => c.Def.IsCombo).OrderByDescending(c => c.RunsOwned)
                .Select(c => $"{c.Def.Name} {P(res.RunShare(c.RunsRecipeMet))}/{P(res.RunShare(c.RunsOwned))} | {P(seek.RunShare(seek.Of(c.Def.Id).RunsOwned))}")));
            sb.Append("   build-definers offered by wave 4: ");
            sb.AppendLine(string.Join(", ", BuildDefiners.Select(id => res.Of(id)).Where(c => c != null)
                .OrderBy(c => c.RunsOfferedByWave4).Select(c => $"{c.Def.Name} {P(res.RunShare(c.RunsOfferedByWave4))}")));
            sb.AppendLine($"   distinct build-definers offered by wave 4: {res.DefinersByWave4:0.0} a run, 2+ in {P(res.RunsWithTwoDefiners)}");
            List<CardStats> regs = res.Cards.Values.Where(c => !c.Def.IsCombo).ToList();
            double avgOffered = regs.Average(c => (double)c.Offered);
            sb.AppendLine($"   average card offered {avgOffered / res.Runs:0.00} times a run");
            sb.Append("   rarest (offered/run, runs seen): ");
            sb.AppendLine(string.Join(", ", regs.OrderBy(c => c.Offered).Take(14)
                .Select(c => $"{c.Def.Name} T{c.Def.Tier} {c.Offered / (double)res.Runs:0.00} {P(res.RunShare(c.RunsOffered))}")));
            sb.Append("   upgrade paths (needs a card: offered in runs where it was eligible): ");
            sb.AppendLine(string.Join(", ", regs.Where(c => c.Def.IsGated).OrderBy(c => c.RunsOffered / (double)Math.Max(1, c.RunsEligible))
                .Select(c => $"{c.Def.Name} {P(c.RunsOffered / (double)Math.Max(1, c.RunsEligible))} of {P(res.RunShare(c.RunsEligible))}")));
            sb.Append("   most offered: ");
            sb.AppendLine(string.Join(", ", regs.OrderByDescending(c => c.Offered).Take(10)
                .Select(c => $"{c.Def.Name} T{c.Def.Tier} {c.Offered / (double)res.Runs:0.00}")));
            sb.Append("   most owned (random): ");
            sb.AppendLine(string.Join(", ", res.Cards.Values.OrderByDescending(c => c.RunsOwned).Take(10)
                .Select(c => $"{c.Def.Name} {P(res.RunShare(c.RunsOwned))}")));
            sb.Append("   by tier, offered/run per card: ");
            sb.AppendLine(string.Join(", ", Enumerable.Range(1, 3).Select(t =>
            {
                List<CardStats> tier = regs.Where(c => c.Def.Tier == t).ToList();
                return tier.Count == 0 ? $"T{t} -" : $"T{t} ({tier.Count}) {tier.Average(c => (double)c.Offered) / res.Runs:0.00}";
            })));
        }
    }
}
