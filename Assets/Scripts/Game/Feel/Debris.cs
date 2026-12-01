using UnityEngine;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// A dot that flies out, slows, shrinks and fades. Spawned by <see cref="FeelService.Burst"/> from a pool (it goes
    /// back to its <see cref="Owner"/> when done; without one it destroys itself).
    /// </summary>
    public sealed class Debris : MonoBehaviour
    {
        private Vector2 _velocity;
        private float _life, _age;
        private SpriteRenderer _sr;
        private Color _color;
        private Vector3 _scale;

        internal FeelService Owner { get; set; }
        public SpriteRenderer Renderer => _sr != null ? _sr : _sr = GetComponent<SpriteRenderer>();

        public void Launch(Vector2 velocity, float life)
        {
            _velocity = velocity;
            _life = life;
            _age = 0f;
            _color = Renderer.color;
            _scale = transform.localScale;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = _life > 0f ? _age / _life : 1f;
            if (t >= 1f)
            {
                if (Owner != null) Owner.ReturnDebris(this);
                else Destroy(gameObject);
                return;
            }
            transform.position += (Vector3)(_velocity * Time.deltaTime);
            _velocity *= Mathf.Exp(-6f * Time.deltaTime);
            transform.localScale = _scale * (1f - t * 0.7f);
            _sr.color = new Color(_color.r, _color.g, _color.b, _color.a * (1f - t));
        }
    }
}
