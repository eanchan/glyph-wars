using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// Milestone 21: Σ comes in two sizes. <see cref="Sum"/> is THE SUM, the final boss (every number here is
    /// <see cref="SigmaRules"/>' own, so the story's Σ plays as before). <see cref="Subtotal"/> is THE SUBTOTAL, the mini-Σ that
    /// arrives once wave 5's last number is deleted (and on endless 15, 25 …): a small amber Σ, a quarter of the HP, two phases,
    /// summons that add up to 5, light volleys, and one signature move, a short BIG SWING, with a shell only while it winds that
    /// up. The fight (<c>SigmaBoss</c>) reads whichever profile it was made with; the code isn't forked.
    /// Pure, EditMode-tested (docs/BOSS_SIGMA.md, "THE SUBTOTAL").
    /// </summary>
    public sealed class SigmaProfile
    {
        /// <summary>The mini-Σ (THE SUBTOTAL), not the final boss.</summary>
        public bool Mini { get; private set; }
        /// <summary>"THE SUM" / "THE SUBTOTAL" (the boss bar, the banner, the end screen).</summary>
        public string Name { get; private set; }
        /// <summary>The intro banner's second line.</summary>
        public string Tagline { get; private set; }
        public int BaseHp { get; private set; }
        /// <summary>How many times a digit's size it is (Σ 3.4; the subtotal 0.55 of that).</summary>
        public float Scale { get; private set; }
        public float Mass { get; private set; }
        /// <summary>The share of max HP where each phase begins (the first is 1).</summary>
        private float[] _tops;
        private SigmaAct[][] _loops;
        private float[] _chase, _stop;
        /// <summary>Its summons add up to this (10 for Σ, 5 for the subtotal).</summary>
        public int SumTarget { get; private set; }
        private int[][] _sums;
        private int _summonsAlive, _summonsAliveVsA;
        public float IntroSeconds { get; private set; }
        public float TransitionSeconds { get; private set; }
        /// <summary>Real seconds between its death and the win / the break (its death plays out).</summary>
        public float OutroSeconds { get; private set; }
        /// <summary>Its volleys: arms, seconds between them, shot speed.</summary>
        public int StarArms { get; private set; }
        public float StarInterval { get; private set; }
        public float StarShotSpeed { get; private set; }
        /// <summary>All its hits on you (touch, shots, moves) are this share of Σ's.</summary>
        public float DamageMul { get; private set; }
        /// <summary>BIG SWING: reach, arc, wind-up, swing, hit and knockback.</summary>
        public float SwingReach { get; private set; }
        public float SwingArc { get; private set; }
        public float SwingWindup { get; private set; }
        public float SwingSeconds { get; private set; }
        public int SwingDamage { get; private set; }
        public float SwingKnockback { get; private set; }
        /// <summary>The one digit it always plucks for its signature (0: any, as Σ picks).</summary>
        public int FixedPower { get; private set; }
        /// <summary>Its signature is shelled only while it plucks and winds up (the subtotal's short shell).</summary>
        public bool ShortShell { get; private set; }
        /// <summary>It's enraged (Swift, red) from this phase on (past its last: never).</summary>
        public int EnragedFrom { get; private set; }
        /// <summary>A phase change's roar: how far it erases your shots, how hard it shoves you.</summary>
        public float RoarRadius { get; private set; }
        public float RoarPush { get; private set; }
        private int _rewardBase, _rewardPerLevel;
        private int _throwFirst, _throwLater;

        public int Phases => _tops.Length;

        // ---------- The two ----------

        /// <summary>THE SUM, the final boss: <see cref="SigmaRules"/>' numbers.</summary>
        public static readonly SigmaProfile Sum = new SigmaProfile
        {
            Mini = false,
            Name = "THE SUM",
            Tagline = "THE FINAL NUMBER",
            BaseHp = SigmaRules.BaseHp,
            Scale = SigmaRules.Scale,
            Mass = SigmaRules.Mass,
            _tops = new[] { 1f, 0.7f, 0.45f, 0.25f },
            _loops = new[]
            {
                Copy(SigmaRules.Loop(1)), Copy(SigmaRules.Loop(2)), Copy(SigmaRules.Loop(3)), Copy(SigmaRules.Loop(4)),
            },
            _chase = new[] { SigmaRules.ChaseSpeedPhase1, SigmaRules.ChaseSpeedPhase2, SigmaRules.ChaseSpeedPhase3, SigmaRules.ChaseSpeedPhase3 },
            _stop = new[] { SigmaRules.StopDistancePhase1, SigmaRules.StopDistancePhase2, SigmaRules.StopDistancePhase3, SigmaRules.StopDistancePhase3 },
            SumTarget = SigmaRules.SumTarget,
            _sums = Copy(SigmaRules.AllSums),
            _summonsAlive = SigmaRules.MaxSummonsAlive,
            _summonsAliveVsA = SigmaRules.MaxSummonsAliveVsA,
            IntroSeconds = SigmaRules.IntroSeconds,
            TransitionSeconds = SigmaRules.TransitionSeconds,
            OutroSeconds = SigmaRules.OutroSeconds,
            StarArms = SigmaRules.StarArms,
            StarInterval = SigmaRules.StarInterval,
            StarShotSpeed = SigmaRules.StarShotSpeed,
            DamageMul = 1f,
            SwingReach = SigmaRules.BigSwingReach,
            SwingArc = SigmaRules.BigSwingArc,
            SwingWindup = SigmaRules.BigSwingWindup,
            SwingSeconds = SigmaRules.BigSwingSeconds,
            SwingDamage = PlayerHp.SigmaBigSwing,
            SwingKnockback = SigmaRules.BigSwingKnockback,
            FixedPower = 0,
            ShortShell = false,
            EnragedFrom = SigmaRules.EnragedFrom,
            RoarRadius = SigmaRules.TransitionClearRadius,
            RoarPush = SigmaRules.TransitionPush,
            _rewardBase = 150,
            _rewardPerLevel = 100,
            _throwFirst = 2,
            _throwLater = 3,
        };

        /// <summary>
        /// THE SUBTOTAL, the mini-Σ after wave 5: 450 HP (M21's soak: wave-5 builds deal it 4-10 a second, so 750 made an
        /// 80-145 s fight for the casual bots, not 40-70 s), 0.55 of Σ's size, slower; two phases: ADD to half (its summons add up
        /// to 5, "2 + 3 = 5", two at a time, and SHIFT by themselves like Σ's), then SWING (a short BIG SWING: reach 9, a 240°
        /// arc, 20; shelled only while it winds up; no more sums, the soak's other half: they were most of what hurt you there);
        /// 6-arm volleys every second. Its hits are 70% of Σ's.
        /// </summary>
        public static readonly SigmaProfile Subtotal = new SigmaProfile
        {
            Mini = true,
            Name = "THE SUBTOTAL",
            Tagline = "A MINI BOSS",
            BaseHp = 450,
            Scale = SigmaRules.Scale * 0.55f,
            Mass = SigmaRules.Mass * 0.5f,
            _tops = new[] { 1f, 0.5f },
            _loops = new[]
            {
                // ADD, cut down: it sums, then volleys.
                new[] { SigmaAct.Summon, SigmaAct.Volley, SigmaAct.Signature, SigmaAct.Volley },
                // SWING: it opens with its signature, then volleys between them (M21's soak: no more sums here).
                new[] { SigmaAct.Signature, SigmaAct.Volley, SigmaAct.Volley },
            },
            _chase = new[] { 1.0f, 1.1f },
            _stop = new[] { 7f, 6f },
            SumTarget = 5,
            _sums = new[] { new[] { 2, 3 }, new[] { 1, 4 } },
            _summonsAlive = 2,
            _summonsAliveVsA = 2,
            IntroSeconds = 2.1f,
            TransitionSeconds = 1.1f,
            OutroSeconds = 2.3f,
            StarArms = 6,
            StarInterval = 1.05f,
            StarShotSpeed = 5.2f,
            DamageMul = 0.55f, // milestone 27's soak: 0.7 killed a third of the casual runs here
            SwingReach = 9f,
            SwingArc = 240f,
            SwingWindup = 1.3f,
            SwingSeconds = 1.0f,
            SwingDamage = 20,
            SwingKnockback = 12f,
            FixedPower = 1,
            ShortShell = true,
            EnragedFrom = int.MaxValue,
            RoarRadius = 6.5f,
            RoarPush = 10f,
            _rewardBase = 60,
            _rewardPerLevel = 30,
            _throwFirst = 1,
            _throwLater = 1,
        };

        // ---------- HP and phases (the same rules as Σ's: a hit never skips a phase) ----------

        public int MaxHp(in SigmaScaling s) => Mathf.Max(1, Mathf.RoundToInt(BaseHp * s.HpMul));

        /// <summary>The share of max HP where <paramref name="phase"/> begins (1 for the first).</summary>
        public float PhaseTop(int phase) => _tops[Mathf.Clamp(phase, 1, Phases) - 1];

        /// <summary>HP where <paramref name="phase"/> ends (rounded down to whole percent of max), 0 for the last.</summary>
        public int PhaseFloor(int phase, int max) =>
            phase >= Phases ? 0 : (int)(max * (long)Mathf.RoundToInt(PhaseTop(Mathf.Max(1, phase) + 1) * 100f) / 100);

        /// <summary>The phase at <paramref name="current"/> of <paramref name="max"/> HP.</summary>
        public int PhaseFor(int current, int max)
        {
            if (max <= 0) return Phases;
            for (int p = 1; p < Phases; p++)
                if (current > PhaseFloor(p, max)) return p;
            return Phases;
        }

        /// <summary>The lowest HP a hit can leave right now (see <see cref="SigmaRules.HitFloor"/>).</summary>
        public int HitFloor(int phase, int max) => PhaseFloor(phase, max);

        /// <summary>The moves <paramref name="phase"/> loops through.</summary>
        public IReadOnlyList<SigmaAct> Loop(int phase) => _loops[Mathf.Clamp(phase, 1, Phases) - 1];

        public float ChaseSpeed(int phase) => _chase[Mathf.Clamp(phase, 1, _chase.Length) - 1];
        public float StopDistance(int phase) => _stop[Mathf.Clamp(phase, 1, _stop.Length) - 1];

        /// <summary>What deleting it pays (before the run's gold upgrades): Σ 150 + 100 a return; the subtotal 60 + 30.</summary>
        public int Reward(int level) => _rewardBase + _rewardPerLevel * Mathf.Max(0, level);

        // ---------- Its numbers ----------

        /// <summary>
        /// The most of its numbers on the field at once. Milestone 21: Σ keeps one fewer against the A (3, 4 against the O): the A
        /// can't roll through them, and they were the A's top killer at Σ in every M19 cell.
        /// </summary>
        public int MaxSummonsAlive(bool againstRoller) => againstRoller ? _summonsAlive : _summonsAliveVsA;

        /// <summary>
        /// Ring digits it throws out after its signature (phase 1 / later); one fewer for Σ (at least 1): against the A and the T
        /// since M21, against the O too since M28 (<see cref="SigmaRules.FewerNumbersVsO"/>).
        /// </summary>
        public int ThrowCount(int phase, bool againstRoller)
        {
            int n = phase <= 1 ? _throwFirst : _throwLater;
            if (!Mini && (!againstRoller || SigmaRules.FewerNumbersVsO)) n -= 1;
            return Mathf.Max(1, n);
        }

        /// <summary>
        /// The digits of its <paramref name="summonIndex"/>-th summon: adding up to <see cref="SumTarget"/>, at most
        /// <paramref name="maxParts"/> of them, none without room for two. The first is the first of its sums (3 + 7, 2 + 3).
        /// </summary>
        public int[] Summons(System.Random rng, int maxParts, int summonIndex)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (!Mini) return SigmaRules.Summons(rng, maxParts, summonIndex);
            if (maxParts < 2) return Array.Empty<int>();
            if (summonIndex <= 0) return (int[])_sums[0].Clone();
            var fits = new List<int[]>();
            foreach (int[] s in _sums)
                if (s.Length <= maxParts) fits.Add(s);
            return fits.Count == 0 ? Array.Empty<int>() : (int[])fits[rng.Next(fits.Count)].Clone();
        }

        public IReadOnlyList<int[]> AllSums => _sums;

        /// <summary>Its BIG SWING's hit (its share of Σ's, before power).</summary>
        public int Hit(int baseDamage) => Mathf.Max(1, Mathf.RoundToInt(baseDamage * DamageMul));

        // ---------- Where it shows up ----------

        /// <summary>The story's mini-Σ wave: it comes once wave 5's last number is deleted.</summary>
        public const int StoryMiniWave = 5;

        /// <summary>
        /// THE SUBTOTAL comes on wave <paramref name="wave"/> (after its numbers): the story's wave 5; in endless 5, 15, 25 …
        /// (between Σ's returns on 10, 20, 30).
        /// </summary>
        public static bool IsMiniWave(int wave, bool endless) =>
            endless ? wave >= StoryMiniWave && wave % EndlessRules.BossEvery == StoryMiniWave : wave == StoryMiniWave;

        /// <summary>Its level on <paramref name="wave"/>: 0 on 5, 1 on 15, 2 on 25 … (Σ's ladder: <see cref="SigmaRules.ForLevel"/>).</summary>
        public static int MiniLevel(int wave) => Math.Max(0, wave / EndlessRules.BossEvery);

        /// <summary>How strong the subtotal on <paramref name="wave"/> is (before the difficulty).</summary>
        public static SigmaScaling MiniScaling(int wave) => SigmaRules.ForLevel(MiniLevel(wave));

        private static SigmaAct[] Copy(IReadOnlyList<SigmaAct> list)
        {
            var a = new SigmaAct[list.Count];
            for (int i = 0; i < a.Length; i++) a[i] = list[i];
            return a;
        }

        private static int[][] Copy(IReadOnlyList<int[]> list)
        {
            var a = new int[list.Count][];
            for (int i = 0; i < a.Length; i++) a[i] = (int[])list[i].Clone();
            return a;
        }
    }
}
