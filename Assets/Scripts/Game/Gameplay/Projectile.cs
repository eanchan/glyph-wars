using System;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// A shot sized and coloured by its <see cref="WeaponDefinition"/>, carrying the volley's <see cref="ShotStats"/>.
    /// Damages the first opposing <see cref="Damageable"/>; dies on solid colliders (walls) or timeout; ignores triggers
    /// (pickups, bounds). Opposing shots cancel each other out; "heavy" shots (<see cref="ShotStats.ClearsShots"/>) clear
    /// light ones and keep going. An enemy's HEAVY shot (<see cref="ShotStats.Heavy"/>, deep endless) can't be cancelled at
    /// all: it soaks up whatever you fire into it; only a SHIFT shockwave or a bomb clears it.
    /// <para>
    /// Player shots can also carry behaviours (maths in <see cref="ShotRules"/>), which combine per hit: a crit roll, then
    /// knockback, an explosion and a split (fragments never split again), then the shot carries on if it can — ricochet
    /// to the nearest other number first, else pierce on through, else stop. Walls reflect it while it has bounces left
    /// (a bounced shot may hit the same number again); homing steers it toward a number ahead of it at a capped turn rate.
    /// So pierce + explode explodes at every number it passes.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Projectile : MonoBehaviour
    {
        private Rigidbody2D _rb;
        private SpriteRenderer _sprite;
        private TrailRenderer _trail;
        private Vector3 _baseScale;
        private Team _team;
        private int _damage;
        /// <summary>Game seconds of flight left (milestone 16: counted down by the frame's delta, never compared with the absolute clock).</summary>
        private float _lifeLeft;
        private bool _spent;
        private Sprite _defaultSprite;
        private Action<Damageable> _onHit;
        private float _trailOffset;
        private float _baseTrailTime;
        private bool _clearsShots;
        private bool _heavy;
        /// <summary>Light shots of yours it still takes to stop this one (the * star's start at 2).</summary>
        private int _hitsLeft = 1;
        private float _baseRadius = -1f;
        private bool _glyph;
        private bool _counted;
        private CircleCollider2D _collider;
        private ShotStats _shot;
        private WeaponDefinition _def;
        private Color _color;
        private Vector2 _lastPos;
        private int _piercesLeft, _bouncesLeft, _ricochetsLeft, _wrapsLeft;
        /// <summary>Ricochets this shot's crits have earned (Ricochet Rapture).</summary>
        private int _raptureCritJumps;
        private EnemyController _homingTarget;
        private float _retargetAt;
        private readonly List<Damageable> _struck = new List<Damageable>(4);

        private static readonly RaycastHit2D[] SweepHits = new RaycastHit2D[16];
        private static ContactFilter2D _sweepFilter;
        private static readonly List<Vector2> CandidatePoints = new List<Vector2>(32);
        private static readonly List<EnemyController> Candidates = new List<EnemyController>(32);
        private static int _playerShots, _enemyShots;

        public bool ClearsShots => _clearsShots;
        /// <summary>An enemy's heavy shot: nothing you fire cancels it (deep endless).</summary>
        public bool Heavy => _heavy;
        /// <summary>How many of your light shots it still takes to stop this (2 for the * star's until one cracks it).</summary>
        public int HitsLeft => _hitsLeft;
        /// <summary>Enemy shots cracked by a first hit (tests, tuning).</summary>
        public static int Cracked { get; private set; }
        public bool Spent => _spent;
        /// <summary>Your shots a heavy shot soaked up, and heavy shots launched (tests, tuning).</summary>
        public static int HeavySoaked { get; private set; }
        public static int HeavyLaunched { get; private set; }
        /// <summary>A heavy shot's hitbox radius (a bit inside its 0.75-unit bullseye: fair to dodge).</summary>
        public const float HeavyHitRadius = 0.27f;
        /// <summary>Total shots cancelled by other shots (for tests and tuning).</summary>
        public static int ShotsCleared { get; private set; }
        /// <summary>Crits landed by any shot since the scene loaded (tests).</summary>
        public static int CritHits { get; private set; }
        /// <summary>Shots that split into fragments, ricocheted, bounced off a wall (tests).</summary>
        public static int SplitsDone { get; private set; }
        public static int RicochetsDone { get; private set; }
        public static int WallBouncesDone { get; private set; }
        /// <summary>Times shots wrapped through a wall to the opposite one (Word Wrap), since the scene loaded.</summary>
        public static int WrapsDone { get; private set; }
        /// <summary>Walls this shot has wrapped through.</summary>
        public int Wraps { get; private set; }

        private static readonly List<Projectile> ActiveList = new List<Projectile>();
        /// <summary>Every shot in flight (both teams). Copy before destroying while iterating.</summary>
        public static IReadOnlyList<Projectile> Active => ActiveList;
        /// <summary>Player shots in flight (extras like fragments and spiral shots stop at <see cref="ShotRules.MaxPlayerShots"/>).</summary>
        public static int PlayerShots => _playerShots;
        public static bool PlayerShotsFull => _playerShots >= ShotRules.MaxPlayerShots;

        public Team Team => _team;
        public int Damage => _damage;
        /// <summary>The number that fired this (enemy shots; may be gone by the time it lands).</summary>
        public EnemyController Source { get; set; }
        /// <summary>Its shooter's affixes, carried by the shot: frost shots chill you, vampire shots drink.</summary>
        public EnemyAffix SourceAffixes { get; set; }
        /// <summary>What an enemy shot counts as when it hits you (its shooter, or HEAVY shots), set at launch (results screen).</summary>
        public DamageSource From { get; set; }
        /// <summary>Milestone 16: which of yours this shot is (the main volley, a pattern, a combo's ring…), for the damage-dealt tally.</summary>
        public Dealer Dealer { get; set; }
        /// <summary>
        /// Your bullets: the run's counters (bullets fired / hit, milestone 12). Set by the weapon on every bullet it launches;
        /// fragments don't get one (they're not new bullets), so a bullet counts as a hit once, on its first number.
        /// </summary>
        public RunStats Tally { get; set; }
        public float Scale { get; private set; } = 1f;
        public float Speed { get; private set; }
        public float Lifetime { get; private set; }
        public ShotStats Shot => _shot;
        public bool IsFragment => _shot.IsFragment;
        /// <summary>Hits this shot has landed (pierce and ricochets make it more than one).</summary>
        public int Hits { get; private set; }
        public int Bounces { get; private set; }
        public bool LastHitCrit { get; private set; }
        public Vector2 Velocity => _rb != null ? _rb.linearVelocity : Vector2.zero;
        /// <summary>Where it was at the start of the last physics step (milestone 19: bracket beams check the path it swept).</summary>
        public Vector2 PreviousPosition => _lastPos;
        /// <summary>The number a homing shot is steering toward (null if none).</summary>
        public EnemyController HomingTarget => _homingTarget;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _sprite = GetComponent<SpriteRenderer>();
            _trail = GetComponentInChildren<TrailRenderer>();
            _baseScale = transform.localScale;
            if (_sprite != null) _defaultSprite = _sprite.sprite;
            if (_trail != null) _baseTrailTime = _trail.time;
            _collider = GetComponent<CircleCollider2D>();
            _sweepFilter = new ContactFilter2D { useTriggers = true };
        }

        /// <param name="onHit">Called after a hit lands (e.g. the $'s cents also take money).</param>
        public void Launch(Vector2 position, Vector2 direction, WeaponDefinition def, Team team, Action<Damageable> onHit = null) =>
            Launch(position, direction, def, ShotStats.Of(def.damage, def.projectileSpeed, def.projectileScale, def.lifetime,
                1, 0f, def.fireInterval, def.clearsShots), team, onHit);

        /// <summary>
        /// Launch with explicit numbers (the firing weapon's <see cref="ShotStats"/>, run modifiers applied). The
        /// definition supplies the look (colour, sprite); the shot supplies damage, speed, size, lifetime and behaviours.
        /// </summary>
        public void Launch(Vector2 position, Vector2 direction, WeaponDefinition def, ShotStats shot, Team team,
            Action<Damageable> onHit = null)
        {
            _onHit = onHit;
            _def = def;
            _shot = shot;
            Source = null;
            SourceAffixes = EnemyAffix.None;
            From = default;
            Dealer = Dealers.Current;
            Tally = null;
            _clearsShots = shot.ClearsShots;
            _heavy = shot.Heavy && team == Team.Enemy;
            _hitsLeft = team == Team.Enemy && def != null ? Mathf.Max(1, def.toughness) : 1;
            _struck.Clear();
            _piercesLeft = Mathf.Max(0, shot.Pierce);
            _bouncesLeft = Mathf.Max(0, shot.WallBounces);
            _ricochetsLeft = Mathf.Max(0, shot.Ricochets);
            _raptureCritJumps = 0;
            _wrapsLeft = team == Team.Player ? Mathf.Max(0, shot.Wraps) : 0;
            Wraps = 0;
            _homingTarget = null;
            _retargetAt = 0f;
            Hits = Bounces = 0;
            LastHitCrit = false;
            direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.up;
            Scale = shot.Scale;
            Speed = shot.Speed;
            transform.localScale = _baseScale * Scale;
            transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, direction));
            _rb.position = position;
            _rb.linearVelocity = direction * shot.Speed;
            _lastPos = position;

            _glyph = def.projectileSprite != null;
            _color = def.projectileColor;
            if (_sprite != null)
            {
                _sprite.color = def.projectileColor;
                _sprite.sprite = _glyph ? def.projectileSprite : _defaultSprite;
                // Glyph projectiles (¢) stay upright and readable; plain bolts stretch along their path.
                if (_glyph)
                {
                    transform.rotation = Quaternion.identity;
                    transform.localScale = Vector3.one * Scale;
                }
            }
            // Glyph shots (¢) keep their tail well behind them so the glyph stays readable.
            // Only offset a trail that lives on its own child; moving our own transform would drag the shot backwards.
            _trailOffset = _glyph && _trail != null && _trail.transform != transform ? 0.45f : 0f;
            if (_trail != null)
            {
                _trail.transform.position = position - direction * _trailOffset;
                _trail.Clear();
                // Homing shots keep a longer tail so the curve they fly reads.
                _trail.time = shot.Homing > 0f ? Mathf.Max(_baseTrailTime, 0.16f) : _baseTrailTime;
                _trail.widthMultiplier = _glyph ? Scale * 0.35f : Scale;
                SetTrailColor(def.projectileColor);
            }

            if (_collider != null)
            {
                if (_baseRadius < 0f) _baseRadius = _collider.radius;
                _collider.radius = _heavy ? HeavyHitRadius / Mathf.Max(0.05f, Scale) : def.hitRadius > 0f ? def.hitRadius : _baseRadius;
            }
            if (_heavy)
            {
                HeavyLaunched++;
                if (_trail != null)
                {
                    _trail.time = 0.22f;
                    _trail.widthMultiplier = Scale * 0.55f;
                }
            }

            _damage = shot.RollDamage(BenchMode.ShotRoll(UnityEngine.Random.value));
            if (!_counted)
            {
                _team = team;
                _counted = true;
                if (team == Team.Player) _playerShots++;
                else _enemyShots++;
            }
            _team = team;
            Lifetime = shot.Lifetime;
            _lifeLeft = shot.Lifetime;
            _spent = false;
        }

        /// <summary>Recolour this shot (fragments are a lighter tint of their parent).</summary>
        public void Tint(Color color)
        {
            _color = color;
            if (_sprite != null) _sprite.color = color;
            if (_trail != null) SetTrailColor(color);
        }

        /// <summary>This shot passes through <paramref name="target"/> (a fragment ignores the number it split off).</summary>
        public void Ignore(Damageable target)
        {
            if (target != null && !_struck.Contains(target)) _struck.Add(target);
        }

        private void SetTrailColor(Color c)
        {
            _trail.startColor = c;
            _trail.endColor = new Color(c.r, c.g, c.b, 0f);
        }

        private void OnEnable() => ActiveList.Add(this);

        private void OnDisable()
        {
            ActiveList.Remove(this);
            if (!_counted) return;
            _counted = false;
            if (_team == Team.Player) _playerShots--;
            else _enemyShots--;
        }

        /// <summary>Erase this shot with a little puff (a bomb turns them into gold sparks).</summary>
        public void Erase(Color? spark = null)
        {
            if (_spent) return;
            FeelService.Burst(transform.position, spark ?? (_sprite != null ? _sprite.color : Color.white), 1, 3f);
            Spend();
        }

        private void Update()
        {
            _lifeLeft -= Time.deltaTime;
            if (_lifeLeft <= 0f && !_spent)
            {
                _spent = true;
                EndOfLife();
                Destroy(gameObject);
            }
            if (_trail != null && _trailOffset > 0f && _rb.linearVelocity.sqrMagnitude > 0.01f)
                _trail.transform.position = (Vector2)transform.position - _rb.linearVelocity.normalized * _trailOffset;
            if (_heavy && !_spent) Throb();
            else if (_glyph && _def != null && _def.spin != 0f) transform.Rotate(0f, 0f, _def.spin * Time.deltaTime);
        }

        /// <summary>A heavy shot throbs (size and a white-hot flush) so it reads as different from every pellet.</summary>
        private void Throb()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 11f + GetInstanceID() * 0.37f);
            transform.localScale = Vector3.one * (Scale * (1f + 0.1f * k));
            if (_sprite != null) _sprite.color = Color.Lerp(_color, Palette.HeavyCore, 0.3f * k);
        }

        private void FixedUpdate()
        {
            if (_spent) return;
            _lastPos = _rb.position;
            if (_shot.Homing > 0f && _team == Team.Player) Home(Time.fixedDeltaTime);

            // Fast shots can pass through each other between physics steps; sweep ahead for opposing shots.
            if (_collider == null || (_team == Team.Player ? _enemyShots : _playerShots) <= 0) return;
            Vector2 v = _rb.linearVelocity;
            float dist = v.magnitude * Time.fixedDeltaTime;
            if (dist < 1e-4f) return;
            float radius = _collider.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y);
            int n = Physics2D.CircleCast(_rb.position, radius, v / Mathf.Max(1e-4f, v.magnitude), _sweepFilter, SweepHits, dist);
            for (int i = 0; i < n && !_spent; i++)
            {
                if (SweepHits[i].collider.TryGetComponent(out Projectile other) && other != this) Resolve(this, other);
            }
        }

        /// <summary>Two shots meet: opposing ones cancel, heavy beats light, and an enemy's HEAVY shot soaks up anything of yours.</summary>
        public static void Resolve(Projectile a, Projectile b)
        {
            if (a._spent || b._spent || a._team == b._team) return;
            if (a._heavy || b._heavy)
            {
                Projectile heavy = a._heavy ? a : b, other = a._heavy ? b : a;
                if (other._heavy) return;
                HeavySoaked++;
                heavy.Soak(other.transform.position);
                other.Spend();
                return;
            }
            bool aDies = !a._clearsShots || b._clearsShots;
            bool bDies = !b._clearsShots || a._clearsShots;
            // A tough shot (the * star's) shrugs off its first light hit: it cracks and dims, the second one stops it. A heavy
            // bolt of yours (clearsShots) still clears it outright.
            if (aDies && !b._clearsShots && a._hitsLeft > 1) { a.Crack(); aDies = false; }
            if (bDies && !a._clearsShots && b._hitsLeft > 1) { b.Crack(); bDies = false; }
            FeelService.Burst(Vector2.Lerp(a.transform.position, b.transform.position, 0.5f), Color.white, 3, 3f);
            if (aDies) { ShotsCleared++; a.Spend(); }
            if (bDies) { ShotsCleared++; b.Spend(); }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_spent) return;

            if (other.TryGetComponent(out Projectile shot))
            {
                Resolve(this, shot);
                return;
            }

            var target = other.GetComponentInParent<Damageable>();
            if (target != null)
            {
                if (target.Team == _team || _struck.Contains(target)) return;
                // Milestone 27: the O's launch runs into enemy shots, erasing them, and each one slows it.
                if (_team == Team.Enemy && target.TryGetComponent(out PlayerController catcher) && catcher.Moveset != null &&
                    catcher.Moveset.CatchShot(this))
                {
                    if (!_spent) _struck.Add(target); // a HEAVY shot rolls on, but only slows the launch once
                    return;
                }
                Vector2 dir = _rb.linearVelocity.sqrMagnitude > 1e-6f ? _rb.linearVelocity.normalized : (Vector2)transform.up;
                bool crit = false;
                int damage = _team == Team.Player
                    ? ShotRules.RollHit(_damage, _shot.CritChance, _shot.CritMul, BenchMode.HitRoll(UnityEngine.Random.value), out crit)
                    : _damage;
                Dealer dealtBy = Dealers.Push(Dealer);
                bool landed = target.ApplyDamage(damage, _team, dir, DamageKind.Shot, crit, From);
                Dealers.Pop(dealtBy);
                if (!landed)
                {
                    // Milestone 15: Σ's shell. Your shot bounces off it and fizzles: you can see it isn't landing.
                    if (_team == Team.Player && target.DeflectsShots) Deflect(target);
                    return;
                }
                bool blocked = target.LastHitBlocked;
                if (Hits == 0 && Tally != null && _team == Team.Player) Tally.ShotLanded();
                if (!blocked) _onHit?.Invoke(target); // a shield took it: no theft
                // A frost number's shot chills you, a vampire's drinks (even after the shooter is gone, for frost).
                if (!blocked && _team == Team.Enemy && SourceAffixes != EnemyAffix.None && target.TryGetComponent(out PlayerController hitPlayer))
                    EnemyAffixes.HitPlayer(SourceAffixes, Source, hitPlayer);
                _struck.Add(target);
                Hits++;
                LastHitCrit = crit;
                if (_team == Team.Player && !blocked)
                {
                    Dealer was = Dealers.Push(Dealer);
                    OnPlayerHit(target, damage, crit, dir);
                    Dealers.Pop(was);
                }
                if (!_spent) CarryOn();
                return;
            }

            if (!other.isTrigger && !(_wrapsLeft > 0 && Wrap()) && !(_bouncesLeft > 0 && Bounce(other))) Spend();
        }

        /// <summary>Shots that bounced off a shell since the scene loaded (tests).</summary>
        public static int Deflections { get; private set; }

        /// <summary>
        /// Off a shell (milestone 15): it glances away from the target's centre, goes pale and dies a moment later, with an
        /// aqua spark and a tick where it struck. It can't hit anything else on the way out.
        /// </summary>
        private void Deflect(Damageable target)
        {
            Deflections++;
            Vector2 at = _rb.position;
            Vector2 n = at - (Vector2)target.transform.position;
            n = n.sqrMagnitude > 1e-6f ? n.normalized : -_rb.linearVelocity.normalized;
            Vector2 v = _rb.linearVelocity;
            Vector2 r = Vector2.Reflect(v, n);
            if (Vector2.Dot(r, n) < 0.2f * r.magnitude) r = (r.normalized + n).normalized * r.magnitude;
            _rb.linearVelocity = r * 0.55f;
            _piercesLeft = _ricochetsLeft = _bouncesLeft = _wrapsLeft = 0;
            _struck.Add(target);
            _damage = 0;
            Color c = Color.Lerp(_color, Palette.Locked, 0.6f);
            c.a = 0.55f;
            Tint(c);
            _lifeLeft = Mathf.Min(_lifeLeft, 0.28f);
            FeelService.Burst(at, Palette.AffixShield, 2, 4f);
            target.NoteDeflect(at);
            AudioService.Play(SfxId.HexCrack, 0.16f, 0.25f, 0.06f);
        }

        /// <summary>
        /// The first of the two hits a tough shot takes: it cracks (a white chip flies off), shrinks a little and dims to a
        /// paler, half-see-through shell of itself, so you can see it is one hit from gone.
        /// </summary>
        private void Crack()
        {
            _hitsLeft--;
            Cracked++;
            Vector3 s = transform.localScale;
            transform.localScale = s * 0.78f;
            Color c = Color.Lerp(_color, Palette.Flash, 0.35f);
            c.a = 0.5f;
            Tint(c);
            if (_trail != null) _trail.widthMultiplier *= 0.6f;
            FeelService.Burst(transform.position, Palette.Flash, 4, 4.5f);
            FeelService.Ring(transform.position, 0.35f, Palette.Flash, 0.12f, 0.7f);
            AudioService.Play(SfxId.HexCrack, 0.25f, 0.15f, 0.05f);
        }

        /// <summary>A heavy shot swallowed one of yours: a dull rose splash on its rim (throttled sound).</summary>
        private void Soak(Vector2 at)
        {
            FeelService.Burst(Vector2.Lerp(transform.position, at, 0.6f), Palette.AffixHeavy, 2, 3f);
            AudioService.Play(SfxId.HeavySoak, 0.3f, 0.15f, 0.06f);
        }

        // ---------- Behaviours ----------

        private void OnPlayerHit(Damageable target, int damage, bool crit, Vector2 dir)
        {
            Vector2 at = _rb.position;
            if (crit)
            {
                CritHits++;
                Blast.CritFx(target.transform.position, damage);
                // Ricochet Rapture (milestone 14, sharpened when it lost its +1 ricochet): a crit ricochets on to the next number,
                // and every ricochet crits more and harder (Rapture), up to a few a shot.
                if (_team == Team.Player && !IsFragment && _raptureCritJumps < ComboEffects.RaptureCritJumps &&
                    ComboEffects.Has(Combo.RicochetRapture))
                {
                    _raptureCritJumps++;
                    _ricochetsLeft++;
                }
            }
            if (_shot.Knockback > 0f && target.TryGetComponent(out EnemyController enemy))
                enemy.Shove(dir * (enemy.KnockbackSpeed + _shot.Knockback));
            if (_shot.Elements.Any)
                ElementHits.Apply(target, _shot.Elements, damage, _shot.IsFragment ? StatusRules.FragmentElementChance : 1f);
            // Supercell: every fragment is lightning.
            if (_shot.IsFragment && ComboEffects.Has(Combo.Supercell) && target.TryGetComponent(out StatusEffects st))
            {
                ComboEffects.SupercellChains++;
                st.Shock(_shot.Elements.ShockStun);
                ElementHits.Chain(st, _shot.Elements, damage);
                AudioService.Play(SfxId.Thunder, 0.45f, 0.1f, 0.15f);
            }
            // Event Horizon: a piercing shot drags the number along with it.
            if (_piercesLeft > 0 && ComboEffects.Has(Combo.EventHorizon) && target.TryGetComponent(out EnemyController dragged))
            {
                dragged.Shove(dir * ComboEffects.DragSpeed);
                FeelService.Stream(at, dir * 6f, Palette.VoidRim, 3, 0.15f);
            }
            if (_shot.ExplodeRadius > 0f)
                Blast.Explode(at, _shot.ExplodeRadius, ShotRules.ExplosionDamage(damage, _shot.ExplodeDamage), _team, target, crit,
                    _shot.Elements, StatusRules.BlastElementChance);
            if (_shot.Split > 0 && !_shot.IsFragment) SplitAt(at, dir, target);
        }

        /// <summary>After a hit: ricochet to another number if it can, else pierce on, else stop.</summary>
        private void CarryOn()
        {
            if (_ricochetsLeft > 0 && Ricochet())
            {
                _ricochetsLeft--;
                return;
            }
            if (_piercesLeft > 0)
            {
                _piercesLeft--;
                FeelService.Burst(_rb.position, _color, 2, 3f);
                return;
            }
            Spend();
        }

        private void SplitAt(Vector2 at, Vector2 dir, Damageable target)
        {
            if (_def == null || _def.projectilePrefab == null || PlayerShotsFull) return;
            SplitsDone++;
            ShotStats f = _shot.Fragment();
            bool storm = ComboEffects.Has(Combo.Supercell);
            Color tint = storm ? Color.Lerp(Palette.Shock, Palette.ShockCore, 0.4f) : Color.Lerp(_color, Palette.Flash, 0.45f);
            foreach (Vector2 d in ShotRules.SplitFan(dir, _shot.Split))
            {
                Projectile p = Instantiate(_def.projectilePrefab);
                p.Launch(at, d, _def, f, _team);
                p.Ignore(target);
                p.Tint(tint);
                if (storm) FeelService.Lightning(at, at + d * 1.4f, Palette.Shock, Palette.ShockCore, 0.12f, 0.05f);
            }
            FeelService.Burst(at, tint, 3, 6f);
        }

        /// <summary>Numbers still standing that this shot hasn't hit (fills the shared candidate buffers).</summary>
        private void CollectCandidates()
        {
            CandidatePoints.Clear();
            Candidates.Clear();
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || !e.IsAlive || _struck.Contains(e.Damageable)) continue;
                Candidates.Add(e);
                CandidatePoints.Add(e.Body.position);
            }
        }

        private bool Ricochet()
        {
            Vector2 pos = _rb.position;
            CollectCandidates();
            int i = ShotRules.ChooseNearest(pos, CandidatePoints, ShotRules.RicochetRange);
            if (i < 0) return false;
            EnemyController next = Candidates[i];
            Vector2 to = CandidatePoints[i] - pos;
            float dist = to.magnitude;
            Vector2 dir = dist > 1e-4f ? to / dist : Vector2.up;
            float speed = Mathf.Max(1f, _rb.linearVelocity.magnitude);
            _rb.linearVelocity = dir * speed;
            Face(dir);
            _lifeLeft = Mathf.Max(_lifeLeft, dist / speed + 0.3f);
            _homingTarget = next;
            RicochetsDone++;
            Rapture(pos);
            FeelService.Burst(pos, Color.Lerp(_color, Palette.Flash, 0.5f), 3, 5f);
            AudioService.Play(SfxId.Ricochet, 0.45f, 0.15f, 0.04f);
            return true;
        }

        private bool Bounce(Collider2D wall)
        {
            Vector2 v = _rb.linearVelocity;
            if (v.sqrMagnitude < 1e-6f) return false;
            // The position before this physics step is outside the wall: the closest point on the wall gives the normal.
            Vector2 outside = _lastPos;
            Vector2 closest = wall.ClosestPoint(outside);
            Vector2 n = outside - closest;
            if (n.sqrMagnitude < 1e-8f && _collider != null) n = _collider.Distance(wall).normal;
            if (n.sqrMagnitude < 1e-8f) n = -v;
            n.Normalize();
            if (Vector2.Dot(v, n) > 0f) n = -n;
            Vector2 r = Vector2.Reflect(v, n);
            _rb.position = outside;
            _rb.linearVelocity = r;
            Face(r.normalized);
            _bouncesLeft--;
            Bounces++;
            WallBouncesDone++;
            _struck.Clear(); // on the way back it may hit the same number again
            FeelService.Burst(closest, Color.Lerp(_color, Palette.Flash, 0.4f), 3, 4f);
            Rapture(closest);
            return true;
        }

        /// <summary>
        /// Word Wrap: the shot goes into the wall and comes out of the opposite one on the same line, a bit harder each time
        /// (<see cref="TypingRules.WrapDamage"/>), with a little more time to cross back in. Infinite Scroll: many times.
        /// </summary>
        private bool Wrap()
        {
            EnemySpawner arena = EnemySpawner.Current;
            if (arena == null) return false;
            Vector2 from = _rb.position;
            Vector2 to = TypingRules.WrapPoint(arena.Bounds, from);
            _wrapsLeft--;
            Wraps++;
            WrapsDone++;
            _rb.position = to;
            transform.position = to;
            _lastPos = to;
            if (_trail != null)
            {
                _trail.transform.position = to;
                _trail.Clear();
            }
            _struck.Clear();
            _damage = DamageMath.Roll(TypingRules.WrapDamage(_shot.Damage, Wraps), UnityEngine.Random.value);
            bool scroll = ComboEffects.Has(Combo.InfiniteScroll);
            // Infinite Scroll: every lap renews the shot's pierce (Wrap + Pierce: it keeps going through what it meets).
            if (scroll) _piercesLeft = Mathf.Max(_piercesLeft, Mathf.Max(0, _shot.Pierce));
            // A lap of Infinite Scroll lives long enough to cross the arena; a plain wrap gets a little more time.
            if (scroll) _lifeLeft = Mathf.Max(_lifeLeft, TypingRules.TimeToWall(arena.Bounds, to, _rb.linearVelocity) + 0.15f);
            else _lifeLeft += TypingRules.WrapExtraLife;
            Color c = scroll ? Color.Lerp(_color, Palette.Combo, Mathf.Min(0.8f, 0.15f * Wraps)) : Color.Lerp(_color, Palette.Player, 0.3f);
            if (scroll)
            {
                Tint(c);
                Scale *= 1.05f;
                transform.localScale *= 1.05f;
            }
            FeelService.Burst(from, c, 2, 3f);
            FeelService.Burst(to, c, 3, 4f);
            FeelService.Ring(to, 0.35f + (scroll ? 0.05f * Wraps : 0f), c, 0.12f, 0.3f);
            AudioService.PlayPitched(SfxId.WordWrap, 0.2f, 1f + 0.06f * Mathf.Min(8, Wraps), 0.05f);
            return true;
        }

        private void Home(float dt)
        {
            if (_homingTarget == null || !_homingTarget.IsAlive || Time.time >= _retargetAt)
            {
                _retargetAt = Time.time + 0.12f;
                Vector2 v0 = _rb.linearVelocity;
                if (v0.sqrMagnitude < 1e-6f) return;
                CollectCandidates();
                int i = ShotRules.ChooseHomingTarget(_rb.position, v0.normalized, CandidatePoints);
                _homingTarget = i >= 0 ? Candidates[i] : null;
            }
            if (_homingTarget == null) return;
            Vector2 v = _rb.linearVelocity;
            float speed = v.magnitude;
            if (speed < 1e-3f) return;
            Vector2 dir = ShotRules.SteerToward(v / speed, _homingTarget.Body.position - _rb.position, _shot.Homing * dt);
            _rb.linearVelocity = dir * speed;
            Face(dir);
        }

        private void Face(Vector2 dir)
        {
            if (_glyph || dir.sqrMagnitude < 1e-6f) return;
            _rb.rotation = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        }

        /// <summary>
        /// Milestone 27: erased by something that isn't a shot (the O's launch): gone at once, counted as cleared. A HEAVY shot
        /// can't be erased (returns false).
        /// </summary>
        public bool Erase()
        {
            if (_spent || _heavy) return false;
            ShotsCleared++;
            Spend();
            return true;
        }

        private void Spend()
        {
            if (_spent) return;
            _spent = true;
            EndOfLife();
            Destroy(gameObject);
        }

        // ---------- Combos ----------

        /// <summary>Ricochet Rapture bounces this shot has taken (each one crits more and harder).</summary>
        public int RaptureLevel { get; private set; }

        /// <summary>Ricochet Rapture: every bounce and ricochet makes the shot crit more and harder, and it glows hotter.</summary>
        private void Rapture(Vector2 at)
        {
            if (_team != Team.Player || !ComboEffects.Has(Combo.RicochetRapture)) return;
            RaptureLevel++;
            ComboEffects.RaptureBounces++;
            _shot.CritChance = Mathf.Min(1f, _shot.CritChance + ComboEffects.RaptureCritChance);
            _shot.CritMul += ComboEffects.RaptureCritMul;
            Scale *= 1.1f;
            transform.localScale *= 1.1f;
            Tint(Color.Lerp(_color, Palette.Crit, 0.35f));
            if (_trail != null) _trail.widthMultiplier *= 1.1f;
            FeelService.Burst(at, Palette.Crit, 4 + RaptureLevel, 6f);
            FeelService.Ring(at, 0.5f + 0.1f * RaptureLevel, Palette.Crit, 0.14f, 0.3f);
            AudioService.PlayPitched(SfxId.Rapture, 0.35f, 1f + 0.12f * Mathf.Min(8, RaptureLevel), 0.03f);
        }

        /// <summary>The shot is done (spent or out of range). Event Horizon: if it hit something, a black hole opens where it ends.</summary>
        private void EndOfLife()
        {
            if (_team != Team.Player || Hits <= 0 || IsFragment || !ComboEffects.Has(Combo.EventHorizon)) return;
            Singularity.TrySpawn(_rb != null ? _rb.position : (Vector2)transform.position, ComboEffects.ActiveStats,
                ComboEffects.Instance != null ? ComboEffects.Instance.SwirlSprite : null, FeelService.RingSprite);
        }
    }
}
