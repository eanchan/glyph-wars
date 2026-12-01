using System.Collections.Generic;
using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>What it throws (digits that land as numbers and SHIFT by themselves) and clearing the field of its things.</summary>
    public sealed partial class SigmaBoss
    {
        private sealed class Flying
        {
            public SpriteRenderer Sprite;
            public Vector2 From, To;
            public float T, Seconds;
            public int Digit;
        }

        private readonly List<Flying> _flying = new List<Flying>();

        /// <summary>Digits and keys in the air right now (tests).</summary>
        public int InTheAir => _flying.Count;

        /// <summary>A digit flies from <paramref name="from"/> to <paramref name="to"/> in an arc and lands as a real number.</summary>
        private void Throw(int digit, Vector2 from, Vector2 to, float seconds)
        {
            SpriteRenderer s = MakeSprite($"Thrown{digit}", _arena, Enemy.Glyphs != null ? Enemy.Glyphs.GetDigit(digit) : null, 8);
            s.color = Palette.ForDigit(digit);
            s.transform.position = from;
            _flying.Add(new Flying { Sprite = s, From = from, To = to, Seconds = Mathf.Max(0.1f, seconds), Digit = digit });
            // Where it'll land: a ring closing on the spot.
            FeelService.Ring(to, 1.2f, Palette.SigmaWarn, seconds, 1f);
        }

        private void UpdateFlying()
        {
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                Flying f = _flying[i];
                if (f.Sprite == null)
                {
                    _flying.RemoveAt(i);
                    continue;
                }
                f.T += Time.deltaTime;
                float k = Mathf.Clamp01(f.T / f.Seconds);
                Vector2 p = Vector2.Lerp(f.From, f.To, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 2f;
                f.Sprite.transform.position = p;
                f.Sprite.transform.localScale = Vector3.one * (1f + 0.6f * Mathf.Sin(k * Mathf.PI));
                f.Sprite.transform.rotation = Quaternion.Euler(0f, 0f, k * 540f);
                if (Random.value < 0.4f) FeelService.Burst(p, f.Sprite.color, 1, 1.5f);
                if (k < 1f) continue;
                Land(f);
                Destroy(f.Sprite.gameObject);
                _flying.RemoveAt(i);
            }
        }

        private void Land(Flying f)
        {
            if (State == SigmaState.Dead || State == SigmaState.Transition) return;
            AddNumber(f.Digit, f.To);
            FeelService.Ring(f.To, 1.4f, Palette.ForDigit(f.Digit), 0.2f, 0.3f);
        }

        /// <summary>Every frame: what it threw, the total over its head.</summary>
        private void UpdateHazards(float pdt)
        {
            UpdateFlying();
            UpdateTotal();
        }

        /// <summary>
        /// Its things off the field (a phase change, its death): the big key, a sweep, dark keys (they fizzle), the highlight,
        /// turrets, its power's pieces, what's in the air, copies. Your freed keys stay yours.
        /// </summary>
        private void ClearHazards()
        {
            EndRace();
            EndSweep();
            EndGather();
            HideTotal();
            EndHighlight();
            EndSignature();
            EndTeleport();
            StopPull();
            foreach (SigmaTurret t in new List<SigmaTurret>(_turrets))
                if (t != null) t.Break(false);
            _turrets.Clear();
            foreach (Flying f in _flying)
                if (f.Sprite != null) Destroy(f.Sprite.gameObject);
            _flying.Clear();
            HideLinks();
            foreach (SigmaCopy c in new List<SigmaCopy>(_copies))
                if (c != null) c.Remove(true);
            _copies.Clear();
        }
    }
}
