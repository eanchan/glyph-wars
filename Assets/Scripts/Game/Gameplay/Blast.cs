using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Instant area damage and the hit effects the bullet behaviours share: explosions (a ring, a hot core, a thump),
    /// crit pops (a big number, a flash ring, a sharp tink). Damage is dealt at once (unlike the SHIFT ripple's expanding
    /// ring) and never erases shots.
    /// </summary>
    public static class Blast
    {
        /// <summary>Shove speed an explosion gives what it hits (outward).</summary>
        public const float ExplosionPush = 6f;

        private static readonly Collider2D[] Hits = new Collider2D[96];
        private static readonly HashSet<Damageable> Seen = new HashSet<Damageable>();
        private static int _depth;
        private static ContactFilter2D _filter = new ContactFilter2D { useTriggers = true };

        /// <summary>Explosions set off since the scene loaded (tests).</summary>
        public static int Count { get; private set; }
        public static Vector2 LastPosition { get; private set; }
        public static float LastRadius { get; private set; }

        /// <summary>
        /// Deals <paramref name="damage"/> to every opposing <see cref="Damageable"/> within <paramref name="radius"/> except
        /// <paramref name="exclude"/> (the one the shot already hit), shoves numbers outward, and plays the explosion.
        /// <paramref name="elements"/> are rolled on each number it catches at <paramref name="elementChance"/> x their
        /// chance (the shot's elements ride the blast); <paramref name="tint"/> recolours it (a frozen number's shatter).
        /// Returns how many it hit.
        /// </summary>
        public static int Explode(Vector2 at, float radius, int damage, Team team, Damageable exclude = null, bool crit = false,
            ElementPayload elements = default, float elementChance = 1f, Color? tint = null, Dealer dealer = Dealer.Explosion)
        {
            Count++;
            Dealer was = Dealers.Push(dealer);
            LastPosition = at;
            LastRadius = radius;
            int landed = 0;
            if (radius > 0f && damage > 0)
            {
                // A kill can set off another blast (later: volatile numbers, combos): nested calls get their own buffers.
                bool nested = _depth++ > 0;
                Collider2D[] hits = nested ? new Collider2D[Hits.Length] : Hits;
                HashSet<Damageable> seen = nested ? new HashSet<Damageable>() : Seen;
                int n = Physics2D.OverlapCircle(at, radius, _filter, hits);
                seen.Clear();
                // Firestorm / Plague: your blasts set alight / poison everything they catch, before the damage lands (so a
                // number the blast deletes still erupts or bursts).
                PlayerStats combos = team == Team.Player ? ComboEffects.ActiveStats : null;
                bool ignite = combos != null && combos.Has(Combo.Firestorm);
                bool infect = combos != null && combos.Has(Combo.Plague);
                ElementPayload comboPayload = default;
                if (ignite || infect)
                {
                    comboPayload = ElementPayload.From(combos);
                    comboPayload.ChillChance = comboPayload.ShockChance = 0f;
                    comboPayload.BurnChance = ignite ? 1f : 0f;
                    comboPayload.PoisonChance = infect ? 1f : 0f;
                }
                try
                {
                    for (int i = 0; i < n; i++)
                    {
                        Collider2D c = hits[i];
                        if (c == null) continue;
                        var target = c.GetComponentInParent<Damageable>();
                        if (target == null || target == exclude || target.Team == team || !seen.Add(target)) continue;
                        Vector2 dir = (Vector2)target.transform.position - at;
                        dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;
                        if ((ignite || infect) && target.TryGetComponent(out StatusEffects st))
                            st.Apply((ignite ? Element.Burn : Element.None) | (infect ? Element.Poison : Element.None), comboPayload);
                        if (!target.ApplyDamage(damage, team, dir, DamageKind.Blast)) continue;
                        landed++;
                        if (target.TryGetComponent(out EnemyController enemy)) enemy.Shove(dir * ExplosionPush);
                        if (elements.Any && team == Team.Player && !target.LastHitBlocked)
                            ElementHits.Apply(target, elements, damage, elementChance);
                    }
                }
                finally
                {
                    _depth--;
                }
            }
            if (tint == null && ComboEffects.Has(Combo.Firestorm) && team == Team.Player) tint = Color.Lerp(Palette.Explosion, Palette.Burn, 0.7f);
            else if (tint == null && ComboEffects.Has(Combo.Plague) && team == Team.Player) tint = Color.Lerp(Palette.Explosion, Palette.Poison, 0.6f);
            ExplosionFx(at, radius, crit, tint);
            Dealers.Pop(was);
            return landed;
        }

        public static void ExplosionFx(Vector2 at, float radius, bool crit = false, Color? tint = null)
        {
            Color c = tint ?? (crit ? Color.Lerp(Palette.Explosion, Palette.Crit, 0.6f) : Palette.Explosion);
            // A quick hot core under the ring: bright enough to bloom, small enough not to hide the numbers.
            FeelService.Glow(at, radius * 1.4f, new Color(c.r, c.g, c.b, 0.5f), 0.16f);
            FeelService.Ring(at, radius, c, 0.24f, 0.3f);
            FeelService.Burst(at, c, crit ? 8 : 5, 6f);
            AudioService.Play(SfxId.Explode, crit ? 0.75f : 0.55f, 0.12f, 0.05f);
        }

        /// <summary>A crit landed: a big hot number, a flash ring, a tink, a nudge of shake.</summary>
        public static void CritFx(Vector2 at, int damage)
        {
            FeelService.Pop(at + Vector2.up * 0.45f, damage + "!", Palette.Crit, Mathf.Clamp(0.9f + 0.08f * damage, 1f, 2f));
            FeelService.Ring(at, 0.75f, Palette.Crit, 0.16f, 0.2f, 9);
            FeelService.Burst(at, Palette.Crit, 5, 7f);
            FeelService.Shake(0.12f);
            AudioService.Play(SfxId.Crit, 0.7f, 0.06f, 0.035f);
        }

        /// <summary>
        /// The player hits something with an exact amount (a dagger, a ram): rolls the crit, lands it, plays the crit
        /// effects and rolls the run's elements. Returns true if it landed.
        /// </summary>
        public static bool PlayerHit(Damageable target, int damage, PlayerStats stats, Vector2 dir, out bool crit, out int dealt)
        {
            dealt = ShotRules.RollHit(damage, stats != null ? stats.CritChance : 0f, stats != null ? stats.CritMul : 1f,
                Random.value, out crit);
            if (target == null || !target.ApplyDamage(dealt, Team.Player, dir, DamageKind.Other, crit)) return false;
            if (target.LastHitBlocked) return true;
            if (crit) CritFx(target.transform.position, dealt);
            if (stats != null) ElementHits.Apply(target, ElementPayload.From(stats), dealt);
            return true;
        }
    }
}
