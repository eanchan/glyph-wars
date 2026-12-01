#if GLYPHWAR_PLACEHOLDER_ART
using System.Reflection;
using GameOff.Game.Core;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The upload build only (define GLYPHWAR_PLACEHOLDER_ART, set by <c>WebBuild.BuildUpload</c>; this file is empty in
    /// the Editor and every other build). The title screen's "GLYPH WAR" is shown as placeholder art: plain dark-grey text
    /// on a light-grey box with a diagonal X and a "PLACEHOLDER" stamp, like the placeholder card pictures. Other uses of
    /// the HUD's big title (PICK A LETTER, PAUSED, banners) are left alone.
    /// </summary>
    public sealed class PlaceholderTitle : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(46, 46, 46, 255);
        private static readonly Color InkSoft = new Color32(92, 92, 92, 255);

        private Hud _hud;
        private GameLoop _loop;
        private TMP_Text _title;
        private RectTransform _box;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("PlaceholderTitle");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaceholderTitle>();
        }

        private void LateUpdate()
        {
            if (_hud == null)
            {
                _hud = FindFirstObjectByType<Hud>();
                if (_hud == null) return;
                FieldInfo f = typeof(Hud).GetField("title", BindingFlags.NonPublic | BindingFlags.Instance);
                _title = f != null ? f.GetValue(_hud) as TMP_Text : null;
            }
            if (_loop == null) _loop = FindFirstObjectByType<GameLoop>();
            if (_title == null || _loop == null) return;

            bool on = _loop.State == RunState.Title && _title.text == "GLYPH WARS";
            if (_box == null)
            {
                if (!on) return;
                _box = MakeBox(_title);
            }
            _box.gameObject.SetActive(on);
            if (!on) return;

            // Keep the box under the title (same place, same scale for its pop-in), a margin round the text.
            var rt = _title.rectTransform;
            int ti = rt.GetSiblingIndex();
            if (_box.GetSiblingIndex() != ti - 1) _box.SetSiblingIndex(_box.GetSiblingIndex() < ti ? ti - 1 : ti);
            _box.anchorMin = rt.anchorMin;
            _box.anchorMax = rt.anchorMax;
            _box.pivot = rt.pivot;
            _box.anchoredPosition = rt.anchoredPosition;
            _box.localScale = rt.localScale;
            Vector2 size = _title.GetPreferredValues(_title.text);
            _box.sizeDelta = new Vector2(size.x + 120f, size.y + 24f);
            _title.color = Ink;
        }

        private static RectTransform MakeBox(TMP_Text title)
        {
            var go = new GameObject("PlaceholderTitleBox", typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(title.rectTransform.parent, false);
            rt.SetSiblingIndex(title.rectTransform.GetSiblingIndex());
            var img = go.GetComponent<RawImage>();
            img.texture = BoxTexture(1100, 260);
            img.raycastTarget = false;

            var stampGo = new GameObject("Stamp", typeof(RectTransform));
            var srt = (RectTransform)stampGo.transform;
            srt.SetParent(rt, false);
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(14f, -6f);
            srt.sizeDelta = new Vector2(400f, 40f);
            srt.localRotation = Quaternion.Euler(0f, 0f, 2f);
            var stamp = stampGo.AddComponent<TextMeshProUGUI>();
            stamp.font = title.font;
            stamp.fontSize = 20f;
            stamp.characterSpacing = 18f;
            stamp.color = InkSoft;
            stamp.alignment = TextAlignmentOptions.TopLeft;
            stamp.text = "PLACEHOLDER";
            stamp.raycastTarget = false;
            return rt;
        }

        /// <summary>Light grey, a darker frame, the classic placeholder X corner to corner, a dashed inner frame.</summary>
        private static Texture2D BoxTexture(int w, int h)
        {
            var bg = new Color32(214, 214, 214, 255);
            var xLine = new Color32(186, 186, 186, 255);
            var frame = new Color32(150, 150, 150, 255);
            var border = new Color32(120, 120, 120, 255);
            var px = new Color32[w * h];
            float diag = Mathf.Sqrt(w * (float)w + h * (float)h);
            const int inset = 18, dash = 14, gap = 10;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 c = bg;
                float d1 = Mathf.Abs(h * x - w * y) / diag;           // the two diagonals
                float d2 = Mathf.Abs(h * x + w * y - w * h) / diag;
                if (d1 < 2.5f || d2 < 2.5f) c = xLine;
                bool onInnerX = (x == inset || x == inset + 1 || x == w - 1 - inset || x == w - 2 - inset) && y >= inset && y < h - inset;
                bool onInnerY = (y == inset || y == inset + 1 || y == h - 1 - inset || y == h - 2 - inset) && x >= inset && x < w - inset;
                if ((onInnerX && (y - inset) % (dash + gap) < dash) || (onInnerY && (x - inset) % (dash + gap) < dash)) c = frame;
                if (x < 5 || y < 5 || x >= w - 5 || y >= h - 5) c = border;
                px[y * w + x] = c;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PlaceholderTitle" };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
#endif
