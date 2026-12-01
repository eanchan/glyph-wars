using System;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Your health on a 100-point scale (milestone 11; it was 8 HP, so a hit was 1-4 of them and there was no room for a
    /// small hit or a big one). Every number that hurts or heals the letter lives here, so the scale reads in one place.
    /// The table was set about x12 the old values (the old difficulty) with some spread — a pellet stings, a dash
    /// hurts — and the dashing ^ lower on purpose (it was 3 of 8 HP). Enemy-side damage (your shots, numbers' HP) is
    /// unchanged. Symbol powers still scale with the wave's power; Σ's hits with <see cref="SigmaRules.Damage"/>.
    /// </summary>
    public static class PlayerHp
    {
        /// <summary>A letter's base max HP (A and O).</summary>
        public const int Base = 100;

        // ---------- What hurts you ----------

        /// <summary>A digit bumping into you (was 1).</summary>
        public const int DigitTouch = 12;
        /// <summary>A symbol's touch (was 2).</summary>
        public const int SymbolTouch = 20;
        /// <summary>The * star's pellets (was 1).</summary>
        public const int Pellet = 8;
        /// <summary>The $'s ¢ (was 1): it also costs you $ (<see cref="Economy.CentCost"/>).</summary>
        public const int Cent = 6;
        /// <summary>Milestone 26: the &amp;'s small slow shot.</summary>
        public const int SplitterShot = 6;
        /// <summary>The ! blade's swing (was 2).</summary>
        public const int BatSwing = 20;
        /// <summary>One of the %'s ring of o's (was 1).</summary>
        public const int OrbitTouch = 8;
        /// <summary>The ^'s dash (was 3: too strong) and its burning streak (was 1).</summary>
        public const int DasherDash = 18;
        public const int DasherStreak = 6;
        /// <summary>A bracket link's beam (was 2).</summary>
        public const int BracketBeam = 16;
        /// <summary>Milestone 17: a ) charging into you (the ^'s dash is 18: the 0 is the toughest number).</summary>
        public const int BracketCharge = 22;
        /// <summary>2026-12-01: a powered )'s pulse reaching you.</summary>
        public const int BracketPulse = 14;
        /// <summary>
        /// Milestone 19: a linked ) zapping you: this, plus <see cref="BracketZapPerLink"/> for every other ) it's linked to
        /// (one link 14, two 20, three 26).
        /// </summary>
        public const int BracketZap = 8, BracketZapPerLink = 6;
        /// <summary>A volatile number's blast (was 2).</summary>
        public const int Volatile = 18;
        /// <summary>A HEAVY number's shot (deep endless; was 2).</summary>
        public const int HeavyShot = 20;

        // Σ (before its power: SigmaRules.Damage)
        public const int SigmaTouch = 22;
        public const int SigmaShot = 10;
        public const int SigmaBlade = 22;
        public const int SigmaDash = 30;
        public const int SigmaStreak = 10;
        // Milestone 15: its new moves and the boss-sized symbol powers.
        public const int SigmaSweep = 20;
        public const int SigmaTurret = 10;
        public const int SigmaHighlight = 24;
        public const int SigmaLink = 16;
        /// <summary>Milestone 19: 26 → 36 (the beam sword is the big one).</summary>
        public const int SigmaBigSwing = 36;
        public const int SigmaBigOrbit = 18;
        public const int SigmaBigDash = 24;
        public const int SigmaBigSplit = 12;
        public const int SigmaBigTrap = 18;

        // ---------- What heals you, and the HP upgrades ----------

        /// <summary>
        /// After each cleared wave (was 2 of 8: a quarter; then a fifth, 20). Milestone 19: none ("make there be no regeneration by
        /// default"); the cards that heal after a wave (Bulletproof) and the shop's PATCH still do.
        /// </summary>
        public const int HealBetweenWaves = 0;
        /// <summary>Bulletproof's extra heal after each wave (was 1).</summary>
        public const int RegenStep = 10;
        /// <summary>One max-HP step (+1 max HP before): Save Point, Slab Serif, the shop.</summary>
        public const int MaxHpStep = 10;
        /// <summary>White-Out: a SHIFT heals this (CAPS LOCK x<see cref="ShiftRules.CapsHealMul"/>; was 1).</summary>
        public const int ShiftHeal = 8;

        // ---------- Your armour ----------

        /// <summary>Each point of armour takes this much off a hit (was 1 of 8 HP).</summary>
        public const int ArmorPoint = 4;

        /// <summary>The HUD's danger colour below this share of max HP.</summary>
        public const float DangerFraction = 0.25f;

        /// <summary>A symbol power's hit at a wave's power (at least 1).</summary>
        public static int Scaled(int baseDamage, float power) =>
            Math.Max(1, (int)Math.Round(baseDamage * Math.Max(0f, power), MidpointRounding.AwayFromZero));

        /// <summary>Low on health (the HP bar turns red).</summary>
        public static bool InDanger(int hp, int max) => max > 0 && hp > 0 && hp <= Math.Max(1, (int)Math.Ceiling(max * DangerFraction));
    }
}
