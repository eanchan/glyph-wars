using System;
using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameOff.Game.UI
{
    /// <summary>
    /// A vertical text menu: W/S or arrows (or mouse hover) to move, Enter/Space/click to choose, A/D or arrows to
    /// adjust sliders/toggles, Esc to go back. Built at runtime from <see cref="Item"/>s; works while paused.
    /// </summary>
    public sealed class MenuList : MonoBehaviour
    {
        public sealed class Item
        {
            public Func<string> Label;
            public Action Confirm;
            /// <summary>Left/right adjust (-1 / +1). Null for plain buttons.</summary>
            public Action<int> Adjust;
            /// <summary>A small line under the item ("BEST: WAVE 23 (A)"); null or empty = none.</summary>
            public Func<string> Caption;
            public Color CaptionColor = new Color(0.91f, 0.93f, 1f, 1f);
            /// <summary>Null or true = usable. False: drawn greyed and locked; choosing it buzzes and does nothing.</summary>
            public Func<bool> Enabled;
            public bool IsEnabled => Enabled == null || Enabled();
        }

        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private float fontSize = 44f;
        [SerializeField] private float spacing = 66f;
        [SerializeField] private float width = 900f;
        [Tooltip("Milestone 23: the lowest an item may start (canvas units below the menu's top); a longer list closes up to fit " +
                 "above the hint line and the CRT screen's bezel (the title's six items and two captions, the options' seven).")]
        [SerializeField] private float maxDepth = 320f;

        private readonly List<Item> _items = new List<Item>();
        private readonly List<TMP_Text> _texts = new List<TMP_Text>();
        private readonly List<TMP_Text> _captions = new List<TMP_Text>();
        /// <summary>Extra room an item's caption takes below it.</summary>
        private const float CaptionGap = 34f;
        private InputAction _up, _down, _left, _right, _confirm, _back, _click;
        private int _index;
        private float _shownAt;
        private float _deniedAt = float.MinValue;

        public bool Visible { get; private set; }
        /// <summary>Real seconds after showing before Enter / click count.</summary>
        public float ArmDelay { get; set; } = 0.15f;
        public int SelectedIndex => _index;
        public int Count => _items.Count;
        public Action OnBack;
        public string LabelAt(int i) => _items[i].Label();
        /// <summary>Item <paramref name="i"/>'s rect (layout tests: the last item fits above the hint and inside the CRT's bezel).</summary>
        public RectTransform ItemRect(int i) => i >= 0 && i < _texts.Count ? _texts[i].rectTransform : null;
        /// <summary>Item <paramref name="i"/> can be chosen (not locked).</summary>
        public bool EnabledAt(int i) => i >= 0 && i < _items.Count && _items[i].IsEnabled;
        /// <summary>The caption under item <paramref name="i"/> as shown ("" when none).</summary>
        public string CaptionAt(int i) => i >= 0 && i < _captions.Count && _captions[i].gameObject.activeSelf ? _captions[i].text : "";

        private void Awake()
        {
            _up = Make("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up");
            _down = Make("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down");
            _left = Make("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left");
            _right = Make("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right");
            _confirm = Make("<Keyboard>/enter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            _back = Make("<Keyboard>/escape", "<Gamepad>/buttonEast");
            _click = Make("<Mouse>/leftButton");
            Show(false);
        }

        private static InputAction Make(params string[] paths)
        {
            var a = new InputAction(type: InputActionType.Button);
            foreach (string p in paths) a.AddBinding(p);
            return a;
        }

        private IEnumerable<InputAction> All() => new[] { _up, _down, _left, _right, _confirm, _back, _click };

        private void OnEnable() { foreach (var a in All()) a.Enable(); }
        private void OnDisable() { foreach (var a in All()) a.Disable(); }
        private void OnDestroy() { foreach (var a in All()) a.Dispose(); }

        public void SetItems(IEnumerable<Item> items)
        {
            _items.Clear();
            _items.AddRange(items);
            while (_texts.Count < _items.Count) _texts.Add(MakeText(_texts.Count));
            while (_captions.Count < _items.Count) _captions.Add(MakeCaption(_captions.Count));
            for (int i = 0; i < _texts.Count; i++) _texts[i].gameObject.SetActive(i < _items.Count);
            _index = Mathf.Clamp(_index, 0, Mathf.Max(0, _items.Count - 1));
            Refresh();
        }

        public void Show(bool visible)
        {
            Visible = visible;
            gameObject.SetActive(true);
            foreach (var t in _texts) t.enabled = visible;
            foreach (var t in _captions) t.enabled = visible;
            if (visible)
            {
                _shownAt = Time.unscaledTime;
                _index = 0;
                Refresh();
            }
        }

        public void Select(int index)
        {
            if (index < 0 || index >= _items.Count) return;
            if (index != _index) AudioService.Play(SfxId.UiClick, 0.4f, 0f);
            _index = index;
            Refresh();
        }

        /// <summary>Choose the selected item (Enter / click).</summary>
        public void Activate()
        {
            if (_items.Count == 0) return;
            Item it = _items[_index];
            if (!it.IsEnabled)
            {
                AudioService.Play(SfxId.Deny, 0.8f, 0f);
                _deniedAt = Time.unscaledTime;
                return;
            }
            AudioService.Play(SfxId.UiClick, 0.8f, 0f);
            if (it.Confirm != null) it.Confirm();
            else it.Adjust?.Invoke(1);
            Refresh();
        }

        public void Adjust(int dir)
        {
            if (_items.Count == 0 || _items[_index].Adjust == null) return;
            _items[_index].Adjust(dir);
            AudioService.Play(SfxId.UiClick, 0.6f, 0f);
            Refresh();
        }

        private void Update()
        {
            if (!Visible || _items.Count == 0) return;
            if (_up.WasPressedThisFrame()) Select((_index - 1 + _items.Count) % _items.Count);
            if (_down.WasPressedThisFrame()) Select((_index + 1) % _items.Count);
            if (_left.WasPressedThisFrame()) Adjust(-1);
            if (_right.WasPressedThisFrame()) Adjust(1);

            // Ignore the press that opened this menu (a menu on an end screen waits longer: no fumbled clicks).
            bool armed = Time.unscaledTime - _shownAt > ArmDelay;
            Mouse mouse = Mouse.current;
            int hovered = -1;
            if (mouse != null)
            {
                Vector2 pos = mouse.position.ReadValue();
                for (int i = 0; i < _items.Count; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(_texts[i].rectTransform, pos, null)) hovered = i;
                if (hovered >= 0 && hovered != _index) Select(hovered);
            }

            if (!armed) return;
            if (_confirm.WasPressedThisFrame()) Activate();
            else if (_click.WasPressedThisFrame() && hovered >= 0)
            {
                // Clicking a slider's left half turns it down, right half up.
                if (_items[hovered].Adjust != null && mouse != null)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_texts[hovered].rectTransform, mouse.position.ReadValue(), null, out Vector2 local);
                    Adjust(local.x < 0f ? -1 : 1);
                }
                else Activate();
            }
            else if (_back.WasPressedThisFrame()) OnBack?.Invoke();

            // Pulse the selection (a locked item shakes its head when chosen).
            if (_index < _texts.Count)
            {
                float since = Time.unscaledTime - _deniedAt;
                _texts[_index].transform.localScale = Vector3.one * (1.04f + 0.02f * Mathf.Sin(Time.unscaledTime * 6f));
                Vector2 at = _texts[_index].rectTransform.anchoredPosition;
                at.x = since < 0.3f ? 10f * Mathf.Sin(since * 60f) * (1f - since / 0.3f) : 0f;
                _texts[_index].rectTransform.anchoredPosition = at;
            }
        }

        /// <summary>Re-read the labels and captions (a record changed while the menu is up).</summary>
        public void Refresh()
        {
            float step = Step();
            // A list that had to close up (the options' eight items) takes a smaller size, so its lines don't touch.
            float size = Mathf.Min(fontSize, step / 1.2f);
            float y = 0f;
            for (int i = 0; i < _items.Count; i++)
            {
                bool on = i == _index;
                _texts[i].fontSize = size;
                bool usable = _items[i].IsEnabled;
                string label = _items[i].Label();
                string arrow = ColorUtility.ToHtmlStringRGB(usable ? Palette.Accent : Palette.Locked);
                _texts[i].text = on ? $"<color=#{arrow}>></color>  {label}  <color=#{arrow}><</color>" : label;
                // A locked item: greyed toward the walls' blue, still readable.
                Color tc = usable ? Palette.Text : Color.Lerp(Palette.Locked, Palette.Text, 0.3f);
                _texts[i].color = on ? new Color(tc.r, tc.g, tc.b, usable ? 1f : 0.8f) : new Color(tc.r, tc.g, tc.b, usable ? 0.55f : 0.4f);
                _texts[i].transform.localScale = Vector3.one;
                _texts[i].rectTransform.anchoredPosition = new Vector2(0f, -y);
                _texts[i].rectTransform.sizeDelta = new Vector2(width, step);
                y += step;
                // The caption hangs just under its item and pushes the rest down.
                string caption = _items[i].Caption != null ? _items[i].Caption() : null;
                TMP_Text cap = _captions[i];
                bool has = !string.IsNullOrEmpty(caption);
                cap.gameObject.SetActive(has);
                if (!has) continue;
                cap.text = caption;
                Color cc = _items[i].CaptionColor;
                cap.color = new Color(cc.r, cc.g, cc.b, on ? 0.95f : 0.6f);
                cap.rectTransform.anchoredPosition = new Vector2(0f, -y + 9f);
                y += CaptionGap;
            }
            for (int i = _items.Count; i < _captions.Count; i++) _captions[i].gameObject.SetActive(false);
        }

        /// <summary>The spacing between items: <see cref="spacing"/>, closed up so the last item starts by <see cref="maxDepth"/>.</summary>
        private float Step()
        {
            int n = _items.Count;
            if (n < 2) return spacing;
            int captions = 0;
            for (int i = 0; i < n - 1; i++)
                if (_items[i].Caption != null && !string.IsNullOrEmpty(_items[i].Caption())) captions++;
            float fit = (maxDepth - captions * CaptionGap) / (n - 1);
            // Milestone 24: the options have eight items (UNLOCK ALL): they may close up a little further (Refresh shrinks the text to match).
            return Mathf.Clamp(fit, fontSize * 0.9f, spacing);
        }

        private TMP_Text MakeCaption(int i)
        {
            TMP_Text t = MakeText(i);
            t.gameObject.name = $"Caption{i}";
            t.fontSize = fontSize * 0.52f;
            t.characterSpacing = 3f;
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(width, CaptionGap + 4f);
            return t;
        }

        private TMP_Text MakeText(int i)
        {
            var go = new GameObject($"Item{i}", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(width, spacing);
            rt.anchoredPosition = new Vector2(0f, -i * spacing);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.characterSpacing = 4f;
            t.enabled = Visible;
            return t;
        }
    }
}
