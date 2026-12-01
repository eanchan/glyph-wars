using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Prompt = GameOff.Game.Core.ShiftPromptRules.Prompt;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Milestone 20: the HUD pushes you to press SHIFT (playtest: "It should really highlight that the player should use
    /// shift"). While SHIFT is ready: the SHIFT bar pulses and glows, a SHIFT keycap pops up over the bar and another beside
    /// your letter; the first time it's ready in a run a callout says "SHIFT READY"; a full bar is a gold "CAPS LOCK READY"
    /// with gold keycaps. Milestone 24: each shows only until you've done it once in the run (<see cref="ShiftPromptRules"/>:
    /// the first UPPERCASE, the first CAPS LOCK; this view lives with the scene, so a new run shows them again); the bar's own
    /// small label stays. Built at runtime on the run HUD; a pure view of <see cref="GameLoop"/>.
    /// </summary>
    public sealed class ShiftPrompt : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Camera worldCamera;
        [Tooltip("The SHIFT meter's track (it pulses).")]
        [SerializeField] private RectTransform track;
        [Tooltip("The up-arrow of the SHIFT key (shape_shift).")]
        [SerializeField] private Sprite arrowSprite;
        [SerializeField] private Sprite glowSprite;

        private sealed class Keycap
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Lip, Edge, Face, Arrow;
            public TMP_Text Label;
        }

        private RectTransform _layer;
        private Keycap _barCap, _letterCap, _shiftKey, _capsKey;
        private TMP_Text _barLabel;
        private float _keysShow, _capsShow;

        /// <summary>The SHIFT key drawn over the bar's own word (there whenever SHIFT can be used).</summary>
        public bool ShiftKeyShown => _shiftKey != null && _shiftKey.Group.alpha > 0.5f;
        /// <summary>The CAPS LOCK key beside it (there whenever the bar is full).</summary>
        public bool CapsKeyShown => _capsKey != null && _capsKey.Group.alpha > 0.5f;
        private Image _barGlow;
        private TMP_Text _calloutTitle;
        private CanvasGroup _callout;
        private Prompt _prompt, _lastPrompt;
        private float _strength, _popAt = -10f, _readyFor, _letterShow;
        private bool _firstSeen, _firstOver;
        private int _shifts, _caps;
        private bool _built, _subscribed;

        /// <summary>What SHIFT would do right now (None while there's nothing to press).</summary>
        public Prompt Current => _prompt;
        /// <summary>How loud the nudge is now (eases to 0 once you've SHIFTed enough this run).</summary>
        public float Strength => _strength;
        public bool CalloutShown => _callout != null && _callout.alpha > 0.5f;
        public string CalloutText => _calloutTitle != null ? _calloutTitle.text : "";
        public bool BarCapShown => _shiftKey != null && _shiftKey.Group.alpha > 0.5f;
        public bool LetterCapShown => _letterCap != null && _letterCap.Group.alpha > 0.5f;
        /// <summary>The keycap beside your letter, in the HUD canvas (tests: it follows the letter).</summary>
        public RectTransform LetterCapRect => _letterCap?.Rect;
        /// <summary>The bar's pulse right now (1 = still).</summary>
        public float BarScale => track != null ? track.localScale.y : 1f;
        public int ShiftsSeen => _shifts;
        public int CapsSeen => _caps;
        public Color CapColor => _shiftKey != null ? _shiftKey.Edge.color : Color.clear;

        private void OnEnable() => Subscribe(true);
        private void OnDisable() => Subscribe(false);

        private void Subscribe(bool on)
        {
            if (loop == null || loop.Player == null || on == _subscribed) return;
            _subscribed = on;
            if (on) loop.Player.Shifted += OnShifted;
            else loop.Player.Shifted -= OnShifted;
        }

        private void OnShifted(bool caps)
        {
            if (BenchMode.Active || loop.State != RunState.Running) return;
            _shifts++;
            if (caps) _caps++;
            if (_firstSeen) _firstOver = true;
        }

        private void Build()
        {
            if (_built) return;
            _built = true;
            _layer = UiKit.Rect(track != null ? track.parent : transform, "ShiftPrompt", Vector2.zero, Vector2.zero);
            _layer.anchorMin = Vector2.zero;
            _layer.anchorMax = Vector2.one;
            _layer.offsetMin = _layer.offsetMax = Vector2.zero;
            Sprite glow = glowSprite != null ? glowSprite : FeelService.GlowSprite;
            _barGlow = UiKit.Image(_layer, "BarGlow", Vector2.zero, new Vector2(820f, 130f), Color.clear, glow);
            _barGlow.preserveAspect = false;
            Bottom(_barGlow.rectTransform, new Vector2(0f, 56f));
            if (track != null) _layer.SetSiblingIndex(track.GetSiblingIndex()); // the glow under the bar

            _barCap = MakeCap("BarCap", new Vector2(210f, 70f), 34f);
            Bottom(_barCap.Rect, new Vector2(0f, 164f));
            _letterCap = MakeCap("LetterCap", new Vector2(132f, 46f), 22f);
            _letterCap.Rect.anchorMin = _letterCap.Rect.anchorMax = new Vector2(0.5f, 0.5f);
            // 2026-11-30 (playtest: "the word shift at the bottom of the bar should look like shift, like the key ... the
            // shift and the caps lock should both be there at the bottom when it's usable").
            _shiftKey = MakeCap("ShiftKey", new Vector2(126f, 42f), 21f);
            _capsKey = MakeCap("CapsKey", new Vector2(178f, 42f), 21f, "CAPS LOCK");
            Transform label = track != null && track.parent != null ? track.parent.Find("ShiftLabel") : null;
            _barLabel = label != null ? label.GetComponent<TMP_Text>() : null;

            var calloutRt = UiKit.Rect(_layer, "Callout", Vector2.zero, new Vector2(1100f, 120f));
            Bottom(calloutRt, new Vector2(0f, 262f));
            _callout = calloutRt.gameObject.AddComponent<CanvasGroup>();
            _callout.alpha = 0f;
            _calloutTitle = UiKit.Text(calloutRt, "Title", font, 58f, new Vector2(0f, 22f), new Vector2(1100f, 70f), TextAlignmentOptions.Center, Palette.PowerUp);
            _calloutTitle.characterSpacing = 10f;
        }

        private static void Bottom(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
        }

        /// <summary>A SHIFT keycap: a lip under it, a coloured edge, a dark face, the up-arrow and "SHIFT".</summary>
        private Keycap MakeCap(string name, Vector2 size, float fontSize, string word = "SHIFT")
        {
            var k = new Keycap { Rect = UiKit.Rect(_layer, name, Vector2.zero, size) };
            k.Group = k.Rect.gameObject.AddComponent<CanvasGroup>();
            k.Group.alpha = 0f;
            k.Lip = UiKit.Image(k.Rect, "Lip", new Vector2(0f, -size.y * 0.09f), size, Color.white);
            k.Edge = UiKit.Image(k.Rect, "Edge", Vector2.zero, size, Color.white);
            k.Face = UiKit.Image(k.Rect, "Face", Vector2.zero, size - new Vector2(8f, 8f), UiKit.WithAlpha(Palette.Background, 0.96f));
            float icon = size.y * 0.58f;
            k.Arrow = UiKit.Image(k.Rect, "Arrow", new Vector2(-size.x / 2f + size.y * 0.52f, 0f), new Vector2(icon, icon), Color.white, arrowSprite);
            k.Label = UiKit.Text(k.Rect, "Label", font, fontSize, new Vector2(size.y * 0.26f, 0f), new Vector2(size.x - size.y * 0.7f, size.y),
                TextAlignmentOptions.Center, Color.white);
            k.Label.text = word;
            k.Label.characterSpacing = 3f;
            return k;
        }

        private void LateUpdate()
        {
            Build();
            Subscribe(true);
            PlayerController p = loop != null ? loop.Player : null;
            // Not on a screen, the bench, the LAB, dead, or the CLEAR beat after a wave (the meter is about to be paid out).
            bool clearing = loop != null && loop.Waves != null && loop.Waves.IsRunning && (loop.Waves.AwaitingContinue || loop.Waves.InOutro);
            bool playing = p != null && loop.State == RunState.Running && !BenchMode.Active && !loop.IsLab && !p.Damageable.IsDead && !clearing;
            _prompt = playing ? ShiftPromptRules.For(p.ShiftMeter, p.IsShifted, p.CapsLockReady) : Prompt.None;
            float dt = Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;

            if (_prompt != Prompt.None)
            {
                if (!_firstSeen) _firstSeen = true;
                _readyFor += dt;
            }
            else _readyFor = 0f;
            if (_firstSeen && _readyFor > ShiftPromptRules.CalloutSeconds && _prompt == Prompt.Shift) _firstOver = true;
            if (_prompt != _lastPrompt && _prompt != Prompt.None) _popAt = Time.unscaledTime; // it pops up again
            _lastPrompt = _prompt;

            float target = ShiftPromptRules.Strength(_prompt, _shifts, _caps);
            // In fast (0.25 s), out slower (0.6 s); a SHIFT drops it at once.
            _strength = _prompt == Prompt.None ? 0f : Mathf.MoveTowards(_strength, target, dt / (target > _strength ? 0.25f : 0.6f));
            if (!playing) _strength = 0f;

            bool caps = _prompt == Prompt.Caps;
            Color c = caps ? Palette.Accent : Palette.PowerUp;
            float now = Time.unscaledTime;
            float beat = 0.5f + 0.5f * Mathf.Sin(now * (caps ? 9f : 6f));
            float pop = Mathf.Clamp01((now - _popAt) / 0.35f);
            float popScale = pop < 1f ? Mathf.LerpUnclamped(0.3f, 1f, Ease.OutBack(pop)) : 1f;

            // The bar: it swells and glows in time.
            float k = _strength;
            if (track != null) track.localScale = new Vector3(1f + 0.02f * k * beat, 1f + (caps ? 0.6f : 0.45f) * k * beat, 1f);
            _barGlow.color = UiKit.WithAlpha(c, k * ((caps ? 0.3f : 0.2f) + (caps ? 0.35f : 0.25f) * beat));

            // 2026-12-01 (playtest: "just the one gold shift + the extra one by the character for the first time"): one key on
            // the bar's own word, whenever SHIFT can be used: mint, and gold while the bar is full. Nothing else down there.
            PaintCap(_barCap, c, 0f, 1f, Vector2.zero);
            PaintCap(_capsKey, c, 0f, 1f, Vector2.zero);
            _keysShow = _prompt == Prompt.None || !playing ? 0f : Mathf.MoveTowards(_keysShow, 1f, dt / 0.2f);
            PaintCap(_shiftKey, c, _keysShow, 1f + (caps ? 0.06f : 0.03f) * beat, Vector2.zero);
            Bottom(_shiftKey.Rect, new Vector2(0f, 98f));
            if (_barLabel != null) _barLabel.alpha = 1f - _keysShow;

            // The keycap under your letter, following it and pulsing: the first time in a run only (like the callout).
            float letterAlpha = k;
            Vector2 local = Vector2.zero;
            if (letterAlpha > 0f && !LetterSpot(p, out local)) letterAlpha = 0f;
            PaintCap(_letterCap, c, letterAlpha, popScale * (1f + 0.05f * beat), local + new Vector2(0f, 5f * Mathf.Sin(now * 5f)));

            // The callout: the first time SHIFT is ready this run, and a gold CAPS LOCK READY.
            bool callout = ShiftPromptRules.Callout(_prompt, _strength, !_firstOver, _readyFor);
            if (callout)
            {
                _calloutTitle.text = ShiftPromptRules.CalloutTitle(_prompt);
                _calloutTitle.color = caps ? Color.Lerp(Palette.Accent, Palette.Flash, 0.35f * beat) : Color.Lerp(Palette.PowerUp, Palette.Flash, 0.2f * beat);
            }
            float calloutTarget = callout ? _strength : 0f;
            _callout.alpha = Mathf.MoveTowards(_callout.alpha, calloutTarget, dt / 0.25f);
            if (!playing) _callout.alpha = 0f;
            _callout.transform.localScale = Vector3.one * (callout ? popScale : 1f);
        }

        private void PaintCap(Keycap cap, Color c, float alpha, float scale, Vector2 pos)
        {
            cap.Group.alpha = alpha;
            if (alpha <= 0.001f) return;
            cap.Rect.anchoredPosition = pos;
            cap.Rect.localScale = Vector3.one * scale;
            cap.Edge.color = c;
            cap.Lip.color = Color.Lerp(c, Palette.Background, 0.6f);
            cap.Arrow.color = c;
            cap.Label.color = c;
        }

        /// <summary>Where the letter's keycap goes: just under it, kept on screen.</summary>
        private bool LetterSpot(PlayerController p, out Vector2 local)
        {
            local = Vector2.zero;
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            if (p == null || cam == null) return false;
            Vector3 world = p.transform.position + new Vector3(0f, -1.05f, 0f) * Mathf.Max(1f, p.SizeScale);
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z < 0f) return false;
            // Milestone 23: where the CRT's bent picture draws that spot.
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, Feel.CrtScreen.PictureToScreen(screen), null, out local)) return false;
            Rect r = _layer.rect;
            local.x = Mathf.Clamp(local.x, r.xMin + 80f, r.xMax - 80f);
            local.y = Mathf.Clamp(local.y - 18f, r.yMin + 40f, r.yMax - 40f);
            return true;
        }
    }
}
