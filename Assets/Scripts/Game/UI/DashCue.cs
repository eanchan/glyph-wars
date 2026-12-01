using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Milestone 20 (playtest: "the dash shows it's ready"): with Space Bar, a small cooldown pip under your letter fills while the
    /// dash recharges; when a dash comes back, a white ring flashes on the letter, a tick sounds and "DASH" pops up and fades.
    /// Built at runtime on the run HUD; a pure view of <see cref="PlayerController"/>.
    /// </summary>
    public sealed class DashCue : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Camera worldCamera;
        [Tooltip("A ring (shape_ring): the pip's track and its fill.")]
        [SerializeField] private Sprite ringSprite;

        private RectTransform _layer, _pip;
        private Image _track, _fill;
        private TMP_Text _word;
        private int _lastLeft = -1;
        private float _cueAt = -10f;
        private bool _built;
        private const float PipSize = 46f;

        /// <summary>Times a dash came back and the cue played (tests).</summary>
        public int ReadyCues { get; private set; }
        /// <summary>The recharge pip is on screen, and how full it is.</summary>
        public bool PipShown => _pip != null && _pip.gameObject.activeSelf && _track.color.a > 0.05f;
        public float PipFill => _fill != null ? _fill.fillAmount : 0f;
        /// <summary>The "DASH" pop is up right now.</summary>
        public bool WordShown => _word != null && _word.alpha > 0.05f;

        private void Build()
        {
            if (_built) return;
            _built = true;
            _layer = UiKit.Rect(transform, "DashCue", Vector2.zero, Vector2.zero);
            _layer.anchorMin = Vector2.zero;
            _layer.anchorMax = Vector2.one;
            _layer.offsetMin = _layer.offsetMax = Vector2.zero;
            _pip = UiKit.Rect(_layer, "Pip", Vector2.zero, new Vector2(PipSize, PipSize));
            _track = UiKit.Image(_pip, "Track", Vector2.zero, new Vector2(PipSize, PipSize), Color.clear, ringSprite);
            _fill = UiKit.Image(_pip, "Fill", Vector2.zero, new Vector2(PipSize, PipSize), Color.clear, ringSprite);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Radial360;
            _fill.fillOrigin = (int)Image.Origin360.Top;
            _fill.fillClockwise = true;
            _word = UiKit.Text(_layer, "Word", font, 24f, Vector2.zero, new Vector2(140f, 32f), TextAlignmentOptions.Center, Palette.Flash);
            _word.text = "DASH";
            _word.characterSpacing = 4f;
            _word.alpha = 0f;
        }

        private void LateUpdate()
        {
            Build();
            PlayerController p = loop != null ? loop.Player : null;
            bool on = p != null && loop.State == RunState.Running && !BenchMode.Active && p.Stats.DashLevel > 0 && !p.Damageable.IsDead;
            if (!on || !Spot(p, out Vector2 at))
            {
                _pip.gameObject.SetActive(false);
                _word.alpha = 0f;
                _lastLeft = -1;
                return;
            }
            int left = p.DashesLeft;
            if (_lastLeft >= 0 && left > _lastLeft) Cue(p);
            _lastLeft = left;

            // The pip: under the letter while the next dash recharges; it pops and fades as the dash comes back.
            float charge = p.DashCharge;
            float since = Time.time - _cueAt; // game time: a pause holds it
            bool recharging = charge < 0.999f;
            bool popping = since < 0.4f;
            _pip.gameObject.SetActive(recharging || popping);
            _pip.anchoredPosition = at + new Vector2(0f, -70f * Mathf.Max(1f, p.SizeScale));
            Color c = Palette.Player;
            if (recharging)
            {
                _pip.localScale = Vector3.one;
                _fill.fillAmount = charge;
                _track.color = UiKit.WithAlpha(Color.Lerp(Palette.Grid, Palette.Text, 0.25f), 0.8f);
                _fill.color = c;
            }
            else
            {
                float k = since / 0.4f;
                _pip.localScale = Vector3.one * Mathf.Lerp(1.6f, 2.2f, k);
                _fill.fillAmount = 1f;
                _track.color = Color.clear;
                _fill.color = UiKit.WithAlpha(Palette.Flash, 1f - k);
            }

            // "DASH" pops up over the letter and drifts.
            float w = since / 0.6f;
            _word.alpha = w < 1f ? 1f - w * w : 0f;
            _word.rectTransform.anchoredPosition = at + new Vector2(0f, 60f * Mathf.Max(1f, p.SizeScale) + 18f * Mathf.Clamp01(w));
            _word.transform.localScale = Vector3.one * (w < 0.2f ? Mathf.Lerp(1.4f, 1f, w / 0.2f) : 1f);
        }

        private void Cue(PlayerController p)
        {
            ReadyCues++;
            _cueAt = Time.time;
            FeelService.Ring(p.transform.position, 1.05f * Mathf.Max(1f, p.SizeScale), Palette.Flash, 0.3f, 0.45f);
            AudioService.PlayPitched(SfxId.UiClick, 0.45f, 1.7f, 0.05f);
        }

        private bool Spot(PlayerController p, out Vector2 local)
        {
            local = Vector2.zero;
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return false;
            Vector3 screen = cam.WorldToScreenPoint(p.transform.position);
            // Milestone 23: where the CRT's bent picture draws the letter.
            return screen.z >= 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_layer, Feel.CrtScreen.PictureToScreen(screen), null, out local);
        }
    }
}
