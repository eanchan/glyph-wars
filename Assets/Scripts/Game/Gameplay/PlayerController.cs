using System;
using System.Collections;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// A letter character. Owns health, lower/upper form, the SHIFT meter and the forces enemies apply; delegates what
    /// the controls do to a <see cref="LetterMoveset"/> (A shoots, O rolls).
    /// SHIFT keys fill the meter; pressing Shift spends it: UPPERCASE until it drains, with a damaging ripple on
    /// activation. Activating a FULL meter is CAPS LOCK: a bigger ripple and a much longer shift.
    /// The run's <see cref="Loadout"/> (owned by GameLoop) adds shield charges (each absorbs a whole hit) and bombs
    /// (right click / Q / gamepad B: erase every enemy shot, blast and shove everything nearby) for every letter.
    /// The meter can hold extra bars (<see cref="ShiftBars"/>): a SHIFT spends the top bar and banks the rest; CAPS LOCK
    /// needs them all and gets stronger per bar (<see cref="ShiftRules"/>). Resistances, dodge and the SHIFT/shockwave
    /// upgrades (heal on SHIFT, kills extend it, kill waves, echoes, implode, elemental waves) are applied here.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Damageable), typeof(Weapon))]
    public sealed class PlayerController : MonoBehaviour, IPowerUpCollector
    {
        private const float WarnBeforeExpiry = 2f;
        private const float MinMeterToShift = 0.05f;

        [SerializeField] private LetterCharacter character;
        [SerializeField] private SpriteRenderer glyph;
        [SerializeField] private CircleCollider2D bodyCollider;
        [SerializeField] private ScalePunch punch;
        [SerializeField] private Sprite rippleSprite;
        [Tooltip("Roller visuals: aim marker, shield arc, charge ring, trail.")]
        [SerializeField] private Sprite arrowSprite;
        [SerializeField] private Sprite arcSprite;
        [SerializeField] private Material trailMaterial;
        [Tooltip("Orbiting daggers (Dingbats).")]
        [SerializeField] private Sprite daggerSprite;
        [Tooltip("Sparks for letters without a gun (the O's launch ring and wall-bounce sparks).")]
        [SerializeField] private WeaponDefinition sparkWeapon;
        [Tooltip("Combos: the gold gems that orbit you, and Event Horizon's black holes.")]
        [SerializeField] private Sprite comboGemSprite;
        [SerializeField] private Sprite swirlSprite;
        [Tooltip("A 1-unit square: the text cursor's bar, Redacted's black bars.")]
        [SerializeField] private Sprite pixelSprite;

        private Rigidbody2D _rb;
        private Damageable _damageable;
        private Weapon _weapon;
        private IPlayerInput _input;
        private LetterMoveset _moveset;
        private Coroutine _blink;
        private float _drainSeconds = 8f;
        private Vector2 _external, _knock, _lastExtra, _pull;
        private float _pullMax;
        private float _slowFactor = 1f, _slowUntil = float.MinValue;
        private PlayerStats _stats = new PlayerStats();
        private Loadout _loadout = new Loadout();
        private ShieldRing _shieldRing;
        private OrbitGlyphs _orbit;
        private ComboEffects _combos;
        private FrostOverlay _frost;
        private UnderscoreTrail _trail;
        private TextCursor _cursor;
        private DropShadow _shadow;
        private bool _bombHeldLast, _dashHeldLast, _shiftHeldLast, _shiftBlocked;
        // Space Bar's dash (milestone 10)
        private bool _dashActive;
        private float _dashUntil = float.MinValue, _nextAfterimage;
        // Dash charges (En Dash): how many are spent and recharging, and when the next one comes back.
        private int _dashSpent;
        private float _dashBackAt = float.MinValue;
        private readonly System.Collections.Generic.HashSet<EnemyController> _bowledThisDash = new System.Collections.Generic.HashSet<EnemyController>();
        private Vector2 _dashDir, _dashFrom, _dashLast;
        private readonly System.Collections.Generic.HashSet<EnemyController> _cutThisDash = new System.Collections.Generic.HashSet<EnemyController>();
        private readonly System.Collections.Generic.List<Collider2D> _dashIgnored = new System.Collections.Generic.List<Collider2D>();
        private float _stillFor, _shiftedAt, _nextLockPulse;
        private float _shiftFloor;
        private int _kills;
        private float _capsExtra;

        /// <summary>Caps Forever: most CAPS LOCK seconds kills and keys can bank ahead of the meter.</summary>
        public const float MaxCapsExtra = 8f;
        /// <summary>Caps Forever: CAPS LOCK seconds banked by kills and keys (they run out before the meter drains again).</summary>
        public float CapsExtraSeconds => CapsLocked ? _capsExtra : 0f;

        /// <summary>Velocity a bomb shoves enemies away with (the CAPS LOCK ripple uses 26).</summary>
        public const float BombPush = 34f;
        /// <summary>Seconds nothing can hurt you after a bomb (the panic button should actually save you).</summary>
        public const float BombInvulnerability = 0.5f;

        public LetterCharacter Character => character;
        public LetterForm CurrentForm { get; private set; }
        public LetterMoveset Moveset => _moveset;
        public bool IsUpper => character != null && CurrentForm == character.upperForm;

        /// <summary>0..<see cref="ShiftBars"/>. Filled by SHIFT keys, drained while SHIFTed.</summary>
        public float ShiftMeter { get; private set; }
        /// <summary>Bars the meter holds (1, plus Both Shifts). CAPS LOCK needs all of them.</summary>
        public int ShiftBars => ShiftRules.Bars(_stats);
        public bool IsShifted { get; private set; }
        public bool CapsLocked { get; private set; }
        public bool CapsLockReady => !IsShifted && ShiftRules.IsFull(ShiftMeter, ShiftBars);
        /// <summary>The meter level this SHIFT drains down to (the banked bars under the one being spent).</summary>
        public float ShiftFloor => IsShifted ? _shiftFloor : 0f;
        /// <summary>Every hit on you is multiplied by this first (deep endless: <see cref="EndlessRules.DamageMul"/>; 1 in the story).</summary>
        public float EnemyDamageMul { get; set; } = 1f;
        /// <summary>Milestone 26: your HP as a share of its maximum (1 with no health yet): the hidden low-health ease reads it.</summary>
        public float HpFraction
        {
            get
            {
                Health h = _damageable != null ? _damageable.Health : null;
                return h == null || h.Max <= 0 ? 1f : Mathf.Clamp01((float)h.Current / h.Max);
            }
        }
        public float UpperTimeRemaining => IsShifted ? (ShiftMeter - _shiftFloor) * _drainSeconds + CapsExtraSeconds : 0f;
        /// <summary>
        /// The meter you haven't spent: all of it when you're lowercase, the banked bars under a running SHIFT (what it's draining
        /// doesn't count), nothing in CAPS LOCK. The wave-clear payout pays for this (<see cref="Economy.ShiftPayout"/>).
        /// </summary>
        public float UnusedShift => !IsShifted ? ShiftMeter : CapsLocked ? 0f : _shiftFloor;
        /// <summary>Bars the current CAPS LOCK was activated with (0 when not CAPS).</summary>
        public int CapsBars { get; private set; }
        public ShiftRipple LastRipple { get; private set; }
        public int ShiftsActivated { get; private set; }

        /// <summary>Move speed multiplier: slows (the @, frost) times the run's move-speed upgrades.</summary>
        public float SpeedMultiplier => (Time.time < _slowUntil ? _slowFactor : 1f) * Mathf.Max(0.1f, _stats.MoveSpeedMul);
        public float FacingDegrees { get; set; }
        public Vector2 Facing => AimMath.UpFromAngle(FacingDegrees);
        public Vector2 MuzzlePosition => (Vector2)transform.position + Facing * ((CurrentForm != null ? CurrentForm.muzzleOffset : 0.4f) * SizeScale);

        /// <summary>
        /// The run's modifiers (owned by GameLoop's <see cref="RunUpgrades"/>). Read at the moment of use; call
        /// <see cref="ApplyStats"/> after changing them so max HP and size catch up.
        /// </summary>
        public PlayerStats Stats
        {
            get => _stats;
            set
            {
                _stats = value ?? new PlayerStats();
                if (_weapon != null) _weapon.Stats = _stats;
                ApplyStats();
            }
        }
        /// <summary>Glyph and hitbox scale from upgrades (Small Caps, Headline...).</summary>
        public float SizeScale => Mathf.Clamp(_stats.SizeMul, 0.3f, 3f);
        /// <summary>The body's collision radius right now (form radius x size).</summary>
        public float BodyRadius => (CurrentForm != null ? CurrentForm.colliderRadius : 0.35f) * SizeScale;
        public int MaxHealth => character != null ? Mathf.Max(1, character.maxHealth + _stats.MaxHpAdd) : 1;
        /// <summary>
        /// Can pick up a SHIFT key right now (not while SHIFTed: the key stays for the numbers; except in CAPS LOCK with Shift
        /// Lock, where a key adds CAPS time).
        /// </summary>
        public bool CanCollectPowerUps => _damageable != null && !_damageable.IsDead && ControlsEnabled &&
                                          (!IsShifted || CapsKeysCount);
        /// <summary>Shift Lock (milestone 14): in CAPS LOCK a SHIFT key is more CAPS LOCK.</summary>
        public bool CapsKeysCount => CapsLocked && _stats.CapsKeySeconds > 0f;
        /// <summary>Keys within this radius fly to you (Autocomplete).</summary>
        public float KeyMagnetRadius => _stats.MagnetRadius;
        /// <summary>The weapon the form fires right now (the CAPS one under CAPS LOCK).</summary>
        public WeaponDefinition CurrentWeapon => CurrentForm == null ? null
            : CapsLocked && CurrentForm.capsWeapon != null ? CurrentForm.capsWeapon : CurrentForm.weapon;
        /// <summary>The combos at work (and their aura round you).</summary>
        public ComboEffects Combos => _combos;
        public Sprite SwirlSprite => swirlSprite;
        public Damageable Damageable => _damageable;
        public Weapon Weapon => _weapon;
        /// <summary>Underscore's line, the Text Cursor, the Drop Shadow (milestone 10; idle until their upgrade).</summary>
        public UnderscoreTrail Trail => _trail;
        public TextCursor Cursor => _cursor;
        public DropShadow Shadow => _shadow;
        public Sprite PixelSprite => pixelSprite;
        /// <summary>The letter's glyph alpha (a deleted letter fades to 0.15; M20's watched bench shows it again).</summary>
        public float GlyphAlpha
        {
            get => glyph != null ? glyph.color.a : 0f;
            set
            {
                if (glyph == null) return;
                Color c = glyph.color;
                glyph.color = new Color(c.r, c.g, c.b, value);
            }
        }

        // ---- Milestone 10: the dash, SHIFT toggles, Dead Key, Scroll Lock, Ctrl+X ----
        /// <summary>Space Bar: dashing right now (untouchable, through numbers).</summary>
        public bool Dashing => _dashActive;
        public bool DashReady => _stats.DashLevel > 0 && !_dashActive && DashesLeft > 0;
        /// <summary>Dashes you can chain before it recharges (1; En Dash adds more).</summary>
        public int MaxDashes => _stats.DashLevel > 0 ? TypingRules.DashCharges(_stats.ExtraDashes) : 0;
        /// <summary>Dashes ready right now.</summary>
        public int DashesLeft
        {
            get
            {
                RechargeDashes();
                return Mathf.Max(0, MaxDashes - _dashSpent);
            }
        }
        /// <summary>The next dash coming back: 0 just after a dash, 1 when every dash is ready (the HUD's dash pip).</summary>
        public float DashCharge
        {
            get
            {
                if (_stats.DashLevel <= 0) return 0f;
                RechargeDashes();
                if (_dashSpent <= 0) return 1f;
                return Mathf.Clamp01(1f - (_dashBackAt - Time.time) / Mathf.Max(0.01f, TypingRules.DashCooldown(_stats.DashLevel)));
            }
        }
        public int Dashes { get; private set; }
        /// <summary>Numbers Em Dash's dash bowled aside.</summary>
        public int Bowled { get; private set; }
        /// <summary>Numbers cut by a dash (Cut &amp; Paste), rings pasted at a dash's end.</summary>
        public int Cuts { get; private set; }
        public int PastedRings { get; private set; }
        /// <summary>SHIFTs dropped early (Toggle Case), lethal hits cheated (Dead Key), shots pasted back by bombs (Ctrl+X).</summary>
        public int Toggles { get; private set; }
        public int DeadKeySaves { get; private set; }
        public int ShotsPasted { get; private set; }
        /// <summary>Numbers the last bomb blacked out (Redacted).</summary>
        public int LastRedacted { get; private set; }
        /// <summary>Scroll Lock is engaged (you've stood still long enough).</summary>
        public bool ScrollLocked => _stats.ScrollLock && _stats.Locked;
        /// <summary>Seconds you've stood still (no move input, not dashing): Scroll Lock.</summary>
        public float StillSeconds => _stillFor;
        /// <summary>Your armour right now (milestone 22's Pin Tab could move it onto the T's turrets; milestone 25 took that out).</summary>
        public int ArmorNow => _stats.Armor;
        /// <summary>A lethal hit was cheated (Dead Key).</summary>
        public event Action DeadKeyUsed;
        public Rigidbody2D Body => _rb;
        public CircleCollider2D BodyCollider => bodyCollider;
        public Sprite ArrowSprite => arrowSprite;
        public Sprite ArcSprite => arcSprite;
        public Sprite RingSprite => rippleSprite;
        public Material TrailMaterial => trailMaterial;
        public ScalePunch Punch => punch;
        public SpriteRenderer Glyph => glyph;
        public IPlayerInput Input => _input;
        public int PowerUpsCollected { get; private set; }
        /// <summary>The run's shields and bombs (GameLoop hands over its own; a fresh one otherwise).</summary>
        public Loadout Loadout { get => _loadout; set => _loadout = value ?? new Loadout(); }
        public ShieldRing ShieldRing => _shieldRing;
        /// <summary>The orbiting daggers (none until an upgrade adds some).</summary>
        public OrbitGlyphs Orbit => _orbit;
        public WeaponDefinition SparkWeapon => sparkWeapon;
        /// <summary>Sparks fired by <see cref="FireSparks"/> this run.</summary>
        public int SparksFired { get; private set; }
        public ShiftRipple LastBomb { get; private set; }
        /// <summary>Enemy shots the last bomb erased (Shift+4 pays for them).</summary>
        public int LastBombErased { get; private set; }
        public int BombsUsed { get; private set; }
        public int ShieldsBroken { get; private set; }
        /// <summary>Hits dodged / resisted to nothing, HP healed by SHIFT, kill waves sent, kills that extended a SHIFT.</summary>
        public int Dodges { get; private set; }
        public int ResistedHits { get; private set; }
        /// <summary>Hits your armour turned aside completely (tests).</summary>
        public int GlancedHits { get; private set; }
        public int ShiftHealed { get; private set; }
        public int KillRipples { get; private set; }
        public int ShiftExtensions { get; private set; }
        /// <summary>The last shockwave sent by a kill (Paragraph).</summary>
        public ShiftRipple LastKillRipple { get; private set; }
        /// <summary>Enemies' touch doesn't hurt right now (e.g. O ramming at speed).</summary>
        public bool ContactImmune => _moveset != null && _moveset.ContactImmune;

        /// <summary>Off on the title/select screens and after death; on while a run is live.</summary>
        public bool ControlsEnabled { get; set; } = true;
        /// <summary>
        /// The run says the wave is over (cleared, between waves): stray hits from it, like a volatile number's blast going
        /// off after the last one died, spare you (the heal already happened). Set by GameLoop.
        /// </summary>
        public Func<bool> WaveOver { get; set; }
        public bool BetweenWaves => WaveOver != null && WaveOver();

        public event Action<LetterForm> FormChanged;
        public event Action<bool> Shifted; // arg: caps lock
        public event Action Died;
        /// <summary>A bomb went off at this position.</summary>
        public event Action<Vector2> BombUsed;
        /// <summary>A shield charge absorbed a hit.</summary>
        public event Action ShieldBlocked;

        public void SetInput(IPlayerInput input) => _input = input;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _damageable = GetComponent<Damageable>();
            _weapon = GetComponent<Weapon>();
            _input ??= GetComponent<PlayerInputReader>();

            _rb.gravityScale = 0f;
            _damageable.Damaged += OnDamaged;
            _damageable.Died += OnDied;
            _damageable.ImmunityCheck = () => _moveset != null && _moveset.DamageImmune;
            _damageable.DamageMultiplier = () => _moveset != null ? _moveset.DamageMultiplier : 1f;
            _damageable.Armor = () => ArmorNow;
            _damageable.TryAbsorb = () => _loadout != null && _loadout.BlockHit();
            _damageable.Blocked += OnBlocked;
            _damageable.TryDodge = _ => DefenseRules.DodgeChance(_stats) > 0f && UnityEngine.Random.value < DefenseRules.DodgeChance(_stats);
            // Milestone 26 (E5, never shown): an enemy's hit does up to 20% less while you're low (LowHealthEase).
            _damageable.AdjustIncoming = (amount, kind, attacker) =>
                DefenseRules.Resist(DamageMath.Roll(amount * Mathf.Max(0f, EnemyDamageMul)
                    * (attacker == Team.Enemy ? LowHealthEase.DamageMul(HpFraction) : 1f), UnityEngine.Random.value),
                    DefenseRules.ResistFor(_stats, kind), UnityEngine.Random.value);
            _damageable.Dodged += OnDodged;
            _damageable.Resisted += OnResisted;
            _damageable.Glanced += OnGlanced;
            _shieldRing = ShieldRing.Attach(this);
            _orbit = OrbitGlyphs.Attach(this, daggerSprite);
            _combos = ComboEffects.Attach(this, comboGemSprite, swirlSprite);
            _frost = FrostOverlay.Attach(this);
            _trail = UnderscoreTrail.Attach(this, trailMaterial);
            _cursor = TextCursor.Attach(this, pixelSprite);
            _shadow = DropShadow.Attach(this);
            _damageable.CheatDeath = TryDeadKey;
            _damageable.SoftenLethal = amount => BenchMode.Active || _damageable.Health == null ? amount
                : DefenseRules.MercyHit(_damageable.Health.Current, amount, UnityEngine.Random.value);
            _damageable.Saved += OnSaved;
            _weapon.Fired += OnFired;
            _weapon.Stats = _stats;
            // Milestone 16: the main volley's dealer for the damage-dealt tally (pellets, UPPERCASE bolts, CAPS LOCK).
            _weapon.MainDealer = () => CapsLocked ? Dealer.Caps : IsUpper ? Dealer.Bolt : Dealer.Gun;

            FacingDegrees = transform.eulerAngles.z;
            SetCharacter(character);
        }

        private void OnDestroy()
        {
            if (_damageable != null)
            {
                _damageable.Damaged -= OnDamaged;
                _damageable.Blocked -= OnBlocked;
                _damageable.Dodged -= OnDodged;
                _damageable.Resisted -= OnResisted;
                _damageable.Glanced -= OnGlanced;
                _damageable.Saved -= OnSaved;
                _damageable.Died -= OnDied;
            }
            if (_weapon != null) _weapon.Fired -= OnFired;
        }

        /// <summary>Become a different letter (character select). Resets health, form, meter and moveset.</summary>
        public void SetCharacter(LetterCharacter newCharacter)
        {
            if (newCharacter == null) throw new ArgumentNullException(nameof(newCharacter));
            character = newCharacter;
            _damageable.Init(MaxHealth, Team.Player, character.hurtInvulnerability);
            ShiftMeter = 0f;
            _shiftFloor = 0f;
            IsShifted = CapsLocked = false;
            RefreshScale();
            ApplyForm(character.lowerForm, silent: true);
            _moveset?.Detach();
            _moveset = LetterMoveset.Create(character.moveset);
            _moveset.Attach(this);
            name = $"Player_{character.displayName}";
        }

        /// <summary>
        /// Catch up with changed <see cref="Stats"/>: max HP (a gain heals, a loss trims) and body size. Everything else
        /// reads the stats when it happens.
        /// </summary>
        public void ApplyStats()
        {
            if (character == null || _damageable == null || _damageable.Health == null) return;
            if (_damageable.Health.Max != MaxHealth) _damageable.Health.SetMax(MaxHealth);
            if (CurrentForm != null && bodyCollider != null) bodyCollider.radius = BodyRadius;
            RefreshScale();
        }

        private void RefreshScale()
        {
            if (punch != null) punch.SetBaseline(Vector3.one * (SizeScale * (CapsLocked ? 1.2f : 1f)));
        }

        public void SetPhysicsMaterial(PhysicsMaterial2D material)
        {
            if (bodyCollider != null) bodyCollider.sharedMaterial = material;
        }

        /// <summary>End any shift and empty the meter (between waves).</summary>
        public void ResetShift()
        {
            ShiftMeter = 0f;
            _shiftFloor = 0f;
            _capsExtra = 0f;
            if (!IsShifted) return;
            IsShifted = CapsLocked = false;
            CapsBars = 0;
            RefreshScale();
            ApplyForm(character.lowerForm, silent: false);
        }

        /// <summary>Adds to the SHIFT meter (clamped to all its bars).</summary>
        public void FillShift(float amount) => ShiftMeter = Mathf.Clamp(ShiftMeter + amount, 0f, ShiftBars);

        /// <summary>
        /// The build bench (milestone 12): start a test from a clean slate — no pushes, slows, dash or stance carried over, the
        /// moveset fresh (bursts, the spiral, the O's charge), every timer of the weapon, daggers, combos, cursor, shadow and
        /// line back at its start — so the same build measures the same every time.
        /// </summary>
        public void BenchReset()
        {
            if (_dashActive) EndDash();
            _external = _knock = _lastExtra = _pull = Vector2.zero;
            _pullMax = 0f;
            _slowFactor = 1f;
            _slowUntil = float.MinValue;
            _stillFor = 0f;
            _stats.Locked = false;
            _dashSpent = 0;
            _dashBackAt = float.MinValue;
            _cutThisDash.Clear();
            _bowledThisDash.Clear();
            _bombHeldLast = _dashHeldLast = _shiftHeldLast = _shiftBlocked = false;
            _kills = 0;
            _capsExtra = 0f;
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }
            if (character != null)
            {
                _moveset?.Detach();
                _moveset = LetterMoveset.Create(character.moveset);
                _moveset.Attach(this);
            }
            if (_weapon != null) _weapon.BenchReset();
            if (_orbit != null) _orbit.BenchReset();
            if (_combos != null) _combos.BenchReset();
            if (_cursor != null) _cursor.BenchReset();
            if (_shadow != null) _shadow.BenchReset();
            if (_trail != null) _trail.BenchReset();
        }

        /// <summary>Put the letter at <paramref name="at"/> facing <paramref name="facingDegrees"/>, at rest (bench, sandbox).</summary>
        public void Teleport(Vector2 at, float facingDegrees)
        {
            transform.position = at;
            if (_rb != null)
            {
                _rb.position = at;
                _rb.linearVelocity = Vector2.zero;
                _rb.rotation = facingDegrees;
            }
            FacingDegrees = facingDegrees;
        }

        /// <summary>End any SHIFT and set the meter to <paramref name="meter"/> (the bench puts back what you had).</summary>
        public void RestoreShift(float meter)
        {
            ResetShift();
            FillShift(meter);
        }

        /// <summary>
        /// Spend the meter: go UPPERCASE until the top bar drains (the bars under it stay banked), with a ripple. Every bar
        /// full = CAPS LOCK (spends them all; longer and harder per extra bar). Returns false if already shifted or the
        /// meter is (nearly) empty.
        /// </summary>
        public bool ActivateShift()
        {
            if (IsShifted || ShiftMeter < MinMeterToShift || _damageable.IsDead) return false;
            int bars = ShiftBars;
            CapsLocked = ShiftRules.IsFull(ShiftMeter, bars);
            IsShifted = true;
            _capsExtra = 0f;
            _shiftedAt = Time.time;
            ShiftsActivated++;
            CapsBars = CapsLocked ? bars : 0;
            if (CapsLocked)
            {
                ShiftMeter = bars;
                _shiftFloor = 0f;
                // The whole meter drains over the CAPS duration (longer per extra bar): seconds per bar.
                _drainSeconds = character.capsLockSeconds * Mathf.Max(0.1f, _stats.CapsDurationMul) * ShiftRules.CapsDurationMul(bars) / bars;
            }
            else
            {
                _shiftFloor = ShiftRules.SpendFloor(ShiftMeter, MinMeterToShift);
                _drainSeconds = character.shiftSeconds * Mathf.Max(0.1f, _stats.ShiftDurationMul);
            }
            ApplyForm(character.upperForm, silent: false);
            RefreshScale();

            if (character.shiftRipple || _stats.RippleOnShift)
            {
                LastRipple = SpawnRipple(CapsLocked, 1f, 1f, _stats.RippleEchoes);
                FeelService.HitStop(CapsLocked ? 0.1f : 0.04f);
            }
            else if (CapsLocked) FeelService.HitStop(0.07f);
            if (CapsLocked)
            {
                FeelService.Pop((Vector2)transform.position + Vector2.up * 1.1f, "CAPS LOCK", Palette.Accent, 1.3f);
                FeelService.Ring(transform.position, 2.2f * SizeScale, Palette.Accent, 0.3f, 0.3f);
            }
            if (_stats.ShiftHeal > 0 && _damageable.Health != null)
            {
                int healed = _damageable.Health.Heal(_stats.ShiftHeal * (CapsLocked ? ShiftRules.CapsHealMul : 1));
                if (healed > 0)
                {
                    ShiftHealed += healed;
                    FeelService.Pop((Vector2)transform.position + Vector2.up * 0.8f, $"+{healed} HP", Palette.PowerUp, 0.75f);
                    FeelService.Burst(transform.position, Palette.PowerUp, 10, 5f);
                }
            }
            FeelService.Shake(CapsLocked ? 1f : 0.35f);
            AudioService.Play(SfxId.PowerUp, 1f, 0f);
            Shifted?.Invoke(CapsLocked);
            return true;
        }

        /// <summary>
        /// A shockwave from you: the SHIFT one (CAPS LOCK's is bigger, more so per extra bar) or a smaller one
        /// (<paramref name="damageScale"/>/<paramref name="radiusScale"/>, Paragraph's kill wave), with the run's shockwave
        /// upgrades: elements (Highlighter, Ice Caps), echoes, implode.
        /// </summary>
        private ShiftRipple SpawnRipple(bool caps, float damageScale, float radiusScale, int echoes)
        {
            int bars = ShiftBars;
            float radius = (caps ? character.capsRippleRadius * ShiftRules.CapsRadiusMul(bars) : character.rippleRadius)
                           * Mathf.Max(0.1f, _stats.RippleRadiusMul) * radiusScale;
            float exact = (caps ? character.capsRippleDamage * ShiftRules.CapsDamageMul(bars) : character.rippleDamage)
                          * _stats.RippleDamageMul * damageScale;
            int damage = Mathf.Max(1, Mathf.RoundToInt(exact));
            bool zero = _stats.Has(Combo.AbsoluteZero), heat = _stats.Has(Combo.HeatWave);
            Color color = caps ? Palette.Accent : Palette.PowerUp;
            if (heat) color = Color.Lerp(color, Palette.Burn, 0.75f);
            if (zero) color = Color.Lerp(color, Palette.Frozen, 0.8f);
            Dealer dealtBy = Dealers.Push(Dealer.Shockwave);
            ShiftRipple r = ShiftRipple.Spawn(transform.position, radius, damage, Team.Player, rippleSprite, color, ShiftRules.RippleSeconds, caps ? 26f : 18f);
            Dealers.Pop(dealtBy);
            ElementPayload e = ElementPayload.From(_stats);
            e = _stats.RippleElements ? e.Guaranteed() : e.WithoutChances();
            if (_stats.RippleChill > 0) e = e.WithExtraChill(_stats.RippleChill);
            e = ComboWaveElements(e);
            if (e.Any) r.SetElements(e);
            r.Implode = _stats.RippleImplode;
            r.Echoes = Mathf.Max(0, echoes);
            if (zero)
            {
                // Absolute Zero: a white-out of frost rolling off you.
                FeelService.Glow(transform.position, radius * 2.2f, new Color(Palette.Frozen.r, Palette.Frozen.g, Palette.Frozen.b, 0.55f), 0.4f, 3);
                FeelService.Burst(transform.position, Palette.Frozen, 24, 14f);
                AudioService.Play(SfxId.AbsoluteZero, 0.8f, 0.05f, 0.1f);
                AbsoluteZeroWaves++;
            }
            if (heat)
            {
                // Heat Wave: the ground burns where the wave ends.
                Vector2 c = transform.position;
                float ringRadius = radius;
                PlayerStats s = _stats;
                ComboEffects.After(0.4f, () => FireRing.Spawn(c, ringRadius, s, rippleSprite));
                FeelService.Burst(c, Palette.Burn, 16, 12f);
            }
            return r;
        }

        /// <summary>Shockwaves Absolute Zero froze over (tests).</summary>
        public int AbsoluteZeroWaves { get; private set; }

        /// <summary>
        /// The combos' say in what a shockwave (or bomb) carries: Absolute Zero freezes everything solid, Heat Wave sets it
        /// all alight, three times as hot.
        /// </summary>
        public ElementPayload ComboWaveElements(ElementPayload e)
        {
            if (_stats.Has(Combo.AbsoluteZero)) e = e.WithExtraChill(StatusRules.FreezeStacks);
            if (_stats.Has(Combo.HeatWave))
            {
                ElementPayload burn = FireRing.HeatWaveBurn(_stats);
                e.BurnChance = 1f;
                e.BurnDamage = burn.BurnDamage;
            }
            return e;
        }

        /// <summary>
        /// A number was deleted (GameLoop calls this): Run-On adds time to a SHIFT in progress, Paragraph counts kills toward
        /// its shockwave, Caps Forever keeps CAPS LOCK going and blasts where it died.
        /// </summary>
        public void NotifyKill(Vector2 at)
        {
            if (character == null || _damageable.IsDead) return;
            // Caps Forever (milestone 14: its signature only): in CAPS LOCK every kill bursts in gold. Run-On, its part, adds the time.
            if (CapsLocked && _stats.Has(Combo.CapsForever))
            {
                CapsBlasts++;
                ComboEffects.CapsBlast(at, _stats, rippleSprite);
            }
            if (IsShifted && _stats.ShiftOnKill > 0f && _drainSeconds > 0f)
            {
                float top = CapsLocked ? ShiftBars : _shiftFloor + 1f;
                float before = ShiftMeter;
                ShiftMeter = Mathf.Min(top, ShiftMeter + _stats.ShiftOnKill / _drainSeconds);
                if (ShiftMeter > before)
                {
                    ShiftExtensions++;
                    FeelService.Stream(at, ((Vector2)transform.position - at) * 2.5f, CapsLocked ? Palette.Accent : Palette.PowerUp, 3, 0.15f);
                }
            }
            if (_stats.RippleEveryKills > 0 && ++_kills % _stats.RippleEveryKills == 0)
            {
                KillRipples++;
                LastKillRipple = SpawnRipple(false, ShiftRules.KillRippleDamage, ShiftRules.KillRippleRadius, 0);
                FeelService.Shake(0.25f);
                AudioService.Play(SfxId.FormUp, 0.5f, 0.05f, 0.05f);
            }
        }

        /// <summary>
        /// Spend a bomb: every enemy shot on screen is erased, and a blast (8 damage in radius 7, scaled by the bomb
        /// upgrades) hits and shoves everything around you; a flash, a big shake, half a second of invulnerability.
        /// False (nothing happens) with no bombs, no control, or dead.
        /// </summary>
        public bool TryBomb()
        {
            if (!ControlsEnabled || character == null || _damageable.IsDead || _loadout == null || !_stats.BombsUnlocked || !_loadout.UseBomb()) return false;
            Vector2 at = transform.position;
            bool cash = _stats.Has(Combo.CashBomb);
            LastBombErased = 0;
            var cut = _stats.CutShots ? new System.Collections.Generic.List<Vector2>() : null;
            foreach (Projectile shot in new System.Collections.Generic.List<Projectile>(Projectile.Active))
            {
                if (shot == null || shot.Team == Team.Player || shot.Spent) continue;
                // Shift+4: every erased shot turns into a coin that flies to you.
                if (cash) FeelService.Stream(shot.transform.position, (at - (Vector2)shot.transform.position) * 2.2f, Palette.Coin, 1, 0.05f, 1.3f);
                if (cut != null && cut.Count < TypingRules.PasteMax) cut.Add(shot.transform.position);
                shot.Erase(Palette.Coin);
                LastBombErased++;
            }
            // Ctrl+X: a beat later, every shot it cut comes back as yours, homing on the numbers.
            if (cut != null && cut.Count > 0) ComboEffects.After(0.12f, () => PasteShots(cut));
            LastRedacted = _stats.Has(Combo.Redacted) ? Redact(at) : 0;
            Dealer dealtBy = Dealers.Push(Dealer.Bomb);
            LastBomb = ShiftRipple.Spawn(at, Loadout.BombRadiusFor(_stats), Loadout.BombDamageFor(_stats), Team.Player, rippleSprite,
                Palette.Accent, 0.42f, BombPush);
            Dealers.Pop(dealtBy);
            // A bomb carries every element you have, guaranteed (and the combos' frost or fire).
            ElementPayload elements = ComboWaveElements(ElementPayload.From(_stats).Guaranteed());
            if (elements.Any) LastBomb.SetElements(elements);
            if (_stats.LetterBombs > 0) ScatterLetterBombs(at, elements);
            // 2026-12-01 (playtest: "shockwave on shift and on bombs"): a bomb sends out your SHIFT shockwave too, with its cards.
            if (character.shiftRipple || _stats.RippleOnShift) LastRipple = SpawnRipple(false, 1f, 1f, _stats.RippleEchoes);
            _damageable.GrantInvulnerability(BombInvulnerability);
            FeelService.HitStop(0.06f);
            FeelService.Shake(1.3f);
            FeelService.Burst(at, Palette.Accent, 30, 13f);
            FeelService.Burst(at, Palette.Flash, 12, 8f);
            // A real light, not a grey wash: a hot glow swells over the blast (bloom picks it up), plus the HUD's glow pulse.
            float r = Loadout.BombRadiusFor(_stats);
            FeelService.Glow(at, r * 2.6f, new Color(1f, 0.93f, 0.7f, 0.95f), 0.55f, 3);
            FeelService.Glow(at, r * 1.1f, Palette.Flash, 0.3f, 20);
            if (punch != null) punch.Punch(0.55f);
            AudioService.Play(SfxId.Bomb, 1f, 0f);
            BombsUsed++;
            BombUsed?.Invoke(at);
            return true;
        }

        /// <summary>
        /// Where Letter Bomb's ring is centred: the bomb's spot, moved in from the walls just enough that a ring of
        /// <paramref name="reach"/> fits inside the arena (0.6 from each wall).
        /// </summary>
        public static Vector2 LetterBombMiddle(Vector2 at, float reach)
        {
            EnemySpawner arena = EnemySpawner.Current;
            if (arena == null) return at;
            Rect b = arena.Bounds;
            float inset = reach + 0.6f;
            float x = b.width > 2f * inset ? Mathf.Clamp(at.x, b.xMin + inset, b.xMax - inset) : b.center.x;
            float y = b.height > 2f * inset ? Mathf.Clamp(at.y, b.yMin + inset, b.yMax - inset) : b.center.y;
            return new Vector2(x, y);
        }

        /// <summary>Letter bombs scattered by bombs this run (tests), and the spots the last ones went off.</summary>
        public int LetterBombsDropped { get; private set; }
        public System.Collections.Generic.List<Vector2> LastLetterBombs { get; } = new System.Collections.Generic.List<Vector2>();

        /// <summary>
        /// Letter Bomb (milestone 14): the bomb throws out <see cref="PlayerStats.LetterBombs"/> smaller ones, evenly round you
        /// at two distances, that land a beat later and go off one after another (half a bomb's damage each, in a smaller ring).
        /// </summary>
        private void ScatterLetterBombs(Vector2 at, ElementPayload elements)
        {
            int n = Mathf.Min(12, _stats.LetterBombs);
            float bombR = Loadout.BombRadiusFor(_stats);
            int dmg = Mathf.Max(2, Mathf.RoundToInt(Loadout.BombDamageFor(_stats) * LetterBombDamage));
            float spin = UnityEngine.Random.value * 360f;
            LastLetterBombs.Clear();
            // Milestone 16: near a wall the spots used to be clamped onto it and bunched up. Now the whole ring keeps its shape:
            // its middle moves in from the walls just enough for every spot to land inside.
            Vector2 middle = LetterBombMiddle(at, bombR * 1.05f);
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = AimMath.UpFromAngle(spin + i * 360f / n);
                float dist = bombR * (i % 2 == 0 ? 0.75f : 1.05f);
                Vector2 spot = middle + dir * dist;
                LastLetterBombs.Add(spot);
                LetterBombsDropped++;
                FeelService.Stream(at, (spot - at) * 3.2f, Palette.Accent, 2, 0.05f, 1.2f);
                Sprite ring = rippleSprite;
                ComboEffects.After(LetterBombDelay + 0.05f * i, () =>
                {
                    Dealer was = Dealers.Push(Dealer.Bomb);
                    ShiftRipple r = ShiftRipple.Spawn(spot, LetterBombRadius, dmg, Team.Player, ring, Palette.Accent, 0.28f, BombPush * 0.45f);
                    Dealers.Pop(was);
                    if (elements.Any) r.SetElements(elements);
                    FeelService.Glow(spot, LetterBombRadius * 1.8f, new Color(1f, 0.9f, 0.6f, 0.7f), 0.22f);
                    FeelService.Burst(spot, Palette.Accent, 10, 8f);
                    FeelService.Shake(0.25f);
                    AudioService.Play(SfxId.Explode, 0.4f, 0.12f, 0.05f);
                });
            }
        }

        /// <summary>Letter Bomb's little bombs: how long after the bomb they land, their ring and their share of a bomb's damage.</summary>
        public const float LetterBombDelay = 0.32f, LetterBombRadius = 2.4f, LetterBombDamage = 0.5f;

        /// <summary>
        /// Sparks from the body (letters without a gun: the O's launch ring, its wall-bounce spray): <paramref name="count"/>
        /// shots fanned across <paramref name="spreadDegrees"/> along <paramref name="direction"/>, with the run's shot
        /// modifiers. Skipped past the player-shot cap. Returns how many flew.
        /// </summary>
        public int FireSparks(Vector2 direction, int count, float spreadDegrees)
        {
            if (sparkWeapon == null || count <= 0 || _weapon == null || Projectile.PlayerShotsFull) return 0;
            ShotStats s = _weapon.ShotFor(sparkWeapon);
            s.Count = count;
            s.SpreadDegrees = spreadDegrees;
            s.Burst = 1;
            _weapon.FireVolley(sparkWeapon, transform.position, direction, s, null, record: false);
            SparksFired += count;
            return count;
        }

        // ---------- Milestone 10: Space Bar, Toggle Case, Dead Key, Scroll Lock, Ctrl+X, Redacted, Cut & Paste ----------

        /// <summary>
        /// Space Bar: dash <see cref="TypingRules.DashDistance"/> where you're heading (or facing), untouchable and straight
        /// through numbers; recharges in <see cref="TypingRules.DashCooldown"/>. Cut &amp; Paste: numbers it passes are cut for
        /// 5x a hit and a ring of your shots pastes out where it ends. False if not owned, recharging, or the O is mid-launch.
        /// </summary>
        public bool TryDash()
        {
            if (!ControlsEnabled || character == null || _damageable.IsDead || _stats.DashLevel <= 0) return false;
            if (_dashActive || DashesLeft <= 0 || (_moveset != null && _moveset.DamageImmune)) return false;
            _dashDir = TypingRules.DashDirection(_input != null ? _input.Move : Vector2.zero, Facing);
            _dashFrom = _dashLast = _rb.position;
            _dashActive = true;
            float length = TypingRules.DashSecondsFor(_stats.EmDash);
            _dashUntil = Time.time + length;
            // En Dash: each dash recharges on its own, one after another.
            if (_dashSpent == 0) _dashBackAt = Time.time + TypingRules.DashCooldown(_stats.DashLevel);
            _dashSpent++;
            _damageable.GrantInvulnerability(length + TypingRules.DashGrace);
            _cutThisDash.Clear();
            _bowledThisDash.Clear();
            IgnoreNumbers(true);
            Dashes++;
            // Morse Code: the dash taps out dot, dot, DASH along your aim.
            if (_stats.Has(Combo.MorseCode) && _moveset is ShooterMoveset shooter) shooter.Patterns.StartMorse(CurrentWeapon);
            _nextAfterimage = 0f;
            FeelService.Stream(_rb.position, -_dashDir * 7f, CurrentForm.color, 6, 0.25f);
            FeelService.Ring(_rb.position, 0.75f * SizeScale, Palette.Flash, 0.14f, 0.4f);
            AudioService.Play(SfxId.SpaceDash, 0.6f, 0.08f, 0.05f);
            if (punch != null) punch.Punch(0.18f);
            return true;
        }

        /// <summary>Spent dashes come back one at a time, a cooldown apart (En Dash).</summary>
        private void RechargeDashes()
        {
            if (_dashSpent <= 0) return;
            float cd = Mathf.Max(0.01f, TypingRules.DashCooldown(_stats.DashLevel));
            while (_dashSpent > 0 && Time.time >= _dashBackAt)
            {
                _dashSpent--;
                _dashBackAt += cd;
            }
            if (_dashSpent > MaxDashes) _dashSpent = MaxDashes;
        }

        /// <summary>One physics step of a dash: afterimages, Em Dash's bowling and Cut &amp; Paste's cut along the way.</summary>
        private void DashStep()
        {
            Vector2 now = _rb.position;
            if (Time.time >= _nextAfterimage)
            {
                _nextAfterimage = Time.time + 0.035f;
                StartCoroutine(Afterimage(now, FacingDegrees));
            }
            if (_stats.EmDash > 0) Bowl(_dashLast, now);
            if (_stats.Has(Combo.CutAndPaste)) Cut(_dashLast, now);
            _dashLast = now;
        }

        /// <summary>
        /// Em Dash: every number near the dash's path is bowled aside, flung off it to the side it was on and a little ahead, and
        /// takes <see cref="TypingRules.EmDashHits"/> of your hits.
        /// </summary>
        private void Bowl(Vector2 from, Vector2 to)
        {
            int level = _stats.EmDash;
            float exact = DamageMath.Scale(CutBaseDamage, _stats) * TypingRules.EmDashHits(level);
            float shove = TypingRules.EmDashShove(level);
            bool any = false;
            foreach (EnemyController e in new System.Collections.Generic.List<EnemyController>(EnemyController.Active))
            {
                if (e == null || !e.IsAlive || _bowledThisDash.Contains(e)) continue;
                float reach = TypingRules.EmDashReach * SizeScale + 0.4f * Mathf.Max(1f, e.transform.lossyScale.x);
                if (Geometry2D.DistanceToSegment(e.Body.position, from, to) > reach) continue;
                _bowledThisDash.Add(e);
                Vector2 p = e.Body.position;
                Vector2 fling = TypingRules.EmDashFling(_dashDir, p - to);
                if (!e.IsBoss) e.Shove(fling * (e.KnockbackSpeed + shove)); // Σ takes the hits, but doesn't budge
                Dealer was = Dealers.Push(Dealer.Dash);
                Blast.PlayerHit(e.Damageable, DamageMath.Roll(exact, UnityEngine.Random.value), _stats, fling, out _, out _);
                Dealers.Pop(was);
                Bowled++;
                any = true;
                FeelService.Burst(p, CurrentForm.color, 7, 9f);
                FeelService.Stream(p, fling * 9f, Palette.Flash, 3, 0.05f);
                FeelService.Ring(p, 0.55f, CurrentForm.color, 0.12f, 0.3f);
            }
            if (!any) return;
            FeelService.Shake(0.22f);
            FeelService.HitStop(0.02f);
            AudioService.Play(SfxId.Wreck, 0.45f, 0.1f, 0.06f);
        }

        private void EndDash()
        {
            _dashActive = false;
            IgnoreNumbers(false);
            Vector2 at = _rb.position;
            if (_stats.Has(Combo.CutAndPaste)) Paste(at);
        }

        private void IgnoreNumbers(bool ignore)
        {
            if (bodyCollider == null) return;
            if (ignore)
            {
                foreach (EnemyController e in EnemyController.Active)
                {
                    if (e == null) continue;
                    foreach (Collider2D c in e.GetComponents<Collider2D>())
                    {
                        Physics2D.IgnoreCollision(bodyCollider, c, true);
                        _dashIgnored.Add(c);
                    }
                }
                return;
            }
            foreach (Collider2D c in _dashIgnored)
                if (c != null) Physics2D.IgnoreCollision(bodyCollider, c, false);
            _dashIgnored.Clear();
        }

        private IEnumerator Afterimage(Vector2 at, float facing)
        {
            var go = new GameObject("DashGhost");
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, facing));
            go.transform.localScale = glyph.transform.lossyScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = glyph.sprite;
            sr.sortingOrder = glyph.sortingOrder - 1;
            Color c = _stats.Has(Combo.CutAndPaste) ? Palette.Combo : CurrentForm.color;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.22f)
            {
                sr.color = new Color(c.r, c.g, c.b, 0.5f * (1f - t));
                yield return null;
            }
            Destroy(go);
        }

        /// <summary>Cut &amp; Paste: every number the dash passes takes <see cref="TypingRules.CutDamageMul"/>x a hit.</summary>
        private void Cut(Vector2 from, Vector2 to)
        {
            float exact = DamageMath.Scale(CutBaseDamage, _stats) * TypingRules.CutDamageMul;
            foreach (EnemyController e in new System.Collections.Generic.List<EnemyController>(EnemyController.Active))
            {
                if (e == null || !e.IsAlive || _cutThisDash.Contains(e)) continue;
                float reach = TypingRules.CutWidth + 0.4f * Mathf.Max(1f, e.transform.lossyScale.x);
                if (Geometry2D.DistanceToSegment(e.Body.position, from, to) > reach) continue;
                _cutThisDash.Add(e);
                Dealer was = Dealers.Push(Dealer.Combo);
                bool cut = Blast.PlayerHit(e.Damageable, DamageMath.Roll(exact, UnityEngine.Random.value), _stats, _dashDir, out _, out _);
                Dealers.Pop(was);
                if (!cut) continue;
                Cuts++;
                Vector2 p = e.Body.position;
                Vector2 side = new Vector2(-_dashDir.y, _dashDir.x) * 0.7f;
                FeelService.Lightning(p - side, p + side, Palette.Combo, Palette.Flash, 0.18f, 0.09f);
                FeelService.Burst(p, Palette.Combo, 8, 8f);
            }
        }

        /// <summary>The weapon's hit a dash cuts with (the O: half its ram).</summary>
        private float CutBaseDamage => CurrentWeapon != null ? CurrentWeapon.damage : CurrentForm != null ? CurrentForm.ramDamage * 0.5f : 1f;

        /// <summary>Cut &amp; Paste: the dash's slash, then a ring of your shots pastes out where it ends.</summary>
        private void Paste(Vector2 at)
        {
            PastedRings++;
            ComboEffects.CutPasteRings++;
            int n = Mathf.Min(24, TypingRules.PasteRingShots + Mathf.Max(0, _stats.ExtraProjectiles));
            float spread = 360f * (n - 1) / n;
            WeaponDefinition def = CurrentWeapon;
            if (def != null && _weapon != null && !Projectile.PlayerShotsFull)
            {
                ShotStats s = _weapon.ShotFor(def);
                s.Count = n;
                s.SpreadDegrees = spread;
                s.Burst = 1;
                Dealer was = Dealers.Push(Dealer.Combo);
                _weapon.FireVolley(def, at, _dashDir, s, null, record: false);
                Dealers.Pop(was);
            }
            else
            {
                Dealer was = Dealers.Push(Dealer.Combo);
                FireSparks(_dashDir, n, spread);
                Dealers.Pop(was);
            }
            FeelService.Lightning(_dashFrom, at, Palette.Combo, Palette.Flash, 0.25f, 0.14f);
            FeelService.Ring(at, 2.4f, Palette.Combo, 0.25f, 0.2f);
            FeelService.Glow(at, 3.5f, new Color(Palette.Combo.r, Palette.Combo.g, Palette.Combo.b, 0.55f), 0.2f);
            FeelService.Shake(0.35f);
            FeelService.HitStop(0.03f);
            AudioService.Play(SfxId.CutPaste, 0.7f, 0.06f, 0.05f);
        }

        /// <summary>Toggle Case: drop out of a SHIFT (or CAPS LOCK) early and keep what's left of it, less a quarter bar.</summary>
        public bool ToggleOff()
        {
            if (!IsShifted || !_stats.ToggleCase || character == null) return false;
            ShiftMeter = TypingRules.ToggleOff(ShiftMeter, CapsLocked ? 0f : _shiftFloor);
            _shiftFloor = 0f;
            _capsExtra = 0f;
            IsShifted = CapsLocked = false;
            CapsBars = 0;
            _shiftBlocked = true; // the press that dropped you doesn't shift you again: let go first
            Toggles++;
            RefreshScale();
            ApplyForm(character.lowerForm, silent: false);
            FeelService.Pop((Vector2)transform.position + Vector2.up * 0.8f, "aA", Palette.PowerUp, 0.75f);
            FeelService.Ring(transform.position, 0.9f * SizeScale, Palette.PowerUp, 0.18f, 0.6f);
            AudioService.Play(SfxId.ToggleCase, 0.6f, 0.05f, 0.05f);
            return true;
        }

        /// <summary>Dead Key: a lethal hit spends a full SHIFT bar instead (see <see cref="Damageable.CheatDeath"/>).</summary>
        private bool TryDeadKey()
        {
            if (!TypingRules.CanCheatDeath(_stats.DeadKey, ShiftMeter)) return false;
            ShiftMeter = Mathf.Max(0f, ShiftMeter - TypingRules.DeadKeyCost);
            if (_shiftFloor > ShiftMeter) _shiftFloor = ShiftMeter;
            _damageable.GrantInvulnerability(TypingRules.DeadKeyGrace);
            DeadKeySaves++;
            return true;
        }

        private void OnSaved(DamageInfo info)
        {
            Vector2 at = transform.position;
            LastRipple = SpawnRipple(false, 1f, 1f, 0);
            FeelService.Pop(at + Vector2.up * 1.1f, "DEAD KEY", Palette.Accent, 1.5f);
            FeelService.Glow(at, 7f, new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.7f), 0.45f, 3);
            FeelService.Burst(at, Palette.Accent, 24, 10f);
            FeelService.Shake(1f);
            FeelService.SlowMo(0.3f, 0.25f, 0.35f);
            AudioService.Play(SfxId.DeadKey, 1f, 0f);
            DeadKeyUsed?.Invoke();
        }

        /// <summary>Scroll Lock: stand still long enough and you lock in (the shots read <see cref="PlayerStats.Locked"/>).</summary>
        private void TrackStillness()
        {
            bool still = ControlsEnabled && _input != null && _input.Move.magnitude < TypingRules.StillSpeed && !_dashActive;
            _stillFor = still ? _stillFor + Time.deltaTime : 0f;
            bool locked = _stats.ScrollLock && _stillFor >= TypingRules.LockAfter;
            if (locked != _stats.Locked)
            {
                _stats.Locked = locked;
                if (locked)
                {
                    FeelService.Ring(transform.position, 1.1f * SizeScale, Palette.Accent, 0.18f, 0.9f);
                    AudioService.Play(SfxId.ScrollLock, 0.45f, 0.05f, 0.1f);
                    _nextLockPulse = Time.time + 0.5f;
                }
            }
            if (locked && Time.time >= _nextLockPulse)
            {
                _nextLockPulse = Time.time + 0.5f;
                FeelService.Ring(transform.position, 0.95f * SizeScale, new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.45f), 0.3f, 0.85f);
            }
        }

        /// <summary>Ctrl+X: every shot a bomb cut comes back as one of yours, homing on the nearest number.</summary>
        private void PasteShots(System.Collections.Generic.List<Vector2> from)
        {
            if (_damageable.IsDead || _weapon == null) return;
            WeaponDefinition def = CurrentWeapon != null ? CurrentWeapon : sparkWeapon;
            if (def == null) return;
            ShotStats s = _weapon.ShotFor(def);
            s.Count = 1;
            s.SpreadDegrees = 0f;
            s.Burst = 1;
            s.Damage *= TypingRules.PasteDamageMul;
            s.Homing += TypingRules.PasteHoming;
            s.Lifetime = Mathf.Max(s.Lifetime, 1.4f);
            int pasted = 0;
            foreach (Vector2 p in from)
            {
                if (Projectile.PlayerShotsFull) break;
                EnemyController target = TextCursor.NearestNumber(p, 40f);
                Vector2 dir = target != null ? (target.Body.position - p) : (p - (Vector2)transform.position);
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector2.up;
                _weapon.FireVolley(def, p, dir, s, null, record: false);
                FeelService.Burst(p, Palette.Player, 2, 4f);
                pasted++;
            }
            ShotsPasted += pasted;
            if (pasted > 0)
            {
                FeelService.Pop((Vector2)transform.position + Vector2.up * 1f, $"^V x{pasted}", Palette.Player, 0.9f);
                AudioService.Play(SfxId.Paste, 0.6f, 0.05f, 0.05f);
            }
        }

        /// <summary>Redacted: a bomb blacks out every number on the field. Returns how many.</summary>
        private int Redact(Vector2 at)
        {
            int n = 0;
            foreach (EnemyController e in new System.Collections.Generic.List<EnemyController>(EnemyController.Active))
            {
                if (e == null || !e.IsAlive) continue;
                e.Redact(TypingRules.RedactSeconds, pixelSprite);
                n++;
            }
            ComboEffects.Redactions += n;
            FeelService.Pop(at + Vector2.up * 1.6f, "REDACTED", Palette.Combo, 2.2f);
            AudioService.Play(SfxId.Redacted, 0.9f, 0f);
            return n;
        }

        /// <summary>Keys that stretched a CAPS LOCK (Shift Lock).</summary>
        public int CapsExtensions { get; private set; }
        /// <summary>Gold kill blasts in CAPS LOCK (Caps Forever).</summary>
        public int CapsBlasts { get; private set; }

        /// <summary>Shift Lock: bank CAPS LOCK seconds (the meter holds still until they're used up).</summary>
        private void AddCapsTime(float seconds)
        {
            _capsExtra = Mathf.Min(MaxCapsExtra, _capsExtra + Mathf.Max(0f, seconds));
            CapsExtensions++;
        }

        public bool TryCollectPowerUp(PowerUp powerUp)
        {
            // While SHIFTed you can't top up: the key stays on the field (for the numbers to fight over).
            if (!CanCollectPowerUps) return false;
            if (CapsKeysCount)
            {
                // Shift Lock: a key in CAPS LOCK is more CAPS LOCK.
                PowerUpsCollected++;
                float add = _stats.CapsKeySeconds;
                AddCapsTime(add);
                FeelService.Pop((Vector2)transform.position + Vector2.up * 0.9f, $"+{add:0.0#}s CAPS", Palette.Accent, 0.75f);
                FeelService.Burst(transform.position, Palette.PowerUp, 10, 6f);
                FeelService.Ring(transform.position, 0.9f * SizeScale, Palette.Accent, 0.16f, 0.35f);
                AudioService.Play(SfxId.PowerUp, 0.55f, 0.05f);
                if (punch != null) punch.Punch(0.2f);
                return true;
            }
            PowerUpsCollected++;
            FillShift(character.shiftPerPickup * Mathf.Max(0f, _stats.ShiftGainMul));
            AudioService.Play(SfxId.Coin, 0.8f, 0.05f);
            if (punch != null) punch.Punch(0.15f);
            return true;
        }

        /// <summary>Added to this physics step's velocity, then cleared (call every FixedUpdate to keep pulling).</summary>
        public void AddExternalVelocity(Vector2 velocity) => _external += velocity;

        /// <summary>
        /// A pull toward something (the @). Several pulls don't simply stack: the total is capped at 1.25× the strongest.
        /// Call every FixedUpdate to keep pulling.
        /// </summary>
        public void AddPull(Vector2 velocity)
        {
            velocity *= DefenseRules.PullScale(_stats); // Baseline
            _pull += velocity;
            _pullMax = Mathf.Max(_pullMax, velocity.magnitude);
        }

        public float LastPullSpeed { get; private set; }

        /// <summary>A shove that decays over a few tenths of a second.</summary>
        public void Knockback(Vector2 velocity) => _knock = velocity;

        /// <summary>
        /// Multiplies move speed by <paramref name="factor"/> for <paramref name="seconds"/> (frost). Slows refresh, they never
        /// multiply: a new one sets the slow and restarts the clock.
        /// </summary>
        public void ApplySlow(float factor, float seconds)
        {
            _slowFactor = Mathf.Clamp01(factor);
            _slowUntil = Mathf.Max(_slowUntil, Time.time + Mathf.Max(0f, seconds));
        }

        /// <summary>The current slow on you (1 = none).</summary>
        public float SlowFactor => Time.time < _slowUntil ? _slowFactor : 1f;
        /// <summary>Seconds left on the current slow.</summary>
        public float SlowSecondsLeft => Mathf.Max(0f, _slowUntil - Time.time);

        /// <summary>Hits from frost numbers that chilled you, and ones Antifreeze shrugged off (tests).</summary>
        public int FrostHits { get; private set; }
        public int FrostShrugged { get; private set; }
        public FrostOverlay FrostOverlay => _frost;

        /// <summary>
        /// A frost number's hit: you're chilled (move speed x <paramref name="factor"/> for <paramref name="seconds"/>) and frost
        /// creeps over your letter. Antifreeze: nothing. Returns true if it slowed you.
        /// </summary>
        public bool ApplyFrost(float factor, float seconds)
        {
            if (_damageable.IsDead) return false;
            if (_stats.FrostImmune)
            {
                FrostShrugged++;
                FeelService.Burst(transform.position, Palette.AffixFrost, 4, 4f);
                if (FrostShrugged % 4 == 1) FeelService.Pop((Vector2)transform.position + Vector2.up * 0.8f, "ANTIFREEZE", Palette.AffixFrost, 0.55f);
                return false;
            }
            ApplySlow(factor, seconds);
            FrostHits++;
            if (_frost != null) _frost.Hit();
            AudioService.Play(SfxId.FrostHit, 0.55f, 0.08f, 0.05f);
            return true;
        }

        private void Update()
        {
            if (character == null) return;

            if (IsShifted)
            {
                // Caps Forever's banked seconds go first; the meter holds still meanwhile.
                if (CapsLocked && _capsExtra > 0f) _capsExtra = Mathf.Max(0f, _capsExtra - Time.deltaTime);
                else ShiftMeter = Mathf.Max(_shiftFloor, ShiftMeter - Time.deltaTime / _drainSeconds);
                if (ShiftMeter <= _shiftFloor + 1e-5f)
                {
                    ShiftMeter = _shiftFloor;
                    IsShifted = CapsLocked = false;
                    CapsBars = 0;
                    RefreshScale();
                    ApplyForm(character.lowerForm, silent: false);
                }
                else if (!_damageable.IsDead)
                {
                    Color c = CapsLocked
                        ? Color.Lerp(CurrentForm.capsColor, Palette.Flash, 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.time * 12f)))
                        : CurrentForm.color;
                    c.a = UpperTimeRemaining < WarnBeforeExpiry ? 0.45f + 0.55f * Mathf.PingPong(Time.time * 6f, 1f) : 1f;
                    glyph.color = c;
                }
            }

            // Track the bomb, dash and SHIFT buttons even while controls are off, so a key held through a screen doesn't fire
            // on return.
            bool bombHeld = _input != null && _input.BombHeld;
            bool bombPressed = bombHeld && !_bombHeldLast;
            _bombHeldLast = bombHeld;
            bool dashHeld = _input != null && _input.DashHeld;
            bool dashPressed = dashHeld && !_dashHeldLast;
            _dashHeldLast = dashHeld;
            bool shiftHeld = _input != null && _input.ShiftHeld;
            bool shiftPressed = shiftHeld && !_shiftHeldLast;
            _shiftHeldLast = shiftHeld;
            TrackStillness();

            if (!ControlsEnabled || _input == null) return;
            if (bombPressed) TryBomb();
            TickShieldRegen();
            if (dashPressed) TryDash();
            if (!shiftHeld) _shiftBlocked = false;
            // Toggle Case: a fresh press while SHIFTed drops you back early (not the press that shifted you).
            if (shiftPressed && IsShifted && _stats.ToggleCase && Time.time - _shiftedAt > 0.15f) ToggleOff();
            // A press, not a hold (2026-11-30): a held key (or a Caps Lock left on) must not spend the meter the moment a
            // SHIFT key is picked up.
            else if (shiftPressed && !IsShifted && !_shiftBlocked) ActivateShift();
            _moveset.Tick(_input, Time.deltaTime);
        }

        private void FixedUpdate()
        {
            // The moveset sees its own momentum (last step's pushes removed); pushes are layered on top. A dash overrides it.
            Vector2 own;
            if (_dashActive)
            {
                DashStep();
                own = _dashDir * TypingRules.DashSpeed;
                if (Time.time >= _dashUntil || !ControlsEnabled)
                {
                    EndDash();
                    own = _dashDir * (CurrentForm != null ? CurrentForm.moveSpeed * SpeedMultiplier : 5f);
                }
            }
            else own = _moveset.Velocity(_input, _rb.linearVelocity - _lastExtra, Time.fixedDeltaTime, ControlsEnabled);
            Vector2 pull = Vector2.ClampMagnitude(_pull, _pullMax * 1.25f);
            LastPullSpeed = pull.magnitude;
            _pull = Vector2.zero;
            _pullMax = 0f;
            _lastExtra = _external + _knock + pull;
            _rb.linearVelocity = own + _lastExtra;
            _external = Vector2.zero;
            _knock = Vector2.MoveTowards(_knock, Vector2.zero, 40f * Time.fixedDeltaTime);
            _rb.angularVelocity = 0f;
            _rb.MoveRotation(FacingDegrees);
        }

        private void OnCollisionEnter2D(Collision2D collision) => _moveset?.OnCollision(collision);

        private void ApplyForm(LetterForm form, bool silent)
        {
            if (form == null) return;
            bool goingUp = character != null && form == character.upperForm;
            CurrentForm = form;
            glyph.sprite = form.sprite;
            glyph.color = form.color;
            if (bodyCollider != null) bodyCollider.radius = form.colliderRadius * SizeScale;

            if (!silent)
            {
                if (punch != null) punch.Punch(goingUp ? 0.45f : -0.15f);
                AudioService.Play(goingUp ? SfxId.FormUp : SfxId.FormDown, 0.6f, 0.02f);
            }
            FormChanged?.Invoke(form);
        }

        private void OnFired(WeaponDefinition def)
        {
            if (punch != null) punch.Punch(-def.recoil);
        }

        private void OnDamaged(DamageInfo info)
        {
            AudioService.Play(SfxId.PlayerHurt);
            // 100-point HP (milestone 11): every hit says what it cost, and a big one shakes harder.
            float share = _damageable.Health != null && _damageable.Health.Max > 0 ? (float)info.Amount / _damageable.Health.Max : 0.1f;
            FeelService.Pop((Vector2)transform.position + Vector2.up * 0.85f, $"-{info.Amount}", Palette.Danger, Mathf.Lerp(0.55f, 0.95f, Mathf.Clamp01(share * 4f)));
            FeelService.Shake(Mathf.Lerp(0.3f, 0.7f, Mathf.Clamp01(share * 4f)));
            FeelService.Burst(transform.position, CurrentForm.color, 6, 4f);
            if (_blink != null) StopCoroutine(_blink);
            if (!_damageable.IsDead) _blink = StartCoroutine(Blink(character.hurtInvulnerability));
        }

        private float _shieldBackAt = float.MaxValue;
        /// <summary>Shields grown back by Reprint this run.</summary>
        public int ShieldsRegrown { get; private set; }

        /// <summary>Reprint: one spent shield back at a time, up to the shields you start a wave with (at least one).</summary>
        private void TickShieldRegen()
        {
            if (_stats.ShieldRegenSeconds <= 0f || _loadout == null) { _shieldBackAt = float.MaxValue; return; }
            int upTo = Mathf.Max(1, _stats.ShieldCharges);
            if (_loadout.Shields >= upTo) { _shieldBackAt = float.MaxValue; return; }
            if (_shieldBackAt == float.MaxValue) _shieldBackAt = Time.time + _stats.ShieldRegenSeconds;
            if (Time.time < _shieldBackAt) return;
            _shieldBackAt = float.MaxValue;
            if (_loadout.AddShields(1, _stats) > 0)
            {
                ShieldsRegrown++;
                AudioService.Play(SfxId.UiClick, 0.5f, 0.05f);
                FeelService.Ring(transform.position, 1.4f * SizeScale, Palette.Text, 0.25f, 0.25f);
            }
        }

        private void OnBlocked(DamageInfo info)
        {
            ShieldsBroken++;
            AudioService.Play(SfxId.ShieldBreak, 0.9f, 0.05f);
            FeelService.Shake(0.3f);
            if (_shieldRing != null) _shieldRing.Break();
            if (punch != null) punch.Punch(0.25f);
            if (_blink != null) StopCoroutine(_blink);
            float grace = Mathf.Max(character.hurtInvulnerability, DefenseRules.ShieldGrace(_stats));
            _damageable.GrantInvulnerability(grace);
            _blink = StartCoroutine(Blink(grace));
            // Reprint: the shield starts growing back. Embossed: it goes with your shockwave.
            if (_stats.ShieldRegenSeconds > 0f && _shieldBackAt == float.MaxValue) _shieldBackAt = Time.time + _stats.ShieldRegenSeconds;
            if (_stats.RippleOnShield) LastRipple = SpawnRipple(false, 1f, 1f, _stats.RippleEchoes);
            // Thorn Shell: the shield doesn't just break, it explodes.
            if (_stats.Has(Combo.ThornShell)) ComboEffects.ThornBurst(transform.position, _stats, rippleSprite);
            ShieldBlocked?.Invoke();
        }

        /// <summary>Invisible Ink: the hit missed. A ghostly flicker and a "DODGE".</summary>
        private void OnDodged(DamageInfo info)
        {
            Dodges++;
            FeelService.Pop((Vector2)transform.position + Vector2.up * 0.75f, "DODGE", Palette.Text, 0.7f);
            FeelService.Burst(transform.position, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.6f), 6, 5f);
            AudioService.Play(SfxId.Dodge, 0.6f, 0.08f, 0.05f);
            if (_blink != null) StopCoroutine(_blink);
            _blink = StartCoroutine(Blink(DefenseRules.DodgeGrace));
        }

        /// <summary>A resistance ate the whole hit.</summary>
        private void OnResisted(DamageInfo info)
        {
            ResistedHits++;
            FeelService.Pop((Vector2)transform.position + Vector2.up * 0.75f, "RESIST", Palette.Shield, 0.6f);
            FeelService.Burst(transform.position, Palette.Shield, 4, 4f);
            AudioService.Play(SfxId.Hit, 0.3f, 0.1f, 0.05f);
            if (_blink != null) StopCoroutine(_blink);
            _blink = StartCoroutine(Blink(Mathf.Min(0.4f, character.hurtInvulnerability)));
        }

        /// <summary>Your armour turned a small hit aside: steel sparks, a clank and "GLANCE".</summary>
        private void OnGlanced(DamageInfo info)
        {
            GlancedHits++;
            FeelService.Pop((Vector2)transform.position + Vector2.up * 0.75f, "GLANCE", Palette.AffixArmored, 0.6f);
            FeelService.Burst(transform.position, Palette.AffixArmored, 5, 5f);
            AudioService.Play(SfxId.Clank, 0.4f, 0.1f, 0.05f);
            if (_blink != null) StopCoroutine(_blink);
            _blink = StartCoroutine(Blink(Mathf.Min(0.4f, character.hurtInvulnerability)));
        }

        private void OnDied(Damageable _)
        {
            ControlsEnabled = false;
            FeelService.Burst(transform.position, CurrentForm.color, 24, 8f);
            FeelService.Shake(0.8f);
            LetterBreak.Spawn(glyph);
            var c = glyph.color;
            glyph.color = new Color(c.r, c.g, c.b, 0.15f);
            Died?.Invoke();
        }

        private IEnumerator Blink(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                glyph.enabled = !glyph.enabled;
                yield return new WaitForSeconds(0.07f);
            }
            glyph.enabled = true;
            _blink = null;
        }
    }
}
