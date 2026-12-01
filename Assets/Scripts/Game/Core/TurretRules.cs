using System;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The T, the turret letter (milestone 22; reworked in milestone 25, docs/LETTER_T.md). Running drops a turret every
    /// <see cref="DropEvery"/> units, <see cref="BaseTurrets"/> at most; past the cap the oldest folds up and drops again where
    /// you are; standing still drops nothing. Holding the attack button, every turret fires at the cursor point (their shots
    /// meet there); Tab Complete makes them fire at the nearest number by themselves. Turrets are fragile: a touch breaks one, a
    /// couple of shots too. Every number here is pure and EditMode-tested.
    /// </summary>
    public static class TurretRules
    {
        /// <summary>Units you run between drops (t and T): the cap fills in about 4 s of running.</summary>
        public const float DropEvery = 3f;
        /// <summary>CAPS LOCK "All Tabs": drops come almost at once.</summary>
        public const float CapsDropEvery = 1f;
        /// <summary>Turrets standing at once (Pin Tab adds <see cref="PinTabTurrets"/>).</summary>
        public const int BaseTurrets = 8;
        /// <summary>The T (SHIFT) allows one more while it lasts.</summary>
        public const int ShiftedExtra = 1;
        /// <summary>Hits a turret takes: a t two shots, a heavy T three (Reinforced Stem +1 a level).</summary>
        public const int SmallHits = 2, HeavyHits = 3;
        /// <summary>
        /// Each turret fires this much slower than the T's gun says: 0.45 of a milestone-22 turret, so all eight do 1.2x what
        /// three did then. (1.6 first: the M25 soak's T, its field at the cap almost all the time, dealt 1.6x the A's damage
        /// and won 80-85% to the A's 20-30%.)
        /// </summary>
        public const float FireIntervalMul = 2.58f; // 2026-11-30 (playtest: "slightly weaker"): 2.5 → // milestone 27's soak: 2.2 left the T 30 points over the A
        /// <summary>How far a turret sees a number to shoot by itself (Tab Complete), x the run's range.</summary>
        public const float Range = 9f;
        /// <summary>Numbers and symbols this close to a turret go for it before you.</summary>
        public const float DrawRange = 8f;
        /// <summary>A shooter ($, HEAVY guns) with a turret this close may aim at it instead of you ...</summary>
        public const float ShotDrawRange = 13f;
        /// <summary>... this share of the time (always, when the turret is nearer than you), re-rolled every <see cref="ShotPickSeconds"/>.</summary>
        public const float ShotTurretChance = 0.6f;
        public const float ShotPickSeconds = 2f;
        /// <summary>Hits closer together than this count once (a * volley, a beam's sweep).</summary>
        public const float HitGrace = 0.12f;
        /// <summary>A number keeps away this long from a turret it just bit (a touch breaks one: no second bite on the next).</summary>
        public const float BiteInterval = 0.5f;
        /// <summary>A step longer than this isn't running (a teleport, the bench putting you in the middle).</summary>
        public const float TeleportStep = 6f;

        // ---- Cards ----
        /// <summary>Tab Stop: the gap between drops x0.7 a level (3 → 2.1 → 1.47 units).</summary>
        public const float TabStopMul = 0.7f;
        /// <summary>Reinforced Stem: +1 hit a level (a touch or a shot more).</summary>
        public const int StemHits = 1;
        /// <summary>Pin Tab: more turrets standing at once.</summary>
        public const int PinTabTurrets = 2;
        /// <summary>Ctrl+T: a broken turret drops again where you are, at most this often.</summary>
        public const float RedropCooldown = 0.6f;
        /// <summary>Decoy: +50% draw range a level; you take 15% less while a turret is drawing numbers.</summary>
        public const float DecoyRangeAdd = 0.5f;
        public const float DecoyDamageCut = 0.15f;
        /// <summary>Tab Bomb: the burst's reach (level 1, +0.6 a level) and its damage (a t's 8, a T's 12; x1.5 at level 2).</summary>
        public const float TabBombRadius = 2.2f, TabBombRadiusStep = 0.6f;
        public const int TabBombSmall = 8, TabBombHeavy = 12;
        /// <summary>Tab Stack: turrets this close fire together.</summary>
        public const float StackReach = 3f;

        /// <summary>Turrets allowed standing: 8, +2 with Pin Tab, +1 while SHIFTed.</summary>
        public static int MaxTurrets(PlayerStats s, bool shifted) =>
            BaseTurrets + Math.Max(0, s != null ? s.TurretsExtra : 0) + (shifted ? ShiftedExtra : 0);

        /// <summary>The bench (a still T): half the cap stands round it, the field a running T usually has.</summary>
        public static int BenchTurrets(int cap) => Math.Max(1, (cap + 1) / 2);

        /// <summary>Units between drops: 3 (Tab Stop sooner), CAPS LOCK 1 (or Tab Stop's, if that's sooner still).</summary>
        public static float DropSpacing(PlayerStats s, bool caps)
        {
            float normal = DropEvery * Mathf.Clamp(s != null ? s.TurretDropMul : 1f, 0.2f, 2f);
            return caps ? Mathf.Min(CapsDropEvery, normal) : normal;
        }

        /// <summary>A turret's hits: 2 small, 3 heavy, +1 a Reinforced Stem.</summary>
        public static int MaxHits(PlayerStats s, bool heavy) =>
            (heavy ? HeavyHits : SmallHits) + Math.Max(0, s != null ? s.TurretToughness : 0);

        /// <summary>What a hit takes off a turret: a touch breaks a bare one (all its base hits), anything else one hit.</summary>
        public static int HitCost(DamageKind kind, int amount, bool heavy) =>
            amount <= 0 ? 0 : kind == DamageKind.Contact ? (heavy ? HeavyHits : SmallHits) : 1;

        /// <summary>The turret's fire interval: the gun's, x<see cref="FireIntervalMul"/>.</summary>
        public static float FireInterval(float gunInterval) => Mathf.Max(0.04f, gunInterval) * FireIntervalMul;

        /// <summary>How far a turret shoots by itself: 9 x the run's range (Tracking shortens it, Backspace and Italic's speed don't).</summary>
        public static float Reach(PlayerStats s) => Range * Mathf.Clamp(s != null ? s.RangeMul : 1f, 0.5f, 2f);

        /// <summary>How close numbers must be to go for a turret first: 8, +50% a Decoy level.</summary>
        public static float DrawReach(PlayerStats s) => DrawRange * (1f + DecoyRangeAdd * Math.Max(0, s != null ? s.DecoyLevel : 0));

        /// <summary>
        /// Does a shooter aim at a turret <paramref name="toTurret"/> away rather than you (<paramref name="toYou"/> away)?
        /// In <see cref="ShotDrawRange"/>: always when it's nearer than you, else on a roll under <see cref="ShotTurretChance"/>.
        /// </summary>
        public static bool ShootsTurret(float toTurret, float toYou, float roll01) =>
            toTurret <= ShotDrawRange && (toTurret < toYou || roll01 < ShotTurretChance);

        /// <summary>Decoy: hits on you x0.85 while one of your turrets is drawing numbers.</summary>
        public static float DecoyMul(PlayerStats s, bool drawing) => s != null && s.DecoyLevel > 0 && drawing ? 1f - DecoyDamageCut : 1f;

        /// <summary>Tab Bomb: a turret's burst, for the share of hits it had left (a break: all of it; 0 = no card).</summary>
        public static int TabBombDamage(bool heavy, float share, int level) =>
            level <= 0 || share <= 0f ? 0
                : Math.Max(1, Mathf.RoundToInt((heavy ? TabBombHeavy : TabBombSmall) * Mathf.Min(1f, share) * (level >= 2 ? 1.5f : 1f)));

        public static float TabBombReach(int level) => level <= 0 ? 0f : TabBombRadius + TabBombRadiusStep * (level - 1);

        /// <summary>What a drop that's due does: there's room, or the oldest folds up to make room.</summary>
        public static DropAction Decide(int standing, int cap) => standing < cap ? DropAction.Drop : DropAction.FoldOldest;

        /// <summary>Standing over the cap (SHIFT ended, a card removed in the LAB): how many fold up now.</summary>
        public static int OverCap(int standing, int cap) => Math.Max(0, standing - cap);

        /// <summary>
        /// Where a turret at <paramref name="me"/> fires. Holding the attack: at the cursor (with Tab Complete, a turret the cursor is
        /// out of reach of takes its own nearest target, if it has one). Not holding: with Tab Complete its nearest target, else
        /// nothing. Null = hold fire.
        /// </summary>
        public static Vector2? AimPoint(Vector2 me, bool held, Vector2 cursor, bool autocomplete, Vector2? nearest, float reach)
        {
            if (held && (!autocomplete || nearest == null || (cursor - me).sqrMagnitude <= reach * reach)) return cursor;
            if (autocomplete && nearest.HasValue) return nearest;
            return held ? cursor : (Vector2?)null;
        }

        /// <summary>
        /// Tab Complete's pick among targets in reach: a dark SHIFT key on its way to Σ first, then an open number before one in a
        /// shell, then the nearest. Lower is better (compare the keys).
        /// </summary>
        public static float TargetScore(float distance, bool darkKey, bool shut) => distance + (darkKey ? 0f : 1000f) + (shut ? 1000f : 0f);
    }

    public enum DropAction
    {
        Drop,
        FoldOldest,
    }

    /// <summary>
    /// The T's odometer (pure): fed the letter's position every frame, it says when a turret is due. Only running counts:
    /// standing still adds nothing, a jump longer than <see cref="TurretRules.TeleportStep"/> (a teleport) is ignored. A due
    /// drop stays due until it happens (Ctrl+T makes one due when a turret breaks).
    /// </summary>
    public sealed class TurretOdometer
    {
        private Vector2 _last;
        private bool _has;

        /// <summary>Units run since the last drop.</summary>
        public float Travelled { get; private set; }
        /// <summary>A drop is due and hasn't happened yet.</summary>
        public bool Due { get; private set; }

        public void Reset(Vector2 at)
        {
            _last = at;
            _has = true;
            Travelled = 0f;
            Due = false;
        }

        /// <summary>Moved to <paramref name="at"/>: true when a drop is due (call <see cref="Dropped"/> once it happens).</summary>
        public bool Move(Vector2 at, float spacing)
        {
            if (!_has)
            {
                Reset(at);
                return false;
            }
            float d = (at - _last).magnitude;
            _last = at;
            if (d <= TurretRules.TeleportStep) Travelled += d;
            if (Travelled >= Mathf.Max(0.1f, spacing)) Due = true;
            return Due;
        }

        /// <summary>Ctrl+T: a turret broke, so the next one is due now (it drops on the next frame, standing still or not).</summary>
        public void MakeDue() => Due = true;

        /// <summary>The due turret went down: start counting again (a long step's spare distance doesn't carry).</summary>
        public void Dropped()
        {
            Due = false;
            Travelled = 0f;
        }
    }
}
