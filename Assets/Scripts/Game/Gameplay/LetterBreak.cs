using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Your letter is deleted: its glyph comes apart into pieces (the sprite cut on a jittered grid) that drift out slowly,
    /// turning, and fade. Slow on purpose: it plays under the death music (<see cref="Audio.AudioService.PlayDeathMusic"/>),
    /// in real time so a paused or slowed clock does not freeze it.
    /// </summary>
    public sealed class LetterBreak : MonoBehaviour
    {
        public const int Columns = 4, Rows = 4;
        public const float Seconds = 3.2f;

        /// <summary>Breaks made since the domain loaded (tests).</summary>
        public static int Count { get; private set; }
        public int Pieces => _pieces != null ? _pieces.Length : 0;

        private SpriteRenderer[] _pieces;
        private Vector2[] _velocity;
        private float[] _spin;
        private Sprite[] _sprites;
        private Color _color;
        private float _age;

        public static LetterBreak Spawn(SpriteRenderer glyph)
        {
            if (glyph == null || glyph.sprite == null || BenchMode.Active) return null;
            var go = new GameObject("LetterBreak");
            go.transform.SetPositionAndRotation(glyph.transform.position, glyph.transform.rotation);
            go.transform.localScale = glyph.transform.lossyScale;
            var b = go.AddComponent<LetterBreak>();
            b.Build(glyph);
            Count++;
            return b;
        }

        private void Build(SpriteRenderer glyph)
        {
            Sprite src = glyph.sprite;
            Rect r = src.rect;
            float ppu = src.pixelsPerUnit;
            _color = new Color(glyph.color.r, glyph.color.g, glyph.color.b, 1f);

            // Cut lines: an even grid, each inner line nudged, so the pieces are uneven like a break and not like tiles.
            float[] xs = Cuts(Columns, r.width), ys = Cuts(Rows, r.height);
            int n = Columns * Rows;
            _pieces = new SpriteRenderer[n];
            _velocity = new Vector2[n];
            _spin = new float[n];
            _sprites = new Sprite[n];
            for (int y = 0, i = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++, i++)
            {
                var cell = new Rect(r.x + xs[x], r.y + ys[y], xs[x + 1] - xs[x], ys[y + 1] - ys[y]);
                _sprites[i] = Sprite.Create(src.texture, cell, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
                var piece = new GameObject("Piece");
                piece.transform.SetParent(transform, false);
                // Where this cell sits in the whole glyph, from the glyph's own pivot.
                Vector2 local = (new Vector2(xs[x] + cell.width * 0.5f, ys[y] + cell.height * 0.5f) - src.pivot) / ppu;
                piece.transform.localPosition = local;
                var sr = piece.AddComponent<SpriteRenderer>();
                sr.sprite = _sprites[i];
                sr.sharedMaterial = glyph.sharedMaterial;
                sr.sortingLayerID = glyph.sortingLayerID;
                sr.sortingOrder = glyph.sortingOrder + 1;
                sr.color = _color;
                _pieces[i] = sr;
                Vector2 away = local.sqrMagnitude > 0.0001f ? local.normalized : FxRandom.InsideUnitCircle.normalized;
                away = (away + FxRandom.InsideUnitCircle * 0.45f).normalized;
                _velocity[i] = away * FxRandom.Range(0.35f, 1.1f);
                _spin[i] = FxRandom.Range(-70f, 70f);
            }
        }

        private static float[] Cuts(int cells, float size)
        {
            var c = new float[cells + 1];
            float step = size / cells;
            for (int i = 1; i < cells; i++) c[i] = Mathf.Round(step * (i + FxRandom.Range(-0.28f, 0.28f)));
            c[cells] = size;
            return c;
        }

        private void Update()
        {
            float dt = GameClock.UnscaledDeltaTime;
            _age += dt;
            float t = _age / Seconds;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // A sharp first push that eases off, then a long slow drift; the fade waits for the pieces to part.
            float speed = Mathf.Lerp(2.6f, 0.35f, Mathf.Clamp01(_age / 0.5f));
            float alpha = 1f - Mathf.Clamp01((t - 0.3f) / 0.7f);
            for (int i = 0; i < _pieces.Length; i++)
            {
                Transform p = _pieces[i].transform;
                p.localPosition += (Vector3)(_velocity[i] * (speed * dt));
                p.Rotate(0f, 0f, _spin[i] * dt);
                _pieces[i].color = new Color(_color.r, _color.g, _color.b, alpha);
            }
        }

        private void OnDestroy()
        {
            if (_sprites == null) return;
            foreach (Sprite s in _sprites)
                if (s != null) Destroy(s);
        }
    }
}
