using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// A number's affixes at work (milestone 6; rules and numbers in <see cref="AffixRules"/>). Set up once by
    /// <see cref="EnemyController.Init"/>; stays through the digit → symbol SHIFT.
    /// <para>Every affix reads at a glance: an aura ring in its colour (one per affix), a tint on the glyph (the first
    /// affix's), a superscript marker beside the number (a second affix gets a subscript), and its own motion: frost mist,
    /// a steel plate with a glint, a yellow speed trail, an ember flicker that quickens as a volatile number weakens, a
    /// breathing green ring (grey while burn/poison stop it), an aqua hex shield that loses two sides per blocked hit,
    /// crimson drips, and eggs circling a brood.</para>
    /// <para>Behaviour: Shielded blocks hits through <see cref="Damageable.TryAbsorb"/>; Armored takes a point off hits in
    /// <see cref="Armor"/> (crits and Sans Serif ignore it, a blast strips it for good); Regenerating heals on a
    /// <see cref="RegenClock"/>; Volatile leaves a <see cref="VolatileBlast"/> when it dies; Brood hatches two lower digits;
    /// Frost and Vampiric act when the number hurts you (<see cref="HitPlayer"/>: touch, shots, powers).</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAffixes : MonoBehaviour
    {
        [Tooltip("Superscript markers, one per affix in AffixRules.Every order (Frost, Armored, Swift, Volatile, Regenerating, Shielded, Vampiric, Brood, Heavy).")]
        [SerializeField] private Sprite[] markers = new Sprite[9];
        [Tooltip("A 1-unit square: the hex shield's sides.")]
        [SerializeField] private Sprite pixelSprite;
        [Tooltip("A small dot: marker backings and brood eggs.")]
        [SerializeField] private Sprite dotSprite;
        [Tooltip("The aura ring (1 unit across), one per affix.")]
        [SerializeField] private Sprite ringSprite;

        /// <summary>
        /// How far the glyph leans toward the first affix's colour (milestone 11: 0.3 → 0.65, every affix must read from its look
        /// alone now that the intro toasts no longer explain them).
        /// </summary>
        public const float TintStrength = 0.65f;
        /// <summary>Its rings and glow are this much stronger than before milestone 11.</summary>
        public const float LookBoost = 1.35f;
        private const float RingBase = 1.38f, RingStep = 0.26f;
        private const float HexRadius = 0.8f;

        private EnemyController _enemy;
        private Damageable _damageable;
        private EnemyAffix _affixes;
        private readonly RegenClock _regen = new RegenClock();
        private readonly List<SpriteRenderer> _rings = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _markerSprites = new List<SpriteRenderer>();
        private readonly List<EnemyAffix> _markerKinds = new List<EnemyAffix>();
        private readonly List<SpriteRenderer> _hexSides = new List<SpriteRenderer>();
        private readonly List<Transform> _eggs = new List<Transform>();
        private SpriteRenderer _glow, _plate;
        private Transform _hex;
        private TrailRenderer _trail;
        private float _nextMote, _nextLine, _nextEmber, _nextDrip, _nextSpore, _nextGlint, _glintAt, _hexFlash = -1f, _regenPulse = -1f;
        private float _clankAt = float.MinValue;
        private bool _built;
        // Heavy (deep endless): its gun's clock (on the number's tempo) and the wind-up in progress (-1 = none).
        private float _heavyClock, _heavyWindup = -1f, _heavyFiredAt = -10f;

        public EnemyAffix Affixes => _affixes;
        public bool Has(EnemyAffix a) => (_affixes & a) != 0;
        /// <summary>Hits the hex shield can still block.</summary>
        public int ShieldLeft { get; private set; }
        /// <summary>The armour plating is on (a blast strips it).</summary>
        public bool ArmorIntact { get; private set; }
        /// <summary>HP this number won back (regeneration, drinking yours).</summary>
        public int Healed { get; private set; }
        /// <summary>Hits the shield blocked / armour blunted on this number.</summary>
        public int Blocks { get; private set; }
        public int Deflected { get; private set; }
        /// <summary>The regeneration is held off right now (burning, poisoned, Read-Only).</summary>
        public bool RegenBlocked { get; private set; }
        /// <summary>Visual layers are up (tests): the rings, markers, the hex, the trail.</summary>
        public int RingsVisible => CountEnabled(_rings);
        public int MarkersVisible => CountEnabled(_markerSprites);
        public int HexSidesLeft => _hexSides.Count;
        public bool PlateVisible => _plate != null && _plate.enabled;
        public bool TrailVisible => _trail != null && _trail.emitting;

        /// <summary>Since the scene loaded (tests, tuning).</summary>
        public static int Hatched { get; private set; }
        /// <summary>Heavy volleys fired by every Heavy number (tests, tuning).</summary>
        public static int HeavyVolleys { get; private set; }
        /// <summary>A Heavy number is winding up a shot right now (0..1 of the wind-up; -1 when not).</summary>
        public float HeavyWindup => _heavyWindup < 0f ? -1f : Mathf.Clamp01(_heavyWindup / AffixRules.HeavyWindup);
        /// <summary>Heavy shots this number fired.</summary>
        public int HeavyShotsFired { get; private set; }
        public static int Drinks { get; private set; }
        public static int Strips { get; private set; }

        public Sprite MarkerFor(EnemyAffix single)
        {
            int i = AffixRules.IndexOf(single);
            return markers != null && i >= 0 && i < markers.Length ? markers[i] : null;
        }

        private PlayerStats Stats => _enemy != null && _enemy.Player != null ? _enemy.Player.Stats : null;
        private bool Alive => _damageable != null && _damageable.Health != null && !_damageable.IsDead;

        /// <summary>Give this number its affixes (once, at spawn): hooks the shield, builds the look.</summary>
        public void Setup(EnemyController enemy, EnemyAffix affixes)
        {
            _enemy = enemy;
            _damageable = enemy.Damageable;
            _affixes = affixes;
            ShieldLeft = Has(EnemyAffix.Shielded) ? AffixRules.ShieldHits : 0;
            ArmorIntact = Has(EnemyAffix.Armored);
            // Heavy numbers open fire soon after they land, and not all in step.
            _heavyClock = AffixRules.HeavyInterval - AffixRules.HeavyFirstVolley + Random.Range(-0.15f, 0.45f);
            _heavyWindup = -1f;
            enabled = affixes != EnemyAffix.None;
            if (affixes == EnemyAffix.None) return;
            if (Has(EnemyAffix.Shielded)) _damageable.TryAbsorb = TryShield;
            Hook();
            Build();
        }

        /// <summary>
        /// Take on more affixes mid-fight (Σ enrages into Swift in its last phase): their rules start now, and their ring, marker
        /// and look are added beside the ones it already wears. Armored adds no HP here (that's a spawn bonus). Returns the new ones.
        /// </summary>
        public EnemyAffix Grant(EnemyAffix add)
        {
            if (_enemy == null) return EnemyAffix.None;
            add &= ~_affixes;
            if (add == EnemyAffix.None) return EnemyAffix.None;
            bool first = _affixes == EnemyAffix.None;
            _affixes |= add;
            enabled = true;
            if (first) Hook();
            if ((add & EnemyAffix.Shielded) != 0)
            {
                ShieldLeft = AffixRules.ShieldHits;
                _damageable.TryAbsorb = TryShield;
            }
            if ((add & EnemyAffix.Armored) != 0) ArmorIntact = true;
            if (!_built) Build(); // builds everything it has now
            else
            {
                int n = _markerKinds.Count;
                foreach (EnemyAffix a in AffixRules.Each(add)) AddLook(a, n++);
                AddExtras(add);
            }
            if (_trail != null) _trail.widthMultiplier = Mathf.Max(1f, transform.lossyScale.x);
            _enemy.RefreshLook(); // the glyph's tint follows its first affix
            Vector2 at = transform.position;
            foreach (EnemyAffix a in AffixRules.Each(add))
            {
                FeelService.Ring(at, 1.2f * Mathf.Max(1f, transform.lossyScale.x), Palette.ForAffix(a), 0.35f, 0.4f);
                FeelService.Burst(at, Palette.ForAffix(a), 14, 8f);
            }
            return add;
        }

        private bool _hooked;

        private void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            _damageable.Damaged += OnDamaged;
            _damageable.Blocked += OnBlocked;
        }

        private void OnDestroy()
        {
            if (_damageable == null || !_hooked) return;
            _damageable.Damaged -= OnDamaged;
            _damageable.Blocked -= OnBlocked;
        }

        /// <summary>The glyph colour with the first affix's tint (the number's <see cref="EnemyController.BaseColor"/>).</summary>
        public Color Tint(Color baseColor)
        {
            EnemyAffix primary = AffixRules.Primary(_affixes);
            if (primary == EnemyAffix.None) return baseColor;
            Color c = Color.Lerp(baseColor, Palette.ForAffix(primary), TintStrength);
            c.a = baseColor.a;
            return c;
        }

        // ---------- Hits on this number ----------

        private void OnDamaged(DamageInfo info) => _regen.Hit();
        private void OnBlocked(DamageInfo info) => _regen.Hit();

        /// <summary>Shielded: the hex takes the hit (two sides break off; Clear Formatting breaks it whole).</summary>
        private bool TryShield()
        {
            if (ShieldLeft <= 0 || !AffixRules.ShieldBlocks(_damageable.LastKind)) return false;
            PlayerStats s = Stats;
            int sides = 2;
            if (s != null && s.ShieldBreaker)
            {
                sides = _hexSides.Count;
                ShieldLeft = 0;
            }
            else ShieldLeft--;
            Blocks++;
            Vector2 at = transform.position;
            BreakSides(ShieldLeft == 0 ? _hexSides.Count : sides);
            _hexFlash = Time.time;
            FeelService.Burst(at, Palette.AffixShield, ShieldLeft == 0 ? 16 : 6, ShieldLeft == 0 ? 8f : 5f);
            FeelService.Burst(at, Palette.Flash, 3, 4f);
            if (ShieldLeft == 0)
            {
                FeelService.Ring(at, HexRadius * 1.3f, Palette.AffixShield, 0.25f, 0.6f);
                FeelService.Pop(at + Vector2.up * 0.7f, "SHIELD DOWN", Palette.AffixShield, 0.6f);
                AudioService.Play(SfxId.ShieldBreak, 0.55f, 0.08f, 0.05f);
                DimMarker(EnemyAffix.Shielded);
            }
            else AudioService.Play(SfxId.HexCrack, 0.5f, 0.1f, 0.04f);
            return true;
        }

        /// <summary>
        /// Armored: a point off this hit (a 1-damage hit glances off a quarter of the time: 0), unless it's a crit or your hits
        /// ignore armour (Sans Serif). A blast lands in full and cracks the plating off for good (the visible counterplay:
        /// bombs, shockwaves, explosive shots).
        /// </summary>
        public int Armor(int amount, DamageKind kind, bool crit)
        {
            if (!ArmorIntact || amount <= 0) return amount;
            if (AffixRules.StripsArmor(kind))
            {
                Strip();
                return amount;
            }
            PlayerStats s = Stats;
            int after = AffixRules.ArmoredHit(amount, crit, kind, s != null && s.IgnoreArmor, Random.value);
            if (after < amount)
            {
                Deflected++;
                if (Time.time - _clankAt > 0.08f)
                {
                    _clankAt = Time.time;
                    Vector2 at = transform.position;
                    FeelService.Burst(at + Random.insideUnitCircle * 0.25f, Palette.AffixArmored, 3, 5f);
                    FeelService.Burst(at, Palette.Flash, 1, 3f);
                    AudioService.Play(SfxId.Clank, 0.35f, 0.12f, 0.05f);
                }
                _glintAt = Time.time; // the plate flashes as the hit glances off
            }
            return after;
        }

        /// <summary>A blast cracks the plating: it shatters off (the HP bonus stays) and hits land in full from now on.</summary>
        private void Strip()
        {
            ArmorIntact = false;
            Strips++;
            Vector2 at = transform.position;
            FeelService.Pop(at + Vector2.up * 0.75f, "CRACKED", Palette.AffixArmored, 0.75f);
            FeelService.Burst(at, Palette.AffixArmored, 14, 8f);
            FeelService.Burst(at, Palette.Explosion, 5, 6f);
            AudioService.Play(SfxId.Clank, 0.7f, 0.05f, 0.05f);
            if (_plate != null)
            {
                Destroy(_plate.gameObject, 0.4f); // in case this number is deleted mid-animation
                StartCoroutine(Shed(_plate));
            }
            _plate = null;
            DimMarker(EnemyAffix.Armored);
        }

        private IEnumerator Shed(SpriteRenderer plate)
        {
            plate.transform.SetParent(null, true);
            Vector3 from = plate.transform.localScale;
            Color c = plate.color;
            for (float t = 0f; t < 1f && plate != null; t += Time.deltaTime / 0.3f)
            {
                plate.transform.localScale = from * (1f + 0.6f * t);
                plate.color = new Color(c.r, c.g, c.b, c.a * (1f - t));
                yield return null;
            }
            if (plate != null) Destroy(plate.gameObject);
        }

        // ---------- Hits on you ----------

        /// <summary>
        /// A number with <paramref name="affixes"/> just hurt you (a touch, a shot, a power): Frost chills you, Vampiric
        /// drinks (if <paramref name="source"/> is still alive). Shots carry their shooter's affixes, so frost works after it
        /// died.
        /// </summary>
        public static void HitPlayer(EnemyAffix affixes, EnemyController source, PlayerController player)
        {
            if (player == null || affixes == EnemyAffix.None || player.Damageable.IsDead) return;
            if ((affixes & EnemyAffix.Frost) != 0) player.ApplyFrost(AffixRules.FrostSlow, AffixRules.FrostSeconds);
            if ((affixes & EnemyAffix.Vampiric) != 0 && source != null && source.IsAlive && source.AffixState != null)
                source.AffixState.Drink(player);
        }

        /// <summary>Vampiric: it heals what it drank, a crimson stream flows from you to it.</summary>
        public void Drink(PlayerController player)
        {
            if (!Alive || !Has(EnemyAffix.Vampiric)) return;
            PlayerStats s = Stats;
            Vector2 at = transform.position;
            Vector2 from = player.transform.position;
            FeelService.Stream(from, (at - from) * 2.6f, Palette.AffixVampiric, 6, 0.2f, 1.1f);
            if (s != null && s.NoEnemyHeal)
            {
                FeelService.Pop(at + Vector2.up * 0.7f, "READ-ONLY", Palette.Text, 0.55f);
                return;
            }
            int healed = _enemy.Heal(AffixRules.VampHeal(_damageable.Health.Max));
            Drinks++;
            if (healed <= 0) return;
            Healed += healed;
            FeelService.Pop(at + Vector2.up * 0.7f, $"+{healed}", Palette.AffixVampiric, 0.8f);
            FeelService.Burst(at, Palette.AffixVampiric, 8, 5f);
            AudioService.Play(SfxId.Drink, 0.55f, 0.08f, 0.05f);
        }

        // ---------- Death ----------

        /// <summary>The number was deleted (before it leaves the field): volatile ones blow, broods hatch.</summary>
        public void OnDied()
        {
            if (_affixes == EnemyAffix.None) return;
            Vector2 at = transform.position;
            foreach (EnemyAffix a in AffixRules.Each(_affixes))
                FeelService.Burst(at, Palette.ForAffix(a), 6, 6f);
            if (Has(EnemyAffix.Volatile))
                VolatileBlast.Spawn(at, ringSprite != null ? ringSprite : _enemy.RingSprite, _enemy.Player);
            if (Has(EnemyAffix.Brood)) Hatch(at);
        }

        /// <summary>Hatchlings this brood still holds (0 once it hatched, or for any other number).</summary>
        public int EggsLeft => Has(EnemyAffix.Brood) && !_hatched ? AffixRules.BroodCount : 0;
        private bool _hatched;

        /// <summary>Brood: two smaller, weaker numbers of the digit below pop out of it.</summary>
        private void Hatch(Vector2 at)
        {
            EnemySpawner spawner = _enemy.Spawner;
            _hatched = true;
            if (spawner == null) return;
            int digit = AffixRules.BroodDigit(_enemy.Digit);
            Vector2 away = _enemy.Player != null ? (at - (Vector2)_enemy.Player.transform.position) : Vector2.up;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.up;
            Vector2 side = new Vector2(-away.y, away.x);
            for (int i = 0; i < AffixRules.BroodCount; i++)
            {
                Vector2 dir = (side * (i == 0 ? 1f : -1f) + away * 0.4f).normalized;
                EnemyController child = spawner.SpawnHatchling(digit, at + dir * 0.55f);
                child.SetMaxHp(AffixRules.BroodHp(child.Damageable.Health.Max));
                child.transform.localScale = Vector3.one * 0.8f;
                child.Shove(dir * 7f);
                child.PopIn();
                Hatched++;
            }
            FeelService.Ring(at, 1.1f, Palette.AffixBrood, 0.25f, 0.3f);
            FeelService.Burst(at, Palette.AffixBrood, 14, 7f);
            AudioService.Play(SfxId.Hatch, 0.6f, 0.08f, 0.05f);
        }

        // ---------- Every frame ----------

        private void Update()
        {
            if (!Alive || _affixes == EnemyAffix.None) return;
            if (Has(EnemyAffix.Regenerating)) Regenerate();
            // Milestone 26 (E3): a * fires its 6 and nothing more, so a HEAVY * has no heavy gun of its own.
            if (Has(EnemyAffix.Heavy) && !(_enemy.Ability is StarAbility)) HeavyGun();
            Particles();
        }

        /// <summary>
        /// Heavy: every <see cref="AffixRules.HeavyInterval"/> s on its own tempo (chill slows it, freeze or stun stops it), when you
        /// are within range, it winds up where you can see it (its rose ring closes in, the glyph swells, a rising whine), then
        /// fires a heavy shot at you that your shots can't stop.
        /// </summary>
        private void HeavyGun()
        {
            PlayerController p = _enemy.Player;
            if (p == null || p.Damageable.IsDead || !p.ControlsEnabled || p.BetweenWaves || !_enemy.CanAct)
            {
                _heavyWindup = -1f;
                return;
            }
            float dt = Time.deltaTime * Mathf.Max(0f, _enemy.Tempo);
            // Milestone 22: a T turret drawing it is what it aims at (milestone 25: or one near, most of the time).
            Vector2 to = _enemy.ShotTargetPosition - (Vector2)transform.position;
            if (_heavyWindup >= 0f)
            {
                _heavyWindup += dt;
                if (_heavyWindup < AffixRules.HeavyWindup) return;
                _heavyWindup = -1f;
                _heavyClock = 0f;
                FireHeavy(to);
                return;
            }
            _heavyClock += dt * _enemy.FireEase;
            if (_heavyClock < AffixRules.HeavyInterval || to.sqrMagnitude > AffixRules.HeavyRange * AffixRules.HeavyRange) return;
            _heavyWindup = 0f;
            AudioService.Play(SfxId.HeavyCharge, 0.35f, 0.1f, 0.08f);
        }

        private void FireHeavy(Vector2 toPlayer)
        {
            WeaponDefinition def = _enemy.HeavyShot;
            if (def == null || def.projectilePrefab == null) return;
            // Led a little ahead of where you're going: standing still or circling won't do, you have to change course.
            PlayerController p = _enemy.Player;
            Vector2 aim = toPlayer;
            if (p != null && p.Body != null && def.projectileSpeed > 0.1f && _enemy.ShotTurret == null)
                aim += p.Body.linearVelocity * (toPlayer.magnitude / def.projectileSpeed * AffixRules.HeavyLead);
            Vector2 dir = aim.sqrMagnitude > 1e-4f ? aim.normalized : Vector2.up;
            float size = Mathf.Max(0.5f, transform.lossyScale.x);
            int count = AffixRules.HeavyVolley(Mathf.Max(AffixRules.HeavyFromWave, _enemy.WaveNumber));
            ShotStats shot = ShotStats.Of(def.damage, def.projectileSpeed, def.projectileScale, def.lifetime, count,
                AffixRules.HeavySpread(count), def.fireInterval, false);
            shot.Heavy = true;
            _enemy.Weapon.FireVolley(def, (Vector2)transform.position + dir * 0.45f * size, dir, shot);
            HeavyVolleys++;
            HeavyShotsFired += count;
            _heavyFiredAt = Time.time;
            if (_enemy.Glyph != null && _enemy.Glyph.TryGetComponent(out ScalePunch punch)) punch.Punch(0.3f);
            FeelService.Ring(transform.position, 0.9f * size, Palette.AffixHeavy, 0.2f, 0.5f);
            FeelService.Burst((Vector2)transform.position + dir * 0.5f * size, Palette.HeavyCore, 4, 5f);
            AudioService.Play(SfxId.HeavyFire, 0.5f, 0.08f, 0.05f);
        }

        private void Regenerate()
        {
            PlayerStats s = Stats;
            StatusEffects st = _enemy.Status;
            RegenBlocked = (st != null && (st.Burning || st.Poisoned)) || (s != null && s.NoEnemyHeal);
            int heal = _regen.Tick(Time.deltaTime, RegenBlocked);
            if (heal <= 0 || _damageable.Health.Current >= _damageable.Health.Max) return;
            int healed = _enemy.Heal(heal);
            if (healed <= 0) return;
            Healed += healed;
            _regenPulse = Time.time;
            Vector2 at = transform.position;
            FeelService.Pop(at + Vector2.up * 0.6f, $"+{healed}", Palette.AffixRegen, 0.6f);
            FeelService.Ring(at, 0.95f, Palette.AffixRegen, 0.35f, 0.5f);
            FeelService.Stream(at + Vector2.down * 0.2f, Vector2.up * 2f, Palette.AffixRegen, 3, 0.35f, 0.9f);
            AudioService.Play(SfxId.Regen, 0.3f, 0.1f, 0.1f);
        }

        private void Particles()
        {
            float now = Time.time;
            Vector2 at = transform.position;
            float size = Mathf.Max(0.5f, transform.lossyScale.x);
            if (Has(EnemyAffix.Regenerating) && !RegenBlocked && now >= _nextSpore)
            {
                // Green motes always drifting up off it: it's alive and mending (grey and still while burn or poison stop it).
                _nextSpore = now + 0.16f;
                Vector2 p = at + new Vector2(Random.Range(-0.45f, 0.45f), -0.2f) * size;
                FeelService.Stream(p, new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(1.2f, 1.8f)), Palette.AffixRegen, 1, 0.05f, 0.9f * size);
            }
            if (Has(EnemyAffix.Shielded) && ShieldLeft > 0 && now >= _nextGlint)
            {
                // A glint runs round the hex now and then.
                _nextGlint = now + 0.35f;
                float a = Random.value * Mathf.PI * 2f;
                FeelService.Burst(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * HexRadius * size, Palette.AffixShield, 1, 1.5f);
            }
            if (Has(EnemyAffix.Frost) && now >= _nextMote)
            {
                // A cold mist sinking off it.
                _nextMote = now + 0.06f;
                Vector2 p = at + Random.insideUnitCircle * 0.6f * size;
                FeelService.Stream(p, new Vector2(Random.Range(-0.4f, 0.4f), -0.7f), Color.Lerp(Palette.AffixFrost, Palette.Frozen, 0.5f), 1, 0.05f, 1.1f * size);
            }
            if (Has(EnemyAffix.Swift) && now >= _nextLine && _enemy.Body != null)
            {
                Vector2 v = _enemy.Body.linearVelocity;
                if (v.sqrMagnitude > 1f)
                {
                    // Speed lines: streaks thrown back off its flanks.
                    _nextLine = now + 0.05f;
                    Vector2 dir = v.normalized;
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    Vector2 p = at - dir * 0.35f * size + perp * Random.Range(-0.35f, 0.35f) * size;
                    FeelService.Stream(p, -dir * 4f, Palette.AffixSwift, 1, 0.02f, 0.8f * size);
                }
            }
            if (Has(EnemyAffix.Volatile) && now >= _nextEmber)
            {
                // Embers, faster as it weakens: it's about to go.
                float hurt = 1f - Frac();
                _nextEmber = now + Mathf.Lerp(0.09f, 0.03f, hurt);
                Vector2 p = at + Random.insideUnitCircle * 0.35f * size;
                Color c = Color.Lerp(Palette.AffixVolatile, Palette.BurnHot, Random.value * 0.7f);
                FeelService.Stream(p, new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(1.5f, 2.6f)), c, 1, 0.03f, 0.8f * size);
            }
            if (Has(EnemyAffix.Vampiric) && now >= _nextDrip)
            {
                _nextDrip = now + 0.12f;
                Vector2 p = at + new Vector2(Random.Range(-0.2f, 0.2f) * size, -0.34f * size);
                FeelService.Stream(p, new Vector2(0f, -Random.Range(1.3f, 2f)), Palette.AffixVampiric, 1, 0.03f, 1.2f * size);
            }
        }

        private float Frac()
        {
            Health h = _damageable != null ? _damageable.Health : null;
            return h != null && h.Max > 0 ? Mathf.Clamp01((float)h.Current / h.Max) : 1f;
        }

        private void LateUpdate()
        {
            if (!_built) return;
            bool alive = Alive;
            float t = Time.time;
            float frac = Frac();
            for (int i = 0; i < _rings.Count; i++)
            {
                SpriteRenderer r = _rings[i];
                EnemyAffix a = _markerKinds[i];
                r.enabled = alive && !(a == EnemyAffix.Shielded && ShieldLeft > 0);
                if (!r.enabled) continue;
                Ring(r, a, i, t, frac);
            }
            if (_glow != null)
            {
                Color g = Palette.ForAffix(AffixRules.Primary(_affixes));
                float a = (Has(EnemyAffix.Volatile) ? 0.12f + 0.12f * Flick(t, frac) : 0.15f) * 2f;
                _glow.color = new Color(g.r, g.g, g.b, alive ? a : 0f);
            }
            for (int i = 0; i < _markerSprites.Count; i++)
            {
                SpriteRenderer m = _markerSprites[i];
                if (m == null) continue;
                float pulse = 1f + 0.06f * Mathf.Sin(t * 4f + i * 1.3f);
                if (_markerKinds[i] == EnemyAffix.Regenerating && t - _regenPulse < 0.3f) pulse += 0.35f * (1f - (t - _regenPulse) / 0.3f);
                m.transform.localScale = Vector3.one * pulse;
                if (_markerKinds[i] == EnemyAffix.Regenerating)
                {
                    Color c = RegenBlocked ? Color.Lerp(Palette.AffixRegen, Palette.Locked, 0.75f) : Palette.AffixRegen;
                    m.color = new Color(c.r, c.g, c.b, m.color.a);
                }
            }
            Plate(t);
            Hex(t, alive);
            Eggs(t, alive);
            if (_trail != null && _enemy.Body != null)
                _trail.emitting = alive && _enemy.Body.linearVelocity.sqrMagnitude > 0.6f;
        }

        private static float Flick(float t, float frac)
        {
            float rate = Mathf.Lerp(10f, 3f, frac);
            return 0.5f + 0.5f * Mathf.Sin(t * rate * Mathf.PI * 2f);
        }

        private void Ring(SpriteRenderer r, EnemyAffix a, int i, float t, float frac)
        {
            Color c = Palette.ForAffix(a);
            float alpha = 0.55f, scale = 1f;
            switch (a)
            {
                case EnemyAffix.Frost:
                    alpha = 0.5f + 0.12f * Mathf.Sin(t * 2.2f + i);
                    break;
                case EnemyAffix.Armored:
                    alpha = ArmorIntact ? 0.6f : 0.25f;
                    break;
                case EnemyAffix.Swift:
                    scale = 1f + 0.035f * Mathf.Sin(t * 14f);
                    break;
                case EnemyAffix.Volatile:
                {
                    float f = Flick(t, frac);
                    c = Color.Lerp(c, Palette.Flash, 0.45f * f);
                    alpha = 0.45f + 0.45f * f;
                    scale = 1f + 0.05f * f;
                    break;
                }
                case EnemyAffix.Regenerating:
                    if (RegenBlocked) c = Color.Lerp(c, Palette.Locked, 0.75f);
                    alpha = 0.4f + 0.25f * (0.5f + 0.5f * Mathf.Sin(t * 3f));
                    if (t - _regenPulse < 0.4f) scale += 0.25f * (1f - (t - _regenPulse) / 0.4f);
                    break;
                case EnemyAffix.Shielded:
                    alpha = 0.2f; // the hex is broken: a faint trace stays
                    break;
                case EnemyAffix.Vampiric:
                {
                    // A heartbeat: two quick pulses, then a rest.
                    float beat = Mathf.Repeat(t, 1.1f);
                    float k = Mathf.Max(Pulse(beat, 0f), Pulse(beat, 0.22f));
                    alpha = 0.45f + 0.4f * k;
                    scale = 1f + 0.08f * k;
                    break;
                }
                case EnemyAffix.Brood:
                    scale = 1f + 0.04f * Mathf.Sin(t * 3f);
                    break;
                case EnemyAffix.Heavy:
                {
                    // A slow, weighty throb; winding up, the ring closes in hot and bright; it kicks out as the shot leaves.
                    float w = HeavyWindup;
                    if (w >= 0f)
                    {
                        scale = Mathf.Lerp(1.9f, 0.85f, w * w);
                        c = Color.Lerp(c, Palette.HeavyCore, 0.6f * w);
                        alpha = 0.55f + 0.45f * w;
                    }
                    else
                    {
                        float kick = Mathf.Clamp01(1f - (t - _heavyFiredAt) / 0.25f);
                        scale = 1f + 0.05f * Mathf.Sin(t * 2.4f) + 0.35f * kick;
                        alpha = 0.6f;
                    }
                    break;
                }
            }
            r.transform.localScale = Vector3.one * (RingBase + RingStep * i) * scale;
            r.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha * LookBoost));
        }

        private static float Pulse(float t, float at)
        {
            float d = t - at;
            return d < 0f || d > 0.18f ? 0f : 1f - d / 0.18f;
        }

        private void Plate(float t)
        {
            if (_plate == null) return;
            SpriteRenderer glyph = _enemy.Glyph;
            _plate.sprite = glyph.sprite;
            _plate.flipX = glyph.flipX;
            _plate.sortingOrder = glyph.sortingOrder - 1;
            // A glint runs across the steel every so often (and when a hit glances off).
            if (t - _glintAt > 1.9f) _glintAt = t + Random.Range(0f, 0.4f);
            float k = Mathf.Clamp01(1f - Mathf.Abs(t - _glintAt - 0.12f) / 0.12f);
            Color c = Color.Lerp(Palette.AffixArmored, Palette.Flash, k * 0.8f);
            _plate.color = new Color(c.r, c.g, c.b, 0.85f);
            _plate.enabled = Alive;
        }

        private void Hex(float t, bool alive)
        {
            if (_hex == null) return;
            _hex.localRotation = Quaternion.Euler(0f, 0f, t * 28f);
            float flash = _hexFlash >= 0f ? Mathf.Clamp01(1f - (t - _hexFlash) / 0.15f) : 0f;
            float breathe = 0.75f + 0.15f * Mathf.Sin(t * 3.5f);
            Color c = Color.Lerp(Palette.AffixShield, Palette.Flash, flash);
            foreach (SpriteRenderer s in _hexSides)
            {
                if (s == null) continue;
                s.enabled = alive;
                // A cracked shield flickers.
                float a = ShieldLeft == 1 ? (Mathf.PingPong(t * 9f, 1f) > 0.35f ? breathe : 0.3f) : breathe;
                s.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(a + flash));
            }
        }

        private void Eggs(float t, bool alive)
        {
            for (int i = 0; i < _eggs.Count; i++)
            {
                Transform e = _eggs[i];
                if (e == null) continue;
                float a = t * 1.3f + i * Mathf.PI * 2f / _eggs.Count;
                float r = 0.66f + 0.04f * Mathf.Sin(t * 5f + i);
                e.localPosition = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
                e.gameObject.SetActive(alive);
            }
        }

        // ---------- Building the look ----------

        private void Build()
        {
            if (_built) return;
            _built = true;
            int n = 0;
            foreach (EnemyAffix a in AffixRules.Each(_affixes)) AddLook(a, n++);
            if (FeelService.GlowSprite != null)
            {
                _glow = MakeSprite("AffixGlow", transform, FeelService.GlowSprite, -3);
                _glow.transform.localScale = Vector3.one * 2.3f;
            }
            AddExtras(_affixes);
        }

        /// <summary>One affix's aura ring and marker (the <paramref name="index"/>-th it wears).</summary>
        private void AddLook(EnemyAffix a, int index)
        {
            Sprite ring = ringSprite != null ? ringSprite : _enemy.RingSprite;
            _markerKinds.Add(a);
            _rings.Add(MakeSprite($"AffixRing_{a}", transform, ring, -1));
            AddMarker(a, index);
        }

        /// <summary>The affix-specific pieces: plate, trail, hex, eggs (for the affixes in <paramref name="which"/>).</summary>
        private void AddExtras(EnemyAffix which)
        {
            if ((which & EnemyAffix.Armored) != 0 && _enemy.Glyph != null && _plate == null)
            {
                _plate = MakeSprite("AffixPlate", _enemy.Glyph.transform, _enemy.Glyph.sprite, -1);
                _plate.transform.localScale = Vector3.one * 1.22f;
            }
            if ((which & EnemyAffix.Swift) != 0 && _trail == null) BuildTrail();
            if ((which & EnemyAffix.Shielded) != 0 && _hex == null) BuildHex();
            if ((which & EnemyAffix.Brood) != 0 && dotSprite != null && _eggs.Count == 0)
            {
                for (int i = 0; i < 3; i++)
                {
                    SpriteRenderer egg = MakeSprite($"BroodEgg{i}", transform, dotSprite, 1);
                    egg.color = Palette.AffixBrood;
                    egg.transform.localScale = new Vector3(0.8f, 1f, 1f);
                    _eggs.Add(egg.transform);
                }
            }
        }

        /// <summary>Superscript and subscript beside the number (a third and fourth go on the left, in endless; a fifth on top).</summary>
        private static readonly Vector2[] MarkerSpots =
        {
            new Vector2(0.56f, 0.48f), new Vector2(0.56f, -0.36f), new Vector2(-0.56f, 0.48f), new Vector2(-0.56f, -0.36f),
            new Vector2(0f, 0.72f),
        };
        /// <summary>Marker size (the sprite is ~0.32 units): big enough to read in a crowd.</summary>
        private const float MarkerScale = 1.3f;

        private void AddMarker(EnemyAffix a, int index)
        {
            Vector2 spot = MarkerSpots[Mathf.Min(index, MarkerSpots.Length - 1)];
            var holder = new GameObject($"AffixMarker_{a}").transform;
            holder.SetParent(transform, false);
            holder.localPosition = spot;
            if (dotSprite != null)
            {
                // A dark disc behind it, so the marker reads over anything.
                SpriteRenderer back = MakeSprite("Back", holder, dotSprite, 3);
                back.transform.localScale = Vector3.one * 1.85f;
                back.color = new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0.85f);
            }
            // A big host (Σ) scales its markers up with it: keep them readable, not huge.
            holder.localScale = Vector3.one * (MarkerScale / Mathf.Sqrt(Mathf.Max(1f, transform.lossyScale.x)));
            SpriteRenderer m = MakeSprite("Icon", holder, MarkerFor(a), 4);
            m.color = Palette.ForAffix(a);
            _markerSprites.Add(m);
        }

        private void DimMarker(EnemyAffix a)
        {
            int i = _markerKinds.IndexOf(a);
            if (i < 0 || i >= _markerSprites.Count || _markerSprites[i] == null) return;
            Color c = _markerSprites[i].color;
            _markerSprites[i].color = new Color(c.r, c.g, c.b, 0.35f);
        }

        private void BuildTrail()
        {
            var go = new GameObject("AffixTrail");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.1f);
            _trail = go.AddComponent<TrailRenderer>();
            _trail.time = 0.32f;
            _trail.minVertexDistance = 0.05f;
            _trail.startWidth = 0.75f;
            _trail.endWidth = 0f;
            _trail.sortingOrder = -2;
            if (_enemy.LineMaterial != null) _trail.sharedMaterial = _enemy.LineMaterial;
            Color c = Palette.AffixSwift;
            _trail.startColor = new Color(c.r, c.g, c.b, 0.85f);
            _trail.endColor = new Color(c.r, c.g, c.b, 0f);
            _trail.emitting = false;
        }

        private void BuildHex()
        {
            if (pixelSprite == null) return;
            _hex = new GameObject("AffixHex").transform;
            _hex.SetParent(transform, false);
            float apothem = HexRadius * Mathf.Cos(30f * Mathf.Deg2Rad);
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f;
                Vector2 mid = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * apothem;
                SpriteRenderer side = MakeSprite($"Side{i}", _hex, pixelSprite, 2);
                side.transform.localPosition = mid;
                side.transform.localRotation = Quaternion.Euler(0f, 0f, ang + 90f);
                side.transform.localScale = new Vector3(HexRadius * 1.02f, 0.075f, 1f);
                side.color = Palette.AffixShield;
                _hexSides.Add(side);
            }
        }

        /// <summary>Two opposite sides of the hex fly off (or all that are left).</summary>
        private void BreakSides(int count)
        {
            for (int k = 0; k < count && _hexSides.Count > 0; k++)
            {
                // Take opposite pairs so the shield stays balanced: 0 and 3, then 1 and 4...
                int pick = k % 2 == 1 && _hexSides.Count > 2 ? _hexSides.Count / 2 : 0;
                pick = Mathf.Clamp(pick, 0, _hexSides.Count - 1);
                SpriteRenderer side = _hexSides[pick];
                _hexSides.RemoveAt(pick);
                if (side == null) continue;
                Destroy(side.gameObject, 0.45f); // in case this number is deleted mid-animation
                StartCoroutine(FlyOff(side));
            }
        }

        private IEnumerator FlyOff(SpriteRenderer side)
        {
            Transform t = side.transform;
            Vector3 dir = (t.position - transform.position).normalized;
            t.SetParent(null, true);
            Color c = Palette.AffixShield;
            float spin = Random.Range(-540f, 540f);
            for (float k = 0f; k < 1f && side != null; k += Time.deltaTime / 0.35f)
            {
                t.position += dir * (4f * Time.deltaTime * (1f - k));
                t.Rotate(0f, 0f, spin * Time.deltaTime);
                side.color = new Color(c.r, c.g, c.b, 1f - k);
                yield return null;
            }
            if (side != null) Destroy(side.gameObject);
        }

        private static SpriteRenderer MakeSprite(string name, Transform parent, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private static int CountEnabled(List<SpriteRenderer> list)
        {
            int n = 0;
            foreach (SpriteRenderer s in list)
                if (s != null && s.enabled) n++;
            return n;
        }
    }
}
