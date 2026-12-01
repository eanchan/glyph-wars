using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameOff.Game.Core
{
    /// <summary>
    /// The numbers behind the four elements (pure, EditMode-tested). Per-number state and its clock is
    /// <see cref="StatusState"/>; the scene side (visuals, damage, lightning) is <c>StatusEffects</c> / <c>ElementHits</c>.
    /// <list type="bullet">
    /// <item><b>Burn</b>: <see cref="BaseBurnDamage"/> every <see cref="BurnTick"/> s for <see cref="BurnSeconds"/> s
    /// (2 a second). A new burn refreshes the duration and keeps the stronger tick; it doesn't reset the tick timer.</item>
    /// <item><b>Chill</b>: each stack slows by <see cref="SlowPerStack"/> (movement and ability tempo, up to
    /// <see cref="MaxSlow"/>); stacks last <see cref="ChillSeconds"/> after the last chill. <see cref="FreezeStacks"/> stacks
    /// = <b>Frozen</b> for <see cref="FreezeSeconds"/> (no moving, no attacking); after a thaw it can't refreeze for
    /// <see cref="FreezeGrace"/> s.</item>
    /// <item><b>Shock</b>: lightning hops from the hit to the nearest number in <see cref="ShockRange"/>, then on from
    /// there (a chain, never the same number twice), each hop dealing <see cref="ShockDamageFraction"/> of the hit.</item>
    /// <item><b>Poison</b>: stacks (up to <see cref="MaxPoisonStacks"/>) tick <see cref="PoisonDamagePerStack"/> each every
    /// <see cref="PoisonTick"/> s, and each makes the number take <see cref="PoisonVulnPerStack"/> more damage. All stacks
    /// go <see cref="PoisonSeconds"/> s after the last poisoning.</item>
    /// </list>
    /// </summary>
    public static class StatusRules
    {
        // Milestone 19 ("every power-up should feel more powerful", "burn more, lightning more"): burns tick 2 (was 1: 4 a
        // second); a chill slows 15% a stack (12%) to 65% (60%) and 4 freeze (5) for 2 s (1.6); lightning hops to 3 (2) within 5.5
        // (4.5) for 80% of the hit (50%), at least 2; poison ticks 1 a stack (0.5) and each makes a number take 8% more (5%, to 60%).
        public const float BurnSeconds = 3f;
        public const float BurnTick = 0.5f;
        public const float BaseBurnDamage = 2f;

        public const float ChillSeconds = 2.5f;
        public const float SlowPerStack = 0.15f;
        public const float MaxSlow = 0.65f;
        public const int FreezeStacks = 4;
        public const float FreezeSeconds = 2f;
        public const float FreezeGrace = 1f;

        public const int BaseShockChains = 3;
        public const float ShockRange = 5.5f;
        public const float ShockDamageFraction = 0.8f;
        /// <summary>Milestone 19: a lightning hop deals at least this (a pellet's 1 x 0.8 rounded to 1 before).</summary>
        public const int ShockMinDamage = 2;
        /// <summary>How long a shocked number crackles (visual; and the window a Power Surge stun starts in).</summary>
        public const float ShockedSeconds = 0.45f;

        public const float PoisonSeconds = 4f;
        public const float PoisonTick = 1f;
        public const float PoisonDamagePerStack = 1f;
        public const int MaxPoisonStacks = 10;
        public const float PoisonVulnPerStack = 0.08f;
        public const float MaxPoisonVuln = 0.6f;

        /// <summary>
        /// A boss (<see cref="StatusState.Resilient"/>) shrugs off crowd control: frozen it only slows to this (it keeps
        /// acting), a stun staggers it to <see cref="ResilientStunSpeed"/> for half as long, chill slows it half as much,
        /// a freeze lasts <see cref="ResilientFreezeScale"/> as long and it can't refreeze for <see cref="ResilientFreezeGrace"/> s.
        /// </summary>
        public const float ResilientFrozenSpeed = 0.35f;
        public const float ResilientStunSpeed = 0.6f;
        public const float ResilientStunScale = 0.5f;
        public const float ResilientChillScale = 0.5f;
        public const float ResilientFreezeScale = 0.75f;
        public const float ResilientFreezeGrace = 4f;

        /// <summary>Fragments roll elements at half the chance (there are many of them).</summary>
        public const float FragmentElementChance = 0.5f;
        /// <summary>An explosion rolls the shot's elements at half the chance on each number it catches.</summary>
        public const float BlastElementChance = 0.5f;

        /// <summary>Speed and tempo lost to <paramref name="stacks"/> chills (0..<see cref="MaxSlow"/>).</summary>
        public static float SlowFor(int stacks) => Mathf.Clamp(stacks * SlowPerStack, 0f, MaxSlow);

        /// <summary>Extra damage taken (fraction) from <paramref name="stacks"/> of poison.</summary>
        public static float VulnerabilityFor(int stacks) => Mathf.Clamp(stacks * PoisonVulnPerStack, 0f, MaxPoisonVuln);

        /// <summary>What one lightning hop deals: a fraction of the hit, at least 1.</summary>
        public static int ShockDamage(int hit, float fraction) =>
            Mathf.Max(fraction > 0f ? ShockMinDamage : 1, Mathf.RoundToInt(Mathf.Max(0, hit) * Mathf.Max(0f, fraction)));

        /// <summary>
        /// Which elements a hit fires: each element rolls its own chance (times <paramref name="chanceMul"/>) against its
        /// own roll in [0, 1).
        /// </summary>
        public static Element Roll(in ElementPayload p, float chanceMul, float burnRoll, float chillRoll, float shockRoll, float poisonRoll)
        {
            Element e = Element.None;
            if (p.BurnChance > 0f && burnRoll < p.BurnChance * chanceMul) e |= Element.Burn;
            if (p.ChillChance > 0f && chillRoll < p.ChillChance * chanceMul) e |= Element.Chill;
            if (p.ShockChance > 0f && shockRoll < p.ShockChance * chanceMul) e |= Element.Shock;
            if (p.PoisonChance > 0f && poisonRoll < p.PoisonChance * chanceMul) e |= Element.Poison;
            return e;
        }

        /// <summary>
        /// The lightning's path: from <paramref name="from"/> to the nearest point within <paramref name="range"/>, then on
        /// from that one to the nearest point not yet visited, up to <paramref name="hops"/> times. Fills
        /// <paramref name="result"/> with indices into <paramref name="points"/>, in order.
        /// </summary>
        public static void ChainPath(Vector2 from, IReadOnlyList<Vector2> points, int hops, float range, List<int> result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            result.Clear();
            if (points == null || hops <= 0 || range <= 0f) return;
            Vector2 at = from;
            float rangeSq = range * range;
            for (int hop = 0; hop < hops; hop++)
            {
                int best = -1;
                float bestSq = rangeSq;
                for (int i = 0; i < points.Count; i++)
                {
                    if (result.Contains(i)) continue;
                    float d = (points[i] - at).sqrMagnitude;
                    if (d <= bestSq)
                    {
                        bestSq = d;
                        best = i;
                    }
                }
                if (best < 0) return;
                result.Add(best);
                at = points[best];
            }
        }

        /// <summary>The nearest <paramref name="count"/> points within <paramref name="radius"/> (spreading burns, poison).</summary>
        public static void Nearest(Vector2 from, IReadOnlyList<Vector2> points, int count, float radius, List<int> result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            result.Clear();
            if (points == null || count <= 0) return;
            float rSq = radius * radius;
            for (int n = 0; n < count; n++)
            {
                int best = -1;
                float bestSq = rSq;
                for (int i = 0; i < points.Count; i++)
                {
                    if (result.Contains(i)) continue;
                    float d = (points[i] - from).sqrMagnitude;
                    if (d <= bestSq)
                    {
                        bestSq = d;
                        best = i;
                    }
                }
                if (best < 0) return;
                result.Add(best);
            }
        }
    }

    /// <summary>What one <see cref="StatusState.Tick"/> step produced: damage to deal now and state changes.</summary>
    public struct StatusTick
    {
        public int Burn;
        public int Poison;
        public bool Thawed;
        public bool BurnEnded;
        public bool PoisonEnded;
        public int Total => Burn + Poison;
    }

    /// <summary>
    /// One number's elemental state and its clock (plain C#; ticked by <c>StatusEffects</c>). See <see cref="StatusRules"/>
    /// for the rules. Damage over time keeps its exact fractions and carries the remainder to the next tick, so a 1.5
    /// burn deals 1, 2, 1, 2...
    /// </summary>
    public sealed class StatusState
    {
        private const float Eps = 1e-4f;

        private float _burnTickIn, _burnCarry;
        private float _poisonTickIn, _poisonCarry;
        private float _freezeGrace;

        public float BurnLeft { get; private set; }
        /// <summary>Burn damage per tick (exact).</summary>
        public float BurnDamage { get; private set; }
        public int ChillStacks { get; private set; }
        public float ChillLeft { get; private set; }
        public float FrozenLeft { get; private set; }
        public float ShockedLeft { get; private set; }
        public float StunLeft { get; private set; }
        public int PoisonStacks { get; private set; }
        public float PoisonLeft { get; private set; }
        /// <summary>Poison damage per stack per tick (exact).</summary>
        public float PoisonDamage { get; private set; }

        /// <summary>Times this number froze (tests, feel).</summary>
        public int Freezes { get; private set; }

        public bool Burning => BurnLeft > 0f;
        public bool Chilled => ChillStacks > 0;
        public bool Frozen => FrozenLeft > 0f;
        public bool Shocked => ShockedLeft > 0f;
        public bool Stunned => StunLeft > 0f;
        public bool Poisoned => PoisonStacks > 0;
        public bool InFreezeGrace => _freezeGrace > 0f;
        public bool Any => Burning || Chilled || Frozen || Shocked || Stunned || Poisoned;

        /// <summary>
        /// A boss: crowd control is cut down (<see cref="StatusRules.ResilientFrozenSpeed"/> and the rest). Frozen and stunned
        /// still show and count (Freeze Pane, Absolute Zero), but it keeps moving and attacking, just slower.
        /// </summary>
        public bool Resilient { get; set; }

        /// <summary>Can move and use its power (not frozen, not stunned; a resilient boss always can).</summary>
        public bool CanAct => Resilient || (!Frozen && !Stunned);
        /// <summary>
        /// Movement and ability tempo: 1 normally, slower when chilled, 0 when frozen or stunned. Resilient: half the chill
        /// slow, frozen = <see cref="StatusRules.ResilientFrozenSpeed"/>, stunned x<see cref="StatusRules.ResilientStunSpeed"/>.
        /// </summary>
        public float SpeedMul
        {
            get
            {
                if (!Resilient) return CanAct ? 1f - StatusRules.SlowFor(ChillStacks) : 0f;
                float s = Frozen ? StatusRules.ResilientFrozenSpeed : 1f - StatusRules.SlowFor(ChillStacks) * StatusRules.ResilientChillScale;
                return Stunned ? s * StatusRules.ResilientStunSpeed : s;
            }
        }
        /// <summary>Damage taken multiplier (poison makes it more than 1).</summary>
        public float DamageTakenMul => 1f + StatusRules.VulnerabilityFor(PoisonStacks);

        /// <summary>Set alight (or refresh): the duration restarts, the stronger tick wins, the tick timer keeps going.</summary>
        public void Burn(float tickDamage, float durationMul = 1f)
        {
            float dmg = tickDamage > 0f ? tickDamage : StatusRules.BaseBurnDamage;
            if (!Burning)
            {
                BurnDamage = dmg;
                _burnTickIn = StatusRules.BurnTick;
                _burnCarry = 0f;
            }
            else BurnDamage = Mathf.Max(BurnDamage, dmg);
            BurnLeft = Mathf.Max(BurnLeft, StatusRules.BurnSeconds * Positive(durationMul));
        }

        /// <summary>Add chill stacks. Returns true if this chill froze it solid (stacks reset).</summary>
        public bool Chill(int stacks, float durationMul = 1f)
        {
            if (Frozen || stacks <= 0) return false;
            float dur = Positive(durationMul);
            ChillStacks = Mathf.Min(StatusRules.FreezeStacks, ChillStacks + stacks);
            ChillLeft = StatusRules.ChillSeconds * dur;
            if (ChillStacks < StatusRules.FreezeStacks || InFreezeGrace) return false;
            ChillStacks = 0;
            ChillLeft = 0f;
            FrozenLeft = StatusRules.FreezeSeconds * dur * (Resilient ? StatusRules.ResilientFreezeScale : 1f);
            Freezes++;
            return true;
        }

        /// <summary>Add poison stacks (capped); the duration restarts and the stronger per-stack damage wins.</summary>
        public void Poison(int stacks, float perStackDamage, float durationMul = 1f)
        {
            if (stacks <= 0) return;
            float dmg = perStackDamage > 0f ? perStackDamage : StatusRules.PoisonDamagePerStack;
            if (!Poisoned)
            {
                PoisonDamage = dmg;
                _poisonTickIn = StatusRules.PoisonTick;
                _poisonCarry = 0f;
            }
            else PoisonDamage = Mathf.Max(PoisonDamage, dmg);
            PoisonStacks = Mathf.Min(StatusRules.MaxPoisonStacks, PoisonStacks + stacks);
            PoisonLeft = StatusRules.PoisonSeconds * Positive(durationMul);
        }

        /// <summary>Lightning went through it: it crackles for a moment (and is stunned for <paramref name="stunSeconds"/>).</summary>
        /// <summary>Stunned for <paramref name="seconds"/> (no lightning look): can't move or act. A resilient boss staggers instead.</summary>
        public void Stun(float seconds)
        {
            if (Resilient) seconds *= StatusRules.ResilientStunScale;
            if (seconds > 0f) StunLeft = Mathf.Max(StunLeft, seconds);
        }

        public void Shock(float stunSeconds = 0f)
        {
            ShockedLeft = Mathf.Max(ShockedLeft, StatusRules.ShockedSeconds);
            if (Resilient) stunSeconds *= StatusRules.ResilientStunScale;
            if (stunSeconds > 0f) StunLeft = Mathf.Max(StunLeft, stunSeconds);
        }

        /// <summary>Advance the clock by <paramref name="dt"/> seconds: returns the damage over time that ticked.</summary>
        public StatusTick Tick(float dt)
        {
            var t = new StatusTick();
            if (dt <= 0f) return t;

            if (BurnLeft > 0f)
            {
                _burnTickIn -= Mathf.Min(dt, BurnLeft);
                BurnLeft -= dt;
                while (_burnTickIn <= Eps)
                {
                    _burnCarry += BurnDamage;
                    int d = Mathf.FloorToInt(_burnCarry + Eps);
                    _burnCarry -= d;
                    t.Burn += d;
                    _burnTickIn += StatusRules.BurnTick;
                }
                if (BurnLeft <= Eps)
                {
                    BurnLeft = 0f;
                    BurnDamage = 0f;
                    _burnCarry = 0f;
                    t.BurnEnded = true;
                }
            }

            if (PoisonStacks > 0)
            {
                _poisonTickIn -= Mathf.Min(dt, PoisonLeft);
                PoisonLeft -= dt;
                while (_poisonTickIn <= Eps)
                {
                    _poisonCarry += PoisonDamage * PoisonStacks;
                    int d = Mathf.FloorToInt(_poisonCarry + Eps);
                    _poisonCarry -= d;
                    t.Poison += d;
                    _poisonTickIn += StatusRules.PoisonTick;
                }
                if (PoisonLeft <= Eps)
                {
                    PoisonLeft = 0f;
                    PoisonStacks = 0;
                    PoisonDamage = 0f;
                    _poisonCarry = 0f;
                    t.PoisonEnded = true;
                }
            }

            if (FrozenLeft > 0f)
            {
                FrozenLeft -= dt;
                if (FrozenLeft <= 0f)
                {
                    FrozenLeft = 0f;
                    _freezeGrace = Resilient ? StatusRules.ResilientFreezeGrace : StatusRules.FreezeGrace;
                    t.Thawed = true;
                }
            }
            else if (_freezeGrace > 0f) _freezeGrace = Mathf.Max(0f, _freezeGrace - dt);

            if (ChillStacks > 0)
            {
                ChillLeft -= dt;
                if (ChillLeft <= 0f)
                {
                    ChillLeft = 0f;
                    ChillStacks = 0;
                }
            }

            if (ShockedLeft > 0f) ShockedLeft = Mathf.Max(0f, ShockedLeft - dt);
            if (StunLeft > 0f) StunLeft = Mathf.Max(0f, StunLeft - dt);
            return t;
        }

        /// <summary>Hand over poison (Going Viral): add these stacks at that strength.</summary>
        public void Infect(int stacks, float perStackDamage, float durationMul = 1f) => Poison(stacks, perStackDamage, durationMul);

        private static float Positive(float mul) => mul > 0f ? mul : 1f;
    }
}
