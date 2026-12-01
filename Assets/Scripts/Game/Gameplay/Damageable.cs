using System;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    public readonly struct DamageInfo
    {
        public DamageInfo(int amount, int remaining, Vector2 direction, Team source, DamageKind kind = DamageKind.Other,
            DamageSource from = default, int hit = 0)
        {
            Amount = amount;
            Remaining = remaining;
            Direction = direction;
            Source = source;
            Kind = kind;
            From = from;
            Hit = hit > 0 ? hit : amount;
        }

        /// <summary>HP it took (clamped to what was left).</summary>
        public int Amount { get; }
        /// <summary>The hit's size before that clamp (the results screen's biggest hit).</summary>
        public int Hit { get; }
        /// <summary>What dealt it, when the attacker said (the results screen's "damage taken by source").</summary>
        public DamageSource From { get; }
        public int Remaining { get; }
        public Vector2 Direction { get; }
        public Team Source { get; }
        public DamageKind Kind { get; }
    }

    /// <summary>Anything that can be hit: wraps <see cref="Health"/> with a team and hurt-invulnerability.</summary>
    public sealed class Damageable : MonoBehaviour
    {
        [SerializeField] private Team team = Team.Enemy;
        [SerializeField, Min(0f)] private float invulnerableSeconds;

        private float _invulnerableUntil = float.MinValue;

        public Team Team => team;
        public Health Health { get; private set; }
        public bool IsDead => Health != null && Health.IsDead;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;

        public event Action<DamageInfo> Damaged;
        /// <summary>A hit was absorbed whole by <see cref="TryAbsorb"/> (a shield charge broke). Amount is 0.</summary>
        public event Action<DamageInfo> Blocked;
        public event Action<Damageable> Died;
        /// <summary>A hit missed completely (<see cref="TryDodge"/>). Amount is the hit that would have landed.</summary>
        public event Action<DamageInfo> Dodged;
        /// <summary>A hit was resisted down to nothing (<see cref="AdjustIncoming"/> returned 0).</summary>
        public event Action<DamageInfo> Resisted;
        /// <summary>Armour turned a small hit aside completely (<see cref="DefenseRules.ArmorHit"/>). Amount is the hit.</summary>
        public event Action<DamageInfo> Glanced;

        /// <summary>
        /// Dodge: asked first for each hit that could land; true = it misses completely (shots fly on through) and nothing
        /// lands for <see cref="DefenseRules.DodgeGrace"/> s, so a touch doesn't re-roll every physics step.
        /// </summary>
        public Func<DamageKind, bool> TryDodge { get; set; }

        /// <summary>
        /// Resistances and vulnerabilities: (amount, kind, attacker) → the amount that lands, before the multiplier and armor.
        /// 0 = resisted (counts as landed: shots stop, hurt-invulnerability starts, <see cref="Resisted"/> fires).
        /// </summary>
        public Func<int, DamageKind, Team, int> AdjustIncoming { get; set; }

        /// <summary>The kind of the last hit that landed (or was blocked/resisted).</summary>
        public DamageKind LastKind { get; private set; }

        /// <summary>The hit being applied right now is a crit (armour lets crits through; read it in <see cref="AdjustIncoming"/>).</summary>
        public bool IncomingCrit { get; private set; }

        /// <summary>
        /// Shields: asked once a hit would land; return true to absorb the whole hit. It still counts as landed (shots
        /// stop, hurt-invulnerability starts) but deals no damage and raises <see cref="Blocked"/> instead.
        /// </summary>
        public Func<bool> TryAbsorb { get; set; }

        /// <summary>
        /// Dead Key: asked when a hit would delete this; true = it leaves 1 HP instead (and <see cref="Saved"/> fires).
        /// </summary>
        public Func<bool> CheatDeath { get; set; }
        /// <summary>A lethal hit was cheated (<see cref="CheatDeath"/>): you're on 1 HP.</summary>
        public event Action<DamageInfo> Saved;

        /// <summary>True if the last landed hit was absorbed by a shield (on-hit effects like the $'s theft skip it).</summary>
        public bool LastHitBlocked { get; private set; }

        /// <summary>No hits land for <paramref name="seconds"/> (or longer, if already invulnerable).</summary>
        public void GrantInvulnerability(float seconds) =>
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + Mathf.Max(0f, seconds));

        /// <summary>Hits land again right away (debug: finishing a boss mid-roar).</summary>
        public void EndInvulnerability() => _invulnerableUntil = float.MinValue;

        public void Init(int maxHealth, Team owner, float invulnerability)
        {
            team = owner;
            invulnerableSeconds = invulnerability;
            Health = new Health(maxHealth);
            _invulnerableUntil = float.MinValue;
        }

        /// <summary>Debug god mode: nothing lands.</summary>
        public bool GodMode { get; set; }

        /// <summary>
        /// Milestone 15: shots that can't land bounce off instead of flying through (Σ's shell): true while this can't be hit
        /// and wants its invulnerability seen. <see cref="Deflected"/> fires for each one.
        /// </summary>
        public bool DeflectsShots => DeflectWhenInvulnerable && Health != null && !Health.IsDead && IsInvulnerable;
        public bool DeflectWhenInvulnerable { get; set; }
        /// <summary>A shot bounced off (where it struck).</summary>
        public event Action<Vector2> Deflected;
        public void NoteDeflect(Vector2 at) => Deflected?.Invoke(at);

        /// <summary>A would-be lethal hit's real damage (see <see cref="DefenseRules.MercyHit"/>); null = hits are what they are.</summary>
        public Func<int, int> SoftenLethal { get; set; }

        /// <summary>Extra immunity rule (e.g. the O while charging or launching).</summary>
        public Func<bool> ImmunityCheck { get; set; }

        /// <summary>Incoming damage is multiplied by this and rounded down (0.5 = CAPS LOCK O's armour).</summary>
        public Func<float> DamageMultiplier { get; set; }

        /// <summary>
        /// Armour points: each takes 1 off a hit after the multiplier; a hit it can't blunt further may glance off
        /// (<see cref="DefenseRules.ArmorHit"/>: counts as landed, nothing taken, <see cref="Glanced"/>).
        /// </summary>
        public Func<int> Armor { get; set; }

        public bool CanBeHitBy(Team attacker) => Health != null && attacker != team && !Health.IsDead && !IsInvulnerable && !GodMode
                                                  && !(ImmunityCheck?.Invoke() ?? false);

        /// <summary>
        /// Returns true if the hit landed (so projectiles know to stop), including a hit a shield absorbed or a resistance
        /// ate. A dodged hit returns false (it missed). <paramref name="kind"/> picks the resistance; <paramref name="crit"/>
        /// marks a critical hit (an armoured number takes those in full).
        /// </summary>
        /// <param name="from">What dealt it (the number, Σ, an affix blast): the results screen's damage-taken list.</param>
        public bool ApplyDamage(int amount, Team attacker, Vector2 direction, DamageKind kind = DamageKind.Other, bool crit = false,
            DamageSource from = default)
        {
            if (!CanBeHitBy(attacker) || amount <= 0) return false;
            IncomingCrit = crit;
            if (TryDodge != null && TryDodge(kind))
            {
                GrantInvulnerability(DefenseRules.DodgeGrace);
                Dodged?.Invoke(new DamageInfo(amount, Health.Current, direction, attacker, kind, from));
                return false;
            }
            LastKind = kind;
            if (AdjustIncoming != null)
            {
                amount = AdjustIncoming(amount, kind, attacker);
                if (amount <= 0)
                {
                    LastHitBlocked = true; // nothing landed: on-hit effects (theft) skip it too
                    if (invulnerableSeconds > 0f) _invulnerableUntil = Time.time + invulnerableSeconds;
                    Resisted?.Invoke(new DamageInfo(0, Health.Current, direction, attacker, kind, from));
                    return true;
                }
            }
            if (DamageMultiplier != null) amount = Mathf.FloorToInt(amount * DamageMultiplier());
            if (amount <= 0) return false;
            int armor = Armor?.Invoke() ?? 0;
            if (armor > 0)
            {
                int hit = amount;
                amount = DefenseRules.PlayerArmorHit(amount, armor, UnityEngine.Random.value);
                if (amount <= 0)
                {
                    LastHitBlocked = true;
                    if (invulnerableSeconds > 0f) _invulnerableUntil = Time.time + invulnerableSeconds;
                    Glanced?.Invoke(new DamageInfo(hit, Health.Current, direction, attacker, kind, from));
                    return true;
                }
            }
            LastHitBlocked = false;
            if (TryAbsorb != null && TryAbsorb())
            {
                LastHitBlocked = true;
                if (invulnerableSeconds > 0f) _invulnerableUntil = Time.time + invulnerableSeconds;
                Blocked?.Invoke(new DamageInfo(0, Health.Current, direction, attacker, kind, from));
                return true;
            }
            // A hit that would delete you from good health leaves a sliver instead (DefenseRules.MercyHit; the player only).
            bool mercy = false;
            bool saved = false;
            if (amount >= Health.Current && CheatDeath != null && CheatDeath())
            {
                saved = true;
                amount = Health.Current - 1;
                if (amount <= 0)
                {
                    LastHitBlocked = true;
                    if (invulnerableSeconds > 0f) _invulnerableUntil = Time.time + invulnerableSeconds;
                    Saved?.Invoke(new DamageInfo(0, Health.Current, direction, attacker, kind, from));
                    return true;
                }
            }
            if (!saved && amount >= Health.Current && SoftenLethal != null)
            {
                int softer = SoftenLethal(amount);
                mercy = softer < amount;
                amount = softer;
            }
            int applied = Health.TakeDamage(amount);
            if (applied <= 0) return false;

            if (invulnerableSeconds > 0f) _invulnerableUntil = Time.time + invulnerableSeconds;
            if (mercy) GrantInvulnerability(DefenseRules.MercySeconds);
            Damaged?.Invoke(new DamageInfo(applied, Health.Current, direction, attacker, kind, from, amount));
            if (saved) Saved?.Invoke(new DamageInfo(applied, Health.Current, direction, attacker, kind, from, amount));
            if (Health.IsDead) Died?.Invoke(this);
            return true;
        }
    }
}
