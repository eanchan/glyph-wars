using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Phase 2, GATHER (the designer's core mechanic): dark SHIFT keys drift in from the walls toward Σ; each it absorbs adds its
    /// digit to the total over its head; the total breaks into a sum ("4 + 6 + 9 = 19") and those numbers come out. Shoot a
    /// dark key on its way in and it's freed: a mint key that drifts to you.
    /// </summary>
    public sealed partial class SigmaBoss
    {
        private readonly List<DarkShiftKey> _darkKeys = new List<DarkShiftKey>();
        private readonly List<int> _absorbed = new List<int>();
        private float _gatherT, _nextDarkKey, _crackedFor = SigmaRules.CrackedSeconds;
        private int _darkSent, _gatherTotal;
        private bool _equationThrown;
        private string _equationText = "";

        /// <summary>The total over its head (what it has absorbed this gather).</summary>
        public int GatherTotal => _gatherTotal;
        public IReadOnlyList<int> AbsorbedDigits => _absorbed;
        public IReadOnlyList<DarkShiftKey> DarkKeys => _darkKeys;
        /// <summary>Dark keys it absorbed, and that you shot down (freed) this fight.</summary>
        public int KeysAbsorbed { get; private set; }
        public int KeysFreed { get; private set; }
        public int Gathers { get; private set; }
        /// <summary>The last sum it broke into ("4 + 6 + 9 = 19").</summary>
        public string LastEquation => _equationText;
        /// <summary>The total's text showing in its box (tests).</summary>
        public string TotalText => _readout != null ? _readout.Shown : "";
        /// <summary>Milestone 26 (E8): where the total's box is (in Σ's middle), and Σ's middle (tests).</summary>
        public Vector2 TotalBoxPosition => _readout != null ? _readout.Position : Vector2.zero;
        public Vector2 BoxSize => _readout != null ? _readout.Size : Vector2.zero;
        /// <summary>The summon's sum showing in its box over Σ (tests), or "".</summary>
        public string SumBoxText => _sumBox != null ? _sumBox.Shown : "";

        private void StartGather()
        {
            Gathers++;
            _gatherT = 0f;
            _nextDarkKey = SigmaRules.DarkKeyFirst;
            _darkSent = 0;
            _gatherTotal = 0;
            _absorbed.Clear();
            _equationThrown = false;
            ShowTotal("0", 0.45f);
            AudioService.Play(SfxId.BossPulse, 0.7f, 0.03f);
        }

        private void UpdateGather(float pdt)
        {
            _gatherT += pdt;
            Blades(pdt, true);
            _nextDarkKey -= pdt;
            if (_nextDarkKey <= 0f && _darkSent < SigmaRules.DarkKeysPerGather(Scaling.Level))
            {
                _nextDarkKey += SigmaRules.DarkKeyEvery;
                SendDarkKey();
            }
            _darkKeys.RemoveAll(k => k == null);
            if (SigmaRules.GatherBreaks(_gatherTotal, _gatherT)) StartMove(SigmaAct.Equation);
        }

        private void SendDarkKey()
        {
            if (Enemy.Spawner == null || !PlayerAlive) return;
            _darkSent++;
            Vector2 at = SigmaRules.DarkKeySpawn(Enemy.Spawner.Bounds, Player.transform.position, _rng);
            int digit = SigmaRules.DarkKeyDigit(_rng);
            DarkShiftKey k = DarkShiftKey.Spawn(this, at, digit, SigmaRules.DarkKeyHp(Scaling.Level), Enemy.Glyphs, _arena);
            _darkKeys.Add(k);
        }

        /// <summary>A dark key reached it: its digit goes on the total.</summary>
        internal void Absorb(DarkShiftKey key)
        {
            _darkKeys.Remove(key);
            if (State != SigmaState.Fighting || Act != SigmaAct.Gather) return;
            KeysAbsorbed++;
            _absorbed.Add(key.Digit);
            _gatherTotal += key.Digit;
            Vector2 c = transform.position;
            ShowTotal(_gatherTotal.ToString(), 1f);
            _totalPunch = 1f;
            FeelService.Pop(OverHead(ShellWorldRadius + 0.2f) + Vector2.right * 2f, $"+{key.Digit}", Palette.SigmaTotal, 1.1f);
            FeelService.Ring(c, 2.8f, Palette.DarkKeyRim, 0.25f, 0.4f);
            FeelService.Burst(key.transform.position, Palette.DarkKeyRim, 10, 5f);
            if (Enemy.Glyph != null && Enemy.Glyph.TryGetComponent(out ScalePunch p)) p.Punch(0.12f);
            AudioService.Play(SfxId.BossSum, 0.4f, 0.1f, 0.05f);
        }

        /// <summary>You shot a dark key down: it's freed, and drifts to you as a mint key.</summary>
        internal void Freed(DarkShiftKey key)
        {
            _darkKeys.Remove(key);
            KeysFreed++;
            Vector2 at = key.transform.position;
            if (_keys != null) _keys.SpawnFreed(at, Enemy.RingSprite, Enemy.Glyphs != null ? Enemy.Glyphs.shiftFill : null);
            FeelService.Burst(at, Palette.DarkKeyRim, 14, 7f);
            FeelService.Burst(at, Palette.PowerUp, 10, 5f);
            FeelService.Ring(at, 1.4f, Palette.Flash, 0.22f, 0.3f);
            AudioService.Play(SfxId.ShieldBreak, 0.5f, 0.1f, 0.04f);
        }

        private void EndGather()
        {
            // Keys still on their way when the sum breaks fizzle out.
            foreach (DarkShiftKey k in new List<DarkShiftKey>(_darkKeys))
                if (k != null) k.Fizzle();
            _darkKeys.Clear();
        }

        // ---------- The sum, and the crack ----------

        private void StartEquation()
        {
            List<int> parts = SigmaRules.EquationParts(_absorbed, SigmaRules.MostEquationPartsAgainst(AgainstRoller));
            _equationText = SigmaRules.SumText(parts);
            ShowTotal(_equationText, 1f);
            _totalPunch = 1.4f;
            _equationThrown = false;
            Vector2 c = transform.position;
            FeelService.Ring(c, 4f, Palette.SigmaTotal, 0.35f, 0.3f);
            FeelService.Shake(0.4f);
            AudioService.Play(SfxId.BossSum, 1f, 0f);
        }

        /// <summary>The sum shows, then its numbers fly out of it; true when it's done.</summary>
        private bool UpdateEquation()
        {
            if (!_equationThrown && _moveT >= 0.6f)
            {
                _equationThrown = true;
                List<int> parts = SigmaRules.EquationParts(_absorbed, SigmaRules.MostEquationPartsAgainst(AgainstRoller));
                Vector2 from = TotalPosition;
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i] <= 0) continue;
                    Vector2 to = SigmaRules.ThrowSpot(Enemy.Spawner.Bounds, transform.position, PlayerAlive ? (Vector2)Player.transform.position : (Vector2)transform.position + Vector2.down,
                        i, parts.Count, 5.5f);
                    Throw(parts[i], from, to, 0.55f + 0.05f * i);
                }
            }
            return _moveT >= SigmaRules.EquationSeconds;
        }

        private void StartCracked()
        {
            _crackedFor = _gatherTotal == 0 ? SigmaRules.CrackedEmptySeconds : SigmaRules.CrackedSeconds;
            HideTotal();
            if (_gatherTotal == 0)
                FeelService.Pop(OverHead(ShellWorldRadius + 0.8f), "NOTHING TO ADD", Palette.SigmaShell, 1.1f);
        }

        // ---------- The total: milestone 26 (E8) in a box in its middle, part of Σ ----------

        private float _totalPunch, _totalAlpha = 1f, _sumUntil;

        /// <summary>Σ's middle (its glyph's, as it bobs), where its total's box sits.</summary>
        private Vector2 TotalPosition
        {
            get
            {
                Transform v = SafeVisual;
                return v != null ? (Vector2)v.position : (Vector2)transform.position;
            }
        }

        private void ShowTotal(string text, float alpha)
        {
            if (_readout == null) return;
            _totalAlpha = alpha;
            _readout.Show(text, Palette.SigmaTotal, PhaseColor, alpha);
            _readout.Place(TotalPosition, 1f);
        }

        private void HideTotal()
        {
            _readout?.Hide();
        }

        /// <summary>A summon's sum ("3 + 7 = 10") in Σ's box, over it, for <paramref name="seconds"/>.</summary>
        private void ShowSum(string text, float seconds)
        {
            if (_sumBox == null) return;
            _sumBox.Show(text, Palette.SigmaWarn, BaseColorOfProfile, 1f);
            _sumUntil = Time.time + seconds;
            _sumBox.Place(OverHead(ShellWorldRadius + 0.7f), 1f);
        }

        /// <summary>Keeps the total in its middle (punching when it grows) and the summon's sum over it, fading out.</summary>
        private void UpdateTotal()
        {
            if (_sumBox != null && _sumBox.Showing)
            {
                float left = _sumUntil - Time.time;
                if (left <= 0f || State == SigmaState.Dead) _sumBox.Hide();
                else
                {
                    _sumBox.Place(OverHead(ShellWorldRadius + 0.7f), 1f);
                    _sumBox.Tint(Palette.SigmaWarn, BaseColorOfProfile, Mathf.Clamp01(left / 0.35f));
                }
            }
            if (_readout == null || !_readout.Showing) return;
            _totalPunch = Mathf.MoveTowards(_totalPunch, 0f, Time.deltaTime * 3f);
            float s = Act == SigmaAct.Equation ? 0.8f : 1f;
            _readout.Place(TotalPosition, s * (1f + 0.3f * _totalPunch));
            if (Act == SigmaAct.Equation)
                _readout.Tint(Color.Lerp(Palette.SigmaTotal, Palette.Flash, 0.25f + 0.25f * Mathf.Sin(Time.time * 18f)), PhaseColor, 1f);
            else
                _readout.Tint(Palette.SigmaTotal, PhaseColor, _totalAlpha);
        }
    }
}
