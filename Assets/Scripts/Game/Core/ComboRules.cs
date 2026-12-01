using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>How a card relates to a combo, for the "combo piece" hint on normal cards.</summary>
    public readonly struct ComboHint
    {
        public ComboHint(UpgradeDef combo, bool completes, int partsOwned = 0)
        {
            Combo = combo;
            Completes = completes;
            PartsOwned = partsOwned;
        }

        public UpgradeDef Combo { get; }
        /// <summary>Taking the card finishes the recipe (the combo will be offered next screen).</summary>
        public bool Completes { get; }
        /// <summary>Parts of the recipe you already had (0 = this card would start it).</summary>
        public int PartsOwned { get; }
        public bool Started => PartsOwned > 0;
    }

    /// <summary>
    /// Combo recipes against what you own, pure and EditMode-tested. A recipe is met when every part is filled by a
    /// <b>different</b> owned upgrade (a maximum matching: one upgrade can't be both the Burn and the Explosive), combos
    /// themselves never count as ingredients, and an innate upgrade (the O's built-in shockwave) fills only a part that
    /// names it exactly. Used by the draft (tier-4 eligibility, the combo-piece weighting), the cards' hints and the codex.
    /// </summary>
    public static class ComboRules
    {
        /// <summary>Owned non-combo upgrades (distinct), in catalog order.</summary>
        public static List<UpgradeDef> Owned(DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            var list = new List<UpgradeDef>();
            if (ctx == null || pool == null) return list;
            foreach (UpgradeDef d in pool)
                if (d != null && d.Tier < 4 && ctx.StackOf(d.Id) > 0) list.Add(d);
            return list;
        }

        /// <summary>
        /// How many parts of <paramref name="recipe"/> distinct <paramref name="owned"/> upgrades fill at best.
        /// <paramref name="fill"/> (optional, one slot per part) gets the upgrade chosen for each part (null = unfilled or
        /// filled by an innate upgrade).
        /// </summary>
        public static int PartsMet(ComboRecipe recipe, IReadOnlyList<UpgradeDef> owned, ICollection<string> innate = null,
            UpgradeDef[] fill = null)
        {
            if (recipe == null) return 0;
            int n = recipe.Parts.Count;
            var used = new bool[owned?.Count ?? 0];
            var current = new UpgradeDef[n];
            var best = new UpgradeDef[n];
            int bestCount = -1;
            Search(0, 0);
            if (fill != null)
                for (int i = 0; i < n && i < fill.Length; i++) fill[i] = best[i];
            return bestCount;

            void Search(int part, int count)
            {
                if (part == n)
                {
                    if (count > bestCount)
                    {
                        bestCount = count;
                        current.CopyTo(best, 0);
                    }
                    return;
                }
                ComboPart p = recipe.Parts[part];
                if (p.IsSpecific && innate != null && innate.Contains(p.Id))
                {
                    current[part] = null;
                    Search(part + 1, count + 1);
                    return;
                }
                bool any = false;
                if (owned != null)
                    for (int i = 0; i < owned.Count; i++)
                    {
                        if (used[i] || !p.Matches(owned[i])) continue;
                        any = true;
                        used[i] = true;
                        current[part] = owned[i];
                        Search(part + 1, count + 1);
                        used[i] = false;
                        if (bestCount == n) return; // can't do better than everything
                    }
                current[part] = null;
                if (!any || bestCount < n) Search(part + 1, count); // leave this part unfilled
            }
        }

        public static int PartsMet(UpgradeDef combo, DraftContext ctx, IReadOnlyList<UpgradeDef> pool, UpgradeDef[] fill = null) =>
            combo?.Recipe == null ? 0 : PartsMet(combo.Recipe, Owned(ctx, pool), ctx?.Innate, fill);

        /// <summary>Every part filled by a different owned upgrade (or an innate one it names).</summary>
        public static bool RecipeMet(UpgradeDef combo, DraftContext ctx, IReadOnlyList<UpgradeDef> pool) =>
            combo?.Recipe != null && PartsMet(combo, ctx, pool) >= combo.Recipe.Parts.Count;

        /// <summary>Combos in <paramref name="pool"/> for this letter (catalog order).</summary>
        public static List<UpgradeDef> CombosFor(UpgradeFor character, IReadOnlyList<UpgradeDef> pool)
        {
            var list = new List<UpgradeDef>();
            if (pool == null) return list;
            foreach (UpgradeDef d in pool)
                if (d != null && d.IsCombo && UpgradeDraft.FitsCharacter(d, character)) list.Add(d);
            return list;
        }

        /// <summary>
        /// Does taking <paramref name="card"/> fill another part of <paramref name="combo"/>? (A level-up of something you
        /// own never does; a second Burn upgrade doesn't if the Burn part is already filled.) <paramref name="completes"/>:
        /// with it, the recipe is complete.
        /// </summary>
        public static bool Advances(UpgradeDef card, UpgradeDef combo, IReadOnlyList<UpgradeDef> owned, ICollection<string> innate,
            out bool completes)
        {
            completes = false;
            if (card == null || card.IsCombo || combo?.Recipe == null) return false;
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] == card) return false;
            int before = PartsMet(combo.Recipe, owned, innate);
            var with = new List<UpgradeDef>(owned.Count + 1);
            with.AddRange(owned);
            with.Add(card);
            int after = PartsMet(combo.Recipe, with, innate);
            if (after <= before) return false;
            completes = after >= combo.Recipe.Parts.Count;
            return true;
        }

        /// <summary>
        /// The combos (for your letter, not owned yet) that <paramref name="card"/> would advance; the ones it completes come
        /// first, then by how close they are.
        /// </summary>
        public static List<ComboHint> HintsFor(UpgradeDef card, DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            var hints = new List<ComboHint>();
            if (card == null || card.IsCombo || ctx == null) return hints;
            List<UpgradeDef> owned = Owned(ctx, pool);
            var closeness = new List<int>();
            foreach (UpgradeDef combo in CombosFor(ctx.Character, pool))
            {
                if (ctx.StackOf(combo.Id) > 0) continue;
                if (!Advances(card, combo, owned, ctx.Innate, out bool completes)) continue;
                int have = PartsMet(combo.Recipe, owned, ctx.Innate);
                int missing = combo.Recipe.Parts.Count - have;
                int key = (completes ? 0 : 100) + missing;
                int at = 0;
                while (at < closeness.Count && closeness[at] <= key) at++;
                closeness.Insert(at, key);
                hints.Insert(at, new ComboHint(combo, completes, have));
            }
            return hints;
        }

        /// <summary>
        /// True if <paramref name="card"/> would advance a combo you could still get. <paramref name="startedOnly"/> (the
        /// draft's weighting): only combos you already own a piece of, so the weighting follows your build instead of
        /// boosting every card that starts some combo.
        /// </summary>
        public static bool IsComboPiece(UpgradeDef card, DraftContext ctx, IReadOnlyList<UpgradeDef> pool, List<UpgradeDef> owned = null,
            List<UpgradeDef> combos = null, bool startedOnly = false)
        {
            if (card == null || card.IsCombo || ctx == null) return false;
            owned ??= Owned(ctx, pool);
            combos ??= CombosFor(ctx.Character, pool);
            foreach (UpgradeDef combo in combos)
            {
                if (ctx.StackOf(combo.Id) > 0) continue;
                if (startedOnly && PartsMet(combo.Recipe, owned, ctx.Innate) == 0) continue;
                if (Advances(card, combo, owned, ctx.Innate, out _)) return true;
            }
            return false;
        }

        /// <summary>Parts of <paramref name="combo"/> you already have (for the hint's wording: started or not).</summary>
        public static bool Started(UpgradeDef combo, DraftContext ctx, IReadOnlyList<UpgradeDef> pool) => PartsMet(combo, ctx, pool) > 0;
    }
}
