using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Plague: the toxic cloud a poisoned number bursts into when it dies. It hangs there a few seconds, poisoning every
    /// number inside it again and again (so the poison piles up, and the next one to die bursts too). A soft green fog with
    /// bubbles rising through it, thinning out at the end. Created at runtime.
    /// </summary>
    public sealed class ToxicCloud : MonoBehaviour
    {
        public const float Radius = 2.9f;
        public const float Seconds = 4f;
        public const float TickSeconds = 0.4f;
        public const int MinStacksPerTick = 3;
        /// <summary>Most clouds at once (each death in a crowd makes one).</summary>
        public const int MaxClouds = 10;

        private static readonly List<ToxicCloud> Live = new List<ToxicCloud>();
        private SpriteRenderer _fog, _rim;
        private ElementPayload _poison;
        private float _born, _nextTick;
        private float _radius;

        public static int Spawned { get; private set; }
        public static int Ticks { get; private set; }
        public static int ActiveCount => Live.Count;
        public float CloudRadius => _radius;

        public static ToxicCloud Spawn(Vector2 at, PlayerStats s, int stacksPerTick, Sprite ring)
        {
            if (Live.Count >= MaxClouds && Live[0] != null) Destroy(Live[0].gameObject);
            Spawned++;
            var go = new GameObject("ToxicCloud");
            go.transform.position = at;
            var c = go.AddComponent<ToxicCloud>();
            c._radius = Radius;
            c._poison = ElementPayload.From(s);
            c._poison.BurnChance = c._poison.ChillChance = c._poison.ShockChance = 0f;
            c._poison.PoisonChance = 1f;
            c._poison.PoisonStacks = Mathf.Max(MinStacksPerTick, stacksPerTick);
            c._born = Time.time;
            c._nextTick = Time.time; // the burst poisons at once
            if (FeelService.GlowSprite != null)
            {
                c._fog = c.MakeLayer("Fog", FeelService.GlowSprite, 3);
                c._fog.transform.localScale = Vector3.one * (Radius * 2.6f);
            }
            if (ring != null)
            {
                c._rim = c.MakeLayer("Rim", ring, 4);
                c._rim.transform.localScale = Vector3.one * (Radius * 2f);
            }
            FeelService.Burst(at, Palette.Poison, 18, 8f);
            FeelService.Glow(at, Radius * 2.2f, new Color(Palette.Poison.r, Palette.Poison.g, Palette.Poison.b, 0.6f), 0.25f);
            AudioService.Play(SfxId.Plague, 0.6f, 0.12f, 0.06f);
            return c;
        }

        private SpriteRenderer MakeLayer(string n, Sprite sprite, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void OnEnable() => Live.Add(this);
        private void OnDisable() => Live.Remove(this);

        private void Update()
        {
            float age = Time.time - _born;
            if (age >= Seconds)
            {
                Destroy(gameObject);
                return;
            }
            float fade = Mathf.Clamp01((Seconds - age) / 0.6f) * Mathf.Clamp01(age / 0.15f);
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f + transform.position.x);
            if (_fog != null) _fog.color = new Color(Palette.Poison.r, Palette.Poison.g * 0.85f, Palette.Poison.b, (0.32f + 0.08f * breathe) * fade);
            if (_rim != null)
            {
                _rim.color = new Color(Palette.Poison.r, Palette.Poison.g, Palette.Poison.b, 0.35f * fade);
                _rim.transform.localScale = Vector3.one * (_radius * 2f * (0.96f + 0.04f * breathe));
            }
            if (Random.value < 0.5f)
            {
                Vector2 p = (Vector2)transform.position + Random.insideUnitCircle * _radius * 0.9f;
                FeelService.Stream(p, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.6f, 1.4f)), Palette.Poison, 1, 0.05f, 1.3f);
            }
            if (Time.time < _nextTick) return;
            _nextTick = Time.time + TickSeconds;
            Ticks++;
            foreach (EnemyController e in ComboEffects.Near(transform.position, _radius))
                if (e.Status != null) e.Status.Apply(Element.Poison, _poison);
        }
    }
}
