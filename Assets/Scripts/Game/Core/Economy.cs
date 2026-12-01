using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Where $ comes from (besides the $ symbol's loot): kills, unused SHIFT at wave end, interest. Milestone 11 ("balance the
    /// money"): kills pay half what they did (a digit's value is half its HP, rounded up), so a story run earns ~$500 instead
    /// of ~$1000 and a between-waves screen buys about one thing, not everything; the shop's prices went up a little.
    /// </summary>
    public static class Economy
    {
        /// <summary>
        /// $ for a full bar of SHIFT you didn't use (8 keys: $3 a key). Only the meter you hadn't spent pays: a SHIFT or CAPS LOCK
        /// still draining when the wave ends pays nothing (it used to pay 2 per CAPS second, which nobody could read).
        /// </summary>
        public const int ShiftMeterValue = 24;
        /// <summary>A ¢ that hits you takes this much $ (x the $'s power; Password resists it).</summary>
        public const int CentCost = 2;
        /// <summary>Deleting a $ pays back this share of what its cents took.</summary>
        public const float ThiefRefund = 0.5f;

        /// <summary>
        /// Numbers something else made (a #'s or Σ's summons, an &amp;'s splits) pay this share: the M11 soaks saw a # left
        /// building numbers turn one wave into $300 (a screen where everything was affordable again).
        /// </summary>
        public const float SpawnedShare = 0.5f;

        /// <summary>A kill's value at a share (at least $1).</summary>
        public static int Share(int reward, float share) =>
            reward <= 0 ? 0 : Math.Max(1, (int)Math.Round(reward * Math.Max(0f, share), MidpointRounding.AwayFromZero));

        /// <summary>A digit's kill value: half its HP, rounded up (1 → $3 … 9 → $9, 0 → $10). A symbol pays double.</summary>
        public static int DigitValue(int digit) => (DigitRules.HpForDigit(digit) + 1) / 2;

        /// <summary>
        /// A kill's payout: (base + flat bonus + Bounty Hunter's $ per affix) x gold multiplier. <paramref name="baseReward"/>
        /// already includes the affixes' own bonus (<see cref="AffixRules.Reward"/>).
        /// </summary>
        public static int KillReward(int baseReward, PlayerStats s, int affixes = 0)
        {
            if (s == null) return baseReward;
            int bounty = affixes > 0 ? Math.Max(0, s.AffixBounty) * affixes : 0;
            return Math.Max(0, (int)Math.Round((baseReward + s.KillGoldFlat + bounty) * s.GoldMul, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Unused SHIFT turned into $ when a wave is cleared: round(meter x <see cref="ShiftMeterValue"/>) for the meter you hadn't
        /// spent (every banked bar counts; what a running SHIFT is draining doesn't), times the gold and payout multipliers.
        /// </summary>
        public static int ShiftPayout(float unusedMeter, PlayerStats s)
        {
            float raw = (float)Math.Round(Math.Max(0f, unusedMeter) * ShiftMeterValue, MidpointRounding.AwayFromZero);
            if (s != null) raw *= s.GoldMul * s.ShiftPayoutMul;
            return Math.Max(0, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
        }

        /// <summary>How many keys' worth <paramref name="unusedMeter"/> is (the wave-clear line: "3 unused SHIFT keys").</summary>
        public static int KeysWorth(float unusedMeter, float perKey) =>
            perKey <= 0f ? 0 : Math.Max(0, (int)Math.Round(Math.Max(0f, unusedMeter) / perKey, MidpointRounding.AwayFromZero));

        /// <summary>What a ¢ hit takes at the $'s <paramref name="power"/>, before steal resistance (at least 1).</summary>
        public static int CentTake(float power) => Math.Max(1, (int)Math.Round(CentCost * Math.Max(0f, power), MidpointRounding.AwayFromZero));

        /// <summary>What deleting a $ pays: its bonus plus <see cref="ThiefRefund"/> of what it stole (rounded down).</summary>
        public static int ThiefPayout(int bonus, int stolen) => Math.Max(0, bonus) + (int)Math.Floor(Math.Max(0, stolen) * ThiefRefund);

        /// <summary>Master Key: $ for each SHIFT key you grab (x gold).</summary>
        public static int KeyReward(PlayerStats s)
        {
            if (s == null || s.KeyGold <= 0) return 0;
            return Math.Max(0, (int)Math.Round(s.KeyGold * s.GoldMul, MidpointRounding.AwayFromZero));
        }

        // ---- Combos ----
        /// <summary>
        /// Midas Touch: +10% damage for every full $30 you hold... (milestone 9: was $50 up to +200%, then $60; milestone 11 halved
        /// the income, so the step halved too)
        /// </summary>
        public const int MidasStep = 20;
        public const float MidasBonusPerStep = 0.1f;
        /// <summary>...up to +150%.</summary>
        public const float MidasMaxBonus = 2f;
        /// <summary>Shift+4: $ per enemy shot a bomb erases, and per number it hits (x gold).</summary>
        public const int CashBombPerShot = 2;
        public const int CashBombPerHit = 5;

        /// <summary>Midas Touch's damage bonus for the $ held (0 without the combo): 0.1 per full $30, max 1.5.</summary>
        public static float MidasBonus(int money, PlayerStats s)
        {
            if (s == null || !s.Has(Combo.MidasTouch) || money <= 0) return 0f;
            return Math.Min(MidasMaxBonus, (money / MidasStep) * MidasBonusPerStep);
        }


        /// <summary>What a bomb pays with Shift+4 (0 without): per erased shot and per number hit, x gold.</summary>
        public static int CashBombPayout(int shotsErased, int numbersHit, PlayerStats s)
        {
            if (s == null || !s.Has(Combo.CashBomb)) return 0;
            int raw = Math.Max(0, shotsErased) * CashBombPerShot + Math.Max(0, numbersHit) * CashBombPerHit;
            return Math.Max(0, (int)Math.Round(raw * s.GoldMul, MidpointRounding.AwayFromZero));
        }

        /// <summary>Interest on banked $ after a cleared wave: floor(money x rate), capped.</summary>
        public static int Interest(int money, PlayerStats s)
        {
            if (s == null || s.InterestRate <= 0f || money <= 0) return 0;
            return Math.Min(Math.Max(0, s.InterestCap), (int)Math.Floor(money * s.InterestRate));
        }
    }
}
