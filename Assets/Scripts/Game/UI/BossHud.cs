using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// The boss's HUD: a bar across the top of the screen (Σ THE SUM, four phase pips, its HP with a lagging "damage" ghost,
    /// notches at the phase lines, a status line: the phase's name and SHELLED / OPEN / DENIED / CRACKED / SPLIT), the intro banner ("THE SUM",
    /// "THE FINAL NUMBER" under Σ as the camera looks at it) and, on the win screen, "Σ DELETED IN 84.2s". Built at runtime under the run HUD;
    /// purely a view of <see cref="GameLoop.Boss"/>. The font has no Greek, so Σ is the boss's own sprite beside the text.
    /// </summary>
    public sealed class BossHud : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite sigmaSprite;
        [SerializeField] private Sprite pipSprite;

        private const float BarWidth = 640f, BarHeight = 16f;

        private SigmaBoss _boss;
        private CanvasGroup _bar, _banner, _winLine;
        private RectTransform _barRoot, _fill, _ghost;
        private Image _fillImg, _ghostImg, _border, _icon;
        private TMP_Text _name, _status, _bannerTitle, _bannerSub, _winText;
        private readonly Image[] _pips = new Image[SigmaRules.Phases];
        private float _ghostFrac = 1f, _ghostHoldUntil, _lastFrac = 1f, _flashUntil, _shownAt = -1f;
        private int _lastPhase = 1;
        private float _deadAt = -1f;
        private bool _built;

        /// <summary>The bar is up (tests).</summary>
        public bool BarVisible => _bar != null && _bar.alpha > 0.5f;
        public string NameText => _name != null ? _name.text : "";
        /// <summary>The HP fill (0..1).</summary>
        public float FillAmount => _fill != null ? _fill.localScale.x : 0f;
        /// <summary>The phase the pips show (1-4).</summary>
        public int PipPhase => _lastPhase;
        public int PipCount => _pips.Length;
        public string StatusText => _status != null ? _status.text : "";
        public bool BannerVisible => _banner != null && _banner.alpha > 0.5f;
        public string BannerText => _bannerTitle != null ? _bannerTitle.text : "";
        public string BannerSubText => _bannerSub != null ? _bannerSub.text : "";
        public bool WinLineVisible => _winLine != null && _winLine.alpha > 0.5f;
        /// <summary>The bar says the boss is gone ("DELETED") as it fades.</summary>
        public bool ShowsDeleted => _deadAt >= 0f && _status != null && _status.text == "DELETED";
        public string WinLineText => _winText != null ? _winText.text : "";

        private void Awake() => Build();

        private void OnEnable()
        {
            if (loop == null) return;
            loop.BossAppeared += OnBoss;
            loop.StateChanged += OnState;
        }

        private void OnDisable()
        {
            if (loop == null) return;
            loop.BossAppeared -= OnBoss;
            loop.StateChanged -= OnState;
            if (!ReferenceEquals(_boss, null)) _boss.PhaseChanged -= OnPhase;
        }

        private void OnBoss(SigmaBoss boss)
        {
            if (!ReferenceEquals(_boss, null)) _boss.PhaseChanged -= OnPhase;
            _boss = boss;
            _boss.PhaseChanged += OnPhase;
            _ghostFrac = _lastFrac = 1f;
            _lastPhase = 1;
            _deadAt = -1f;
            _shownAt = Time.unscaledTime;
            // Endless returns wear their level ("THE SUM  LV 2") and a banner of their own.
            int level = boss.Scaling.Level;
            SigmaProfile pr = boss.Profile;
            _name.text = level > 0 ? $"{pr.Name}  LV {level}" : pr.Name;
            _bannerTitle.text = pr.Name;
            _bannerSub.text = pr.Mini ? pr.Tagline
                : level > 0 ? $"RETURN {level}" : pr.Tagline;
            // Milestone 21: the subtotal's own bar: its two pips, its one notch, its amber.
            LayoutPhases(pr);
            SetFill(1f);
        }

        /// <summary>The pips and notches for <paramref name="pr"/>'s phases (Σ four, the subtotal two).</summary>
        private void LayoutPhases(SigmaProfile pr)
        {
            int n = pr.Phases;
            // Its Σ on the bar is small too.
            _icon.rectTransform.localScale = Vector3.one * (pr.Mini ? 0.72f : 1f);
            for (int i = 0; i < _pips.Length; i++)
            {
                _pips[i].enabled = i < n;
                // Right-aligned as before: the last pip keeps its place.
                _pips[i].rectTransform.anchoredPosition = new Vector2(BarWidth / 2f - 89f + (i + _pips.Length - n) * 27f, -18f);
            }
            for (int k = 0; k < _notches.Count; k++)
            {
                int ph = k + 2;
                bool on = ph <= n;
                _notches[k].enabled = on;
                if (on) _notches[k].rectTransform.anchoredPosition = new Vector2(-BarWidth / 2f + BarWidth * pr.PhaseTop(ph), -46f);
            }
        }

        private readonly System.Collections.Generic.List<Image> _notches = new System.Collections.Generic.List<Image>();
        /// <summary>Pips shown (tests: the subtotal shows 2).</summary>
        public int PipsShown
        {
            get
            {
                int c = 0;
                foreach (Image p in _pips)
                    if (p != null && p.enabled) c++;
                return c;
            }
        }

        private bool Mini => !ReferenceEquals(_boss, null) && _boss.IsMini;
        private Color PhaseCol(int phase) => Palette.ForBossPhase(Mini, phase);

        private void OnPhase(int phase)
        {
            _flashUntil = Time.unscaledTime + 0.35f;
            if (isActiveAndEnabled) StartCoroutine(Ease.Tween(0.45f, k => _barRoot.localScale = Vector3.one * (1.08f - 0.08f * k), Ease.OutCubic));
        }

        private void OnState(RunState state)
        {
            if (state == RunState.Won && loop.BossDefeated)
            {
                _winText.text = $"DELETED IN {loop.BossKillSeconds:0.0}s";
                LayoutWinLine();
                _winLine.alpha = 1f;
                if (isActiveAndEnabled) StartCoroutine(Ease.Tween(0.4f, k => _winLine.transform.localScale = Vector3.one * Ease.OutBack(k), t => t));
                _bar.alpha = 0f;
            }
            else _winLine.alpha = 0f; // any other screen (a story carried on into endless, a loss, the title)
        }

        private void Update()
        {
            // ReferenceEquals: a deleted Σ is Unity-null the frame after it dies, but its last state (Dead) is what we show.
            if (ReferenceEquals(_boss, null))
            {
                // Gone: let the bar fade out.
                if (_bar.alpha > 0f) _bar.alpha = Mathf.MoveTowards(_bar.alpha, 0f, Time.unscaledDeltaTime * 1.2f);
                _banner.alpha = Mathf.MoveTowards(_banner.alpha, 0f, Time.unscaledDeltaTime * 3f);
                return;
            }
            float now = Time.unscaledTime;
            bool dead = _boss.State == SigmaState.Dead || _boss.Body == null;
            if (dead && _deadAt < 0f)
            {
                _deadAt = now;
                _status.text = "DELETED";
                _status.color = Palette.SigmaCore;
                SetFill(0f);
            }
            Banner();
            // The bar comes in as its intro lands.
            float want = dead ? Mathf.Clamp01(1f - (now - _deadAt) / 1.6f) : _boss.IntroProgress >= 0.4f ? 1f : 0f;
            _bar.alpha = Mathf.MoveTowards(_bar.alpha, want, Time.unscaledDeltaTime * 3f);
            if (dead)
            {
                _ghostFrac = Mathf.MoveTowards(_ghostFrac, 0f, Time.unscaledDeltaTime * 1.5f);
                _ghost.localScale = new Vector3(_ghostFrac, 1f, 1f);
                if (now - _deadAt > 1.8f) _boss = null;
                return;
            }

            float frac = _boss.HpFraction;
            if (frac < _lastFrac - 1e-4f)
            {
                _ghostHoldUntil = now + 0.35f;
                _flashUntil = Mathf.Max(_flashUntil, now + 0.05f);
            }
            _lastFrac = frac;
            SetFill(frac);
            if (now >= _ghostHoldUntil) _ghostFrac = Mathf.MoveTowards(_ghostFrac, frac, Time.unscaledDeltaTime * 0.6f);
            _ghostFrac = Mathf.Max(_ghostFrac, frac);
            _ghost.localScale = new Vector3(_ghostFrac, 1f, 1f);

            int phase = _boss.Phase;
            _lastPhase = phase;
            Color col = PhaseCol(phase);
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * (phase >= 3 ? 9f : 4f));
            bool inv = _boss.Invulnerable;
            Color fill = inv ? Color.Lerp(col, Palette.Locked, 0.55f) : phase >= 3 ? Color.Lerp(col, Palette.SigmaCore, 0.25f * pulse) : col;
            if (now < _flashUntil) fill = Color.Lerp(fill, Palette.Flash, 0.65f);
            _fillImg.color = fill;
            _border.color = new Color(col.r, col.g, col.b, 0.55f + 0.3f * (phase >= 3 ? pulse : 0f));
            _icon.color = Color.Lerp(col, Palette.SigmaCore, 0.3f);
            for (int i = 0; i < _pips.Length; i++)
            {
                Image p = _pips[i];
                // Pip i is phase i + 1 (the subtotal shows its first two, moved to the right end: LayoutPhases).
                int ph = i + 1;
                bool current = ph == phase, passed = ph < phase;
                Color pc = PhaseCol(Mathf.Max(1, ph));
                p.color = current ? Color.Lerp(pc, Palette.Flash, 0.25f * pulse)
                    : passed ? new Color(pc.r, pc.g, pc.b, 0.3f)
                    : new Color(Palette.Locked.r, Palette.Locked.g, Palette.Locked.b, 0.8f);
                p.rectTransform.localScale = Vector3.one * (current ? 1.15f + 0.1f * pulse : 0.85f);
            }
            _status.text = Status(out Color sc);
            _status.color = sc;
        }

        /// <summary>
        /// Milestone 19 ("I don't like it saying things like... shelled... divide and shell and all that"): the bar shows no
        /// phase or shell words in the fight (the pips, the colours and the hexagon say it); only INCOMING before it and DELETED
        /// after. M15's status line (the phase's name, SHELLED / OPEN / DENIED / CRACKED, the copies) is <see cref="DebugStatus"/>.
        /// </summary>
        private string Status(out Color c)
        {
            c = Palette.Text;
            if (_boss.State == SigmaState.Intro)
            {
                c = Mini ? Palette.SubtotalHot : Palette.SigmaWarn;
                return "INCOMING";
            }
            DebugStatus(out c);
            return "";
        }

        /// <summary>M15's status words (no longer shown; kept for tools and the log).</summary>
        public string DebugStatus(out Color c)
        {
            c = Palette.Text;
            if (_boss == null) return "";
            // Milestone 15: the phase's name, then whether hits land (SHELLED: the hexagon is up) or not.
            string phase = _boss.PhaseName;
            switch (_boss.State)
            {
                case SigmaState.Intro:
                    c = Palette.SigmaWarn;
                    return "INCOMING";
                case SigmaState.Transition:
                    c = PhaseCol(_boss.Phase);
                    return _boss.Phase == _boss.Profile.EnragedFrom ? $"{phase}  \u00b7  ENRAGED" : $"{phase}  \u00b7  SHELLED";
            }
            if (_boss.Anchored)
            {
                c = Palette.SigmaShell;
                int n = _boss.Anchors.Count;
                return $"{phase}  \u00b7  SHELLED  \u00b7  DELETE ITS {n} {(n == 1 ? "PIECE" : "PIECES")}";
            }
            if (_boss.Divided)
            {
                c = Palette.SigmaSplit;
                return $"{phase}  \u00b7  {_boss.Copies.Count} COPIES  \u00b7  OPEN";
            }
            if (_boss.Shelled)
            {
                c = Palette.SigmaShell;
                return $"{phase}  \u00b7  SHELLED";
            }
            c = PhaseCol(_boss.Phase);
            if (_boss.Act == SigmaAct.Denied) return $"{phase}  \u00b7  DENIED  \u00b7  OPEN";
            if (_boss.Act == SigmaAct.Cracked) return $"{phase}  \u00b7  CRACKED  \u00b7  OPEN";
            return _boss.Enraged ? $"{phase}  \u00b7  OPEN  \u00b7  +SWIFT" : $"{phase}  \u00b7  OPEN";
        }

        /// <summary>The intro banner: a big Σ pops in as it slams together, "THE SUM" under it, then it all fades.</summary>
        private void Banner()
        {
            float p = _boss.IntroProgress;
            if (_boss.State != SigmaState.Intro)
            {
                _banner.alpha = Mathf.MoveTowards(_banner.alpha, 0f, Time.unscaledDeltaTime * 3f);
                return;
            }
            float intro = _boss.Profile.IntroSeconds;
            float t = p * intro;
            // It pops in as the digits slam together (Σ's at 1.1 s; the subtotal's sooner, its intro is shorter).
            float at = Mathf.Min(1.1f, intro * 0.45f);
            float k = Mathf.Clamp01((t - at) / 0.35f);
            _banner.alpha = t < at ? 0f : Mathf.Clamp01(Mathf.Min(k * 2f, (intro - t) / 0.35f + 0.2f));
            _bannerTitle.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, Ease.OutBack(k));
            float flick = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f);
            _bannerTitle.color = Mini ? Color.Lerp(Palette.Subtotal, Palette.SigmaCore, 0.25f * flick)
                : Color.Lerp(Palette.SigmaCore, Palette.Sigma, 0.15f * flick);
            _bannerSub.color = Mini ? Palette.SubtotalHot : Palette.SigmaWarn;
            _bannerTitle.characterSpacing = Mathf.Lerp(60f, 22f, Ease.OutCubic(k));
        }

        private void SetFill(float frac) => _fill.localScale = new Vector3(Mathf.Clamp01(frac), 1f, 1f);

        // ---------- Building ----------

        private void Build()
        {
            if (_built) return;
            _built = true;
            var root = (RectTransform)transform;

            // The bar, top centre, under the timer and wave rows.
            // 640 wide so it clears the gear row (SHIELD / BOMB) on the left.
            _bar = Group("BossBar", root, new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(BarWidth + 40f, 70f));
            _barRoot = (RectTransform)_bar.transform;
            _icon = Img("Sigma", _barRoot, Top, new Vector2(-BarWidth / 2f + 14f, -18f), new Vector2(26f, 34f), Palette.Sigma, sigmaSprite);
            _icon.preserveAspect = true;
            _name = Text("Name", _barRoot, Top, new Vector2(-BarWidth / 2f + 34f, -18f), new Vector2(300f, 40f), 28f, TextAlignmentOptions.MidlineLeft, Palette.Text);
            _name.characterSpacing = 8f;
            _status = Text("Status", _barRoot, Top, new Vector2(BarWidth / 2f - 122f, -18f), new Vector2(420f, 36f), 20f, TextAlignmentOptions.MidlineRight, Palette.Text);
            _status.characterSpacing = 4f;
            for (int i = 0; i < _pips.Length; i++)
            {
                _pips[i] = Img($"Pip{i + 1}", _barRoot, Top, new Vector2(BarWidth / 2f - 89f + i * 27f, -18f), new Vector2(18f, 18f), Palette.Locked, pipSprite);
            }
            float barY = -46f;
            _border = Img("Border", _barRoot, Top, new Vector2(0f, barY), new Vector2(BarWidth + 6f, BarHeight + 6f), Palette.Sigma, null);
            Img("Track", _barRoot, Top, new Vector2(0f, barY), new Vector2(BarWidth, BarHeight), Palette.Panel, null);
            _ghostImg = Img("Ghost", _barRoot, Top, new Vector2(-BarWidth / 2f, barY), new Vector2(BarWidth, BarHeight), new Color(1f, 1f, 1f, 0.55f), null);
            _ghost = _ghostImg.rectTransform;
            _ghost.pivot = new Vector2(0f, 0.5f);
            _ghost.anchoredPosition = new Vector2(-BarWidth / 2f, barY);
            _fillImg = Img("Fill", _barRoot, Top, new Vector2(-BarWidth / 2f, barY), new Vector2(BarWidth, BarHeight), Palette.Sigma, null);
            _fill = _fillImg.rectTransform;
            _fill.pivot = new Vector2(0f, 0.5f);
            _fill.anchoredPosition = new Vector2(-BarWidth / 2f, barY);
            // Notches where the phases change.
            for (int ph = 2; ph <= SigmaRules.Phases; ph++)
            {
                float at = SigmaRules.PhaseTop(ph);
                _notches.Add(Img("Notch", _barRoot, Top, new Vector2(-BarWidth / 2f + BarWidth * at, barY), new Vector2(4f, BarHeight + 10f),
                    new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0.95f), null));
            }
            _bar.alpha = 0f;

            // The intro banner, under Σ (the camera is on it: the real glyph is the big Σ), above the SHIFT meter.
            _banner = Group("BossBanner", root, new Vector2(0.5f, 0.27f), Vector2.zero, new Vector2(1400f, 220f));
            var b = (RectTransform)_banner.transform;
            _bannerTitle = Text("Title", b, Mid, new Vector2(0f, 30f), new Vector2(1400f, 130f), 110f, TextAlignmentOptions.Center, Palette.SigmaCore);
            _bannerTitle.text = "THE SUM";
            _bannerTitle.characterSpacing = 22f;
            _bannerSub = Text("Sub", b, Mid, new Vector2(0f, -52f), new Vector2(1400f, 50f), 34f, TextAlignmentOptions.Center, Palette.SigmaWarn);
            _bannerSub.text = "THE FINAL NUMBER";
            _bannerSub.characterSpacing = 6f;
            _banner.alpha = 0f;

            // The win screen's line: [Σ] DELETED IN 84.2s.
            _winLine = Group("BossWin", root, new Vector2(0.5f, 0.535f), Vector2.zero, new Vector2(900f, 70f));
            var w = (RectTransform)_winLine.transform;
            Image wi = Img("Sigma", w, Mid, new Vector2(-200f, 0f), new Vector2(40f, 54f), Palette.SigmaHot, sigmaSprite);
            wi.preserveAspect = true;
            _winText = Text("Text", w, Mid, new Vector2(30f, 0f), new Vector2(760f, 64f), 46f, TextAlignmentOptions.MidlineLeft, Palette.SigmaHot);
            _winText.characterSpacing = 6f;
            _winLine.alpha = 0f;
        }

        /// <summary>Centre the Σ + text pair of the win line on screen.</summary>
        private void LayoutWinLine()
        {
            _winText.ForceMeshUpdate();
            float tw = _winText.preferredWidth, iw = 40f, gap = 18f;
            float total = iw + gap + tw;
            var icon = (RectTransform)_winLine.transform.Find("Sigma");
            icon.anchoredPosition = new Vector2(-total / 2f + iw / 2f, 2f);
            _winText.rectTransform.pivot = new Vector2(0f, 0.5f);
            _winText.rectTransform.anchoredPosition = new Vector2(-total / 2f + iw + gap, 0f);
        }

        private static CanvasGroup Group(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, anchor.y >= 1f ? 1f : 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var g = go.AddComponent<CanvasGroup>();
            g.interactable = g.blocksRaycasts = false;
            return g;
        }

        private static readonly Vector2 Top = new Vector2(0.5f, 1f), Mid = new Vector2(0.5f, 0.5f);

        private static Image Img(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TMP_Text Text(string name, RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            // Left/right-aligned text grows from its position (a name after the icon, a status before the pips).
            rt.pivot = align == TextAlignmentOptions.MidlineLeft ? new Vector2(0f, 0.5f)
                : align == TextAlignmentOptions.MidlineRight ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.richText = false;
            return t;
        }
    }
}
