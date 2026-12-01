using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameOff.Game.UI
{
    /// <summary>
    /// Milestone 17: a little loop of a number grabbing a SHIFT key and turning into its symbol, drawn with the real glyph
    /// sprites (START WAVE's number tooltips). Milestone 20: then the symbol does its thing to you, your letter on the right of
    /// the scene: the ! sweeps its blade at you, the @ drags you in, the # builds numbers, the $ shoots cents that take your $,
    /// the %'s ring of o's grinds into you, the ^ dashes through you, the &amp; splits as you shoot it, the * fires down its arms,
    /// the ( beam sweeps across you, the ) charges. From wave 6 (<see cref="Late"/>) the symbol wears its faint red ring and
    /// does its late-wave thing (a longer blade, more cents, a second dash...). Plain class: built under a rect (300 x 120),
    /// driven by <see cref="Tick"/> with real seconds (the screens run with time stopped).
    /// </summary>
    public sealed class ShiftMorph
    {
        public const float LoopSeconds = 4.6f;
        /// <summary>When in the loop the number touches the key and SHIFTs.</summary>
        public const float ShiftAt = 0.95f;
        /// <summary>When the symbol starts doing its thing to you, and for how long.</summary>
        public const float ActAt = 1.35f, ActSeconds = 2.75f;
        public const float Width = 300f, Height = 120f;

        private const float KeyX = -62f, LetterX = 96f;

        private readonly GlyphSet _glyphs;
        private readonly Sprite _ring, _dot;
        private readonly Image _glyph, _key, _flash, _glow, _letter, _lateRing, _bar;
        private readonly TMP_Text _label, _pop;
        private readonly List<Image> _bits = new List<Image>();
        private readonly float _scale;
        private int _digit = 1;
        private Color _letterColor = Palette.Player;

        public RectTransform Root { get; }
        public int Digit => _digit;
        /// <summary>The late level the loop shows (0 plain, 1 empowered, 2 empowered again: per symbol, milestone 26).</summary>
        public int Late { get; private set; }
        /// <summary>Showing the symbol (after the touch) at the last <see cref="Tick"/>.</summary>
        public bool ShowingSymbol { get; private set; }
        /// <summary>The symbol is doing its thing to your letter at the last <see cref="Tick"/> (M20).</summary>
        public bool Acting { get; private set; }
        /// <summary>Your letter took a hit at the last <see cref="Tick"/> (it flashes).</summary>
        public bool LetterHit { get; private set; }
        /// <summary>Your letter is in the scene (M20).</summary>
        public bool LetterShown => _letter.enabled;
        /// <summary>Little pieces (cents, shots, o's, built numbers) on screen at the last <see cref="Tick"/>.</summary>
        public int BitsShown { get; private set; }
        /// <summary>The glyph's current sprite (tests).</summary>
        public Sprite Sprite => _glyph.sprite;

        public ShiftMorph(RectTransform parent, GlyphSet glyphs, Sprite ring, TMP_FontAsset font, float scale = 1f, Sprite dot = null)
        {
            _glyphs = glyphs;
            _ring = ring;
            _dot = dot != null ? dot : ring;
            _scale = scale;
            Root = UiKit.Rect(parent, "ShiftMorph", Vector2.zero, new Vector2(Width, Height) * scale);
            _bar = UiKit.Image(Root, "Beam", Vector2.zero, new Vector2(10f, 6f) * scale, Color.clear, glyphs != null ? glyphs.pixel : null);
            _bar.preserveAspect = false;
            _lateRing = UiKit.Image(Root, "LateRing", Vector2.zero, new Vector2(84f, 84f) * scale, Color.clear, ring);
            _glow = UiKit.Image(Root, "Glow", Vector2.zero, new Vector2(90f, 90f) * scale, Color.clear, FeelService.GlowSprite);
            _key = UiKit.Image(Root, "Key", Vector2.zero, new Vector2(54f, 54f) * scale, Palette.PowerUp, glyphs != null ? glyphs.shiftKey : null);
            _flash = UiKit.Image(Root, "Flash", Vector2.zero, new Vector2(60f, 60f) * scale, Color.clear, ring);
            for (int i = 0; i < 12; i++)
                _bits.Add(UiKit.Image(Root, $"Bit{i}", Vector2.zero, new Vector2(14f, 14f) * scale, Color.clear, _dot));
            _letter = UiKit.Image(Root, "Letter", new Vector2(LetterX, 0f) * scale, new Vector2(58f, 58f) * scale, Palette.Player);
            _glyph = UiKit.Image(Root, "Glyph", Vector2.zero, new Vector2(66f, 66f) * scale, Color.white);
            _label = UiKit.Text(Root, "Shift", font, 18f * scale, Vector2.zero, new Vector2(120f, 26f) * scale, TextAlignmentOptions.Center,
                Palette.PowerUp);
            _label.text = "SHIFT";
            _pop = UiKit.Text(Root, "Pop", font, 20f * scale, Vector2.zero, new Vector2(90f, 26f) * scale, TextAlignmentOptions.Center, Palette.Coin);
            Set(1);
        }

        /// <summary>Show <paramref name="digit"/> (and the symbol it SHIFTs into), at the late level of wave <paramref name="wave"/>.</summary>
        public void Set(int digit, int wave = 1)
        {
            _digit = Mathf.Clamp(digit, 0, 9);
            Late = SymbolRules.LateLevel(SymbolRules.KindForDigit(_digit), Mathf.Max(1, wave));
            Tick(0f);
        }

        /// <summary>The letter you play, drawn on the right of the scene.</summary>
        public void SetLetter(Sprite sprite, Color color)
        {
            _letter.sprite = sprite;
            _letterColor = color;
            Tick(0f);
        }

        /// <summary>Lay the loop out <paramref name="t"/> real seconds in.</summary>
        public void Tick(float t)
        {
            float u = Mathf.Repeat(t, LoopSeconds);
            float s = _scale;
            bool shifted = u >= ShiftAt;
            ShowingSymbol = shifted;
            Color digitColor = Palette.ForDigit(_digit);
            float fade = u < 0.2f ? u / 0.2f : u > LoopSeconds - 0.35f ? Mathf.Clamp01((LoopSeconds - u) / 0.35f) : 1f;

            // The key waits on the left, pulsing, until the number takes it.
            float pulse = 1f + 0.08f * Mathf.Sin(u * 9f);
            _key.enabled = !shifted && _key.sprite != null;
            _key.rectTransform.anchoredPosition = new Vector2(KeyX, 0f) * s;
            _key.rectTransform.localScale = Vector3.one * pulse;
            _key.color = UiKit.WithAlpha(Palette.PowerUp, fade);

            // Reset what the act draws; the act sets what it uses.
            Acting = false;
            LetterHit = false;
            BitsShown = 0;
            foreach (Image b in _bits) b.enabled = false;
            _bar.enabled = false;
            _pop.enabled = false;
            _glyph.rectTransform.localRotation = Quaternion.identity;
            _letter.rectTransform.anchoredPosition = new Vector2(LetterX, 0f) * s;
            _letter.rectTransform.localRotation = Quaternion.identity;

            float scale = 1f;
            Vector2 at;
            if (!shifted)
            {
                // It walks to the key, bobbing.
                float k = Mathf.Clamp01(u / ShiftAt);
                at = new Vector2(Mathf.Lerp(-136f, KeyX - 14f, Ease.InOutCubic(k)), 4f * Mathf.Sin(u * 12f));
                _glyph.sprite = _glyphs != null ? _glyphs.GetDigit(_digit) : null;
                _glyph.color = UiKit.WithAlpha(digitColor, fade);
            }
            else
            {
                // The SHIFT: a pop, then the symbol's own act on your letter.
                float since = u - ShiftAt;
                float pop = since < 0.25f ? Mathf.Lerp(1.6f, 1f, Ease.OutCubic(since / 0.25f)) : 1f;
                scale = pop * (1f + 0.04f * Mathf.Sin(since * 10f));
                at = new Vector2(KeyX - 14f, 0f);
                _glyph.sprite = _glyphs != null ? _glyphs.GetSymbol(_digit) : null;
                Color c = since < 0.08f ? Palette.Flash : Palette.Symbol;
                _glyph.color = UiKit.WithAlpha(c, fade);
                float a = u - ActAt;
                if (a >= 0f && a < ActSeconds)
                {
                    Acting = true;
                    at = Act(SymbolRules.KindForDigit(_digit), a, at, fade, ref scale);
                }
                else if (a >= ActSeconds)
                {
                    at = Rest(SymbolRules.KindForDigit(_digit), at);
                    // The ! stays pointing at you, its blade put away.
                    if (SymbolRules.KindForDigit(_digit) == SymbolKind.Bat) _glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                }
            }
            _glyph.enabled = _glyph.sprite != null;
            _glyph.rectTransform.anchoredPosition = at * s;
            _glyph.rectTransform.localScale = new Vector3(scale * _stretch, scale, 1f);
            _stretch = 1f;

            // The flash: a ring bursting out of the touch.
            float f = u - ShiftAt;
            bool flashing = f >= 0f && f < 0.4f;
            _flash.enabled = flashing && _flash.sprite != null;
            if (flashing)
            {
                float k = f / 0.4f;
                _flash.rectTransform.anchoredPosition = new Vector2(KeyX - 6f, 0f) * s;
                _flash.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.2f, Ease.OutCubic(k));
                _flash.color = UiKit.WithAlpha(Color.Lerp(Palette.Flash, Palette.Symbol, k), 1f - k);
            }
            _glow.enabled = _glow.sprite != null;
            _glow.rectTransform.anchoredPosition = _glyph.rectTransform.anchoredPosition;
            _glow.color = UiKit.WithAlpha(shifted ? Palette.Symbol : digitColor, (shifted ? 0.35f : 0.15f) * fade);

            // Wave 6+: the faint red ring under the symbol (two rings' worth of brightness at wave 9).
            _lateRing.enabled = shifted && Late > 0 && _lateRing.sprite != null;
            if (_lateRing.enabled)
            {
                _lateRing.rectTransform.anchoredPosition = _glyph.rectTransform.anchoredPosition;
                _lateRing.rectTransform.localScale = Vector3.one * (Late >= 2 ? 1.15f : 1f);
                _lateRing.color = UiKit.WithAlpha(Palette.Danger, (Late >= 2 ? 0.55f : 0.35f) * fade);
            }

            // Your letter: on the right, flashing red when it's hit.
            _letter.enabled = _letter.sprite != null;
            _letter.color = UiKit.WithAlpha(LetterHit ? Color.Lerp(_letterColor, Palette.Danger, 0.75f) : _letterColor, fade);
            _letter.rectTransform.localScale = Vector3.one * (LetterHit ? 1.12f : 1f);

            // "SHIFT" pops over the touch and drifts up.
            bool label = f >= 0f && f < 0.8f;
            _label.enabled = label;
            if (label)
            {
                float k = f / 0.8f;
                _label.rectTransform.anchoredPosition = new Vector2(KeyX - 6f, 34f + 14f * k) * s;
                _label.color = UiKit.WithAlpha(Palette.PowerUp, 1f - k * k);
            }
            foreach (Image b in _bits)
                if (b.enabled) BitsShown++;
        }

        private float _stretch = 1f;

        // The !'s swing: where it stands (the blade's tip reaches your letter), when it starts, how wide, and how far up the
        // glyph the blade begins.
        private static readonly Vector2 BatSpot = new Vector2(LetterX - 62f, 0f);
        private const float BatSwingFrom = 0.45f, BatArc = 65f, BatHilt = 20f;
        /// <summary>The !'s blade at the last <see cref="Tick"/>: degrees off the line to your letter (the glyph turns with it).</summary>
        public float BladeAngle { get; private set; }
        /// <summary>The glyph's turn at the last <see cref="Tick"/> (degrees; 0 = upright).</summary>
        public float GlyphTurn => _glyph.rectTransform.localEulerAngles.z;
        /// <summary>The blade (or beam, or streak) bar is drawn at the last <see cref="Tick"/>.</summary>
        public bool BarShown => _bar.enabled;

        /// <summary>Where the symbol sits after its act (until the loop fades and starts over).</summary>
        private static Vector2 Rest(SymbolKind k, Vector2 home) => k switch
        {
            SymbolKind.Bat => BatSpot,
            SymbolKind.Orbit => new Vector2(LetterX - 52f, 0f),
            SymbolKind.Dasher => new Vector2(LetterX + 48f, 0f),
            SymbolKind.Charger => new Vector2(LetterX - 40f, 0f),
            _ => home,
        };

        /// <summary>
        /// The symbol's act, <paramref name="a"/> seconds in (0..<see cref="ActSeconds"/>): moves the symbol (returned), the
        /// letter, the bits, the beam and the pop; sets <see cref="LetterHit"/> while it lands.
        /// </summary>
        private Vector2 Act(SymbolKind kind, float a, Vector2 home, float fade, ref float scale)
        {
            float s = _scale;
            Vector2 letter = new Vector2(LetterX, 0f);
            switch (kind)
            {
                case SymbolKind.Bat:
                {
                    // It rushes in, then swings (longer from wave 6). Milestone 24 (playtest: it "doesn't show the ! itself
                    // swiping"): the ! is the sword. It turns with every sweep, as in the arena (its top points along its
                    // blade), the blade runs out of its top, and the tip leaves a fading trace.
                    float k = Ease.OutCubic(Mathf.Clamp01(a / 0.5f));
                    Vector2 at = Vector2.Lerp(home, BatSpot, k);
                    float swing = (a - BatSwingFrom) * 7f;
                    // It tips over to point at you as it comes, then sweeps either side of you.
                    float angle = a > BatSwingFrom ? BatArc * Mathf.Sin(swing) : 90f * (1f - k);
                    _glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
                    if (a > BatSwingFrom)
                    {
                        float reach = 44f * SymbolRules.BatReachMul(Late);
                        Beam(at + Polar(angle, BatHilt), angle, reach, 6f, Color.Lerp(Palette.Symbol, Palette.Flash, 0.45f), fade);
                        for (int i = 0; i < 6; i++)
                        {
                            float past = swing - 0.1f * (i + 1);
                            if (past < 0f) break;
                            Bit(i, at + Polar(BatArc * Mathf.Sin(past), BatHilt + reach), 9f - i, Palette.Symbol, fade * (0.55f - 0.08f * i), _dot);
                        }
                        LetterHit = Mathf.Abs(angle) < 18f;
                    }
                    BladeAngle = angle;
                    return at;
                }
                case SymbolKind.Vortex:
                {
                    // A whirl round it drags you in (from further away from wave 6).
                    float pull = Ease.InOutCubic(Mathf.Clamp01(a / 2.2f));
                    float reachMul = SymbolRules.VortexReachMul(Late);
                    _letter.rectTransform.anchoredPosition = Vector2.Lerp(letter, home + new Vector2(42f, 0f), pull * 0.85f) * s;
                    _letter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 200f * pull);
                    for (int i = 0; i < 6; i++)
                    {
                        float ph = Mathf.Repeat(a * 0.9f + i / 6f, 1f);
                        float r = Mathf.Lerp(58f * reachMul, 8f, ph);
                        float ang = i * 60f + ph * 300f;
                        Bit(i, home + Polar(ang, r), 8f, Palette.Symbol, (1f - ph) * fade, _dot);
                    }
                    LetterHit = pull > 0.85f;
                    return home;
                }
                case SymbolKind.Summoner:
                {
                    // It hangs back and builds numbers that walk at you (faster from wave 6; SHIFTed from wave 9).
                    float every = 0.75f * (Late >= 1 ? SymbolRules.SummonerLateTime : 1f);
                    int built = Mathf.Min(4, 1 + Mathf.FloorToInt(a / every));
                    for (int i = 0; i < built; i++)
                    {
                        float age = a - i * every;
                        float grow = Mathf.Clamp01(age / 0.3f);
                        float walk = Mathf.Clamp01((age - 0.3f) / 1.6f);
                        Vector2 from = home + new Vector2(30f, 26f - 18f * i);
                        Vector2 to = letter + new Vector2(-36f, 14f - 10f * i);
                        Sprite sp = _glyphs == null ? null : Late >= 2 ? _glyphs.GetSymbol(1) : _glyphs.GetDigit(1 + (i % 3));
                        Bit(i, Vector2.Lerp(from, to, walk), 26f * grow, Late >= 2 ? Palette.Symbol : Palette.ForDigit(1 + (i % 3)), fade, sp);
                        if (walk >= 1f) LetterHit = true;
                    }
                    return home + new Vector2(0f, 2f * Mathf.Sin(a * 6f));
                }
                case SymbolKind.Thief:
                {
                    // Bursts of cents (6 from wave 6) fly at you; each one that lands takes your $.
                    int cents = SymbolRules.ThiefCents(Late);
                    int burst = Mathf.FloorToInt(a / 1.3f);
                    float bt = a - burst * 1.3f;
                    bool landed = false;
                    for (int i = 0; i < cents; i++)
                    {
                        float ft = bt - i * 0.08f;
                        if (ft < 0f || ft > 0.6f) continue;
                        float k = ft / 0.6f;
                        float spread = (i - (cents - 1) / 2f) * 7f;
                        Vector2 p = Vector2.Lerp(home + new Vector2(20f, 0f), letter + new Vector2(-6f, spread * 0.5f), k) + new Vector2(0f, spread * Mathf.Sin(k * Mathf.PI));
                        Bit(i, p, 16f, Palette.Coin, fade, _glyphs != null ? _glyphs.cent : _dot);
                        if (k > 0.9f) landed = true;
                    }
                    if (bt > 0.5f && bt < 1.2f)
                    {
                        float k = (bt - 0.5f) / 0.7f;
                        _pop.enabled = true;
                        _pop.text = $"-${cents}";
                        _pop.color = UiKit.WithAlpha(Palette.Coin, (1f - k) * fade);
                        _pop.rectTransform.anchoredPosition = (letter + new Vector2(0f, 36f + 16f * k)) * s;
                    }
                    LetterHit = landed;
                    return home + new Vector2(-4f * Mathf.Clamp01(1f - bt / 0.15f), 0f);
                }
                case SymbolKind.Orbit:
                {
                    // Its ring of o's spins (faster from wave 6) as it grinds into you.
                    float k = Ease.InOutCubic(Mathf.Clamp01(a / 1.4f));
                    Vector2 at = Vector2.Lerp(home, new Vector2(LetterX - 52f, 0f), k);
                    float spin = a * (Late >= 1 ? 420f : 240f);
                    float r = 34f + (Late >= 1 ? 5f * Mathf.Sin(a * 6f) : 0f);
                    for (int i = 0; i < 10; i++)
                        Bit(i, at + Polar(spin + i * 36f, r), 9f, Palette.Symbol, fade, _glyphs != null ? _glyphs.orbiter : _dot);
                    LetterHit = k > 0.85f && Mathf.Sin(a * 18f) > 0f;
                    return at;
                }
                case SymbolKind.Dasher:
                {
                    // It aims, flashes, then dashes through you leaving a burning streak (twice from wave 6).
                    int dashes = Late >= 2 ? 3 : Late >= 1 ? 2 : 1;
                    float per = ActSeconds / dashes;
                    int n = Mathf.Min(dashes - 1, Mathf.FloorToInt(a / per));
                    float d = a - n * per;
                    bool right = n % 2 == 0;
                    Vector2 from = right ? home : new Vector2(LetterX + 48f, 0f);
                    Vector2 to = right ? new Vector2(LetterX + 48f, 0f) : home;
                    float aim = Mathf.Min(0.55f, per * 0.5f);
                    float angle = right ? -90f : 90f;
                    _glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                    if (d < aim)
                    {
                        // The aim: it flashes white.
                        if (Mathf.Sin(d * 40f) > 0f) _glyph.color = UiKit.WithAlpha(Palette.Flash, fade);
                        return from;
                    }
                    float k = Mathf.Clamp01((d - aim) / 0.22f);
                    Vector2 at = Vector2.Lerp(from, to, Ease.OutCubic(k));
                    Vector2 mid = (from + at) / 2f;
                    float len = Mathf.Abs(at.x - from.x);
                    _bar.enabled = len > 2f;
                    _bar.rectTransform.anchoredPosition = mid * s;
                    _bar.rectTransform.sizeDelta = new Vector2(len, 6f) * s;
                    _bar.rectTransform.localRotation = Quaternion.identity;
                    _bar.color = UiKit.WithAlpha(Palette.Burn, fade * (1f - Mathf.Clamp01((d - aim - 0.3f) / 0.6f)));
                    LetterHit = k > 0.3f && k < 1f || (k >= 1f && d - aim < 0.45f);
                    return at;
                }
                case SymbolKind.Splitter:
                {
                    // You shoot it; it splits in two, and the halves split again (its first split makes three from wave 9).
                    int first = Late >= 2 ? 3 : 2;
                    for (int i = 0; i < 3; i++)
                    {
                        float st = a - i * 0.35f;
                        if (st < 0f || st > 0.35f) continue;
                        Bit(i, Vector2.Lerp(letter + new Vector2(-24f, 0f), home + new Vector2(10f, 0f), st / 0.35f), 7f, _letterColor, fade, _dot);
                    }
                    if (a < 1.05f) return home;
                    float k = Ease.OutCubic(Mathf.Clamp01((a - 1.05f) / 0.35f));
                    float k2 = Ease.OutCubic(Mathf.Clamp01((a - 1.75f) / 0.35f));
                    int halves = first;
                    for (int i = 0; i < halves; i++)
                    {
                        float ang = halves == 2 ? (i == 0 ? 90f : -90f) : 90f - i * 90f;
                        Vector2 p = home + Polar(ang, 26f * k) + new Vector2(30f * k2, 0f);
                        if (k2 <= 0f) Bit(3 + i, p, 34f, Palette.Symbol, fade, _glyphs != null ? _glyphs.GetSymbol(7) : _dot);
                        else
                            for (int j = 0; j < 2; j++)
                                Bit(3 + i * 2 + j, p + Polar(ang + (j == 0 ? 40f : -40f), 14f * k2) + new Vector2(30f * k2, 0f), 24f,
                                    Palette.Symbol, fade, _glyphs != null ? _glyphs.GetSymbol(7) : _dot);
                    }
                    LetterHit = k2 > 0.9f && Mathf.Sin(a * 16f) > 0f;
                    _glyph.color = Color.clear;
                    return home;
                }
                case SymbolKind.Star:
                {
                    // It turns slowly, firing a shot down each of its 6 arms, never more (milestone 26); empowered, they fly faster
                    // and further.
                    float turn = a * 40f;
                    _glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
                    int arms = SymbolRules.StarShots;
                    float period = Late >= 2 ? 0.55f : 0.8f;
                    float vt = Mathf.Repeat(a, period) / period;
                    float reach = Late >= 1 ? 140f * SymbolRules.StarLateShot : 140f;
                    for (int i = 0; i < arms && i < _bits.Count; i++)
                    {
                        float ang = turn + i * (360f / arms) + 90f;
                        Bit(i, home + Polar(ang, 22f + reach * vt), 8f, Palette.EnemyShot, fade * (1f - vt * 0.5f), _dot);
                    }
                    // A shot along the arm that faces you lands.
                    LetterHit = vt > 0.75f && vt < 0.95f;
                    return home;
                }
                case SymbolKind.Fence:
                {
                    // It and a second ( spread out either side of you; the beam between them sweeps across you.
                    float k = Ease.InOutCubic(Mathf.Clamp01(a / 1.1f));
                    Vector2 me = Vector2.Lerp(home, new Vector2(LetterX - 30f, 44f), k);
                    Vector2 other = Vector2.Lerp(new Vector2(LetterX + 60f, 44f), new Vector2(LetterX + 30f, 44f), k);
                    float sweep = Mathf.Clamp01((a - 1.1f) / 1.3f);
                    float y = Mathf.Lerp(44f, -44f, sweep);
                    me.y = y;
                    other.y = y;
                    Bit(0, other, 50f, Palette.Symbol, fade, _glyphs != null ? _glyphs.GetSymbol(9) : _dot);
                    Vector2 mid = (me + other) / 2f;
                    _bar.enabled = true;
                    _bar.rectTransform.anchoredPosition = mid * s;
                    _bar.rectTransform.sizeDelta = new Vector2(Vector2.Distance(me, other), Late >= 1 ? 7f : 4f) * s;
                    _bar.rectTransform.localRotation = Quaternion.identity;
                    _bar.color = UiKit.WithAlpha(Palette.Beam, fade * (0.6f + 0.4f * Mathf.Sin(a * 30f)));
                    LetterHit = Mathf.Abs(y) < 14f;
                    return me;
                }
                case SymbolKind.Charger:
                {
                    // It swells, then charges you, stretching the straighter it comes (further from wave 6, twice from wave 9).
                    int charges = Late >= 2 ? 2 : 1;
                    float per = ActSeconds / charges;
                    float d = a - Mathf.Min(charges - 1, Mathf.FloorToInt(a / per)) * per;
                    float swell = Mathf.Clamp01(d / 0.6f);
                    if (d < 0.6f)
                    {
                        scale *= 1f + 0.35f * swell;
                        return home;
                    }
                    float k = Mathf.Clamp01((d - 0.6f) / (Late >= 1 ? 0.22f : 0.3f));
                    _stretch = 1f + 0.9f * Mathf.Sin(k * Mathf.PI);
                    Vector2 at = Vector2.Lerp(home, new Vector2(LetterX - 40f, 0f), Ease.InOutCubic(k));
                    if (k >= 1f)
                    {
                        // A knock back on you as it lands, then it backs off.
                        float back = Mathf.Clamp01((d - 0.6f - 0.3f) / 0.8f);
                        at = Vector2.Lerp(new Vector2(LetterX - 40f, 0f), home, Ease.InOutCubic(back));
                        LetterHit = back < 0.25f;
                        _letter.rectTransform.anchoredPosition = (letter + new Vector2(14f * (1f - back), 0f)) * s;
                    }
                    return at;
                }
            }
            return home;
        }

        private void Bit(int i, Vector2 at, float size, Color color, float alpha, Sprite sprite)
        {
            if (i < 0 || i >= _bits.Count || sprite == null || size <= 0.5f) return;
            Image b = _bits[i];
            b.enabled = true;
            b.sprite = sprite;
            b.rectTransform.anchoredPosition = at * _scale;
            b.rectTransform.sizeDelta = new Vector2(size, size) * _scale;
            b.color = UiKit.WithAlpha(color, alpha);
        }

        /// <summary>A bar from <paramref name="from"/> out along <paramref name="degrees"/> (0 = right), as long as <paramref name="length"/>.</summary>
        private void Beam(Vector2 from, float degrees, float length, float width, Color color, float alpha)
        {
            Vector2 dir = Polar(degrees, 1f);
            _bar.enabled = true;
            _bar.rectTransform.anchoredPosition = (from + dir * (length / 2f)) * _scale;
            _bar.rectTransform.sizeDelta = new Vector2(length, width) * _scale;
            _bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            _bar.color = UiKit.WithAlpha(color, alpha);
        }

        private static Vector2 Polar(float degrees, float r) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * r;
    }
}
