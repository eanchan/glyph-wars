namespace GameOff.Game.Core
{
    /// <summary>
    /// One mutable bag of run modifiers, identity by default (a fresh instance changes nothing). Upgrades only mutate
    /// these numbers; gameplay reads them at the moment of use (firing, hitting, collecting, spawning a key...), so
    /// stacking just works. Owned by the run (<see cref="RunUpgrades"/>); the scene reload on restart resets it.
    /// Multipliers start at 1, additive values at 0.
    /// </summary>
    public sealed class PlayerStats
    {
        // ---- Offense (shots; DamageMul/DamageFlat also apply to the O's ram) ----
        public float DamageMul = 1f;
        public float DamageFlat;
        /// <summary>Shots per second multiplier (the fire interval is divided by it).</summary>
        public float FireRateMul = 1f;
        public int ExtraProjectiles;
        /// <summary>Degrees added to the fan (after <see cref="SpreadMul"/>).</summary>
        public float SpreadAdd;
        public float SpreadMul = 1f;
        public float ShotSpeedMul = 1f;
        public float ShotSizeMul = 1f;
        /// <summary>Shot lifetime multiplier (range = speed x lifetime).</summary>
        public float RangeMul = 1f;
        /// <summary>Your shots clear enemy shots and keep going, like SHIFTed bolts.</summary>
        public bool ShotsClearShots;

        // ---- Bullet behaviours (carried per shot by ShotStats; see ShotRules for the maths) ----
        /// <summary>Extra numbers a shot passes through before it stops.</summary>
        public int Pierce;
        /// <summary>Times a shot bounces off the arena walls.</summary>
        public int WallBounces;
        /// <summary>After a hit, the shot jumps to the nearest other number this many times.</summary>
        public int Ricochets;
        /// <summary>Homing turn rate, degrees per second (0 = straight). Shots steer toward a number ahead of them.</summary>
        public float Homing;
        /// <summary>Fragments a hit splits into (fragments never split again).</summary>
        public int SplitOnHit;
        /// <summary>Fragment damage multiplier (on top of the base half of the shot).</summary>
        public float FragmentDamageMul = 1f;
        /// <summary>Explosion radius on hit, in units before the shot-size scaling (0 = no explosion).</summary>
        public float ExplodeRadius;
        /// <summary>Explosion damage multiplier (on top of the base half of the hit).</summary>
        public float ExplodeDamageMul = 1f;
        /// <summary>0..1 chance that a hit (shot, dagger, ram) crits.</summary>
        public float CritChance;
        /// <summary>Crit damage multiplier (x2 to begin with; only matters with <see cref="CritChance"/> above 0).</summary>
        public float CritMul = 2f;
        /// <summary>Extra shove speed when a shot hits.</summary>
        public float Knockback;

        // ---- Shot patterns (the A's weapon; any letter for orbiting daggers) ----
        /// <summary>Shots fired behind you with every volley.</summary>
        public int RearShots;
        /// <summary>Shots fired out of each side with every volley.</summary>
        public int SideShots;
        /// <summary>Arms of the rotating stream that fires all around you while you hold fire.</summary>
        public int SpiralShots;
        /// <summary>Daggers orbiting you that hurt on touch and block enemy shots.</summary>
        public int OrbitShots;
        public float OrbitDamageMul = 1f;
        /// <summary>Extra volleys per trigger pull (a burst); bursts come further apart.</summary>
        public int BurstCount;

        // ---- Elements (chance per hit + strength; carried per shot by ShotStats.Elements; rules in StatusRules) ----
        /// <summary>0..1 chance a hit sets the number alight (damage over time).</summary>
        public float BurnChance;
        public float BurnDamageMul = 1f;
        /// <summary>0..1 chance a hit chills (slows; <see cref="StatusRules.FreezeStacks"/> chills freeze solid).</summary>
        public float ChillChance;
        /// <summary>Extra chill stacks per chill (1 + this).</summary>
        public int ChillStrength;
        /// <summary>0..1 chance a hit shocks: lightning chains to numbers nearby.</summary>
        public float ShockChance;
        /// <summary>Extra numbers a shock jumps to (on top of <see cref="StatusRules.BaseShockChains"/>).</summary>
        public int ShockChains;
        public float ShockDamageMul = 1f;
        /// <summary>Seconds lightning stuns what it hits (Power Surge).</summary>
        public float ShockStun;
        /// <summary>0..1 chance a hit poisons (stacking damage over time; poisoned numbers take more damage).</summary>
        public float PoisonChance;
        /// <summary>Extra poison stacks per poisoning (1 + this).</summary>
        public int PoisonStrength;
        public float PoisonDamageMul = 1f;
        /// <summary>Multiplies every element's chance.</summary>
        public float ElementChanceMul = 1f;
        /// <summary>Burns, chills, freezes and poison last this much longer.</summary>
        public float StatusDurationMul = 1f;
        /// <summary>A burning number that dies sets numbers within this radius alight (0 = off; Firewall).</summary>
        public float BurnSpread;
        /// <summary>A frozen number that dies shatters for this much damage around it (0 = off; Freeze Pane).</summary>
        public int ShatterDamage;
        /// <summary>A poisoned number that dies passes its stacks to the nearest number (Going Viral).</summary>
        public bool PoisonSpread;

        // ---- Defense ----
        public int MaxHpAdd;
        /// <summary>Flat reduction of each hit taken (a hit never drops below 1).</summary>
        public int Armor;
        /// <summary>Extra HP healed after each cleared wave (on top of the base patch-up).</summary>
        public int RegenPerWave;
        /// <summary>Damage dealt back to a number that touches you (at most every half second per number).</summary>
        public int Thorns;
        /// <summary>Glyph and hitbox scale.</summary>
        public float SizeMul = 1f;
        public float MoveSpeedMul = 1f;
        /// <summary>0..1 chance a hit misses you completely (capped at <see cref="DefenseRules.MaxDodge"/>).</summary>
        public float Dodge;

        // ---- Resistances (fractions off; capped at DefenseRules.MaxResist) ----
        /// <summary>The @'s pull.</summary>
        public float PullResist;
        /// <summary>Beams: the !'s blade, bracket links.</summary>
        public float BeamResist;
        /// <summary>A number's touch (the %'s ring, the ^'s dash too).</summary>
        public float ContactResist;
        /// <summary>Enemy shots.</summary>
        public float ShotResist;

        // ---- SHIFT ----
        public float ShiftGainMul = 1f;
        /// <summary>SHIFT keys within this radius fly to you (0 = off).</summary>
        public float MagnetRadius;
        public float ShiftDurationMul = 1f;
        public float CapsDurationMul = 1f;
        /// <summary>Seconds after a key appears during which numbers can't take it.</summary>
        public float KeyGrabDelay;
        /// <summary>Extra bars the SHIFT meter holds (CAPS LOCK needs all of them, and each makes it stronger).</summary>
        public int ExtraShiftBars;
        /// <summary>HP healed when you SHIFT (CAPS LOCK heals <see cref="ShiftRules.CapsHealMul"/>x).</summary>
        public int ShiftHeal;
        /// <summary>Seconds each kill adds to a SHIFT in progress.</summary>
        public float ShiftOnKill;
        /// <summary>0..1 chance a deleted number drops a SHIFT key.</summary>
        public float KeyDropChance;
        /// <summary>$ for every key you grab.</summary>
        public int KeyGold;
        /// <summary>Shift Lock (milestone 14): in CAPS LOCK you can grab SHIFT keys, each adding this many seconds (0 = you can't).</summary>
        public float CapsKeySeconds;

        // ---- Shields (2026-12-01) ----
        /// <summary>Seconds nothing can hurt you after a shield breaks, on top of <see cref="DefenseRules.ShieldGraceSeconds"/> (Safe Margin).</summary>
        public float ShieldGraceAdd;
        /// <summary>A spent shield grows back after this many seconds in a wave (0 = it doesn't; Reprint).</summary>
        public float ShieldRegenSeconds;
        /// <summary>A breaking shield sends out your shockwave (Embossed).</summary>
        public bool RippleOnShield;

        // ---- Shockwave on SHIFT ----
        /// <summary>SHIFTing sends out a shockwave even for letters that don't have one (A).</summary>
        public bool RippleOnShift;
        public float RippleDamageMul = 1f;
        public float RippleRadiusMul = 1f;
        /// <summary>The shockwave applies every element you have (Highlighter).</summary>
        public bool RippleElements;
        /// <summary>Chill stacks the shockwave always applies (Ice Caps).</summary>
        public int RippleChill;
        /// <summary>Every Nth kill sends out a smaller shockwave (0 = off; Paragraph).</summary>
        public int RippleEveryKills;
        /// <summary>Echoes after your SHIFT shockwave (Double Space).</summary>
        public int RippleEchoes;
        /// <summary>The shockwave pulls numbers in, then slams the middle (Condensed).</summary>
        public bool RippleImplode;

        // ---- Enemies ----
        /// <summary>Numbers move this fast.</summary>
        public float EnemySpeedMul = 1f;
        /// <summary>Chance a number that grabs a SHIFT key actually shifts (else it fumbles and the key breaks).</summary>
        public float SymbolChanceMul = 1f;

        // ---- Enemy affixes (milestone 6): counters ----
        /// <summary>Frost numbers can't slow you (Antifreeze).</summary>
        public bool FrostImmune;
        /// <summary>Your hits ignore armour (Sans Serif).</summary>
        public bool IgnoreArmor;
        /// <summary>Volatile blasts can't hurt you (Blast Shield).</summary>
        public bool VolatileImmune;
        /// <summary>Volatile blasts hurt numbers this much harder (Blast Shield).</summary>
        public float VolatileDamageMul = 1f;
        /// <summary>$ per affix on a number you delete (Bounty Hunter).</summary>
        public int AffixBounty;
        /// <summary>Extra chance an affixed number drops a SHIFT key (Bounty Hunter).</summary>
        public float AffixKeyDrop;
        /// <summary>Numbers can't heal: regenerating and vampiric ones stay hurt (Read-Only).</summary>
        public bool NoEnemyHeal;
        /// <summary>Damage multiplier against affixed numbers (Clear Formatting).</summary>
        public float AffixDamageMul = 1f;
        /// <summary>One hit breaks a whole hex shield (Clear Formatting).</summary>
        public bool ShieldBreaker;

        // ---- Money ----
        /// <summary>Multiplies $ from kills and leftover SHIFT.</summary>
        public float GoldMul = 1f;
        public int KillGoldFlat;
        /// <summary>Fraction of each theft the $ doesn't get.</summary>
        public float StealResist;
        /// <summary>Fraction of banked $ paid as interest after each cleared wave, up to <see cref="InterestCap"/>.</summary>
        public float InterestRate;
        public int InterestCap;
        /// <summary>Multiplies the leftover-SHIFT payout (on top of <see cref="GoldMul"/>).</summary>
        public float ShiftPayoutMul = 1f;

        // ---- Shields and bombs (see Loadout) ----
        /// <summary>Shield charges you start each wave with (topped up after every cleared wave). Shop shields stack on top.</summary>
        public int ShieldCharges;
        /// <summary>Extra bombs you can carry (on top of <see cref="Loadout.BaseBombCap"/>).</summary>
        public int BombCapacity;
        /// <summary>
        /// Bombs are part of the run (the HUD's bomb row, the shop's BOMB, the bomb button). Milestone 14: a run starts without
        /// them; Ctrl+Alt+Del (and every card of its hidden bomb branch) unlocks them.
        /// </summary>
        public bool BombsUnlocked;
        /// <summary>Letter Bomb: smaller bombs a bomb scatters round you, going off a beat later (0 = none).</summary>
        public int LetterBombs;
        /// <summary>Autosave: a bomb comes back every this many seconds of a wave while you have room (0 = never).</summary>
        public float BombRechargeSeconds;
        /// <summary>Bombs restocked after each cleared wave.</summary>
        public int BombsPerWave;
        public float BombDamageMul = 1f;
        public float BombRadiusMul = 1f;

        // ---- Shop ----
        /// <summary>Fraction off every shop price (capped at <see cref="ShopPricing.MaxDiscount"/>).</summary>
        public float ShopDiscount;
        /// <summary>Free rerolls on each between-waves screen (used before any paid ones).</summary>
        public int FreeRerolls;

        // ---- Roller (O) ----
        public float RamDamageMul = 1f;
        public float LaunchSpeedMul = 1f;
        /// <summary>Charge times are multiplied by this (below 1 = faster).</summary>
        public float ChargeTimeMul = 1f;
        /// <summary>Sparks fired in a ring when the O launches.</summary>
        public int LaunchShots;
        /// <summary>Sparks sprayed when the O bounces off a wall.</summary>
        public int BounceSparks;
        /// <summary>Swash (milestone 18): launches leave a burning streak (level = how long it burns; 0 = none).</summary>
        public int SwashLevel;
        /// <summary>Pull Quote: charging a launch draws nearby numbers in (RollerRules.Pull*).</summary>
        public bool PullQuote;
        /// <summary>Tab (milestone 18): rams knock numbers flying into walls and each other (level = how hard a slam is; 0 = off).</summary>
        public int TabLevel;
        /// <summary>Dot Leader (milestone 18): launches drop dots that burst on numbers (level = dots a launch; 0 = none).</summary>
        public int DotLeaderLevel;

        // ---- Turret (T, milestone 22; numbers in TurretRules) ----
        /// <summary>Pin Tab (milestone 25): more turrets standing at once (on top of <see cref="TurretRules.BaseTurrets"/>).</summary>
        public int TurretsExtra;
        /// <summary>Tab Stop: the distance between drops is multiplied by this (below 1 = sooner).</summary>
        public float TurretDropMul = 1f;
        /// <summary>Reinforced Stem (milestone 25): hits a turret takes on top of its own (a touch or a shot more a level).</summary>
        public int TurretToughness;
        /// <summary>Ctrl+T (milestone 25): a turret that breaks drops again where you are, at once.</summary>
        public bool TurretRedrop;
        /// <summary>Tab Complete (milestone 25): turrets fire at the nearest number by themselves.</summary>
        public bool TabComplete;
        /// <summary>Decoy: turrets draw numbers from further away (level; 0 = off), and you take less while one is drawing.</summary>
        public int DecoyLevel;
        /// <summary>Tab Bomb: a turret that breaks or folds up bursts (level; 0 = off).</summary>
        public int TabBombLevel;

        // ---- Milestone 10: keyboard and typesetting mechanics (numbers in TypingRules) ----
        /// <summary>Space Bar: SPACE dashes (level = how fast it recharges; 0 = no dash).</summary>
        public int DashLevel;
        /// <summary>Em Dash (milestone 14): the dash goes further and bowls the numbers on its path aside (level; 0 = off).</summary>
        public int EmDash;
        /// <summary>En Dash (milestone 14): extra dashes you can chain before it recharges.</summary>
        public int ExtraDashes;
        /// <summary>Word Wrap: walls a shot wraps through to the opposite one.</summary>
        public int WrapShots;
        /// <summary>Underscore: the line behind you (level = how long it lasts; 0 = none).</summary>
        public int TrailLevel;
        /// <summary>Text Cursor: the cursor that follows your aim and zaps (level = how often; 0 = none).</summary>
        public int CursorLevel;
        /// <summary>Toggle Case: SHIFT again drops you back early and saves the rest.</summary>
        public bool ToggleCase;
        /// <summary>Dead Key: a lethal hit spends a full SHIFT bar instead.</summary>
        public bool DeadKey;
        /// <summary>Scroll Lock: standing still locks you in (fire rate, pierce).</summary>
        public bool ScrollLock;
        /// <summary>Runtime, not an upgrade: Scroll Lock is engaged right now (set by the player each frame).</summary>
        public bool Locked;
        /// <summary>Drop Shadow: a shadow repeats every volley a beat later.</summary>
        public bool DropShadow;
        /// <summary>Ctrl+X: bombs paste the shots they erase back as yours.</summary>
        public bool CutShots;
        /// <summary>Home Key: the O rolls back to where each launch started.</summary>
        public bool HomeKey;

        // ---- Combos (tier 4): behaviour switches, checked where they happen (see Combo) ----
        /// <summary>The combos this run owns.</summary>
        public Combo Combos;
        /// <summary>
        /// Runtime, not an upgrade: Midas Touch's damage bonus from the $ you hold right now (0.5 = +50%), kept up to date
        /// by the game from the wallet (<see cref="Economy.MidasBonus"/>). Read by <see cref="DamageMath.Scale"/>.
        /// </summary>
        public float WealthBonus;

        public bool Has(Combo combo) => (Combos & combo) != 0;

        public PlayerStats Clone() => (PlayerStats)MemberwiseClone();

        private static readonly System.Reflection.FieldInfo[] Fields =
            typeof(PlayerStats).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);

        /// <summary>
        /// Become a copy of <paramref name="other"/>, in place (the player and its weapon keep this instance), except the
        /// runtime values (<see cref="WealthBonus"/>, <see cref="Locked"/>). The sandbox rebuilds a build this way
        /// (<see cref="RunUpgrades.SetStacks"/>): upgrades only add, so removing one means adding the rest up again.
        /// </summary>
        public void CopyFrom(PlayerStats other)
        {
            if (other == null || ReferenceEquals(other, this)) return;
            float wealth = WealthBonus;
            bool locked = Locked;
            foreach (System.Reflection.FieldInfo f in Fields) f.SetValue(this, f.GetValue(other));
            WealthBonus = wealth;
            Locked = locked;
        }
    }
}
