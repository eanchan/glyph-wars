using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Shop prices: base + step x times bought this run (up to the item's cap), minus your discount. REROLL escalates per
    /// screen.
    /// </summary>
    public static class ShopPricing
    {
        /// <summary>Coupons stop here: the shop never sells at more than 60% off.</summary>
        public const float MaxDiscount = 0.6f;

        public static float Discount(PlayerStats s) => Math.Max(0f, Math.Min(MaxDiscount, s?.ShopDiscount ?? 0f));

        /// <summary>
        /// min(base + step x <paramref name="timesBought"/>, the item's <see cref="ShopItemDef.MaxPrice"/>) x (1 - discount),
        /// rounded, never below $1.
        /// </summary>
        public static int Price(ShopItemDef def, int timesBought, PlayerStats s, float priceMul = 1f)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            int raw = def.BasePrice + def.PriceStep * Math.Max(0, timesBought);
            if (def.MaxPrice > 0) raw = Math.Min(raw, def.MaxPrice);
            return Final(raw, s, priceMul);
        }

        /// <summary>A list price with endless inflation and your discount on it, rounded, never below $1.</summary>
        public static int Final(int raw, PlayerStats s, float priceMul = 1f)
        {
            // Endless inflation (milestone 11: EndlessRules.PriceMul): deep runs earn more per kill, so their shop costs more.
            if (priceMul > 1f) raw = (int)Math.Round(raw * priceMul, MidpointRounding.AwayFromZero);
            // Whole percents, in double: 15% off $10 is exactly $8.50, which rounds up to $9 (floats would say $8).
            int percentOff = (int)Math.Round(Discount(s) * 100f);
            return Math.Max(1, (int)Math.Round(raw * (100 - percentOff) / 100.0, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// A reroll: free while you have free rerolls left this screen (<see cref="PlayerStats.FreeRerolls"/>); after that
        /// $12, +$10 per paid reroll this screen, at most $60 (milestone 17; was +$6 to $36; the count resets each screen).
        /// </summary>
        public static int RerollPrice(int paidRerollsThisScreen, int freeRerollsUsed, PlayerStats s)
        {
            if (freeRerollsUsed < Math.Max(0, s?.FreeRerolls ?? 0)) return 0;
            return Price(ShopCatalog.Get(ShopItem.Reroll), paidRerollsThisScreen, s);
        }
    }
}
