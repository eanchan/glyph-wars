using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The run's money. Kills pay into it; the $ symbol steals from it; the shop spends it. Its three doors write the run's
    /// <see cref="Ledger"/> (milestone 12: earned by source, spent by item, lost to cents) so the results screen can say where
    /// it all went.
    /// </summary>
    public sealed class Wallet
    {
        public int Money { get; private set; }

        /// <summary>Where every $ came from and went (the run's <see cref="RunStats.Money"/>; a private one by default).</summary>
        public MoneyLedger Ledger { get; set; } = new MoneyLedger();

        /// <summary>(money, delta) after every change.</summary>
        public event Action<int, int> Changed;

        public void Add(int amount, MoneySource source = MoneySource.Other)
        {
            if (amount <= 0) return;
            Money += amount;
            Ledger?.Earn(amount, source);
            Changed?.Invoke(Money, amount);
        }

        /// <summary>Pays <paramref name="amount"/> if you have it all (shop). False, and nothing changes, otherwise.</summary>
        public bool TrySpend(int amount) => TrySpend(amount, null);

        /// <summary>Pays for <paramref name="item"/> (the ledger files it under it; null = unlabelled).</summary>
        public bool TrySpend(int amount, ShopItem? item)
        {
            if (amount < 0 || amount > Money) return false;
            if (amount == 0) return true;
            Money -= amount;
            Ledger?.Spend(amount, item);
            Changed?.Invoke(Money, -amount);
            return true;
        }

        /// <summary>Takes up to <paramref name="max"/> (never below zero): a ¢ hit. Returns what was actually taken.</summary>
        public int Steal(int max)
        {
            int taken = Math.Min(Math.Max(0, max), Money);
            if (taken == 0) return 0;
            Money -= taken;
            Ledger?.Lose(taken);
            Changed?.Invoke(Money, -taken);
            return taken;
        }
    }
}
