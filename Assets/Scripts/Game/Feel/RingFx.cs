using UnityEngine;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// A sprite that grows from one size to another and fades out (explosion rings, crit flashes, glows). Spawned (pooled) by
    /// <see cref="FeelService.Ring"/> / <see cref="FeelService.Glow"/>.
    /// </summary>
    public sealed class RingFx : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private Color _color;
        private float _from, _to, _seconds, _t;

        internal FeelService Owner { get; set; }

        public void Play(SpriteRenderer sr, Color color, float fromDiameter, float toDiameter, float seconds)
        {
            _sr = sr;
            _color = color;
            _from = fromDiameter;
            _to = toDiameter;
            _seconds = Mathf.Max(0.02f, seconds);
            _t = 0f;
            Apply(0f);
        }

        private void Update()
        {
            _t += Time.deltaTime / _seconds;
            if (_t >= 1f)
            {
                if (Owner != null) Owner.ReturnRing(this);
                else Destroy(gameObject);
                return;
            }
            Apply(_t);
        }

        private void Apply(float k)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(_from, _to, Ease.OutCubic(k));
            _sr.color = new Color(_color.r, _color.g, _color.b, _color.a * (1f - k) * (1f - k * 0.3f));
        }
    }
}
