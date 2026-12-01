using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>Where $ came from (the results screen's "earned" list).</summary>
    public enum MoneySource
    {
        /// <summary>Anything unlabelled (debug grants, tests).</summary>
        Other,
        /// <summary>A kill's plain value (the digit's, a symbol double, affixes' bonus).</summary>
        Kills,
        /// <summary>What the gold upgrades added on top of kills and payouts (Royalties, Bounty Hunter, Password's +$1 …).</summary>
        Upgrades,
        /// <summary>Unused SHIFT paid out at a wave clear.</summary>
        UnusedShift,
        /// <summary>Compound's interest after a wave.</summary>
        Interest,
        /// <summary>Deleting a $: its bonus and half of what its cents took.</summary>
        Thief,
        /// <summary>Midas Touch's kill coins.</summary>
        Midas,
        /// <summary>Shift+4: bombs that pay.</summary>
        CashBomb,
        /// <summary>Master Key: $ for each key you grab.</summary>
        KeyGold,
        /// <summary>Cards that pay at once (Spare Change).</summary>
        Cards,
    }

    /// <summary>
    /// The run's money, by where it came from and where it went (milestone 12, the results screen): earned by
    /// <see cref="MoneySource"/>, spent by shop item (rerolls included), and lost to the $'s cents. <see cref="Wallet"/> writes
    /// into it at its three doors (Add, TrySpend, Steal), so nothing else has to remember to. Plain arrays: no allocations in play.
    /// </summary>
    public sealed class MoneyLedger
    {
        public static readonly int SourceCount = Enum.GetValues(typeof(MoneySource)).Length;
        public static readonly int ItemCount = Enum.GetValues(typeof(ShopItem)).Length;

        private readonly int[] _earned = new int[SourceCount];
        private readonly int[] _spent = new int[ItemCount];

        /// <summary>While true nothing is recorded (a hidden bench run moves no money, but just in case).</summary>
        public bool Paused { get; set; }

        public int Earned { get; private set; }
        public int Spent { get; private set; }
        /// <summary>$ the $'s cents took from you (a hit by ¢).</summary>
        public int LostToCents { get; private set; }
        public int CentHits { get; private set; }
        /// <summary>Things bought (every purchase, rerolls included).</summary>
        public int Purchases { get; private set; }

        public int EarnedFrom(MoneySource source) => _earned[(int)source];
        public int SpentOn(ShopItem item) => _spent[(int)item];

        public void Earn(int amount, MoneySource source)
        {
            if (Paused || amount <= 0) return;
            _earned[(int)source] += amount;
            Earned += amount;
        }

        /// <summary>Spent on <paramref name="item"/> (null: something unlabelled, kept in <see cref="SpentOther"/>).</summary>
        public void Spend(int amount, ShopItem? item)
        {
            if (Paused || amount < 0) return;
            if (item.HasValue) _spent[(int)item.Value] += amount;
            else SpentOther += amount;
            Spent += amount;
            Purchases++;
        }

        /// <summary>$ spent on nothing in particular (tests, debug).</summary>
        public int SpentOther { get; private set; }

        public void Lose(int amount)
        {
            if (Paused || amount <= 0) return;
            LostToCents += amount;
            CentHits++;
        }

        /// <summary>Every source that paid something, biggest first (built for the results screen, not per frame).</summary>
        public List<(MoneySource source, int amount)> EarnedBySource()
        {
            var list = new List<(MoneySource, int)>();
            for (int i = 0; i < _earned.Length; i++)
                if (_earned[i] > 0) list.Add(((MoneySource)i, _earned[i]));
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return list;
        }

        /// <summary>Every shop item you paid for, biggest first.</summary>
        public List<(ShopItem item, int amount)> SpentByItem()
        {
            var list = new List<(ShopItem, int)>();
            for (int i = 0; i < _spent.Length; i++)
                if (_spent[i] > 0) list.Add(((ShopItem)i, _spent[i]));
            list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
            return list;
        }

        public static string Label(MoneySource source) => source switch
        {
            MoneySource.Kills => "KILLS",
            MoneySource.Upgrades => "GOLD UPGRADES",
            MoneySource.UnusedShift => "UNUSED SHIFT",
            MoneySource.Interest => "INTEREST",
            MoneySource.Thief => "$ SYMBOLS",
            MoneySource.Midas => "MIDAS TOUCH",
            MoneySource.CashBomb => "SHIFT+4 BOMBS",
            MoneySource.KeyGold => "MASTER KEY",
            MoneySource.Cards => "STYLES",
            _ => "OTHER",
        };

        public static string Label(ShopItem item) => item switch
        {
            ShopItem.Patch => "PATCH",
            ShopItem.MaxHp => "MAX HP",
            ShopItem.Shield => "SHIELDS",
            ShopItem.Reroll => "REROLLS",
            ShopItem.Bomb => "BOMBS",
            ShopItem.HeadStart => "HEAD START",
            ShopItem.Level => "LEVELS",
            _ => item.ToString().ToUpperInvariant(),
        };
    }
}
