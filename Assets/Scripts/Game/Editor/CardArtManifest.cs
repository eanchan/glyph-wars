using System.Collections.Generic;
using System.IO;
using System.Text;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Editor
{
    /// <summary>
    /// Milestone 13: writes <c>Tools/card_art/cards.json</c>, the list the card-picture generator
    /// (<c>python3 Tools/gen_card_art.py</c>) draws from: every card, combo and spare card with its id, name, icon text,
    /// tier, family and the family's colour (from <see cref="Palette"/>, the colours' source of truth), and its tags.
    /// Run after adding cards:
    ///   unity command script eval -- --code 'GameOff.Game.Editor.CardArtManifest.Export(); return "ok";'
    /// </summary>
    public static class CardArtManifest
    {
        public const string ManifestPath = "Tools/card_art/cards.json";

        public static string Export()
        {
            var cards = new List<UpgradeDef>(UpgradeCatalog.All);
            cards.AddRange(UpgradeCatalog.Fallbacks);
            var sb = new StringBuilder();
            sb.Append("{\n  \"palette\": {");
            sb.Append($"\"background\": \"{Hex(Palette.Background)}\", \"panel\": \"{Hex(Palette.Panel)}\", \"text\": \"{Hex(Palette.Text)}\", ");
            sb.Append($"\"combo\": \"{Hex(Palette.Combo)}\", \"comboHot\": \"{Hex(Palette.ComboHot)}\", ");
            sb.Append($"\"burn\": \"{Hex(Palette.Burn)}\", \"chill\": \"{Hex(Palette.Chill)}\", \"shock\": \"{Hex(Palette.Shock)}\", ");
            sb.Append($"\"poison\": \"{Hex(Palette.Poison)}\", \"coin\": \"{Hex(Palette.Coin)}\", \"shift\": \"{Hex(Palette.PowerUp)}\", ");
            sb.Append($"\"shield\": \"{Hex(Palette.Shield)}\", \"bolt\": \"{Hex(Palette.Bolt)}\", \"health\": \"{Hex(Palette.Health)}\", ");
            sb.Append($"\"player\": \"{Hex(Palette.Player)}\", \"roller\": \"{Hex(Palette.PlayerO)}\", \"turret\": \"{Hex(Palette.PlayerT)}\", \"enemy\": \"{Hex(Palette.EnemyHigh)}\", ");
            sb.Append($"\"enemyLow\": \"{Hex(Palette.EnemyLow)}\", \"explosion\": \"{Hex(Palette.Explosion)}\", \"crit\": \"{Hex(Palette.Crit)}\"");
            sb.Append("},\n  \"families\": {");
            for (int i = 0; i < UpgradeFamilies.Order.Length; i++)
            {
                UpgradeFamily f = UpgradeFamilies.Order[i];
                if (i > 0) sb.Append(", ");
                sb.Append($"\"{f}\": \"{Hex(Palette.ForFamily(f))}\"");
            }
            sb.Append("},\n  \"cards\": [\n");
            var seen = new HashSet<string>();
            bool first = true;
            foreach (UpgradeDef d in cards)
            {
                if (!seen.Add(d.Id)) continue;
                if (!first) sb.Append(",\n");
                first = false;
                UpgradeFamily fam = UpgradeFamilies.Of(d);
                var tags = new List<string>();
                foreach (UpgradeTag t in System.Enum.GetValues(typeof(UpgradeTag)))
                    if (t != 0 && (ulong)t != ulong.MaxValue && IsSingleBit((ulong)t) && d.HasTag(t)) tags.Add($"\"{t}\"");
                var parts = new List<string>();
                if (d.Recipe != null)
                    foreach (ComboPart p in d.Recipe.Parts)
                        parts.Add($"{{\"label\": \"{Esc(p.Label)}\", \"tag\": \"{p.Tag}\", \"id\": \"{Esc(p.Id ?? "")}\"}}");
                sb.Append("    {")
                  .Append($"\"id\": \"{Esc(d.Id)}\", \"name\": \"{Esc(d.Name)}\", \"icon\": \"{Esc(d.Icon)}\", ")
                  .Append($"\"description\": \"{Esc(d.Description)}\", \"tier\": {d.Tier}, \"family\": \"{fam}\", ")
                  .Append($"\"color\": \"{Hex(Palette.ForFamily(fam))}\", \"for\": \"{ForName(d.For)}\", \"combo\": {(d.IsCombo ? "true" : "false")}, ")
                  .Append($"\"spare\": {(d.IsFallback ? "true" : "false")}, \"tags\": [{string.Join(", ", tags)}], \"recipe\": [{string.Join(", ", parts)}]")
                  .Append("}");
            }
            sb.Append("\n  ]\n}\n");
            Directory.CreateDirectory(Path.GetDirectoryName(ManifestPath));
            File.WriteAllText(ManifestPath, sb.ToString());
            return $"{seen.Count} cards -> {ManifestPath}";
        }

        /// <summary>Milestone 22: who a card is for, one word: Any, Shooter (the A), Roller (the O), Turret (the T), Shots (the A and the T).</summary>
        private static string ForName(UpgradeFor f) => f switch
        {
            UpgradeFor.Any => "Any",
            UpgradeFor.Shooter => "Shooter",
            UpgradeFor.Roller => "Roller",
            UpgradeFor.Turret => "Turret",
            UpgradeFor.Shots => "Shots",
            _ => f.ToString().Replace(", ", "+"),
        };

        private static bool IsSingleBit(ulong v) => v != 0 && (v & (v - 1)) == 0;
        private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
        private static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
