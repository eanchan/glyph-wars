using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// A freed SHIFT key (milestone 15): a dark key you shot down. It's a normal key (collected like one, numbers can't take
    /// it) with a white halo and sparkles round it, and chain shards flying off as it breaks free, and it drifts to you.
    /// If you can't take it yet (SHIFTed), it waits beside you for a while. Added to a <see cref="PowerUp"/> by
    /// <see cref="PowerUpSpawner.SpawnFreed"/>.
    /// </summary>
    [RequireComponent(typeof(PowerUp))]
    public sealed class FreedKey : MonoBehaviour
    {
        private PowerUp _key;
        private PlayerController _player;
        private SpriteRenderer _halo, _light;
        private float _t, _waited, _orbit;

        /// <summary>Freed keys that reached you (tests).</summary>
        public static int Delivered { get; private set; }

        public void Init(PlayerController player, Sprite ring, Sprite fill)
        {
            _key = GetComponent<PowerUp>();
            _player = player;
            _orbit = Random.value * 360f;
            _light = Child("Light", fill, 2, 1.05f);
            _halo = Child("Halo", ring, 2, 2.2f);
            // It breaks free: chain shards and a white flash.
            FeelService.Burst(transform.position, Palette.Flash, 12, 7f);
            FeelService.Ring(transform.position, 1.6f, Palette.Flash, 0.25f, 0.2f);
        }

        private SpriteRenderer Child(string name, Sprite s, int order, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            return sr;
        }

        private void Update()
        {
            if (_key == null || _key.Taken) return;
            _t += Time.deltaTime;
            Look();
            if (_player == null || _player.Damageable.IsDead) return;
            Vector2 me = transform.position, you = _player.transform.position;
            float d = Vector2.Distance(me, you);
            if (_player.CanCollectPowerUps)
            {
                // To you, faster as it closes in; delivered on arrival.
                if (d <= 0.6f + _player.BodyRadius)
                {
                    if (_key.TryGiveTo(_player)) Delivered++;
                    return;
                }
                float speed = SigmaRules.FreedKeySpeed * (1f + 1.6f * Mathf.Clamp01(1f - d / 10f)) * Mathf.Clamp01(_t / 0.35f + 0.2f);
                transform.position = Vector2.MoveTowards(me, you, speed * Time.deltaTime);
                return;
            }
            // You can't take it yet: it waits beside you, circling.
            _waited += Time.deltaTime;
            _orbit += 140f * Time.deltaTime;
            float a = _orbit * Mathf.Deg2Rad;
            Vector2 spot = you + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.5f;
            transform.position = Vector2.MoveTowards(me, spot, 9f * Time.deltaTime);
            if (_waited >= SigmaRules.FreedKeyWait)
            {
                FeelService.Burst(me, Palette.PowerUp, 8, 3f);
                Destroy(gameObject);
            }
        }

        private void Look()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(_t * 8f);
            if (_halo != null)
            {
                _halo.transform.localScale = Vector3.one * (1.9f + 0.35f * k);
                _halo.color = new Color(1f, 1f, 1f, 0.35f + 0.3f * k);
            }
            if (_light != null) _light.color = new Color(Palette.PowerUp.r, Palette.PowerUp.g, Palette.PowerUp.b, 0.25f + 0.2f * k);
            if (Random.value < 0.18f)
            {
                float a = Random.value * Mathf.PI * 2f;
                FeelService.Burst((Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.7f, Palette.Flash, 1, 1.2f);
            }
        }
    }
}
