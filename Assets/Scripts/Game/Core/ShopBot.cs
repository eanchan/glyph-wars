using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>One thing the bot buys: a shop item, or the next level of a power-up (milestone 27).</summary>
    public readonly struct ShopPick
    {
        public ShopPick(ShopItem? item, UpgradeDef level)
        {
            Item = item;
            Level = level;
        }

        public ShopItem? Item { get; }
        public UpgradeDef Level { get; }
        public bool IsLevel => Level != null;
        public bool None => Item == null && Level == null;

        public static ShopPick Of(ShopItem? item) => new ShopPick(item, null);
        public static ShopPick OfLevel(UpgradeDef card) => new ShopPick(null, card);
        public override string ToString() => IsLevel ? $"LV {Level.Name}" : Item?.ToString() ?? "-";
    }

    /// <summary>
    /// How a sensible player shops between waves (the bot does this, so balance soaks reflect someone who spends their $):
    /// patch up when hurt, always carry a shield and a bomb, then turn spare $ into max HP, then fill the shields and bombs.
    /// A reserve is kept back at each step so there's money for next screen's patch. Pure, EditMode-tested.
    /// </summary>
    public static class ShopBot
    {
        /// <summary>Kept back after buying a first shield or bomb (next screen's patch). Halved with the income in milestone 11.</summary>
        public const int Reserve = 25;
        /// <summary>Kept back after buying max HP.</summary>
        public const int MaxHpReserve = 60;
        /// <summary>Kept back after topping shields / bombs up to their caps.</summary>
        public const int TopUpReserve = 110;
        /// <summary>A frugal shopper keeps this much after a shield (it likes having money).</summary>
        public const int FrugalReserve = 120;
        /// <summary>Most purchases on one screen (a safety stop for the loop that asks again after each one).</summary>
        public const int MaxPerScreen = 12;

        /// <summary>
        /// The next thing to buy, or null when done. <paramref name="check"/> = the shop's verdict for an item now (price,
        /// whether it can be bought). Ask again after each purchase: the context and prices change.
        /// </summary>
        public static ShopItem? Next(ShopContext c, Func<ShopItem, ShopVerdict> check) => Next(c, check, BotShop.Sensible);

        /// <summary>
        /// Milestone 27: the next buy including power-up levels. <paramref name="levels"/> = the LEVEL UP tiles' verdicts now;
        /// <paramref name="levelsThisScreen"/> = levels already bought on this screen. A sensible shopper patches, carries a
        /// shield and a bomb, then takes one level, then max HP, then more levels while it keeps <see cref="MaxHpReserve"/>, then
        /// tops up; a defensive one levels up after its shields and max HP; a frugal one only with <see cref="FrugalReserve"/> to
        /// spare. Which level: the one that adds most to killing and staying alive for its price (<see cref="LevelValue"/>).
        /// </summary>
        public static ShopPick NextPick(ShopContext c, Func<ShopItem, ShopVerdict> check, IReadOnlyList<LevelVerdict> levels,
            int levelsThisScreen, BotShop style)
        {
            if (check == null || style == BotShop.None) return default;
            UpgradeDef Level(int keep)
            {
                UpgradeDef best = null;
                float bestValue = float.MinValue;
                if (levels == null) return null;
                foreach (LevelVerdict v in levels)
                {
                    if (!v.CanBuy || c.Money - v.Price < keep) continue;
                    float value = LevelValue(v.Card, v.Price);
                    if (value > bestValue)
                    {
                        bestValue = value;
                        best = v.Card;
                    }
                }
                return best;
            }
            bool Can(ShopItem item, int keep)
            {
                ShopVerdict v = check(item);
                return v.CanBuy && c.Money - v.Price >= keep;
            }
            UpgradeDef lv;
            switch (style)
            {
                case BotShop.Frugal:
                {
                    ShopItem? basic = Next(c, check, style);
                    if (basic != null) return ShopPick.Of(basic);
                    return (lv = Level(FrugalReserve)) != null ? ShopPick.OfLevel(lv) : default;
                }
                case BotShop.Defensive:
                {
                    if (c.MaxHp - c.Hp >= ShopCatalog.PatchHeal / 2 && Can(ShopItem.Patch, 0)) return ShopPick.Of(ShopItem.Patch);
                    if (c.Shields < c.ShieldCap && Can(ShopItem.Shield, Reserve)) return ShopPick.Of(ShopItem.Shield);
                    if (c.Bombs == 0 && Can(ShopItem.Bomb, Reserve)) return ShopPick.Of(ShopItem.Bomb);
                    if (Can(ShopItem.MaxHp, MaxHpReserve)) return ShopPick.Of(ShopItem.MaxHp);
                    if ((lv = Level(Reserve)) != null) return ShopPick.OfLevel(lv);
                    if (c.Bombs < c.BombCap && Can(ShopItem.Bomb, TopUpReserve)) return ShopPick.Of(ShopItem.Bomb);
                    return default;
                }
                default:
                {
                    int missing = c.MaxHp - c.Hp;
                    if ((missing * 3 >= ShopCatalog.PatchHeal * 2 || (missing >= 1 && c.Hp * 2 <= c.MaxHp)) && Can(ShopItem.Patch, 0))
                        return ShopPick.Of(ShopItem.Patch);
                    if (c.Shields == 0 && Can(ShopItem.Shield, Reserve)) return ShopPick.Of(ShopItem.Shield);
                    if (c.Bombs == 0 && Can(ShopItem.Bomb, Reserve)) return ShopPick.Of(ShopItem.Bomb);
                    if (levelsThisScreen == 0 && (lv = Level(Reserve)) != null) return ShopPick.OfLevel(lv);
                    if (Can(ShopItem.MaxHp, MaxHpReserve)) return ShopPick.Of(ShopItem.MaxHp);
                    if ((lv = Level(MaxHpReserve)) != null) return ShopPick.OfLevel(lv);
                    if (c.Shields < c.ShieldCap && Can(ShopItem.Shield, TopUpReserve)) return ShopPick.Of(ShopItem.Shield);
                    if (c.Bombs < c.BombCap && Can(ShopItem.Bomb, TopUpReserve)) return ShopPick.Of(ShopItem.Bomb);
                    return default;
                }
            }
        }

        /// <summary>What a level is worth to the bot: its card's offence and defence (as the draft bots see them) for its price.</summary>
        public static float LevelValue(UpgradeDef card, int price) =>
            card == null ? float.MinValue : BotPicker.OffenceScore(card) + 2f * BotPicker.DefenceScore(card) - price / 15f;

        /// <summary>
        /// Milestone 16: the next buy for a shopping style. <see cref="BotShop.Sensible"/> is the rule below (milestone 9);
        /// <see cref="BotShop.Frugal"/> patches only when badly hurt and buys a shield only with plenty to spare;
        /// <see cref="BotShop.Defensive"/> patches at any real damage and fills its shields before max HP; <see cref="BotShop.None"/>
        /// buys nothing.
        /// </summary>
        public static ShopItem? Next(ShopContext c, Func<ShopItem, ShopVerdict> check, BotShop style)
        {
            if (check == null || style == BotShop.None) return null;
            if (style == BotShop.Frugal)
            {
                bool Afford(ShopItem item, int keep)
                {
                    ShopVerdict v = check(item);
                    return v.CanBuy && c.Money - v.Price >= keep;
                }
                if (c.Hp * 5 <= c.MaxHp * 2 && Afford(ShopItem.Patch, 0)) return ShopItem.Patch;
                if (c.Shields == 0 && Afford(ShopItem.Shield, FrugalReserve)) return ShopItem.Shield;
                return null;
            }
            if (style == BotShop.Defensive)
            {
                bool Afford(ShopItem item, int keep)
                {
                    ShopVerdict v = check(item);
                    return v.CanBuy && c.Money - v.Price >= keep;
                }
                if (c.MaxHp - c.Hp >= ShopCatalog.PatchHeal / 2 && Afford(ShopItem.Patch, 0)) return ShopItem.Patch;
                if (c.Shields < c.ShieldCap && Afford(ShopItem.Shield, Reserve)) return ShopItem.Shield;
                if (c.Bombs == 0 && Afford(ShopItem.Bomb, Reserve)) return ShopItem.Bomb;
                if (Afford(ShopItem.MaxHp, MaxHpReserve)) return ShopItem.MaxHp;
                if (c.Bombs < c.BombCap && Afford(ShopItem.Bomb, TopUpReserve)) return ShopItem.Bomb;
                return null;
            }
            bool Can(ShopItem item, int keep)
            {
                ShopVerdict v = check(item);
                return v.CanBuy && c.Money - v.Price >= keep;
            }

            // Patch when a patch's worth would mostly land (2/3 of it), or at half HP.
            int missing = c.MaxHp - c.Hp;
            if ((missing * 3 >= ShopCatalog.PatchHeal * 2 || (missing >= 1 && c.Hp * 2 <= c.MaxHp)) && Can(ShopItem.Patch, 0)) return ShopItem.Patch;
            if (c.Shields == 0 && Can(ShopItem.Shield, Reserve)) return ShopItem.Shield;
            if (c.Bombs == 0 && Can(ShopItem.Bomb, Reserve)) return ShopItem.Bomb;
            if (Can(ShopItem.MaxHp, MaxHpReserve)) return ShopItem.MaxHp;
            if (c.Shields < c.ShieldCap && Can(ShopItem.Shield, TopUpReserve)) return ShopItem.Shield;
            if (c.Bombs < c.BombCap && Can(ShopItem.Bomb, TopUpReserve)) return ShopItem.Bomb;
            return null;
        }
    }
}
