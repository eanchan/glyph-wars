using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Data;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Drop Shadow (milestone 10): a dark copy of your letter trails where you were <see cref="TypingRules.ShadowDelay"/> s ago
    /// and fires each of your volleys again from there, then, at <see cref="TypingRules.ShadowDamageMul"/> damage. Your aim is
    /// echoed from a second spot: crossfire for free. Shooters; added at runtime by the player.
    /// </summary>
    public sealed class DropShadow : MonoBehaviour
    {
        private struct Sample
        {
            public float Time;
            public Vector2 Position;
            public float Facing;
        }

        private struct Pending
        {
            public float At;
            public WeaponDefinition Def;
            public ShotStats Shot;
        }

        private readonly List<Sample> _history = new List<Sample>(64);
        private readonly List<Pending> _pending = new List<Pending>(8);
        private PlayerController _player;
        private SpriteRenderer _ghost;

        public int Volleys { get; private set; }
        public bool Visible => _ghost != null && _ghost.enabled;
        public Vector2 Position { get; private set; }
        public static int TotalVolleys { get; private set; }

        public static DropShadow Attach(PlayerController player)
        {
            var go = new GameObject("DropShadow");
            go.transform.SetParent(player.transform.parent, false);
            var d = go.AddComponent<DropShadow>();
            d._player = player;
            var g = new GameObject("Ghost");
            g.transform.SetParent(go.transform, false);
            d._ghost = g.AddComponent<SpriteRenderer>();
            d._ghost.sortingOrder = -1;
            d._ghost.enabled = false;
            player.Weapon.Fired += d.OnFired;
            return d;
        }

        private void OnDestroy()
        {
            if (_player != null && _player.Weapon != null) _player.Weapon.Fired -= OnFired;
        }

        private bool On => _player != null && _player.Stats.DropShadow && !_player.Damageable.IsDead && _player.ControlsEnabled;

        private void OnFired(WeaponDefinition def)
        {
            if (!On) return;
            ShotStats s = _player.Weapon.LastShot;
            s.Damage *= TypingRules.ShadowDamageMul;
            s.Split = 0; // one echo, not a second storm of fragments
            _pending.Add(new Pending { At = Time.time + TypingRules.ShadowDelay, Def = def, Shot = s });
        }

        /// <summary>The build bench: no shadow volleys pending from before, no trail of where you were.</summary>
        public void BenchReset()
        {
            _history.Clear();
            _pending.Clear();
        }

        private void Update()
        {
            float now = Time.time;
            if (!On)
            {
                _ghost.enabled = false;
                _history.Clear();
                _pending.Clear();
                return;
            }
            _history.Add(new Sample { Time = now, Position = _player.Body.position, Facing = _player.FacingDegrees });
            while (_history.Count > 2 && now - _history[1].Time > TypingRules.ShadowDelay) _history.RemoveAt(0);
            Sample then = _history[0];
            Position = then.Position;
            _ghost.enabled = true;
            _ghost.sprite = _player.Glyph.sprite;
            _ghost.transform.position = then.Position;
            _ghost.transform.rotation = Quaternion.Euler(0f, 0f, then.Facing);
            _ghost.transform.localScale = _player.Glyph.transform.lossyScale;
            Color c = Color.Lerp(Palette.Void, Palette.VoidRim, 0.35f);
            _ghost.color = new Color(c.r, c.g, c.b, 0.75f);
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (now < _pending[i].At) continue;
                Pending p = _pending[i];
                _pending.RemoveAt(i);
                if (Projectile.PlayerShotsFull) continue;
                Vector2 dir = AimMath.UpFromAngle(then.Facing);
                float muzzle = (_player.CurrentForm != null ? _player.CurrentForm.muzzleOffset : 0.4f) * _player.SizeScale;
                _player.Weapon.FireVolley(p.Def, then.Position + dir * muzzle, dir, p.Shot, null, record: false);
                Volleys++;
                TotalVolleys++;
                FeelService.Burst(then.Position + dir * muzzle, Palette.VoidRim, 1, 3f);
            }
        }
    }
}
