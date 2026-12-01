using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>A price check for a power-up's next level in the shop (milestone 27).</summary>
    public readonly struct LevelVerdict
    {
        public LevelVerdict(UpgradeDef card, int level, int price, ShopBlock block, string reason)
        {
            Card = card;
            Level = level;
            Price = price;
            Block = block;
            Reason = reason ?? "";
        }

        public UpgradeDef Card { get; }
        /// <summary>The level you have now (the buy takes it to one more).</summary>
        public int Level { get; }
        public int Price { get; }
        public ShopBlock Block { get; }
        public bool CanBuy => Block == ShopBlock.None;
        public string Reason { get; }

        public override string ToString() => $"{Card?.Name} {Level}->{Level + 1} ${Price}{(CanBuy ? "" : $" ({Reason})")}";
    }

    /// <summary>
    /// Milestone 27: the shop's LEVEL UP tiles. Every power-up you own that has levels left (<see cref="UpgradeLevels.Levelable"/>)
    /// is on sale, its price climbing with its level: <see cref="BasePrice"/> (+<see cref="TierStep"/> a tier past the first)
    /// for level 2, +<see cref="LevelStep"/> a level after that; your discount and endless inflation apply as on everything else.
    /// Pure, EditMode-tested.
    /// </summary>
    public static class ShopLevels
    {
        public const int BasePrice = 30;
        public const int TierStep = 10;
        public const int LevelStep = 15;
        /// <summary>
        /// The most LEVEL UP tiles the bot weighs (the latest picks): all the shop showed in M27, and the soaks' numbers stand on
        /// it. Milestone 28: the shop shows them all, a page at a time (<see cref="PageSize"/>).
        /// </summary>
        public const int BotLooksAt = 8;

        // ---------- Milestone 28: number keys and pages ----------

        /// <summary>The shop's number keys, left to right along the keyboard's top row: the goods first, then the LEVEL UP tiles.</summary>
        public static readonly string[] Keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
        /// <summary>The most LEVEL UP tiles a page holds.</summary>
        public const int MostPerPage = 8;

        /// <summary>LEVEL UP tiles a page holds with <paramref name="goods"/> goods on sale: one for each key left, at most 8.</summary>
        public static int PageSize(int goods) => Math.Max(1, Math.Min(MostPerPage, Keys.Length - Math.Max(0, goods)));

        public static int Pages(int tiles, int goods) => tiles <= 0 ? 1 : (tiles + PageSize(goods) - 1) / PageSize(goods);

        /// <summary>The key of LEVEL UP tile <paramref name="slot"/> on its page (0 = the first), after <paramref name="goods"/> goods.</summary>
        public static string KeyFor(int goods, int slot)
        {
            int k = Math.Max(0, goods) + slot;
            return slot < 0 || slot >= PageSize(goods) || k >= Keys.Length ? "" : Keys[k];
        }

        /// <summary>The list price of <paramref name="card"/>'s next level when you have <paramref name="level"/>.</summary>
        public static int ListPrice(UpgradeDef card, int level)
        {
            if (card == null) return 0;
            int price = BasePrice + TierStep * Math.Max(0, Math.Min(3, card.Tier) - 1) + LevelStep * Math.Max(0, level - 1);
            // Past the card's designed top level the price runs away: x1.7 a level, on top of the climb.
            int over = level - card.BaseLevels + 1;
            if (over <= 0 || card.BaseLevels <= 1) return price;
            return (int)Math.Round(price * Math.Pow(OverGrowth, over) / 5.0) * 5;
        }

        /// <summary>Each level past a card's designed top costs this many times more again.</summary>
        public const double OverGrowth = 1.7;

        public static int Price(UpgradeDef card, int level, PlayerStats s, float priceMul = 1f) =>
            ShopPricing.Final(ListPrice(card, level), s, priceMul);

        /// <summary>Can its next level be bought now (owned, not at its top level, and the money)?</summary>
        public static LevelVerdict Check(UpgradeDef card, int level, in ShopContext ctx, PlayerStats s)
        {
            int price = Price(card, Math.Max(1, level), s, ctx.PriceMul);
            if (!UpgradeLevels.Levelable(card) || level <= 0) return new LevelVerdict(card, level, price, ShopBlock.Closed, "");
            if (level >= card.MaxStacks) return new LevelVerdict(card, level, price, ShopBlock.Maxed, "MAX");
            if (ctx.Money < price) return new LevelVerdict(card, level, price, ShopBlock.CantAfford, $"${price - ctx.Money} SHORT");
            return new LevelVerdict(card, level, price, ShopBlock.None, "");
        }

        /// <summary>
        /// The power-ups whose next level is on sale, in the order you took them: owned, levelable, below their top level (at
        /// most <paramref name="most"/>: the latest picks when there are more).
        /// </summary>
        public static List<UpgradeDef> Offers(RunUpgrades run, UpgradeFor character = UpgradeFor.Any, int most = int.MaxValue)
        {
            var list = new List<UpgradeDef>();
            if (run == null) return list;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (UpgradeDef d in run.History)
            {
                if (d == null || !seen.Add(d.Id) || !UpgradeLevels.Levelable(d)) continue;
                if (character != UpgradeFor.Any && (d.For & character) == 0) continue;
                if (run.StackOf(d.Id) >= d.MaxStacks) continue;
                list.Add(d);
            }
            if (list.Count > most) list.RemoveRange(0, list.Count - Math.Max(0, most));
            return list;
        }

        /// <summary>The few words on a LEVEL UP tile: "LV 2 → 3".</summary>
        public static string LevelLine(int have) => $"LV {have} → {have + 1}";

        /// <summary>What the next level changes, in one line: "damage +25% → +38%" (the first number that changes).</summary>
        public static string ChangeLine(UpgradeDef card, int have) => UpgradeRetake.Line(card, have, 1);
    }
}
