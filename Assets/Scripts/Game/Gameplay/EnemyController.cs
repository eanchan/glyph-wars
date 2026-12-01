using System;
using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Core.Movement;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// A number enemy. As a plain DIGIT it forages for SHIFT keys and ignores you. Grabbing one shifts it into its
    /// SYMBOL (1→!, 2→@ … 9→(, 0→)) — tougher, red, hunting you, with a <see cref="SymbolAbility"/> for its power.
    /// HP and ability strength scale with the wave (<see cref="Power"/>). Damage shows on an HP bar.
    /// Its <see cref="StatusEffects"/> (burn, chill/freeze, shock, poison) slow it (<see cref="Tempo"/>), stop it while frozen
    /// or stunned, and make it take more damage while poisoned; the run's enemy-side upgrades (slower numbers, fumbled
    /// keys, bonus damage vs symbols) are read from the player's stats at the moment of use.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Damageable), typeof(Weapon))]
    public sealed class EnemyController : MonoBehaviour, IPowerUpCollector
    {
        [SerializeField] private GlyphSet glyphs;
        [SerializeField] private SpriteRenderer glyph;
        [SerializeField] private ScalePunch punch;
        [SerializeField] private SpriteRenderer hpBar;
        [SerializeField] private WeaponDefinition pellet;
        [Tooltip("Deep endless: the Heavy affix's shot (your shots can't cancel it).")]
        [SerializeField] private WeaponDefinition heavyShot;
        [Tooltip("The boss Σ's signature shot: a spinning + (it adds up), in its phase colour.")]
        [SerializeField] private WeaponDefinition sigmaShot;
        [SerializeField] private WeaponDefinition cent;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Sprite ringSprite;
        [SerializeField] private Sprite swirlSprite;
        [SerializeField] private Sprite dotSprite;
        [SerializeField, Min(0f)] private float speed = 1.5f;
        [Tooltip("How far a digit can sense a SHIFT key.")]
        [SerializeField, Min(0f)] private float senseRadius = 6f;
        // On your 100-point HP (milestone 11): a digit's bump, a symbol's (were 1 and 2, serialized on the prefab).
        private int contactDamage = PlayerHp.DigitTouch;
        private const int symbolContactDamage = PlayerHp.SymbolTouch;
        [SerializeField, Min(0f)] private float knockback = 5f;

        private Rigidbody2D _rb;
        private Damageable _damageable;
        private Weapon _weapon;
        private Vector2 _knock;
        private Coroutine _flash;
        private float _hpBarWidth;
        private float _nextThornsAt = float.MinValue;
        private StatusEffects _status;
        private EnemyAffixes _affixes;

        /// <summary>
        /// Milestone 19 ("numbers move faster, even before they SHIFT"): a digit forages this much faster than the prefab's speed
        /// (1.5 → 1.875 units a second).
        /// </summary>
        public const float DigitSpeedMul = 1.25f;

        /// <summary>Seconds between thorn hits on the same number while it keeps touching you.</summary>
        public const float ThornsInterval = 0.5f;
        /// <summary>How fast a shove dies down (units/s per second).</summary>
        public const float ShoveDecay = 30f;

        private static readonly List<EnemyController> ActiveList = new List<EnemyController>();
        /// <summary>Every number in play (homing and ricochet targets). Copy before killing while iterating.</summary>
        public static IReadOnlyList<EnemyController> Active => ActiveList;
        public bool IsAlive => _damageable != null && _damageable.Health != null && !_damageable.IsDead;
        /// <summary>Shove speed a hit gives this number (shot knockback upgrades add to it).</summary>
        public float KnockbackSpeed => knockback;

        public EnemySpawner Spawner { get; private set; }
        public PlayerController Player => Spawner != null ? Spawner.Player : null;
        public int Digit { get; private set; }
        public bool IsSymbol { get; private set; }
        /// <summary>
        /// The boss Σ (<see cref="InitBoss"/>): never grabs keys or SHIFTs, ignores knockback, shrugs off crowd control
        /// (<see cref="StatusState.Resilient"/>); its fight is its <see cref="SigmaBoss"/> ability.
        /// </summary>
        public bool IsBoss { get; private set; }
        /// <summary>The boss's fight (null for a number).</summary>
        public SigmaBoss Boss => Ability as SigmaBoss;
        public char GlyphChar => IsBoss ? '\u03A3' : !IsSymbol ? (char)('0' + Digit) : SymbolRules.SymbolForDigit(Digit);
        public SymbolAbility Ability { get; private set; }
        public IMovementPattern Pattern { get; set; }
        public Damageable Damageable => _damageable;
        /// <summary>Burning, chilled, frozen, shocked, poisoned (see <see cref="StatusEffects"/>).</summary>
        public StatusEffects Status => _status;
        /// <summary>
        /// Ability tempo (and movement, before the run's enemy speed): slower when chilled, 0 when frozen/stunned, x1.4 when
        /// Swift.
        /// </summary>
        public float Tempo => (_status != null ? _status.SpeedMul : 1f) * AffixRules.SpeedMul(Affixes);
        /// <summary>Its affixes (milestone 6): Frost, Armored, Swift... None for a plain number.</summary>
        public EnemyAffix Affixes => _affixes != null ? _affixes.Affixes : EnemyAffix.None;
        public bool HasAffix(EnemyAffix a) => (Affixes & a) != 0;
        /// <summary>The affixes at work on this number (shield, armour, regeneration, the look).</summary>
        public EnemyAffixes AffixState => _affixes;
        /// <summary>
        /// Movement speed multiplier right now: <see cref="Tempo"/> x the run's enemy speed (Input Lag) x the hidden low-health
        /// ease (milestone 26: up to 10% slower while you're low, <see cref="LowHealthEase"/>).
        /// </summary>
        public float SpeedScale => Tempo * (Player != null ? Mathf.Clamp(Player.Stats.EnemySpeedMul, 0.2f, 3f) * LowHealthEase.MoveMul(Player.HpFraction) : 1f);
        /// <summary>
        /// Milestone 26 (E5, never shown): its shot timers run this fast: 1, down to 0.8 as your HP falls from half to a fifth
        /// (<see cref="LowHealthEase.FireRateMul"/>). Σ, its copies and turrets and the subtotal read it too.
        /// </summary>
        public float FireEase => Player != null ? LowHealthEase.FireRateMul(Player.HpFraction) : 1f;
        /// <summary>Not frozen or stunned: can move, attack and grab keys.</summary>
        public bool CanAct => _status == null || _status.CanAct;
        public Weapon Weapon => _weapon;
        public Rigidbody2D Body => _rb;
        public SpriteRenderer Glyph => glyph;
        public SpriteRenderer HpBar => hpBar;
        public WeaponDefinition Pellet => pellet;
        public WeaponDefinition HeavyShot => heavyShot;
        public WeaponDefinition SigmaShot => sigmaShot;
        public WeaponDefinition Cent => cent;
        public Material LineMaterial => lineMaterial;
        public Sprite RingSprite => ringSprite;
        public GlyphSet Glyphs => glyphs;
        public Sprite SwirlSprite => swirlSprite;
        public Sprite DotSprite => dotSprite;
        public Color BaseColor { get; private set; }
        public int ContactDamage { get => contactDamage; set => contactDamage = value; }
        /// <summary>0 for an original &amp;; 1 and 2 for its splits.</summary>
        public int SplitGeneration { get; set; }
        /// <summary>Its kill reward before the run's gold upgrades: the digit's, doubled for a symbol, +50% per affix (Σ: its own).</summary>
        public int Reward => IsBoss ? (Ability is SigmaBoss sb ? sb.Profile.Reward(BossScaling.Level) : SigmaRules.Reward(BossScaling.Level))
            : Economy.Share(AffixRules.Reward(SymbolRules.KillReward(Digit, IsSymbol), Affixes), RewardShare);
        /// <summary>Its share of a kill's value: 1, or <see cref="Economy.SpawnedShare"/> for a summon or a split (milestone 11).</summary>
        public float RewardShare { get; set; } = 1f;
        /// <summary>The boss's strength (story or an endless return).</summary>
        public SigmaScaling BossScaling { get; private set; }

        /// <summary>One of Σ's summons (its hits count as "SUMMONS" on the results screen).</summary>
        public bool SummonedBySigma { get; set; }

        /// <summary>
        /// Milestone 17: it's about to SHIFT by itself (<see cref="ShiftFuse"/>: Σ's numbers flash, then turn). It leaves the keys
        /// alone meanwhile. Null otherwise.
        /// </summary>
        public ShiftFuse Fuse { get; set; }

        /// <summary>
        /// A build-bench or sandbox target (milestone 12): never registered with the spawner, pays nothing, counts for nothing in
        /// the run's stats; the bench reads its damage itself.
        /// </summary>
        public bool IsDummy { get; private set; }

        /// <summary>What this number's hits on you count as (results screen): its digit, its symbol, Σ, or Σ's summons.</summary>
        public DamageSource SourceKey => IsBoss ? (IsMiniBoss ? DamageSource.Subtotal : DamageSource.Sigma)
            : SummonedBySigma ? (SummonedByMini ? DamageSource.SubtotalSummon : DamageSource.Summon)
            : IsSymbol ? DamageSource.OfSymbol(Digit) : DamageSource.OfDigit(Digit);

        /// <summary>What deleting it counts as (results screen): its digit or symbol (summons by their digit), Σ, or the subtotal.</summary>
        public DamageSource KillKey => IsBoss ? (IsMiniBoss ? DamageSource.Subtotal : DamageSource.Sigma)
            : IsSymbol ? DamageSource.OfSymbol(Digit) : DamageSource.OfDigit(Digit);

        /// <summary>Milestone 21: the mini-Σ "THE SUBTOTAL" (a <see cref="SigmaBoss"/> with <see cref="SigmaProfile.Subtotal"/>).</summary>
        public bool IsMiniBoss => IsBoss && Ability is SigmaBoss b && b.Profile.Mini;
        /// <summary>One of the subtotal's summons (its hits are the subtotal's on the results screen).</summary>
        public bool SummonedByMini { get; set; }

        /// <summary>
        /// Turn this freshly spawned number into a harmless, unmoving target with <paramref name="hp"/> (the bench's and the
        /// sandbox's dummies): no touch damage, frozen in place (knockback and pulls can't move it off its spot).
        /// </summary>
        public void MakeDummy(int hp, bool frozen = true)
        {
            IsDummy = true;
            contactDamage = 0;
            knockback = 0f;
            Pattern = new DummyPattern();
            SetMaxHp(hp);
            if (frozen && _rb != null) _rb.constraints = RigidbodyConstraints2D.FreezeAll;
        }

        private sealed class DummyPattern : IMovementPattern
        {
            public Vector2 Step(in MoveContext ctx) => Vector2.zero;
        }
        /// <summary>Wave HP multiplier.</summary>
        public float HpMultiplier { get; private set; } = 1f;
        /// <summary>Wave ability multiplier: symbol powers hit harder in later waves.</summary>
        public float Power { get; private set; } = 1f;

        public event Action<EnemyController> Killed;
        public event Action<EnemyController> BecameSymbol;

        /// <summary>Keys numbers fumbled (Typo) since the scene loaded (tests).</summary>
        public static int Fumbles { get; private set; }
        /// <summary>Hits on frozen numbers that Absolute Zero tripled (tests).</summary>
        public static int FrozenHits { get; private set; }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _damageable = GetComponent<Damageable>();
            _weapon = GetComponent<Weapon>();
            _rb.gravityScale = 0f;
            _hpBarWidth = hpBar != null ? hpBar.transform.localScale.x : 1f;
            _damageable.Damaged += OnDamaged;
            _damageable.Died += OnDied;
            _damageable.AdjustIncoming = AdjustIncoming;
            _status = GetComponent<StatusEffects>();
            if (_status == null) _status = gameObject.AddComponent<StatusEffects>();
            _affixes = GetComponent<EnemyAffixes>();
            if (_affixes == null) _affixes = gameObject.AddComponent<EnemyAffixes>();
        }

        /// <summary>
        /// Your hits: poison makes them land harder, Clear Formatting adds to hits on affixed numbers (stochastic
        /// rounding); then an armoured number takes a point off (see <see cref="EnemyAffixes.Armor"/>).
        /// </summary>
        private int AdjustIncoming(int amount, DamageKind kind, Team attacker)
        {
            if (attacker != Team.Player) return amount;
            amount = Multiplied(amount, kind);
            if (_affixes != null && _affixes.ArmorIntact) amount = _affixes.Armor(amount, kind, _damageable.IncomingCrit);
            return amount;
        }

        private int Multiplied(int amount, DamageKind kind)
        {
            float mul = _status != null ? _status.DamageTakenMul : 1f;
            if (Affixes != EnemyAffix.None && Player != null) mul *= Mathf.Max(0f, Player.Stats.AffixDamageMul);
            // Redacted: a blacked-out number takes double (Σ x1.5).
            if (Redacted && Player != null && Player.Stats.Has(Combo.Redacted))
            {
                mul *= IsBoss ? TypingRules.RedactBossMul : TypingRules.RedactDamageMul;
                RedactedHits++;
            }
            // Absolute Zero: a frozen number is brittle.
            if (_status != null && _status.Frozen && Player != null && Player.Stats.Has(Combo.AbsoluteZero))
            {
                mul *= IsBoss ? SigmaRules.FrozenBrittleMul : ComboEffects.AbsoluteZeroDamageMul;
                FrozenHits++;
                if (kind != DamageKind.Element) FeelService.Burst(transform.position, Palette.Frozen, 3, 5f);
            }
            if (Mathf.Abs(mul - 1f) < 1e-4f) return amount;
            return DamageMath.Roll(amount * mul, UnityEngine.Random.value);
        }

        private void Update()
        {
            if (Ability == null) return;
            // The power runs on its own clock: slower while chilled, stopped (component off) while frozen or stunned.
            Ability.AdvanceClock(Time.deltaTime * Tempo);
            SyncAbility();
        }

        /// <summary>Switch the power off while frozen or stunned (and back on after). Called at once when a freeze lands.</summary>
        public void SyncAbility()
        {
            if (Ability == null) return;
            bool act = CanAct;
            if (Ability.enabled != act) Ability.enabled = act;
        }

        private void OnEnable() => ActiveList.Add(this);
        private void OnDisable() => ActiveList.Remove(this);

        private void OnDestroy()
        {
            _damageable.Damaged -= OnDamaged;
            _damageable.Died -= OnDied;
        }

        /// <param name="affixes">Its affixes (later waves): Armored adds HP here; the rest work through <see cref="AffixState"/>.</param>
        public void Init(int digit, EnemySpawner spawner, int seed, float hpMultiplier = 1f, float power = 1f,
            EnemyAffix affixes = EnemyAffix.None)
        {
            Digit = digit;
            Spawner = spawner;
            HpMultiplier = hpMultiplier;
            Power = power;
            _damageable.Init(DigitRules.Scaled(DigitRules.HpForDigit(digit), hpMultiplier * AffixRules.HpMul(affixes)), Team.Enemy, 0f);
            _affixes.Setup(this, affixes);
            Pattern ??= new ForagePattern(speed * DigitSpeedMul, seed, senseRadius);
            RefreshVisuals();
        }

        /// <summary>
        /// Become the boss Σ: <paramref name="maxHp"/>, big (<see cref="SigmaRules.Scale"/>: glyph, collider, statuses and affix
        /// rings scale with it), heavy, resilient to crowd control, no HP bar under it (the HUD has its own), and its fight
        /// (<see cref="SigmaBoss"/>) as its ability.
        /// </summary>
        public SigmaBoss InitBoss(EnemySpawner spawner, in SigmaScaling scaling, int maxHp, SigmaProfile profile = null)
        {
            profile ??= SigmaProfile.Sum;
            IsBoss = true;
            BossScaling = scaling;
            Digit = 0;
            Spawner = spawner;
            HpMultiplier = 1f;
            Power = scaling.Power;
            name = profile.Mini ? "Boss_Subtotal" : "Boss_Sigma";
            // Milestone 21: the subtotal is a small Σ (0.55 of its size, half its weight, 70% of its touch).
            transform.localScale = Vector3.one * profile.Scale;
            if (TryGetComponent(out CircleCollider2D col)) col.radius = SigmaRules.ColliderRadius;
            _rb.mass = profile.Mass;
            contactDamage = SigmaRules.Damage(profile.Hit(SigmaRules.ContactDamage), scaling.Power);
            knockback = 0f;
            _damageable.Init(Mathf.Max(1, maxHp), Team.Enemy, 0f);
            if (_status != null) _status.State.Resilient = true;
            _affixes.Setup(this, SigmaRules.AffixesAtSpawn(scaling.Level));
            if (hpBar != null) hpBar.enabled = false;
            _bossColor = profile.Mini ? Palette.Subtotal : Palette.Sigma;
            var boss = gameObject.AddComponent<SigmaBoss>();
            boss.Profile = profile;
            Ability = boss;
            boss.Begin(this);
            RefreshVisuals();
            return boss;
        }

        private Color _bossColor = Palette.Sigma;

        /// <summary>One of Σ's phase-4 copies (milestone 15): a boss to every rule, but not the boss itself.</summary>
        public bool IsSigmaCopy { get; private set; }

        /// <summary>
        /// Become one of Σ's copies (phase 4, DIVIDE): a smaller Σ with <paramref name="hp"/>, open to your shots, resilient like
        /// Σ, steered by <paramref name="owner"/> (<see cref="SigmaCopy"/>). Not on the spawner's roster: deleting one pays and
        /// counts nothing (Σ's kill does, when the last one goes).
        /// </summary>
        public SigmaCopy InitSigmaCopy(EnemySpawner spawner, SigmaBoss owner, int hp, int index)
        {
            IsBoss = true;
            IsSigmaCopy = true;
            BossScaling = owner != null ? owner.Scaling : SigmaScaling.Story;
            Digit = 0;
            Spawner = spawner;
            HpMultiplier = 1f;
            Power = BossScaling.Power;
            name = $"Sigma_Copy{index}";
            transform.localScale = Vector3.one * SigmaRules.CopyScale;
            if (TryGetComponent(out CircleCollider2D col)) col.radius = SigmaRules.ColliderRadius;
            _rb.mass = SigmaRules.Mass * 0.5f;
            contactDamage = SigmaRules.Damage(SigmaRules.ContactDamage, Power);
            knockback = 0f;
            _damageable.Init(Mathf.Max(1, hp), Team.Enemy, 0f);
            if (_status != null) _status.State.Resilient = true;
            _affixes.Setup(this, EnemyAffix.None);
            if (hpBar != null) hpBar.enabled = false;
            _bossColor = Palette.SigmaSplit;
            var copy = gameObject.AddComponent<SigmaCopy>();
            Ability = copy;
            copy.Begin(this);
            copy.Setup(owner, index);
            RefreshVisuals();
            return copy;
        }

        /// <summary>
        /// 2026-12-01: one of the four pieces Σ sends to the corners before it divides (<see cref="SigmaAnchor"/>): a small Σ,
        /// a boss to every upgrade, open to your shots, worth nothing by itself.
        /// </summary>
        public SigmaAnchor InitSigmaAnchor(EnemySpawner spawner, SigmaBoss owner, int hp, int index, Rect zone)
        {
            IsBoss = true;
            IsSigmaCopy = true;
            BossScaling = owner != null ? owner.Scaling : SigmaScaling.Story;
            Digit = 0;
            Spawner = spawner;
            HpMultiplier = 1f;
            Power = BossScaling.Power;
            name = $"Sigma_Anchor{index}";
            transform.localScale = Vector3.one * SigmaRules.AnchorScale;
            if (TryGetComponent(out CircleCollider2D col)) col.radius = SigmaRules.ColliderRadius;
            _rb.mass = SigmaRules.Mass * 0.5f;
            contactDamage = SigmaRules.Damage(SigmaRules.ContactDamage, Power);
            knockback = 0f;
            _damageable.Init(Mathf.Max(1, hp), Team.Enemy, 0f);
            if (_status != null) _status.State.Resilient = true;
            _affixes.Setup(this, EnemyAffix.None);
            _bossColor = Palette.SigmaShell;
            var anchor = gameObject.AddComponent<SigmaAnchor>();
            Ability = anchor;
            anchor.Begin(this);
            anchor.Setup(owner, index, zone);
            RefreshVisuals();
            return anchor;
        }

        /// <summary>The boss's colour (by phase; enraged red). Hit flashes, statuses and affix tints respect it.</summary>
        public void SetBossColor(Color c)
        {
            _bossColor = c;
            RefreshVisuals();
        }

        /// <summary>Recompute the glyph, its colour (affix tint) and the HP bar (after an affix is granted mid-fight).</summary>
        public void RefreshLook() => RefreshVisuals();

        /// <summary>Set a new max HP, at full health (a brood's hatchlings are born weaker).</summary>
        public void SetMaxHp(int hp)
        {
            _damageable.Init(Mathf.Max(1, hp), Team.Enemy, 0f);
            RefreshVisuals();
        }

        /// <summary>Heal (regenerating, vampiric numbers); returns HP restored.</summary>
        public int Heal(int amount)
        {
            if (_damageable.Health == null || _damageable.IsDead) return 0;
            int healed = _damageable.Health.Heal(amount);
            if (healed > 0) RefreshVisuals();
            return healed;
        }

        /// <summary>This number just hurt the player (a touch, a power): its affixes act on it (Frost chills, Vampiric drinks).</summary>
        public void LandedOnPlayer(PlayerController player) => EnemyAffixes.HitPlayer(Affixes, this, player);

        /// <summary>Appear with a pop and a burst (a telegraphed wave arriving).</summary>
        public void PopIn()
        {
            if (punch != null) punch.Punch(0.8f);
            FeelService.Burst(transform.position, BaseColor, 8, 5f);
        }

        /// <summary>A strong push (e.g. the O's shift blast), decaying like knockback. Σ ignores it.</summary>
        public void Shove(Vector2 velocity)
        {
            if (IsBoss) return;
            _knock = velocity * AffixRules.ShoveMul(Affixes);
        }

        /// <summary>Redacted (Bomb + Cursor): blacked out until this time: can't act, takes more damage.</summary>
        public float RedactedUntil { get; private set; } = float.MinValue;
        public bool Redacted => Time.time < RedactedUntil;
        /// <summary>Hits that landed on a redacted number (tests).</summary>
        public static int RedactedHits { get; private set; }

        /// <summary>Black this number out for <paramref name="seconds"/> (Σ: half as long): a stun under a glowing bar.</summary>
        public void Redact(float seconds, Sprite pixel)
        {
            if (!IsAlive) return;
            float s = IsBoss ? seconds * 0.5f : seconds;
            RedactedUntil = Mathf.Max(RedactedUntil, Time.time + s);
            if (_status != null) _status.Stun(s);
            RedactionBar.Show(this, pixel);
        }

        /// <summary>The wave it was spawned for (0 for summons, splits and hatchlings): deep endless affixes scale with it.</summary>
        public int WaveNumber { get; set; }

        /// <summary>Shift into this digit's symbol: more HP, its ability, and it starts hunting the player.</summary>
        /// <param name="quiet">No SHIFT sound (a SYMBOL RUSH wave shifts many at once).</param>
        public void BecomeSymbol(int maxHpOverride = 0, bool quiet = false)
        {
            if (IsSymbol || IsBoss || _damageable.IsDead) return;
            IsSymbol = true;
            contactDamage = symbolContactDamage;
            int hp = maxHpOverride > 0 ? maxHpOverride
                : DigitRules.Scaled(SymbolRules.SymbolMaxHp(Digit), HpMultiplier * AffixRules.HpMul(Affixes));
            _damageable.Init(hp, Team.Enemy, 0f);
            name = $"Symbol_{GlyphChar}";
            Ability = SymbolAbility.AddFor(SymbolRules.KindForDigit(Digit), gameObject);
            Ability.Begin(this);
            RefreshVisuals();

            if (punch != null) punch.Punch(0.7f);
            if (!quiet) AudioService.Play(SfxId.Symbol, 0.9f, 0.05f);
            FeelService.Burst(transform.position, Palette.Symbol, 12, 6f);
            BecameSymbol?.Invoke(this);
        }

        public bool TryCollectPowerUp(PowerUp powerUp)
        {
            if (IsSymbol || IsBoss || _damageable.IsDead || powerUp.LockedForEnemies || !CanAct || Fuse != null) return false;
            float chance = Player != null ? Player.Stats.SymbolChanceMul : 1f;
            if (chance < 1f && UnityEngine.Random.value >= Mathf.Max(0f, chance))
            {
                Fumble();
                return true; // the key breaks
            }
            BecomeSymbol();
            return true;
        }

        /// <summary>Typo: the number grabs the key and fumbles it; the key breaks and it stays a digit.</summary>
        private void Fumble()
        {
            Fumbles++;
            if (punch != null) punch.Punch(-0.3f);
            FeelService.Pop((Vector2)transform.position + Vector2.up * 0.6f, "TYPO", Palette.Text, 0.6f);
            FeelService.Burst(transform.position, Palette.Locked, 8, 4f);
            AudioService.Play(SfxId.Deny, 0.35f, 0.1f, 0.05f);
        }

        /// <summary>
        /// Milestone 22: the T's turret this number is going for instead of you (the nearest one within its draw reach), or
        /// null. Σ itself, its copies and the bench's dummies never are drawn; its summons are, like any number.
        /// </summary>
        public Turret Decoy { get; private set; }

        /// <summary>Where this number's attack is headed: a drawing turret, else you.</summary>
        public Vector2 TargetPosition => Decoy != null && Decoy.IsAlive ? Decoy.Position
            : Player != null ? (Vector2)Player.transform.position : (Vector2)transform.position;

        private Turret _shotTurret;
        private float _shotPickAt = float.MinValue;

        /// <summary>
        /// Milestone 25 (playtest: "enemies should aim at the turrets more often"): where its shots go (the $'s cents, HEAVY guns):
        /// a drawing turret; else a turret in <see cref="TurretRules.ShotDrawRange"/> when it's nearer than you, or most of the
        /// time anyway (<see cref="TurretRules.ShootsTurret"/>, re-rolled every couple of seconds); else you.
        /// </summary>
        public Vector2 ShotTargetPosition
        {
            get
            {
                if (Decoy != null && Decoy.IsAlive) return Decoy.Position;
                Turret t = ShotTurret;
                return t != null ? t.Position : TargetPosition;
            }
        }

        /// <summary>The turret its shots are going for (a drawing one, or one it picked), or null: they go for you.</summary>
        public Turret ShotTurret
        {
            get
            {
                if (Decoy != null && Decoy.IsAlive) return Decoy;
                if (IsBoss || IsDummy || Player == null || Turret.Active.Count == 0) return null;
                if (Time.time >= _shotPickAt || (_shotTurret != null && !_shotTurret.IsAlive))
                {
                    _shotPickAt = Time.time + TurretRules.ShotPickSeconds;
                    Vector2 me = transform.position;
                    Turret near = Turret.Nearest(me);
                    _shotTurret = near != null && TurretRules.ShootsTurret(Vector2.Distance(near.Position, me),
                        Vector2.Distance(Player.transform.position, me), UnityEngine.Random.value) ? near : null;
                }
                return _shotTurret != null && _shotTurret.IsAlive ? _shotTurret : null;
            }
        }

        private void FixedUpdate()
        {
            if (_damageable.Health == null || Pattern == null) return;
            PlayerController player = Player;
            Decoy = IsBoss || IsDummy || player == null ? null : Turret.DrawFor(_rb.position, player.Stats);
            if (Decoy != null) Decoy.NoteDrawn();
            var ctx = new MoveContext
            {
                Position = _rb.position,
                HasPlayer = player != null,
                // Drawn by a turret: it goes for that first (symbols chase it, digits head for it).
                PlayerPosition = Decoy != null ? Decoy.Position : player != null ? (Vector2)player.transform.position : default,
                Bounds = Spawner != null ? Spawner.Bounds : new Rect(-1000f, -1000f, 2000f, 2000f),
                DeltaTime = Time.fixedDeltaTime,
            };
            bool keyGoal = false;
            if (!IsSymbol && !IsBoss && Fuse == null)
            {
                PowerUp goal = PowerUp.Nearest(_rb.position, senseRadius, skipEnemyLocked: true);
                if (goal != null)
                {
                    ctx.HasGoal = true;
                    ctx.Goal = goal.transform.position;
                    keyGoal = true;
                }
            }

            Vector2 v = Pattern.Step(ctx);
            // A digit (no key in sight) drawn by a turret walks up to it, as it would to a key.
            if (Decoy != null && !keyGoal && Pattern is ForagePattern forage)
            {
                Vector2 to = Decoy.Position - _rb.position;
                if (to.sqrMagnitude > 0.09f) v = to.normalized * forage.SeekSpeed;
            }
            if (Ability != null) v = Ability.ModifyVelocity(v);
            _rb.linearVelocity = v * SpeedScale + _knock;
            _knock = Vector2.MoveTowards(_knock, Vector2.zero, ShoveDecay * Time.fixedDeltaTime);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            var player = collision.collider.GetComponentInParent<PlayerController>();
            if (player == null) return;
            Thorns(player);
            if (_damageable.IsDead || player.ContactImmune || !CanAct) return; // frozen or stunned: harmless
            if (Ability != null && Ability.OnTouchPlayer(player)) return;
            if (contactDamage <= 0) return;
            Vector2 dir = ((Vector2)player.transform.position - _rb.position).normalized;
            if (player.Damageable.ApplyDamage(contactDamage, Team.Enemy, dir, DamageKind.Contact, false, SourceKey) && !player.Damageable.LastHitBlocked)
                LandedOnPlayer(player);
        }

        /// <summary>Sharp Serifs: touching the player hurts this number (at most every <see cref="ThornsInterval"/>).</summary>
        private void Thorns(PlayerController player)
        {
            int thorns = player.Stats.Thorns; // (milestone 14: Thorn Shell no longer doubles them; its burst grows with them)
            if (thorns <= 0 || player.Damageable.IsDead || Time.time < _nextThornsAt) return;
            _nextThornsAt = Time.time + ThornsInterval;
            Vector2 away = (_rb.position - (Vector2)player.transform.position).normalized;
            Dealer was = Dealers.Push(Dealer.Thorns);
            bool landed = _damageable.ApplyDamage(thorns, Team.Player, away, DamageKind.Contact);
            Dealers.Pop(was);
            if (landed)
                FeelService.Burst(Vector2.Lerp(_rb.position, player.transform.position, 0.5f), Palette.PlayerUpper, 4, 4f);
        }

        private void RefreshVisuals()
        {
            if (_damageable.Health == null) return;
            if (IsBoss)
            {
                if (glyphs != null && glyphs.sigma != null) glyph.sprite = glyphs.sigma;
                // Milestone 15: an affix only shades Σ (its ring and marker say which): its colour says its phase and its shell.
                BaseColor = _affixes != null ? Color.Lerp(_bossColor, _affixes.Tint(_bossColor), 0.25f) : _bossColor;
                if (_flash == null) glyph.color = BaseColor;
                if (hpBar != null) hpBar.enabled = false;
                return;
            }
            glyph.sprite = !IsSymbol ? glyphs.GetDigit(Digit) : glyphs.GetSymbol(Digit);
            BaseColor = IsSymbol ? Palette.Symbol : Palette.ForDigit(Digit);
            if (_affixes != null) BaseColor = _affixes.Tint(BaseColor);
            glyph.color = BaseColor;

            if (hpBar != null)
            {
                Health h = _damageable.Health;
                float frac = h.Max > 0 ? (float)h.Current / h.Max : 0f;
                hpBar.enabled = frac < 1f && frac > 0f;
                Vector3 s = hpBar.transform.localScale;
                hpBar.transform.localScale = new Vector3(_hpBarWidth * frac, s.y, s.z);
                hpBar.color = Color.Lerp(Palette.Danger, Palette.Text, frac);
            }
        }

        private float _nextBossFlash;

        /// <summary>What the last hit that took HP came from (Σ swallowing its summons isn't your kill).</summary>
        public DamageSource LastHitFrom { get; private set; }

        private void OnDamaged(DamageInfo info)
        {
            LastHitFrom = info.From;
            if (!IsDummy && Spawner != null) Spawner.NoteDamage(this, info);
            // Damage over time has no direction: it must not cancel a shove in progress.
            if (info.Direction.sqrMagnitude > 1e-6f && !IsBoss) _knock = info.Direction * knockback;
            if (_damageable.IsDead) return;
            RefreshVisuals();
            if (IsBoss)
            {
                // A stream of hits on a boss: a light shiver and a flash a few times a second, not a punch per pellet.
                if (punch != null && info.Kind != DamageKind.Element) punch.Punch(Mathf.Clamp(0.015f * info.Amount, 0.02f, 0.12f));
                if (Time.time >= _nextBossFlash && info.Kind != DamageKind.Element)
                {
                    _nextBossFlash = Time.time + 0.09f;
                    if (_flash != null) StopCoroutine(_flash);
                    _flash = StartCoroutine(Flash());
                }
                AudioService.Play(SfxId.Hit, 0.35f, 0.12f, 0.05f);
                FeelService.Burst((Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.8f, Palette.SigmaCore, 2, 5f);
                return;
            }
            if (info.Kind == DamageKind.Element)
            {
                // Ticks and lightning: a light touch (the element's own pop and tint carry it).
                if (punch != null) punch.Punch(0.15f);
                return;
            }
            if (punch != null) punch.Punch(0.3f);
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(Flash());
            AudioService.Play(SfxId.Hit, 0.5f, 0.12f, 0.03f);
            FeelService.Burst(transform.position, BaseColor, 3, 4f);
        }

        private void OnDied(Damageable _)
        {
            if (Ability != null) Ability.OnKilled();
            if (_affixes != null) _affixes.OnDied(); // a volatile number blows, a brood hatches (before it leaves the field)
            if (!IsBoss) // Σ's death has its own sequence (SigmaDeath)
            {
                AudioService.Play(SfxId.EnemyDie, 1f, 0.1f);
                FeelService.Burst(transform.position, BaseColor, 14, 7f);
                FeelService.Shake(0.25f);
                FeelService.HitStop(0.04f);
            }
            Killed?.Invoke(this);
            Destroy(gameObject);
        }

        private IEnumerator Flash()
        {
            glyph.color = Palette.Flash;
            yield return new WaitForSeconds(0.06f);
            glyph.color = BaseColor;
            _flash = null;
        }
    }
}
