using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Redacted (milestone 10): the glowing black bar over a blacked-out number, like a censor's marker on a page: a hot rim,
    /// a black core, a scan line flickering across. Shown by <see cref="EnemyController.Redact"/>, gone when it wears off.
    /// </summary>
    public sealed class RedactionBar : MonoBehaviour
    {
        private EnemyController _owner;
        private SpriteRenderer _rim, _bar, _scan;

        public bool Visible => _bar != null && _bar.enabled;

        public static RedactionBar Show(EnemyController owner, Sprite pixel)
        {
            if (owner == null || pixel == null) return null;
            var bar = owner.GetComponentInChildren<RedactionBar>();
            if (bar == null)
            {
                var go = new GameObject("RedactionBar");
                go.transform.SetParent(owner.transform, false);
                bar = go.AddComponent<RedactionBar>();
                bar._owner = owner;
                bar._rim = Make(go.transform, pixel, 7, new Vector3(1.18f, 0.6f, 1f));
                bar._bar = Make(go.transform, pixel, 8, new Vector3(1.06f, 0.48f, 1f));
                bar._scan = Make(go.transform, pixel, 9, new Vector3(0.06f, 0.48f, 1f));
            }
            bar.enabled = true;
            bar.LateUpdate();
            return bar;
        }

        private static SpriteRenderer Make(Transform parent, Sprite pixel, int order, Vector3 scale)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.sortingOrder = order;
            return sr;
        }

        private void LateUpdate()
        {
            bool on = _owner != null && _owner.IsAlive && _owner.Redacted;
            _rim.enabled = _bar.enabled = _scan.enabled = on;
            if (!on)
            {
                enabled = false;
                return;
            }
            float t = Time.time;
            float left = _owner.RedactedUntil - t;
            // It flickers as it wears off.
            float a = left < 0.6f && Mathf.Repeat(t * 12f, 1f) < 0.4f ? 0.35f : 1f;
            Color rim = Color.Lerp(Palette.Combo, Palette.Flash, 0.3f + 0.25f * Mathf.Sin(t * 9f)); // a combo: gold
            _rim.color = new Color(rim.r, rim.g, rim.b, 0.9f * a);
            _bar.color = new Color(0.02f, 0.02f, 0.04f, a);
            _scan.transform.localPosition = new Vector3(Mathf.Lerp(-0.5f, 0.5f, Mathf.Repeat(t * 1.7f, 1f)), 0f, 0f);
            _scan.color = new Color(1f, 1f, 1f, 0.35f * a);
        }
    }
}
