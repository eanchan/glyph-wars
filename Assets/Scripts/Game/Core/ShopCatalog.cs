using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>What the between-waves shop sells (basics: never drafted).</summary>
    public enum ShopItem
    {
        Patch,
        MaxHp,
        Shield,
        Reroll,
        Bomb,
        HeadStart,
        /// <summary>Milestone 27: the next level of a power-up you own (<see cref="ShopLevels"/>; not a tile of its own).</summary>
        Level,
    }

    /// <summary>One shop item: name, effect line, icon, and its price curve (base + step per purchase this run).</summary>
    public sealed class ShopItemDef
    {
        public ShopItemDef(ShopItem item, string name, string effect, string icon, int basePrice, int priceStep, int maxPrice = 0)
        {
            Item = item;
            Name = name;
            Effect = effect;
            Icon = icon;
            BasePrice = basePrice;
            PriceStep = priceStep;
            MaxPrice = maxPrice;
        }

        public ShopItem Item { get; }
        public string Name { get; }
        public string Effect { get; }
        /// <summary>Short ASCII glyph drawn on the tile.</summary>
        public string Icon { get; }
        public int BasePrice { get; }
        /// <summary>Added to the price per purchase this run (per reroll this screen, for REROLL).</summary>
        public int PriceStep { get; }
        /// <summary>
        /// The price stops climbing here (before discounts; 0 = it keeps climbing). Consumables cap so a long endless run can
        /// still buy a bomb or a patch; +1 MAX HP keeps climbing (it's permanent).
        /// </summary>
        public int MaxPrice { get; }

        public override string ToString() => $"{Name} (${BasePrice} +{PriceStep}{(MaxPrice > 0 ? $", max ${MaxPrice}" : "")})";
    }

    /// <summary>
    /// The shop's stock (milestone 13: the shop screen shows <see cref="Goods"/>, REROLL is on the card screen). Data in code like the
    /// upgrade catalog; prices in <see cref="ShopPricing"/>, the per-run state in <see cref="Shop"/>.
    /// </summary>
    public static class ShopCatalog
    {
        /// <summary>PATCH heals this (100-point HP since milestone 11; was 3 of 8).</summary>
        public const int PatchHeal = 30;
        /// <summary>+MAX HP adds this (was +1 of 8).</summary>
        public const int MaxHpGain = PlayerHp.MaxHpStep;
        /// <summary>
        /// +1 MAX HP sells this many times a run. Milestone 9: the shopping bot turned a long endless run's $15,000 into 31 max
        /// HP (39 in all) and stopped being in danger; HP is a draft thing (Leading, Headline, Bulletproof), the shop tops it up.
        /// </summary>
        public const int MaxHpPurchases = 10;
        /// <summary>HEAD START: the next wave starts with this much SHIFT meter.</summary>
        public const float HeadStartMeter = 0.4f;

        /// <summary>2026-12-01: the shop tile's tooltip: what it really does, how many you can hold, how its price moves.</summary>
        public static string Detail(ShopItemDef d, PlayerStats s)
        {
            if (d == null) return "";
            string what = d.Item switch
            {
                ShopItem.Patch => $"Heals {PatchHeal} HP now. It doesn't raise your max HP.",
                ShopItem.MaxHp => $"+{MaxHpGain} max HP for the rest of the run, and heals {MaxHpGain}. Sold {MaxHpPurchases} times a run.",
                ShopItem.Shield => $"Blocks one whole hit, then nothing can hurt you for {DefenseRules.ShieldGrace(s):0.#} s. Kept until it's used. You can hold {Loadout.ShieldCap(s)}.",
                ShopItem.Bomb => $"{ControlWords.Bomb}: erases every enemy shot and blasts what's near for {Loadout.BombDamageFor(s)} damage. You can hold {Loadout.BombCap(s)}.",
                ShopItem.HeadStart => $"The next wave starts with {HeadStartMeter * 100f:0}% of the SHIFT meter already filled.",
                ShopItem.Reroll => "Draws three new styles from the font.",
                _ => d.Effect,
            };
            string price = d.PriceStep > 0
                ? $"\nEach one costs ${d.PriceStep} more" + (d.MaxPrice > 0 ? $" (up to ${d.MaxPrice})." : ".")
                : "";
            return what + price;
        }

        private static readonly ShopItemDef[] Defs =
        {
            // Milestone 11: kills pay half what they did, so a screen buys about one of these (was: everything from wave 4 on).
            new ShopItemDef(ShopItem.Patch, "PATCH", $"heal {PatchHeal} HP", $"+{PatchHeal}", 30, 10, 60),
            new ShopItemDef(ShopItem.MaxHp, $"+{MaxHpGain} MAX HP", $"max HP +{MaxHpGain}, heal {MaxHpGain}", "<3", 45, 20),
            new ShopItemDef(ShopItem.Shield, "SHIELD", $"blocks a hit, {DefenseRules.ShieldGraceSeconds:0.#} s safe", "( )", 40, 15, 85),
            // Milestone 17 ("rerolls should go up in price a bit faster"): +$10 a reroll on the same screen, up to $60 (was +$6, up to
            // $36): 12, 22, 32, 42, 52, 60 (was 12, 18, 24, 30, 36).
            new ShopItemDef(ShopItem.Reroll, "REROLL", "3 new styles", "[?]", 12, 10, 60),
            new ShopItemDef(ShopItem.Bomb, "BOMB", "clears shots, 8 dmg", "o~*", 35, 15, 75),
            new ShopItemDef(ShopItem.HeadStart, "HEAD START", "next wave: 40% SHIFT", "40%", 30, 10, 60),
        };

        public static IReadOnlyList<ShopItemDef> All => Defs;

        public static ShopItemDef Get(ShopItem item)
        {
            foreach (ShopItemDef d in Defs)
                if (d.Item == item) return d;
            throw new KeyNotFoundException($"No shop item {item}");
        }

        /// <summary>Catalog position of an item.</summary>
        public static int IndexOf(ShopItem item) => Array.FindIndex(Defs, d => d.Item == item);

        /// <summary>
        /// Milestone 13: what the shop screen sells, left to right (keys 1 2 3 4 5): everything but REROLL, which sits under
        /// the cards on the card screen.
        /// </summary>
        public static IReadOnlyList<ShopItemDef> Goods => GoodsList;

        private static readonly ShopItemDef[] GoodsList = Array.FindAll(Defs, d => d.Item != ShopItem.Reroll);
    }
}
