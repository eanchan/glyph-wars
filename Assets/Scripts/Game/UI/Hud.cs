using System.Collections;
using System.Text;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Goal, pressure and state screens. Purely a view: reads <see cref="GameLoop"/> and reacts to its state changes.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        [SerializeField] private GameLoop loop;
        [SerializeField] private TMP_Text health;
        [SerializeField] private TMP_Text enemies;
        [SerializeField] private TMP_Text timer;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private TMP_Text money;
        [Tooltip("Floating '+$N SHIFT' next to the money when leftover SHIFT is cashed in.")]
        [SerializeField] private TMP_Text moneyGain;
        [Tooltip("Label above the SHIFT meter.")]
        [SerializeField] private TMP_Text upperTimer;
        [SerializeField] private RectTransform shiftFill;
        [SerializeField] private Image shiftFillImage;
        [SerializeField] private TMP_Text wave;
        [Tooltip("Shield charges under the money (and the Space Bar dash).")]
        [SerializeField] private TMP_Text gear;
        [Tooltip("Milestone 13: bombs on their own row under the shields, shown once bombs are unlocked.")]
        [SerializeField] private TMP_Text bombs;
        [Tooltip("HP bar, $, shields and bombs: also shown over the between-waves screens (so they never print them again).")]
        [SerializeField] private CanvasGroup vitalsGroup;
        [Tooltip("Full-screen flash (shield breaks; a faint warm tint under a bomb's glow).")]
        [SerializeField] private Image flash;
        [Tooltip("Bomb flash: a post-processing volume (strong bloom + exposure) pulsed from 1 to 0, so the bomb glows.")]
        [SerializeField] private Volume flashVolume;
        [Tooltip("The combo banner's title material: a dark outline and underlay (the font's Mobile material shows none).")]
        [SerializeField] private Material bannerMaterial;
        [SerializeField] private CanvasGroup runGroup;
        [Tooltip("Dark overlay behind state screens so text stays readable over the live arena.")]
        [SerializeField] private Image scrim;
        [SerializeField] private string gameTitle = "GLYPH WARS";

        private readonly StringBuilder _sb = new StringBuilder(32);
        private Coroutine _bannerTween;
        private int _lastHp = -1, _lastMaxHp = -1, _lastEnemies = -1, _lastWaveTotal = -1, _lastMoney = -1;
        private float _lastWealth = -1f;
        private Coroutine _gainPop;
        private float _titleFontSize;
        private Coroutine _moneyPop;
        private Coroutine _flashFade, _gearPop, _glowFade;
        private int _lastShields = -1, _lastShieldCap = -1, _lastBombs = -1, _lastBombCap = -1;
        private int _incomingBannerFor;
        private readonly System.Collections.Generic.List<Image> _barFills = new System.Collections.Generic.List<Image>();
        private readonly System.Collections.Generic.List<RectTransform> _barTracks = new System.Collections.Generic.List<RectTransform>();
        private int _bars = 1;

        public string TitleText => title.text;
        public string SubtitleText => subtitle.text;
        /// <summary>The line at the bottom of the screen (milestone 24: the title's short controls line; empty everywhere else).</summary>
        public string HintText => hint != null ? hint.text : "";
        public string EnemiesText => enemies.text;
        public string HealthText => health.text;
        public string MoneyText => money.text;
        /// <summary>The money line (the between-waves screens hang Midas Touch's tooltip on it).</summary>
        public RectTransform MoneyRect => money != null ? money.rectTransform : null;
        public string ShiftLabelText => upperTimer.text;
        public string WaveText => wave.text;
        public string MoneyGainText => moneyGain.text;
        public string GearText => gear.text;
        /// <summary>The bomb row under the shields ("" while bombs are locked).</summary>
        public string BombText => bombs != null ? bombs.text : "";
        public RectTransform GearRect => gear.rectTransform;
        public RectTransform BombRect => bombs != null ? bombs.rectTransform : null;
        /// <summary>The HP bar, $, shields and bombs are on screen (tests: also over the between-waves screens).</summary>
        public bool VitalsVisible => vitalsGroup == null ? runGroup.alpha > 0.5f : vitalsGroup.alpha > 0.5f;
        /// <summary>Bars drawn on the SHIFT meter (1 until Both Shifts adds more).</summary>
        public int MeterBars => _bars;
        public float FlashAlpha => flash.color.a;
        /// <summary>The bomb's glow pulse (flash volume weight, 0..1).</summary>
        public float GlowWeight => flashVolume != null ? flashVolume.weight : 0f;

        private Coroutine _waveBanner;

        private void OnEnable()
        {
            loop.StateChanged += OnStateChanged;
            loop.Waves.WaveStarted += OnWaveStarted;
            loop.Waves.WaveCleared += OnWaveCleared;
            loop.ShiftCashedOut += OnShiftCashedOut;
            loop.Waves.WaveIncoming += OnWaveIncoming;
            loop.Waves.MiniBossArriving += OnMiniBossArriving;
            loop.Player.BombUsed += OnBombUsed;
            loop.Player.ShieldBlocked += OnShieldBlocked;
            loop.ComboRevealed += OnComboRevealed;
            loop.Player.Shifted += OnShifted;
            loop.Player.DeadKeyUsed += OnDeadKey;
            SigmaBoss.Roared += OnSigmaRoared;
            loop.AffixIntroduced += OnAffixIntroduced;
        }

        /// <summary>The banner of the combo moment (empty when none is showing).</summary>
        public string ComboBannerText { get; private set; } = "";
        public int ComboBanners { get; private set; }
        /// <summary>The combo banner wears its outlined material right now (tests).</summary>
        public bool BannerOutlined { get; private set; }

        /// <summary>
        /// The combo moment: "COMBO: FIRESTORM" in gold over the get-ready beat, the recipe under it, a gold flash and the
        /// glow pulse (bloom) while the game runs in slow motion.
        /// </summary>
        private void OnComboRevealed(UpgradeDef combo)
        {
            if (!isActiveAndEnabled || combo == null) return;
            if (_waveBanner != null) StopCoroutine(_waveBanner);
            string head = $"COMBO: {combo.Name.ToUpperInvariant()}";
            string sub = combo.Recipe != null ? combo.Recipe.Text.ToUpperInvariant() : "";
            ComboBannerText = head;
            ComboBanners++;
            _waveBanner = StartCoroutine(ComboBanner(head, sub));
            // Real time: the moment plays in slow motion, the flash shouldn't crawl.
            if (_flashFade != null) StopCoroutine(_flashFade);
            _flashFade = StartCoroutine(Ease.Tween(0.9f, k =>
                flash.color = new Color(Palette.Combo.r, Palette.Combo.g, Palette.Combo.b, 0.5f * (1f - k)), Ease.OutCubic));
            Glow(0.9f);
        }

        private IEnumerator ComboBanner(string head, string sub)
        {
            Show(head, sub, Palette.Combo);
            // Long names shrink to fit (the title is sized for "GLYPH WAR"); a dark outline keeps the gold readable over
            // the gold blast behind it.
            title.fontSize = _titleFontSize * Mathf.Min(1f, 13f / Mathf.Max(1, head.Length));
            Material plain = title.fontSharedMaterial;
            if (bannerMaterial != null) title.fontSharedMaterial = bannerMaterial;
            BannerOutlined = bannerMaterial != null;
            EnsureBands();
            // Real seconds (it plays in slow motion), but frozen time (hit-stop, a pause) doesn't count; a pause or a screen
            // ends it (their own title takes over).
            float shown = 0f;
            while (shown < 2.2f && loop.State == RunState.Running)
            {
                if (Time.timeScale > 0f) shown += Time.unscaledDeltaTime;
                float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                title.color = Color.Lerp(Palette.Combo, Palette.ComboHot, k * 0.6f);
                // Dark letterbox bands under the lines: gold on a gold blast needs the contrast.
                float band = Mathf.Clamp01(shown / 0.12f) * Mathf.Clamp01((2.2f - shown) / 0.35f);
                SetBands(band);
                yield return null;
            }
            SetBands(0f);
            if (loop.State == RunState.Running) Show("", "", Palette.Text);
            title.fontSize = _titleFontSize;
            title.fontSharedMaterial = plain;
            BannerOutlined = false;
            ComboBannerText = "";
            _waveBanner = null;
        }

        private Image _titleBand, _subBand;

        /// <summary>The combo banner's letterbox bands (made once, under the title and subtitle).</summary>
        private void EnsureBands()
        {
            if (_titleBand == null) _titleBand = MakeBand(title.rectTransform, 0.62f);
            if (_subBand == null) _subBand = MakeBand(subtitle.rectTransform, 0.7f);
        }

        private Image MakeBand(RectTransform under, float heightOfLine)
        {
            var go = new GameObject("ComboBand", typeof(RectTransform));
            go.transform.SetParent(under.parent, false);
            go.transform.SetSiblingIndex(under.GetSiblingIndex());
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = under.anchorMin;
            rt.pivot = under.pivot;
            rt.anchoredPosition = under.anchoredPosition;
            rt.sizeDelta = new Vector2(4000f, under.sizeDelta.y * heightOfLine);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0f);
            return img;
        }

        private void SetBands(float k)
        {
            Color c = Palette.Background;
            // With the outlined title the bands only need to calm the blast behind it.
            float titleAlpha = bannerMaterial != null ? 0.45f : 0.72f;
            if (_titleBand != null) _titleBand.color = new Color(c.r, c.g, c.b, titleAlpha * k);
            if (_subBand != null) _subBand.color = new Color(c.r, c.g, c.b, 0.6f * k);
        }

        /// <summary>Σ's phase change / OVERFLOW roar: its colour washes the screen for a moment and the bloom pulses.</summary>
        private void OnSigmaRoared(Color c)
        {
            Flash(c, 0.22f, 0.55f);
            Glow(0.5f);
            SigmaFlashes++;
        }

        /// <summary>Flashes for Σ's roars and CAPS LOCK (tests).</summary>
        public int SigmaFlashes { get; private set; }
        public int CapsFlashes { get; private set; }

        /// <summary>Dead Key saved you: a gold flash and the bloom.</summary>
        private void OnDeadKey()
        {
            Flash(Palette.Accent, 0.3f, 0.6f);
            Glow(0.6f);
        }

        /// <summary>Absolute Zero: a frost flash when your shockwave freezes the field. CAPS LOCK: a gold flash and the bloom.</summary>
        private void OnShifted(bool caps)
        {
            if (caps)
            {
                CapsFlashes++;
                Flash(Palette.Accent, 0.18f, 0.45f);
                Glow(0.45f);
            }
            if (loop.Upgrades.Stats.Has(Combo.AbsoluteZero) && (loop.Player.Character.shiftRipple || loop.Upgrades.Stats.RippleOnShift))
                Flash(Palette.Frozen, caps ? 0.3f : 0.2f, 0.45f);
        }

        private void OnDisable()
        {
            loop.StateChanged -= OnStateChanged;
            loop.Waves.WaveStarted -= OnWaveStarted;
            loop.Waves.WaveCleared -= OnWaveCleared;
            loop.ShiftCashedOut -= OnShiftCashedOut;
            loop.Waves.WaveIncoming -= OnWaveIncoming;
            loop.Waves.MiniBossArriving -= OnMiniBossArriving;
            loop.Player.BombUsed -= OnBombUsed;
            loop.Player.ShieldBlocked -= OnShieldBlocked;
            loop.ComboRevealed -= OnComboRevealed;
            loop.Player.Shifted -= OnShifted;
            loop.Player.DeadKeyUsed -= OnDeadKey;
            SigmaBoss.Roared -= OnSigmaRoared;
            loop.AffixIntroduced -= OnAffixIntroduced;
        }

        private void OnBombUsed(Vector2 _)
        {
            // The glow does the work (bloom + exposure on everything, so colours stay saturated instead of going grey);
            // the overlay only adds a faint warm tint.
            Glow(0.55f);
            Flash(Palette.Accent, 0.12f, 0.3f);
        }

        private void Glow(float seconds)
        {
            if (!isActiveAndEnabled || flashVolume == null) return;
            if (_glowFade != null) StopCoroutine(_glowFade);
            flashVolume.weight = 1f;
            // Game time: the glow holds through the bomb's hit-stop, then falls off fast.
            _glowFade = StartCoroutine(Ease.Tween(seconds, k => flashVolume.weight = 1f - k, Ease.OutCubic, unscaled: false));
        }

        private void OnShieldBlocked() => Flash(Palette.Shield, 0.14f, 0.2f);

        private void Flash(Color color, float alpha, float seconds)
        {
            if (!isActiveAndEnabled) return;
            if (_flashFade != null) StopCoroutine(_flashFade);
            // Game time: the flash holds through the bomb's hit-stop.
            _flashFade = StartCoroutine(Ease.Tween(seconds, k => flash.color = new Color(color.r, color.g, color.b, alpha * (1f - k)), Ease.OutCubic, unscaled: false));
        }

        private void OnShiftCashedOut(int amount)
        {
            if (!isActiveAndEnabled) return;
            if (_gainPop != null) StopCoroutine(_gainPop);
            moneyGain.text = $"+$ {amount} UNUSED SHIFT";
            _gainPop = StartCoroutine(GainPop());
        }

        private IEnumerator GainPop()
        {
            var rt = moneyGain.rectTransform;
            Vector2 home = rt.anchoredPosition;
            yield return Ease.Tween(1.6f, k =>
            {
                rt.anchoredPosition = home + Vector2.up * (24f * k);
                Color c = Palette.Coin;
                c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                moneyGain.color = c;
                moneyGain.transform.localScale = Vector3.one * (k < 0.15f ? 1f + 0.4f * (1f - k / 0.15f) : 1f);
            }, t => t);
            rt.anchoredPosition = home;
            moneyGain.text = "";
            _gainPop = null;
        }

        /// <summary>The get-ready beat after the between-waves screen: the banner goes up while the spots are telegraphed.</summary>
        private void OnWaveIncoming(int n)
        {
            if (loop.State != RunState.Running) return;
            if (loop.Waves.IsBossWave(n)) return; // Σ's intro is its own banner (BossHud)
            if (_waveBanner != null) StopCoroutine(_waveBanner);
            const string sub = "GET READY";
            _incomingBannerFor = n;
            WaveTheme theme = loop.Waves.ThemeOf(n);
            if (theme != WaveTheme.None)
            {
                // A themed endless wave: its name is the banner, in its colour.
                _waveBanner = StartCoroutine(ThemeBanner(theme, n, loop.Waves.GetReadySeconds + 0.9f, sub));
                return;
            }
            _waveBanner = StartCoroutine(Banner(n == loop.Waves.TotalWaves ? "FINAL WAVE" : $"WAVE {n}", loop.Waves.GetReadySeconds + 0.5f, sub));
        }

        /// <summary>
        /// Milestone 21: wave 5's last number is gone, but the wave isn't over: "MINI BOSS" goes up in the subtotal's amber while
        /// its spot is telegraphed; its own intro banner (BossHud) follows as it lands.
        /// </summary>
        private void OnMiniBossArriving(int n)
        {
            if (loop.State != RunState.Running) return;
            if (_waveBanner != null) StopCoroutine(_waveBanner);
            LastMiniBossBanner = "MINI BOSS";
            _waveBanner = StartCoroutine(MiniBanner(loop.Waves.MiniBossArrivalSeconds + 0.2f, n));
        }

        /// <summary>The last mini-boss banner shown ("MINI BOSS"), for tests.</summary>
        public string LastMiniBossBanner { get; private set; } = "";

        private IEnumerator MiniBanner(float seconds, int n)
        {
            Show("MINI BOSS", "", Palette.Subtotal); // milestone 24: only that it's coming
            yield return new WaitForSeconds(seconds);
            if (loop.State == RunState.Running) Show("", "", Palette.Text);
            _waveBanner = null;
        }

        /// <summary>The banner of the last themed wave announced ("SYMBOL RUSH"), for tests.</summary>
        public string LastThemeBanner { get; private set; } = "";

        private IEnumerator ThemeBanner(WaveTheme theme, int n, float seconds, string sub)
        {
            string head = EndlessRules.ThemeName(theme);
            LastThemeBanner = head;
            Show(head, $"WAVE {n}", Palette.ForTheme(theme));
            title.fontSize = _titleFontSize * Mathf.Min(1f, 11f / Mathf.Max(1, head.Length));
            AudioService.Play(SfxId.AffixAlert, 0.8f, 0f);
            yield return new WaitForSeconds(seconds);
            if (loop.State == RunState.Running) Show("", "", Palette.Text);
            title.fontSize = _titleFontSize;
            _waveBanner = null;
        }

        private void OnWaveStarted(int n)
        {
            if (loop.State != RunState.Running) return;
            if (loop.Waves.IsBossWave(n)) return; // Σ's intro is its own banner (BossHud)
            if (_incomingBannerFor == n) return; // announced during the get-ready beat
            if (_waveBanner != null) StopCoroutine(_waveBanner);
            const string sub = "";
            WaveTheme theme = loop.Waves.ThemeOf(n);
            if (theme != WaveTheme.None)
            {
                _waveBanner = StartCoroutine(ThemeBanner(theme, n, 1.6f, sub));
                return;
            }
            _waveBanner = StartCoroutine(Banner(n == loop.Waves.TotalWaves ? "FINAL WAVE" : $"WAVE {n}", 1.3f, sub));
        }

        private void OnWaveCleared(int n)
        {
            if (loop.State != RunState.Running || n >= loop.Waves.TotalWaves) return;
            if (_waveBanner != null) StopCoroutine(_waveBanner);
            _waveBanner = StartCoroutine(Banner("CLEAR", 1f));
        }

        private IEnumerator Banner(string text, float seconds, string sub = "")
        {
            Show(text, sub, Palette.Accent);
            yield return new WaitForSeconds(seconds);
            if (loop.State == RunState.Running) Show("", "", Palette.Text);
            _waveBanner = null;
        }

        /// <summary>Milestone 17: on character select the title sits this much higher (the chips under it, a gap for the live letter).</summary>
        public const float SelectTitleLift = 55f;
        private Vector2 _titlePos;

        private void Awake()
        {
            _titleFontSize = title.fontSize;
            _titlePos = title.rectTransform.anchoredPosition;
            BuildHealthBar();
        }

        // ---------- The HP bar (milestone 11) ----------

        private RectTransform _hpFill, _hpGhost;
        private Image _hpFillImage, _hpGhostImage, _hpTrackImage;
        private float _hpGhostFrac = 1f, _hpHitAt = float.MinValue;
        /// <summary>The bar's width in HUD units at <see cref="PlayerHp.Base"/> max HP; more max HP makes it a little longer.</summary>
        private const float HpBarWidth = 320f, HpBarMaxWidth = 470f, HpBarHeight = 26f;

        /// <summary>The HP bar's fill (0..1) and the lagging white "ghost" of what the last hit took.</summary>
        public float HealthBarFill => _hpFill != null ? _hpFill.localScale.x : 0f;
        public float HealthBarGhost => _hpGhost != null ? _hpGhost.localScale.x : 0f;
        public bool HealthBarVisible => _hpFill != null && _hpFill.gameObject.activeInHierarchy;

        /// <summary>A track, a lagging ghost and a fill at the top left; the HP text moves to its right as "76/100".</summary>
        private void BuildHealthBar()
        {
            if (health == null) return;
            RectTransform text = health.rectTransform;
            var track = new GameObject("HpTrack", typeof(RectTransform));
            track.transform.SetParent(text.parent, false);
            track.transform.SetSiblingIndex(text.GetSiblingIndex());
            var tr = (RectTransform)track.transform;
            tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
            tr.anchoredPosition = new Vector2(text.anchoredPosition.x, text.anchoredPosition.y - 12f);
            tr.sizeDelta = new Vector2(HpBarWidth, HpBarHeight);
            _hpTrackImage = track.AddComponent<Image>();
            _hpTrackImage.color = new Color(Palette.Grid.r, Palette.Grid.g, Palette.Grid.b, 0.9f);
            _hpTrackImage.raycastTarget = false;
            _hpGhost = BarPart(tr, "HpGhost", Palette.Flash, out _hpGhostImage);
            _hpFill = BarPart(tr, "HpFill", Palette.Health, out _hpFillImage);
            text.anchoredPosition = new Vector2(tr.anchoredPosition.x + HpBarWidth + 18f, text.anchoredPosition.y);
        }

        private static RectTransform BarPart(RectTransform parent, string name, Color color, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);
            image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rt;
        }

        private void UpdateHealthBar(int hp, int max)
        {
            if (_hpFill == null) return;
            float frac = max > 0 ? Mathf.Clamp01((float)hp / max) : 0f;
            _hpFill.localScale = new Vector3(frac, 1f, 1f);
            // The ghost holds what the hit took for a moment, then drains down to the fill (heals jump straight up).
            float since = Time.unscaledTime - _hpHitAt;
            if (frac >= _hpGhostFrac) _hpGhostFrac = frac;
            else if (since > 0.35f) _hpGhostFrac = Mathf.MoveTowards(_hpGhostFrac, frac, Time.unscaledDeltaTime * 0.9f);
            _hpGhost.localScale = new Vector3(_hpGhostFrac, 1f, 1f);
            _hpGhostImage.color = new Color(1f, 1f, 1f, 0.75f);
            bool danger = PlayerHp.InDanger(hp, max);
            Color fill = danger ? Color.Lerp(Palette.Danger, Palette.Flash, 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f))) : Palette.Health;
            if (since < 0.15f) fill = Color.Lerp(fill, Palette.Flash, 1f - since / 0.15f);
            _hpFillImage.color = fill;
            // More max HP, a longer bar (up to a cap), so +HP upgrades show.
            var track = (RectTransform)_hpFill.parent;
            float width = Mathf.Clamp(HpBarWidth * Mathf.Sqrt(Mathf.Max(1, max) / (float)PlayerHp.Base), HpBarWidth * 0.8f, HpBarMaxWidth);
            if (!Mathf.Approximately(track.sizeDelta.x, width))
            {
                track.sizeDelta = new Vector2(width, HpBarHeight);
                health.rectTransform.anchoredPosition = new Vector2(track.anchoredPosition.x + width + 18f, health.rectTransform.anchoredPosition.y);
            }
        }

        private void Start() => OnStateChanged(loop.State);

        private void Update()
        {
            // The title's line of controls follows the device (a finger can touch after the title is up).
            if (hint != null && loop.State == RunState.Title && hint.text != ControlWords.TitleHint) hint.text = ControlWords.TitleHint;
            Damageable d = loop.Player.Damageable;
            int hp = d.Health != null ? d.Health.Current : 0;
            int max = d.Health != null ? d.Health.Max : 0;
            if (hp != _lastHp || max != _lastMaxHp)
            {
                if (hp < _lastHp && _lastHp >= 0) _hpHitAt = Time.unscaledTime;
                _lastHp = hp;
                _lastMaxHp = max;
                // 100-point HP (milestone 11): a bar with the number beside it (pips stopped working at 100).
                health.text = $"{hp}/{max}";
                health.color = PlayerHp.InDanger(hp, max) ? Palette.Danger : Palette.Text;
            }
            UpdateHealthBar(hp, max);

            // This wave's count (a run-long total grew forever in endless); a brood's eggs count from the start.
            int left = loop.WaveLeft, total = loop.WaveTotal;
            if (left != _lastEnemies || total != _lastWaveTotal)
            {
                _lastEnemies = left;
                _lastWaveTotal = total;
                // Milestone 13: one number, what's left (was "1/5").
                enemies.text = loop.State == RunState.Title || loop.State == RunState.Select ? "" : $"LEFT {left}";
            }

            int m = loop.Wallet != null ? loop.Wallet.Money : 0;
            float wealth = loop.Upgrades.Stats.WealthBonus;
            if (m != _lastMoney || !Mathf.Approximately(wealth, _lastWealth))
            {
                bool gained = m > _lastMoney && _lastMoney >= 0;
                bool lost = m < _lastMoney;
                _lastMoney = m;
                _lastWealth = wealth;
                // Midas Touch: what your $ is worth in damage right now.
                money.text = loop.Upgrades.Stats.Has(Combo.MidasTouch)
                    ? $"$ {m}  <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Palette.ComboHot)}>DMG +{Mathf.RoundToInt(wealth * 100f)}%</color></size>"
                    : $"$ {m}";
                money.color = lost ? Palette.Danger : Palette.Coin;
                if ((gained || lost) && isActiveAndEnabled)
                {
                    if (_moneyPop != null) StopCoroutine(_moneyPop);
                    Color from = money.color;
                    _moneyPop = StartCoroutine(Ease.Tween(lost ? 0.6f : 0.25f, k =>
                    {
                        money.transform.localScale = Vector3.one * (1.35f - 0.35f * k);
                        money.color = Color.Lerp(from, Palette.Coin, k); // a loss flashes red, then back to gold
                    }, Ease.OutCubic));
                }
            }

            UpdateGear(loop.Player, loop.Upgrades.Stats);

            UpdateShiftMeter(loop.Player);
            int wn = loop.Waves.CurrentWave;
            wave.text = loop.Waves.WaveLabel(wn);
            WaveTheme wt = wn > 0 ? loop.Waves.ThemeOf(wn) : WaveTheme.None;
            wave.color = wn > 0 && loop.Waves.IsBossWave(wn) ? Palette.SigmaHot
                : wt != WaveTheme.None ? Color.Lerp(Palette.ForTheme(wt), Palette.Text, 0.25f)
                : loop.IsEndless ? Color.Lerp(Palette.Endless, Palette.Text, 0.55f) : Palette.Text;

            float t = loop.RunTime;
            timer.text = $"{(int)(t / 60f):00}:{t % 60f:00.0}";
            UpdateToasts();
        }

        // ---------- Affix intro toasts ----------

        private sealed class Toast
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public float Age;
            public float Y;
        }

        private readonly System.Collections.Generic.List<Toast> _toasts = new System.Collections.Generic.List<Toast>();
        private readonly System.Collections.Generic.List<EnemyAffix> _toastQueue = new System.Collections.Generic.List<EnemyAffix>();
        /// <summary>Intros that arrived since the last frame: shown one by one, or as one summary when there are many.</summary>
        private readonly System.Collections.Generic.List<EnemyAffix> _toastBatch = new System.Collections.Generic.List<EnemyAffix>();
        private const int MaxToasts = 2;
        private const float ToastTop = -196f, ToastHeight = 44f, ToastGap = 8f, ToastIn = 0.2f, ToastHold = 2.2f, ToastOut = 0.4f;

        /// <summary>The last affix name tag shown ("FROST"; a summary lists the names), how many were shown, how many are up.</summary>
        public string AffixToastText { get; private set; } = "";
        public int AffixToastsShown { get; private set; }
        public int AffixToastsVisible => _toasts.Count;
        /// <summary>Intros waiting for a free slot.</summary>
        public int AffixToastsQueued => _toastQueue.Count;
        /// <summary>Summary tags shown ("FROST  ARMORED  ..."): when more than two are new at once.</summary>
        public int AffixSummaryToasts { get; private set; }

        /// <summary>
        /// The first time an affix appears in a run: a small name tag at the top, under the HUD's top rows ("FROST") with its marker,
        /// in its colour (milestone 11: no explanation; its look says what it does). Several stack; each holds ~2 s and fades.
        /// </summary>
        private void OnAffixIntroduced(EnemyAffix affix)
        {
            if (!isActiveAndEnabled) return;
            // Collected for this frame: a wave brings its new affixes all at once (see FlushToastBatch).
            if (!_toastBatch.Contains(affix)) _toastBatch.Add(affix);
        }

        /// <summary>
        /// The intros that arrived together: one or two get their own toast (two at a time, the rest wait their turn); more
        /// than that (a debug start deep in endless brings all eight) collapse into one summary toast instead of ~18 s of queue.
        /// </summary>
        private void FlushToastBatch()
        {
            if (_toastBatch.Count > MaxToasts) ShowSummaryToast(_toastBatch);
            else
                foreach (EnemyAffix a in _toastBatch)
                {
                    if (_toasts.Count >= MaxToasts) _toastQueue.Add(a);
                    else ShowToast(a);
                }
            _toastBatch.Clear();
        }

        private void ShowToast(EnemyAffix affix)
        {
            // Milestone 11: a name tag only. What an affix does is told by its look (colour, ring, particles), not a sentence.
            string name = AffixRules.Name(affix);
            AffixToastText = name;
            Color c = Palette.ForAffix(affix);
            BuildToast($"AffixToast_{name}", $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{name}</color>",
                c, loop.Spawner != null ? loop.Spawner.AffixMarker(affix) : null);
        }

        /// <summary>"NEW: 8 AFFIXES  ·  FROST  SWIFT  ARMORED …", each name in its colour (they're explained as you meet them).</summary>
        private void ShowSummaryToast(System.Collections.Generic.List<EnemyAffix> affixes)
        {
            var names = new StringBuilder();
            var plain = new StringBuilder();
            foreach (EnemyAffix a in affixes)
            {
                if (names.Length > 0)
                {
                    names.Append("  ");
                    plain.Append(", ");
                }
                names.Append($"<color=#{ColorUtility.ToHtmlStringRGB(Palette.ForAffix(a))}>{AffixRules.Name(a)}</color>");
                plain.Append(AffixRules.Name(a));
            }
            AffixToastText = plain.ToString();
            AffixSummaryToasts++;
            BuildToast("AffixToast_Summary", names.ToString(), Palette.Accent, null);
        }

        private void BuildToast(string objectName, string richText, Color c, Sprite marker)
        {
            AffixToastsShown++;
            var go = new GameObject(objectName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(runGroup.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            var group = go.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = group.blocksRaycasts = false;

            // Text first, to size the panel around it.
            var textGo = new GameObject("Text", typeof(RectTransform));
            var trt = (RectTransform)textGo.transform;
            trt.SetParent(rt, false);
            var text = textGo.AddComponent<TextMeshProUGUI>();
            text.font = title.font;
            text.fontSize = 26f;
            text.characterSpacing = 1.5f;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.richText = true;
            text.text = richText;
            text.ForceMeshUpdate();
            float textWidth = text.preferredWidth;
            const float iconSize = 30f, pad = 14f;
            float width = pad + iconSize + 12f + textWidth + pad + 8f;
            rt.sizeDelta = new Vector2(width, ToastHeight);

            Image border = ToastImage(rt, "Border", Vector2.zero, new Vector2(width + 4f, ToastHeight + 4f), new Color(c.r, c.g, c.b, 0.7f));
            border.transform.SetAsFirstSibling();
            ToastImage(rt, "Fill", Vector2.zero, new Vector2(width, ToastHeight), new Color(Palette.Panel.r, Palette.Panel.g, Palette.Panel.b, 0.9f))
                .transform.SetSiblingIndex(1);
            ToastImage(rt, "Bar", new Vector2(-width / 2f + 3f, 0f), new Vector2(6f, ToastHeight), c).transform.SetSiblingIndex(2);
            if (marker != null)
            {
                Image icon = ToastImage(rt, "Icon", new Vector2(-width / 2f + pad + 8f + iconSize / 2f, 0f), new Vector2(iconSize, iconSize), c);
                icon.sprite = marker;
                icon.preserveAspect = true;
            }
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0f, 0.5f);
            trt.sizeDelta = new Vector2(textWidth + 4f, ToastHeight);
            trt.anchoredPosition = new Vector2(-width / 2f + pad + 8f + iconSize + 12f, 0f);
            textGo.transform.SetAsLastSibling();

            var toast = new Toast { Rect = rt, Group = group, Age = 0f, Y = ToastTop - _toasts.Count * (ToastHeight + ToastGap) };
            rt.anchoredPosition = new Vector2(0f, toast.Y + 30f);
            _toasts.Add(toast);
            AudioService.Play(SfxId.AffixAlert, 0.7f, 0f, 0.25f);
        }

        private static Image ToastImage(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private void UpdateToasts()
        {
            if (_toastBatch.Count > 0) FlushToastBatch();
            while (_toasts.Count < MaxToasts && _toastQueue.Count > 0)
            {
                EnemyAffix next = _toastQueue[0];
                _toastQueue.RemoveAt(0);
                ShowToast(next);
            }
            if (_toasts.Count == 0) return;
            // Real seconds while the game runs (slow motion doesn't drag them out; a pause or a screen holds them).
            float dt = Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f; // a hitch doesn't skip one
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                Toast t = _toasts[i];
                t.Age += dt;
                if (t.Age >= ToastIn + ToastHold + ToastOut || t.Rect == null)
                {
                    if (t.Rect != null) Destroy(t.Rect.gameObject);
                    _toasts.RemoveAt(i);
                }
            }
            for (int i = 0; i < _toasts.Count; i++)
            {
                Toast t = _toasts[i];
                t.Y = Mathf.MoveTowards(t.Y, ToastTop - i * (ToastHeight + ToastGap), 400f * dt); // close the gap when one leaves
                float k = Mathf.Clamp01(t.Age / ToastIn);
                float slide = 30f * (1f - Ease.OutCubic(k));
                t.Rect.anchoredPosition = new Vector2(0f, t.Y + slide);
                float fadeOut = Mathf.Clamp01((ToastIn + ToastHold + ToastOut - t.Age) / ToastOut);
                t.Group.alpha = Mathf.Min(Ease.OutCubic(k), fadeOut);
                t.Rect.localScale = Vector3.one * (k < 1f ? Mathf.Lerp(1.08f, 1f, k) : 1f);
            }
        }

        /// <summary>
        /// "SHIELD ()()()" and, on the row under it (milestone 13), "BOMB ***  Q" once bombs are unlocked: filled for what you
        /// have, dim up to what you can carry.
        /// </summary>
        private int _lastDash = -2;
        private int _lastBombsOn = -1;

        private void UpdateGear(PlayerController p, PlayerStats stats)
        {
            Loadout l = p.Loadout;
            int shields = l.Shields, bombs = l.Bombs;
            int shieldCap = Loadout.ShieldCap(stats), bombCap = Loadout.BombCap(stats);
            // Space Bar: whether a dash is ready, and (En Dash) how many of how many.
            int dash = stats.DashLevel <= 0 ? -1 : (p.DashReady ? 1 : 0) + 10 * p.DashesLeft + 100 * p.MaxDashes;
            int bombsOn = stats.BombsUnlocked ? 1 : 0;
            if (shields == _lastShields && bombs == _lastBombs && shieldCap == _lastShieldCap && bombCap == _lastBombCap && dash == _lastDash &&
                bombsOn == _lastBombsOn) return;
            bool dashOnly = shields == _lastShields && bombs == _lastBombs && shieldCap == _lastShieldCap && bombCap == _lastBombCap &&
                            bombsOn == _lastBombsOn;
            bool bombRowChanged = bombs != _lastBombs || bombCap != _lastBombCap || bombsOn != _lastBombsOn;
            bool shieldRowChanged = shields != _lastShields || shieldCap != _lastShieldCap;
            _lastDash = dash;
            _lastBombsOn = bombsOn;
            bool changed = _lastShields >= 0;
            _lastShields = shields;
            _lastBombs = bombs;
            _lastShieldCap = shieldCap;
            _lastBombCap = bombCap;
            string sh = ColorUtility.ToHtmlStringRGB(Palette.Shield), bo = ColorUtility.ToHtmlStringRGB(Palette.Accent);
            _sb.Clear();
            _sb.Append("<color=#").Append(sh).Append(">SHIELD ");
            Pips(_sb, "()", shields, Mathf.Max(shieldCap, shields));
            _sb.Append("</color>");
            // Space Bar: SPACE lit when the dash is ready, dim while it recharges.
            if (dash >= 0)
            {
                _sb.Append("     <color=#").Append(ColorUtility.ToHtmlStringRGB(Palette.Player)).Append(dash % 10 == 1 ? ">" : "40>").Append("[SPACE]");
                if (p.MaxDashes > 1) _sb.Append(" ×").Append(p.DashesLeft);
                _sb.Append("</color>");
            }
            gear.text = _sb.ToString();
            if (this.bombs != null)
            {
                _sb.Clear();
                if (bombsOn == 1)
                {
                    _sb.Append("<color=#").Append(bo).Append(">BOMB <size=150%><voffset=-0.06em>");
                    Pips(_sb, "•", bombs, Mathf.Max(bombCap, bombs)); // Chakra Petch's * is small and raised
                    _sb.Append("</voffset></size></color><alpha=#80>   Q</color>");
                }
                this.bombs.text = _sb.ToString();
            }
            if (changed && !dashOnly && isActiveAndEnabled)
            {
                if (shieldRowChanged) Pop(gear.transform, ref _gearPop);
                if (bombRowChanged && this.bombs != null) Pop(this.bombs.transform, ref _bombPop);
            }
        }

        private Coroutine _bombPop;

        private void Pop(Transform t, ref Coroutine running)
        {
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Ease.Tween(0.3f, k => t.localScale = Vector3.one * (1.25f - 0.25f * k), Ease.OutCubic));
        }

        private static void Pips(StringBuilder sb, string pip, int have, int cap)
        {
            for (int i = 0; i < have; i++) sb.Append(pip);
            if (cap <= have) return;
            sb.Append("<alpha=#38>");
            for (int i = have; i < cap; i++) sb.Append(pip);
            sb.Append("<alpha=#FF>");
        }

        private IEnumerator PopBanner()
        {
            yield return Ease.Tween(0.35f, k => title.transform.localScale = Vector3.one * k, Ease.OutBack);
            _bannerTween = null;
        }

        private void UpdateShiftMeter(PlayerController p)
        {
            int bars = p.ShiftBars;
            if (bars != _bars) BuildBars(bars);
            float m = p.ShiftMeter;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
            Color fill;
            string x = bars > 1 ? $" x{bars}" : "";
            if (p.CapsLocked)
            {
                string caps = p.Stats.Has(Combo.CapsForever) ? "CAPS FOREVER" : "CAPS LOCK";
                upperTimer.text = p.CapsBars > 1 ? $"{caps} x{p.CapsBars}" : caps;
                if (p.CapsExtraSeconds > 0.05f) upperTimer.text += $"   +{Mathf.CeilToInt(p.CapsExtraSeconds)}s";
                fill = Color.Lerp(Palette.Accent, Palette.Flash, pulse * 0.4f);
            }
            else if (p.IsShifted)
            {
                upperTimer.text = bars > 1 && p.ShiftFloor >= 1f ? $"SHIFT   ·   {Mathf.RoundToInt(p.ShiftFloor)} banked" : "SHIFT";
                fill = Palette.PowerUp;
            }
            else if (p.CapsLockReady)
            {
                upperTimer.text = $"CAPS LOCK{x} READY";
                fill = Color.Lerp(Palette.Accent, Palette.Flash, pulse * 0.6f);
            }
            else
            {
                int full = Mathf.FloorToInt(m + ShiftRules.FullSlack);
                // Milestone 24: the bar's own label is a word (the keycaps say "press it" until you have, wave 1's lesson the rest).
                upperTimer.text = bars > 1 && m > 0.01f ? $"SHIFT   ·   {full}/{bars}" : "SHIFT";
                fill = Color.Lerp(Palette.PowerUp, Palette.Grid, 0.35f);
            }
            upperTimer.color = fill;

            if (bars <= 1)
            {
                shiftFill.localScale = new Vector3(Mathf.Clamp01(m), 1f, 1f);
                shiftFillImage.color = fill;
                return;
            }
            // Several bars: one segment each. Full banked bars glow a little brighter than the one filling or draining.
            shiftFill.localScale = new Vector3(0f, 1f, 1f);
            for (int i = 0; i < _barFills.Count; i++)
            {
                float f = Mathf.Clamp01(m - i);
                Image img = _barFills[i];
                img.rectTransform.localScale = new Vector3(f, 1f, 1f);
                bool full = f >= 0.999f;
                Color c = fill;
                if (!p.CapsLocked && !p.CapsLockReady && full) c = Color.Lerp(Palette.PowerUp, Palette.Flash, 0.15f);
                if (p.IsShifted && !p.CapsLocked && i < Mathf.RoundToInt(p.ShiftFloor)) c = Color.Lerp(Palette.PowerUp, Palette.Grid, 0.2f);
                img.color = c;
            }
        }

        /// <summary>Lay the meter out as <paramref name="bars"/> segments on the same track (Both Shifts).</summary>
        private void BuildBars(int bars)
        {
            _bars = bars;
            foreach (RectTransform t in _barTracks)
                if (t != null) Destroy(t.gameObject);
            _barTracks.Clear();
            _barFills.Clear();
            var track = shiftFill.parent as RectTransform;
            if (track == null || bars <= 1) return;
            const float gap = 10f;
            float width = track.rect.width > 1f ? track.rect.width : track.sizeDelta.x;
            float seg = (width - gap * (bars - 1)) / bars;
            Color dim = new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, 0.9f);
            for (int i = 0; i < bars; i++)
            {
                // A dark notch between segments, then the segment's own fill.
                var go = new GameObject($"Bar{i}", typeof(RectTransform));
                go.transform.SetParent(track, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(seg, 0f);
                rt.anchoredPosition = new Vector2(i * (seg + gap), 0f);
                _barTracks.Add(rt);
                if (i > 0)
                {
                    var notch = new GameObject("Notch", typeof(RectTransform));
                    notch.transform.SetParent(go.transform, false);
                    var nrt = (RectTransform)notch.transform;
                    nrt.anchorMin = new Vector2(0f, 0f);
                    nrt.anchorMax = new Vector2(0f, 1f);
                    nrt.pivot = new Vector2(1f, 0.5f);
                    nrt.sizeDelta = new Vector2(gap, 8f);
                    nrt.anchoredPosition = Vector2.zero;
                    var nimg = notch.AddComponent<Image>();
                    nimg.color = dim;
                    nimg.raycastTarget = false;
                }
                var fillGo = new GameObject("Fill", typeof(RectTransform));
                fillGo.transform.SetParent(go.transform, false);
                var frt = (RectTransform)fillGo.transform;
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = Vector2.one;
                frt.pivot = new Vector2(0f, 0.5f);
                frt.offsetMin = frt.offsetMax = Vector2.zero;
                frt.localScale = new Vector3(0f, 1f, 1f);
                var img = fillGo.AddComponent<Image>();
                img.raycastTarget = false;
                _barFills.Add(img);
            }
        }

        private void OnStateChanged(RunState state)
        {
            _lastEnemies = -1;
            if (state != RunState.Running && state != RunState.Paused && flashVolume != null)
            {
                if (_glowFade != null) StopCoroutine(_glowFade);
                _glowFade = null;
                flashVolume.weight = 0f; // a screen never opens mid-glow
            }
            // The draft screen shows its own $ / HP line, the results screen its own everything: the run HUD steps aside.
            runGroup.alpha = state == RunState.Title || state == RunState.Select || state == RunState.Draft ||
                             state == RunState.Won || state == RunState.Lost ? 0f : 1f;
            // Milestone 13: the vitals stay up over the between-waves screens (their only HP bar, shields and $).
            if (vitalsGroup != null)
                vitalsGroup.alpha = state == RunState.Running || state == RunState.Paused || state == RunState.Draft ? 1f : 0f;
            float scrimAlpha = state switch
            {
                RunState.Running => 0f,
                RunState.Title => 0.45f,
                RunState.Select => 0.8f,
                RunState.Draft => 0.93f, // milestone 13: the arena stays a faint shape behind the three screens
                _ => 0.72f,
            };
            scrim.color = new Color(Palette.Background.r, Palette.Background.g, Palette.Background.b, scrimAlpha);
            // Smaller on select (the cards) and on pause (the build panels sit either side of it).
            title.fontSize = state == RunState.Select ? _titleFontSize * 0.6f : state == RunState.Paused ? _titleFontSize * 0.7f : _titleFontSize;
            title.rectTransform.anchoredPosition = _titlePos + (state == RunState.Select ? new Vector2(0f, SelectTitleLift) : Vector2.zero);
            switch (state)
            {
                case RunState.Title:
                    Show(gameTitle, "", Palette.Accent);
                    hint.text = ControlWords.TitleHint;
                    break;
                case RunState.Select:
                    Show("PICK A LETTER", "", Palette.Accent);
                    hint.text = ""; // milestone 24: no line of key hints
                    break;
                case RunState.Running:
                    Show("", "", Palette.Text);
                    hint.text = "";
                    break;
                case RunState.Paused:
                    Show("PAUSED", "", Palette.Text);
                    break;
                case RunState.Draft:
                    // The draft screen (DraftView) draws its own title, cards and hints.
                    if (_waveBanner != null) StopCoroutine(_waveBanner);
                    _waveBanner = null;
                    Show("", "", Palette.Text);
                    hint.text = "";
                    break;
                case RunState.Won:
                case RunState.Lost:
                    // Milestone 12: the results screen (ResultsView) has the headline, the score and the stats.
                    if (_waveBanner != null) StopCoroutine(_waveBanner);
                    _waveBanner = null;
                    Show("", "", Palette.Text);
                    hint.text = "";
                    break;
            }
        }

        private void Show(string head, string sub, Color color)
        {
            SetBands(0f); // a new banner or screen: the combo bands go (the combo banner raises them again)
            title.text = head;
            title.color = color;
            subtitle.text = sub;
            if (_bannerTween != null) StopCoroutine(_bannerTween);
            if (!string.IsNullOrEmpty(head) && isActiveAndEnabled)
            {
                title.transform.localScale = Vector3.zero;
                _bannerTween = StartCoroutine(PopBanner());
            }
        }

    }
}
