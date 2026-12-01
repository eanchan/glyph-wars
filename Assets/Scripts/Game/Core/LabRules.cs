using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The power-up sandbox's build maths (milestone 12, the LAB): the named bench builds (shared with the PlayMode power
    /// benches), a combo plus the cards that make it, random draft-like builds, a whole family, and the list grouped by family.
    /// Pure, EditMode-tested.
    /// </summary>
    public static class LabRules
    {
        /// <summary>
        /// The M9 power benches' builds (<c>BalanceBenchTests</c> runs them; the LAB offers them as presets): name → ids, a
        /// ":n" suffix grants n stacks, "$n" is money.
        /// </summary>
        public static readonly IReadOnlyList<(string name, string[] ids)> BenchBuilds = new (string, string[])[]
        {
            ("plain", new[] { "bold", "ctrl_c", "autorepeat", "leading" }),
            ("plain7", new[] { "bold:2", "ctrl_c:2", "autorepeat:2", "leading" }),
            ("firestorm", new[] { "hot_type", "page_break", "bold", "firestorm" }),
            ("bullet_hell", new[] { "ctrl_c", "spiral_bound", "bold", "bullet_hell" }),
            ("midas", new[] { "compound", "royalties", "bold", "midas_touch", "$600" }),
            ("daggers", new[] { "dingbats:2", "bold", "leading" }),
            ("wingdings", new[] { "dingbats", "wingdings", "bold", "leading" }),
            ("tesla", new[] { "electrotype", "dingbats", "bold", "tesla_coil" }),
            ("plague", new[] { "poison_pen", "page_break", "bold", "plague" }),
            ("event_horizon", new[] { "ligature", "strikethrough", "bold", "event_horizon" }),
            // Milestone 22: the T's combo (the A and the O can't use these cards: on them it's a plain Bold).
            ("tab_stack", new[] { "ctrl_t", "f5", "bold", "tab_stack" }),
        };

        /// <summary>A bench build's cards (stacks repeated) and the $ it comes with. Unknown ids are skipped.</summary>
        public static List<UpgradeDef> Parse(IEnumerable<string> specs, out int money)
        {
            money = 0;
            var list = new List<UpgradeDef>();
            if (specs == null) return list;
            foreach (string spec in specs)
            {
                if (string.IsNullOrEmpty(spec)) continue;
                if (spec[0] == '$')
                {
                    if (int.TryParse(spec.Substring(1), out int m)) money += m;
                    continue;
                }
                string[] parts = spec.Split(':');
                int n = parts.Length > 1 && int.TryParse(parts[1], out int k) ? Math.Max(1, k) : 1;
                if (!UpgradeCatalog.TryGet(parts[0], out UpgradeDef d)) continue;
                for (int i = 0; i < n; i++) list.Add(d);
            }
            return list;
        }

        /// <summary>Can <paramref name="letter"/> (Shooter = the A, Roller = the O, Turret = the T) take this card?</summary>
        public static bool For(UpgradeDef d, UpgradeFor letter) => d != null && UpgradeDraft.FitsCharacter(d, letter);

        /// <summary>Every card and combo the letter can hold, grouped by family in display order (the LAB's list).</summary>
        public static List<(UpgradeFamily family, List<UpgradeDef> cards)> Grouped(UpgradeFor letter)
        {
            var byFamily = new Dictionary<UpgradeFamily, List<UpgradeDef>>();
            foreach (UpgradeDef d in UpgradeCatalog.All)
            {
                if (!For(d, letter)) continue;
                UpgradeFamily f = UpgradeFamilies.Of(d);
                if (!byFamily.TryGetValue(f, out List<UpgradeDef> l)) byFamily[f] = l = new List<UpgradeDef>();
                l.Add(d);
            }
            var groups = new List<(UpgradeFamily, List<UpgradeDef>)>();
            foreach (UpgradeFamily f in UpgradeFamilies.Order)
                if (byFamily.TryGetValue(f, out List<UpgradeDef> l) && l.Count > 0) groups.Add((f, l));
            return groups;
        }

        /// <summary>Every regular card the letter can hold, in catalog order (the LAB's "solo" cycle).</summary>
        public static List<UpgradeDef> Cards(UpgradeFor letter)
        {
            var list = new List<UpgradeDef>();
            foreach (UpgradeDef d in UpgradeCatalog.All)
                if (!d.IsCombo && For(d, letter)) list.Add(d);
            return list;
        }

        public static List<UpgradeDef> Combos(UpgradeFor letter) => ComboRules.CombosFor(letter, UpgradeCatalog.All);

        /// <summary>A card and what it needs first (its prerequisites, theirs first), once each.</summary>
        public static List<UpgradeDef> WithRequirements(UpgradeDef d, ICollection<string> innate = null)
        {
            var list = new List<UpgradeDef>();
            AddWithRequirements(d, list, innate);
            return list;
        }

        private static void AddWithRequirements(UpgradeDef d, List<UpgradeDef> into, ICollection<string> innate)
        {
            if (d == null || into.Contains(d)) return;
            foreach (string r in d.Requires)
                if ((innate == null || !innate.Contains(r)) && UpgradeCatalog.TryGet(r, out UpgradeDef req)) AddWithRequirements(req, into, innate);
            // Milestone 14: a gate on one of several cards takes the first (unless one is already in or built in). Family-count
            // gates are the draft's only: nothing here depends on them.
            if (d.RequiresAny.Count > 0)
            {
                bool met = false;
                foreach (string r in d.RequiresAny)
                    if (innate != null && innate.Contains(r) || into.Exists(x => x.Id == r)) { met = true; break; }
                if (!met && UpgradeCatalog.TryGet(d.RequiresAny[0], out UpgradeDef first)) AddWithRequirements(first, into, innate);
            }
            into.Add(d);
        }

        /// <summary>
        /// A combo and the fewest cards that make it for <paramref name="letter"/>: each part filled by a different card (a named
        /// card if the part names one, else the first card carrying its tag, commons first), prerequisites included, then the
        /// combo. The O's built-in shockwave fills a "Carriage Return" part on its own (<paramref name="innate"/>).
        /// </summary>
        public static List<UpgradeDef> Ingredients(UpgradeDef combo, UpgradeFor letter, ICollection<string> innate = null)
        {
            var build = new List<UpgradeDef>();
            if (combo == null || combo.Recipe == null) return build;
            var used = new HashSet<string>();
            foreach (ComboPart part in combo.Recipe.Parts)
            {
                if (part.IsSpecific && innate != null && innate.Contains(part.Id)) continue;
                UpgradeDef pick = null;
                for (int tier = 1; tier <= 3 && pick == null; tier++)
                    foreach (UpgradeDef d in UpgradeCatalog.All)
                    {
                        if (d.Tier != tier || d.IsCombo || !For(d, letter) || used.Contains(d.Id) || !part.Matches(d)) continue;
                        pick = d;
                        break;
                    }
                if (pick == null) continue;
                used.Add(pick.Id);
                foreach (UpgradeDef d in WithRequirements(pick, innate))
                    if (!build.Contains(d)) build.Add(d);
            }
            build.Add(combo);
            return build;
        }

        /// <summary>Every card of one family for the letter, one stack each (prerequisites from other families included).</summary>
        public static List<UpgradeDef> Family(UpgradeFamily family, UpgradeFor letter, ICollection<string> innate = null)
        {
            var build = new List<UpgradeDef>();
            foreach (UpgradeDef d in UpgradeCatalog.All)
            {
                if (!For(d, letter) || UpgradeFamilies.Of(d) != family) continue;
                if (d.IsCombo) { foreach (UpgradeDef i in Ingredients(d, letter, innate)) if (!build.Contains(i)) build.Add(i); continue; }
                foreach (UpgradeDef w in WithRequirements(d, innate))
                    if (!build.Contains(w)) build.Add(w);
            }
            return build;
        }

        /// <summary>
        /// A build as a run would have it after <paramref name="picks"/> between-waves screens: the real draft
        /// (<see cref="UpgradeDraft.Offer"/>, its tiers and synergy weights) with a random card from each offer, a combo whenever
        /// one is offered (like the bot). Deterministic for a seed.
        /// </summary>
        public static List<UpgradeDef> RandomBuild(int picks, UpgradeFor letter, int seed, ICollection<string> innate = null)
        {
            var run = new RunUpgrades();
            var rng = new Random(seed);
            for (int i = 0; i < picks; i++)
            {
                DraftContext ctx = run.Context(letter, innate, i + 2);
                List<UpgradeDef> offer = UpgradeDraft.Offer(UpgradeCatalog.All, ctx, rng, UpgradeDraft.DefaultCount, null, UpgradeCatalog.Fallbacks);
                if (offer.Count == 0) break;
                UpgradeDef pick = offer.Find(d => d.IsCombo) ?? offer[rng.Next(offer.Count)];
                run.Take(pick);
            }
            return new List<UpgradeDef>(run.History);
        }
    }
}
