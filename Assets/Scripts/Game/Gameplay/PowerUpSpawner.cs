using System;
using System.Collections.Generic;
using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Keeps a few SHIFT power-ups on the field, respawning taken ones after a delay at fresh spots. Also applies the
    /// player's key upgrades: the magnet (Autocomplete) pulls nearby keys in, and Num Lock keeps fresh keys away from
    /// the numbers for a few seconds.
    /// </summary>
    public sealed class PowerUpSpawner : MonoBehaviour
    {
        [SerializeField] private PowerUp prefab;
        [SerializeField] private EnemySpawner arena;
        [SerializeField, Min(0)] private int maxActive = 7;
        [SerializeField, Min(0f)] private float respawnDelay = 3f;
        [Tooltip("Keys spawn at least this far from the player, other keys and every enemy, so it's a fair race.")]
        [SerializeField, Min(0f)] private float minSpacing = 4.5f;

        private readonly List<PowerUp> _live = new List<PowerUp>();
        private readonly List<float> _pending = new List<float>();
        private readonly List<Vector2> _avoid = new List<Vector2>();
        private Transform _player;
        private System.Random _rng = new System.Random(1);
        private bool _running;

        public int ActiveCount
        {
            get
            {
                _live.RemoveAll(p => p == null);
                return _live.Count;
            }
        }

        public float RespawnDelay { get => respawnDelay; set => respawnDelay = value; }
        /// <summary>Most keys kept on the field (the boss fight keeps fewer: CAPS LOCK is a treat there, not a constant).</summary>
        public int MaxActive { get => maxActive; set => maxActive = Mathf.Max(0, value); }
        /// <summary>Keys dropped by deleted numbers (Drop Cap) since the scene loaded.</summary>
        public int KeysDropped { get; private set; }
        /// <summary>Most keys on the field at once, counting drops.</summary>
        public const int DropHeadroom = 3;
        /// <summary>Paused between waves: nothing respawns.</summary>
        public bool Paused { get; set; }

        /// <summary>Keys keep coming even when every number on the field is a symbol (an endless SYMBOL RUSH: they are yours).</summary>
        public bool FeedSymbols { get; set; }

        /// <summary>Keys only appear while some number is still unshifted (no point feeding a field of symbols).</summary>
        public bool AnyoneToShift
        {
            get
            {
                if (FeedSymbols && arena.AliveCount > 0) return true;
                foreach (EnemyController e in arena.Alive)
                    if (e != null && !e.IsSymbol) return true;
                return false;
            }
        }

        /// <summary>Remove every key on the field (end of a wave).</summary>
        public void ClearAll()
        {
            foreach (PowerUp p in _live)
                if (p != null) Destroy(p.gameObject);
            _live.Clear();
            _pending.Clear();
            foreach (PowerUp p in _freed)
                if (p != null) Destroy(p.gameObject);
            _freed.Clear();
        }

        private readonly List<PowerUp> _freed = new List<PowerUp>();
        /// <summary>Freed keys on the field now (Σ's dark keys you shot down; milestone 15).</summary>
        public int FreedCount
        {
            get
            {
                _freed.RemoveAll(p => p == null);
                return _freed.Count;
            }
        }

        /// <summary>
        /// Milestone 15: a dark SHIFT key you shot down becomes a freed key at <paramref name="position"/>: a normal key only you
        /// can take (it doesn't count toward the field's keys), drifting to you with a white halo (<see cref="FreedKey"/>).
        /// </summary>
        public PowerUp SpawnFreed(Vector2 position, Sprite ring = null, Sprite fill = null)
        {
            PowerUp p = Instantiate(prefab, position, Quaternion.identity, transform);
            p.Freed = true;
            p.EnemyLockedUntil = float.MaxValue;
            p.Collected += OnFreedCollected;
            _freed.Add(p);
            p.gameObject.AddComponent<FreedKey>().Init(Player, ring, fill);
            return p;
        }

        private void OnFreedCollected(PowerUp p, IPowerUpCollector by)
        {
            p.Collected -= OnFreedCollected;
            _freed.Remove(p);
            AnyCollected?.Invoke(p, by);
        }

        /// <summary>Top the field back up to the maximum (start of a wave).</summary>
        public void Refill()
        {
            if (!_running || !AnyoneToShift) return;
            for (int i = ActiveCount; i < maxActive; i++) SpawnRandom();
        }
        public event Action<PowerUp, IPowerUpCollector> AnyCollected;

        public void Begin(Transform player, int seed)
        {
            _player = player;
            _rng = new System.Random(seed);
            _running = true;
            for (int i = ActiveCount; i < maxActive; i++) SpawnRandom();
        }

        public void Stop() => _running = false;

        /// <summary>Back to work after <see cref="Stop"/> (a won story run carried on into endless).</summary>
        public void Resume()
        {
            if (_player != null) _running = true;
        }

        /// <summary>Base pull speed of the key magnet (units/s); keys speed up as they close in.</summary>
        public const float MagnetSpeed = 7f;
        private const float MagnetDeliverDistance = 0.6f;

        private PlayerController Player => arena != null ? arena.Player : null;

        private void Update()
        {
            PullKeys();
            if (!_running || Paused) return;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pending[i]) continue;
                _pending.RemoveAt(i);
                if (ActiveCount < maxActive && AnyoneToShift) SpawnRandom();
            }
        }

        public PowerUp SpawnRandom()
        {
            _avoid.Clear();
            if (_player != null) _avoid.Add(_player.position);
            foreach (PowerUp p in _live)
                if (p != null) _avoid.Add(p.transform.position);
            foreach (EnemyController e in arena.Alive)
                if (e != null) _avoid.Add(e.transform.position);
            Vector2 pos = SpawnPlanner.PickPoint(arena.Bounds, 2f, _avoid, minSpacing, _rng);
            PowerUp key = SpawnAt(pos);
            // Milestone 26 (E6): a key appearing on the field types in under a spawn mark, so you see where it came.
            if (key != null) key.Arrive(Feel.FeelService.RingSprite);
            return key;
        }

        /// <summary>Autocomplete: keys inside the player's magnet radius fly to them and are delivered on arrival.</summary>
        private void PullKeys()
        {
            PlayerController player = Player;
            if (player == null || player.KeyMagnetRadius <= 0f || !player.CanCollectPowerUps) return;
            float radius = player.KeyMagnetRadius;
            Vector2 me = player.transform.position;
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                PowerUp key = _live[i];
                if (key == null || key.Taken) continue;
                Vector2 pos = key.transform.position;
                float d = Vector2.Distance(pos, me);
                if (d > radius) continue;
                if (d <= MagnetDeliverDistance + player.BodyRadius)
                {
                    key.TryGiveTo(player);
                    continue;
                }
                float speed = MagnetSpeed * (1f + 2f * (1f - d / radius));
                key.transform.position = Vector2.MoveTowards(pos, me, speed * Time.deltaTime);
            }
        }

        /// <summary>Drop Cap: a deleted number leaves a key behind (if the field isn't already full of them).</summary>
        public PowerUp SpawnDrop(Vector2 position)
        {
            if (ActiveCount >= maxActive + DropHeadroom) return null;
            Rect b = arena != null ? arena.Bounds : new Rect(-1000f, -1000f, 2000f, 2000f);
            position = new Vector2(Mathf.Clamp(position.x, b.xMin + 1f, b.xMax - 1f), Mathf.Clamp(position.y, b.yMin + 1f, b.yMax - 1f));
            PowerUp p = SpawnAt(position);
            KeysDropped++;
            Feel.FeelService.Burst(position, Palette.PowerUp, 10, 5f);
            Feel.FeelService.Ring(position, 0.9f, Palette.PowerUp, 0.25f, 0.3f);
            return p;
        }

        public PowerUp SpawnAt(Vector2 position)
        {
            PowerUp p = Instantiate(prefab, position, Quaternion.identity, transform);
            PlayerController player = Player;
            if (player != null && player.Stats.KeyGrabDelay > 0f) p.EnemyLockedUntil = Time.time + player.Stats.KeyGrabDelay;
            p.Collected += OnCollected;
            _live.Add(p);
            return p;
        }

        private void OnCollected(PowerUp p, IPowerUpCollector by)
        {
            p.Collected -= OnCollected;
            _live.Remove(p);
            if (_running) _pending.Add(Time.time + respawnDelay);
            AnyCollected?.Invoke(p, by);
        }
    }
}
