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
    /// One of the T's turrets (milestone 22; milestone 25: docs/LETTER_T.md). The plain letter, small and standing, in the T's
    /// colour, on a faint base ring (the mark that it's a turret). While you hold the attack it turns to the cursor and fires the
    /// T's current bolt at that point (every turret's shots meet there); with Tab Complete it fires at its nearest target by
    /// itself (a dark SHIFT key on its way to Σ first, then an open number). The bolts go through the player's
    /// <see cref="Weapon"/>, so every shot card rides on them. Numbers within <see cref="TurretRules.DrawReach"/> go for it
    /// before you (<see cref="EnemyController"/> reads <see cref="DrawFor"/>). It's fragile: a number touching it breaks it,
    /// a couple of enemy shots too (<see cref="TurretRules.HitCost"/>). It breaks into its letter's pieces, or folds up when the
    /// T drops one past the cap. Owned and placed by <see cref="TurretMoveset"/>.
    /// </summary>
    public sealed class Turret : MonoBehaviour
    {
        private static readonly List<Turret> ActiveList = new List<Turret>();
        /// <summary>Every standing turret (not folding, not broken).</summary>
        public static IReadOnlyList<Turret> Active => ActiveList;

        private const float PopSeconds = 0.2f, FoldSeconds = 0.2f, BreakSeconds = 0.45f;

        private TurretMoveset _owner;
        private PlayerController _player;
        private Transform _bodyT;
        private SpriteRenderer _body, _base;
        private Damageable _damageable;
        private CircleCollider2D _collider;
        private EnemyController _target;
        private DarkShiftKey _targetKey;
        private readonly Dictionary<EnemyController, float> _bitten = new Dictionary<EnemyController, float>();
        private float _nextShotAt, _nextLookAt, _bornAt, _endAt = -1f, _lastDrawnAt = -10f, _flashUntil;
        private float _facing;
        private bool _heavy, _folding, _broken, _stacked;

        /// <summary>A T turret (SHIFT): 3 hits, the heavy bolt; else a small t one.</summary>
        public bool Heavy => _heavy;
        public bool Folding => _folding;
        public bool Broken => _broken;
        /// <summary>Standing: it shoots, draws numbers, can be hit.</summary>
        public bool IsAlive => !_folding && !_broken && _damageable != null && !_damageable.IsDead;
        public Vector2 Position => transform.position;
        public Damageable Damageable => _damageable;
        public int Hp => _damageable != null && _damageable.Health != null ? _damageable.Health.Current : 0;
        public int MaxHp => _damageable != null && _damageable.Health != null ? _damageable.Health.Max : 0;
        /// <summary>Tab Complete's target (a number), or null.</summary>
        public EnemyController Target => _target;
        /// <summary>Tab Complete's target when it's a dark SHIFT key on its way to Σ (D6), or null.</summary>
        public DarkShiftKey TargetKey => _targetKey;
        /// <summary>Where it last aimed (the cursor, or its own target), and whether it's aiming now.</summary>
        public Vector2 AimedAt { get; private set; }
        public bool Aiming { get; private set; }
        public float FacingDegrees => _facing;
        /// <summary>Volleys it fired, bites numbers took out of it, and whether it's in a Tab Stack (another turret close).</summary>
        public int Volleys { get; private set; }
        public int Bites { get; private set; }
        public bool Stacked => _stacked;
        /// <summary>A number went for it a moment ago.</summary>
        public bool Drawing => Time.time - _lastDrawnAt < 0.25f;

        /// <summary>Spawned standing at <paramref name="at"/> (with its drop pop unless <paramref name="pop"/> is false: the bench).</summary>
        public static Turret Create(TurretMoveset owner, PlayerController player, Vector2 at, bool heavy, bool pop = true)
        {
            var go = new GameObject(heavy ? "Turret_T" : "Turret_t");
            go.transform.position = at;
            var t = go.AddComponent<Turret>();
            t.Build(owner, player, heavy, pop);
            return t;
        }

        private void Build(TurretMoveset owner, PlayerController player, bool heavy, bool pop)
        {
            _owner = owner;
            _player = player;
            _heavy = heavy;
            _bornAt = pop ? Time.time : Time.time - PopSeconds;
            _facing = 0f; // upright

            var rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            _collider = gameObject.AddComponent<CircleCollider2D>();
            _collider.isTrigger = true;
            _damageable = gameObject.AddComponent<Damageable>();
            _damageable.Init(TurretRules.MaxHits(Stats, heavy), Team.Player, TurretRules.HitGrace);
            // Milestone 25: its HP counts hits. A touch takes all of a bare turret's, anything else one.
            _damageable.AdjustIncoming = (amount, kind, _) => TurretRules.HitCost(kind, amount, _heavy);
            _damageable.Damaged += OnDamaged;
            _damageable.Died += OnBroken;
            _damageable.Glanced += OnGlanced;

            var baseGo = new GameObject("Base");
            baseGo.transform.SetParent(transform, false);
            _base = baseGo.AddComponent<SpriteRenderer>();
            _base.sprite = player != null ? player.RingSprite : null;
            _base.sortingOrder = 2;

            var body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            _bodyT = body.transform;
            _body = body.AddComponent<SpriteRenderer>();
            _body.sortingOrder = 3;
            ApplyForm(silent: true);
            ActiveList.Add(this);
            if (pop) transform.localScale = Vector3.zero;
        }

        private PlayerStats Stats => _player != null ? _player.Stats : null;
        private LetterForm Form => _player == null || _player.Character == null ? null
            : _heavy ? _player.Character.upperForm : _player.Character.lowerForm;

        /// <summary>The SHIFT (or its end): a t becomes a heavy T and back, keeping the share of HP it had.</summary>
        public void SetHeavy(bool heavy)
        {
            if (heavy == _heavy || !IsAlive) return;
            float frac = MaxHp > 0 ? Hp / (float)MaxHp : 1f;
            _heavy = heavy;
            int max = TurretRules.MaxHits(Stats, heavy);
            _damageable.Health.SetMax(max);
            int want = Mathf.Clamp(Mathf.CeilToInt(frac * max), 1, max);
            if (Hp > want) _damageable.Health.TakeDamage(Hp - want);
            else if (Hp < want) _damageable.Health.Heal(want - Hp);
            ApplyForm(silent: false);
        }

        /// <summary>Reinforced Stem taken mid-run (the LAB): the new max, healed by the difference.</summary>
        public void RefreshMaxHp()
        {
            if (!IsAlive) return;
            int max = TurretRules.MaxHits(Stats, _heavy);
            if (max == MaxHp) return;
            int gain = max - MaxHp;
            _damageable.Health.SetMax(max);
            if (gain > 0) _damageable.Health.Heal(gain);
        }

        private void ApplyForm(bool silent)
        {
            LetterForm f = Form;
            if (f != null && f.turretSprite != null) _body.sprite = f.turretSprite;
            float scale = f != null ? f.turretScale : (_heavy ? 0.75f : 0.6f);
            _bodyT.localScale = Vector3.one * scale;
            _collider.radius = _heavy ? 0.42f : 0.34f;
            _base.transform.localScale = Vector3.one * (_heavy ? 0.95f : 0.8f);
            if (silent) return;
            FeelService.Ring(Position, _heavy ? 0.8f : 0.6f, BodyColor, 0.16f, 0.4f);
        }

        /// <summary>The share of its hits left (1 = untouched): the base ring reddens as it goes.</summary>
        public float HitsLeft => MaxHp > 0 ? Hp / (float)MaxHp : 0f;

        private Color BodyBase => Form != null ? Form.color : (_heavy ? Palette.PlayerTUpper : Palette.PlayerT);

        private Color BodyColor
        {
            get
            {
                if (_player != null && _player.CapsLocked)
                {
                    Color caps = Form != null ? Form.capsColor : Palette.Accent;
                    return Color.Lerp(caps, Palette.Flash, 0.2f * (0.5f + 0.5f * Mathf.Sin(Time.time * 12f + Position.x)));
                }
                return BodyBase;
            }
        }

        // ---------- Every frame ----------

        private void Update()
        {
            if (_owner == null || _player == null)
            {
                Destroy(gameObject);
                return;
            }
            float now = Time.time;
            if (_folding || _broken)
            {
                Ending(now);
                return;
            }
            float pop = Mathf.Clamp01((now - _bornAt) / PopSeconds);
            transform.localScale = Vector3.one * (pop < 1f ? Ease.OutBack(pop) : 1f);
            _stacked = _player.Stats.Has(Combo.TabStack) && _owner.HasNeighbour(this);
            Color c = now < _flashUntil ? Palette.Flash : BodyColor;
            if (_stacked) c = Color.Lerp(c, Palette.Combo, 0.3f);
            _body.color = c;
            float drawPulse = Drawing ? 0.45f + 0.25f * Mathf.Sin(now * 10f) : 0.3f;
            Color ring = _stacked ? Palette.Combo : Color.Lerp(Palette.Danger, BodyBase, HitsLeft >= 0.999f ? 1f : HitsLeft * 0.6f);
            _base.color = new Color(ring.r, ring.g, ring.b, HitsLeft >= 0.999f ? drawPulse : Mathf.Max(drawPulse, 0.6f));
            if (_player.Damageable.IsDead) return;

            bool auto = _player.Stats.TabComplete;
            if (auto && now >= _nextLookAt)
            {
                _nextLookAt = now + 0.1f;
                PickTarget();
            }
            else if (!auto)
            {
                _target = null;
                _targetKey = null;
            }
            Vector2? nearest = null;
            if (_targetKey != null && _targetKey.IsAlive) nearest = _targetKey.transform.position;
            else if (_target != null && _target.IsAlive) nearest = Position + Lead(_target);
            bool held = _owner.Holding;
            Vector2? point = TurretRules.AimPoint(Position, held, _owner.Cursor, auto, nearest, TurretRules.Reach(Stats));
            Aiming = point.HasValue;
            if (!point.HasValue) return;
            AimedAt = point.Value;
            // The letter stands upright (milestone 25: a plain t / T, no barrel); its shots leave it toward the point.
            if (now < _nextShotAt || !AimMath.TryGetFacingAngle(Position, point.Value, out float want)) return;
            Fire(AimMath.UpFromAngle(want), now);
        }

        /// <summary>
        /// Tab Complete: the nearest target in reach, a dark SHIFT key on its way to Σ first (milestone 25: they were skipped),
        /// then an open number before Σ in its shell.
        /// </summary>
        private void PickTarget()
        {
            float reach = TurretRules.Reach(Stats);
            Vector2 me = Position;
            _target = null;
            _targetKey = null;
            float best = float.MaxValue;
            SigmaBoss sigma = SigmaBoss.Current;
            if (sigma != null)
                foreach (DarkShiftKey k in sigma.DarkKeys)
                {
                    if (k == null || !k.IsAlive) continue;
                    float d = Vector2.Distance(k.transform.position, me);
                    if (d > reach) continue;
                    float score = TurretRules.TargetScore(d, true, false);
                    if (score < best)
                    {
                        best = score;
                        _targetKey = k;
                    }
                }
            if (_targetKey != null) return;
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || !e.IsAlive) continue;
                if (e.Boss != null && e.Boss.Divided) continue; // Σ's body is hidden while its copies fight
                float d = Vector2.Distance(e.transform.position, me);
                if (d > reach) continue;
                float score = TurretRules.TargetScore(d, false, e.Damageable.DeflectsShots);
                if (score < best)
                {
                    best = score;
                    _target = e;
                }
            }
        }

        /// <summary>Where to point: a little ahead of where it's going.</summary>
        private Vector2 Lead(EnemyController e)
        {
            Vector2 to = (Vector2)e.transform.position - Position;
            WeaponDefinition def = _player.CurrentWeapon;
            float speed = def != null ? def.projectileSpeed * Mathf.Max(0.3f, Stats.ShotSpeedMul) : 18f;
            if (e.Body != null && speed > 0.1f) to += e.Body.linearVelocity * (to.magnitude / speed * 0.85f);
            return to;
        }

        private void Fire(Vector2 dir, float now)
        {
            WeaponDefinition def = _player.CurrentWeapon;
            Weapon gun = _player.Weapon;
            if (def == null || gun == null) return;
            ShotStats shot = gun.ShotFor(def);
            // Milestone 25: many turrets, each weaker (a slower gun than the letter's own).
            _nextShotAt = now + TurretRules.FireInterval(shot.FireInterval);
            // Tab Stack: next to another turret, every shot comes as a volley of one more.
            if (_stacked) shot.Count += 1;
            float muzzle = (_heavy ? 0.42f : 0.32f) * transform.localScale.x;
            Dealer was = Dealers.Push(Dealer.Turret);
            gun.FireVolley(def, Position + dir * muzzle, dir, shot);
            Dealers.Pop(was);
            Volleys++;
            _owner.NoteVolley();
            _bodyT.localScale = Vector3.one * ((Form != null ? Form.turretScale : 0.6f) * 0.9f);
            _bodyT.localPosition = -(Vector3)(dir * 0.06f);
            StartCoroutine(Recoil());
            AudioService.Play(def.fireSfx, _heavy ? 0.24f : 0.16f, 0.1f, 0.06f);
        }

        private IEnumerator Recoil()
        {
            yield return null;
            yield return null;
            if (_bodyT == null) yield break;
            _bodyT.localScale = Vector3.one * (Form != null ? Form.turretScale : 0.6f);
            _bodyT.localPosition = Vector3.zero;
        }

        // ---------- Drawing fire, bites ----------

        /// <summary>The turret that draws a number at <paramref name="at"/> away from you: the nearest standing one in draw reach.</summary>
        public static Turret DrawFor(Vector2 at, PlayerStats stats)
        {
            if (ActiveList.Count == 0) return null;
            float reach = TurretRules.DrawReach(stats);
            float best = reach * reach;
            Turret pick = null;
            foreach (Turret t in ActiveList)
            {
                if (t == null || !t.IsAlive) continue;
                float d = (t.Position - at).sqrMagnitude;
                if (d <= best)
                {
                    best = d;
                    pick = t;
                }
            }
            return pick;
        }

        /// <summary>The nearest standing turret to <paramref name="at"/>, any distance (null: none).</summary>
        public static Turret Nearest(Vector2 at)
        {
            Turret pick = null;
            float best = float.MaxValue;
            foreach (Turret t in ActiveList)
            {
                if (t == null || !t.IsAlive) continue;
                float d = (t.Position - at).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    pick = t;
                }
            }
            return pick;
        }

        /// <summary>A number is coming for it (the base ring pulses; Decoy reads it).</summary>
        public void NoteDrawn() => _lastDrawnAt = Time.time;

        private void OnTriggerStay2D(Collider2D other)
        {
            if (!IsAlive) return;
            EnemyController e = other.GetComponentInParent<EnemyController>();
            if (e == null || !e.IsAlive || !e.CanAct || e.IsDummy || e.ContactDamage <= 0) return;
            float now = Time.time;
            if (_bitten.TryGetValue(e, out float next) && now < next) return;
            _bitten[e] = now + TurretRules.BiteInterval;
            int bite = e.ContactDamage; // a touch: HitCost takes all of a bare turret's hits
            Vector2 dir = Position - e.Body.position;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.up;
            if (_damageable.ApplyDamage(bite, Team.Enemy, dir, DamageKind.Contact, false, e.SourceKey)) Bites++;
        }

        private void OnDamaged(DamageInfo info)
        {
            _flashUntil = Time.time + 0.07f;
            if (!_damageable.IsDead) FeelService.Burst(Position, BodyBase, 3, 3f);
            _owner?.NoteHit(info.Amount);
        }

        private void OnGlanced(DamageInfo info)
        {
            FeelService.Burst(Position, Palette.AffixArmored, 3, 4f);
            AudioService.Play(SfxId.Clank, 0.25f, 0.1f, 0.06f);
        }

        // ---------- Going ----------

        /// <summary>
        /// Folded up (the T dropped one past the cap): it squashes away where it stood, bursting first with Tab Bomb (for the share
        /// of hits it had left). The moveset drops the new one where you are.
        /// </summary>
        public void Fold()
        {
            if (_folding || _broken) return;
            float share = HitsLeft;
            _folding = true;
            Leave();
            AudioService.Play(SfxId.TurretFold, 0.35f, 0.08f, 0.05f);
            FeelService.Ring(Position, _heavy ? 0.7f : 0.55f, BodyBase, 0.14f, 1f);
            TabBomb(share);
        }

        /// <summary>Taken off the field at once, no effects (the moveset going: a new letter, the bench).</summary>
        public void Remove()
        {
            Leave();
            Destroy(gameObject);
        }

        private void OnBroken(Damageable _)
        {
            if (_broken || _folding) return;
            _broken = true;
            Leave();
            // Its letter's pieces: the crossbar and the stem fly apart, plus a burst in its colour.
            FeelService.Burst(Position, BodyBase, 14, 7f);
            FeelService.Burst(Position, Palette.Flash, 5, 5f);
            FeelService.Shake(0.18f);
            AudioService.Play(SfxId.ShieldBreak, 0.45f, 0.12f, 0.05f);
            _owner?.NoteBroken(this);
            TabBomb(1f);
            SpawnPieces();
        }

        private void Leave()
        {
            _endAt = Time.time;
            ActiveList.Remove(this);
            if (_collider != null) _collider.enabled = false;
            if (_base != null) _base.enabled = false;
        }

        private void Ending(float now)
        {
            float k = (now - _endAt) / (_folding ? FoldSeconds : BreakSeconds);
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            if (_folding)
            {
                // Squashes down flat and narrows: folding up.
                transform.localScale = new Vector3(1f - 0.6f * k, Mathf.Max(0.02f, 1f - k * k * k), 1f);
                _body.color = Faded(BodyBase, 1f - k);
            }
            else if (_body != null) _body.enabled = false;
        }

        private static Color Faded(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        private void SpawnPieces()
        {
            Sprite pixel = _player != null ? _player.PixelSprite : null;
            if (pixel == null) return;
            float s = _heavy ? 1.25f : 1f;
            // A T is a bar across a stem.
            Piece(pixel, new Vector2(0f, 0.16f) * s, new Vector2(0.42f, 0.09f) * s, new Vector2(-1.5f, 3.2f), 260f);
            Piece(pixel, new Vector2(0f, -0.06f) * s, new Vector2(0.09f, 0.36f) * s, new Vector2(1.8f, 1.6f), -320f);
        }

        private void Piece(Sprite pixel, Vector2 local, Vector2 size, Vector2 velocity, float spin)
        {
            var go = new GameObject("Piece");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = AimMath.Rotate(local, _facing);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, _facing);
            go.transform.localScale = new Vector3(size.x, size.y, 1f); // the pixel sprite is a 1-unit square
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = BodyBase;
            sr.sortingOrder = 3;
            StartCoroutine(Fly(go.transform, sr, AimMath.Rotate(velocity, _facing), spin));
        }

        private IEnumerator Fly(Transform piece, SpriteRenderer sr, Vector2 v, float spin)
        {
            Color c = sr.color;
            for (float t = 0f; t < BreakSeconds && piece != null; t += Time.deltaTime)
            {
                piece.position += (Vector3)(v * Time.deltaTime);
                v *= 0.9f;
                piece.Rotate(0f, 0f, spin * Time.deltaTime);
                sr.color = new Color(c.r, c.g, c.b, 1f - t / BreakSeconds);
                yield return null;
            }
        }

        /// <summary>Tab Bomb: the turret bursts as it goes (a break: in full; a fold: for the <paramref name="share"/> of hits it had).</summary>
        private void TabBomb(float share)
        {
            int level = Stats != null ? Stats.TabBombLevel : 0;
            int damage = TurretRules.TabBombDamage(_heavy, share, level);
            if (damage <= 0) return;
            float reach = TurretRules.TabBombReach(level);
            // Blast.Explode draws the blast (and Firestorm / Plague ride it); a burst in the turret's colour on top.
            Blast.Explode(Position, reach, damage, Team.Player, dealer: Dealer.TabBomb);
            FeelService.Burst(Position, BodyBase, 6, 8f);
            _owner?.NoteTabBomb();
        }

        private void OnDestroy()
        {
            ActiveList.Remove(this);
            if (_damageable != null)
            {
                _damageable.Damaged -= OnDamaged;
                _damageable.Died -= OnBroken;
                _damageable.Glanced -= OnGlanced;
            }
        }
    }
}
