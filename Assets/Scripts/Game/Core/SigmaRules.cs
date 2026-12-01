using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// How strong a Σ is: the story's (level 0, wave 10) or endless mode's returns (level 1 on wave 20, 2 on 30 …), via
    /// <see cref="SigmaRules.ForLevel"/>. <see cref="HpMul"/> multiplies <see cref="SigmaRules.BaseHp"/>; <see cref="Power"/>
    /// makes its hits, shots and pattern tempo stronger.
    /// </summary>
    public readonly struct SigmaScaling
    {
        public SigmaScaling(int level, float hpMul, float power)
        {
            Level = Mathf.Max(0, level);
            HpMul = Mathf.Max(0.05f, hpMul);
            Power = Mathf.Max(0.1f, power);
        }

        public int Level { get; }
        public float HpMul { get; }
        public float Power { get; }

        /// <summary>The story run's Σ (wave 10).</summary>
        public static SigmaScaling Story => new SigmaScaling(0, 1f, 1f);

        public override string ToString() => $"Σ level {Level} (HP x{HpMul:0.##}, power x{Power:0.##})";
    }

    /// <summary>
    /// What Σ is doing (milestone 15: a move at a time, each phase loops its own list, see <see cref="SigmaRules.Loop"/>).
    /// Some moves end on an outcome (the race, the gather, the drift) rather than a clock.
    /// </summary>
    public enum SigmaAct
    {
        // Phase 1 — ADD
        /// <summary>It sums up digits that add up to 10 ("3 + 7 = 10" first). Open.</summary>
        Summon,
        /// <summary>Weaving star volleys while it hovers beside you. Open.</summary>
        Volley,
        /// <summary>A big SHIFT key drops; Σ races you for it. Shelled.</summary>
        Race,
        /// <summary>You won the race: it reels, open and harmless.</summary>
        Denied,
        /// <summary>A strikethrough line sweeps the arena with one gap. Open (it volleys through it).</summary>
        Sweep,
        // Any phase
        /// <summary>Σ SHIFTs: a ring digit becomes its symbol, a boss-sized power plays, digits and keys fly out. Shelled.</summary>
        Signature,
        // Phase 2 — GATHER
        /// <summary>Dark SHIFT keys drift in from the walls; it circles the middle with its blades out. Shelled.</summary>
        Gather,
        /// <summary>The total breaks into a sum and the numbers fly out of it. Shelled.</summary>
        Equation,
        /// <summary>Its shell broke with the sum: open, no attacks.</summary>
        Cracked,
        /// <summary>The locking line, a dash to the far wall, a slam. Open.</summary>
        Dash,
        // Phase 3 — PAGE
        /// <summary>A ghost where it'll land, then it's there. Shelled.</summary>
        Teleport,
        /// <summary>Just landed: a ring, a short spiral. Open.</summary>
        Landed,
        /// <summary>It plants + turrets on the walls. Open.</summary>
        Turrets,
        /// <summary>Most of the page gets highlighted, then burns; the rest is safe (twice). Shelled.</summary>
        Highlight,
        // Phase 4 — DIVIDE
        /// <summary>"÷ 3": it splits into copies. Shelled.</summary>
        Split,
        /// <summary>The copies drift apart and back, linked by beams. The copies are open.</summary>
        Drift,
        /// <summary>The copies slam back together, their HP adds up, then it splits again. Shelled.</summary>
        Merge,
    }

    /// <summary>A strikethrough sweep: a line as wide as the arena crossing it, with one gap (see <see cref="SigmaRules.Sweep"/>).</summary>
    public readonly struct SigmaSweepPlan
    {
        public SigmaSweepPlan(bool vertical, float from, float to, float gapCenter, float gap)
        {
            Vertical = vertical;
            From = from;
            To = to;
            GapCenter = gapCenter;
            Gap = gap;
        }

        /// <summary>A vertical line (spans the arena's height) moving along x; else a horizontal one moving along y.</summary>
        public bool Vertical { get; }
        /// <summary>Where the line starts and ends along its travel axis (x for a vertical line, y for a horizontal one).</summary>
        public float From { get; }
        public float To { get; }
        /// <summary>Where along the line the gap is (y for a vertical line, x for a horizontal one), and how wide.</summary>
        public float GapCenter { get; }
        public float Gap { get; }

        /// <summary>Is <paramref name="p"/> (radius <paramref name="radius"/>) in the gap's lane (safe when the line passes)?</summary>
        public bool InGap(Vector2 p, float radius) => Mathf.Abs((Vertical ? p.y : p.x) - GapCenter) <= Gap / 2f - radius;
    }

    /// <summary>
    /// The final boss Σ "THE SUM" (pure rules, EditMode-tested; the fight itself is <c>SigmaBoss</c>). Milestone 15 rework
    /// (design: docs/BOSS_SIGMA.md):
    /// <list type="bullet">
    /// <item><b>Four phases</b> by HP (100/70/45/25%): ADD (the big-key race), GATHER (dark SHIFT keys and the sum), PAGE
    /// (teleports, turrets, highlights), DIVIDE (copies linked by beams). A hit never skips a phase (<see cref="HitFloor"/>).</item>
    /// <item><b>Shelled or open</b> (<see cref="Shelled"/>): during its big moves nothing lands; between them every hit lands in
    /// full. No damage multipliers.</item>
    /// <item><b>Moves</b>: each phase loops a list (<see cref="Loop"/>); nominal lengths in <see cref="Seconds"/>.</item>
    /// <item><b>Placement and patterns</b>: the race spot, the sweep's gap, the highlight's safe boxes, teleport and turret spots,
    /// dark keys' walls, the copies' share of HP, the signature's pick. Deterministic for a seed.</item>
    /// <item><b>Scaling</b>: <see cref="ForLevel"/> (endless brings Σ back stronger).</item>
    /// </list>
    /// </summary>
    public static class SigmaRules
    {
        // ---------- Size, HP, phases ----------

        /// <summary>The story wave Σ appears on (after waves 1-9 and a draft).</summary>
        public static int StoryWave => WavePlan.BossWave;
        /// <summary>
        /// HP of the story Σ (before endless scaling): phases of 900, 750, 600 and 750. Milestone 15: it's shelled for a good part of the
        /// fight, so a decent build's damage only lands in its open windows (tuned with the bot). Milestone 19:
        /// 4000 → 3000 ("the health of the sum might be a bit too high"; "finish it well with most builds most of the time").
        /// </summary>
        public const int BaseHp = 3000;
        /// <summary>
        /// Milestone 16: what Σ shows over its head (the power symbol, the total, the pops) stays below this height of the view
        /// (the HUD and the boss bar are above it).
        /// </summary>
        public const float OverHeadTopViewport = 0.8f;
        /// <summary>Σ is this many times a digit's size (glyph, collider, statuses, affix rings).</summary>
        public const float Scale = 3.4f;
        /// <summary>Collider radius in Σ's local units (x <see cref="Scale"/>).</summary>
        public const float ColliderRadius = 0.46f;
        /// <summary>Heavy: you bounce off it, it shoves you.</summary>
        public const float Mass = 60f;
        public const int Phases = 4;
        /// <summary>SHIFT keys kept on the field during the fight (fewer than a wave's: CAPS LOCK shreds it).</summary>
        public const int KeysOnField = 3;
        /// <summary>Where Σ appears: at least this far from you, this far inside the walls.</summary>
        public const float SpawnDistance = 10f, SpawnMargin = 4f;

        /// <summary>
        /// The share of max HP where <paramref name="phase"/> begins: 1, 0.7, 0.45, 0.25. ADD gets the most (its race and
        /// sweeps are quick to play), PAGE the least (its open windows are short and its turrets take your attention).
        /// </summary>
        public static float PhaseTop(int phase) => Tops[Mathf.Clamp(phase, 1, Phases) - 1];

        private static readonly float[] Tops = { 1f, 0.7f, 0.45f, 0.25f };

        /// <summary>The phase at <paramref name="current"/> of <paramref name="max"/> HP: 1 above 70%, 2 above 45%, 3 above 25%, else 4.</summary>
        public static int PhaseFor(int current, int max)
        {
            if (max <= 0) return Phases;
            for (int p = 1; p < Phases; p++)
                if (current > PhaseFloor(p, max)) return p;
            return Phases;
        }

        /// <summary>The phase for a share of HP (0..1).</summary>
        public static int PhaseFor(float fraction)
        {
            for (int p = 1; p < Phases; p++)
                if (fraction > PhaseTop(p + 1) + 1e-6f) return p;
            return Phases;
        }

        /// <summary>HP where <paramref name="phase"/> ends (the next starts): 70%, 45%, 25% of max (rounded down), 0 for the last.</summary>
        public static int PhaseFloor(int phase, int max) =>
            phase >= Phases ? 0 : (int)(max * (long)Mathf.RoundToInt(PhaseTop(Mathf.Max(1, phase) + 1) * 100f) / 100);

        /// <summary>The lowest HP a hit can leave right now: the current phase's floor (a phase change has to play out first).</summary>
        public static int HitFloor(int phase, int max) => PhaseFloor(phase, max);

        /// <summary>A hit of <paramref name="amount"/> cut so it can't take HP below <paramref name="floor"/> (0 = it can't land).</summary>
        public static int ClampHit(int amount, int current, int floor) => Mathf.Max(0, Mathf.Min(amount, current - floor));

        // ---------- Scaling (story / endless) ----------

        /// <summary>
        /// Σ at <paramref name="level"/>: 0 is the story's; the endless returns climb faster each time (HP x1.4, x2.4, x4.0,
        /// x6.2 …; power x1.15, x1.4, x1.75 …).
        /// </summary>
        public static SigmaScaling ForLevel(int level)
        {
            level = Mathf.Max(0, level);
            float climb = level * (level - 1);
            return new SigmaScaling(level, 1f + ReturnHpStep * level + ReturnHpClimb * climb, 1f + ReturnPowerStep * level + ReturnPowerClimb * climb);
        }

        public const float ReturnHpStep = 0.4f, ReturnHpClimb = 0.3f, ReturnPowerStep = 0.15f, ReturnPowerClimb = 0.05f;

        public static int MaxHp(in SigmaScaling s) => Mathf.Max(1, Mathf.RoundToInt(BaseHp * s.HpMul));

        /// <summary>A hit of <paramref name="baseDamage"/> at <paramref name="power"/>: +50% of the power above 1, at least 1.</summary>
        public static int Damage(int baseDamage, float power) =>
            Mathf.Max(1, Mathf.RoundToInt(baseDamage * (1f + 0.5f * (Mathf.Max(0.1f, power) - 1f))));

        public static float ShotSpeed(float baseSpeed, float power) => baseSpeed * (1f + 0.15f * (Mathf.Max(0.1f, power) - 1f));

        /// <summary>Its patterns run faster with power: +25% of the power above 1 (multiplies its clock).</summary>
        public static float PatternRate(float power) => 1f + 0.25f * (Mathf.Max(0.1f, power) - 1f);

        public static int Reward(int level) => 150 + 100 * Mathf.Max(0, level);

        public static EnemyAffix AffixesAtSpawn(int level) => level <= 1 ? EnemyAffix.None
            : level == 2 ? EnemyAffix.Armored
            : EnemyAffix.Armored | EnemyAffix.Regenerating;

        /// <summary>The affix it takes on entering phase 3 (enraged: faster at everything).</summary>
        public const EnemyAffix EnragedAffix = EnemyAffix.Swift;
        /// <summary>It's enraged from this phase on (red, Swift).</summary>
        public const int EnragedFrom = 3;

        public static float SummonHpMultiplier(in SigmaScaling s) => WavePlan.HpMultiplier(WavePlan.Count - 1) * (1f + 0.25f * s.Level);
        public static float SummonPower(in SigmaScaling s) => WavePlan.Power(WavePlan.Count - 1) * (1f + 0.1f * s.Level);
        /// <summary>
        /// Milestone 19: the wave its numbers count as for the symbols' late-wave upgrades (<see cref="SymbolRules.LateLevel"/>): the
        /// story's Σ puts plain symbols down (0); its endless returns, the strongest (as on wave 20).
        /// </summary>
        public static int SummonWave(in SigmaScaling s) => s.Level <= 0 ? 0 : 20;

        // ---------- Its hits (on your 100-point HP; before its power: Damage) ----------

        public const int ContactDamage = PlayerHp.SigmaTouch;
        public const int ShotDamage = PlayerHp.SigmaShot;
        public const int BladeDamage = PlayerHp.SigmaBlade;
        public const int DashDamage = PlayerHp.SigmaDash;
        public const int StreakDamage = PlayerHp.SigmaStreak;
        public const int SweepDamage = PlayerHp.SigmaSweep;
        public const int TurretDamage = PlayerHp.SigmaTurret;
        public const int HighlightDamage = PlayerHp.SigmaHighlight;
        public const int LinkDamage = PlayerHp.SigmaLink;
        /// <summary>Absolute Zero vs a frozen Σ: brittle, but not the x3 a number gets.</summary>
        public const float FrozenBrittleMul = 1.5f;

        /// <summary>The boss-sized symbol powers' hits (by the digit whose symbol it is).</summary>
        public static int PowerDamage(int digit) => digit switch
        {
            1 => PlayerHp.SigmaBigSwing,
            5 => PlayerHp.SigmaBigOrbit,
            6 => PlayerHp.SigmaBigDash,
            7 => PlayerHp.SigmaBigSplit,
            9 => PlayerHp.SigmaBigTrap,
            4 => PlayerHp.Cent,
            _ => PlayerHp.SigmaShot,
        };

        // ---------- Its shots ----------

        /// <summary>Σ fires "+" glyphs in its phase colour (milestone 10), spinning, with the old pellet's hitbox.</summary>
        public const float SignatureScale = 0.8f;
        public const float SignatureHitRadius = 0.19f;
        public const float SignatureSpin = 220f;
        /// <summary>Its endless returns (level 1 on: wave 20+) mix in HEAVY shots your shots can't cancel.</summary>
        public const int HeavyFromLevel = 1;
        public const int HeavyStarEvery = 5;
        public const int HeavyRingEvery = 4;
        public const int HeavySlamEvery = 3;

        public static bool IsHeavyShot(int level, int index, int every) =>
            level >= HeavyFromLevel && every > 0 && index % every == 0;

        /// <summary>The colour of Σ's shots in a phase (1-4).</summary>
        public static int ShotPhase(int phase) => Mathf.Clamp(phase, 1, Phases);

        public const float ShotLifetime = 4.6f;

        // ---------- Timing ----------

        public const float IntroSeconds = 2.8f;
        public const float IntroSkippableAfter = 0.8f;
        /// <summary>A phase change: a shelled roar, a shockwave clearing your shots nearby, the field taken back.</summary>
        public const float TransitionSeconds = 1.5f;
        public const float TransitionClearRadius = 9f;
        public const float TransitionPush = 15f;
        /// <summary>Its death: explosions, slow motion, the glyph shatters into 1-9; then the run is won (real seconds).</summary>
        public const float OutroSeconds = 2.8f;

        // ---------- The ring: the digits it's made of (1-9, no 0, for what it plucks and throws) ----------
        // Milestone 26 (playtest, E7: "Σ has the digits 0 to 9 rotating round it, in order"): the ring it wears shows 0-9, 0 at the
        // top going round clockwise to 9, evenly spaced (HaloDigits). The 0 is only drawn: it's never plucked or thrown (the
        // signature has no ) power), so the mechanics below keep their nine.

        /// <summary>The ring Σ wears: ten digits, 0-9.</summary>
        public const int HaloDigits = 10;
        /// <summary>The digit at halo slot <paramref name="slot"/> (0..9): the slot itself.</summary>
        public static int HaloDigit(int slot) => Mathf.Clamp(slot, 0, HaloDigits - 1);
        /// <summary>Halo slot <paramref name="slot"/>'s angle in degrees (anticlockwise from +x, as Unity turns): 0 at the top (90°), then clockwise.</summary>
        public static float HaloAngle(int slot) => 90f - slot * (360f / HaloDigits);

        public const int RingDigits = 9;
        /// <summary>The digit at ring slot <paramref name="slot"/> (0..8): 1..9.</summary>
        public static int RingDigit(int slot) => Mathf.Clamp(slot, 0, RingDigits - 1) + 1;
        /// <summary>The ring slot of <paramref name="digit"/> (1..9).</summary>
        public static int RingSlot(int digit) => Mathf.Clamp(digit, 1, 9) - 1;

        // ---------- Shelled or open ----------

        /// <summary>
        /// Is Σ shelled (no hit lands; your shots bounce off) during <paramref name="act"/>? Its big moves are; the windows
        /// between them aren't. (Phase changes and the intro are shelled too: see SigmaBoss.)
        /// </summary>
        public static bool Shelled(SigmaAct act) => act switch
        {
            SigmaAct.Race => true,
            SigmaAct.Signature => true,
            SigmaAct.Gather => true,
            SigmaAct.Equation => true,
            SigmaAct.Teleport => true,
            SigmaAct.Highlight => true,
            SigmaAct.Split => true,
            SigmaAct.Merge => true,
            _ => false,
        };

        /// <summary>The moves where it does nothing to you (its punish windows).</summary>
        public static bool Harmless(SigmaAct act) => act == SigmaAct.Denied || act == SigmaAct.Cracked;

        // ---------- The move loops ----------

        private static readonly SigmaAct[] Phase1 =
        {
            // It opens by summing: "3 + 7 = 10" says who it is.
            SigmaAct.Summon, SigmaAct.Volley, SigmaAct.Race, SigmaAct.Volley, SigmaAct.Sweep,
        };

        // 2026-12-01 (playtest: "a number from the ring ... floating off and doing something. Can we incorporate that more"):
        // a ring number leaves at the end of every phase-2 loop too.
        private static readonly SigmaAct[] Phase2 = { SigmaAct.Gather, SigmaAct.Equation, SigmaAct.Cracked, SigmaAct.Dash, SigmaAct.Signature };

        private static readonly SigmaAct[] Phase3 =
        {
            // It opens by selecting most of the page: you move, it's shelled (a CAPS LOCK carried over from phase 2 has less to bite).
            SigmaAct.Highlight, SigmaAct.Teleport, SigmaAct.Landed, SigmaAct.Turrets,
            SigmaAct.Teleport, SigmaAct.Landed, SigmaAct.Signature,
            SigmaAct.Teleport, SigmaAct.Landed,
        };

        private static readonly SigmaAct[] Phase4 = { SigmaAct.Split, SigmaAct.Drift, SigmaAct.Merge };

        /// <summary>The moves <paramref name="phase"/> loops through (1-4; others clamp). The race's outcome inserts Denied or Signature.</summary>
        public static IReadOnlyList<SigmaAct> Loop(int phase) => Mathf.Clamp(phase, 1, Phases) switch
        {
            1 => Phase1,
            2 => Phase2,
            3 => Phase3,
            _ => Phase4,
        };

        /// <summary>The phase whose loop has <paramref name="act"/> (Signature: 3, where it's on a timer; Denied: 1).</summary>
        public static int PhaseOf(SigmaAct act)
        {
            if (act == SigmaAct.Denied) return 1;
            if (act == SigmaAct.Signature) return 3;
            for (int p = 1; p <= Phases; p++)
                foreach (SigmaAct a in Loop(p))
                    if (a == act) return p;
            return 1;
        }

        /// <summary>
        /// How long a move lasts on Σ's clock (the most it lasts for one that ends on an outcome: the race ends when someone
        /// takes the key, the gather when the total breaks, the drift when the copies meet).
        /// </summary>
        public static float Seconds(SigmaAct act) => act switch
        {
            SigmaAct.Summon => 2.4f,
            SigmaAct.Volley => 3.6f,
            SigmaAct.Race => RaceTimeout,
            SigmaAct.Denied => DeniedSeconds,
            SigmaAct.Sweep => SweepTelegraph + 4.6f,
            SigmaAct.Signature => SignatureSeconds,
            SigmaAct.Gather => GatherSeconds,
            SigmaAct.Equation => EquationSeconds,
            SigmaAct.Cracked => CrackedSeconds,
            SigmaAct.Dash => DashAimSeconds + 1.6f + DashRecoverSeconds,
            SigmaAct.Teleport => TeleportTelegraph + 0.25f,
            SigmaAct.Landed => LandedSeconds,
            SigmaAct.Turrets => TurretPlantSeconds,
            SigmaAct.Highlight => HighlightTelegraph + HighlightBurn + HighlightTelegraph2 + HighlightBurn + 0.3f,
            SigmaAct.Split => SplitSeconds,
            SigmaAct.Drift => DriftSeconds,
            SigmaAct.Merge => MergeSeconds,
            _ => 2f,
        };

        // ---------- Phase 1: summons, volleys, the race, the sweep ----------

        public const int StarArms = 10;
        public const float StarInterval = 0.72f;
        public const float StarSpinDegrees = 22f;
        public const float StarShotSpeed = 6.2f;
        public const int MaxSummonsAlive = 3; // milestone 27: 4 → 3 (the O's wind-up can be hit now; the soak: summons and blades ended its fights)
        /// <summary>
        /// Milestone 21: against the A, Σ keeps one number fewer on the field (its summons were the A's top killer at Σ in M19; the
        /// O rolls through them): at most 3 at once, a gather's sum of at most <see cref="MostEquationPartsVsA"/>, a digit fewer
        /// thrown after a SHIFT (<see cref="SigmaProfile.ThrowCount"/>).
        /// </summary>
        public const int MaxSummonsAliveVsA = 3;
        public const float SummonTelegraph = 1.4f;
        public const float SummonRadius = 3.6f;
        public const int SumTarget = 10;
        public const float ChaseSpeedPhase1 = 1.3f, StopDistancePhase1 = 8f;

        /// <summary>The big SHIFT key: how many keys of SHIFT it gives you, its size, the shadow before it lands.</summary>
        public const int BigKeyKeys = 3;
        public const float BigKeyScale = 2.6f, BigKeyDropSeconds = 0.7f;
        /// <summary>You take it within this of its centre; Σ within this of its own.</summary>
        public const float BigKeyGrabRadius = 1.15f, BigKeyBossRadius = 1.4f;
        /// <summary>Σ races at this share of your (lowercase) speed; the most a race lasts.</summary>
        public const float RaceSpeedShare = 0.75f, RaceTimeout = 7f;
        /// <summary>The A's lowercase speed (the slower letter), and Σ's racing speed against it.</summary>
        public const float PlayerBaseSpeed = 5.6f;
        public const float RaceSpeed = PlayerBaseSpeed * RaceSpeedShare;
        /// <summary>Σ races at this against you moving at <paramref name="yourSpeed"/> (it reads your speed when the key drops).</summary>
        public static float RaceSpeedAgainst(float yourSpeed) => Mathf.Max(3f, yourSpeed) * RaceSpeedShare;
        /// <summary>You won the race: it reels this long, open and harmless.</summary>
        public const float DeniedSeconds = 3.2f;

        /// <summary>
        /// Where the big key drops: a fair race. Both of you have to travel (at least <paramref name="minTravel"/>); it's about
        /// as far from you as from Σ (your share of the distance near <see cref="RaceSpeedShare"/>: you win if you go at once, a
        /// little late and Σ does), inside the walls, not under either of you. Deterministic for <paramref name="rng"/>.
        /// </summary>
        public static Vector2 RaceSpot(Rect bounds, Vector2 player, Vector2 sigma, System.Random rng, float margin = 3f, float minTravel = 7f)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            Vector2 best = bounds.center;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 64; i++)
            {
                // Candidates round you, a sprint away (clamped inside the walls).
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = Mathf.Lerp(minTravel, RaceLongest, (float)rng.NextDouble());
                // Flattened: the screen is wide and the HUD runs along the top, so it lands beside you more than above.
                Vector2 off = new Vector2(Mathf.Cos(ang) * dist, Mathf.Clamp(Mathf.Sin(ang) * dist, -ViewHalfHeight, ViewHalfHeight));
                Vector2 p = Clamp(player + off, bounds, margin);
                float score = RaceScore(p, player, sigma, minTravel);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            if (bestScore < float.MaxValue) return best;
            // Milestone 19: nothing round you was clear of you both (cornered, Σ beside you): the clear spot in the arena
            // that races best. The key never lands on Σ's hexagon or on you.
            for (float x = bounds.xMin + margin; x <= bounds.xMax - margin; x += 1f)
            for (float y = bounds.yMin + margin; y <= bounds.yMax - margin; y += 1f)
            {
                var p = new Vector2(x, y);
                float score = RaceScore(p, player, sigma, minTravel);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            if (bestScore < float.MaxValue) return best;
            // (A tiny arena: as far from Σ as it gets.)
            Vector2 away = (Vector2)bounds.center - sigma;
            return Clamp(sigma + (away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.right) * Mathf.Max(bounds.width, bounds.height), bounds, margin);
        }

        /// <summary>
        /// Milestone 19 (the designer's screenshot: a big key landed on Σ's hexagon): the big key always lands at least this far from
        /// Σ (its hexagon is about 3.4 across the middle, the key 1.5)...
        /// </summary>
        public const float RaceKeyFromSigma = 6.5f;
        /// <summary>...and at least this far from you (it's a race, not a gift).</summary>
        public const float RaceKeyFromPlayer = 5f;

        /// <summary>How well a spot races (lower is better); <see cref="float.MaxValue"/> inside either minimum distance.</summary>
        private static float RaceScore(Vector2 p, Vector2 player, Vector2 sigma, float minTravel)
        {
            float dp = Vector2.Distance(p, player), ds = Vector2.Distance(p, sigma);
            if (ds < RaceKeyFromSigma || dp < RaceKeyFromPlayer) return float.MaxValue;
            // Your distance over Σ's: a shade under equal (you win if you go at once), never past what you can win; a
            // sprint, not a trek across the whole arena.
            float ratio = dp / ds;
            float score = Mathf.Abs(ratio - 0.95f) * 10f;
            if (ratio > RaceFairRatio) score += 100f;
            if (dp < minTravel) score += (minTravel - dp) * 3f;
            if (ds < minTravel) score += (minTravel - ds) * 3f;
            if (dp > RaceLongest) score += (dp - RaceLongest) * 4f;
            return score;
        }

        /// <summary>
        /// The most your distance can be over Σ's for the race to be yours if you go at once: you move at 1/<see cref="RaceSpeedShare"/>
        /// of Σ's speed, less a reaction beat.
        /// </summary>
        public const float RaceFairRatio = 1.05f;
        /// <summary>The key lands at most about this far from you (a sprint).</summary>
        public const float RaceLongest = 13f;
        /// <summary>
        /// What you see round you in the fight (the boss camera, <see cref="CameraSize"/>, less the HUD): Σ's jumps, keys and
        /// copies stay inside this; anything on the walls gets an arrow at the edge of the screen.
        /// </summary>
        public const float ViewHalfWidth = 13f, ViewHalfHeight = 3.5f;
        /// <summary>The camera's size (half its height, world units) during the fight: a little wider than a wave's.</summary>
        public const float CameraSize = 9.4f;

        /// <summary>Weaving star volleys: angle of arm <paramref name="arm"/> of volley <paramref name="volley"/>.</summary>
        public static float StarArmAngle(int volley, int arm, float spinDegrees, int arms = StarArms)
        {
            arms = Mathf.Max(1, arms);
            float step = 360f / arms;
            float weave = (volley & 1) == 1 ? step * 0.5f : 0f;
            return Mathf.Repeat(spinDegrees + arm * step + weave, 360f);
        }

        /// <summary>A ring of <paramref name="count"/> shots with <paramref name="gap"/> missing in a row from <paramref name="gapAt"/>.</summary>
        public static List<float> RingAngles(int count, float offsetDegrees, int gap = 0, int gapAt = 0)
        {
            var list = new List<float>(count);
            if (count <= 0) return list;
            float step = 360f / count;
            for (int i = 0; i < count; i++)
            {
                int k = ((i - gapAt) % count + count) % count;
                if (gap > 0 && k < gap) continue;
                list.Add(Mathf.Repeat(offsetDegrees + i * step, 360f));
            }
            return list;
        }

        // The strikethrough sweep.
        public const float SweepTelegraph = 1.0f, SweepSpeed = 10.5f, SweepHalfWidth = 0.32f, SweepGap = 4.4f;
        /// <summary>It volleys slower while the line crosses (it's busy).</summary>
        public const float SweepVolleyMul = 1.5f;

        /// <summary>
        /// The <paramref name="index"/>-th sweep: alternately a horizontal line crossing the arena bottom to top (or top to
        /// bottom) and a vertical one crossing it side to side, starting from the wall farther from you (you see it coming).
        /// The gap sits within a few units of your lane, inside the walls, so it's always reachable.
        /// </summary>
        public static SigmaSweepPlan Sweep(Rect bounds, Vector2 player, int index, System.Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            bool vertical = (index & 1) == 1;
            float lo = vertical ? bounds.xMin : bounds.yMin, hi = vertical ? bounds.xMax : bounds.yMax;
            float you = vertical ? player.x : player.y;
            bool fromLow = you - lo > hi - you; // it comes from your roomier side…
            float reach = vertical ? ViewHalfWidth : ViewHalfHeight + 2.5f;
            // …starting at the edge of your view (or that wall, if it's nearer), so you see the telegraph, then on to the far wall.
            float from = fromLow ? Mathf.Max(lo + 0.3f, you - reach) : Mathf.Min(hi - 0.3f, you + reach);
            float to = fromLow ? hi - 0.3f : lo + 0.3f;
            float gLo = (vertical ? bounds.yMin : bounds.xMin) + SweepGap / 2f + 1f;
            float gHi = (vertical ? bounds.yMax : bounds.xMax) - SweepGap / 2f - 1f;
            float lane = vertical ? player.y : player.x;
            float offset = Mathf.Lerp(-6f, 6f, (float)rng.NextDouble());
            float gap = Mathf.Clamp(lane + offset, gLo, gHi);
            return new SigmaSweepPlan(vertical, from, to, gap, SweepGap);
        }

        /// <summary>Does the sweep line at <paramref name="at"/> (along its travel axis) touch <paramref name="p"/> (outside its gap)?</summary>
        public static bool SweepTouches(in SigmaSweepPlan s, float at, Vector2 p, float radius)
        {
            float d = Mathf.Abs((s.Vertical ? p.x : p.y) - at);
            return d <= SweepHalfWidth + radius && !s.InGap(p, radius * 0.5f);
        }

        // ---------- Summons (sums of 10) ----------

        private static readonly int[][] TenSums =
        {
            new[] { 3, 7 }, new[] { 1, 9 }, new[] { 2, 8 }, new[] { 4, 6 },
            new[] { 1, 2, 7 }, new[] { 1, 3, 6 }, new[] { 1, 4, 5 }, new[] { 2, 3, 5 },
            new[] { 1, 2, 3, 4 },
        };

        public static IReadOnlyList<int[]> AllSums => TenSums;

        /// <summary>
        /// The digits of Σ's <paramref name="summonIndex"/>-th summon: always adding up to <see cref="SumTarget"/>, at most
        /// <paramref name="maxParts"/> of them, none if there is no room for two. The first is 3 + 7.
        /// </summary>
        public static int[] Summons(System.Random rng, int maxParts, int summonIndex)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (maxParts < 2) return Array.Empty<int>();
            if (summonIndex <= 0) return (int[])TenSums[0].Clone();
            var fits = new List<int[]>();
            foreach (int[] s in TenSums)
                if (s.Length <= maxParts) fits.Add(s);
            return (int[])fits[rng.Next(fits.Count)].Clone();
        }

        /// <summary>"3 + 7 = 10". No parts: "= 0".</summary>
        public static string SumText(IReadOnlyList<int> parts)
        {
            if (parts == null || parts.Count == 0) return "= 0";
            int sum = 0;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0) sb.Append(" + ");
                sb.Append(parts[i]);
                sum += parts[i];
            }
            return sb.Append(" = ").Append(sum).ToString();
        }

        /// <summary>Where summon <paramref name="i"/> of <paramref name="count"/> appears around a point: evenly round it, turned off the line to you.</summary>
        public static Vector2 SummonOffset(int i, int count, Vector2 towardPlayer, float radius = SummonRadius)
        {
            count = Mathf.Max(1, count);
            float baseAngle = towardPlayer.sqrMagnitude > 1e-6f ? Mathf.Atan2(towardPlayer.y, towardPlayer.x) * Mathf.Rad2Deg : 90f;
            float a = (baseAngle + 180f / count + i * 360f / count) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        // ---------- The signature move: Σ SHIFTs ----------

        /// <summary>Pluck, power, then the throw.</summary>
        public const float PluckSeconds = 0.7f, PowerSeconds = 2.8f, ThrowSeconds = 0.9f;
        public static float SignatureSeconds => PluckSeconds + PowerSeconds + ThrowSeconds;
        /// <summary>Ring digits it throws out as numbers (phase 1 / later; phase 3 has no race: there it comes on its loop), and one
        /// SHIFT key for every this many.</summary>
        public static int ThrowCount(int phase) => phase <= 1 ? 2 : 3;

        /// <summary>
        /// Milestone 17: every number Σ puts on the field (its summons, what it throws, the sum's numbers) lands as the digit, flashes
        /// for this long and then SHIFTs into its symbol by itself: no SHIFT key to grab (M15 threw a key after every two thrown
        /// digits). Delete it while it flashes and it never turns.
        /// </summary>
        public const float SummonShiftSeconds = 2f;
        /// <summary>
        /// Milestone 19: while they flash, its numbers circle it at this speed (units a second), between these radii.
        /// </summary>
        public const float SummonCircleSpeed = 2.6f, SummonCircleMin = 4f, SummonCircleMax = 9f;

        /// <summary>
        /// Which ring digit it plucks (1-9): any but the last two it used, from <paramref name="rng"/>.
        /// </summary>
        public static int PickPower(System.Random rng, int last = 0, int beforeLast = 0)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var pool = new List<int>(9);
            for (int d = 1; d <= 9; d++)
                if (d != last && d != beforeLast) pool.Add(d);
            return pool[rng.Next(pool.Count)];
        }

        /// <summary><paramref name="count"/> different ring digits to throw out, never the plucked one.</summary>
        public static int[] ThrowDigits(System.Random rng, int plucked, int count)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            var pool = new List<int>(9);
            for (int d = 1; d <= 9; d++)
                if (d != plucked) pool.Add(d);
            count = Mathf.Clamp(count, 0, pool.Count);
            var picked = new int[count];
            for (int i = 0; i < count; i++)
            {
                int k = rng.Next(pool.Count);
                picked[i] = pool[k];
                pool.RemoveAt(k);
            }
            return picked;
        }

        /// <summary>Where thrown digit <paramref name="i"/> of <paramref name="count"/> lands: out from Σ, fanned, inside the arena.</summary>
        public static Vector2 ThrowSpot(Rect bounds, Vector2 sigma, Vector2 player, int i, int count, float distance = 7.5f)
        {
            Vector2 c = Clamp(sigma + SummonOffset(i, count, player - sigma, distance), bounds, 2f);
            return c;
        }

        /// <summary>The symbol's power in one name (results screen: "BIG !").</summary>
        public static string PowerName(int digit) => "BIG " + SymbolRules.SymbolForDigit(Mathf.Clamp(digit, 1, 9));

        // Power numbers (boss-sized symbol powers).
        /// <summary>
        /// BIG SWING. Milestone 19 ("the laser sword beam... would be way more powerful"): reach 10 → 13, the wind-up 0.8 → 1.3 s
        /// (the wedge, a ghost blade charging out along where it starts, Σ flashing), the swing 1 → 1.15 s, a blade twice as
        /// thick and white-hot, and its hit 26 → 36 (<see cref="PlayerHp.SigmaBigSwing"/>).
        /// </summary>
        public const float BigSwingReach = 13f, BigSwingArc = 300f, BigSwingWindup = 1.3f, BigSwingSeconds = 1.15f;
        /// <summary>How much thicker than the gather's blades the big swing's blade draws.</summary>
        public const float BigSwingWidth = 2.4f;
        /// <summary>Knockback of a big swing's hit.</summary>
        public const float BigSwingKnockback = 18f;
        public const float BigPullRadius = 15f, BigPullStrength = 5.2f, BigPullSeconds = 2.8f;
        public const int BigCoinFans = 3, BigCoinsPerFan = 7;
        /// <summary>Milestone 26 (E1): its cents are this much bigger than a $ number's (themselves bigger since M26).</summary>
        public const float BigCoinScale = 1.2f;
        public const float BigOrbitRadius = 9f, BigOrbitSpin = 130f, BigOrbitHitRadius = 0.85f;
        public const int BigOrbiters = 4;
        public const int BigDashes = 3;
        public const float BigDashAim = 0.55f;
        // 2026-12-01: each & doubles twice (1, 2, 4) and the last four burst into a few shots each (it was one ring of 10).
        public const int BigSplitShells = 3, BigSplitRing = 4, BigSplitDoubles = 2;
        public const float BigSplitFuse = 1.1f, BigSplitChildSpeed = 5.5f, BigSplitFork = 38f;
        public static float BigSplitFuseFor(int gen) => gen <= 0 ? BigSplitFuse : 0.75f;
        public static float BigSplitScale(int gen) => gen <= 0 ? 1.6f : gen == 1 ? 1.15f : 0.8f;
        public const int BigStarArms = 16;
        public const float BigStarInterval = 0.32f;
        // 9 — BIG ( (milestone 17: the 9's new power at boss size; it was a closing triangle of three brackets). Two big ('s
        // land linked a short way off you on Σ's side, their beam arming, then the fence sweeps across where you stood while
        // they spread apart: slowly at first (get round an end early, or step through while it arms), then wide.
        /// <summary>The telegraph (harmless, the beam arming) and the sweep.</summary>
        public const float BigFenceTelegraph = 1.1f, BigFenceSweep = 2f;
        /// <summary>Its line starts this far from where you stood (on Σ's side) and ends as far past it.</summary>
        public const float BigFenceStart = 5.5f;
        /// <summary>The gap between the two ('s at the start and the end of the sweep.</summary>
        public const float BigFenceStartGap = 3f, BigFenceEndGap = 28f;
        /// <summary>The beam's half width for hits (boss-sized).</summary>
        public const float BigFenceHalfWidth = 0.45f;

        /// <summary>How far the fence's line is from where you stood, <paramref name="k"/> (0-1) into the sweep: it crosses at half.</summary>
        public static float BigFenceOffset(float k) => Mathf.Lerp(BigFenceStart, -BigFenceStart, Mathf.Clamp01(k));

        /// <summary>The gap between its ('s <paramref name="k"/> into the sweep: slow at first (k²), then wide.</summary>
        public static float BigFenceGap(float k)
        {
            k = Mathf.Clamp01(k);
            return Mathf.Lerp(BigFenceStartGap, BigFenceEndGap, k * k);
        }

        // ---------- Phase 2: GATHER (dark SHIFT keys), the sum, the dash, the blades ----------

        /// <summary>The longest a gather lasts; it breaks early when the total reaches <see cref="GatherBreakAt"/>.</summary>
        public const float GatherSeconds = 7.5f;
        public const int GatherBreakAt = 20;
        /// <summary>A dark key comes in this often; the first a beat after the gather starts.</summary>
        public const float DarkKeyEvery = 0.95f, DarkKeyFirst = 0.35f;
        /// <summary>It drifts at this speed (homing on Σ), and Σ takes it within this of its centre.</summary>
        public const float DarkKeySpeed = 2.7f, AbsorbRadius = 1.5f;
        public const int MostEquationParts = 6;
        /// <summary>Milestone 21: a gather's sum against the A has at most this many numbers (6 against the O).</summary>
        public const int MostEquationPartsVsA = 4;
        /// <summary>
        /// Milestone 28: Σ puts as many numbers on the field against the O as against the others (a gather's sum of at most
        /// <see cref="MostEquationPartsVsA"/>, a digit fewer thrown after a SHIFT). M21 gave the O more because it rolled through
        /// them untouched; since M27 its wind-up can be hit, and M27's soak had its summons as the O's top killer at Σ (it met
        /// 25 a fight to the A's 10-17).
        /// </summary>
        public const bool FewerNumbersVsO = true;

        /// <summary>The most numbers a gather's sum has against the O (<paramref name="againstRoller"/>) or the others.</summary>
        public static int MostEquationPartsAgainst(bool againstRoller) =>
            againstRoller && !FewerNumbersVsO ? MostEquationParts : MostEquationPartsVsA;
        public const float EquationSeconds = 1.8f;
        public const float CrackedSeconds = 5f, CrackedEmptySeconds = 7f;
        /// <summary>A freed key drifts to you this fast (it speeds up as it closes in), and waits by you this long if you can't take it.</summary>
        public const float FreedKeySpeed = 5f, FreedKeyWait = 10f;

        /// <summary>A dark key's HP: a few of your hits (+50% a return level).</summary>
        public static int DarkKeyHp(int level) => Mathf.RoundToInt(4f * (1f + 0.5f * Mathf.Max(0, level)));

        /// <summary>The digit a dark key carries (2-8 mostly; the total is what it spits out).</summary>
        public static int DarkKeyDigit(System.Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            return 2 + rng.Next(7); // 2..8
        }

        /// <summary>The dark keys a gather sends (a few more on its returns).</summary>
        public static int DarkKeysPerGather(int level) => 9 + Mathf.Max(0, level);

        /// <summary>
        /// Where a dark key comes in: a point on a wall (just inside), away from you (at least <paramref name="awayFromPlayer"/>),
        /// so it drifts across the field toward Σ. Deterministic for <paramref name="rng"/>.
        /// </summary>
        public static Vector2 DarkKeySpawn(Rect bounds, Vector2 player, System.Random rng, float awayFromPlayer = 8f)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            Vector2 p = bounds.center;
            for (int i = 0; i < 16; i++)
            {
                p = WallPoint(bounds, rng, 0.8f);
                if (Vector2.Distance(p, player) >= awayFromPlayer) return p;
            }
            return p;
        }

        /// <summary>A point just inside a random wall (<paramref name="inset"/> in), away from the corners.</summary>
        public static Vector2 WallPoint(Rect bounds, System.Random rng, float inset, float cornerMargin = 3f)
        {
            int wall = rng.Next(4);
            float u = (float)rng.NextDouble();
            return wall switch
            {
                0 => new Vector2(Mathf.Lerp(bounds.xMin + cornerMargin, bounds.xMax - cornerMargin, u), bounds.yMax - inset),
                1 => new Vector2(Mathf.Lerp(bounds.xMin + cornerMargin, bounds.xMax - cornerMargin, u), bounds.yMin + inset),
                2 => new Vector2(bounds.xMin + inset, Mathf.Lerp(bounds.yMin + cornerMargin, bounds.yMax - cornerMargin, u)),
                _ => new Vector2(bounds.xMax - inset, Mathf.Lerp(bounds.yMin + cornerMargin, bounds.yMax - cornerMargin, u)),
            };
        }

        /// <summary>The gather's numbers: the absorbed digits, at most <paramref name="most"/> (the first ones; <see cref="MostEquationParts"/>).</summary>
        public static List<int> EquationParts(IReadOnlyList<int> absorbed, int most = MostEquationParts)
        {
            var parts = new List<int>();
            if (absorbed == null) return parts;
            for (int i = 0; i < absorbed.Count && parts.Count < most; i++) parts.Add(Mathf.Clamp(absorbed[i], 0, 9));
            return parts;
        }

        /// <summary>The gather breaks: at the threshold total, or out of time.</summary>
        public static bool GatherBreaks(int total, float seconds) => total >= GatherBreakAt || seconds >= GatherSeconds;

        // Dash and blades (kept from the old phase 2).
        // Milestone 19: the gather's blades 7.4 → 8.2 long, drawn brighter (BladeWidth).
        public const float BladeReach = 8.2f, BladeInner = 1.2f, BladeHalfWidth = 0.26f;
        public const float BladeWidth = 1.35f;
        public const float BladeSpinDegrees = 62f, BladeFlipSeconds = 3.6f;
        public const float BladeGrowSeconds = 0.45f;
        public const float BladeKnockback = 13f;
        public const float DashAimSeconds = 0.9f, DashSpeed = 24f, DashMaxLength = 34f, DashRecoverSeconds = 0.9f;
        public const float DashMargin = 2.2f;
        public const int DashSlamShots = 12;
        public const float StreakSeconds = 0.9f, StreakHalfWidth = 0.35f;
        public const float PullRadius = 9f, PullStrength = 4.2f, PullWindupSeconds = 0.5f;
        public const float ChaseSpeedPhase2 = 1.9f, StopDistancePhase2 = 3.2f;

        public static Vector2 DashEnd(Rect bounds, Vector2 from, Vector2 dir, float maxLength = DashMaxLength, float margin = DashMargin)
        {
            if (dir.sqrMagnitude < 1e-8f) return from;
            dir.Normalize();
            float tMax = maxLength;
            Rect inner = Rect.MinMaxRect(bounds.xMin + margin, bounds.yMin + margin, bounds.xMax - margin, bounds.yMax - margin);
            if (dir.x > 1e-6f) tMax = Mathf.Min(tMax, (inner.xMax - from.x) / dir.x);
            else if (dir.x < -1e-6f) tMax = Mathf.Min(tMax, (inner.xMin - from.x) / dir.x);
            if (dir.y > 1e-6f) tMax = Mathf.Min(tMax, (inner.yMax - from.y) / dir.y);
            else if (dir.y < -1e-6f) tMax = Mathf.Min(tMax, (inner.yMin - from.y) / dir.y);
            return from + dir * Mathf.Max(0f, tMax);
        }

        public static bool BladeTouches(Vector2 center, float angleDegrees, float inner, float reach, float halfWidth, Vector2 point, float radius)
        {
            float a = angleDegrees * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            return Geometry2D.DistanceToSegment(point, center + d * inner, center + d * reach) <= halfWidth + radius;
        }

        // ---------- Phase 3: PAGE (teleports, turrets, highlights) ----------

        public const float TeleportTelegraph = 0.75f;
        /// <summary>It lands at least this far from you.</summary>
        public const float TeleportNearest = 7.5f;
        public const float LandedSeconds = 3.8f;
        public const int LandedRing = 14;
        public const float RingShotSpeed = 4.2f;
        public const int SpiralArms = 3;
        public const float SpiralInterval = 0.19f, SpiralSpinDegrees = 105f, SpiralShotSpeed = 5f, LandedSpiralSeconds = 1.0f;
        public const float ChaseSpeedPhase3 = 1.1f, StopDistancePhase3 = 7f;

        /// <summary>
        /// Where it jumps to: at least <paramref name="minFromPlayer"/> from you, a fair way from where it is, inside the walls.
        /// </summary>
        public static Vector2 TeleportSpot(Rect bounds, Vector2 player, Vector2 current, System.Random rng, float minFromPlayer = TeleportNearest,
            float margin = 3f)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            Vector2 best = bounds.center;
            float bestScore = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                // Beside you, in view: left or right, at about your height.
                float side = rng.Next(2) == 0 ? -1f : 1f;
                var p = Clamp(player + new Vector2(side * Mathf.Lerp(minFromPlayer, ViewHalfWidth - 1f, (float)rng.NextDouble()),
                    Mathf.Lerp(-ViewHalfHeight + 1f, ViewHalfHeight - 1f, (float)rng.NextDouble())), bounds, margin);
                float dp = Vector2.Distance(p, player), dc = Vector2.Distance(p, current);
                // Far enough from you (not too far: it stays in the fight), and a real jump.
                float score = -Mathf.Abs(dp - (minFromPlayer + 2f)) * 0.5f + Mathf.Min(dc, 10f) * 0.4f;
                if (dp < minFromPlayer) score -= 50f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        // Turrets.
        public const float TurretPlantSeconds = 1.6f, TurretUnfoldSeconds = 0.8f;
        public const float TurretEvery = 2.8f, TurretWindup = 0.5f, TurretShotSpeed = 6.5f, TurretSpread = 14f;
        public const int TurretBurst = 3, MostTurrets = 3;
        public const float TurretScale = 1.7f, TurretInset = 1.1f;

        public static int TurretHp(int level) => Mathf.RoundToInt(40f * (1f + 0.5f * Mathf.Max(0, level)));
        /// <summary>Turrets it plants at a time (a third from its second return).</summary>
        public static int TurretsPerPlant(int level) => level >= 2 ? 3 : 2;

        /// <summary>
        /// A spot on a wall for a turret: just inside it, away from you (it shouldn't land on you), from the corners and from
        /// the turrets already up.
        /// </summary>
        public static Vector2 TurretSpot(Rect bounds, Vector2 player, IReadOnlyList<Vector2> existing, System.Random rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            Vector2 best = bounds.center;
            float bestScore = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                Vector2 p = WallPoint(bounds, rng, TurretInset, 4f);
                // A wall near you (where you can see it and shoot it), not on top of you.
                float score = -Mathf.Abs(Vector2.Distance(p, player) - 11f);
                if (existing != null)
                    foreach (Vector2 e in existing)
                        score += Mathf.Min(Vector2.Distance(p, e), 12f) * 0.8f - (Vector2.Distance(p, e) < 6f ? 40f : 0f);
                if (Vector2.Distance(p, player) < 6f) score -= 40f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>The way a turret at <paramref name="p"/> faces: into the arena, off its wall.</summary>
        public static Vector2 WallNormal(Rect bounds, Vector2 p)
        {
            float l = p.x - bounds.xMin, r = bounds.xMax - p.x, b = p.y - bounds.yMin, t = bounds.yMax - p.y;
            float m = Mathf.Min(Mathf.Min(l, r), Mathf.Min(b, t));
            if (m == l) return Vector2.right;
            if (m == r) return Vector2.left;
            if (m == b) return Vector2.up;
            return Vector2.down;
        }

        // Highlights (safe zones).
        public const int HighlightCols = 8, HighlightRows = 4;
        /// <summary>
        /// The selected boxes blink this long before they burn (the first selection, then the second), and burn this long.
        /// Milestone 17: a longer warning (was 1.5 s and 1.2 s): "give the player a bit more time to reach the safe square".
        /// </summary>
        public const float HighlightTelegraph = 2.2f, HighlightTelegraph2 = 1.8f, HighlightBurn = 0.6f;
        /// <summary>Safe boxes in a selection.</summary>
        public const int HighlightSafe = 3;

        /// <summary>The box (column, row) a point is in.</summary>
        public static int CellOf(Rect bounds, Vector2 p, int cols = HighlightCols, int rows = HighlightRows)
        {
            int c = Mathf.Clamp(Mathf.FloorToInt((p.x - bounds.xMin) / bounds.width * cols), 0, cols - 1);
            int r = Mathf.Clamp(Mathf.FloorToInt((p.y - bounds.yMin) / bounds.height * rows), 0, rows - 1);
            return r * cols + c;
        }

        public static Rect CellRect(Rect bounds, int cell, int cols = HighlightCols, int rows = HighlightRows)
        {
            float w = bounds.width / cols, h = bounds.height / rows;
            int c = cell % cols, r = cell / cols;
            return new Rect(bounds.xMin + c * w, bounds.yMin + r * h, w, h);
        }

        /// <summary>Boxes one step apart (8-way) count as next to each other.</summary>
        public static bool Adjacent(int a, int b, int cols = HighlightCols)
        {
            int ac = a % cols, ar = a / cols, bc = b % cols, br = b / cols;
            return Mathf.Max(Mathf.Abs(ac - bc), Mathf.Abs(ar - br)) == 1;
        }

        /// <summary>Boxes side by side (not diagonal): one step you can always make in time.</summary>
        public static bool Beside(int a, int b, int cols = HighlightCols)
        {
            int ac = a % cols, ar = a / cols, bc = b % cols, br = b / cols;
            return Mathf.Abs(ac - bc) + Mathf.Abs(ar - br) == 1;
        }

        /// <summary>How far <paramref name="p"/> is from box <paramref name="cell"/> (0 inside it).</summary>
        public static float DistanceToCell(Rect bounds, Vector2 p, int cell)
        {
            Rect r = CellRect(bounds, cell);
            float dx = Mathf.Max(0f, Mathf.Max(r.xMin - p.x, p.x - r.xMax));
            float dy = Mathf.Max(0f, Mathf.Max(r.yMin - p.y, p.y - r.yMax));
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// A selection: which boxes burn (true). <see cref="HighlightSafe"/> boxes stay safe. The box you're in burns; the one
        /// safe box you're meant to reach is beside yours (not diagonal), the side nearest you, so it's at most half a box away
        /// (well inside the telegraph); the rest are spread out at random. A second selection passes the first's safe boxes as
        /// <paramref name="notThese"/>: they burn this time too, and its near safe box is beside the box you're in by then.
        /// </summary>
        public static bool[] Highlight(System.Random rng, Rect bounds, Vector2 player, IReadOnlyList<int> notThese = null,
            int cols = HighlightCols, int rows = HighlightRows, int safe = HighlightSafe)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            int n = cols * rows;
            int near = CellOf(bounds, player, cols, rows);
            var burn = new bool[n];
            for (int i = 0; i < n; i++) burn[i] = true;
            var safeList = new List<int>();
            bool Blocked(int c) => c == near || notThese != null && Contains(notThese, c);
            // The one to reach: beside your box, the nearest side.
            int pick = -1;
            float best = float.MaxValue;
            for (int c = 0; c < n; c++)
            {
                if (!Beside(near, c, cols) || Blocked(c)) continue;
                float d = DistanceToCell(bounds, player, c) + (float)rng.NextDouble() * 0.01f;
                if (d < best)
                {
                    best = d;
                    pick = c;
                }
            }
            if (pick >= 0) safeList.Add(pick);
            // The rest anywhere else (spread out: not beside each other when it can help it).
            for (int guard = 0; safeList.Count < safe && guard < 200; guard++)
            {
                int c = rng.Next(n);
                if (Blocked(c) || safeList.Contains(c)) continue;
                bool crowded = false;
                foreach (int s0 in safeList)
                    if (Adjacent(s0, c, cols)) crowded = true;
                if (crowded && guard < 150) continue;
                safeList.Add(c);
            }
            foreach (int s0 in safeList) burn[s0] = false;
            return burn;
        }

        public static List<int> SafeCells(bool[] burn)
        {
            var list = new List<int>();
            if (burn == null) return list;
            for (int i = 0; i < burn.Length; i++)
                if (!burn[i]) list.Add(i);
            return list;
        }

        private static bool Contains(IReadOnlyList<int> list, int v)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == v) return true;
            return false;
        }

        // ---------- Before DIVIDE: the four pieces in the corners (2026-12-01) ----------

        public const int Anchors = 4;
        /// <summary>A piece is this many times a digit's size, moves this fast, and fires a + this often.</summary>
        public const float AnchorScale = 1.5f, AnchorSpeed = 3.2f, AnchorShotEvery = 2.8f;
        /// <summary>Each piece's HP as a share of Σ's whole (at least <see cref="AnchorMinHp"/>).</summary>
        public const float AnchorHpShare = 0.04f;
        public const int AnchorMinHp = 30;
        public static int AnchorHp(int sigmaMax) => Mathf.Max(AnchorMinHp, Mathf.RoundToInt(sigmaMax * AnchorHpShare));

        /// <summary>
        /// The part of the arena piece <paramref name="index"/> (0-3) roams: one corner's box, a third of the arena each way,
        /// kept off the walls. 0 = bottom left, 1 = bottom right, 2 = top left, 3 = top right.
        /// </summary>
        public static Rect AnchorZone(Rect arena, int index)
        {
            const float inset = 1.6f;
            float w = Mathf.Max(1f, arena.width * 0.34f - inset), h = Mathf.Max(1f, arena.height * 0.36f - inset);
            bool right = (index & 1) == 1, top = (index & 2) == 2;
            float x = right ? arena.xMax - inset - w : arena.xMin + inset;
            float y = top ? arena.yMax - inset - h : arena.yMin + inset;
            return new Rect(x, y, w, h);
        }

        // ---------- Phase 4: DIVIDE (copies, links, the merge) ----------

        public const int Copies = 3;
        /// <summary>A copy is this many times a digit's size (Σ itself is <see cref="Scale"/>).</summary>
        public const float CopyScale = 2.1f;
        public const float SplitSeconds = 2f, DriftSeconds = 11f, MergeSeconds = 1.6f;
        /// <summary>The copies fly out to this far from their centre, and merge when they're all within <see cref="MergeRadius"/>.</summary>
        public const float SplitRadius = 7.5f, MergeRadius = 1.6f, CopyOrbitSquash = 0.6f;
        /// <summary>They circle their centre this fast while drifting in.</summary>
        public const float DriftSpinDegrees = 22f;
        public const float LinkHalfWidth = 0.3f;
        public const float CopyShotEvery = 1.7f;
        public const int MergeRing = 24;
        /// <summary>Digits it throws when the copies merge ("the remainder").</summary>
        public const int MergeThrows = 2;

        /// <summary>A copy's HP when <paramref name="total"/> is split <paramref name="copies"/> ways (the remainder goes to the first).</summary>
        public static int[] SplitHp(int total, int copies = Copies)
        {
            copies = Mathf.Max(1, copies);
            total = Mathf.Max(copies, total);
            var hp = new int[copies];
            for (int i = 0; i < copies; i++) hp[i] = total / copies;
            hp[0] += total - hp[0] * copies;
            return hp;
        }

        /// <summary>Where copy <paramref name="i"/> of <paramref name="count"/> flies to: evenly round <paramref name="center"/>, inside the walls.</summary>
        public static Vector2 CopySpot(Rect bounds, Vector2 center, int i, int count, float turnDegrees, float radius = SplitRadius)
        {
            count = Mathf.Max(1, count);
            float a = (turnDegrees + i * 360f / count) * Mathf.Deg2Rad;
            // A wide ellipse: the screen is wide and the HUD runs along the top.
            return Clamp(center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * CopyOrbitSquash), bounds, 2.5f);
        }

        /// <summary>The middle of the arena where the copies drift round (a little toward you).</summary>
        public static Vector2 DriftCenter(Rect bounds, Vector2 player) => Clamp(Vector2.Lerp(bounds.center, player, 0.6f), bounds, SplitRadius * 0.7f);

        /// <summary>How far out the copies are <paramref name="t"/> seconds into the drift (out at once, back in by the end).</summary>
        public static float DriftRadius(float t, float radius = SplitRadius) =>
            Mathf.Lerp(radius, MergeRadius * 0.6f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.5f) / (DriftSeconds - 1.5f))));

        /// <summary>"120 + 95 + 60 = 275": the copies' HP adding back up.</summary>
        public static string MergeText(IReadOnlyList<int> hps) => SumText(hps);

        // ---------- Placement ----------

        public static Vector2 SpawnPoint(Rect bounds, Vector2 player, float minDistance = SpawnDistance, float margin = SpawnMargin)
        {
            Vector2 c = bounds.center;
            float side = FlankSide(bounds, player, 0f, minDistance, margin);
            var p = new Vector2(player.x + side * minDistance * 1.1f, Mathf.Lerp(player.y, c.y, 0.3f));
            p = Clamp(p, bounds, margin);
            if ((p - player).magnitude < minDistance)
            {
                Vector2 away = c - player;
                p = Clamp(player + (away.sqrMagnitude > 0.25f ? away.normalized : Vector2.up) * minDistance, bounds, margin);
            }
            return p;
        }

        public static float FlankSide(Rect bounds, Vector2 player, float current, float distance, float margin = SpawnMargin)
        {
            bool roomRight = player.x + distance <= bounds.xMax - margin;
            bool roomLeft = player.x - distance >= bounds.xMin + margin;
            if (current > 0f && roomRight) return 1f;
            if (current < 0f && roomLeft) return -1f;
            if (roomRight && roomLeft) return player.x <= bounds.center.x ? 1f : -1f;
            return roomRight ? 1f : roomLeft ? -1f : (player.x <= bounds.center.x ? 1f : -1f);
        }

        public static Vector2 Clamp(Vector2 p, Rect b, float m) =>
            new Vector2(Mathf.Clamp(p.x, b.xMin + m, b.xMax - m), Mathf.Clamp(p.y, b.yMin + m, b.yMax - m));
    }
}
