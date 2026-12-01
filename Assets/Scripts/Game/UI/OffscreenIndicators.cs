using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Arrows on the screen edge pointing at what you can't see: the last few enemies (at most
    /// <see cref="ShowWhenAtMost"/> left), and during a wave's get-ready beat every incoming spawn spot that is off screen
    /// (flickering like its <see cref="SpawnTelegraph"/>, growing as the moment nears). Milestone 10: every arrow has a dark
    /// outline (it reads over anything) and carries the glyph of what's coming, upright, just inside it.
    /// </summary>
    public sealed class OffscreenIndicators : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private RectTransform container;
        [SerializeField] private Sprite arrowSprite;
        [SerializeField, Min(0)] private int showWhenAtMost = 3;
        [SerializeField, Range(0f, 0.2f)] private float margin = 0.035f;
        [SerializeField] private float size = 42f;

        private readonly List<Image> _pool = new List<Image>();
        private readonly List<Image> _glyphs = new List<Image>();

        /// <summary>Arrows showing a glyph of what's there (tests).</summary>
        public int GlyphsShown { get; private set; }

        public int VisibleCount { get; private set; }
        /// <summary>Arrows showing incoming spawn spots right now (part of <see cref="VisibleCount"/>).</summary>
        public int IncomingCount { get; private set; }
        public int ShowWhenAtMost { get => showWhenAtMost; set => showWhenAtMost = value; }

        private void LateUpdate()
        {
            VisibleCount = 0;
            IncomingCount = 0;
            GlyphsShown = 0;
            if (loop.State == RunState.Running && worldCamera != null)
            {
                foreach (SpawnTelegraph t in SpawnTelegraph.Active)
                {
                    if (t == null) continue;
                    Vector2 vp = worldCamera.WorldToViewportPoint(t.transform.position);
                    if (!ScreenIndicator.TryGetEdge(vp, margin, worldCamera.aspect, out Vector2 edge, out float angle)) continue;
                    Image img = Get(VisibleCount++);
                    IncomingCount++;
                    var rt = img.rectTransform;
                    rt.anchorMin = rt.anchorMax = edge;
                    rt.anchoredPosition = Vector2.zero;
                    rt.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
                    float k = t.Progress;
                    float flicker = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(10f, 34f, k));
                    rt.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.1f, k);
                    // The arrow wears the affix's colour if it has one (the telegraph's ring), the glyph its digit colour.
                    Color c = t.RingColor;
                    float a = (0.6f + 0.4f * k) * (0.7f + 0.3f * flicker);
                    img.color = new Color(c.r, c.g, c.b, a);
                    Dress(VisibleCount - 1, t.Glyph, t.Color, a, angle);
                }
            }
            int left = loop.EnemiesRemaining;
            if (loop.State == RunState.Running && left > 0 && left <= showWhenAtMost && worldCamera != null)
            {
                foreach (EnemyController e in loop.Spawner.Alive)
                {
                    if (e == null) continue;
                    Vector2 vp = worldCamera.WorldToViewportPoint(e.transform.position);
                    if (!ScreenIndicator.TryGetEdge(vp, margin, worldCamera.aspect, out Vector2 edge, out float angle)) continue;

                    Image img = Get(VisibleCount++);
                    var rt = img.rectTransform;
                    rt.anchorMin = rt.anchorMax = edge;
                    rt.anchoredPosition = Vector2.zero;
                    rt.localRotation = Quaternion.Euler(0f, 0f, angle - 90f); // arrow sprite points up
                    float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 8f);
                    rt.localScale = Vector3.one * pulse;
                    img.color = e.BaseColor;
                    Dress(VisibleCount - 1, e.Glyph != null ? e.Glyph.sprite : null, e.BaseColor, 1f, angle);
                }
            }
            // Milestone 15: Σ, its copies, its turrets on the walls and the big key it races you for always get an arrow off screen.
            SigmaBoss sigma = SigmaBoss.Current;
            if (loop.State == RunState.Running && worldCamera != null && sigma != null && sigma.Body != null && sigma.State != SigmaState.Dead)
            {
                bool listed = left > 0 && left <= showWhenAtMost;
                if (!sigma.Divided && !listed && sigma.Body.Glyph != null) Mark(sigma.transform.position, sigma.Body.Glyph.sprite, sigma.Body.BaseColor);
                foreach (SigmaCopy c in sigma.Copies)
                    if (c != null && c.Body != null && c.Body.Glyph != null) Mark(c.transform.position, c.Body.Glyph.sprite, c.Body.BaseColor);
                foreach (SigmaAnchor a in sigma.Anchors)
                    if (a != null && a.Body != null && a.Body.Glyph != null) Mark(a.transform.position, a.Body.Glyph.sprite, Palette.SigmaShell);
                foreach (SigmaTurret t in sigma.Turrets)
                    if (t != null) Mark(t.transform.position, t.Glyph, Palette.ForSigmaPhase(sigma.Phase));
                if (sigma.BigKey != null && !sigma.BigKey.Taken) Mark(sigma.BigKey.transform.position, sigma.BigKey.Glyph, Palette.PowerUp);
            }
            for (int i = VisibleCount; i < _pool.Count; i++)
            {
                _pool[i].enabled = false;
                _glyphs[i].enabled = false;
            }
        }

        /// <summary>An arrow at the screen's edge toward <paramref name="world"/> (if it's off screen), with its glyph.</summary>
        private void Mark(Vector2 world, Sprite glyph, Color color)
        {
            Vector2 vp = worldCamera.WorldToViewportPoint(world);
            if (!ScreenIndicator.TryGetEdge(vp, margin, worldCamera.aspect, out Vector2 edge, out float angle)) return;
            Image img = Get(VisibleCount++);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = edge;
            rt.anchoredPosition = Vector2.zero;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
            rt.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 8f));
            img.color = color;
            Dress(VisibleCount - 1, glyph, color, 1f, angle);
        }

        /// <summary>The glyph of what arrow <paramref name="i"/> points at, upright, just inside it.</summary>
        private void Dress(int i, Sprite glyph, Color color, float alpha, float angle)
        {
            Image g = _glyphs[i];
            g.enabled = glyph != null;
            if (glyph == null) return;
            GlyphsShown++;
            g.sprite = glyph;
            g.color = new Color(color.r, color.g, color.b, alpha);
            g.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(angle - 90f)); // upright, whatever way the arrow points
        }

        private Image Get(int i)
        {
            while (_pool.Count <= i)
            {
                var go = new GameObject($"Arrow{_pool.Count}", typeof(RectTransform));
                go.transform.SetParent(container, false);
                var img = go.AddComponent<Image>();
                img.sprite = arrowSprite;
                img.raycastTarget = false;
                img.rectTransform.sizeDelta = new Vector2(size, size);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                _pool.Add(img);
                // A dark outline round it, so it reads over anything.
                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0.9f);
                outline.effectDistance = new Vector2(3f, 3f);
                // The glyph of what's there, just inside the arrow (toward the middle of the screen).
                var glyph = new GameObject("Glyph", typeof(RectTransform)).AddComponent<Image>();
                glyph.transform.SetParent(go.transform, false);
                glyph.raycastTarget = false;
                glyph.preserveAspect = true;
                glyph.rectTransform.sizeDelta = new Vector2(size * 0.85f, size * 0.85f);
                glyph.rectTransform.anchoredPosition = new Vector2(0f, -size * 1.05f);
                var gOutline = glyph.gameObject.AddComponent<Outline>();
                gOutline.effectColor = new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0.9f);
                gOutline.effectDistance = new Vector2(2f, 2f);
                _glyphs.Add(glyph);
            }
            _pool[i].enabled = true;
            return _pool[i];
        }
    }
}
