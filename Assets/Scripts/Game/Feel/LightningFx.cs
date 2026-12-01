using UnityEngine;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// A jagged bolt between two points that re-jitters every frame and fades out fast (shock chains, the crackle on a
    /// shocked number). A bright core line over a wider coloured one. Pooled by <see cref="FeelService.Lightning"/>.
    /// </summary>
    public sealed class LightningFx : MonoBehaviour
    {
        private const int Points = 9;

        private LineRenderer _glow, _core;
        private Vector2 _a, _b;
        private Color _color, _coreColor;
        private float _seconds, _t, _width, _jag;
        private readonly Vector3[] _pts = new Vector3[Points];

        internal FeelService Owner { get; set; }

        public static LightningFx Create(Transform parent, Material material)
        {
            var go = new GameObject("LightningFx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<LightningFx>();
            fx._glow = MakeLine(go.transform, "Glow", material, 21);
            fx._core = MakeLine(go.transform, "Core", material, 22);
            return fx;
        }

        private static LineRenderer MakeLine(Transform parent, string name, Material material, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = material;
            lr.useWorldSpace = true;
            lr.positionCount = Points;
            lr.sortingOrder = order;
            lr.numCornerVertices = 0;
            lr.numCapVertices = 0;
            return lr;
        }

        public void Play(Vector2 a, Vector2 b, Color color, Color core, float seconds, float width)
        {
            _a = a;
            _b = b;
            _color = color;
            _coreColor = core;
            _seconds = Mathf.Max(0.02f, seconds);
            _width = width;
            _jag = Mathf.Clamp(Vector2.Distance(a, b) * 0.12f, 0.06f, 0.45f);
            _t = 0f;
            Apply(0f);
        }

        private void Update()
        {
            _t += Time.deltaTime / _seconds;
            if (_t >= 1f)
            {
                if (Owner != null) Owner.ReturnLightning(this);
                else Destroy(gameObject);
                return;
            }
            Apply(_t);
        }

        private void Apply(float k)
        {
            Vector2 ab = _b - _a;
            Vector2 n = ab.sqrMagnitude > 1e-6f ? new Vector2(-ab.y, ab.x).normalized : Vector2.right;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                float j = i == 0 || i == Points - 1 ? 0f : Core.FxRandom.Range(-_jag, _jag) * Mathf.Sin(t * Mathf.PI) * 1.4f;
                _pts[i] = _a + ab * t + n * j;
            }
            _glow.SetPositions(_pts);
            _core.SetPositions(_pts);
            float fade = 1f - k * k;
            float flicker = 0.75f + 0.25f * Core.FxRandom.Value;
            _glow.widthMultiplier = _width * 2.4f * flicker;
            _core.widthMultiplier = _width * flicker;
            _glow.startColor = _glow.endColor = new Color(_color.r, _color.g, _color.b, 0.55f * fade);
            _core.startColor = _core.endColor = new Color(_coreColor.r, _coreColor.g, _coreColor.b, fade);
        }
    }
}
