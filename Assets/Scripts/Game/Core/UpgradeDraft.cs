using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>What the draft needs to know about the run: what you own, how many picks, which letter you are.</summary>
    public sealed class DraftContext
    {
        private static readonly Dictionary<string, int> NoStacks = new Dictionary<string, int>();

        public DraftContext(IReadOnlyDictionary<string, int> stacks, int picks, UpgradeFor character,
            IEnumerable<string> innate = null, int nextWave = 0, string lastPick = null, IReadOnlyList<string> recentPicks = null)
        {
            Stacks = stacks ?? NoStacks;
            Picks = picks;
            Character = character;
            Innate = innate != null ? new HashSet<string>(innate) : new HashSet<string>();
            NextWave = nextWave;
            LastPick = lastPick;
            RecentPicks = recentPicks ?? (lastPick != null ? new[] { lastPick } : System.Array.Empty<string>());
        }

        /// <summary>
        /// Milestone 19: the cards taken most recently, oldest first (the last is <see cref="LastPick"/>): the draft brings a combo
        /// piece's pair back on the screens after it (<see cref="UpgradeDraft.PendingPairs"/>).
        /// </summary>
        public IReadOnlyList<string> RecentPicks { get; }

        /// <summary>The id of the card taken most recently (null before the first pick): milestone 18's "finish the path".</summary>
        public string LastPick { get; }

        /// <summary>The wave this draft leads into (1-based); 0 = unknown (debug drafts, tests): nothing is held back.</summary>
        public int NextWave { get; }

        /// <summary>Owned upgrade id → stack count.</summary>
        public IReadOnlyDictionary<string, int> Stacks { get; }
        /// <summary>Upgrades taken this run (every stack counts).</summary>
        public int Picks { get; }
        /// <summary>Shooter, Roller or Turret (Any = offer everything; tests).</summary>
        public UpgradeFor Character { get; }
        /// <summary>
        /// Upgrades the letter has built in (the O's shockwave counts as owning "carriage_return"): they satisfy
        /// requirements and are never offered.
        /// </summary>
        public ISet<string> Innate { get; }

        public int StackOf(string id) => Stacks.TryGetValue(id, out int n) ? n : 0;

        /// <summary>
        /// Picks (every stack) of regular cards of <paramref name="family"/> (milestone 14: the tree's "after 2 SHIFT picks").
        /// Combos and built-in upgrades don't count.
        /// </summary>
        public int FamilyPicks(UpgradeFamily family)
        {
            int n = 0;
            foreach (KeyValuePair<string, int> kv in Stacks)
                if (kv.Value > 0 && UpgradeCatalog.TryGet(kv.Key, out UpgradeDef d) && !d.IsCombo && UpgradeFamilies.Of(d) == family) n += kv.Value;
            return n;
        }
        public bool Has(string id) => StackOf(id) > 0 || Innate.Contains(id);
        /// <summary>Taken from the draft (not just built in).</summary>
        public bool Owns(string id) => StackOf(id) > 0;
    }

    /// <summary>
    /// The between-waves draft: which upgrades are eligible and how an offer of 3 is rolled. Pure and deterministic
    /// for a given <see cref="System.Random"/>.
    /// <list type="bullet">
    /// <item>Tier 1: always in the pool.</item>
    /// <item>Tier 2: after <see cref="Tier2Picks"/> picks, or immediately if you took its prerequisite(s) (a built-in one, like
    /// the O's shockwave, satisfies the requirement but doesn't open the tier early).</item>
    /// <item>Tier 3: after <see cref="Tier3Picks"/> picks AND owning <see cref="Tier3SharedTags"/>+ upgrades sharing a tag with it.</item>
    /// <item>Tier 4 (combos): only when the recipe (<see cref="UpgradeDef.Recipe"/>, see <see cref="ComboRules"/>) is met; one
    /// slot is guaranteed.</item>
    /// </list>
    /// Requirements are hard for every tier; MaxStacks and the letter (<see cref="UpgradeDef.For"/>) are respected;
    /// no duplicates in one offer; tiers are rolled with <see cref="TierWeights"/> among tiers that have candidates, then the
    /// card within the tier by <see cref="CardWeight"/> (synergy: shares a tag with what you own, is the next step of an
    /// upgrade you took, or is a combo piece), so builds can form.
    /// </summary>
    public static class UpgradeDraft
    {
        public const int Tier2Picks = 2;
        public const int Tier3Picks = 3;
        public const int Tier3SharedTags = 1;
        public const int DefaultCount = 3;

        /// <summary>
        /// Roll weight by tier (index = tier). Combos are guaranteed a slot instead of rolled. Milestone 19 ("higher chances of
        /// bigger upgrades"): 58 / 28 / 14 → 46 / 33 / 21.
        /// </summary>
        public static readonly IReadOnlyList<int> TierWeights = new[] { 0, 46, 33, 21 };

        // ---------- Milestone 19: the other half of a combo comes back ----------

        /// <summary>A combo piece you took lately, and the cards that would fill the rest of its combo.</summary>
        public sealed class PendingPair
        {
            public UpgradeDef Combo;
            /// <summary>The piece you took.</summary>
            public UpgradeDef Piece;
            /// <summary>1 = taken on the last screen, 2 = the one before.</summary>
            public int PicksAgo;
            /// <summary>Cards that would advance <see cref="Combo"/> (not owned, for your letter), in catalog order.</summary>
            public readonly List<UpgradeDef> Pair = new List<UpgradeDef>();
        }

        /// <summary>How many screens after you take a combo piece its pair is brought back.</summary>
        public const int PairWindow = 2;
        /// <summary>
        /// The chance a screen deals one of the pair's cards in a slot of its own (like a combo's): lower on the very next screen,
        /// higher on the one after ("about two waves later").
        /// </summary>
        public const float PairSlotNext = 0.4f, PairSlotLater = 0.75f;
        /// <summary>Added to a pair card's weight within its tier while its piece is recent.</summary>
        public const int PairWeight = 30;

        /// <summary>
        /// Milestone 19 (playtest: "after you take a combo piece, the paired piece should come at a much higher rate one or two
        /// waves later"): for each of your last <see cref="PairWindow"/> picks that is a part of a combo you've started but not
        /// finished (and don't own), that combo and the cards that would fill another part of it. Newest first. The combo
        /// reminder on screen (M20) reads this too.
        /// </summary>
        public static List<PendingPair> PendingPairs(DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            var list = new List<PendingPair>();
            if (ctx == null || pool == null || ctx.RecentPicks == null || ctx.RecentPicks.Count == 0) return list;
            List<UpgradeDef> owned = ComboRules.Owned(ctx, pool);
            List<UpgradeDef> combos = ComboRules.CombosFor(ctx.Character, pool);
            var seen = new HashSet<UpgradeDef>();
            for (int ago = 1; ago <= PairWindow && ago <= ctx.RecentPicks.Count; ago++)
            {
                string id = ctx.RecentPicks[ctx.RecentPicks.Count - ago];
                UpgradeDef piece = null;
                foreach (UpgradeDef d in pool)
                    if (d != null && d.Id == id) { piece = d; break; }
                if (piece == null || piece.IsCombo) continue;
                foreach (UpgradeDef combo in combos)
                {
                    if (seen.Contains(combo) || ctx.StackOf(combo.Id) > 0 || combo.Recipe == null) continue;
                    bool part = false;
                    foreach (ComboPart p in combo.Recipe.Parts) part |= p.Matches(piece);
                    if (!part) continue;
                    int met = ComboRules.PartsMet(combo.Recipe, owned, ctx.Innate);
                    if (met <= 0 || met >= combo.Recipe.Parts.Count) continue;
                    var pp = new PendingPair { Combo = combo, Piece = piece, PicksAgo = ago };
                    foreach (UpgradeDef d in pool)
                        if (d != null && !d.IsCombo && ctx.StackOf(d.Id) == 0 && FitsCharacter(d, ctx.Character) &&
                            ComboRules.Advances(d, combo, owned, ctx.Innate, out _)) pp.Pair.Add(d);
                    if (pp.Pair.Count == 0) continue;
                    seen.Add(combo);
                    list.Add(pp);
                }
            }
            return list;
        }

        // Synergy weighting: once a tier is rolled, the card within it is picked by weight, so builds can form in a pool
        // of 100+ upgrades. Integer weights keep it deterministic for a seed.
        /// <summary>Every card's weight within its tier.</summary>
        public const int BaseCardWeight = 10;
        /// <summary>Added when the card shares a tag with something you own.</summary>
        public const int SynergyWeight = 6;
        /// <summary>Added when the card would fill another part of a combo you've started (see <see cref="ComboRules"/>).</summary>
        public const int ComboPieceWeight = 14;
        /// <summary>
        /// Added when the card is the next step of an upgrade you took (its prerequisite: Ctrl+C → Ctrl+V, Hot Type → Burn-In,
        /// Carriage Return → Impact). Without it, a follow-up drowned in the pool: the balance probe showed it offered in only
        /// 13-40% of the runs that had opened it.
        /// </summary>
        public const int PathWeight = 20;
        /// <summary>
        /// Added to Ctrl+Alt+Del (the card that unlocks bombs) while you own a shockwave card: the shockwave goes out with
        /// bombs too, so the bombs should turn up (2026-12-01 playtest).
        /// </summary>
        public const int BombForRippleWeight = 40;
        public const string BombUnlockId = "ctrl_alt_del";

        public static bool FitsCharacter(UpgradeDef def, UpgradeFor character) =>
            character == UpgradeFor.Any || (def.For & character) != 0;

        /// <summary>
        /// The card's place in the hidden tech tree is open (milestone 14): every <see cref="UpgradeDef.Requires"/> owned (or
        /// innate), one of <see cref="UpgradeDef.RequiresAny"/>, and <see cref="UpgradeDef.NeedPicks"/> picks of its family.
        /// </summary>
        public static bool RequirementsMet(UpgradeDef def, DraftContext ctx)
        {
            foreach (string id in def.Requires)
                if (!ctx.Has(id)) return false;
            if (def.RequiresAny.Count > 0)
            {
                bool any = false;
                foreach (string id in def.RequiresAny)
                    if (ctx.Has(id)) { any = true; break; }
                if (!any) return false;
            }
            return def.NeedPicks <= 0 || ctx.FamilyPicks(def.NeedFamily) >= def.NeedPicks;
        }

        /// <summary>
        /// The cards it names were taken from the draft (a built-in one doesn't count): the card is a next step. A family-count
        /// gate alone never makes one (it opens a whole family's deeper cards at once; the synergy weight follows them).
        /// </summary>
        public static bool IsNextStep(UpgradeDef def, DraftContext ctx)
        {
            if (def == null || !def.HasNamedGate) return false;
            foreach (string id in def.Requires)
                if (!ctx.Owns(id)) return false;
            if (def.RequiresAny.Count > 0)
            {
                bool any = false;
                foreach (string id in def.RequiresAny)
                    if (ctx.Owns(id)) { any = true; break; }
                if (!any) return false;
            }
            return def.NeedPicks <= 0 || ctx.FamilyPicks(def.NeedFamily) >= def.NeedPicks;
        }

        /// <summary>
        /// Milestone 18: <paramref name="def"/> is the third step of a three-card path whose second step you took last
        /// (Ctrl+C → Ctrl+V → Printing Press, Backspace → Cross-Reference → Chain Letter, Ctrl+Alt+Del → Bigger Pockets or
        /// Letter Bomb → Autosave). The screen right after the second step always deals it (one slot, like a combo): soaks and
        /// the path probe found the deepest cards offered to a third of the players walking their path on purpose, and to
        /// nobody else. Pass on it and it's back to its weight.
        /// </summary>
        public static bool FinishesPath(UpgradeDef def, DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            if (def == null || def.IsCombo || ctx == null || string.IsNullOrEmpty(ctx.LastPick) || !IsNextStep(def, ctx)) return false;
            bool named = false;
            foreach (string id in def.Requires) named |= id == ctx.LastPick;
            foreach (string id in def.RequiresAny) named |= id == ctx.LastPick;
            if (!named) return false;
            UpgradeDef second = null;
            if (pool != null)
                foreach (UpgradeDef d in pool)
                    if (d != null && d.Id == ctx.LastPick) { second = d; break; }
            if (second == null) UpgradeCatalog.TryGet(ctx.LastPick, out second);
            return second != null && second.HasNamedGate;
        }

        /// <summary>Owned upgrades (distinct) that share at least one tag with <paramref name="def"/>.</summary>
        public static int SharedTagCount(UpgradeDef def, DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            int n = 0;
            foreach (UpgradeDef owned in pool)
                if (owned != def && ctx.StackOf(owned.Id) > 0 && owned.SharesTagWith(def)) n++;
            return n;
        }

        /// <summary>Is this tier open to you yet (ignores stacks and letter)?</summary>
        public static bool TierUnlocked(UpgradeDef def, DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            switch (def.Tier)
            {
                case 1: return true;
                case 2: return ctx.Picks >= Tier2Picks || IsNextStep(def, ctx);
                // Milestone 14: an epic whose roots you took (the tree's next step) can turn up a pick early.
                case 3: return (ctx.Picks >= Tier3Picks || ctx.Picks >= Tier2Picks && IsNextStep(def, ctx)) &&
                               SharedTagCount(def, ctx, pool) >= Tier3SharedTags;
                case 4: return def.Recipe != null ? ComboRules.RecipeMet(def, ctx, pool) : def.IsGated && RequirementsMet(def, ctx);
                default: return false;
            }
        }

        public static bool IsEligible(UpgradeDef def, DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            if (def == null || ctx.Innate.Contains(def.Id)) return false;
            if (UpgradeCatalog.IsRetired(def)) return false;
            // On a touch screen the dash is never dealt (playtest: one button too many), nor the styles built on it.
            if (ControlWords.Touch && def.HasTag(UpgradeTag.Dash)) return false;
            if (!FitsCharacter(def, ctx.Character)) return false;
            // Milestone 27: a card you own never comes back (its levels are bought in the shop: UpgradeLevels, ShopLevels).
            if (ctx.StackOf(def.Id) > 0) return false;
            if (!RequirementsMet(def, ctx)) return false;
            if (def.FromWave > 0 && ctx.NextWave > 0 && ctx.NextWave < def.FromWave) return false;
            return TierUnlocked(def, ctx, pool);
        }

        /// <summary>Everything that could show up in an offer right now, in catalog order.</summary>
        public static List<UpgradeDef> Eligible(IReadOnlyList<UpgradeDef> pool, DraftContext ctx)
        {
            var list = new List<UpgradeDef>();
            foreach (UpgradeDef d in pool)
                if (IsEligible(d, ctx, pool)) list.Add(d);
            return list;
        }

        /// <summary>
        /// A card's weight within its tier: <see cref="BaseCardWeight"/>, + <see cref="SynergyWeight"/> if it shares a tag
        /// with an upgrade you own (other than itself), + <see cref="PathWeight"/> if you took its prerequisite, +
        /// <see cref="ComboPieceWeight"/> if it fills another part of a combo you already own a piece of.
        /// </summary>
        public static int CardWeight(UpgradeDef def, DraftContext ctx, IReadOnlyList<UpgradeDef> pool) =>
            CardWeight(def, ctx, ComboRules.Owned(ctx, pool), ComboRules.CombosFor(ctx.Character, pool));

        private static int CardWeight(UpgradeDef def, DraftContext ctx, List<UpgradeDef> owned, List<UpgradeDef> combos)
        {
            if (def == null) return 0;
            int w = BaseCardWeight;
            foreach (UpgradeDef o in owned)
                if (o != def && o.SharesTagWith(def))
                {
                    w += SynergyWeight;
                    break;
                }
            if (IsNextStep(def, ctx)) w += PathWeight;
            if (def.Id == BombUnlockId)
                foreach (UpgradeDef o in owned)
                    if (o != def && o.HasTag(UpgradeTag.Ripple))
                    {
                        w += BombForRippleWeight;
                        break;
                    }
            if (ComboRules.IsComboPiece(def, ctx, null, owned, combos, startedOnly: true)) w += ComboPieceWeight;
            return w;
        }

        /// <summary>
        /// Rolls up to <paramref name="count"/> distinct cards (fewer if the pool runs dry and no <paramref name="fallbacks"/>
        /// are given). <paramref name="exclude"/> (a reroll: the cards being replaced) is avoided while enough other cards are
        /// eligible, then used to fill up; an eligible combo keeps its guaranteed slot even if it was on the old offer.
        /// <paramref name="fallbacks"/> (<see cref="UpgradeCatalog.Fallbacks"/>: repeatable spare cards) top up whatever the
        /// pool can't fill, so a long endless run always gets a full offer.
        /// </summary>
        public static List<UpgradeDef> Offer(IReadOnlyList<UpgradeDef> pool, DraftContext ctx, Random rng, int count = DefaultCount,
            ICollection<UpgradeDef> exclude = null, IReadOnlyList<UpgradeDef> fallbacks = null)
        {
            List<UpgradeDef> offer = OfferFromPool(pool, ctx, rng, count, exclude);
            if (fallbacks != null && offer.Count < count) TopUp(offer, fallbacks, ctx, rng, count);
            return offer;
        }

        /// <summary>
        /// Fill <paramref name="offer"/> up to <paramref name="count"/> with spare cards (never a duplicate, the letter and
        /// stack caps respected), in a seeded order.
        /// </summary>
        public static void TopUp(List<UpgradeDef> offer, IReadOnlyList<UpgradeDef> fallbacks, DraftContext ctx, Random rng, int count = DefaultCount)
        {
            if (offer == null || fallbacks == null || ctx == null || rng == null) return;
            var spares = new List<UpgradeDef>();
            foreach (UpgradeDef d in fallbacks)
                if (d != null && !offer.Contains(d) && FitsCharacter(d, ctx.Character) && ctx.StackOf(d.Id) < d.MaxStacks) spares.Add(d);
            while (offer.Count < count && spares.Count > 0) offer.Add(TakeAt(spares, rng.Next(spares.Count)));
        }

        /// <summary>How many cards the pool itself can still deal (before spare cards).</summary>
        public static int PoolLeft(IReadOnlyList<UpgradeDef> pool, DraftContext ctx) => Eligible(pool, ctx).Count;

        private static List<UpgradeDef> OfferFromPool(IReadOnlyList<UpgradeDef> pool, DraftContext ctx, Random rng, int count,
            ICollection<UpgradeDef> exclude)
        {
            if (pool == null) throw new ArgumentNullException(nameof(pool));
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            var byTier = new List<UpgradeDef>[5];
            for (int t = 0; t < byTier.Length; t++) byTier[t] = new List<UpgradeDef>();
            var excluded = new List<UpgradeDef>();
            var excludedCombos = new List<UpgradeDef>();
            foreach (UpgradeDef d in Eligible(pool, ctx))
            {
                if (d.Tier < 1 || d.Tier > 4) continue;
                if (exclude != null && exclude.Contains(d)) (d.Tier == 4 ? excludedCombos : excluded).Add(d);
                else byTier[d.Tier].Add(d);
            }

            var offer = new List<UpgradeDef>(count);
            if (count <= 0) return offer;
            List<UpgradeDef> owned = ComboRules.Owned(ctx, pool);
            List<UpgradeDef> combos = ComboRules.CombosFor(ctx.Character, pool);
            var weights = new Dictionary<UpgradeDef, int>();
            for (int t = 1; t <= 3; t++)
                foreach (UpgradeDef d in byTier[t]) weights[d] = CardWeight(d, ctx, owned, combos);
            // Milestone 19: a recent combo piece's pair weighs more, and may get a slot of its own (below).
            List<PendingPair> pairs = PendingPairs(ctx, pool);
            var pairCards = new HashSet<UpgradeDef>();
            foreach (PendingPair pp in pairs)
                foreach (UpgradeDef d in pp.Pair) pairCards.Add(d);
            foreach (UpgradeDef d in pairCards)
                if (weights.ContainsKey(d)) weights[d] += PairWeight;

            // A combo you qualify for always gets a slot.
            if (byTier[4].Count > 0) offer.Add(TakeAt(byTier[4], rng.Next(byTier[4].Count)));
            else if (excludedCombos.Count > 0) offer.Add(TakeAt(excludedCombos, rng.Next(excludedCombos.Count)));
            // Milestone 18: so does the third step of a path, on the screen right after its second (kept through a reroll, as a
            // combo is). No such card: no roll, so every other screen deals exactly what it did.
            if (offer.Count < count)
            {
                var finishers = new List<UpgradeDef>();
                for (int t = 1; t <= 3; t++)
                    foreach (UpgradeDef d in byTier[t])
                        if (FinishesPath(d, ctx, pool)) finishers.Add(d);
                foreach (UpgradeDef d in excluded)
                    if (FinishesPath(d, ctx, pool)) finishers.Add(d);
                if (finishers.Count > 0)
                {
                    UpgradeDef f = finishers[rng.Next(finishers.Count)];
                    offer.Add(f);
                    byTier[f.Tier].Remove(f);
                    excluded.Remove(f);
                }
            }

            // Milestone 19: the other half of a combo you started comes back in a slot of its own, likelier the screen after next.
            if (offer.Count < count && pairCards.Count > 0)
            {
                var candidates = new List<UpgradeDef>();
                for (int t = 1; t <= 3; t++)
                    foreach (UpgradeDef d in byTier[t])
                        if (pairCards.Contains(d)) candidates.Add(d);
                float chance = 0f;
                foreach (PendingPair pp in pairs) chance = Math.Max(chance, pp.PicksAgo >= 2 ? PairSlotLater : PairSlotNext);
                if (candidates.Count > 0 && rng.NextDouble() < chance)
                {
                    UpgradeDef p = TakeWeighted(candidates, weights, rng);
                    offer.Add(p);
                    byTier[p.Tier].Remove(p);
                    PairSlotsDealt++;
                }
            }

            while (offer.Count < count)
            {
                int total = 0;
                for (int t = 1; t <= 3; t++) if (byTier[t].Count > 0) total += TierWeights[t];
                if (total <= 0) break;
                int roll = rng.Next(total);
                int tier = 1;
                for (int t = 1; t <= 3; t++)
                {
                    if (byTier[t].Count == 0) continue;
                    if (roll < TierWeights[t]) { tier = t; break; }
                    roll -= TierWeights[t];
                }
                offer.Add(TakeWeighted(byTier[tier], weights, rng));
            }
            // Not enough fresh cards for a full reroll: top up with old ones.
            excluded.AddRange(excludedCombos);
            while (offer.Count < count && excluded.Count > 0) offer.Add(TakeAt(excluded, rng.Next(excluded.Count)));
            return offer;
        }

        /// <summary>Milestone 19: offers that dealt a combo piece's pair in a slot of its own (probes, tests).</summary>
        public static int PairSlotsDealt { get; private set; }

        private static UpgradeDef TakeWeighted(List<UpgradeDef> list, Dictionary<UpgradeDef, int> weights, Random rng)
        {
            int total = 0;
            foreach (UpgradeDef d in list) total += Math.Max(1, weights.TryGetValue(d, out int w) ? w : BaseCardWeight);
            int roll = rng.Next(total);
            for (int i = 0; i < list.Count; i++)
            {
                int w = Math.Max(1, weights.TryGetValue(list[i], out int x) ? x : BaseCardWeight);
                if (roll < w) return TakeAt(list, i);
                roll -= w;
            }
            return TakeAt(list, list.Count - 1);
        }

        private static UpgradeDef TakeAt(List<UpgradeDef> list, int index)
        {
            UpgradeDef d = list[index];
            list.RemoveAt(index);
            return d;
        }
    }
}
