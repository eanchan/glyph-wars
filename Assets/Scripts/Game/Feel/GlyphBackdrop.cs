using UnityEngine;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// Ambient depth: faint letters, digits and symbols drifting behind the arena floor with parallax, so the court
    /// feels like it floats in a sea of type. Purely decorative.
    /// </summary>
    public sealed class GlyphBackdrop : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Sprite[] glyphs;
        [SerializeField] private Color[] tints;
        [SerializeField, Min(0)] private int count = 70;
        [SerializeField] private Vector2 area = new Vector2(70f, 46f);

        private Transform[] _items;
        private Vector2[] _base, _drift;
        private float[] _depth, _spin;

        public int Count => _items?.Length ?? 0;

        private void Start()
        {
            if (glyphs == null || glyphs.Length == 0) return;
            var rng = new System.Random(4242);
            _items = new Transform[count];
            _base = new Vector2[count];
            _drift = new Vector2[count];
            _depth = new float[count];
            _spin = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"Glyph{i}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = glyphs[rng.Next(glyphs.Length)];
                Color c = tints != null && tints.Length > 0 ? tints[rng.Next(tints.Length)] : Color.white;
                _depth[i] = Mathf.Lerp(0.25f, 0.75f, (float)rng.NextDouble());
                c.a = Mathf.Lerp(0.04f, 0.09f, 1f - _depth[i]);
                sr.color = c;
                sr.sortingOrder = -20 - Mathf.RoundToInt(_depth[i] * 10f);
                float s = Mathf.Lerp(2.2f, 0.6f, _depth[i]);
                go.transform.localScale = Vector3.one * s;
                go.transform.rotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
                _base[i] = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * area;
                _drift[i] = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.4f;
                _spin[i] = ((float)rng.NextDouble() - 0.5f) * 12f;
                _items[i] = go.transform;
            }
        }

        private void LateUpdate()
        {
            if (_items == null) return;
            Vector2 cam = viewCamera != null ? (Vector2)viewCamera.transform.position : Vector2.zero;
            float t = Core.GameClock.UnscaledTime;
            for (int i = 0; i < _items.Length; i++)
            {
                // Further glyphs follow the camera more, so they appear to move slower: parallax.
                Vector2 p = _base[i] + _drift[i] * t;
                p.x = Mathf.Repeat(p.x + area.x / 2f, area.x) - area.x / 2f;
                p.y = Mathf.Repeat(p.y + area.y / 2f, area.y) - area.y / 2f;
                _items[i].position = p + cam * _depth[i];
                _items[i].Rotate(0f, 0f, _spin[i] * Core.GameClock.UnscaledDeltaTime);
            }
        }
    }
}
