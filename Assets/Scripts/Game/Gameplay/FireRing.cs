using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Heat Wave: the ring of fire your shockwave leaves on the ground where it ended. For a few seconds anything that
    /// stands in (or walks through) the band burns, harder than a normal burn. Flames lick up all along the circle, over a
    /// flickering orange line. Created at runtime.
    /// </summary>
    public sealed class FireRing : MonoBehaviour
    {
        public const float Seconds = 4f;
        public const float Band = 0.9f;
        public const float TickSeconds = 0.25f;
        public const int TickDamage = 2;

        private SpriteRenderer _line, _glowLine;
        private ElementPayload _burn;
        private float _radius, _born, _nextTick;

        public static int Spawned { get; private set; }
        /// <summary>Numbers set alight or hurt by a ring of fire (tests).</summary>
        public static int Scorched { get; private set; }
        public static FireRing Last { get; private set; }
        public float RingRadius => _radius;

        public static FireRing Spawn(Vector2 center, float radius, PlayerStats s, Sprite ring)
        {
            Spawned++;
            var go = new GameObject("FireRing");
            go.transform.position = center;
            var f = go.AddComponent<FireRing>();
            f._radius = Mathf.Max(1f, radius);
            f._born = Time.time;
            f._burn = HeatWaveBurn(s);
            if (ring != null)
            {
                f._glowLine = f.Layer("Glow", ring, 3, f._radius * 2f + Band * 0.8f);
                f._line = f.Layer("Line", ring, 5, f._radius * 2f);
            }
            AudioService.Play(SfxId.HeatWave, 0.7f, 0.05f, 0.1f);
            Last = f;
            return f;
        }

        /// <summary>A guaranteed burn, <see cref="ComboEffects.HeatWaveBurnMul"/> x as hot (the wave and the ring use it).</summary>
        public static ElementPayload HeatWaveBurn(PlayerStats s)
        {
            ElementPayload p = ElementPayload.From(s);
            p.ChillChance = p.ShockChance = p.PoisonChance = 0f;
            p.BurnChance = 1f;
            p.BurnDamage *= ComboEffects.HeatWaveBurnMul;
            return p;
        }

        private SpriteRenderer Layer(string n, Sprite sprite, int order, float diameter)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * diameter;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void Update()
        {
            float age = Time.time - _born;
            if (age >= Seconds)
            {
                Destroy(gameObject);
                return;
            }
            float fade = Mathf.Clamp01((Seconds - age) / 0.5f) * Mathf.Clamp01(age / 0.12f);
            float flick = Mathf.PerlinNoise(Time.time * 9f, transform.position.x);
            if (_line != null) _line.color = new Color(Palette.BurnHot.r, Palette.BurnHot.g, Palette.BurnHot.b, (0.6f + 0.35f * flick) * fade);
            if (_glowLine != null) _glowLine.color = new Color(Palette.Burn.r, Palette.Burn.g, Palette.Burn.b, (0.35f + 0.2f * flick) * fade);

            // Flames along the circle: more on a bigger ring.
            Vector2 c = transform.position;
            int flames = Mathf.CeilToInt(_radius * 1.2f * fade);
            for (int i = 0; i < flames; i++)
            {
                Vector2 d = AimMath.UpFromAngle(Random.Range(0f, 360f));
                Vector2 p = c + d * (_radius + Random.Range(-0.2f, 0.2f));
                Color col = Random.value < 0.5f ? Palette.Burn : Palette.BurnHot;
                FeelService.Stream(p, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(1.8f, 3.2f)), col, 1, 0.05f, 1.4f);
            }

            if (Time.time < _nextTick) return;
            _nextTick = Time.time + TickSeconds;
            foreach (EnemyController e in ComboEffects.Near(c, _radius + Band))
            {
                float d = Vector2.Distance(e.Body.position, c);
                if (Mathf.Abs(d - _radius) > Band) continue;
                if (e.Status != null) e.Status.Apply(Element.Burn, _burn);
                Dealer was = Dealers.Push(Dealer.Combo);
                e.Damageable.ApplyDamage(TickDamage, Team.Player, Vector2.zero, DamageKind.Element);
                Dealers.Pop(was);
                Scorched++;
            }
        }
    }
}
