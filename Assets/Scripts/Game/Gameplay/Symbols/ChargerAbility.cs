using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// ")" — the 0's symbol. 2026-12-01 (playtest: "instead of it pointing at you and leaping forward, it should be kind of a
    /// barrier. It should go towards the other [brackets] until it's being charged, and then it should face you and shoot
    /// these lasery pulses, which look like a bracket expanding ... it does block your shots ... the close brackets need to
    /// be powered"): the barrier. Alone it does nothing but look for another bracket, a ( or a ), to stand near. Linked by a
    /// beam to any bracket (<see cref="BracketNet"/>) it is powered: it holds its ground a way off, turns its curve to you
    /// and throws pulses, each a ) that grows as it flies a short way (<see cref="BracketRules.PulseRange"/>), hurts if it
    /// reaches you and erases your shots on the way. Delete its partners and it goes quiet again.
    /// (It was the charger: wind up, rush through you; the class keeps its name, <see cref="SymbolKind.Charger"/> too.)
    /// </summary>
    public sealed class ChargerAbility : BracketAbility
    {
        private sealed class Pulse
        {
            public SpriteRenderer Sprite;
            public Vector2 At, Dir;
            public float Travelled, Range;
            public bool Hit;
        }

        public int PulseDamage = PlayerHp.BracketPulse;
        /// <summary>It must be this far inside the camera's view to throw a pulse: you see it coming.</summary>
        public float OnScreenMargin = 0.5f;

        private readonly List<Pulse> _pulses = new List<Pulse>();
        private float _next, _tell = -1f, _range = BracketRules.PulseRange, _speed = BracketRules.PulseSpeed;
        private int _links, _volley, _toFire;
        private float _nextInVolley;
        private ScalePunch _punch;

        public override bool IsOpen => false;
        protected override float ChaseSpeed => 3f;

        /// <summary>Linked to at least one other bracket this frame: it can throw pulses.</summary>
        public bool Powered => _links > 0;
        public int LinkCount => _links;
        /// <summary>The way its curve faces (at you once powered).</summary>
        public Vector2 Heading { get; private set; } = Vector2.right;
        /// <summary>Winding a pulse up (it swells and flashes for <see cref="BracketRules.PulseTell"/>).</summary>
        public bool Telling => _tell >= 0f;
        public int Pulses { get; private set; }
        public int PulseHits { get; private set; }
        public int PulsesFlying => _pulses.Count;
        public float PulseRange => _range;
        public float PulseSpeed => _speed;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            enemy.Glyph.sprite = enemy.Glyphs.GetSymbol(0);
            // Later waves: its pulses reach further and fly faster, and from wave 9 it throws two at a time.
            if (LateLevel >= 1)
            {
                _range *= SymbolRules.ChargerLateDistance;
                _speed *= SymbolRules.ChargerLateSpeed;
            }
            _volley = SymbolRules.ChargerCharges(LateLevel);
            _punch = Visual.GetComponent<ScalePunch>();
            _next = Now + BracketRules.PulseFirstDelay;
        }

        /// <summary>Tests / screenshots: its next pulse is due now (it still has to be powered).</summary>
        public void PulseNow() => _next = Now;

        /// <summary>The bracket it wants to stand by: the nearest other one of either kind (null: it's the only bracket).</summary>
        public BracketAbility Partner()
        {
            BracketAbility best = null;
            float bestSq = float.MaxValue;
            foreach (BracketAbility other in AllBrackets)
            {
                if (other == this || other == null || !other.Ready || !other.isActiveAndEnabled) continue;
                float d = (other.Position - Position).sqrMagnitude;
                if (d < bestSq)
                {
                    bestSq = d;
                    best = other;
                }
            }
            return best;
        }

        public override Vector2 ModifyVelocity(Vector2 desired)
        {
            if (Telling) return Vector2.zero;
            float speed = ChaseSpeed * GlobalSpeedScale;
            BracketAbility partner = Partner();
            if (!Powered)
            {
                // Not powered: to the nearest bracket. With none left it drifts at you, harmless but for its touch.
                if (partner == null) return desired * 0.6f;
                Vector2 to = partner.Position - Position;
                return to.sqrMagnitude > 1e-4f ? to.normalized * speed : Vector2.zero;
            }
            // Powered: a barrier a way off you, never straying from the bracket that powers it.
            Vector2 v = Vector2.zero;
            Vector2 you = ToPlayer;
            float d = you.magnitude;
            if (d > BracketRules.PulseStand + 1f) v = you / Mathf.Max(d, 0.01f) * speed;
            else if (d < BracketRules.PulseStand - 2f && d > 0.01f) v = -you / d * speed * 0.5f;
            if (partner != null)
            {
                Vector2 tp = partner.Position - Position;
                if (tp.magnitude > BracketRules.ChargerLinkRange * 0.75f) v = tp.normalized * speed;
            }
            return v;
        }

        protected override void Act()
        {
            _links = Links.Count;
            Vector2 to = ToPlayer;
            if (Powered) TurnTo(to, 420f);
            else
            {
                BracketAbility partner = Partner();
                TurnTo(partner != null ? partner.Position - Position : to, 200f);
            }
            // Its curve leads: ")" bulges to +x, so the glyph turns to the heading.
            Visual.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(Heading.y, Heading.x) * Mathf.Rad2Deg);

            if (!Powered || !PlayerAlive)
            {
                _tell = -1f;
                _toFire = 0;
                ResetTint();
                Visual.localScale = Vector3.one;
                if (Now >= _next) _next = Now + 0.6f; // just powered: a beat before its first pulse
            }
            else if (_toFire > 0)
            {
                if (Now >= _nextInVolley) Fire();
            }
            else if (Telling)
            {
                _tell += Dt;
                float k = Mathf.Clamp01(_tell / BracketRules.PulseTell);
                Visual.localScale = Vector3.one * (1f + 0.25f * Ease.OutCubic(k));
                Tint(Mathf.PingPong(_tell * (8f + 14f * k), 1f) > 0.5f ? Palette.Beam : Enemy.BaseColor);
                if (_tell >= BracketRules.PulseTell)
                {
                    _tell = -1f;
                    _toFire = _volley;
                    Fire();
                }
            }
            else
            {
                Visual.localScale = Vector3.one;
                if (Now >= _next && to.magnitude <= _range * 1.25f && InView(Position, OnScreenMargin)) _tell = 0f;
            }
            MovePulses();
        }

        /// <summary>Turn the heading toward <paramref name="way"/> by angle (a blend of two opposite ways would never turn).</summary>
        private void TurnTo(Vector2 way, float degreesPerSecond)
        {
            if (way.sqrMagnitude < 1e-4f) return;
            float now = Mathf.Atan2(Heading.y, Heading.x) * Mathf.Rad2Deg, want = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
            float a = Mathf.MoveTowardsAngle(now, want, degreesPerSecond * Time.deltaTime) * Mathf.Deg2Rad;
            Heading = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        private void Fire()
        {
            _toFire--;
            _nextInVolley = Now + BracketRules.PulseVolleyGap;
            if (_toFire <= 0)
            {
                // More partners, more often.
                _next = Now + BracketRules.PulseEveryFor(_links) / Mathf.Max(0.1f, FireEase);
                ResetTint();
            }
            var go = new GameObject("BracketPulse");
            go.transform.SetParent(transform.parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Enemy.Glyph.sprite;
            sr.sortingOrder = 5;
            sr.color = Palette.Beam;
            var p = new Pulse { Sprite = sr, At = Position + Heading * 0.4f, Dir = Heading, Range = _range };
            go.transform.position = p.At;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.Dir.y, p.Dir.x) * Mathf.Rad2Deg);
            _pulses.Add(p);
            Pulses++;
            if (_punch != null) _punch.Punch(0.3f);
            FeelService.Burst(p.At, Palette.Beam, 6, 5f);
            AudioService.Play(SfxId.Zap, 0.4f, 0.1f, 0.08f);
        }

        private void MovePulses()
        {
            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                Pulse p = _pulses[i];
                float step = _speed * Enemy.Tempo * Time.deltaTime;
                p.At += p.Dir * step;
                p.Travelled += step;
                float k = Mathf.Clamp01(p.Travelled / p.Range);
                float size = BracketRules.PulseSize(k);
                if (p.Sprite != null)
                {
                    p.Sprite.transform.position = p.At;
                    p.Sprite.transform.localScale = Vector3.one * size;
                    Color c = Palette.Beam;
                    c.a = k < 0.75f ? 1f : Mathf.Clamp01((1f - k) / 0.25f);
                    p.Sprite.color = c;
                }
                // The pulse is a bar across its way: it erases your shots, and hurts once if it reaches you.
                Vector2 across = Vector2.Perpendicular(p.Dir);
                float half = BracketRules.PulseHalf * size;
                Vector2 a = p.At - across * half, b = p.At + across * half;
                EatShots(a - across * EatEndTrim, b + across * EatEndTrim);
                if (!p.Hit && PlayerAlive &&
                    Geometry2D.DistanceToSegment(Player.transform.position, a, b) <= BracketRules.PulseThickness + Player.CurrentForm.colliderRadius)
                {
                    p.Hit = true;
                    if (HitPlayer(Scaled(PulseDamage), p.Dir, DamageKind.Beam))
                    {
                        PulseHits++;
                        Player.Knockback(p.Dir * 5f);
                    }
                }
                if (k < 1f) continue;
                if (p.Sprite != null) Destroy(p.Sprite.gameObject);
                _pulses.RemoveAt(i);
            }
        }

        public override void OnKilled()
        {
            ClearPulses();
            base.OnKilled();
        }

        protected override void OnDisable()
        {
            ClearPulses();
            base.OnDisable();
        }

        private void ClearPulses()
        {
            foreach (Pulse p in _pulses)
                if (p.Sprite != null) Destroy(p.Sprite.gameObject);
            _pulses.Clear();
        }

        /// <summary>Every pulse in the air: where it is, which way it flies, half its width (the bot steps out of the way).</summary>
        public IEnumerable<(Vector2 at, Vector2 dir, float half, float left)> FlyingPulses
        {
            get
            {
                foreach (Pulse p in _pulses)
                    yield return (p.At, p.Dir, BracketRules.PulseHalf * BracketRules.PulseSize(Mathf.Clamp01(p.Travelled / p.Range)), p.Range - p.Travelled);
            }
        }
    }
}
