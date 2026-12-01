using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 20: the combo you're working toward, in words, from <see cref="UpgradeDraft.PendingPairs"/> (the pieces you took
    /// on the last screens whose pair the draft is bringing back): "Hot Type + ? -> Firestorm", and what the "?" is
    /// ("an Explosive card: Page Break, Hot Metal"). The HUD's reminder and the draft's card highlight read it. Pure,
    /// EditMode-tested.
    /// </summary>
    public static class ComboReminderRules
    {
        /// <summary>One combo in reach.</summary>
        public sealed class Reminder
        {
            public UpgradeDef Combo;
            /// <summary>The piece you took that started this reminder.</summary>
            public UpgradeDef Piece;
            /// <summary>Each part of the recipe: the card of yours that fills it, null for a missing one.</summary>
            public UpgradeDef[] Filled;
            /// <summary>Labels of the parts still missing ("Explosive").</summary>
            public readonly List<string> Missing = new List<string>();
            /// <summary>Cards that would advance it (catalog order): the first is the "?"'s picture.</summary>
            public readonly List<UpgradeDef> Pair = new List<UpgradeDef>();

            /// <summary>"Hot Type + ? -> Firestorm".</summary>
            public string Line(string arrow = "->")
            {
                var parts = new List<string>();
                if (Combo?.Recipe != null)
                    for (int i = 0; i < Combo.Recipe.Parts.Count; i++)
                    {
                        UpgradeDef f = Filled != null && i < Filled.Length ? Filled[i] : null;
                        bool missing = f == null && Missing.Contains(Combo.Recipe.Parts[i].Label);
                        parts.Add(f != null ? f.Name : missing ? "?" : Combo.Recipe.Parts[i].Label);
                    }
                return $"{string.Join(" + ", parts)} {arrow} {Combo?.Name}";
            }

            /// <summary>What the "?" is: "? = Compound", or "? = a Explosive card: Page Break, Hot Metal" (at most 2 named).</summary>
            public string Need
            {
                get
                {
                    if (Pair.Count == 1) return $"? = {Pair[0].Name}";
                    var names = new List<string>();
                    for (int i = 0; i < Pair.Count && i < 2; i++) names.Add(Pair[i].Name);
                    string kind = Missing.Count > 0 ? Missing[0] : "matching";
                    string more = Pair.Count > 2 ? ", ..." : "";
                    return $"? = any {kind} style: {string.Join(", ", names)}{more}";
                }
            }
        }

        /// <summary>The combos in reach right now, newest piece first (empty when nothing is pending).</summary>
        public static List<Reminder> Pending(DraftContext ctx, IReadOnlyList<UpgradeDef> pool)
        {
            var list = new List<Reminder>();
            if (ctx == null || pool == null) return list;
            List<UpgradeDef> owned = ComboRules.Owned(ctx, pool);
            foreach (UpgradeDraft.PendingPair pp in UpgradeDraft.PendingPairs(ctx, pool))
            {
                ComboRecipe recipe = pp.Combo.Recipe;
                var fill = new UpgradeDef[recipe.Parts.Count];
                ComboRules.PartsMet(recipe, owned, ctx.Innate, fill);
                var r = new Reminder { Combo = pp.Combo, Piece = pp.Piece, Filled = fill };
                for (int i = 0; i < recipe.Parts.Count; i++)
                {
                    ComboPart part = recipe.Parts[i];
                    bool innate = part.IsSpecific && ctx.Innate != null && ctx.Innate.Contains(part.Id);
                    if (fill[i] == null && !innate) r.Missing.Add(part.Label);
                }
                r.Pair.AddRange(pp.Pair);
                list.Add(r);
            }
            return list;
        }

        /// <summary>The combo that <paramref name="card"/> would finish or move on, among <paramref name="pending"/> (null if none).</summary>
        public static UpgradeDef Completes(UpgradeDef card, IReadOnlyList<Reminder> pending)
        {
            if (card == null || pending == null) return null;
            foreach (Reminder r in pending)
                if (r.Pair.Contains(card)) return r.Combo;
            return null;
        }
    }
}
