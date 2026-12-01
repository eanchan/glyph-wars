using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "(" / ")" — what the two brackets share (milestone 17 split them: 9 → ( <see cref="FenceAbility"/>, 0 → )
    /// <see cref="ChargerAbility"/>; they used to be one power, "(" or ")" by which side of you it stood). Brackets of the same
    /// kind link with zappy electric beams (<see cref="BracketNet"/> decides which); touching a beam hurts and shoves you off
    /// it. A new beam arms for <see cref="BracketRules.ArmSeconds"/> first (thin and dim). Each beam is drawn and checked by
    /// the bracket with the lower instance id. Delete a bracket to break its links.
    /// </summary>
    public abstract class BracketAbility : SymbolAbility
    {
        private const int Segments = 7;
        private static readonly List<BracketAbility> All = new List<BracketAbility>();

        public float BeamHalfWidth = BracketRules.BeamHalfWidth;
        public int BeamDamage = PlayerHp.BracketBeam;

        private readonly Dictionary<BracketAbility, LineRenderer> _beams = new Dictionary<BracketAbility, LineRenderer>();
        private readonly List<BracketAbility> _links = new List<BracketAbility>();
        private readonly List<BracketAbility> _stale = new List<BracketAbility>();
        private readonly HashSet<BracketAbility> _seen = new HashSet<BracketAbility>();

        /// <summary>"(" (the 9) or ")" (the 0).</summary>
        public abstract bool IsOpen { get; }
        public char Glyph => IsOpen ? '(' : ')';
        /// <summary>Who it's linked to by a beam this frame.</summary>
        public IReadOnlyList<BracketAbility> Links
        {
            get
            {
                _links.Clear();
                foreach (BracketNet.Beam b in BracketNet.Beams)
                {
                    if (b.A == this && b.B != null) _links.Add(b.B);
                    else if (b.B == this && b.A != null) _links.Add(b.A);
                }
                return _links;
            }
        }
        public int BeamHits { get; private set; }
        /// <summary>
        /// Milestone 19 ("it should totally eliminate the bullets that try to pass through the zap"): your shots that cross a live
        /// beam (away from the brackets at its ends) are erased, since the scene loaded (tests).
        /// </summary>
        public static int ShotsEaten { get; private set; }
        /// <summary>How far in from each end of a beam it stops eating shots: the brackets stand there and stay shootable.</summary>
        public const float EatEndTrim = 0.75f;
        private static readonly List<Projectile> Crossing = new List<Projectile>();
        public Vector2 Position => transform.position;
        public static IReadOnlyList<BracketAbility> AllBrackets => All;
        /// <summary>Set up and alive (the net skips it otherwise).</summary>
        public bool Ready => Enemy != null && Enemy.IsAlive;
        /// <summary>The player it hunts (the net places fences across the way to them).</summary>
        public PlayerController Target => Player;

        protected virtual void OnEnable() => All.Add(this);

        protected virtual void OnDisable()
        {
            All.Remove(this);
            foreach (LineRenderer lr in _beams.Values)
                if (lr != null) Destroy(lr.gameObject);
            _beams.Clear();
        }

        /// <summary>Its own work each frame (before the beams are drawn).</summary>
        protected virtual void Act() { }

        private void Update()
        {
            BracketNet.Refresh();
            Act();
            DrawBeams();
        }

        private void DrawBeams()
        {
            HashSet<BracketAbility> seen = _seen;
            seen.Clear();
            foreach (BracketNet.Beam b in BracketNet.Beams)
            {
                if (b.A != this || b.B == null) continue;
                seen.Add(b.B);
                LineRenderer lr = BeamTo(b.B);
                Vector2 a = Position, z = b.B.Position;
                DrawBeam(lr, a, z, b.Armed, BeamHalfWidth / BracketRules.BeamHalfWidth);
                if (b.Live)
                {
                    CheckBeam(a, z);
                    EatShots(a, z);
                }
            }
            _stale.Clear();
            foreach (KeyValuePair<BracketAbility, LineRenderer> kv in _beams)
                if (!seen.Contains(kv.Key)) _stale.Add(kv.Key);
            foreach (BracketAbility s in _stale)
            {
                if (_beams[s] != null) Destroy(_beams[s].gameObject);
                _beams.Remove(s);
            }
        }

        /// <summary>Turn the glyph so its open side faces <paramref name="target"/> ("(" opens to +x, ")" to -x).</summary>
        protected void FaceOpenSide(Vector2 target, float rate = 8f)
        {
            Vector2 dir = target - Position;
            if (dir.sqrMagnitude < 1e-4f) return;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (IsOpen ? 0f : 180f);
            Visual.rotation = Quaternion.Slerp(Visual.rotation, Quaternion.Euler(0f, 0f, ang), Mathf.Clamp01(rate * Time.deltaTime));
        }

        /// <summary>The nearest other bracket of its own kind within <paramref name="maxDistance"/> (null if none).</summary>
        protected BracketAbility NearestOfKind(float maxDistance)
        {
            BracketAbility best = null;
            float bestSq = maxDistance * maxDistance;
            foreach (BracketAbility other in All)
            {
                if (other == this || other == null || other.IsOpen != IsOpen || !other.Ready || !other.isActiveAndEnabled) continue;
                float d = (other.Position - Position).sqrMagnitude;
                if (d < bestSq)
                {
                    bestSq = d;
                    best = other;
                }
            }
            return best;
        }

        private LineRenderer BeamTo(BracketAbility other)
        {
            if (_beams.TryGetValue(other, out LineRenderer lr) && lr != null) return lr;
            var go = new GameObject("Beam");
            go.transform.SetParent(transform, false);
            lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Enemy.LineMaterial;
            lr.positionCount = Segments;
            lr.useWorldSpace = true;
            lr.startColor = lr.endColor = Palette.Beam;
            lr.sortingOrder = 4;
            _beams[other] = lr;
            return lr;
        }

        private void CheckBeam(Vector2 a, Vector2 b)
        {
            if (!PlayerAlive) return;
            Vector2 p = Player.transform.position;
            if (Geometry2D.DistanceToSegment(p, a, b) > BeamHalfWidth + Player.CurrentForm.colliderRadius) return;
            Vector2 ab = (b - a).normalized;
            Vector2 push = new Vector2(-ab.y, ab.x);
            if (Vector2.Dot(push, p - a) < 0f) push = -push;
            if (HitPlayer(Scaled(BeamDamage), push, DamageKind.Beam))
            {
                BeamHits++;
                Player.Knockback(push * 6f);
                AudioService.Play(SfxId.Zap, 0.35f, 0.1f);
            }
        }

        /// <summary>Erase every shot of yours crossing the live beam a–b (with a crackle where it hit).</summary>
        public void EatShots(Vector2 a, Vector2 b)
        {
            if (Projectile.PlayerShots <= 0) return;
            Crossing.Clear();
            foreach (Projectile pr in Projectile.Active)
            {
                if (pr == null || pr.Spent || pr.Team != Team.Player) continue;
                Vector2 p = pr.transform.position;
                if (Geometry2D.CrossesBeam(pr.PreviousPosition, p, a, b, BeamHalfWidth, 0.12f * pr.Scale, EatEndTrim)) Crossing.Add(pr);
            }
            foreach (Projectile pr in Crossing)
            {
                Vector2 at = pr.transform.position;
                pr.Erase(Palette.Beam);
                ShotsEaten++;
                FxRandomSpark(at);
            }
            if (Crossing.Count > 0 && Time.time >= _nextEatSound)
            {
                _nextEatSound = Time.time + 0.08f;
                AudioService.Play(SfxId.Zap, 0.18f, 0.2f, 0.25f);
            }
        }

        private float _nextEatSound;

        private static void FxRandomSpark(Vector2 at)
        {
            Feel.FeelService.Burst(at, Palette.Beam, 3, 4f);
            Feel.FeelService.Glow(at, 0.5f, Palette.Beam, 0.12f);
        }

        /// <summary>A zappy beam; while it arms (<paramref name="armed"/> under 1) a thin, dim, flickering thread.</summary>
        private static void DrawBeam(LineRenderer lr, Vector2 a, Vector2 b, float armed, float thick = 1f)
        {
            Vector2 ab = b - a;
            Vector2 n = new Vector2(-ab.y, ab.x).normalized;
            bool live = armed >= 1f;
            float jitterSize = live ? 0.18f : 0.06f;
            for (int i = 0; i < Segments; i++)
            {
                float t = i / (Segments - 1f);
                float jitter = i == 0 || i == Segments - 1 ? 0f : FxRandom.Range(-jitterSize, jitterSize);
                lr.SetPosition(i, a + ab * t + n * jitter);
            }
            Color c = Palette.Beam;
            if (live)
            {
                lr.widthMultiplier = (0.1f + 0.06f * Mathf.PingPong(Time.time * 20f, 1f)) * thick;
                lr.startColor = lr.endColor = c;
            }
            else
            {
                float flicker = Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 1f : 0.5f;
                lr.widthMultiplier = 0.03f + 0.03f * armed;
                lr.startColor = lr.endColor = new Color(c.r, c.g, c.b, (0.25f + 0.35f * armed) * flicker);
            }
        }
    }
}
