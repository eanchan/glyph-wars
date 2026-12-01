using System;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>Anything that can pick up a power-up. Return false to ignore it (it stays on the field).</summary>
    public interface IPowerUpCollector
    {
        bool TryCollectPowerUp(PowerUp powerUp);
    }

    /// <summary>
    /// A SHIFT key lying on the battlefield. The player who grabs it goes UPPERCASE for a while; a digit that grabs it
    /// shifts into its symbol for good. Digits sense these and race you for them.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class PowerUp : MonoBehaviour
    {
        private static readonly List<PowerUp> ActiveList = new List<PowerUp>();

        [SerializeField] private Transform visual;

        private bool _taken;
        private float _phase;
        private SpriteRenderer _sprite;
        private CircleCollider2D _trigger;
        private bool _wasLocked;
        private static readonly Collider2D[] Overlaps = new Collider2D[16];

        /// <summary>Num Lock: numbers can't take this key before this time (it shows pale and blinks).</summary>
        public float EnemyLockedUntil
        {
            get => _lockedUntil;
            set
            {
                _lockedUntil = value;
                if (LockedForEnemies) _wasLocked = true; // released (and handed over) in Update
            }
        }
        private float _lockedUntil = float.MinValue;
        public bool LockedForEnemies => Time.time < EnemyLockedUntil;
        public bool Taken => _taken;
        /// <summary>A key freed from Σ's dark SHIFT (milestone 15): only yours, drifting to you, with a white shimmer.</summary>
        public bool Freed { get; set; }

        /// <summary>
        /// Milestone 26 (E6: "the same for the SHIFT keys appearing"): a key that has just appeared types in over this long, under
        /// a spawn mark (a ring closing, a text cursor): it's there (and can be taken) at once, but you see it arrive.
        /// </summary>
        public const float ArriveSeconds = 0.7f;
        private float _arriveFrom = float.MinValue;
        /// <summary>It's still typing in (tests).</summary>
        public bool Arriving => Time.time < _arriveFrom + ArriveSeconds;

        /// <summary>Show this key arriving: its spawn mark, and the key typing in under it.</summary>
        public void Arrive(Sprite ring)
        {
            _arriveFrom = Time.time;
            SpawnTelegraph.Show(transform.position, null, ring, Palette.PowerUp, ArriveSeconds).ForKey = true;
        }

        /// <summary>Power-ups currently on the field (self-maintained; safe across scene reloads).</summary>
        public static IReadOnlyList<PowerUp> Active => ActiveList;

        public event Action<PowerUp, IPowerUpCollector> Collected;

        /// <param name="skipEnemyLocked">Ignore keys numbers can't take yet (Num Lock), so digits don't camp on them.</param>
        public static PowerUp Nearest(Vector2 position, float maxDistance, bool skipEnemyLocked = false)
        {
            PowerUp best = null;
            float bestSq = maxDistance * maxDistance;
            foreach (PowerUp p in ActiveList)
            {
                if (p == null || p._taken || (skipEnemyLocked && p.LockedForEnemies)) continue;
                float d = ((Vector2)p.transform.position - position).sqrMagnitude;
                if (d < bestSq)
                {
                    bestSq = d;
                    best = p;
                }
            }
            return best;
        }

        private void Awake()
        {
            if (visual != null) _sprite = visual.GetComponent<SpriteRenderer>();
            _trigger = GetComponent<CircleCollider2D>();
        }

        private void OnEnable()
        {
            ActiveList.Add(this);
            _phase = UnityEngine.Random.value * 10f;
        }

        private void OnDisable() => ActiveList.Remove(this);

        private void Update()
        {
            _phase += Time.deltaTime;
            if (_wasLocked && !LockedForEnemies)
            {
                _wasLocked = false;
                GiveToWhoeverIsHere();
            }
            // Milestone 11 (seen in a soak): a key only offered itself on touch, so one you were standing on while you couldn't
            // take it (SHIFTed) stayed under you for good once the SHIFT ended, and the bot, heading for the nearest key, parked
            // on it for minutes. Whoever is still on it gets another go a few times a second.
            if (!_taken && Time.time >= _nextRetry)
            {
                _nextRetry = Time.time + RetrySeconds;
                GiveToWhoeverIsHere();
            }
            if (visual == null) return;
            float arrive = Mathf.Clamp01((Time.time - _arriveFrom) / ArriveSeconds);
            visual.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(_phase * 5f)) * Mathf.Lerp(0.55f, 1f, Ease.OutBack(arrive));
            visual.localPosition = Vector3.up * (0.1f * Mathf.Sin(_phase * 2.2f));
            if (_sprite != null)
                _sprite.color = Freed ? Color.Lerp(Palette.PowerUp, Palette.Flash, 0.2f + 0.2f * Mathf.Sin(_phase * 8f))
                    : LockedForEnemies
                    ? Color.Lerp(Palette.PowerUp, Palette.Flash, 0.45f + 0.25f * Mathf.Sin(_phase * 9f))
                    : Palette.PowerUp;
            if (_sprite != null && arrive < 1f)
            {
                // Typing in: nothing for a beat, then a few flickers, then solid.
                float a = arrive < 0.25f ? 0f : arrive < 0.75f ? (Mathf.Sin(Time.time * 55f) > -0.2f ? 0.85f : 0.25f) : 1f;
                Color c = _sprite.color;
                _sprite.color = new Color(c.r, c.g, c.b, a);
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => TryGiveTo(other.GetComponentInParent<IPowerUpCollector>());

        /// <summary>How often a key offers itself again to whoever is standing on it.</summary>
        public const float RetrySeconds = 0.2f;
        private float _nextRetry;

        /// <summary>A number sitting on a locked key takes it the moment the lock runs out.</summary>
        private void GiveToWhoeverIsHere()
        {
            if (_trigger == null) return;
            float r = _trigger.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.y);
            var filter = new ContactFilter2D { useTriggers = false };
            int n = Physics2D.OverlapCircle(transform.position, r, filter, Overlaps);
            for (int i = 0; i < n && !_taken; i++)
                if (Overlaps[i] != null) TryGiveTo(Overlaps[i].GetComponentInParent<IPowerUpCollector>());
        }

        /// <summary>Hand this key to a collector (on touch, or when a magnet delivers it). True if it was taken.</summary>
        public bool TryGiveTo(IPowerUpCollector collector)
        {
            if (_taken || collector == null || !collector.TryCollectPowerUp(this)) return false;

            _taken = true;
            FeelService.Burst(transform.position, Palette.PowerUp, 12, 6f);
            Collected?.Invoke(this, collector);
            Destroy(gameObject);
            return true;
        }
    }
}
