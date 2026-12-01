using System;
using System.Collections.Generic;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Enemy affixes (milestone 6), pure and EditMode-tested: which can roll in which wave, and every number they use.
    /// <list type="bullet">
    /// <item>Milestone 11 (the designer's playtest: affixes came too early, too mixed, and needed explaining): none in waves 1-5 of
    /// the story's 9. The first affix waves are <b>themed</b>: one kind a wave (<see cref="ThemeKind"/>: FROST on 6, SHIELDED on
    /// 7, SWIFT on 8, VOLATILE on 9; endless brings ARMORED, REGENERATING, VAMPIRIC and BROOD on 11-14), one affix a number, at
    /// least one number wearing it. From endless wave 15 they mix: every kind, chance, cap and second affixes deepening with
    /// the endless depth.</item>
    /// <item>Every affix reads from its look alone (colour, ring, particles: <c>EnemyAffixes</c>); the HUD only names it.</item>
    /// </list>
    /// Deterministic for a seed (the wave director rolls them from their own random stream, so wave digits don't move).
    /// </summary>
    public static class AffixRules
    {
        /// <summary>Every affix, in display order (marker arrays and toasts use this order).</summary>
        public static readonly EnemyAffix[] All =
        {
            EnemyAffix.Frost, EnemyAffix.Armored, EnemyAffix.Swift, EnemyAffix.Volatile,
            EnemyAffix.Regenerating, EnemyAffix.Shielded, EnemyAffix.Vampiric, EnemyAffix.Brood,
        };

        /// <summary>
        /// Deep endless affixes (milestone 10): never in the random roll (so waves 9-18 roll exactly as before); placed on a
        /// few numbers a wave from <see cref="HeavyFromWave"/> by <see cref="AddHeavy"/>.
        /// </summary>
        public static readonly EnemyAffix[] Deep = { EnemyAffix.Heavy };

        /// <summary>Every affix a number can wear, rollable ones first, then the deep ones: markers, looks, the codex.</summary>
        public static readonly EnemyAffix[] Every =
        {
            EnemyAffix.Frost, EnemyAffix.Armored, EnemyAffix.Swift, EnemyAffix.Volatile,
            EnemyAffix.Regenerating, EnemyAffix.Shielded, EnemyAffix.Vampiric, EnemyAffix.Brood, EnemyAffix.Heavy,
        };

        /// <summary>Wave 6 (0-based index 5) is the first with affixes (was wave 4 of 8).</summary>
        public const int FirstWaveIndex = 5;
        /// <summary>The story's waves of numbers (<see cref="WavePlan.Count"/>).</summary>
        public const int StoryWaves = WavePlan.Count;
        /// <summary>The first endless wave (1-based) whose affixes mix kinds; before it, each affix wave has one kind.</summary>
        public const int MixedFromWave = 15;

        // By wave index: chance a number is affixed, and the most affixes one number can carry.
        private static readonly float[] Chances = { 0f, 0f, 0f, 0f, 0f, 0.25f, 0.3f, 0.35f, 0.4f };
        private static readonly int[] Caps = { 0, 0, 0, 0, 0, 1, 1, 1, 1 };
        /// <summary>Endless mixed waves carry up to this many affixes a number, +1 every 3 levels of depth.</summary>
        public const int EndlessBaseCap = 2;

        /// <summary>Once a number has an affix (and room for more), the chance of each further one.</summary>
        public const float ExtraAffixChance = 0.35f;
        /// <summary>Endless: per level of depth, more chance, more second affixes; a higher cap every 3 levels.</summary>
        public const float EndlessChancePerDepth = 0.06f;
        public const float EndlessExtraPerDepth = 0.05f;
        public const float MaxChance = 0.85f;
        public const float MaxExtraChance = 0.7f;
        public const int MaxAffixes = 4;

        /// <summary>
        /// The wave index (0-based) where an affix first appears: one kind a wave, the clearest first (FROST: icy blue, SHIELDED:
        /// a hex, SWIFT: a yellow streak, VOLATILE: embers), the rest in endless (wave index 10-13 = waves 11-14).
        /// </summary>
        public static int UnlockWaveIndex(EnemyAffix a) => a switch
        {
            EnemyAffix.Frost => 5,
            EnemyAffix.Shielded => 6,
            EnemyAffix.Swift => 7,
            EnemyAffix.Volatile => 8,
            EnemyAffix.Armored => 10,
            EnemyAffix.Regenerating => 11,
            EnemyAffix.Vampiric => 12,
            EnemyAffix.Brood => 13,
            _ => int.MaxValue,
        };

        /// <summary>
        /// A themed affix wave's one kind (wave index 0-based: wave 6 → FROST … wave 14 → BROOD); None for waves before the first
        /// affix wave and from <see cref="MixedFromWave"/> on (they mix).
        /// </summary>
        public static EnemyAffix ThemeKind(int waveIndex)
        {
            if (waveIndex < FirstWaveIndex || waveIndex + 1 >= MixedFromWave) return EnemyAffix.None;
            foreach (EnemyAffix a in All)
                if (UnlockWaveIndex(a) == waveIndex) return a;
            return EnemyAffix.None;
        }

        /// <summary>This wave's affixes are themed (one kind).</summary>
        public static bool IsThemed(int waveIndex) => ThemeKind(waveIndex) != EnemyAffix.None;

        private static int Clamp(int waveIndex) => Math.Max(0, Math.Min(StoryWaves - 1, waveIndex));

        /// <summary>Chance a number spawning in this wave carries at least one affix.</summary>
        public static float ChanceFor(int waveIndex, int endlessDepth = 0)
        {
            if (endlessDepth > 0) return Math.Min(MaxChance, Chances[StoryWaves - 1] + EndlessChancePerDepth * endlessDepth);
            return waveIndex < 0 ? 0f : Chances[Clamp(waveIndex)];
        }

        /// <summary>The most affixes one number can carry in this wave (0 = none can roll; a themed wave: 1).</summary>
        public static int MaxPerEnemy(int waveIndex, int endlessDepth = 0)
        {
            if (IsThemed(waveIndex)) return 1;
            if (endlessDepth > 0) return Math.Min(MaxAffixes, EndlessBaseCap + endlessDepth / 3);
            return waveIndex < 0 ? 0 : Caps[Clamp(waveIndex)];
        }

        /// <summary>Chance of each affix after the first (while under the cap).</summary>
        public static float ExtraChanceFor(int waveIndex, int endlessDepth = 0) =>
            endlessDepth > 0 ? Math.Min(MaxExtraChance, ExtraAffixChance + EndlessExtraPerDepth * endlessDepth) : ExtraAffixChance;

        /// <summary>The kinds that can roll in this wave: a themed wave's one kind; a mixed one, all of them.</summary>
        public static EnemyAffix Pool(int waveIndex, int endlessDepth = 0)
        {
            EnemyAffix theme = ThemeKind(waveIndex);
            if (theme != EnemyAffix.None) return theme;
            if (waveIndex < FirstWaveIndex) return EnemyAffix.None;
            EnemyAffix pool = EnemyAffix.None;
            foreach (EnemyAffix a in All)
                if (endlessDepth > 0 || UnlockWaveIndex(a) <= waveIndex) pool |= a;
            return pool;
        }

        /// <summary>The kind a themed wave shows for the first time (placed on a number at least once); None for mixed waves.</summary>
        public static EnemyAffix NewIn(int waveIndex, int endlessDepth = 0) => ThemeKind(waveIndex);

        /// <summary>Two death effects on one number would be unreadable: a volatile number doesn't brood.</summary>
        public static bool Compatible(EnemyAffix have, EnemyAffix add)
        {
            if ((have & add) != 0) return false;
            EnemyAffix both = have | add;
            return (both & (EnemyAffix.Volatile | EnemyAffix.Brood)) != (EnemyAffix.Volatile | EnemyAffix.Brood);
        }

        /// <summary>
        /// One number's affixes for wave <paramref name="waveIndex"/> (0-based): none before wave 4 (and no randomness is
        /// used then), else a roll against <see cref="ChanceFor"/>, then extra affixes up to <see cref="MaxPerEnemy"/>.
        /// </summary>
        public static EnemyAffix AffixesFor(int waveIndex, Random rng, int endlessDepth = 0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            float chance = ChanceFor(waveIndex, endlessDepth);
            int cap = MaxPerEnemy(waveIndex, endlessDepth);
            if (chance <= 0f || cap <= 0) return EnemyAffix.None;
            if (rng.NextDouble() >= chance) return EnemyAffix.None;
            EnemyAffix pool = Pool(waveIndex, endlessDepth);
            EnemyAffix result = PickOne(pool, EnemyAffix.None, rng);
            float extra = ExtraChanceFor(waveIndex, endlessDepth);
            while (result != EnemyAffix.None && Count(result) < cap && rng.NextDouble() < extra)
            {
                EnemyAffix next = PickOne(pool, result, rng);
                if (next == EnemyAffix.None) break;
                result |= next;
            }
            return result;
        }

        /// <summary>
        /// A whole wave's affixes (one per number, in spawn order): each rolled by <see cref="AffixesFor"/>, then the kinds
        /// this wave introduces are placed on a plain number each (so you meet them), and from wave 4 at least one number
        /// is affixed. Caps are always respected.
        /// </summary>
        public static EnemyAffix[] RollWave(int waveIndex, int count, Random rng, int endlessDepth = 0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var result = new EnemyAffix[Math.Max(0, count)];
            for (int i = 0; i < result.Length; i++) result[i] = AffixesFor(waveIndex, rng, endlessDepth);
            int cap = MaxPerEnemy(waveIndex, endlessDepth);
            if (result.Length == 0 || cap <= 0 || ChanceFor(waveIndex, endlessDepth) <= 0f) return result;

            EnemyAffix newKinds = NewIn(waveIndex, endlessDepth);
            foreach (EnemyAffix fresh in Each(newKinds))
            {
                if (Any(result, fresh)) continue;
                int slot = PlainSlot(result, rng);
                if (slot < 0) slot = SlotWithRoom(result, fresh, cap, rng);
                if (slot >= 0)
                {
                    result[slot] |= fresh;
                    continue;
                }
                // Every number is full: one that carries only older affixes trades them for the new one.
                var older = new List<int>();
                for (int i = 0; i < result.Length; i++)
                    if ((result[i] & newKinds) == 0) older.Add(i);
                if (older.Count > 0) result[older[rng.Next(older.Count)]] = fresh;
            }
            if (!Any(result, Pool(waveIndex, endlessDepth)))
            {
                int slot = rng.Next(result.Length);
                result[slot] = PickOne(Pool(waveIndex, endlessDepth), EnemyAffix.None, rng);
            }
            return result;
        }

        /// <summary>
        /// Adds affixes from <paramref name="pool"/> to <paramref name="have"/> until it carries <paramref name="target"/> (or
        /// nothing compatible is left): endless ELITE waves.
        /// </summary>
        public static EnemyAffix TopUp(EnemyAffix have, int target, Random rng, EnemyAffix pool)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            while (Count(have) < Math.Min(target, MaxAffixes))
            {
                EnemyAffix next = PickOne(pool, have, rng);
                if (next == EnemyAffix.None) break;
                have |= next;
            }
            return have;
        }

        private static bool Any(EnemyAffix[] list, EnemyAffix kinds)
        {
            foreach (EnemyAffix a in list)
                if ((a & kinds) != 0) return true;
            return false;
        }

        private static int PlainSlot(EnemyAffix[] list, Random rng)
        {
            int plain = 0;
            foreach (EnemyAffix a in list) if (a == EnemyAffix.None) plain++;
            if (plain == 0) return -1;
            int pick = rng.Next(plain);
            for (int i = 0; i < list.Length; i++)
                if (list[i] == EnemyAffix.None && pick-- == 0) return i;
            return -1;
        }

        private static int SlotWithRoom(EnemyAffix[] list, EnemyAffix add, int cap, Random rng)
        {
            var room = new List<int>();
            for (int i = 0; i < list.Length; i++)
                if (Count(list[i]) < cap && Compatible(list[i], add)) room.Add(i);
            return room.Count == 0 ? -1 : room[rng.Next(room.Count)];
        }

        private static EnemyAffix PickOne(EnemyAffix pool, EnemyAffix have, Random rng)
        {
            var options = new List<EnemyAffix>(All.Length);
            foreach (EnemyAffix a in All)
                if ((pool & a) != 0 && Compatible(have, a)) options.Add(a);
            return options.Count == 0 ? EnemyAffix.None : options[rng.Next(options.Count)];
        }

        public static int Count(EnemyAffix a)
        {
            int n = 0;
            for (int bits = (int)a; bits != 0; bits &= bits - 1) n++;
            return n;
        }

        /// <summary>The single affixes in <paramref name="a"/>, in <see cref="Every"/> order.</summary>
        public static IEnumerable<EnemyAffix> Each(EnemyAffix a)
        {
            foreach (EnemyAffix x in Every)
                if ((a & x) != 0) yield return x;
        }

        /// <summary>The first affix in display order (it tints the glyph), None for none.</summary>
        public static EnemyAffix Primary(EnemyAffix a)
        {
            foreach (EnemyAffix x in Every)
                if ((a & x) != 0) return x;
            return EnemyAffix.None;
        }

        /// <summary>Position of a single affix in <see cref="Every"/> (marker arrays), -1 for anything else.</summary>
        public static int IndexOf(EnemyAffix single) => Array.IndexOf(Every, single);

        // ---------- The numbers ----------

        /// <summary>Armored: max HP x this.</summary>
        public const float ArmoredHpMul = 1.5f;
        /// <summary>Armored: every hit deals this much less (a 1-damage hit glances off now and then: DefenseRules.ArmorHit).</summary>
        public const int ArmorPerHit = 1;
        /// <summary>Swift: move speed and power tempo x this.</summary>
        public const float SwiftSpeedMul = 1.4f;
        /// <summary>Frost: its hits multiply your move speed by this, for this long (refreshed, never stacked).</summary>
        public const float FrostSlow = 0.6f;
        public const float FrostSeconds = 1.5f;
        /// <summary>Volatile: the fuse (a flashing warning) after it is deleted, the blast radius and damage.</summary>
        public const float VolatileFuse = 0.5f;
        public const float VolatileRadius = 2.4f;
        public const int VolatilePlayerDamage = PlayerHp.Volatile;
        public const int VolatileNumberDamage = 4;
        /// <summary>Regenerating: heals after this long without a hit, this much, this often.</summary>
        public const float RegenDelay = 2f;
        public const float RegenInterval = 1f;
        public const int RegenAmount = 1;
        /// <summary>Shielded: hits the hex shield blocks.</summary>
        public const int ShieldHits = 3;
        /// <summary>Vampiric: share of its max HP it drinks per hit on you (at least 2).</summary>
        public const float VampHealFraction = 0.2f;
        public const int VampHealMin = 2;
        /// <summary>Brood: hatchlings and their share of a normal number's HP.</summary>
        public const int BroodCount = 2;
        public const float BroodHpMul = 0.5f;
        /// <summary>Reward: +50% $ per affix; each affix adds key-drop chance (capped).</summary>
        public const float RewardPerAffix = 0.5f;
        public const float KeyDropPerAffix = 0.2f;
        public const float MaxKeyDrop = 0.9f;

        // ---------- Deep endless: Heavy (milestone 10) ----------

        /// <summary>
        /// Combo builds walked through waves 21-30 taking 0-15 hits (the M9 soaks): their shots cancel every enemy shot. From
        /// this endless wave a few numbers a wave are Heavy: they fire shots your shots can't stop. (Milestone 11: wave 19 → 14,
        /// right after endless's themed affix waves: the M11 soaks had strong builds take no hit at all on waves 11-18.)
        /// </summary>
        public const int HeavyFromWave = 14;
        /// <summary>Heavy numbers on <see cref="HeavyFromWave"/>, then one more every <see cref="HeavyStepWaves"/>, at most <see cref="MaxHeavy"/>.</summary>
        public const int HeavyBase = 3;
        public const int HeavyStepWaves = 2;
        public const int MaxHeavy = 9;
        /// <summary>
        /// A Heavy number fires every this many seconds (on its own tempo: chill slows it, freeze stops it), the first volley
        /// <see cref="HeavyFirstVolley"/> s after it arrives (the first soak: a 4-combo build deleted them before they fired)...
        /// </summary>
        public const float HeavyInterval = 1.9f;
        public const float HeavyFirstVolley = 1.1f;
        /// <summary>...after a wind-up you can see (a closing ring, the glyph swelling)...</summary>
        public const float HeavyWindup = 0.55f;
        /// <summary>...when you are this close.</summary>
        public const float HeavyRange = 15f;
        /// <summary>A heavy shot: big, 2 damage; your shots splash on it. A volley is a fan led a little ahead of you.</summary>
        public const int HeavyDamage = PlayerHp.HeavyShot;
        public const float HeavyShotSpeed = 8.5f;
        /// <summary>How far ahead of your motion it aims (0 = at you, 1 = exactly where you'd be).</summary>
        public const float HeavyLead = 0.6f;
        /// <summary>
        /// Heavyweight: x2.2 HP (at +60% a 4-combo build deleted them before their second volley), and shoves (knockback,
        /// blasts, shockwaves, drags) move it a quarter as far.
        /// </summary>
        public const float HeavyHpMul = 2.2f;
        public const float HeavyShoveMul = 0.25f;

        /// <summary>Shots in a Heavy volley on <paramref name="wave"/>: 3, 4 from wave 20, 5 from 28 (milestone 11: was 4 from 25).</summary>
        public static int HeavyVolley(int wave) => wave >= 28 ? 5 : wave >= 20 ? 4 : 3;
        /// <summary>The fan a volley of <paramref name="shots"/> spreads over (degrees): wide enough that you have to move.</summary>
        public static float HeavySpread(int shots) => shots <= 1 ? 0f : 13f * (shots - 1);
        public const float HeavyShotLifetime = 3.6f;
        public const float HeavyShotScale = 1f;

        /// <summary>Off only for the before/after benches (the M10 deep-endless soak): no Heavy numbers at all.</summary>
        public static bool DeepEnabled = true;

        /// <summary>How many numbers of a <paramref name="size"/>-number endless wave are Heavy (0 before <see cref="HeavyFromWave"/>).</summary>
        public static int HeavyNumbers(int wave, int size)
        {
            if (!DeepEnabled || wave < HeavyFromWave || size <= 0) return 0;
            int n = HeavyBase + (wave - HeavyFromWave) / HeavyStepWaves;
            return Math.Max(1, Math.Min(Math.Min(MaxHeavy, n), (size + 1) / 2));
        }

        /// <summary>
        /// Makes <see cref="HeavyNumbers"/> of a wave's numbers Heavy (in place), plain ones first, then the least affixed. Uses
        /// its own <paramref name="rng"/>, so the wave's other affixes are exactly what they were; only numbers with fewer than
        /// <paramref name="maxAffixes"/> take it (a SWARM stays one affix a number). Returns how many it marked.
        /// </summary>
        public static int AddHeavy(EnemyAffix[] wave, int waveNumber, Random rng, int maxAffixes = int.MaxValue)
        {
            if (wave == null || rng == null) return 0;
            int want = HeavyNumbers(waveNumber, wave.Length);
            int done = 0;
            var order = new List<int>(wave.Length);
            for (int i = 0; i < wave.Length; i++) order.Add(i);
            // Shuffle, then a stable sort by affix count: plain numbers first, ties in random order.
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            var keyed = new List<(int count, int k, int index)>(order.Count);
            for (int k = 0; k < order.Count; k++) keyed.Add((Count(wave[order[k]]), k, order[k]));
            keyed.Sort((a, b) => a.count != b.count ? a.count.CompareTo(b.count) : a.k.CompareTo(b.k));
            foreach ((int _, int _, int index) in keyed)
            {
                if (done >= want) break;
                if ((wave[index] & EnemyAffix.Heavy) != 0 || Count(wave[index]) >= maxAffixes) continue;
                wave[index] |= EnemyAffix.Heavy;
                done++;
            }
            return done;
        }

        public static float HpMul(EnemyAffix a) =>
            ((a & EnemyAffix.Armored) != 0 ? ArmoredHpMul : 1f) * ((a & EnemyAffix.Heavy) != 0 ? HeavyHpMul : 1f);
        /// <summary>How far a shove moves a number with these affixes (Heavy: a quarter).</summary>
        public static float ShoveMul(EnemyAffix a) => (a & EnemyAffix.Heavy) != 0 ? HeavyShoveMul : 1f;
        public static float SpeedMul(EnemyAffix a) => (a & EnemyAffix.Swift) != 0 ? SwiftSpeedMul : 1f;

        /// <summary>
        /// Does armour take its point off this hit? Not for crits (they find the gap), blasts (they strip the plating:
        /// <see cref="StripsArmor"/>), damage over time and lightning, or when your hits ignore armour (Sans Serif).
        /// </summary>
        public static bool ArmorApplies(bool crit, DamageKind kind, bool ignoreArmor) =>
            !ignoreArmor && !crit && kind != DamageKind.Blast && kind != DamageKind.Element;

        /// <summary>
        /// A hit on an armoured number (see <see cref="ArmorApplies"/>): <see cref="DefenseRules.ArmorHit"/> with
        /// <see cref="ArmorPerHit"/>: 1 less, and a 1-damage hit glances off a quarter of the time (0).
        /// </summary>
        public static int ArmoredHit(int amount, bool crit, DamageKind kind, bool ignoreArmor, float roll01 = 1f)
        {
            if (amount <= 0 || !ArmorApplies(crit, kind, ignoreArmor)) return amount;
            return DefenseRules.ArmorHit(amount, ArmorPerHit, roll01);
        }

        /// <summary>Explosions and shockwaves crack an armoured number's plating for good.</summary>
        public static bool StripsArmor(DamageKind kind) => kind == DamageKind.Blast;

        /// <summary>The hex shield doesn't stop damage over time or lightning (they aren't hits).</summary>
        public static bool ShieldBlocks(DamageKind kind) => kind != DamageKind.Element;

        /// <summary>What a vampiric number drinks when it hurts you.</summary>
        public static int VampHeal(int maxHp) => Math.Max(VampHealMin, (int)Math.Ceiling(Math.Max(0, maxHp) * VampHealFraction));

        /// <summary>Brood: the digit its hatchlings are (one lower; 1 hatches 1s, 0 counts as 10 and hatches 9s).</summary>
        public static int BroodDigit(int digit) => digit == 0 ? 9 : digit <= 1 ? 1 : digit - 1;

        public static int BroodHp(int normalHp) => Math.Max(1, (int)Math.Round(normalHp * BroodHpMul, MidpointRounding.AwayFromZero));

        /// <summary>A kill's base reward with its affixes: +50% per affix.</summary>
        public static int Reward(int baseReward, EnemyAffix a)
        {
            int n = Count(a);
            if (n == 0) return baseReward;
            return (int)Math.Round(baseReward * (1f + RewardPerAffix * n), MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Chance a deleted number drops a SHIFT key: the run's own chance (Drop Cap), plus <see cref="KeyDropPerAffix"/>
        /// per affix and <paramref name="bountyBonus"/> (Bounty Hunter) for an affixed one; capped.
        /// </summary>
        public static float KeyDropChance(float statChance, EnemyAffix a, float bountyBonus = 0f)
        {
            int n = Count(a);
            float c = Math.Max(0f, statChance);
            if (n > 0) c += KeyDropPerAffix * n + Math.Max(0f, bountyBonus);
            return Math.Min(MaxKeyDrop, c);
        }

        /// <summary>The name on the toast and the codex: "FROST".</summary>
        public static string Name(EnemyAffix a) => a switch
        {
            EnemyAffix.Frost => "FROST",
            EnemyAffix.Armored => "ARMORED",
            EnemyAffix.Swift => "SWIFT",
            EnemyAffix.Volatile => "VOLATILE",
            EnemyAffix.Regenerating => "REGENERATING",
            EnemyAffix.Shielded => "SHIELDED",
            EnemyAffix.Vampiric => "VAMPIRIC",
            EnemyAffix.Brood => "BROOD",
            EnemyAffix.Heavy => "HEAVY",
            _ => "",
        };

        /// <summary>What beats it (the codex's affix page).</summary>
        public static string Counter(EnemyAffix a) => a switch
        {
            EnemyAffix.Frost => "Antifreeze",
            EnemyAffix.Armored => "crits, blasts, Sans Serif",
            EnemyAffix.Swift => "chill, Input Lag",
            EnemyAffix.Volatile => "keep away, Blast Shield",
            EnemyAffix.Regenerating => "burn, poison, Read-Only",
            EnemyAffix.Shielded => "Clear Formatting, many small hits",
            EnemyAffix.Vampiric => "Read-Only, don't get hit",
            EnemyAffix.Brood => "blasts that catch the hatchlings",
            EnemyAffix.Heavy => "dodge (Space Bar), SHIFT shockwaves, bombs",
            _ => "",
        };

        /// <summary>Where it first turns up: "wave 6+" (the story), "endless wave 11+", "endless wave 14+" (HEAVY).</summary>
        public static string FirstSeen(EnemyAffix a) => a == EnemyAffix.Heavy ? $"endless wave {HeavyFromWave}+"
            : UnlockWaveIndex(a) >= WavePlan.Count ? $"endless wave {UnlockWaveIndex(a) + 1}+" : $"wave {UnlockWaveIndex(a) + 1}+";

        /// <summary>What it does, in a few words (the intro toast). ASCII and the middle dot only (the font).</summary>
        public static string Blurb(EnemyAffix a) => a switch
        {
            EnemyAffix.Frost => "its hits slow you",
            EnemyAffix.Armored => "+50% HP, hits deal 1 less  ·  blasts crack it",
            EnemyAffix.Swift => "40% faster, moves and attacks",
            EnemyAffix.Volatile => "explodes when deleted  ·  step away",
            EnemyAffix.Regenerating => "heals when left alone  ·  burn or poison stop it",
            EnemyAffix.Shielded => "a hex shield blocks its first 3 hits",
            EnemyAffix.Vampiric => "heals when it hurts you",
            EnemyAffix.Brood => "hatches two smaller numbers when deleted",
            EnemyAffix.Heavy => "tough, fires shots yours can't stop  ·  dodge, SHIFT or bomb",
            _ => "",
        };
    }

    /// <summary>
    /// Regenerating's clock (pure): heals <see cref="AffixRules.RegenAmount"/> once the number has gone
    /// <see cref="AffixRules.RegenDelay"/> s without a hit, then every <see cref="AffixRules.RegenInterval"/> s; nothing
    /// while it burns or is poisoned (their ticks are hits too, so the 2 s wait starts again once the flames are out).
    /// </summary>
    public sealed class RegenClock
    {
        private float _sinceHit;
        private float _sinceHeal = AffixRules.RegenInterval;

        public float SinceHit => _sinceHit;
        /// <summary>The delay is over: it heals now unless something blocks it.</summary>
        public bool Ready => _sinceHit >= AffixRules.RegenDelay;

        public void Hit()
        {
            _sinceHit = 0f;
            _sinceHeal = AffixRules.RegenInterval; // primed: the first heal lands the moment the delay is over
        }

        /// <summary>Advance by <paramref name="dt"/>; returns HP to heal this step (0 while blocked or not yet).</summary>
        public int Tick(float dt, bool blocked)
        {
            dt = Math.Max(0f, dt);
            _sinceHit += dt;
            if (blocked || _sinceHit < AffixRules.RegenDelay)
            {
                _sinceHeal = AffixRules.RegenInterval;
                return 0;
            }
            _sinceHeal += dt;
            if (_sinceHeal < AffixRules.RegenInterval) return 0;
            _sinceHeal = 0f;
            return AffixRules.RegenAmount;
        }
    }
}
