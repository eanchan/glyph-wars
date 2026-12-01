using System;

namespace GameOff.Game.Core
{
    /// <summary>Why an item can't be bought right now (None = it can).</summary>
    public enum ShopBlock
    {
        None,
        /// <summary>Not enough $.</summary>
        CantAfford,
        /// <summary>PATCH at full HP.</summary>
        FullHp,
        /// <summary>SHIELD / BOMB at capacity.</summary>
        Maxed,
        /// <summary>HEAD START already bought for the next wave.</summary>
        Armed,
        /// <summary>REROLL with no cards on offer.</summary>
        NoCards,
        /// <summary>The shop is only open on the between-waves screen.</summary>
        Closed,
    }

    /// <summary>A price check: what it costs and whether (and why not) you can buy it now.</summary>
    public readonly struct ShopVerdict
    {
        public ShopVerdict(ShopItem item, int price, ShopBlock block, string reason)
        {
            Item = item;
            Price = price;
            Block = block;
            Reason = reason ?? "";
        }

        public ShopItem Item { get; }
        public int Price { get; }
        public ShopBlock Block { get; }
        public bool CanBuy => Block == ShopBlock.None;
        /// <summary>Short, shown on the greyed-out tile: "FULL HP", "MAX 3", "$12 SHORT".</summary>
        public string Reason { get; }

        public override string ToString() => CanBuy ? $"{Item} ${Price}" : $"{Item} ${Price} ({Block}: {Reason})";
    }

    /// <summary>What the shop needs to know about you at the till.</summary>
    public struct ShopContext
    {
        public int Money;
        public int Hp, MaxHp;
        public int Shields, ShieldCap;
        public int Bombs, BombCap;
        /// <summary>Cards on offer right now (a reroll needs some to replace).</summary>
        public bool HasCards;
        /// <summary>Endless inflation (<see cref="EndlessRules.PriceMul"/>); 0 or 1 = story prices. REROLL is never inflated.</summary>
        public float PriceMul;
    }

    /// <summary>
    /// The run's shop: how many of each item you've bought (prices climb per purchase this run), rerolls this screen
    /// (their price climbs per screen and resets), free rerolls used, and the HEAD START flag. Plain C#: the rules
    /// (prices, affordability, caps) are EditMode-tested; <c>GameLoop.Buy</c> applies the effects.
    /// </summary>
    public sealed class Shop
    {
        private readonly int[] _bought = new int[Enum.GetValues(typeof(ShopItem)).Length];

        /// <summary>Paid rerolls on the current screen (drives the reroll price; reset by <see cref="NewScreen"/>).</summary>
        public int PaidRerollsThisScreen { get; private set; }
        public int FreeRerollsUsed { get; private set; }
        /// <summary>HEAD START bought: the next wave starts with <see cref="ShopCatalog.HeadStartMeter"/> SHIFT.</summary>
        public bool HeadStartArmed { get; private set; }
        /// <summary>$ spent this run.</summary>
        public int Spent { get; private set; }
        public int Purchases { get; private set; }

        public int TimesBought(ShopItem item) => _bought[(int)item];

        /// <summary>A new between-waves screen: the reroll price starts over and free rerolls come back.</summary>
        public void NewScreen()
        {
            PaidRerollsThisScreen = 0;
            FreeRerollsUsed = 0;
        }

        public int FreeRerollsLeft(PlayerStats s) => Math.Max(0, (s?.FreeRerolls ?? 0) - FreeRerollsUsed);

        public int PriceOf(ShopItem item, PlayerStats s, float priceMul = 1f) => item == ShopItem.Reroll
            ? ShopPricing.RerollPrice(PaidRerollsThisScreen, FreeRerollsUsed, s)
            : ShopPricing.Price(ShopCatalog.Get(item), TimesBought(item), s, priceMul);

        /// <summary>Can you buy it now? Item rules (full HP, at capacity...) are reported before money.</summary>
        public ShopVerdict Check(ShopItem item, in ShopContext ctx, PlayerStats s)
        {
            int price = PriceOf(item, s, ctx.PriceMul);
            switch (item)
            {
                case ShopItem.Patch when ctx.Hp >= ctx.MaxHp:
                    return new ShopVerdict(item, price, ShopBlock.FullHp, "FULL HP");
                case ShopItem.MaxHp when TimesBought(ShopItem.MaxHp) >= ShopCatalog.MaxHpPurchases:
                    return new ShopVerdict(item, price, ShopBlock.Maxed, $"MAX {ShopCatalog.MaxHpPurchases}");
                case ShopItem.Shield when ctx.Shields >= ctx.ShieldCap:
                    return new ShopVerdict(item, price, ShopBlock.Maxed, $"MAX {ctx.ShieldCap}");
                case ShopItem.Bomb when ctx.Bombs >= ctx.BombCap:
                    return new ShopVerdict(item, price, ShopBlock.Maxed, $"MAX {ctx.BombCap}");
                case ShopItem.HeadStart when HeadStartArmed:
                    return new ShopVerdict(item, price, ShopBlock.Armed, "READY");
                case ShopItem.Bomb when s != null && !s.BombsUnlocked:
                    return new ShopVerdict(item, price, ShopBlock.Closed, "LOCKED");
                case ShopItem.Reroll when !ctx.HasCards:
                    return new ShopVerdict(item, price, ShopBlock.NoCards, "NO STYLES");
            }
            if (ctx.Money < price) return new ShopVerdict(item, price, ShopBlock.CantAfford, $"${price - ctx.Money} SHORT");
            return new ShopVerdict(item, price, ShopBlock.None, "");
        }

        /// <summary>
        /// Rings it up if <see cref="Check"/> allows: counts the purchase (so the next one costs more) and arms HEAD
        /// START. The caller takes the money and applies the effect. Returns the verdict either way.
        /// </summary>
        public ShopVerdict TryBuy(ShopItem item, in ShopContext ctx, PlayerStats s)
        {
            ShopVerdict v = Check(item, ctx, s);
            if (!v.CanBuy) return v;
            if (item == ShopItem.Reroll)
            {
                if (v.Price == 0) FreeRerollsUsed++;
                else PaidRerollsThisScreen++;
            }
            if (item == ShopItem.HeadStart) HeadStartArmed = true;
            _bought[(int)item]++;
            Spent += v.Price;
            Purchases++;
            return v;
        }

        /// <summary>Levels bought this run (milestone 27).</summary>
        public int LevelsBought => _bought[(int)ShopItem.Level];

        /// <summary>
        /// Milestone 27: rings up a level of a power-up if <see cref="ShopLevels.Check"/> allows (the caller pays and takes the level).
        /// </summary>
        public LevelVerdict TryBuyLevel(UpgradeDef card, int level, in ShopContext ctx, PlayerStats s)
        {
            LevelVerdict v = ShopLevels.Check(card, level, ctx, s);
            if (!v.CanBuy) return v;
            _bought[(int)ShopItem.Level]++;
            Spent += v.Price;
            Purchases++;
            return v;
        }

        /// <summary>The next wave started: HEAD START has been used. Returns whether it was armed.</summary>
        public bool ConsumeHeadStart()
        {
            bool was = HeadStartArmed;
            HeadStartArmed = false;
            return was;
        }
    }
}
