using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// A number's elements: burning, chilled / frozen, shocked (stunned) and poisoned. The rules and clock are
    /// <see cref="StatusState"/> (Core); this component ticks it, deals the damage over time (popping each tick in the
    /// element's colour), slows the number through <see cref="EnemyController.Tempo"/>, and makes every state visible:
    /// a tint on the glyph, an outline copy of the glyph behind it (flickering flame, ice rim, green ooze, electric
    /// crackle), a soft aura, an ice ring when frozen, and particles (rising flames, green drips, snow, sparks, little
    /// bolts). It also runs the elemental death effects: Firewall's spreading flames, Freeze Pane's shatter, Going Viral.
    /// Applied through <see cref="ElementHits"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StatusEffects : MonoBehaviour
    {
        /// <summary>Freeze Pane: a frozen number shatters over this radius.</summary>
        public const float ShatterRadius = 2.6f;
        /// <summary>Going Viral: poison jumps this far.</summary>
        public const float ViralRange = 5f;
        /// <summary>Firewall: a dying flame catches this many numbers at most.</summary>
        public const int BurnSpreadTargets = 3;

        private EnemyController _enemy;
        private Damageable _damageable;
        private SpriteRenderer _outline, _aura, _ice;
        private Color _lastWritten, _source;
        private bool _tinting;
        private float _nextFlame, _nextDrip, _nextFlake, _nextCrackle, _nextSparkle;

        public StatusState State { get; } = new StatusState();
        public bool Burning => State.Burning;
        public bool Chilled => State.Chilled;
        public bool Frozen => State.Frozen;
        public bool Shocked => State.Shocked;
        public bool Stunned => State.Stunned;
        public bool Poisoned => State.Poisoned;
        public int ChillStacks => State.ChillStacks;
        public int PoisonStacks => State.PoisonStacks;
        /// <summary>Movement and ability tempo (1 normal, slower when chilled, 0 frozen or stunned).</summary>
        public float SpeedMul => State.SpeedMul;
        public bool CanAct => State.CanAct;
        public float DamageTakenMul => State.DamageTakenMul;
        /// <summary>Damage this number took from burn and poison ticks (tests).</summary>
        public int TickDamageTaken { get; private set; }
        /// <summary>The visual layers are showing (tests: something is visible).</summary>
        public bool OutlineVisible => _outline != null && _outline.enabled;
        public bool IceVisible => _ice != null && _ice.enabled;

        /// <summary>Freezes, shatters, spreads since the scene loaded (tests, tuning).</summary>
        public static int FreezesTotal { get; private set; }
        public static int Shatters { get; private set; }
        public static int BurnSpreads { get; private set; }
        public static int PoisonSpreads { get; private set; }

        private void Awake()
        {
            _enemy = GetComponent<EnemyController>();
            _damageable = GetComponent<Damageable>();
            if (_damageable != null) _damageable.Died += OnDied;
        }

        private void OnDestroy()
        {
            if (_damageable != null) _damageable.Died -= OnDied;
        }

        private bool Alive => _damageable != null && _damageable.Health != null && !_damageable.IsDead;

        /// <summary>Apply what a hit fired (<see cref="ElementHits.Apply"/> rolls it). Nothing happens to a deleted number.</summary>
        public void Apply(Element fired, in ElementPayload p)
        {
            if (!Alive || fired == Element.None) return;
            Vector2 at = transform.position;
            if ((fired & Element.Burn) != 0)
            {
                bool fresh = !State.Burning;
                State.Burn(p.BurnDamage, p.DurationMul);
                if (fresh)
                {
                    FeelService.Burst(at, Palette.Burn, 6, 4f);
                    FeelService.Glow(at, 1.6f, new Color(Palette.Burn.r, Palette.Burn.g, Palette.Burn.b, 0.5f), 0.18f);
                    AudioService.Play(SfxId.Ignite, 0.4f, 0.12f, 0.06f);
                }
            }
            if ((fired & Element.Chill) != 0)
            {
                if (State.Chill(p.ChillStacks, p.DurationMul)) OnFroze(at);
                else FeelService.Burst(at, Palette.Chill, 2, 2.5f);
            }
            if ((fired & Element.Poison) != 0)
            {
                bool fresh = !State.Poisoned;
                State.Poison(p.PoisonStacks, p.PoisonDamage, p.DurationMul);
                FeelService.Stream(at + Vector2.down * 0.3f, Vector2.down * 1.5f, Palette.Poison, 2, 0.2f);
                if (fresh) AudioService.Play(SfxId.Poison, 0.35f, 0.12f, 0.06f);
            }
            if ((fired & Element.Shock) != 0) State.Shock(p.ShockStun);
            if (!State.CanAct && _enemy != null) _enemy.SyncAbility(); // a freeze or stun stops its power this frame
        }

        /// <summary>Lightning went through this number (a chain hop): it crackles, and Power Surge stuns it.</summary>
        /// <summary>A plain stun (Redacted): it can't move or act for a while.</summary>
        public void Stun(float seconds)
        {
            State.Stun(seconds);
            if (!State.CanAct && _enemy != null) _enemy.SyncAbility();
        }

        public void Shock(float stunSeconds)
        {
            State.Shock(stunSeconds);
            if (!State.CanAct && _enemy != null) _enemy.SyncAbility();
        }

        private void Update()
        {
            if (!Alive) return;
            StatusTick t = State.Tick(Time.deltaTime);
            if (t.Burn > 0) Hurt(t.Burn, Palette.Burn, Dealer.Burn);
            if (t.Poison > 0) Hurt(t.Poison, Palette.Poison, Dealer.Poison);
            if (t.Thawed && Alive)
            {
                FeelService.Burst(transform.position, Palette.Frozen, 8, 5f);
                AudioService.Play(SfxId.Freeze, 0.2f, 0.2f, 0.08f);
            }
            if (Alive) Particles();
        }

        private void Hurt(int amount, Color color, Dealer dealer)
        {
            if (!Alive) return;
            Vector2 at = transform.position;
            int before = _damageable.Health.Current;
            Dealer was = Dealers.Push(dealer);
            bool landed = _damageable.ApplyDamage(amount, Team.Player, Vector2.zero, DamageKind.Element);
            Dealers.Pop(was);
            if (!landed) return;
            int dealt = before - _damageable.Health.Current;
            if (dealt <= 0) return;
            TickDamageTaken += dealt;
            FeelService.Pop(at + Vector2.up * 0.55f, dealt.ToString(), color, 0.6f);
        }

        private void OnFroze(Vector2 at)
        {
            FreezesTotal++;
            FeelService.Burst(at, Palette.Frozen, 10, 6f);
            FeelService.Ring(at, 0.95f, Palette.Chill, 0.25f, 0.4f);
            FeelService.Glow(at, 2f, new Color(Palette.Chill.r, Palette.Chill.g, Palette.Chill.b, 0.5f), 0.25f);
            AudioService.Play(SfxId.Freeze, 0.55f, 0.08f, 0.05f);
            if (_enemy != null && _enemy.Body != null) _enemy.Body.linearVelocity = Vector2.zero;
        }

        // ---------- Death effects ----------

        private void OnDied(Damageable _)
        {
            PlayerStats s = _enemy != null && _enemy.Player != null ? _enemy.Player.Stats : null;
            if (s == null) return;
            Vector2 at = transform.position;
            if (State.Frozen && s.ShatterDamage > 0) Shatter(at, s);
            if (State.Burning && s.BurnSpread > 0f) SpreadBurn(at, s);
            if (State.Poisoned && s.PoisonSpread) SpreadPoison(at);
            // Combos
            if (State.Burning && s.Has(Combo.Firestorm)) ComboEffects.Erupt(at, s);
            if (State.Poisoned && s.Has(Combo.Plague))
                ToxicCloud.Spawn(at, s, Mathf.Max(ToxicCloud.MinStacksPerTick, State.PoisonStacks / 2), _enemy != null ? _enemy.RingSprite : null);
            if (State.Frozen && s.Has(Combo.AbsoluteZero))
            {
                FeelService.Pop(at + Vector2.up * 0.6f, "SHATTER", Palette.Frozen, 0.8f);
                FeelService.Burst(at, Palette.Frozen, 18, 11f);
                AudioService.Play(SfxId.Shatter, 0.6f, 0.1f, 0.05f);
            }
        }

        /// <summary>Freeze Pane: the ice breaks outward, hurting and chilling the numbers around it.</summary>
        private void Shatter(Vector2 at, PlayerStats s)
        {
            Shatters++;
            int damage = Mathf.Max(1, Mathf.RoundToInt(DamageMath.Scale(s.ShatterDamage, s)));
            Blast.Explode(at, ShatterRadius, damage, Team.Player, _damageable, false, ElementPayload.ChillOnly(2), 1f, Palette.Frozen);
            FeelService.Burst(at, Palette.Frozen, 16, 10f);
            FeelService.Burst(at, Palette.Chill, 8, 7f);
            AudioService.Play(SfxId.Shatter, 0.7f, 0.1f, 0.05f);
        }

        /// <summary>Firewall: the flames leap to the nearest numbers.</summary>
        private void SpreadBurn(Vector2 at, PlayerStats s)
        {
            var points = new List<Vector2>();
            var targets = new List<EnemyController>();
            Collect(points, targets);
            var pick = new List<int>(BurnSpreadTargets);
            StatusRules.Nearest(at, points, BurnSpreadTargets, s.BurnSpread, pick);
            if (pick.Count == 0) return;
            ElementPayload p = ElementPayload.From(s);
            p.BurnChance = 1f;
            foreach (int i in pick)
            {
                EnemyController e = targets[i];
                if (e == null || e.Status == null) continue;
                e.Status.Apply(Element.Burn, p);
                Vector2 to = points[i] - at;
                FeelService.Stream(at, to * 3.2f, Palette.Burn, 5, 0.15f);
                FeelService.Stream(at, to * 2.6f, Palette.BurnHot, 3, 0.1f);
                BurnSpreads++;
            }
            AudioService.Play(SfxId.Ignite, 0.55f, 0.1f, 0.05f);
        }

        /// <summary>Going Viral: the poison jumps to the nearest number, stacks and all.</summary>
        private void SpreadPoison(Vector2 at)
        {
            var points = new List<Vector2>();
            var targets = new List<EnemyController>();
            Collect(points, targets);
            var pick = new List<int>(1);
            StatusRules.Nearest(at, points, 1, ViralRange, pick);
            if (pick.Count == 0) return;
            EnemyController e = targets[pick[0]];
            if (e == null || e.Status == null) return;
            e.Status.State.Infect(State.PoisonStacks, State.PoisonDamage);
            Vector2 to = points[pick[0]] - at;
            FeelService.Stream(at, to * 3f, Palette.Poison, 7, 0.2f);
            AudioService.Play(SfxId.Poison, 0.5f, 0.1f, 0.05f);
            PoisonSpreads++;
        }

        private void Collect(List<Vector2> points, List<EnemyController> targets)
        {
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || !e.IsAlive || e.Status == this) continue;
                targets.Add(e);
                points.Add(e.Body.position);
            }
        }

        // ---------- Visuals ----------

        private void Particles()
        {
            float now = Time.time;
            Vector2 at = transform.position;
            float size = Mathf.Max(0.4f, transform.lossyScale.x);
            if (State.Burning && now >= _nextFlame)
            {
                // Licks of flame rising off it: big hot ones at the base, small yellow sparks above.
                _nextFlame = now + 0.045f;
                Vector2 p = at + new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.15f)) * size;
                Color c = Color.Lerp(Palette.Burn, Palette.BurnHot, Random.value * 0.6f);
                FeelService.Stream(p, new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(2.2f, 3.4f)), c, 1, 0.04f, 1.6f * size);
                if (Random.value < 0.5f)
                    FeelService.Stream(p + Vector2.up * 0.3f * size, new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(3.5f, 5f)),
                        Palette.BurnHot, 1, 0.05f, 0.8f * size);
            }
            if (State.Poisoned && now >= _nextDrip)
            {
                _nextDrip = now + Mathf.Lerp(0.32f, 0.1f, State.PoisonStacks / (float)StatusRules.MaxPoisonStacks);
                Vector2 p = at + new Vector2(Random.Range(-0.22f, 0.22f) * size, -0.32f * size);
                FeelService.Stream(p, new Vector2(0f, -Random.Range(1.4f, 2.2f)), Palette.Poison, 1, 0.03f, 1.3f * size);
            }
            if (State.Chilled && !State.Frozen && now >= _nextFlake)
            {
                _nextFlake = now + Mathf.Lerp(0.3f, 0.12f, State.ChillStacks / (float)StatusRules.FreezeStacks);
                Vector2 p = at + Random.insideUnitCircle * 0.45f * size;
                FeelService.Stream(p, new Vector2(Random.Range(-0.5f, 0.5f), -0.7f), Color.Lerp(Palette.Chill, Palette.Frozen, 0.5f), 1, 0.05f, 1.2f * size);
            }
            if (State.Frozen && now >= _nextSparkle)
            {
                _nextSparkle = now + 0.22f;
                FeelService.Burst(at + Random.insideUnitCircle * 0.5f * size, Palette.Frozen, 1, 1.2f);
            }
            if ((State.Shocked || State.Stunned) && now >= _nextCrackle)
            {
                _nextCrackle = now + 0.06f;
                Vector2 from = at + Random.insideUnitCircle * 0.15f * size;
                Vector2 to = at + Random.insideUnitCircle.normalized * Random.Range(0.4f, 0.75f) * size;
                FeelService.Lightning(from, to, Palette.Shock, Palette.ShockCore, 0.08f, 0.05f);
            }
        }

        private void LateUpdate()
        {
            SpriteRenderer glyph = _enemy != null ? _enemy.Glyph : null;
            if (glyph == null) return;
            Color cur = glyph.color;
            // Someone else wrote the glyph colour since our last write (a hit flash, a telegraph, a new form): that is
            // the new base the tint sits on.
            if (!_tinting || cur != _lastWritten) _source = cur;

            if (!State.Any || !Alive)
            {
                if (_tinting && cur == _lastWritten) glyph.color = _source;
                _tinting = false;
                HideLayers();
                return;
            }

            Tint(out Color tint, out float k);
            // A boss keeps its own colour (Σ's phase colour is how you read the fight): the status shows in the outline and
            // aura round it, the glyph only leans a little.
            if (_enemy.IsBoss) k *= State.Frozen ? BossFrozenTint : BossTint;
            Color c = Color.Lerp(_source, tint, k);
            c.a = _source.a;
            glyph.color = c;
            _lastWritten = c;
            _tinting = true;
            UpdateLayers(glyph);
        }

        /// <summary>How much of a status tint reaches a boss's glyph (the rest is outline and aura).</summary>
        public const float BossTint = 0.15f, BossFrozenTint = 0.35f;

        private float Flicker(float speed, float seed) => Mathf.PerlinNoise(Time.time * speed, seed);

        /// <summary>The colour the glyph leans toward and how far: frozen wins; else a blend of what's on it.</summary>
        private void Tint(out Color tint, out float strength)
        {
            if (State.Frozen)
            {
                tint = Palette.Frozen;
                strength = 0.85f;
                return;
            }
            Color sum = Color.clear;
            float w = 0f;
            strength = 0f;
            if (State.Burning)
            {
                float f = Flicker(9f, 1.3f);
                Add(ref sum, ref w, ref strength, Color.Lerp(Palette.Burn, Palette.BurnHot, f), 0.45f + 0.25f * f);
            }
            if (State.Poisoned)
                Add(ref sum, ref w, ref strength, Palette.Poison, Mathf.Min(0.65f, 0.3f + 0.04f * State.PoisonStacks));
            if (State.Chilled)
                Add(ref sum, ref w, ref strength, Palette.Chill, Mathf.Min(0.7f, 0.25f + 0.1f * State.ChillStacks));
            if (State.Shocked || State.Stunned)
            {
                bool on = Mathf.PingPong(Time.time * 28f, 1f) > 0.45f;
                Add(ref sum, ref w, ref strength, on ? Palette.ShockCore : Palette.Shock, on ? 0.8f : 0.5f);
            }
            tint = w > 0f ? sum / w : Palette.Text;
            tint.a = 1f;
        }

        private static void Add(ref Color sum, ref float w, ref float strength, Color c, float k)
        {
            sum += c * k;
            w += k;
            strength = Mathf.Max(strength, k);
        }

        private void UpdateLayers(SpriteRenderer glyph)
        {
            EnsureLayers(glyph);
            float t = Time.time;

            // The outline: a copy of the glyph behind it, a size up, in the loudest element's colour.
            Color oc;
            float os, oa;
            Vector3 offset = Vector3.zero;
            if (State.Frozen)
            {
                oc = Palette.Chill;
                os = 1.3f;
                oa = 0.95f;
            }
            else if (State.Shocked || State.Stunned)
            {
                oc = Mathf.PingPong(t * 24f, 1f) > 0.5f ? Palette.ShockCore : Palette.Shock;
                os = 1.18f + 0.08f * Random.value;
                oa = 0.85f;
            }
            else if (State.Burning)
            {
                float f = Flicker(11f, 7.1f);
                oc = Color.Lerp(Palette.Burn, Palette.BurnHot, f * 0.6f);
                os = 1.16f + 0.12f * f;
                oa = 0.6f + 0.3f * f;
                offset = new Vector3(0f, 0.04f + 0.04f * f, 0f); // licks upward
            }
            else if (State.Poisoned)
            {
                oc = Palette.Poison;
                os = 1.14f + 0.03f * Mathf.Sin(t * 4f);
                oa = Mathf.Min(0.8f, 0.4f + 0.05f * State.PoisonStacks);
                offset = new Vector3(0f, -0.03f, 0f); // oozes down
            }
            else
            {
                oc = Palette.Chill;
                os = 1.12f;
                oa = Mathf.Min(0.8f, 0.3f + 0.12f * State.ChillStacks);
            }
            _outline.enabled = true;
            _outline.sprite = glyph.sprite;
            _outline.flipX = glyph.flipX;
            _outline.sortingOrder = glyph.sortingOrder - 1;
            _outline.transform.localScale = Vector3.one * os;
            _outline.transform.localPosition = offset;
            _outline.color = new Color(oc.r, oc.g, oc.b, oa);

            // The aura: a soft light under the number (flames glow, ice glints, poison seeps).
            if (_aura != null)
            {
                Color ac;
                float aa;
                if (State.Frozen) { ac = Palette.Chill; aa = 0.4f; }
                else if (State.Burning) { ac = Palette.Burn; aa = 0.3f + 0.2f * Flicker(7f, 3.3f); }
                else if (State.Shocked || State.Stunned) { ac = Palette.Shock; aa = 0.35f * Random.value; }
                else if (State.Poisoned) { ac = Palette.Poison; aa = 0.18f + 0.02f * State.PoisonStacks; }
                else { ac = Palette.Chill; aa = 0.06f * State.ChillStacks; }
                _aura.enabled = aa > 0.01f;
                _aura.color = new Color(ac.r, ac.g, ac.b, aa);
                _aura.transform.localScale = Vector3.one * (1.9f + 0.1f * Mathf.Sin(t * 5f));
            }

            // The ice: a cold ring round a frozen number.
            if (_ice != null)
            {
                _ice.enabled = State.Frozen;
                if (State.Frozen)
                {
                    float thaw = Mathf.Clamp01(State.FrozenLeft / 0.4f); // flickers as it's about to thaw
                    float a = thaw < 1f ? (Mathf.PingPong(t * 16f, 1f) > 0.5f ? 0.9f : 0.35f) : 0.9f;
                    _ice.color = new Color(Palette.Frozen.r, Palette.Frozen.g, Palette.Frozen.b, a);
                    _ice.transform.localScale = Vector3.one * 1.35f;
                    _ice.transform.rotation = Quaternion.Euler(0f, 0f, 15f);
                }
            }
        }

        private void EnsureLayers(SpriteRenderer glyph)
        {
            if (_outline == null)
            {
                var go = new GameObject("StatusOutline");
                go.transform.SetParent(glyph.transform, false);
                _outline = go.AddComponent<SpriteRenderer>();
            }
            if (_aura == null && FeelService.GlowSprite != null)
            {
                var go = new GameObject("StatusAura");
                go.transform.SetParent(transform, false);
                _aura = go.AddComponent<SpriteRenderer>();
                _aura.sprite = FeelService.GlowSprite;
                _aura.sortingOrder = -2;
            }
            if (_ice == null && _enemy != null && _enemy.RingSprite != null)
            {
                var go = new GameObject("StatusIce");
                go.transform.SetParent(transform, false);
                _ice = go.AddComponent<SpriteRenderer>();
                _ice.sprite = _enemy.RingSprite;
                _ice.sortingOrder = 2;
                _ice.enabled = false;
            }
        }

        private void HideLayers()
        {
            if (_outline != null) _outline.enabled = false;
            if (_aura != null) _aura.enabled = false;
            if (_ice != null) _ice.enabled = false;
        }
    }
}
