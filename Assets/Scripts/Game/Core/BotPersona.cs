using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>When the bot presses SHIFT.</summary>
    public enum BotShift
    {
        /// <summary>Never (it forgets the key exists).</summary>
        Never,
        /// <summary>As soon as there's a bar and a number near: lots of short UPPERCASE, CAPS LOCK only by luck.</summary>
        Asap,
        /// <summary>Saves the meter for CAPS LOCK and spends it on a crowd, on Σ when it's open, or to get out of trouble.</summary>
        Save,
        /// <summary>The milestone 9-15 bot: CAPS LOCK the moment it's full, or a bar on a symbol (or Σ) that's close.</summary>
        Classic,
    }

    /// <summary>When the bot bombs (once a bomb card has unlocked them).</summary>
    public enum BotBomb
    {
        Never,
        /// <summary>When <see cref="BotPersona.BombShots"/> enemy shots are close (the old bot used 4).</summary>
        Panic,
        /// <summary>When shots that would land are close, it's low on HP and boxed in, or a crowd is on it; never two at once.</summary>
        Smart,
    }

    /// <summary>How the bot picks cards (a gold combo card is always taken).</summary>
    public enum BotPick
    {
        Random,
        /// <summary>Whatever adds the most damage now (offence tags, then rarity).</summary>
        GreedyDamage,
        /// <summary>Whatever completes or advances a combo it has started, else greedy.</summary>
        ComboSeeking,
        /// <summary>Health, armour, shields and resists first, then greedy.</summary>
        Defensive,
    }

    /// <summary>How the bot shops (see <see cref="ShopBot.Next(ShopContext, Func{ShopItem, ShopVerdict}, BotShop)"/>).</summary>
    public enum BotShop
    {
        /// <summary>Buys nothing.</summary>
        None,
        /// <summary>A patch when badly hurt, a shield when rich; hoards the rest.</summary>
        Frugal,
        /// <summary>The milestone 9 shopper: patch, a shield and a bomb, max HP, then top up.</summary>
        Sensible,
        /// <summary>Like sensible, but patches earlier and keeps full shields before max HP.</summary>
        Defensive,
    }

    /// <summary>
    /// A way of playing (milestone 16): how fast and how well the bot sees, aims, dodges, moves, uses SHIFT and bombs, and picks
    /// cards and shops. <see cref="BotPersonas"/> has the four the balance lab soaks with (a newcomer, a casual player, a
    /// competent one, an expert) and the old bot. Plain data; the bot is seeded, so a persona and a seed always play the same.
    /// </summary>
    public sealed class BotPersona
    {
        public string Id = "classic";
        public string Name = "CLASSIC";
        /// <summary>Seconds before it reacts to something new (a target, a shot coming, a stall).</summary>
        public float Reaction;
        /// <summary>Aim error (degrees, about one standard deviation), re-rolled a few times a second.</summary>
        public float AimError;
        /// <summary>Bullet dodging, 0 (none) to 1 (good): how far ahead it looks and how hard it steps aside.</summary>
        public float Dodge;
        /// <summary>How far it likes to stay from what it's shooting.</summary>
        public float Kite = 5f;
        /// <summary>0 holds its distance and circles; 1 walks in.</summary>
        public float Aggression = 0.5f;
        /// <summary>How hard it circles (strafes) round its target.</summary>
        public float Strafe = 0.5f;
        public BotShift Shift = BotShift.Classic;
        public BotBomb Bomb = BotBomb.Panic;
        /// <summary>Enemy shots within 4.5 that set off a panic bomb.</summary>
        public int BombShots = 4;
        public BotPick Pick = BotPick.Random;
        public BotShop Shop = BotShop.Sensible;
        /// <summary>How far it detours for a SHIFT key.</summary>
        public float KeyChase = 8f;
        /// <summary>Uses its dash (Space Bar) to get out of the way of a shot it can't step out of.</summary>
        public bool Dashes;
        /// <summary>The O: charges when things close in and launches out as soon as it can (only the launch is untouchable).</summary>
        public float ChargeGuard;
        /// <summary>Seconds of nothing landing (numbers alive) before it changes its approach (the corner fix; 0 = default 3.5).</summary>
        public float StallSeconds = 3.5f;

        public override string ToString() => Name;
    }

    /// <summary>The personas the balance lab soaks with (docs/BALANCE_REPORT.md).</summary>
    public static class BotPersonas
    {
        /// <summary>The bot as it was through milestone 15: perfect aim, no dodging, random picks, sensible shopping.</summary>
        public static readonly BotPersona Classic = new BotPersona
        {
            Id = "classic", Name = "CLASSIC", Reaction = 0f, AimError = 0f, Dodge = 0f, Kite = 5f, Aggression = 0.5f, Strafe = 0.5f,
            Shift = BotShift.Classic, Bomb = BotBomb.Panic, BombShots = 4, Pick = BotPick.Random, Shop = BotShop.Sensible,
            KeyChase = 8f, Dashes = false, ChargeGuard = 0f,
        };

        /// <summary>First time with the game: slow, wild aim, barely dodges, walks into things, mashes SHIFT, forgets bombs, picks whatever.</summary>
        public static readonly BotPersona Newcomer = new BotPersona
        {
            Id = "newcomer", Name = "NEWCOMER", Reaction = 0.5f, AimError = 16f, Dodge = 0.1f, Kite = 4.5f, Aggression = 0.8f, Strafe = 0.15f,
            Shift = BotShift.Asap, Bomb = BotBomb.Never, Pick = BotPick.Random, Shop = BotShop.Frugal, KeyChase = 4f, Dashes = false,
            ChargeGuard = 0f, StallSeconds = 5f,
        };

        /// <summary>Plays now and then: ok aim, steps out of the obvious now and then, picks the cards that hit harder, shops sensibly.</summary>
        public static readonly BotPersona Casual = new BotPersona
        {
            Id = "casual", Name = "CASUAL", Reaction = 0.4f, AimError = 10f, Dodge = 0.15f, Kite = 5f, Aggression = 0.6f, Strafe = 0.35f,
            Shift = BotShift.Asap, Bomb = BotBomb.Panic, BombShots = 6, Pick = BotPick.GreedyDamage, Shop = BotShop.Sensible,
            KeyChase = 7f, Dashes = false, ChargeGuard = 0.3f, StallSeconds = 4f,
        };

        /// <summary>Knows the game: good aim, dodges most shots, saves CAPS LOCK, goes for combos, dashes out of trouble.</summary>
        public static readonly BotPersona Competent = new BotPersona
        {
            Id = "competent", Name = "COMPETENT", Reaction = 0.2f, AimError = 4f, Dodge = 0.65f, Kite = 6.5f, Aggression = 0.45f,
            Strafe = 0.5f, Shift = BotShift.Save, Bomb = BotBomb.Panic, BombShots = 4, Pick = BotPick.ComboSeeking,
            Shop = BotShop.Sensible, KeyChase = 8f, Dashes = true, ChargeGuard = 0.6f, StallSeconds = 3.5f,
        };

        /// <summary>Plays a lot: quick, precise, dodges nearly everything, bombs and CAPS LOCKs at the right time, builds combos.</summary>
        public static readonly BotPersona Expert = new BotPersona
        {
            Id = "expert", Name = "EXPERT", Reaction = 0.12f, AimError = 2f, Dodge = 0.9f, Kite = 7f, Aggression = 0.4f, Strafe = 0.6f,
            Shift = BotShift.Save, Bomb = BotBomb.Smart, BombShots = 3, Pick = BotPick.ComboSeeking, Shop = BotShop.Defensive,
            KeyChase = 9f, Dashes = true, ChargeGuard = 0.9f, StallSeconds = 3f,
        };

        /// <summary>The soaks' four, weakest first.</summary>
        public static readonly IReadOnlyList<BotPersona> Lab = new[] { Newcomer, Casual, Competent, Expert };

        public static IEnumerable<BotPersona> All
        {
            get
            {
                yield return Classic;
                foreach (BotPersona p in Lab) yield return p;
            }
        }

        /// <summary>A persona by id ("casual"); the classic bot for anything unknown.</summary>
        public static BotPersona Get(string id)
        {
            if (!string.IsNullOrEmpty(id))
                foreach (BotPersona p in All)
                    if (string.Equals(p.Id, id.Trim(), StringComparison.OrdinalIgnoreCase)) return p;
            return Classic;
        }
    }

    /// <summary>
    /// How a persona picks a card (milestone 16; pure, EditMode-tested). Everyone takes a gold combo card; past that, random,
    /// the most damage, the combo it's building, or defence first.
    /// </summary>
    public static class BotPicker
    {
        private const UpgradeTag Offence = UpgradeTag.Damage | UpgradeTag.FireRate | UpgradeTag.Multishot | UpgradeTag.Crit |
                                           UpgradeTag.Explosive | UpgradeTag.Pierce | UpgradeTag.Burn | UpgradeTag.Poison |
                                           UpgradeTag.Shock | UpgradeTag.Spiral | UpgradeTag.Pattern | UpgradeTag.Orbit |
                                           UpgradeTag.Split | UpgradeTag.Homing | UpgradeTag.Ram | UpgradeTag.Launch | UpgradeTag.Turret;
        private const UpgradeTag Defence = UpgradeTag.Defense | UpgradeTag.Health | UpgradeTag.Resist | UpgradeTag.Shield |
                                           UpgradeTag.Thorns;

        /// <summary>The offer's index the persona takes.</summary>
        public static int Choose(IReadOnlyList<UpgradeDef> offer, DraftContext ctx, IReadOnlyList<UpgradeDef> pool, BotPick style,
            Random rng)
        {
            if (offer == null || offer.Count == 0) return -1;
            // A random roll is always drawn, so a seed's later picks don't depend on the style's choices.
            int random = rng != null ? rng.Next(offer.Count) : 0;
            for (int i = 0; i < offer.Count; i++)
                if (offer[i] != null && offer[i].IsCombo) return i; // anyone takes the gold card
            switch (style)
            {
                case BotPick.GreedyDamage: return Best(offer, d => OffenceScore(d));
                case BotPick.Defensive: return Best(offer, d => DefenceScore(d) * 10 + OffenceScore(d));
                case BotPick.ComboSeeking:
                {
                    int best = -1, bestScore = 0;
                    for (int i = 0; i < offer.Count; i++)
                    {
                        UpgradeDef d = offer[i];
                        if (d == null || ctx == null) continue;
                        List<ComboHint> hints = ComboRules.HintsFor(d, ctx, pool);
                        // Completing a combo beats advancing a started one beats starting one.
                        int score = 0;
                        foreach (ComboHint h in hints)
                            score = Math.Max(score, h.Completes ? 30 : h.Started ? 20 : 10);
                        // Milestone 18: a player who knows the O builds its ram first (soaks: competent and expert O bots chased
                        // the shockwave combos its built-in Carriage Return half-completes, and won a quarter of their runs
                        // without a ram card, all of them with one).
                        // Its own cards (Swash, Dot Leader, the launch cards) next, as good as advancing a combo.
                        if (ctx.Character == UpgradeFor.Roller && (d.Tags & UpgradeTag.Ram) != 0) score = Math.Max(score, RamFirst);
                        else if (ctx.Character == UpgradeFor.Roller && d.For == UpgradeFor.Roller) score = Math.Max(score, OCardNext);
                        // Milestone 22: the T's own cards (more turrets, sooner, tougher) the same way.
                        else if (ctx.Character == UpgradeFor.Turret && d.For == UpgradeFor.Turret) score = Math.Max(score, OCardNext);
                        if (score == 0) continue;
                        score += OffenceScore(d);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = i;
                        }
                    }
                    return best >= 0 ? best : Best(offer, d => OffenceScore(d));
                }
                default: return random;
            }
        }

        /// <summary>What a combo-seeking O makes of a ram card: as good as finishing a combo.</summary>
        public const int RamFirst = 30;
        /// <summary>... and of the O's other own cards (milestone 18): as good as advancing a combo it has started.</summary>
        public const int OCardNext = 20;

        /// <summary>How much a card adds to killing (offence tags, rarer is better, spare cards last).</summary>
        public static int OffenceScore(UpgradeDef d)
        {
            if (d == null) return -100;
            if (d.IsFallback) return -10;
            int score = Bits(d.Tags & Offence) * 3 + d.Tier * 2;
            if ((d.Tags & UpgradeTag.Damage) != 0) score += 3;
            return score;
        }

        public static int DefenceScore(UpgradeDef d) => d == null || d.IsFallback ? 0 : Bits(d.Tags & Defence);

        private static int Best(IReadOnlyList<UpgradeDef> offer, Func<UpgradeDef, int> score)
        {
            int best = 0, bestScore = int.MinValue;
            for (int i = 0; i < offer.Count; i++)
            {
                int s = score(offer[i]);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = i;
                }
            }
            return best;
        }

        private static int Bits(UpgradeTag t)
        {
            ulong v = (ulong)t;
            int n = 0;
            while (v != 0)
            {
                v &= v - 1;
                n++;
            }
            return n;
        }
    }
}
