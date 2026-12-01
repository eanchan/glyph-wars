using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Every upgrade in the game, as data in code. Order is stable (the draft walks it in order, so offers are
    /// deterministic for a seed). Names are unique, descriptions short and concrete, text ASCII (the font is).
    /// New upgrade = one line here + whatever stat it needs in <see cref="PlayerStats"/> read by gameplay.
    /// </summary>
    public static class UpgradeCatalog
    {
        private static readonly UpgradeDef[] Defs =
        {
            // ---------------- Tier 1: basics ----------------
            // Offense
            T1("bold", "Bold", "+25% damage.", UpgradeTag.Damage, 5, UpgradeFor.Any, "B",
                (s, _) => s.DamageMul += 0.25f),
            T1("extra_bold", "Extra Bold", "+1 damage on every hit.", UpgradeTag.Damage, 3, UpgradeFor.Any, "B+",
                (s, _) => s.DamageFlat += 1f, "bold"),
            T1("autorepeat", "Autorepeat", "+20% fire rate.", UpgradeTag.FireRate, 4, UpgradeFor.Shooter, ">>",
                (s, _) => s.FireRateMul += 0.2f),
            T1("ctrl_c", "Ctrl+C", "+1 projectile per shot.", UpgradeTag.Multishot, 3, UpgradeFor.Shots, "^C",
                (s, _) => s.ExtraProjectiles += 1),
            T1("tracking", "Tracking", "+2 projectiles in a wide fan, but -20% range.", UpgradeTag.Multishot | UpgradeTag.Shot, 2,
                UpgradeFor.Shots, "<>", (s, _) => { s.ExtraProjectiles += 2; s.SpreadAdd += 24f; s.RangeMul -= 0.2f; }, "ctrl_c"),
            T1("italic", "Italic", "Shots 30% faster (and further), +15% fire rate, spread 25% tighter.", UpgradeTag.Shot, 3, UpgradeFor.Shots, "/",
                (s, _) => { s.ShotSpeedMul += 0.3f; s.FireRateMul += 0.15f; s.SpreadMul *= 0.75f; }),
            T1("point_72", "72 Point", "Shots 35% bigger: easier to land.", UpgradeTag.Shot | UpgradeTag.Size, 3, UpgradeFor.Shots, "Aa",
                (s, _) => s.ShotSizeMul += 0.35f, "italic"),

            // Defense and body
            T1("leading", "Leading", "+20 max HP, healed now.", UpgradeTag.Health, 5, UpgradeFor.Any, "HP",
                (s, _) => s.MaxHpAdd += 20),
            T1("em_space", "Em Space", "+12% move speed.", UpgradeTag.Mobility, 3, UpgradeFor.Any, "[ ]",
                (s, _) => s.MoveSpeedMul += 0.12f),
            T1("small_caps", "Small Caps", "Shrink 20%: a smaller target. -10 max HP.", UpgradeTag.Size | UpgradeTag.Defense, 2,
                UpgradeFor.Any, "a", (s, _) => { s.SizeMul *= 0.8f; s.MaxHpAdd -= 10; }, "em_space"),
            T1("headline", "Headline", "Grow 30% and +30 max HP. A bigger target, too.", UpgradeTag.Size | UpgradeTag.Health, 2,
                UpgradeFor.Any, "H1", (s, _) => { s.SizeMul *= 1.3f; s.MaxHpAdd += 30; }, "leading"),
            T1("slab_serif", "Slab Serif", "Armor: hits deal 4 less, small ones can glance off. +10 max HP.", UpgradeTag.Defense, 2,
                UpgradeFor.Any, "T", (s, _) => { s.Armor += 1; s.MaxHpAdd += PlayerHp.MaxHpStep; }),
            // Milestone 16: 3 → 6 (the soaks: 1% of the damage it was owned for, and the worst win lift of any card).
            T1("sharp_serifs", "Sharp Serifs", "Numbers that touch you take 6 damage.", UpgradeTag.Defense | UpgradeTag.Thorns, 3,
                UpgradeFor.Any, "/|\\", (s, _) => s.Thorns += 6),


            // SHIFT and keys
            T1("sticky_keys", "Sticky Keys", "+30% SHIFT from each key.", UpgradeTag.Shift, 3, UpgradeFor.Any, "+S",
                (s, _) => s.ShiftGainMul += 0.3f),
            T1("autocomplete", "Autocomplete", "SHIFT keys within 3 units fly to you.", UpgradeTag.Keys, 3, UpgradeFor.Any, "~>",
                (s, _) => s.MagnetRadius += 3f),
            T1("all_caps", "All Caps", "SHIFT lasts 20% longer, CAPS LOCK 30% longer.", UpgradeTag.Caps | UpgradeTag.Shift, 3, UpgradeFor.Any, "ABC",
                (s, _) => { s.ShiftDurationMul += 0.2f; s.CapsDurationMul += 0.3f; }),
            T1("num_lock", "Num Lock", "Numbers can't grab a SHIFT key for 4 s after it appears.", UpgradeTag.Keys, 2,
                UpgradeFor.Any, "[#]", (s, _) => s.KeyGrabDelay += 4f, "autocomplete"),

            // Shockwave on SHIFT (the O has one built in)
            T1("carriage_return", "Carriage Return", "SHIFT and bombs send out a shockwave: 6 damage, pushes back, erases shots.",
                UpgradeTag.Ripple | UpgradeTag.Shift, 1, UpgradeFor.Shooter | UpgradeFor.Turret, "CR", (s, _) => s.RippleOnShift = true),
            T1("impact", "Impact", "SHIFT shockwave +50% damage and +20% radius.", UpgradeTag.Ripple, 3, UpgradeFor.Any, "(( ))",
                (s, _) => { s.RippleDamageMul += 0.5f; s.RippleRadiusMul += 0.2f; }, "carriage_return").AfterFamily(UpgradeFamily.Shift, 1),

            // Money
            T1("royalties", "Royalties", "+25% $ from kills and leftover SHIFT.", UpgradeTag.Gold, 4, UpgradeFor.Any, "$+",
                (s, _) => s.GoldMul += 0.25f),
            T1("compound", "Compound", "After each wave, +10% interest on your $ (max 30). Levels raise both.", UpgradeTag.Gold, 3, UpgradeFor.Any, "$%",
                (s, _) => { s.InterestRate += 0.1f; s.InterestCap += 30; }),

            // Shields, bombs and the shop
            T1("outline", "Outline", "Start each wave with a shield: it blocks one whole hit.", UpgradeTag.Shield | UpgradeTag.Defense, 2,
                UpgradeFor.Any, "(o)", (s, _) => s.ShieldCharges += 1),
            // 2026-12-01 (playtest: "builds around shields ... shields regenerating over time ... a shockwave on shield trigger").
            T1("safe_margin", "Safe Margin", "+1 s safe after a shield breaks.", UpgradeTag.Shield | UpgradeTag.Defense, 3,
                UpgradeFor.Any, "|( )|", (s, _) => s.ShieldGraceAdd += 1f),
            T1("reprint", "Reprint", "A broken shield grows back in 20 s.", UpgradeTag.Shield | UpgradeTag.Defense, 4,
                UpgradeFor.Any, "(+)", (s, n) => s.ShieldRegenSeconds = DefenseRules.ShieldRegenFor(n)).WithNoExtraLevels(),
            T1("embossed", "Embossed", "A breaking shield sends out your shockwave.", UpgradeTag.Shield | UpgradeTag.Ripple, 1,
                UpgradeFor.Any, "((o))", (s, _) => s.RippleOnShield = true),
            // Milestone 14: a run starts without bombs. Ctrl+Alt+Del unlocks them and opens the hidden bomb branch (every bomb
            // card also unlocks bombs itself, so the LAB can switch any of them on alone).
            T1("ctrl_alt_del", "Ctrl+Alt+Del", "Unlocks bombs: Q wipes every enemy shot and blasts what's near. +2 bombs now.",
                UpgradeTag.Bomb, 1, UpgradeFor.Any, "CAD", (s, _) => s.BombsUnlocked = true),
            T1("bigger_pockets", "Bigger Pockets", "Carry 1 more bomb, and get a bomb after every wave.", UpgradeTag.Bomb, 2,
                UpgradeFor.Any, "[*]", (s, _) => { s.BombsUnlocked = true; s.BombCapacity += 1; s.BombsPerWave += 1; }, "ctrl_alt_del"),
            T1("coupon_code", "Coupon Code", "Shop prices 15% off.", UpgradeTag.Shop, 3, UpgradeFor.Any, "-%",
                (s, _) => s.ShopDiscount += 0.15f),
            T1("ctrl_z", "Ctrl+Z", "1 free reroll on every between-waves screen.", UpgradeTag.Shop, 2,
                UpgradeFor.Any, "^Z", (s, _) => s.FreeRerolls += 1, "coupon_code"),

            // The O
            // Milestone 18: +25% (was +40%): the O's base ram is stronger now, and with +40% a stack the O was weak without it
            // (14% of the soaked runs won) and won two in three with it.
            T1("full_stop", "Full Stop", "Launch hits +25% damage.", UpgradeTag.Ram | UpgradeTag.Damage, 4, UpgradeFor.Roller, ".",
                (s, _) => s.RamDamageMul += 0.25f),
            T1("bullet_point", "Bullet Point", "Launch 25% faster and farther.", UpgradeTag.Launch, 3, UpgradeFor.Roller, "o>",
                (s, _) => s.LaunchSpeedMul += 0.25f),
            T1("hotkey", "Hotkey", "Launch charges 30% faster.", UpgradeTag.Launch, 2, UpgradeFor.Roller, "~",
                (s, _) => s.ChargeTimeMul *= 0.7f, "bullet_point"),

            // Bullet behaviours (milestone 3)
            T1("strikethrough", "Strikethrough", "Shots pierce 1 more number.", UpgradeTag.Pierce | UpgradeTag.Shot, 3,
                UpgradeFor.Shots, "-S-", (s, _) => s.Pierce += 1),
            T1("backspace", "Backspace", "Shots bounce off walls 2 more times. +15% range.", UpgradeTag.Bounce | UpgradeTag.Shot, 2,
                UpgradeFor.Shots, "<-", (s, _) => { s.WallBounces += 2; s.RangeMul += 0.15f; }),
            T1("ligature", "Ligature", "Shots curve toward numbers ahead of them.", UpgradeTag.Homing | UpgradeTag.Shot, 3,
                UpgradeFor.Shots, "fi", (s, _) => s.Homing += 100f),
            T1("hyphenate", "Hyphenate", "Hits split into 2 fragments that fan out (+1 per level).", UpgradeTag.Split, 3,
                UpgradeFor.Shots, "a-b", (s, n) => s.SplitOnHit += n == 1 ? 2 : 1),
            T1("exclamation", "Exclamation", "+10% chance to crit: a crit hits x2.", UpgradeTag.Crit | UpgradeTag.Damage, 4,
                UpgradeFor.Any, "!", (s, _) => s.CritChance += 0.1f),

            // Shot patterns
            T1("footnote", "Footnote", "Every few shots, +1 fired behind you.", UpgradeTag.Pattern, 3, UpgradeFor.Shooter, "[1]",
                (s, _) => s.RearShots += 1),
            T1("margin_notes", "Margin Notes", "+1 shot out of each side.", UpgradeTag.Pattern, 2, UpgradeFor.Shooter, "<|>",
                (s, _) => s.SideShots += 1, "footnote"),

            // The O's own takes on them
            T1("asterism", "Asterism", "Launching fires a ring of 6 sparks.", UpgradeTag.Pattern | UpgradeTag.Launch, 3,
                UpgradeFor.Roller, "*o*", (s, _) => s.LaunchShots += 6, "bullet_point"),
            T1("hard_return", "Hard Return", "Bouncing off a wall sprays 4 sparks.", UpgradeTag.Bounce | UpgradeTag.Launch, 3,
                UpgradeFor.Roller, "|<", (s, _) => s.BounceSparks += 4),

            // Milestone 18: the O's own cards (RollerRules, RollerExtras): a streak, a shove, a row of dots.
            T1("swash", "Swash", "Launches leave a burning streak: numbers on it take 3 damage, again and again.",
                UpgradeTag.Launch | UpgradeTag.Damage, 2, UpgradeFor.Roller, "~o", (s, _) => s.SwashLevel += 1),
            T1("tab", "Tab", "Rams knock numbers flying: a slam into a wall or a number hurts both and stuns.",
                UpgradeTag.Ram | UpgradeTag.Knockback | UpgradeTag.Damage, 2, UpgradeFor.Roller, "->|", (s, _) => s.TabLevel += 1).WithNoExtraLevels(),
            // 2026-12-01 (playtest: "O should get an extra charging ability ... it draws them in slightly").
            T1("pull_quote", "Pull Quote", "Charging a launch draws nearby numbers in.", UpgradeTag.Launch | UpgradeTag.Ram, 1,
                UpgradeFor.Roller, ">o<", (s, _) => s.PullQuote = true, "hotkey"),
            T2("dot_leader", "Dot Leader", "Launches drop 4 dots behind you (+1 a level) that burst on numbers: 6 damage.",
                UpgradeTag.Launch | UpgradeTag.Explosive, 2, UpgradeFor.Roller, ". . o", (s, _) => s.DotLeaderLevel += 1, "swash"),

            // Milestone 22: the T's own cards (TurretRules; Turret, TurretMoveset). The shot cards above work on its turret bolts.
            // Milestone 25: many fragile turrets that fire at the cursor; Ctrl+T, Reinforced Stem and Pin Tab redone, Tab Complete.
            T1("ctrl_t", "Ctrl+T", "New tab: a broken turret drops again at once.", UpgradeTag.Turret, 1, UpgradeFor.Turret, "^T",
                (s, _) => s.TurretRedrop = true),
            T1("tab_stop", "Tab Stop", "Turrets drop 30% sooner as you run.", UpgradeTag.Turret, 2,
                UpgradeFor.Turret, "|->", (s, _) => s.TurretDropMul *= TurretRules.TabStopMul),
            T1("f5", "F5", "Refresh: turrets reload 25% faster.", UpgradeTag.Turret | UpgradeTag.FireRate, 3, UpgradeFor.Turret, "F5",
                (s, _) => s.FireRateMul += 0.25f),
            T1("reinforced_stem", "Reinforced Stem", "Turrets take one more hit.", UpgradeTag.Turret | UpgradeTag.Defense, 3,
                UpgradeFor.Turret, "T+", (s, _) => s.TurretToughness += TurretRules.StemHits)
                .AfterFamily(UpgradeFamily.Turret, 1),
            T2("pin_tab", "Pin Tab", "+2 turrets.", UpgradeTag.Turret, 1, UpgradeFor.Turret, "[T]",
                (s, _) => s.TurretsExtra += TurretRules.PinTabTurrets),
            T2("tab_complete", "Tab Complete", "Turrets fire at the nearest number by themselves.", UpgradeTag.Turret, 1,
                UpgradeFor.Turret, "ab|", (s, _) => s.TabComplete = true),
            T2("decoy", "Decoy", "Turrets draw numbers from 50% further. You take 15% less while one draws.",
                UpgradeTag.Turret | UpgradeTag.Defense, 2, UpgradeFor.Turret, "(T)", (s, _) => s.DecoyLevel += 1),
            T2("tab_bomb", "Tab Bomb", "A turret that breaks or folds up bursts.",
                UpgradeTag.Turret | UpgradeTag.Explosive, 2, UpgradeFor.Turret, "*T*", (s, _) => s.TabBombLevel += 1),

            // Elements (milestone 4): a chance on every hit, for every letter (shots, fragments, blasts, daggers, rams)
            // Milestone 19: every element stronger (StatusRules) and likelier: 20/25/15/20% → 25/30/20/25%.
            T1("hot_type", "Hot Type", "Hits have a 25% chance to burn: 4 damage a second for 3 s.", UpgradeTag.Burn | UpgradeTag.Element, 3,
                UpgradeFor.Any, "^^^", (s, _) => s.BurnChance += 0.25f),
            T1("cold_type", "Cold Type", "Hits have a 30% chance to chill (slow). 4 chills freeze solid.", UpgradeTag.Chill | UpgradeTag.Element, 3,
                UpgradeFor.Any, "*.*", (s, _) => s.ChillChance += 0.3f),
            T1("electrotype", "Electrotype", "Hits have a 20% chance to shock: lightning arcs to 3 numbers nearby.",
                UpgradeTag.Shock | UpgradeTag.Element, 3, UpgradeFor.Any, "/\\/", (s, _) => s.ShockChance += 0.2f),
            T1("poison_pen", "Poison Pen", "Hits have a 25% chance to poison: stacking damage, +8% damage taken a stack.",
                UpgradeTag.Poison | UpgradeTag.Element, 3, UpgradeFor.Any, ".:.", (s, _) => s.PoisonChance += 0.25f),

            // Resistances and dodge
            T1("baseline", "Baseline", "Hold the line: the @'s pull is 40% weaker on you.", UpgradeTag.Resist | UpgradeTag.Mobility, 2,
                UpgradeFor.Any, "_@_", (s, _) => s.PullResist += 0.4f).AfterFamily(UpgradeFamily.Defense, 1),
            T1("grounding", "Grounding", "Beams (the !'s blade, bracket links, THE SUM's blades) deal 50% less damage.", UpgradeTag.Resist | UpgradeTag.Defense, 1,
                UpgradeFor.Any, "-|-", (s, _) => s.BeamResist += 0.5f).AfterFamily(UpgradeFamily.Defense, 1),
            T1("password", "Password", "The $ steals 60% less from you, and +$1 per kill.", UpgradeTag.Resist | UpgradeTag.Gold, 1,
                UpgradeFor.Any, "***", (s, _) => { s.StealResist += 0.6f; s.KillGoldFlat += 1; }),
            T1("padding", "Padding", "Touches and enemy shots deal 35% less damage.", UpgradeTag.Resist | UpgradeTag.Defense, 2,
                UpgradeFor.Any, "[_]", (s, _) => { s.ContactResist += 0.35f; s.ShotResist += 0.35f; }),

            // The numbers themselves
            T1("input_lag", "Input Lag", "Numbers move 15% slower.", UpgradeTag.Enemy | UpgradeTag.Mobility, 2, UpgradeFor.Any, "z z",
                (s, _) => s.EnemySpeedMul *= 0.85f),
            T1("typo", "Typo", "Numbers fumble 1 in 3 SHIFT keys they grab: the key breaks.", UpgradeTag.Enemy | UpgradeTag.Keys, 2,
                UpgradeFor.Any, "teh", (s, _) => s.SymbolChanceMul *= 0.67f),

            // SHIFT and the shockwave
            T1("paragraph", "Paragraph", "Every 8th kill sends out a shockwave around you (every 5th at level 2).", UpgradeTag.Ripple, 2,
                UpgradeFor.Any, "|P", (s, n) => s.RippleEveryKills = n == 1 ? 8 : 5).AfterFamily(UpgradeFamily.Shift, 2).WithOwnLevels(),
            T1("white_out", "White-Out", "SHIFT heals 8 HP; CAPS LOCK heals 24.", UpgradeTag.Shift | UpgradeTag.Health, 2,
                UpgradeFor.Any, "+[]", (s, _) => s.ShiftHeal += PlayerHp.ShiftHeal).AfterFamily(UpgradeFamily.Shift, 2),
            T1("run_on", "Run-On", "Every kill while SHIFTed adds 0.6 s to it.", UpgradeTag.Shift, 3, UpgradeFor.Any, "..>",
                (s, _) => s.ShiftOnKill += 0.6f),

            // Enemy affixes (milestone 6): counters, offered from the draft before their affix turns up (milestone 11: affixes
            // start on wave 6 with FROST; VOLATILE on 9; ARMORED and the healers in endless, on Σ's returns too)
            T1("antifreeze", "Antifreeze", "Immune to frost: icy numbers can't slow you. +5% move speed.", UpgradeTag.Resist | UpgradeTag.Mobility, 1,
                UpgradeFor.Any, "~*~", (s, _) => { s.FrostImmune = true; s.MoveSpeedMul += 0.05f; }).From(6),
            T1("sans_serif", "Sans Serif", "Your hits ignore armor: armored numbers take full damage.", UpgradeTag.Enemy | UpgradeTag.Damage, 1,
                UpgradeFor.Any, "[I]", (s, _) => s.IgnoreArmor = true).From(10),
            T1("blast_shield", "Blast Shield", "Volatile blasts can't hurt you, and they hit numbers 2x as hard.", UpgradeTag.Resist | UpgradeTag.Defense, 1,
                UpgradeFor.Any, "(!)", (s, _) => { s.VolatileImmune = true; s.VolatileDamageMul *= 2f; }).From(8),
            T1("bounty_hunter", "Bounty Hunter", "+$2 per mark on each number you delete, and +10% key drops from them.",
                UpgradeTag.Gold | UpgradeTag.Enemy, 3, UpgradeFor.Any, "$*", (s, _) => { s.AffixBounty += 2; s.AffixKeyDrop += 0.1f; }).From(6),
            T1("read_only", "Read-Only", "Numbers can't heal: no regenerating, no drinking your HP.", UpgradeTag.Enemy, 1,
                UpgradeFor.Any, "RO", (s, _) => s.NoEnemyHeal = true).From(10),

            // Milestone 10: keys and typesetting that change how you move, aim and use SHIFT (numbers in TypingRules)
            T1("space_bar", "Space Bar", "SPACE dashes you where you're heading: untouchable mid-dash. Recharges in 1.4 s.",
                UpgradeTag.Dash | UpgradeTag.Mobility, 2, UpgradeFor.Any, "[__]", (s, _) => s.DashLevel += 1),
            T1("word_wrap", "Word Wrap", "Shots that hit a wall come out of the opposite one, 25% harder. +1 wrap a level.",
                UpgradeTag.Wrap | UpgradeTag.Shot, 2, UpgradeFor.Shots, "|>|", (s, _) => s.WrapShots += 1),
            T1("underscore", "Underscore", "You trail a long _ line: numbers that cross it take 2 damage. Longer per level.",
                UpgradeTag.Trail, 3, UpgradeFor.Any, "__", (s, _) => s.TrailLevel += 1),
            T1("toggle_case", "Toggle Case", "Press SHIFT again to drop back early: what's left (less 1/4 bar) is saved.",
                UpgradeTag.Shift, 1, UpgradeFor.Any, "aA", (s, _) => s.ToggleCase = true),
            T1("scroll_lock", "Scroll Lock", "Stand still to lock in: +60% fire rate and +1 pierce until you move.",
                UpgradeTag.FireRate, 1, UpgradeFor.Shooter, "[L]", (s, _) => s.ScrollLock = true),
            T1("home_key", "Home Key", "After each launch you roll back to where it began, ramming all the way.",
                UpgradeTag.Launch | UpgradeTag.Ram, 1, UpgradeFor.Roller, "|<<", (s, _) => s.HomeKey = true, "bullet_point"),

            // Milestone 14: the dash branch. Every card named after a dash works through Space Bar's dash (there is no dash
            // without it), so they wait for it.
            T1("em_dash", "Em Dash", "Dash 40% further, bowling numbers aside: flung off your path, 2 hits each.",
                UpgradeTag.Dash | UpgradeTag.Knockback, 2, UpgradeFor.Any, "--", (s, _) => s.EmDash += 1, "space_bar"),
            T1("en_dash", "En Dash", "Dash twice in a row: +1 dash before it needs to recharge (+1 a level).",
                UpgradeTag.Dash | UpgradeTag.Mobility, 2, UpgradeFor.Any, "-", (s, _) => s.ExtraDashes += 1, "space_bar"),

            // ---------------- Tier 2: rare (after 2 picks, or right away if you own the prerequisite) ----------------
            T2("ctrl_v", "Ctrl+V", "Paste: +2 projectiles per shot.", UpgradeTag.Multishot, 1, UpgradeFor.Shots, "^V",
                (s, _) => s.ExtraProjectiles += 2, "ctrl_c"),
            T2("overtype", "Overtype", "Your shots erase enemy shots and keep going.", UpgradeTag.Shot | UpgradeTag.Defense, 1,
                UpgradeFor.Shots, "INS", (s, _) => s.ShotsClearShots = true),
            T2("payday", "Payday", "Leftover SHIFT pays double.", UpgradeTag.Gold | UpgradeTag.Shift, 1, UpgradeFor.Any, "$$",
                (s, _) => s.ShiftPayoutMul += 1f).AfterFamily(UpgradeFamily.Money, 1),
            // Bigger Pockets first: Font Bomb (no prerequisite, and a Damage tag) was the most dealt card in the game, and with the
            // broad Gold tag it made Shift+4 the commonest combo (the milestone-9 probe).
            T2("font_bomb", "Font Bomb", "Bombs +50% damage and +25% radius.", UpgradeTag.Bomb, 2, UpgradeFor.Any, "*!*",
                (s, _) => { s.BombsUnlocked = true; s.BombDamageMul += 0.5f; s.BombRadiusMul += 0.25f; }, "ctrl_alt_del"),
            T2("text_box", "Text Box", "Start each wave with 2 more shields.", UpgradeTag.Shield | UpgradeTag.Defense, 1, UpgradeFor.Any, "[o]",
                (s, _) => s.ShieldCharges += 2, "outline"),
            T2("cross_reference", "Cross-Reference", "Hits ricochet to the nearest other number.", UpgradeTag.Bounce, 3,
                UpgradeFor.Shots, "^>", (s, _) => s.Ricochets += 1, "backspace"),
            T2("ellipsis", "Ellipsis", "Each pull fires a quick burst of 3 (+1 per level); bursts come slower.",
                UpgradeTag.Pattern | UpgradeTag.FireRate, 2, UpgradeFor.Shooter, "...", (s, n) => s.BurstCount += n == 1 ? 2 : 1),
            T2("dingbats", "Dingbats", "2 daggers orbit you (+1 per level): 2 damage on touch, they block shots.",
                UpgradeTag.Orbit | UpgradeTag.Pattern, 3, UpgradeFor.Any, "+", (s, n) => s.OrbitShots += n == 1 ? 2 : 1),
            T2("spiral_bound", "Spiral Bound", "While firing, a spinning stream sprays shots all around you.",
                UpgradeTag.Spiral | UpgradeTag.Pattern, 3, UpgradeFor.Shooter, "~*~", (s, _) => s.SpiralShots += 1).AfterFamily(UpgradeFamily.Shots, 2),
            T2("page_break", "Page Break", "Hits explode: half damage to numbers nearby. Levels: bigger, harder.",
                UpgradeTag.Explosive, 3, UpgradeFor.Shots, "(*)", (s, n) =>
                {
                    if (n == 1) s.ExplodeRadius += 1.4f;
                    else { s.ExplodeRadius += 0.4f; s.ExplodeDamageMul += 0.25f; }
                }).WithOwnLevels(),
            T2("double_underline", "Double Underline", "Crits hit x3 instead of x2. +5% crit chance.", UpgradeTag.Crit | UpgradeTag.Damage, 1,
                UpgradeFor.Any, "==", (s, _) => { s.CritMul += 1f; s.CritChance += 0.05f; }, "exclamation"),
            T2("interrobang", "Interrobang", "+20% crit chance, crits +50% harder: launch hits crit too.", UpgradeTag.Crit | UpgradeTag.Ram, 2,
                UpgradeFor.Roller, "?!", (s, _) => { s.CritChance += 0.2f; s.CritMul += 0.5f; }, "full_stop"),

            // Elements
            T2("burn_in", "Burn-In", "Burns deal double damage, and +10% burn chance.", UpgradeTag.Burn | UpgradeTag.Damage, 2,
                UpgradeFor.Any, "^!^", (s, _) => { s.BurnDamageMul += 1f; s.BurnChance += 0.1f; }, "hot_type"),
            T2("freeze_frame", "Freeze Frame", "Every chill counts double, and +10% chill chance.", UpgradeTag.Chill, 2,
                UpgradeFor.Any, "|*|", (s, _) => { s.ChillStrength += 1; s.ChillChance += 0.1f; }, "cold_type"),
            T2("daisy_chain", "Daisy Chain", "Lightning arcs to 2 more numbers and hits 50% harder.", UpgradeTag.Shock, 2,
                UpgradeFor.Any, "o~o~o", (s, _) => { s.ShockChains += 2; s.ShockDamageMul += 0.5f; }, "electrotype"),
            T2("malware", "Malware", "+1 poison stack per poisoning, and poison ticks 50% harder.", UpgradeTag.Poison | UpgradeTag.Damage, 2,
                UpgradeFor.Any, "%!", (s, _) => { s.PoisonStrength += 1; s.PoisonDamageMul += 0.5f; }, "poison_pen"),
            T2("cmyk", "CMYK", "+5% chance to burn, chill, shock and poison; every element chance x1.3.", UpgradeTag.Element, 2,
                UpgradeFor.Any, "CMYK", (s, _) =>
                {
                    s.BurnChance += 0.05f;
                    s.ChillChance += 0.05f;
                    s.ShockChance += 0.05f;
                    s.PoisonChance += 0.05f;
                    s.ElementChanceMul += 0.3f;
                }).AfterFamily(UpgradeFamily.Elements, 2),

            // Defence, the numbers, keys
            T2("invisible_ink", "Invisible Ink", "12% chance to dodge any hit completely.", UpgradeTag.Resist | UpgradeTag.Defense, 3,
                UpgradeFor.Any, "( )", (s, _) => s.Dodge += 0.12f, "em_space"),
            T2("drop_cap", "Drop Cap", "Deleted numbers drop a SHIFT key 20% of the time.", UpgradeTag.Keys | UpgradeTag.Enemy, 2,
                UpgradeFor.Any, "Dd", (s, _) => s.KeyDropChance += 0.2f, "typo"),
            T2("master_key", "Master Key", "+40% SHIFT from each key, and every key you grab pays $3.", UpgradeTag.Keys | UpgradeTag.Shift | UpgradeTag.Gold, 2,
                UpgradeFor.Any, "$K", (s, _) => { s.ShiftGainMul += 0.4f; s.KeyGold += 3; }).AfterFamily(UpgradeFamily.Money, 1),

            // SHIFT and the shockwave
            T2("both_shifts", "Both Shifts", "+1 SHIFT bar. CAPS LOCK needs every bar, but lasts and hits 50% more per bar.",
                UpgradeTag.Shift | UpgradeTag.Caps, 2, UpgradeFor.Any, "^ ^", (s, _) => s.ExtraShiftBars += 1, "all_caps"),
            // Milestone 14: CAPS LOCK time from keys (Caps Forever's old trick, now a card of its own).
            T2("shift_lock", "Shift Lock", "In CAPS LOCK you can grab SHIFT keys: each adds 0.4 s of CAPS (+0.3 s a level).",
                UpgradeTag.Caps | UpgradeTag.Keys | UpgradeTag.Shift, 3, UpgradeFor.Any, "[^]",
                (s, n) => s.CapsKeySeconds += n == 1 ? 0.4f : 0.3f, "all_caps").WithOwnLevels(),
            T2("ice_caps", "Ice Caps", "Your SHIFT shockwave chills everything it hits 3 times over.", UpgradeTag.Ripple | UpgradeTag.Chill, 1,
                UpgradeFor.Any, "*CR*", (s, _) => s.RippleChill += 3, "carriage_return"),
            // Milestone 16: +25% → +60% (a dead pick in the soaks: no bot won with it).
            T2("highlighter", "Highlighter", "Your SHIFT shockwave +60% damage, and it applies all your elements.",
                UpgradeTag.Ripple | UpgradeTag.Element, 1, UpgradeFor.Any, "[H]",
                (s, _) => { s.RippleElements = true; s.RippleDamageMul += 0.6f; }, "carriage_return"),
            T2("double_space", "Double Space", "Your SHIFT shockwave echoes: another wave follows it (+1 per level).", UpgradeTag.Ripple, 2,
                UpgradeFor.Any, "((((", (s, _) => s.RippleEchoes += 1, "carriage_return"),
            T2("condensed", "Condensed", "Your SHIFT shockwave pulls numbers in, then slams down on them.", UpgradeTag.Ripple, 1,
                UpgradeFor.Any, ">||<", (s, _) => s.RippleImplode = true, "carriage_return"),
            T2("clear_formatting", "Clear Formatting", "+40% damage to marked numbers. One hit breaks a whole hex shield.",
                UpgradeTag.Enemy | UpgradeTag.Damage, 2, UpgradeFor.Any, "Tx",
                (s, _) => { s.AffixDamageMul += 0.4f; s.ShieldBreaker = true; }).From(6),

            // Milestone 10
            // After Bigger Pockets, like Font Bomb: a second way into Bomb doubled Shift+4 (12% of runs; the guard is 9%).
            T2("ctrl_x", "Ctrl+X", "Bombs cut every enemy shot they erase and paste it back at the numbers as yours.",
                UpgradeTag.Bomb, 1, UpgradeFor.Any, "^X", (s, _) => { s.BombsUnlocked = true; s.CutShots = true; }, "ctrl_alt_del"),
            T2("dead_key", "Dead Key", "A hit that would delete you spends a full SHIFT bar instead: you live on 1 HP.",
                UpgradeTag.Shift | UpgradeTag.Defense, 1, UpgradeFor.Any, "`", (s, _) => s.DeadKey = true, "toggle_case"),
            T2("text_cursor", "Text Cursor", "A blinking cursor follows your aim and zaps numbers near it (faster per level).",
                UpgradeTag.Cursor, 2, UpgradeFor.Any, "I", (s, _) => s.CursorLevel += 1),

            // Milestone 14: the rest of the bomb branch (behind Ctrl+Alt+Del)
            T2("letter_bomb", "Letter Bomb", "Bombs scatter 4 letter bombs round you that go off a beat later (+2 a level).",
                UpgradeTag.Bomb, 2, UpgradeFor.Any, "[@]", (s, n) => { s.BombsUnlocked = true; s.LetterBombs += n == 1 ? 4 : 2; }, "ctrl_alt_del"),
            T2("autosave", "Autosave", "A bomb comes back every 25 s of a wave (15 s at level 2) while you have room.",
                UpgradeTag.Bomb, 2, UpgradeFor.Any, "[S]", (s, n) => { s.BombsUnlocked = true; s.BombRechargeSeconds = n == 1 ? 25f : 15f; })
                .AfterAny("bigger_pockets", "letter_bomb").WithOwnLevels(),

            // ---------------- Tier 3: epic (after 3 picks, and own an upgrade sharing a tag) ----------------
            T3("printing_press", "Printing Press", "+2 projectiles and +30% fire rate.", UpgradeTag.Multishot | UpgradeTag.FireRate, 1,
                UpgradeFor.Shots, "[==]", (s, _) => { s.ExtraProjectiles += 2; s.FireRateMul += 0.3f; }, "ctrl_v"),
            T3("bulletproof", "Bulletproof", "+30 max HP, armor +1, heal 10 more after each wave.", UpgradeTag.Defense | UpgradeTag.Health, 1,
                UpgradeFor.Any, "[+]", (s, _) => { s.MaxHpAdd += 30; s.Armor += 1; s.RegenPerWave += PlayerHp.RegenStep; }).AfterFamily(UpgradeFamily.Defense, 2),
            T3("heavy_metal", "Heavy Metal", "Launch hits +60% damage, grow 20%, +20 max HP.", UpgradeTag.Ram | UpgradeTag.Size, 1,
                UpgradeFor.Roller, "OO", (s, _) => { s.RamDamageMul += 0.6f; s.SizeMul *= 1.2f; s.MaxHpAdd += 20; }, "full_stop"),
            T3("wingdings", "Wingdings", "+3 orbiting daggers, and every dagger hits twice as hard.", UpgradeTag.Orbit | UpgradeTag.Pattern, 1,
                UpgradeFor.Any, "+++", (s, _) => { s.OrbitShots += 3; s.OrbitDamageMul += 1f; }, "dingbats"),
            T3("chain_letter", "Chain Letter", "+2 ricochets, +1 pierce and +2 wall bounces on every shot.",
                UpgradeTag.Bounce | UpgradeTag.Pierce, 1, UpgradeFor.Shots, "o-o-o",
                (s, _) => { s.Ricochets += 2; s.Pierce += 1; s.WallBounces += 2; }, "cross_reference"),
            T3("hot_metal", "Hot Metal", "Hits explode bigger (+1 radius) and the blast deals full damage.",
                UpgradeTag.Explosive | UpgradeTag.Damage, 1, UpgradeFor.Shots, "(!)",
                (s, _) => { s.ExplodeRadius += 1f; s.ExplodeDamageMul += 1f; }, "page_break"),
            T3("fine_print", "Fine Print", "+2 fragments per split, and fragments hit as hard as the shot.",
                UpgradeTag.Split | UpgradeTag.Damage, 1, UpgradeFor.Shots, "a-b-c",
                (s, _) => { s.SplitOnHit += 2; s.FragmentDamageMul += 1f; }, "hyphenate"),
            T3("marginalia", "Marginalia", "+1 rear shot, +1 shot out of each side and +1 spiral arm.",
                UpgradeTag.Pattern | UpgradeTag.Spiral, 1, UpgradeFor.Shooter, "[=]",
                (s, _) => { s.RearShots += 1; s.SideShots += 1; s.SpiralShots += 1; }).AfterAny("margin_notes", "spiral_bound"),

            // Elements: each one's build-definer
            T3("firewall", "Firewall", "+15% burn chance. A burning number that dies sets the numbers near it alight.",
                UpgradeTag.Burn | UpgradeTag.Element, 1, UpgradeFor.Any, "#^#",
                (s, _) => { s.BurnChance += 0.15f; s.BurnSpread = 3.5f; }, "hot_type"),
            T3("freeze_pane", "Freeze Pane", "+15% chill chance. Frozen numbers shatter when deleted: 10 damage around.",
                UpgradeTag.Chill | UpgradeTag.Element, 1, UpgradeFor.Any, "[#]*",
                (s, _) => { s.ChillChance += 0.15f; s.ShatterDamage += 10; }, "cold_type"),
            // Milestone 16: +15% / 0.5 s → +25% / 0.8 s (an epic that measured below the plain cards it sits behind).
            T3("power_surge", "Power Surge", "+25% shock chance. Lightning stuns everything it hits for 0.8 s.",
                UpgradeTag.Shock | UpgradeTag.Element, 1, UpgradeFor.Any, "/!\\",
                (s, _) => { s.ShockChance += 0.25f; s.ShockStun += 0.8f; }, "electrotype"),
            T3("going_viral", "Going Viral", "+15% poison chance. A poisoned number that dies passes its poison on.",
                UpgradeTag.Poison | UpgradeTag.Element, 1, UpgradeFor.Any, "%>%",
                (s, _) => { s.PoisonChance += 0.15f; s.PoisonSpread = true; }, "poison_pen"),

            // Milestone 10
            T3("drop_shadow", "Drop Shadow", "A shadow trails you and fires every volley again a beat later, at 60%.",
                UpgradeTag.Pattern | UpgradeTag.Multishot, 1, UpgradeFor.Shooter, "A'", (s, _) => s.DropShadow = true).AfterFamily(UpgradeFamily.Shots, 2),

            // ---------------- Tier 4: COMBOS (gold; offered once the recipe is owned, with a guaranteed slot) ----------------
            // Each recipe part is filled by a different upgrade you own (ComboRules). Milestone 14: a combo's power comes from its
            // parts. Picking one adds only its signature, the one effect that ties its ingredients together, and no stats at
            // all (EditMode-tested). Behaviour lives where it happens (Combo flags on PlayerStats).
            Combo("firestorm", "Firestorm", "Blasts set all they hit alight. Burning numbers erupt when deleted.",
                Core.Combo.Firestorm, UpgradeFor.Shots, "^(*)^", Recipe(Tag(UpgradeTag.Burn), Tag(UpgradeTag.Explosive))),
            Combo("supercell", "Supercell", "Every fragment is lightning: each fragment hit chains to 2 more numbers.",
                Core.Combo.Supercell, UpgradeFor.Shots, "/\\/*", Recipe(Tag(UpgradeTag.Shock), Tag(UpgradeTag.Split))),
            Combo("bullet_hell", "Bullet Hell", "Every 0.5 s, firing or not, a ring of 14 shots bursts out (+1 per projectile).",
                Core.Combo.BulletHell, UpgradeFor.Shooter, "o*o*o", Recipe(Tag(UpgradeTag.Multishot), Tag(UpgradeTag.Spiral))),
            Combo("event_horizon", "Event Horizon", "Gravity shots: they drag what they pierce, then collapse into black holes.",
                Core.Combo.EventHorizon, UpgradeFor.Shots, "(-O-)", Recipe(Tag(UpgradeTag.Homing), Tag(UpgradeTag.Pierce))),
            Combo("ricochet_rapture", "Ricochet Rapture", "Crits ricochet to the next number; every bounce or ricochet crits harder still.",
                Core.Combo.RicochetRapture, UpgradeFor.Shots, "!<>!", Recipe(Tag(UpgradeTag.Bounce), Tag(UpgradeTag.Crit))),
            Combo("plague", "Plague", "Blasts poison. Poisoned numbers burst into toxic clouds when deleted.",
                Core.Combo.Plague, UpgradeFor.Shots, "(%)", Recipe(Tag(UpgradeTag.Poison), Tag(UpgradeTag.Explosive))),
            // Milestone 14: dots and dashes. The dots are Ellipsis' bursts, the dash is Space Bar's (it was a crit at a burst's end).
            Combo("morse_code", "Morse Code", "Every dash taps out Morse: dot, dot, then a huge dash shot that pierces all.",
                Core.Combo.MorseCode, UpgradeFor.Shooter, "..-", Recipe(Upgrade("ellipsis", "Ellipsis"), Tag(UpgradeTag.Dash)),
                UpgradeTag.Pattern),
            Combo("midas_touch", "Midas Touch", "Wealth is power: +10% damage for every $20 you hold (up to +200%).",
                Core.Combo.MidasTouch, UpgradeFor.Any, "$$$", Recipe(Upgrade("compound", "Compound"), Tag(UpgradeTag.Gold))),
            // Milestone 14: keys in CAPS LOCK are Shift Lock's now; Caps Forever turns Run-On's kills into blasts.
            Combo("caps_forever", "Caps Forever", "In CAPS LOCK every number you delete bursts in a gold shockwave.",
                Core.Combo.CapsForever, UpgradeFor.Any, "CAPS", Recipe(Tag(UpgradeTag.Caps), Upgrade("run_on", "Run-On"))),
            Combo("absolute_zero", "Absolute Zero", "Shockwaves freeze everything solid; frozen numbers are brittle: 4x damage.",
                Core.Combo.AbsoluteZero, UpgradeFor.Any, "0 K", Recipe(Tag(UpgradeTag.Chill), Tag(UpgradeTag.Ripple))),
            Combo("thorn_shell", "Thorn Shell", "A breaking shield bursts in a ring of thorns: 14 damage, plus twice your thorns.",
                Core.Combo.ThornShell, UpgradeFor.Any, "(/|\\)", Recipe(Tag(UpgradeTag.Shield), Tag(UpgradeTag.Thorns))),
            Combo("tesla_coil", "Tesla Coil", "Lightning arcs between your daggers and to every number near them.",
                Core.Combo.TeslaCoil, UpgradeFor.Any, "+~+", Recipe(Tag(UpgradeTag.Shock), Tag(UpgradeTag.Orbit))),
            Combo("heat_wave", "Heat Wave", "Shockwaves are fire: all they touch burns, and a ring of flame stays 4 s.",
                Core.Combo.HeatWave, UpgradeFor.Any, "((^))", Recipe(Tag(UpgradeTag.Burn), Tag(UpgradeTag.Ripple))),
            Combo("shift_4", "Shift+4", "Bombs pay out: $2 for every shot they erase, $5 for every number they hit.",
                Core.Combo.CashBomb, UpgradeFor.Any, "[$*]", Recipe(Tag(UpgradeTag.Bomb), Tag(UpgradeTag.Gold))),
            Combo("pinball_wizard", "Pinball Wizard", "Launch bounces keep the launch going: +75% damage per bounce, hits again.",
                Core.Combo.PinballWizard, UpgradeFor.Roller, "|o|", Recipe(Tag(UpgradeTag.Bounce), Tag(UpgradeTag.Ram))),
            Combo("wrecking_ball", "Wrecking Ball", "Launches smash through numbers; every hit sends a shockwave as big as you.",
                Core.Combo.WreckingBall, UpgradeFor.Roller, "~~O", Recipe(Tag(UpgradeTag.Size), Tag(UpgradeTag.Ram))),
            // Milestone 10: combos on the new mechanics
            Combo("cut_and_paste", "Cut & Paste", "Dashes cut numbers you pass through for 7x a hit, and paste a ring of shots.",
                Core.Combo.CutAndPaste, UpgradeFor.Any, "8<", Recipe(Tag(UpgradeTag.Dash), Tag(UpgradeTag.Pattern))),
            Combo("infinite_scroll", "Infinite Scroll", "Shots lap the arena up to 8 times, and every lap renews their pierce.",
                Core.Combo.InfiniteScroll, UpgradeFor.Shots, "~|~", Recipe(Tag(UpgradeTag.Wrap), Tag(UpgradeTag.Pierce))),
            Combo("live_wire", "Live Wire", "Your line is live: lightning arcs off it into every number close to it.",
                Core.Combo.LiveWire, UpgradeFor.Any, "_/\\_", Recipe(Tag(UpgradeTag.Trail), Tag(UpgradeTag.Shock))),
            // Milestone 27 (playtest: "Redacted doesn't make sense with that cursor ability"): ink + a bomb = a page blacked out.
            // It was Bomb + Cursor (the Text Cursor's zaps).
            Combo("redacted", "Redacted", "Bombs black out every number for 4 s: they can't act and take 2.5x damage.",
                Core.Combo.Redacted, UpgradeFor.Any, "[##]", Recipe(Tag(UpgradeTag.Bomb), Upgrade("invisible_ink", "Invisible Ink")),
                UpgradeTag.Resist),
            // Milestone 22: the T's combo
            Combo("tab_stack", "Tab Stack", "Turrets standing close fire as one: when one fires, its neighbours fire with it.",
                Core.Combo.TabStack, UpgradeFor.Turret, "TTT", Recipe(Upgrade("ctrl_t", "Ctrl+T"), Upgrade("f5", "F5")),
                UpgradeTag.Turret | UpgradeTag.FireRate),
        };

        /// <summary>
        /// Spare cards: never in the normal pool, dealt only when it can't fill an offer (a long endless run maxes everything),
        /// so the between-waves screen always has 3 cards. Repeatable, small and always useful.
        /// </summary>
        private static readonly UpgradeDef[] Spares =
        {
            new UpgradeDef("spare_change", "Spare Change", "+$25 now.", 1, UpgradeTag.Gold, (s, _) => { }, FallbackStacks,
                UpgradeFor.Any, "$").AsFallback(25),
            new UpgradeDef("save_point", "Save Point", "+10 max HP, healed now.", 1, UpgradeTag.Health, (s, _) => s.MaxHpAdd += PlayerHp.MaxHpStep,
                FallbackStacks, UpgradeFor.Any, "+HP").AsFallback(),
            new UpgradeDef("overclock", "Overclock", "+5% damage. Stacks forever.", 1, UpgradeTag.Damage, (s, _) => s.DamageMul += 0.05f,
                FallbackStacks, UpgradeFor.Any, "%+").AsFallback(),
        };

        /// <summary>How often a spare card can be taken (in practice: forever).</summary>
        public const int FallbackStacks = 999;

        private static readonly Dictionary<string, UpgradeDef> ById = BuildIndex();

        /// <summary>Every regular upgrade (the draft pool). Spare cards are <see cref="Fallbacks"/>.</summary>
        public static IReadOnlyList<UpgradeDef> All => Defs;

        /// <summary>The spare cards (repeatable +$25, +10 max HP, +5% damage) that top up an offer when the pool runs dry.</summary>
        public static IReadOnlyList<UpgradeDef> Fallbacks => Spares;

        /// <summary>
        /// 2026-12-01 (playtest: "remove ones that overlap a lot or aren't novel"): still defined (saves, tests, the LAB), never
        /// dealt. Extra Bold is Bold again; Master Key is Sticky Keys again; Bulletproof is
        /// Leading and Slab Serif in one.
        /// </summary>
        public static readonly HashSet<string> Retired = new HashSet<string> { "extra_bold", "master_key", "bulletproof" };
        public static bool IsRetired(UpgradeDef def) => def != null && Retired.Contains(def.Id);

        public static UpgradeDef Get(string id) =>
            id != null && ById.TryGetValue(id, out UpgradeDef d) ? d : throw new KeyNotFoundException($"No upgrade '{id}'");

        public static bool TryGet(string id, out UpgradeDef def)
        {
            def = null;
            return id != null && ById.TryGetValue(id, out def);
        }

        private static Dictionary<string, UpgradeDef> BuildIndex()
        {
            var d = new Dictionary<string, UpgradeDef>(StringComparer.Ordinal);
            foreach (UpgradeDef u in Defs) d[u.Id] = u; // duplicates are caught by the content tests
            foreach (UpgradeDef u in Spares) d[u.Id] = u;
            return d;
        }

        /// <summary>
        /// A combo: tagged with its recipe's tags (plus <paramref name="extraTags"/> for parts that name an upgrade). Milestone 14:
        /// it only sets its <see cref="Core.Combo"/> flag (the signature); no stats ride along.
        /// </summary>
        private static UpgradeDef Combo(string id, string name, string desc, Combo flag, UpgradeFor forWho, string icon,
            ComboRecipe recipe, UpgradeTag extraTags = UpgradeTag.None)
        {
            UpgradeTag tags = extraTags;
            foreach (ComboPart p in recipe.Parts) tags |= p.Tag;
            return UpgradeDef.NewCombo(id, name, desc, flag, recipe, tags, forWho, icon);
        }

        private static ComboRecipe Recipe(params ComboPart[] parts) => new ComboRecipe(parts);
        private static ComboPart Tag(UpgradeTag tag) => ComboPart.OfTag(tag);
        private static ComboPart Upgrade(string id, string label) => ComboPart.OfUpgrade(id, label);

        private static UpgradeDef T1(string id, string name, string desc, UpgradeTag tags, int maxStacks, UpgradeFor forWho,
            string icon, Action<PlayerStats, int> apply, params string[] requires) =>
            new UpgradeDef(id, name, desc, 1, tags, apply, maxStacks, forWho, icon, requires);

        private static UpgradeDef T2(string id, string name, string desc, UpgradeTag tags, int maxStacks, UpgradeFor forWho,
            string icon, Action<PlayerStats, int> apply, params string[] requires) =>
            new UpgradeDef(id, name, desc, 2, tags, apply, maxStacks, forWho, icon, requires);

        private static UpgradeDef T3(string id, string name, string desc, UpgradeTag tags, int maxStacks, UpgradeFor forWho,
            string icon, Action<PlayerStats, int> apply, params string[] requires) =>
            new UpgradeDef(id, name, desc, 3, tags, apply, maxStacks, forWho, icon, requires);
    }
}
