using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Where a hit's elements land: rolls each element of an <see cref="ElementPayload"/> (shots, fragments at half the
    /// chance, explosions, daggers, rams, the SHIFT shockwave, bombs), applies them to the number's
    /// <see cref="StatusEffects"/>, and runs shock's lightning: a chain from the hit to the nearest number, then on to the
    /// next (<see cref="StatusRules.ChainPath"/>), each hop dealing part of the hit, with a jagged bolt per hop. A kill
    /// still chains. Lightning doesn't roll elements itself (no runaway chains).
    /// </summary>
    public static class ElementHits
    {
        /// <summary>Hits that fired at least one element, and lightning hops, since the scene loaded (tests).</summary>
        public static int Applied { get; private set; }
        public static int ChainHops { get; private set; }
        public static Element LastFired { get; private set; }

        /// <summary>
        /// Roll <paramref name="p"/> against <paramref name="target"/> (chances x <paramref name="chanceMul"/>) and apply what
        /// fires. <paramref name="hit"/> is the damage the hit dealt (lightning hops deal a share of it). Only numbers
        /// carry statuses; anything else (a %'s ring o) ignores elements.
        /// </summary>
        public static Element Apply(Damageable target, in ElementPayload p, int hit, float chanceMul = 1f)
        {
            if (target == null || !p.Any || !target.TryGetComponent(out StatusEffects status)) return Element.None;
            Element fired = StatusRules.Roll(p, chanceMul, Random.value, Random.value, Random.value, Random.value);
            if (fired == Element.None) return fired;
            Applied++;
            LastFired = fired;
            status.Apply(fired, p);
            if ((fired & Element.Shock) != 0) Chain(status, p, hit);
            return fired;
        }

        /// <summary>Lightning from <paramref name="from"/> through up to <see cref="ElementPayload.ShockChains"/> numbers.</summary>
        public static int Chain(StatusEffects from, in ElementPayload p, int hit)
        {
            if (from == null) return 0;
            Vector2 at = from.transform.position;
            var points = new List<Vector2>(16);
            var targets = new List<EnemyController>(16);
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || !e.IsAlive || e.Status == from) continue;
                targets.Add(e);
                points.Add(e.Body.position);
            }
            var path = new List<int>(Mathf.Max(1, p.ShockChains));
            StatusRules.ChainPath(at, points, p.ShockChains, StatusRules.ShockRange, path);
            int damage = StatusRules.ShockDamage(hit, p.ShockDamage);
            Vector2 prev = at;
            FeelService.Burst(at, Palette.Shock, 3, 5f);
            foreach (int i in path)
            {
                EnemyController e = targets[i];
                Vector2 to = points[i];
                FeelService.Lightning(prev, to, Palette.Shock, Palette.ShockCore, 0.22f, 0.08f);
                FeelService.Burst(to, Palette.ShockCore, 3, 5f);
                ChainHops++;
                if (e != null && e.IsAlive)
                {
                    Vector2 dir = to - prev;
                    dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;
                    int before = e.Damageable.Health.Current;
                    Dealer was = Dealers.Push(Dealer.Shock);
                    bool landed = e.Damageable.ApplyDamage(damage, Team.Player, dir, DamageKind.Element);
                    Dealers.Pop(was);
                    if (landed)
                    {
                        int dealt = before - e.Damageable.Health.Current;
                        if (dealt > 0) FeelService.Pop(to + Vector2.up * 0.55f, dealt.ToString(), Palette.Shock, 0.7f);
                    }
                    if (e != null && e.Status != null) e.Status.Shock(p.ShockStun);
                }
                prev = to;
            }
            AudioService.Play(SfxId.Shock, path.Count > 0 ? 0.5f : 0.25f, 0.12f, 0.05f);
            return path.Count;
        }
    }
}
