using System.Collections;
using GameOff.Game.Feel;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>Fades in from black when a scene starts and out before a restart, so screens never hard-cut.</summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        [SerializeField] private Image overlay;
        [SerializeField, Min(0f)] private float seconds = 0.35f;

        public static ScreenFader Instance { get; private set; }
        public float Alpha => overlay != null ? overlay.color.a : 0f;

        private void OnEnable() => Instance = this;

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        private void Start() => StartCoroutine(Fade(1f, 0f));

        /// <summary>Fade to black, then run <paramref name="then"/>.</summary>
        public void FadeOutThen(System.Action then) => StartCoroutine(FadeOutRoutine(then));

        private IEnumerator FadeOutRoutine(System.Action then)
        {
            yield return Fade(0f, 1f);
            then?.Invoke();
        }

        private IEnumerator Fade(float from, float to)
        {
            if (overlay == null) yield break;
            Color c = overlay.color;
            yield return Ease.Tween(seconds, k =>
            {
                c.a = Mathf.Lerp(from, to, k);
                overlay.color = c;
            }, Ease.OutCubic);
            overlay.raycastTarget = false;
        }
    }
}
