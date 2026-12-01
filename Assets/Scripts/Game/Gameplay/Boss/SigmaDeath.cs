using System.Collections;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Σ's death, on its own object (the boss is gone the moment it dies): the music cuts, time slows, a chain of explosions
    /// runs over the glyph while it shakes and flickers, then it shatters into the ten digits it was made of, 0-9 flying
    /// out, with a burst of coins and a flash. <see cref="WaveDirector"/> holds the win for <see cref="SigmaRules.OutroSeconds"/>
    /// so this plays out first.
    /// </summary>
    public sealed class SigmaDeath : MonoBehaviour
    {
        /// <summary>Deaths played since the scene loaded, and the last one (tests).</summary>
        public static int Played { get; private set; }
        public static SigmaDeath Last { get; private set; }
        /// <summary>The glyph has shattered into its digits.</summary>
        public bool Shattered { get; private set; }
        /// <summary>Digits flying out of the shatter.</summary>
        public int Shards { get; private set; }

        private SpriteRenderer _copy;
        private Vector2 _at;
        private float _scale;
        private Color _color;
        private GlyphSet _glyphs;

        public static SigmaDeath Play(Vector2 at, float scale, Sprite glyph, Color color, GlyphSet glyphs)
        {
            Played++;
            var go = new GameObject("SigmaDeath");
            go.transform.position = at;
            var d = go.AddComponent<SigmaDeath>();
            d._at = at;
            d._scale = Mathf.Max(1f, scale);
            d._color = color;
            d._glyphs = glyphs;
            var copy = new GameObject("Glyph");
            copy.transform.SetParent(go.transform, false);
            copy.transform.localScale = Vector3.one * d._scale;
            d._copy = copy.AddComponent<SpriteRenderer>();
            d._copy.sprite = glyph;
            d._copy.color = color;
            d._copy.sortingOrder = 6;
            Last = d;
            d.StartCoroutine(d.Run());
            return d;
        }

        private IEnumerator Run()
        {
            AudioService.FadeMusicOut();
            AudioService.Play(SfxId.BossDeath, 1f, 0f);
            FeelService.SlowMo(0.2f, 1.2f, 0.9f);
            FeelService.Shake(1.6f);
            FeelService.Glow(_at, 18f, new Color(1f, 0.95f, 0.98f, 0.9f), 0.6f, 3);
            FeelService.Ring(_at, 10f, Palette.SigmaCore, 0.5f, 0.1f);
            FeelService.Burst(_at, _color, 40, 14f);

            // The glyph shakes and flickers white while explosions run over it (real time: it's all in slow motion).
            const float build = 0.95f;
            float nextBlast = 0f;
            int blasts = 0;
            for (float t = 0f; t < build; t += GameClock.UnscaledDeltaTime)
            {
                float k = t / build;
                _copy.transform.position = _at + Random.insideUnitCircle * (0.12f + 0.25f * k);
                bool white = Mathf.PingPong(t * (10f + 30f * k), 1f) > 0.5f;
                _copy.color = white ? Palette.SigmaCore : Color.Lerp(_color, Palette.SigmaRage, k);
                _copy.transform.localScale = Vector3.one * _scale * (1f + 0.12f * k);
                if (t >= nextBlast)
                {
                    nextBlast = t + 0.13f;
                    blasts++;
                    Vector2 p = _at + Random.insideUnitCircle * 1.6f;
                    Color c = Color.Lerp(Palette.Explosion, blasts % 2 == 0 ? Palette.SigmaHot : Palette.SigmaCore, 0.4f);
                    Blast.ExplosionFx(p, Random.Range(1.4f, 2.4f), blasts % 3 == 0, c);
                    FeelService.Shake(0.4f);
                }
                yield return null;
            }

            Shatter();
            // Then the world settles: the camera eases back in and the run's own music returns (under the win screen in a
            // story run; the next waves in endless).
            for (float w = 0f; w < 1.8f; w += GameClock.UnscaledDeltaTime) yield return null;
            FeelService.ResetCameraZoom(1.2f);
            AudioService.SetBossMusic(false);
            for (float w = 0f; w < 1.8f; w += GameClock.UnscaledDeltaTime) yield return null;
            Destroy(gameObject);
        }

        private void Shatter()
        {
            Shattered = true;
            _copy.enabled = false;
            FeelService.Shake(2f);
            FeelService.Glow(_at, 26f, new Color(Palette.SigmaCore.r, Palette.SigmaCore.g, Palette.SigmaCore.b, 0.95f), 0.7f, 3);
            FeelService.Glow(_at, 8f, Palette.Flash, 0.35f, 20);
            FeelService.Ring(_at, 14f, Palette.Sigma, 0.7f, 0.05f);
            FeelService.Ring(_at, 8f, Palette.SigmaHot, 0.5f, 0.1f);
            FeelService.Burst(_at, Palette.Coin, 40, 16f);
            FeelService.Burst(_at, Palette.SigmaCore, 30, 12f);
            AudioService.Play(SfxId.Explode, 1f, 0f);
            AudioService.Play(SfxId.Shatter, 1f, 0f);
            if (_glyphs == null) return;
            // The nine digits it was the sum of (its ring, 1-9) fly out, big, spinning; a spray of small ones after them.
            for (int d = 1; d <= 9; d++)
            {
                float a = (d * 40f + Random.Range(-10f, 10f)) * Mathf.Deg2Rad;
                Shard(d, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(9f, 13f), 1.6f, 9);
            }
            for (int i = 0; i < 24; i++)
            {
                Vector2 v = Random.insideUnitCircle.normalized * Random.Range(6f, 16f);
                Shard(Random.Range(1, 10), v, Random.Range(0.45f, 0.75f), 8);
            }
        }

        private void Shard(int digit, Vector2 velocity, float size, int order)
        {
            Shards++;
            var go = new GameObject($"SigmaShard_{digit}");
            go.transform.SetParent(transform, false);
            go.transform.position = _at + velocity.normalized * 0.4f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _glyphs.GetDigit(digit);
            sr.color = Palette.ForDigit(digit);
            sr.sortingOrder = order;
            StartCoroutine(Fly(sr, velocity, size, Random.Range(-540f, 540f)));
        }

        private static IEnumerator Fly(SpriteRenderer sr, Vector2 v, float size, float spin)
        {
            Transform t = sr.transform;
            Color c = sr.color;
            const float life = 2.4f;
            // Game time: the slow motion holds them in the air for a moment, then they fly.
            for (float k = 0f; k < 1f && sr != null; k += Time.deltaTime / life)
            {
                t.position += (Vector3)(v * Time.deltaTime);
                v *= Mathf.Pow(0.35f, Time.deltaTime);
                t.Rotate(0f, 0f, spin * Time.deltaTime);
                t.localScale = Vector3.one * size * (1f + 0.3f * Mathf.Sin(Mathf.Min(1f, k * 4f) * Mathf.PI * 0.5f));
                Color glow = Color.Lerp(Palette.Flash, c, Mathf.Clamp01(k * 3f));
                sr.color = new Color(glow.r, glow.g, glow.b, 1f - k * k);
                if (Random.value < 0.08f) FeelService.Burst(t.position, c, 1, 2f);
                yield return null;
            }
            if (sr != null) Destroy(sr.gameObject);
        }
    }
}
