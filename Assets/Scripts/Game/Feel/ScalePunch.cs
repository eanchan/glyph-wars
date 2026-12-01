using System.Collections;
using UnityEngine;

namespace GameOff.Game.Feel
{
    /// <summary>Squash/pop a visual transform and let it settle back to its baseline scale.</summary>
    public sealed class ScalePunch : MonoBehaviour
    {
        [SerializeField] private float duration = 0.14f;

        private Vector3 _baseline;
        private Coroutine _running;

        public Vector3 Baseline => _baseline;

        private void Awake() => _baseline = transform.localScale;

        /// <summary>Positive pops bigger, negative squashes.</summary>
        public void Punch(float amount)
        {
            if (!isActiveAndEnabled) return;
            if (_running != null) StopCoroutine(_running);
            _running = StartCoroutine(Run(amount));
        }

        /// <summary>Changes the resting scale (e.g. when swapping a/A glyph sizes).</summary>
        public void SetBaseline(Vector3 scale)
        {
            _baseline = scale;
            transform.localScale = scale;
        }

        private IEnumerator Run(float amount)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float k = 1f + amount * (1f - Ease.OutCubic(t));
                transform.localScale = _baseline * k;
                yield return null;
            }
            transform.localScale = _baseline;
            _running = null;
        }

        private void OnDisable()
        {
            transform.localScale = _baseline;
            _running = null;
        }
    }
}
