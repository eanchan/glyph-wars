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
    /// Milestone 17: wave 1's START WAVE screen teaches the basics in three little looping scenes down the left (under the HP
    /// bar), drawn live with the game's own glyph sprites (no video, no pictures): you delete numbers (the A shoots, the O
    /// rams); numbers grab SHIFT keys and turn into nastier symbols; you grab keys too, fill the bar and CAPS LOCK. Each has a
    /// two-line caption (milestone 22: the T runs and drops turrets that shoot by themselves). Plain class: built under the
    /// screen's root, driven by <see cref="Tick"/> with real seconds.
    /// </summary>
    public sealed class StartTutorial
    {
        public const float SceneWidth = 380f, SceneHeight = 132f, Step = 218f;
        public const float Left = 40f, Top = 250f;

        /// <summary>What the scenes are drawn with.</summary>
        public struct Look
        {
            public GlyphSet Glyphs;
            public Sprite Dot, Ring, Pixel;
            public TMP_FontAsset Font;
            public Sprite Lower, Upper;
            public Color LowerColor, CapsColor;
            /// <summary>The O: it rams instead of shooting, and its CAPS LOCK is a shockwave.</summary>
            public bool Roller;
            /// <summary>Milestone 22: the T. It runs and drops turrets that fire at the cursor (<see cref="TurretSprite"/>).</summary>
            public bool Turret;
            public Sprite TurretSprite;
        }

        private readonly Look _look;
        private readonly List<Scene> _scenes = new List<Scene>();

        public RectTransform Root { get; }
        public int SceneCount => _scenes.Count;
        public string Caption(int i) => _scenes[i].Title.text + "\n" + _scenes[i].Line.text;
        /// <summary>Where scene <paramref name="i"/>'s actors are now (tests: they move).</summary>
        public Vector2 ActorPosition(int i) => _scenes[i].Actor.rectTransform.anchoredPosition;
        public RectTransform SceneRect(int i) => _scenes[i].Panel;

        private abstract class Scene
        {
            public RectTransform Panel, Stage;
            public TMP_Text Title, Line;
            public Image Actor;
            public abstract void Tick(float t);
        }

        public StartTutorial(RectTransform parent, Look look)
        {
            _look = look;
            Root = UiKit.Rect(parent, "Tutorial", Vector2.zero, new Vector2(SceneWidth, Step * 3f));
            Root.anchorMin = Root.anchorMax = new Vector2(0f, 1f);
            Root.pivot = new Vector2(0f, 1f);
            Root.anchoredPosition = new Vector2(Left, -Top);
            _scenes.Add(look.Roller ? new RamScene(this) : look.Turret ? new TurretScene(this) : (Scene)new ShootScene(this));
            _scenes.Add(new GrabScene(this));
            _scenes.Add(new CapsScene(this));
            for (int i = 0; i < _scenes.Count; i++) _scenes[i].Panel.anchoredPosition = new Vector2(SceneWidth / 2f, -i * Step - SceneHeight / 2f);
        }

        public void SetActive(bool on) => Root.gameObject.SetActive(on);

        public void Tick(float t)
        {
            foreach (Scene s in _scenes) s.Tick(t);
        }

        // ---------- Building ----------

        private void Frame(Scene s, string name, string title, string line)
        {
            s.Panel = UiKit.Rect(Root, name, Vector2.zero, new Vector2(SceneWidth, SceneHeight));
            s.Panel.anchorMin = s.Panel.anchorMax = new Vector2(0f, 1f);
            UiKit.Image(s.Panel, "Edge", Vector2.zero, new Vector2(SceneWidth, SceneHeight), UiKit.WithAlpha(Palette.Grid, 0.9f));
            UiKit.Image(s.Panel, "Back", Vector2.zero, new Vector2(SceneWidth - 4f, SceneHeight - 4f), UiKit.WithAlpha(Palette.Background, 0.96f));
            s.Stage = UiKit.Rect(s.Panel, "Stage", Vector2.zero, new Vector2(SceneWidth - 4f, SceneHeight - 4f));
            s.Stage.gameObject.AddComponent<RectMask2D>();
            s.Title = UiKit.Text(s.Panel, "Title", _look.Font, 22f, new Vector2(0f, -SceneHeight / 2f - 18f), new Vector2(SceneWidth, 28f),
                TextAlignmentOptions.Left, Palette.Accent);
            s.Title.text = title;
            UiKit.AutoSize(s.Title, 14f, 22f);
            s.Line = UiKit.Text(s.Panel, "Line", _look.Font, 18f, new Vector2(0f, -SceneHeight / 2f - 44f), new Vector2(SceneWidth, 24f),
                TextAlignmentOptions.Left, UiKit.WithAlpha(Palette.Text, 0.75f));
            s.Line.text = line;
            UiKit.AutoSize(s.Line, 12f, 18f);
        }

        private Image Glyph(Scene s, string name, Sprite sprite, Color c, float size) =>
            UiKit.Image(s.Stage, name, Vector2.zero, new Vector2(size, size), c, sprite);

        private Image Dot(Scene s, string name, Color c, float size) =>
            UiKit.Image(s.Stage, name, Vector2.zero, new Vector2(size, size), c, _look.Dot != null ? _look.Dot : _look.Pixel);

        private Image Bar(Scene s, string name, Color c, Vector2 pos, Vector2 size)
        {
            Image img = UiKit.Image(s.Stage, name, pos, size, c, _look.Pixel);
            img.preserveAspect = false;
            img.rectTransform.pivot = new Vector2(0f, 0.5f);
            return img;
        }

        private static void Place(Graphic g, float x, float y, float alpha, Color c, float scale = 1f)
        {
            g.rectTransform.anchoredPosition = new Vector2(x, y);
            g.rectTransform.localScale = Vector3.one * scale;
            g.color = UiKit.WithAlpha(c, alpha);
            g.enabled = alpha > 0.001f;
        }

        /// <summary>0 → 1 over the first <paramref name="inS"/>, 1 → 0 over the last <paramref name="outS"/> of a loop.</summary>
        private static float Fade(float u, float loop, float inS = 0.2f, float outS = 0.35f) =>
            Mathf.Clamp01(Mathf.Min(u / inS, (loop - u) / outS));

        /// <summary>A burst of dots flying out of <paramref name="at"/>, <paramref name="k"/> (0-1) into it.</summary>
        private static void Burst(List<Image> dots, Vector2 at, float k, Color c, float reach = 34f)
        {
            for (int i = 0; i < dots.Count; i++)
            {
                float a = (i * 360f / dots.Count + 17f) * Mathf.Deg2Rad;
                Vector2 p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * reach * Ease.OutCubic(k);
                Place(dots[i], p.x, p.y, k > 0f && k < 1f ? 1f - k : 0f, c, 1f - 0.5f * k);
            }
        }

        // ---------- 1. Shoot numbers to delete them (the A) ----------

        private sealed class ShootScene : Scene
        {
            private const float Loop = 2.6f;
            private readonly StartTutorial _t;
            private readonly Image _target, _hp, _hpBack;
            private readonly Image[] _shots = new Image[4];
            private readonly List<Image> _bits = new List<Image>();
            private readonly TMP_Text _pay;

            public ShootScene(StartTutorial t)
            {
                _t = t;
                t.Frame(this, "Shoot", "SHOOT NUMBERS TO DELETE THEM", ControlWords.Touch ? "aim with the right stick: it fires as you aim" : "aim with the mouse, click to fire");
                for (int i = 0; i < _shots.Length; i++) _shots[i] = t.Dot(this, $"Shot{i}", Palette.PlayerUpper, 12f);
                _target = t.Glyph(this, "Two", t._look.Glyphs != null ? t._look.Glyphs.GetDigit(2) : null, Palette.ForDigit(2), 62f);
                _hpBack = t.Bar(this, "HpBack", UiKit.WithAlpha(Palette.Grid, 0.8f), new Vector2(86f, -40f), new Vector2(50f, 5f));
                _hp = t.Bar(this, "Hp", Palette.Text, new Vector2(86f, -40f), new Vector2(50f, 5f));
                for (int i = 0; i < 7; i++) _bits.Add(t.Dot(this, $"Bit{i}", Palette.ForDigit(2), 9f));
                Actor = t.Glyph(this, "You", t._look.Lower, t._look.LowerColor, 56f);
                Actor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f); // the letter's top is its muzzle: facing right
                _pay = UiKit.Text(Stage, "Pay", t._look.Font, 22f, Vector2.zero, new Vector2(80f, 28f), TextAlignmentOptions.Center, Palette.Coin);
                _pay.text = $"+${Economy.DigitValue(2)}";
            }

            public override void Tick(float time)
            {
                float u = Mathf.Repeat(time, Loop);
                float fade = Fade(u, Loop);
                Place(Actor, -130f, 2f * Mathf.Sin(u * 5f), fade, _t._look.LowerColor);
                int hits = 0;
                for (int i = 0; i < _shots.Length; i++)
                {
                    float fired = 0.25f + 0.24f * i, k = (u - fired) / 0.2f;
                    bool flying = k >= 0f && k < 1f;
                    Place(_shots[i], Mathf.Lerp(-98f, 92f, k), 0f, flying ? 1f : 0f, Palette.PlayerUpper);
                    if (k >= 1f) hits++;
                }
                float dieAt = 0.25f + 0.24f * 3f + 0.2f;
                bool alive = u < dieAt;
                bool back = u > 2.05f;
                float flash = hits > 0 && alive && Mathf.Repeat(u - 0.45f, 0.24f) < 0.06f ? 1f : 0f;
                float x = 110f + (flash > 0f ? 3f : 0f);
                if (alive) Place(_target, x, 0f, fade, Color.Lerp(Palette.ForDigit(2), Palette.Flash, flash));
                else if (back) Place(_target, 110f, 0f, Mathf.Clamp01((u - 2.05f) / 0.3f) * fade, Palette.ForDigit(2), Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((u - 2.05f) / 0.3f)));
                else Place(_target, 110f, 0f, Mathf.Clamp01(1f - (u - dieAt) / 0.15f), Palette.Flash, 1f + (u - dieAt) * 3f);
                float hpFrac = 1f - hits / 4f;
                Place(_hpBack, 86f, -40f, alive && hits > 0 ? 0.8f : 0f, Palette.Grid);
                Place(_hp, 86f, -40f, alive && hits > 0 ? 1f : 0f, Color.Lerp(Palette.Danger, Palette.Text, hpFrac));
                _hp.rectTransform.localScale = new Vector3(hpFrac, 1f, 1f);
                Burst(_bits, new Vector2(110f, 0f), Mathf.Clamp01((u - dieAt) / 0.45f), Palette.ForDigit(2));
                float pk = (u - dieAt) / 0.9f;
                _pay.enabled = pk >= 0f && pk < 1f;
                _pay.rectTransform.anchoredPosition = new Vector2(110f, 18f + 26f * Mathf.Clamp01(pk));
                _pay.color = UiKit.WithAlpha(Palette.Coin, 1f - Mathf.Clamp01(pk) * Mathf.Clamp01(pk));
            }
        }

        // ---------- 1 (the O). Ram numbers to delete them ----------

        private sealed class RamScene : Scene
        {
            private const float Loop = 2.8f;
            private readonly StartTutorial _t;
            private readonly Image _target, _halo;
            private readonly List<Image> _bits = new List<Image>();
            private readonly TMP_Text _pay;

            public RamScene(StartTutorial t)
            {
                _t = t;
                t.Frame(this, "Ram", "RAM NUMBERS TO DELETE THEM", ControlWords.Touch ? "hold the right stick to charge, let go to launch" : "hold click to charge, let go to launch");
                _target = t.Glyph(this, "Two", t._look.Glyphs != null ? t._look.Glyphs.GetDigit(2) : null, Palette.ForDigit(2), 62f);
                for (int i = 0; i < 7; i++) _bits.Add(t.Dot(this, $"Bit{i}", Palette.ForDigit(2), 9f));
                _halo = UiKit.Image(Stage, "Charge", Vector2.zero, new Vector2(70f, 70f), Color.clear, t._look.Ring);
                Actor = t.Glyph(this, "You", t._look.Lower, t._look.LowerColor, 56f);
                _pay = UiKit.Text(Stage, "Pay", t._look.Font, 22f, Vector2.zero, new Vector2(80f, 28f), TextAlignmentOptions.Center, Palette.Coin);
                _pay.text = $"+${Economy.DigitValue(2)}";
            }

            /// <summary>Where the o is: charging at -130, then launched at the 2 and bouncing back (two rams).</summary>
            private static float RamX(float u, out float charge)
            {
                charge = 0f;
                if (u < 0.2f) return -130f;
                if (u < 0.6f) { charge = (u - 0.2f) / 0.4f; return -130f; }
                if (u < 0.78f) return Mathf.Lerp(-130f, 66f, (u - 0.6f) / 0.18f);
                if (u < 1.05f) return Mathf.Lerp(66f, -40f, Ease.OutCubic((u - 0.78f) / 0.27f));
                if (u < 1.3f) { charge = (u - 1.05f) / 0.25f; return -40f; }
                if (u < 1.42f) return Mathf.Lerp(-40f, 66f, (u - 1.3f) / 0.12f);
                return Mathf.Lerp(66f, -110f, Ease.OutCubic(Mathf.Clamp01((u - 1.42f) / 0.6f)));
            }

            public override void Tick(float time)
            {
                float u = Mathf.Repeat(time, Loop);
                float fade = Fade(u, Loop);
                float x = RamX(u, out float charge);
                Place(Actor, x, 0f, fade, _t._look.LowerColor, charge > 0f ? 0.85f + 0.05f * Mathf.Sin(u * 50f) : 1f);
                Place(_halo, x, 0f, charge > 0f ? 0.3f + 0.5f * charge : 0f, _t._look.LowerColor, 1.3f - 0.4f * charge);
                const float dieAt = 1.42f;
                bool hit1 = u >= 0.78f && u < 0.86f;
                if (u < dieAt) Place(_target, hit1 ? 116f : 110f, 0f, fade, hit1 ? Palette.Flash : Palette.ForDigit(2));
                else if (u > 2.2f) Place(_target, 110f, 0f, Mathf.Clamp01((u - 2.2f) / 0.3f) * fade, Palette.ForDigit(2));
                else Place(_target, 110f, 0f, Mathf.Clamp01(1f - (u - dieAt) / 0.15f), Palette.Flash, 1f + (u - dieAt) * 3f);
                Burst(_bits, new Vector2(110f, 0f), Mathf.Clamp01((u - dieAt) / 0.45f), Palette.ForDigit(2));
                float pk = (u - dieAt) / 0.9f;
                _pay.enabled = pk >= 0f && pk < 1f;
                _pay.rectTransform.anchoredPosition = new Vector2(110f, 18f + 26f * Mathf.Clamp01(pk));
                _pay.color = UiKit.WithAlpha(Palette.Coin, 1f - Mathf.Clamp01(pk) * Mathf.Clamp01(pk));
            }
        }

        // ---------- 1 (the T). Run to drop turrets; click and they fire at the cursor ----------

        private sealed class TurretScene : Scene
        {
            private const float Loop = 3.4f, RunFor = 1.4f, RunFrom = -150f, RunTo = 12f, DieAt = 2.55f;
            private static readonly float[] DropX = { -112f, -62f, -12f };
            private const float TurretY = -26f;
            private readonly StartTutorial _t;
            private readonly Image[] _turrets = new Image[3];
            private readonly Image[] _shots = new Image[9];
            private readonly Image _target;
            private readonly List<Image> _bits = new List<Image>();
            private readonly TMP_Text _pay;

            public TurretScene(StartTutorial t)
            {
                _t = t;
                t.Frame(this, "Turrets", "RUN TO DROP TURRETS", "click: they fire at the cursor");
                Sprite turret = t._look.TurretSprite != null ? t._look.TurretSprite : t._look.Lower;
                for (int i = 0; i < _turrets.Length; i++) _turrets[i] = t.Glyph(this, $"Turret{i}", turret, t._look.LowerColor, 40f);
                for (int i = 0; i < _shots.Length; i++) _shots[i] = t.Dot(this, $"Shot{i}", Palette.Bolt, 9f);
                _target = t.Glyph(this, "Two", t._look.Glyphs != null ? t._look.Glyphs.GetDigit(2) : null, Palette.ForDigit(2), 58f);
                for (int i = 0; i < 7; i++) _bits.Add(t.Dot(this, $"Bit{i}", Palette.ForDigit(2), 9f));
                Actor = t.Glyph(this, "You", t._look.Lower, t._look.LowerColor, 52f);
                _pay = UiKit.Text(Stage, "Pay", t._look.Font, 22f, Vector2.zero, new Vector2(80f, 28f), TextAlignmentOptions.Center, Palette.Coin);
                _pay.text = $"+${Economy.DigitValue(2)}";
            }

            private static float DropAt(int i) => (DropX[i] - RunFrom) / (RunTo - RunFrom) * RunFor;

            /// <summary>The 2 walks in from the right toward the turrets (they draw it), until they delete it.</summary>
            private static Vector2 TargetAt(float u) => new Vector2(Mathf.Lerp(160f, 104f, Mathf.Clamp01((u - 0.3f) / 2.1f)), 10f);

            public override void Tick(float time)
            {
                float u = Mathf.Repeat(time, Loop);
                float fade = Fade(u, Loop);
                float k = Mathf.Clamp01(u / RunFor);
                float x = Mathf.Lerp(RunFrom, RunTo, k);
                Place(Actor, x, 18f + 3f * Mathf.Sin(u * 14f) * (k < 1f ? 1f : 0f), fade, _t._look.LowerColor);
                Actor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f); // running right
                Vector2 tp = TargetAt(u);
                bool alive = u < DieAt;
                for (int i = 0; i < _turrets.Length; i++)
                {
                    float since = u - DropAt(i);
                    bool down = since >= 0f;
                    float pop = down && since < 0.2f ? Ease.OutBack(since / 0.2f) : 1f;
                    Place(_turrets[i], DropX[i], TurretY, down ? fade : 0f, _t._look.LowerColor, down ? pop : 0f); // upright: a plain t
                }
                // Each turret fires every 0.32 s once it's down; a shot takes 0.22 s to land.
                int hits = 0;
                for (int j = 0; j < _shots.Length; j++)
                {
                    int i = j % 3;
                    float fired = DropAt(i) + 0.22f + 0.32f * (j / 3), sk = (u - fired) / 0.22f;
                    Vector2 from = new Vector2(DropX[i], TurretY);
                    Vector2 at = Vector2.Lerp(from, tp, Mathf.Clamp01(sk));
                    bool flying = sk >= 0f && sk < 1f && fired + 0.22f <= DieAt + 0.05f;
                    Place(_shots[j], at.x, at.y, flying ? fade : 0f, Palette.Bolt);
                    if (sk >= 1f && fired + 0.22f <= DieAt) hits++;
                }
                float flash = alive && hits > 0 && Mathf.Repeat(u, 0.32f) < 0.05f ? 1f : 0f;
                if (alive) Place(_target, tp.x, tp.y, fade, Color.Lerp(Palette.ForDigit(2), Palette.Flash, flash));
                else Place(_target, tp.x, tp.y, Mathf.Clamp01(1f - (u - DieAt) / 0.15f), Palette.Flash, 1f + (u - DieAt) * 3f);
                Burst(_bits, tp, Mathf.Clamp01((u - DieAt) / 0.45f), Palette.ForDigit(2));
                float pk = (u - DieAt) / 0.8f;
                _pay.enabled = pk >= 0f && pk < 1f;
                _pay.rectTransform.anchoredPosition = new Vector2(tp.x, tp.y + 18f + 26f * Mathf.Clamp01(pk));
                _pay.color = UiKit.WithAlpha(Palette.Coin, 1f - Mathf.Clamp01(pk) * Mathf.Clamp01(pk));
            }
        }

        // ---------- 2. Numbers grab SHIFT keys and turn into symbols ----------

        private sealed class GrabScene : Scene
        {
            private const float Loop = 3f;
            private readonly StartTutorial _t;
            private readonly Image _key, _flash, _blade, _you;
            private readonly TMP_Text _label;

            public GrabScene(StartTutorial t)
            {
                _t = t;
                t.Frame(this, "Grab", "NUMBERS GRAB SHIFT KEYS", "and turn into nastier symbols: delete them first");
                _key = t.Glyph(this, "Key", t._look.Glyphs != null ? t._look.Glyphs.shiftKey : null, Palette.PowerUp, 50f);
                _flash = t.Glyph(this, "Flash", t._look.Ring, Color.clear, 60f);
                _blade = UiKit.Image(Stage, "Blade", Vector2.zero, new Vector2(4f, 62f), Color.clear, t._look.Pixel);
                _blade.preserveAspect = false;
                _blade.rectTransform.pivot = new Vector2(0.5f, 0f);
                _you = t.Glyph(this, "You", t._look.Lower, t._look.LowerColor, 46f);
                _you.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f); // facing left, at the number
                Actor = t.Glyph(this, "One", t._look.Glyphs != null ? t._look.Glyphs.GetDigit(1) : null, Palette.ForDigit(1), 60f);
                _label = UiKit.Text(Stage, "Shift", t._look.Font, 18f, Vector2.zero, new Vector2(90f, 24f), TextAlignmentOptions.Center, Palette.PowerUp);
                _label.text = "SHIFT";
            }

            public override void Tick(float time)
            {
                float u = Mathf.Repeat(time, Loop);
                float fade = Fade(u, Loop);
                const float shiftAt = 1.05f, keyX = -10f;
                bool shifted = u >= shiftAt;
                float youX = 140f - (shifted ? 22f * Mathf.Clamp01((u - shiftAt - 0.4f) / 0.8f) : 0f);
                Place(_you, youX, -8f, fade * 0.85f, _t._look.LowerColor);
                Place(_key, keyX, 0f, shifted ? 0f : fade, Palette.PowerUp, 1f + 0.08f * Mathf.Sin(u * 9f));
                GlyphSet g = _t._look.Glyphs;
                if (!shifted)
                {
                    float k = u / shiftAt;
                    _blade.enabled = false;
                    Actor.rectTransform.localRotation = Quaternion.identity;
                    Actor.sprite = g != null ? g.GetDigit(1) : null;
                    Place(Actor, Mathf.Lerp(-140f, keyX - 12f, Ease.InOutCubic(k)), 5f * Mathf.Sin(u * 11f), fade, Palette.ForDigit(1));
                }
                else
                {
                    float since = u - shiftAt;
                    Actor.sprite = g != null ? g.GetSymbol(1) : null;
                    float x = Mathf.Lerp(keyX - 12f, 60f, Ease.InOutCubic(Mathf.Clamp01((since - 0.35f) / 1.1f)));
                    float pop = since < 0.25f ? Mathf.Lerp(1.6f, 1f, Ease.OutCubic(since / 0.25f)) : 1f;
                    Place(Actor, x, 0f, fade, since < 0.08f ? Palette.Flash : Palette.Symbol, pop);
                    // The ! comes at you sweeping its blade. Milestone 24: the ! is the sword (as in the arena and in the
                    // tooltips' scene): it tips over to point at you and turns with every sweep, the blade out of its top.
                    bool blade = since > 0.3f;
                    float tip = Mathf.Clamp01((since - 0.3f) / 0.2f);
                    float swing = blade ? 32f * Mathf.Sin((since - 0.3f) * 9f) : 0f;
                    Actor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (-90f + swing) * tip);
                    float rad = swing * Mathf.Deg2Rad;
                    Place(_blade, x + 26f * Mathf.Cos(rad), 26f * Mathf.Sin(rad), blade ? 0.85f * fade * tip : 0f, Palette.Flash);
                    _blade.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f + swing);
                }
                float f = u - shiftAt;
                bool flashing = f >= 0f && f < 0.4f;
                Place(_flash, keyX - 6f, 0f, flashing ? 1f - f / 0.4f : 0f, Color.Lerp(Palette.Flash, Palette.Symbol, f / 0.4f),
                    Mathf.Lerp(0.6f, 2.2f, Ease.OutCubic(Mathf.Clamp01(f / 0.4f))));
                bool label = f >= 0f && f < 0.8f;
                _label.enabled = label;
                if (label)
                {
                    _label.rectTransform.anchoredPosition = new Vector2(keyX - 6f, 36f + 12f * f);
                    _label.color = UiKit.WithAlpha(Palette.PowerUp, 1f - (f / 0.8f) * (f / 0.8f));
                }
            }
        }

        // ---------- 3. You grab keys too: fill the bar, SHIFT, CAPS LOCK ----------

        private sealed class CapsScene : Scene
        {
            private const float Loop = 4f, CapsAt = 1.6f;
            private static readonly int[] Victims = { 3, 5, 4 };
            private static readonly Vector2[] VictimAt = { new Vector2(112f, 30f), new Vector2(152f, 4f), new Vector2(116f, -24f) };
            private readonly StartTutorial _t;
            private readonly Image[] _keys = new Image[3];
            private readonly Image[] _victims = new Image[3];
            private readonly Image[] _bolts = new Image[3];
            private readonly List<Image>[] _bits = new List<Image>[3];
            private readonly Image _meterBack, _meter, _wave;
            private readonly TMP_Text _caps;

            public CapsScene(StartTutorial t)
            {
                _t = t;
                t.Frame(this, "Caps", "GRAB SHIFT KEYS YOURSELF", ControlWords.Touch ? "fill the bar, tap SHIFT: a full bar is CAPS LOCK" : "fill the bar, press SHIFT: a full bar is CAPS LOCK");
                for (int i = 0; i < 3; i++)
                {
                    _keys[i] = t.Glyph(this, $"Key{i}", t._look.Glyphs != null ? t._look.Glyphs.shiftKey : null, Palette.PowerUp, 38f);
                    _victims[i] = t.Glyph(this, $"Num{i}", t._look.Glyphs != null ? t._look.Glyphs.GetDigit(Victims[i]) : null, Palette.ForDigit(Victims[i]), 34f);
                    _bolts[i] = t.Dot(this, $"Bolt{i}", Palette.BoltBig, 14f);
                    _bits[i] = new List<Image>();
                    for (int k = 0; k < 6; k++) _bits[i].Add(t.Dot(this, $"Bit{i}_{k}", Palette.ForDigit(Victims[i]), 8f));
                }
                _wave = t.Glyph(this, "Wave", t._look.Ring, Color.clear, 60f);
                _meterBack = t.Bar(this, "MeterBack", UiKit.WithAlpha(Palette.Grid, 0.9f), new Vector2(-170f, -56f), new Vector2(220f, 7f));
                _meter = t.Bar(this, "Meter", Palette.PowerUp, new Vector2(-170f, -56f), new Vector2(220f, 7f));
                Actor = t.Glyph(this, "You", t._look.Lower, t._look.LowerColor, 52f);
                _caps = UiKit.Text(Stage, "Caps", t._look.Font, 22f, new Vector2(-20f, 44f), new Vector2(200f, 28f), TextAlignmentOptions.Center, Palette.Accent);
                _caps.text = "CAPS LOCK";
            }

            public override void Tick(float time)
            {
                float u = Mathf.Repeat(time, Loop);
                float fade = Fade(u, Loop);
                bool caps = u >= CapsAt;
                float x = Mathf.Lerp(-150f, 30f, Ease.InOutCubic(Mathf.Clamp01(u / 1.45f)));
                int got = 0;
                for (int i = 0; i < 3; i++)
                {
                    float kx = -90f + 50f * i;
                    bool taken = x >= kx - 6f;
                    if (taken) got++;
                    float since = taken ? (x - kx + 6f) / 14f : 0f;
                    Place(_keys[i], kx, 0f, taken ? Mathf.Clamp01(1f - since) * fade : fade, Palette.PowerUp,
                        taken ? 1f + since : 1f + 0.08f * Mathf.Sin(u * 9f + i));
                }
                // The bar: a third a key here (eight keys fill it in the game), then CAPS LOCK spends it all.
                float fill = caps ? Mathf.Clamp01(1f - (u - CapsAt) / 1.4f) : got / 3f;
                Place(_meterBack, -170f, -56f, fade * 0.9f, Palette.Grid);
                bool full = got == 3 && !caps;
                Color meterColor = caps || full ? (Mathf.Repeat(u * 6f, 1f) < 0.5f ? _t._look.CapsColor : Palette.Flash) : Palette.PowerUp;
                Place(_meter, -170f, -56f, fade, meterColor);
                _meter.rectTransform.localScale = new Vector3(Mathf.Max(0.001f, fill), 1f, 1f);

                // You: a, then the golden capital.
                float since0 = u - CapsAt;
                Actor.sprite = caps ? _t._look.Upper : _t._look.Lower;
                float pop = caps && since0 < 0.25f ? Mathf.Lerp(1.7f, 1f, Ease.OutCubic(since0 / 0.25f)) : 1f;
                Place(Actor, x, 2f * Mathf.Sin(u * 6f), fade, caps ? _t._look.CapsColor : _t._look.LowerColor, pop);
                Actor.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _t._look.Roller ? 0f : -90f);
                _caps.enabled = caps && since0 < 1.6f;
                _caps.color = UiKit.WithAlpha(Palette.Accent, Mathf.Clamp01(1.6f - since0) * fade);
                _caps.rectTransform.localScale = Vector3.one * (since0 < 0.2f ? Mathf.Lerp(1.5f, 1f, since0 / 0.2f) : 1f);

                // The A's golden storm (or the O's shockwave) deletes the numbers on the right.
                float wk = Mathf.Clamp01(since0 / 0.6f);
                Place(_wave, x, 0f, caps && since0 < 0.6f ? 1f - wk : 0f, _t._look.CapsColor, Mathf.Lerp(0.5f, _t._look.Roller ? 5f : 2.4f, Ease.OutCubic(wk)));
                for (int i = 0; i < 3; i++)
                {
                    float fire = CapsAt + 0.12f + 0.14f * i, k = (u - fire) / 0.18f;
                    float hitAt = _t._look.Roller ? CapsAt + 0.35f + 0.05f * i : fire + 0.18f;
                    bool bolt = !_t._look.Roller && k >= 0f && k < 1f;
                    Vector2 to = VictimAt[i];
                    Vector2 bp = Vector2.Lerp(new Vector2(x + 24f, 0f), to, Mathf.Clamp01(k));
                    Place(_bolts[i], bp.x, bp.y, bolt ? 1f : 0f, Palette.BoltBig);
                    bool alive = u < hitAt;
                    if (alive) Place(_victims[i], to.x, to.y + 3f * Mathf.Sin(u * 7f + i), fade, Palette.ForDigit(Victims[i]));
                    else Place(_victims[i], to.x, to.y, Mathf.Clamp01(1f - (u - hitAt) / 0.12f), Palette.Flash, 1f + (u - hitAt) * 3f);
                    Burst(_bits[i], to, Mathf.Clamp01((u - hitAt) / 0.4f), Palette.ForDigit(Victims[i]), 26f);
                }
            }
        }
    }
}
