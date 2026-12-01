using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Text Cursor (milestone 10): a blinking text cursor glides after your aim (milestone 13: drawn as a real I-beam, a stem
    /// with serifs at the top and bottom, "the hat and the feet") (no further than <see cref="TypingRules.CursorReach"/>
    /// from you) and zaps the nearest number within <see cref="TypingRules.CursorRadius"/> of it every
    /// <see cref="TypingRules.CursorInterval"/> s: damage where you point, not where you stand. Redacted (Bomb + Cursor) reads
    /// it to stamp REDACTED. Any letter (the O aims its launches with the mouse too); added at runtime by the player.
    /// </summary>
    public sealed class TextCursor : MonoBehaviour
    {
        private PlayerController _player;
        private SpriteRenderer _bar, _glow;
        private SpriteRenderer[] _serifs = new SpriteRenderer[0];

        /// <summary>The I-beam's serifs (hat left/right, feet left/right): tests and screenshots.</summary>
        public int SerifCount => _serifs.Length;
        private float _nextZap, _zapAt = -10f;
        private bool _placed;

        public Vector2 Position { get; private set; }
        public bool Active => _player != null && _player.Stats.CursorLevel > 0;
        public bool Visible => _bar != null && _bar.enabled;
        public int Zaps { get; private set; }
        public static int TotalZaps { get; private set; }

        public static TextCursor Attach(PlayerController player, Sprite pixel)
        {
            var go = new GameObject("TextCursor");
            go.transform.SetParent(player.transform.parent, false);
            var c = go.AddComponent<TextCursor>();
            c._player = player;
            c._glow = Make(go.transform, "Glow", FeelService.GlowSprite, 3);
            c._glow.transform.localScale = new Vector3(0.9f, 1.6f, 1f);
            c._bar = Make(go.transform, "Stem", pixel, 6);
            c._bar.transform.localScale = new Vector3(0.075f, 0.74f, 1f);
            // The hat and the feet: short arms that flare out from the stem's ends (the top ones rise, the bottom ones dip).
            const float arm = 0.21f, thick = 0.07f, top = 0.385f, angle = 18f;
            c._serifs = new[]
            {
                Serif(go.transform, "HatLeft", pixel, new Vector2(-arm * 0.42f, top), -angle, arm, thick),
                Serif(go.transform, "HatRight", pixel, new Vector2(arm * 0.42f, top), angle, arm, thick),
                Serif(go.transform, "FootLeft", pixel, new Vector2(-arm * 0.42f, -top), angle, arm, thick),
                Serif(go.transform, "FootRight", pixel, new Vector2(arm * 0.42f, -top), -angle, arm, thick),
            };
            return c;
        }

        private static SpriteRenderer Serif(Transform parent, string name, Sprite pixel, Vector2 at, float degrees, float length, float thick)
        {
            SpriteRenderer sr = Make(parent, name, pixel, 6);
            sr.transform.localPosition = at;
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            sr.transform.localScale = new Vector3(length, thick, 1f);
            return sr;
        }

        private static SpriteRenderer Make(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.enabled = false;
            return sr;
        }

        /// <summary>The build bench: the cursor starts on you, ready to zap (the same run every time).</summary>
        public void BenchReset()
        {
            _nextZap = 0f;
            _zapAt = -10f;
            _placed = false;
        }

        private void Update()
        {
            bool on = Active && !_player.Damageable.IsDead && _player.ControlsEnabled && _player.Input != null;
            _bar.enabled = _glow.enabled = on;
            foreach (SpriteRenderer sr in _serifs) sr.enabled = on;
            if (!on)
            {
                _placed = false;
                return;
            }
            Vector2 me = _player.Body.position;
            Vector2 goal = TypingRules.CursorGoal(me, _player.Input.AimWorld);
            Position = _placed ? Vector2.Lerp(Position, goal, 1f - Mathf.Exp(-TypingRules.CursorFollow * Time.deltaTime)) : goal;
            _placed = true;
            transform.position = Position;
            float now = Time.time;
            // It blinks like a text cursor; a zap flashes it bright.
            float flash = Mathf.Clamp01(1f - (now - _zapAt) / 0.15f);
            float blink = Mathf.Repeat(now, 1.06f) < 0.62f ? 1f : 0.25f;
            Color c = Color.Lerp(Palette.Player, Palette.Flash, flash);
            _bar.color = new Color(c.r, c.g, c.b, Mathf.Max(blink, flash));
            foreach (SpriteRenderer sr in _serifs) sr.color = _bar.color;
            _glow.color = new Color(Palette.Player.r, Palette.Player.g, Palette.Player.b, 0.18f + 0.3f * flash);
            if (now < _nextZap) return;
            EnemyController target = NearestNumber(Position, TypingRules.CursorRadius);
            if (target == null) return;
            _nextZap = now + TypingRules.CursorInterval(_player.Stats.CursorLevel);
            Zap(target);
        }

        private void Zap(EnemyController target)
        {
            PlayerStats s = _player.Stats;
            Vector2 at = target.Body.position;
            float exact = DamageMath.Scale(TypingRules.CursorBaseDamage, s);
            Vector2 dir = (at - Position).sqrMagnitude > 1e-4f ? (at - Position).normalized : Vector2.up;
            FeelService.Lightning(Position, at, Palette.Player, Palette.PlayerUpper, 0.1f, 0.05f);
            Dealer was = Dealers.Push(Dealer.Cursor);
            bool zapped = Blast.PlayerHit(target.Damageable, DamageMath.Roll(exact, Random.value), s, dir, out _, out _);
            Dealers.Pop(was);
            if (!zapped) return;
            Zaps++;
            TotalZaps++;
            _zapAt = Time.time;
            FeelService.Burst(at, Palette.Player, 3, 4f);
            AudioService.Play(SfxId.CursorZap, 0.3f, 0.12f, 0.05f);
        }

        public static EnemyController NearestNumber(Vector2 at, float radius)
        {
            EnemyController best = null;
            float bestD = radius * radius;
            foreach (EnemyController e in EnemyController.Active)
            {
                if (e == null || !e.IsAlive) continue;
                float pad = 0.4f * Mathf.Max(1f, e.transform.lossyScale.x);
                float d = (e.Body.position - at).sqrMagnitude - pad * pad;
                if (d <= bestD)
                {
                    bestD = d;
                    best = e;
                }
            }
            return best;
        }
    }
}
