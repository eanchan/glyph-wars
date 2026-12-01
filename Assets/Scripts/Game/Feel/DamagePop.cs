using TMPro;
using UnityEngine;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// A number that pops up over a hit, punches in, drifts up and fades (crits). World-space TextMeshPro; pooled by
    /// <see cref="FeelService.Pop"/>, which reuses the oldest when too many are up.
    /// </summary>
    public sealed class DamagePop : MonoBehaviour
    {
        private const float Seconds = 0.7f;

        private TextMeshPro _text;
        private Color _color;
        private Vector3 _from;
        private float _size, _t;

        public bool Busy => gameObject.activeSelf;
        public float StartedAt { get; private set; }
        public string Text => _text != null ? _text.text : "";

        public static DamagePop Create(TMP_FontAsset font)
        {
            var go = new GameObject("DamagePop");
            var pop = go.AddComponent<DamagePop>();
            pop._text = go.AddComponent<TextMeshPro>();
            pop._text.font = font;
            pop._text.alignment = TextAlignmentOptions.Center;
            pop._text.fontStyle = FontStyles.Bold;
            pop._text.textWrappingMode = TextWrappingModes.NoWrap;
            pop._text.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
            pop._text.sortingOrder = 30;
            pop._text.outlineWidth = 0.25f;
            pop._text.outlineColor = new Color32(10, 12, 24, 255);
            go.SetActive(false);
            return pop;
        }

        public void Show(Vector2 at, string text, Color color, float size)
        {
            gameObject.SetActive(true);
            StartedAt = Time.time;
            _text.text = text;
            _color = color;
            _size = size;
            _from = new Vector3(at.x + Core.FxRandom.Range(-0.15f, 0.15f), at.y, 0f);
            _t = 0f;
            Apply(0f);
        }

        private void Update()
        {
            _t += Time.deltaTime / Seconds;
            if (_t >= 1f)
            {
                gameObject.SetActive(false);
                return;
            }
            Apply(_t);
        }

        private void Apply(float k)
        {
            // Punch in big, settle, drift up, fade over the last 40%.
            float punch = k < 0.12f ? Mathf.Lerp(1.7f, 1f, k / 0.12f) : 1f;
            _text.fontSize = 6f * _size * punch;
            transform.position = _from + Vector3.up * (0.9f * Ease.OutCubic(k));
            float a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            _text.color = new Color(_color.r, _color.g, _color.b, a);
        }
    }
}
