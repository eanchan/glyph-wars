using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// 2026-12-01 (playtest: "do phone controls"): touch play. Nothing happens until a finger touches the screen; from then on:
    /// <list type="bullet">
    /// <item>In a wave: the left half is a stick to move, the right half a stick to aim. Holding the aim stick fires (the O
    /// charges while it's held and launches when you let go). SHIFT, BOMB (once unlocked), DASH and a pause button sit on
    /// the screen.</item>
    /// <item>On every menu and between-waves screen: a tap is a mouse click (a virtual mouse follows the finger), so the
    /// screens built for the mouse work as they are.</item>
    /// </list>
    /// <see cref="PlayerInputReader"/> reads the statics here.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        /// <summary>A finger has touched the screen this session: the sticks and buttons are in use.</summary>
        public static bool Active { get; private set; }
        public static Vector2 Move { get; private set; }
        /// <summary>The last direction the aim stick pointed (unit length; up until it's first used).</summary>
        public static Vector2 Aim { get; private set; } = Vector2.up;
        public static bool AimHeld { get; private set; }
        public static bool ShiftHeld { get; private set; }
        public static bool BombHeld { get; private set; }
        public static bool DashHeld { get; private set; }
        public static TouchControls Instance { get; private set; }

        /// <summary>How far (as a share of the screen's height) a stick travels to full tilt; the dead middle.</summary>
        public const float StickTravel = 0.11f, DeadZone = 0.18f, AimDeadZone = 0.3f;

        /// <summary>Where the two sticks sit (parts of the screen).</summary>
        public static readonly Vector2 LeftRest = new Vector2(0.14f, 0.24f), RightRest = new Vector2(0.80f, 0.26f);

        /// <summary>Show touch words and pictures instead of keys and a mouse: a phone or tablet, or a finger has touched.</summary>
        public static bool Touchy => Active || Application.isMobilePlatform;

        private sealed class Stick
        {
            public int Finger = -1;
            public Vector2 Origin, Value;
            /// <summary>Where the stick sits, as a part of the screen (it never moves: 2026-12-01 playtest).</summary>
            public Vector2 Rest;
            public Image Base, Knob;
            /// <summary>The circle drawn where the stick is: its edge is as far as the knob travels.</summary>
            public Image Ring;
        }

        private sealed class Pad
        {
            public string Name;
            public Vector2 At;      // share of the screen (0..1)
            public float Radius;    // share of the screen's height
            public int Finger = -1;
            public Image Disc;
            public TMP_Text Label;
            public bool Shown = true;
        }

        private readonly Stick _left = new Stick(), _right = new Stick();
        private Pad _shift, _bomb, _dash, _pause;
        private Pad[] _pads;
        private GameLoop _loop;
        private RectTransform _layer;
        private CanvasGroup _group;
        private Mouse _mouse;
        private int _tapFinger = -1, _tapStep;
        private bool _tapUp;
        private Vector2 _tapAt;

        /// <summary>The two stick circles (tests).</summary>
        public Image LeftRing => _left.Ring;
        public Image RightRing => _right.Ring;
        public bool LayerShown => _group != null && _group.alpha > 0.5f;
        public Mouse VirtualMouse => _mouse;

        /// <summary>Every play session starts with touch off (statics outlive a session when domain reload is off).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            Instance = null;
            Aim = Vector2.up;
            Clear();
        }

        /// <summary>Where the virtual mouse rests between taps: off the screen, so nothing stays hovered.</summary>
        private static readonly Vector2 Parked = new Vector2(-100f, -100f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Instance != null) return;
            var go = new GameObject("TouchControls");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<TouchControls>();
        }

        private void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Active = false;
                Clear();
            }
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
        }

        private static void Clear()
        {
            Move = Vector2.zero;
            AimHeld = ShiftHeld = BombHeld = DashHeld = false;
        }

        private void Update()
        {
            // Something else may have switched it off since OnEnable (an input reset): reading touches would throw.
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
            var touches = Touch.activeTouches;
            ControlWords.Touch = Touchy;
            if (!Active)
            {
                if (touches.Count == 0) return;
                Active = true;
            }
            if (_loop == null) _loop = FindFirstObjectByType<GameLoop>();
            if (_loop == null) return;
            Build();
            bool playing = _loop.State == RunState.Running && _loop.Player != null && _loop.Player.ControlsEnabled;
            if (_group != null) _group.alpha = Mathf.MoveTowards(_group.alpha, playing ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (playing)
            {
                ReleaseTap();
                Play(touches);
            }
            else
            {
                Drop(_left);
                Drop(_right);
                foreach (Pad p in _pads) p.Finger = -1;
                Clear();
                Menu(touches);
            }
            Paint();
        }

        // ---------- In a wave: two sticks and the buttons ----------

        private void Play(UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches)
        {
            float h = Mathf.Max(1f, Screen.height), w = Mathf.Max(1f, Screen.width);
            PlayerStats stats = _loop.Player.Stats;
            _bomb.Shown = stats != null && stats.BombsUnlocked;
            _dash.Shown = stats != null && stats.DashLevel > 0;
            foreach (Touch t in touches)
            {
                int id = t.touchId;
                Vector2 at = t.screenPosition;
                bool down = t.phase == TouchPhase.Began;
                bool up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                if (down)
                {
                    Pad pad = PadAt(at, w, h);
                    if (pad != null)
                    {
                        pad.Finger = id;
                        if (pad == _pause) _loop.Pause();
                    }
                    else if (at.x < w * 0.5f && _left.Finger < 0) Grab(_left, id, new Vector2(_left.Rest.x * w, _left.Rest.y * h));
                    else if (at.x >= w * 0.5f && _right.Finger < 0) Grab(_right, id, new Vector2(_right.Rest.x * w, _right.Rest.y * h));
                }
                if (id == _left.Finger) Tilt(_left, at, h);
                if (id == _right.Finger) Tilt(_right, at, h);
                if (!up) continue;
                if (id == _left.Finger) Drop(_left);
                if (id == _right.Finger) Drop(_right);
                foreach (Pad p in _pads)
                    if (p.Finger == id) p.Finger = -1;
            }
            // A finger that vanished without an "ended" (the browser took it): let go.
            Forget(_left, touches);
            Forget(_right, touches);
            foreach (Pad p in _pads)
                if (p.Finger >= 0 && !Has(touches, p.Finger)) p.Finger = -1;

            Move = _left.Finger >= 0 && _left.Value.magnitude > DeadZone ? _left.Value : Vector2.zero;
            bool aiming = _right.Finger >= 0 && _right.Value.magnitude > AimDeadZone;
            if (aiming) Aim = _right.Value.normalized;
            AimHeld = aiming;
            ShiftHeld = _shift.Finger >= 0;
            BombHeld = _bomb.Shown && _bomb.Finger >= 0;
            DashHeld = _dash.Shown && _dash.Finger >= 0;
        }

        private static bool Has(UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches, int id)
        {
            foreach (Touch t in touches)
                if (t.touchId == id) return true;
            return false;
        }

        private static void Forget(Stick s, UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches)
        {
            if (s.Finger >= 0 && !Has(touches, s.Finger)) Drop(s);
        }

        private static void Grab(Stick s, int id, Vector2 at)
        {
            s.Finger = id;
            s.Origin = at;
            s.Value = Vector2.zero;
        }

        private static void Tilt(Stick s, Vector2 at, float screenHeight)
        {
            float travel = StickTravel * screenHeight;
            // The base stays put: a finger past the rim just holds the knob on the rim, full tilt.
            s.Value = Vector2.ClampMagnitude((at - s.Origin) / travel, 1f);
        }

        private static void Drop(Stick s)
        {
            s.Finger = -1;
            s.Value = Vector2.zero;
        }

        private Pad PadAt(Vector2 at, float w, float h)
        {
            foreach (Pad p in _pads)
            {
                if (!p.Shown) continue;
                Vector2 c = new Vector2(p.At.x * w, p.At.y * h);
                if (Vector2.Distance(at, c) <= p.Radius * h * 1.15f) return p;
            }
            return null;
        }

        // ---------- On a screen: a tap is a click ----------

        private void Menu(UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches)
        {
            // One finger drives the virtual mouse: it moves there first, presses a frame later (so the screen sees what's
            // under it before the click), and lets go a frame after the finger lifts.
            bool have = false;
            foreach (Touch t in touches)
            {
                if (_tapFinger < 0 && t.phase == TouchPhase.Began)
                {
                    _tapFinger = t.touchId;
                    _tapStep = 0;
                    _tapUp = false;
                }
                if (t.touchId != _tapFinger) continue;
                have = true;
                _tapAt = t.screenPosition;
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) _tapUp = true;
            }
            if (_tapFinger < 0)
            {
                if (_park)
                {
                    _park = false;
                    SendMouse(Parked, false);
                }
                return;
            }
            if (!have) _tapUp = true;
            if (_tapStep == 0)
            {
                SendMouse(_tapAt, false);
                _tapStep = 1;
            }
            else if (_tapStep == 1)
            {
                SendMouse(_tapAt, true);
                _tapStep = 2;
            }
            else if (_tapUp)
            {
                // Let go where the finger was, then (next frame) off the screen: a tap leaves nothing hovered.
                SendMouse(_tapAt, false);
                _tapFinger = -1;
                _park = true;
            }
            else SendMouse(_tapAt, true);
        }

        private void ReleaseTap()
        {
            if (_tapFinger < 0 && !_park) return;
            SendMouse(Parked, false);
            _tapFinger = -1;
            _park = false;
        }

        private Vector2 _lastMouse;
        private bool _park;

        private void SendMouse(Vector2 at, bool pressed)
        {
            if (_mouse == null) _mouse = InputSystem.AddDevice<Mouse>("TouchMouse");
            var state = new MouseState { position = at, delta = at - _lastMouse }.WithButton(MouseButton.Left, pressed);
            _lastMouse = at;
            InputSystem.QueueStateEvent(_mouse, state);
        }

        // ---------- What you see ----------

        private void Build()
        {
            if (_layer != null) return;
            Hud hud = FindFirstObjectByType<Hud>();
            Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            TMP_Text any = canvas.GetComponentInChildren<TMP_Text>(true);
            TMP_FontAsset font = any != null ? any.font : null;
            _layer = UiKit.Rect(canvas.transform, "TouchControls", Vector2.zero, Vector2.zero);
            _layer.anchorMin = Vector2.zero;
            _layer.anchorMax = Vector2.one;
            _layer.offsetMin = _layer.offsetMax = Vector2.zero;
            _group = _layer.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
            Sprite glow = FeelService.GlowSprite;
            _left.Rest = LeftRest;
            _right.Rest = RightRest;
            foreach (Stick s in new[] { _left, _right })
            {
                s.Base = UiKit.Image(_layer, "StickBase", Vector2.zero, new Vector2(300f, 300f), Color.clear, glow);
                s.Knob = UiKit.Image(_layer, "StickKnob", Vector2.zero, new Vector2(130f, 130f), Color.clear, glow);
                s.Ring = UiKit.Image(_layer, "StickRing", Vector2.zero, new Vector2(300f, 300f), Color.clear, FeelService.RingSprite);
                s.Base.raycastTarget = s.Knob.raycastTarget = s.Ring.raycastTarget = false;
            }
            _shift = MakePad("SHIFT", new Vector2(0.91f, 0.56f), 0.085f, Palette.PowerUp, font);
            _bomb = MakePad("BOMB", new Vector2(0.80f, 0.72f), 0.07f, Palette.Accent, font);
            _dash = MakePad("DASH", new Vector2(0.92f, 0.80f), 0.07f, Palette.Text, font);
            _pause = MakePad("II", new Vector2(0.045f, 0.62f), 0.05f, Palette.Text, font);
            _pads = new[] { _shift, _bomb, _dash, _pause };
        }

        private Pad MakePad(string label, Vector2 at, float radius, Color c, TMP_FontAsset font)
        {
            var p = new Pad { Name = label, At = at, Radius = radius };
            float size = radius * 2f * 1080f;
            p.Disc = UiKit.Image(_layer, "Pad_" + label, Vector2.zero, new Vector2(size, size) * 1.5f, UiKit.WithAlpha(c, 0.3f), FeelService.GlowSprite);
            p.Disc.raycastTarget = false;
            p.Disc.rectTransform.anchorMin = p.Disc.rectTransform.anchorMax = at;
            p.Disc.rectTransform.anchoredPosition = Vector2.zero;
            if (font != null)
            {
                p.Label = UiKit.Text(p.Disc.rectTransform, "Label", font, label.Length <= 2 ? 44f : 30f, Vector2.zero, new Vector2(size * 1.5f, size),
                    TextAlignmentOptions.Center, c);
                p.Label.text = label;
                p.Label.raycastTarget = false;
            }
            return p;
        }

        private void Paint()
        {
            ControlWords.Touch = Touchy;
            if (_layer == null) return;
            PaintStick(_left, _left.Rest, Palette.Text);
            PaintStick(_right, _right.Rest, Palette.PowerUp);
            // SHIFT turns gold when CAPS LOCK is ready (as the bar does).
            bool caps = _loop != null && _loop.Player != null && _loop.State == RunState.Running && _loop.Player.CapsLockReady;
            Color shift = caps ? Palette.Accent : Palette.PowerUp;
            _shift.Disc.color = UiKit.WithAlpha(shift, _shift.Disc.color.a);
            if (_shift.Label != null) _shift.Label.color = shift;
            foreach (Pad p in _pads)
            {
                p.Disc.enabled = p.Shown;
                if (p.Label != null) p.Label.enabled = p.Shown;
                Color c = p.Disc.color;
                c.a = p.Finger >= 0 ? 0.7f : 0.3f;
                p.Disc.color = c;
            }
        }

        private void PaintStick(Stick s, Vector2 rest, Color c)
        {
            bool held = s.Finger >= 0;
            Vector2 screen = new Vector2(rest.x * Screen.width, rest.y * Screen.height);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, screen, null, out Vector2 local);
            float travel = StickTravel * _layer.rect.height;
            s.Base.rectTransform.anchoredPosition = local;
            s.Knob.rectTransform.anchoredPosition = local + s.Value * travel;
            s.Base.color = UiKit.WithAlpha(c, held ? 0.22f : 0.1f);
            s.Knob.color = UiKit.WithAlpha(c, held ? 0.6f : 0.25f);
            // 2026-12-01 (playtest: "draw the circle where the controls are for the joysticks").
            s.Ring.rectTransform.anchoredPosition = local;
            s.Ring.rectTransform.sizeDelta = Vector2.one * (travel * 2f + 70f);
            s.Ring.color = UiKit.WithAlpha(c, held ? 0.85f : 0.5f);
        }
    }
}
