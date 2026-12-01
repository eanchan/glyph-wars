using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "(" — the 9's symbol (milestone 17): the fence. A ( alone looks for another ( (or comes for you if there is none). Two
    /// that come within <see cref="BracketRules.FenceConnect"/> link with a beam (it arms first), then line up across the way
    /// to you and spread apart (<see cref="BracketRules.FenceGap"/>), so the beam gets longer while the fence creeps at you:
    /// they end up either side of you, the beam sweeping across you. Get round an end while it's short, or delete one to
    /// break it. Each ( turns its open side to you, so a fence round you reads "( a )": brackets round a word.
    /// <see cref="BracketNet"/> works out the fences and hands each member its <see cref="Slot"/>.
    /// </summary>
    public sealed class FenceAbility : BracketAbility
    {
        public override bool IsOpen => true;
        /// <summary>Milestone 19: 2.4 → 3 ("all brackets move a bit faster").</summary>
        protected override float ChaseSpeed => 3f;

        /// <summary>Its place on the fence this frame (when <see cref="OnFence"/>).</summary>
        public Vector2 Slot { get; private set; }
        public bool OnFence { get; private set; }
        /// <summary>The fence's line (kept between frames so its ends never swap).</summary>
        public Vector2 Axis { get; private set; }
        /// <summary>How many ('s on its fence, and the gap between neighbours.</summary>
        public int FenceSize { get; private set; }
        public float FenceGap { get; private set; }

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            enemy.Glyph.sprite = enemy.Glyphs.GetSymbol(9);
            if (LateLevel >= 1)
            {
                // Milestone 19: in later waves its beams are thicker and hit harder (from wave 9 its fences stretch wider: BracketNet).
                BeamHalfWidth *= SymbolRules.FenceLateBeamWidth;
                BeamDamage = Mathf.RoundToInt(BeamDamage * SymbolRules.FenceLateBeamDamage);
            }
        }

        /// <summary>Its fence's <see cref="Shift"/> last frame (0 if it wasn't on one): the net steers from it.</summary>
        public float LastShift { get; private set; }

        internal void ClearSlot()
        {
            LastShift = OnFence ? Shift : 0f;
            OnFence = false;
            Shift = 0f;
            FenceSize = 0;
            FenceGap = 0f;
        }

        /// <summary>How far its fence's middle stands aside from you along the axis (an odd fence: half a gap; else 0).</summary>
        public float Shift { get; private set; }

        internal void SetSlot(Vector2 slot, Vector2 axis, int size, float gap, float shift)
        {
            Slot = slot;
            Shift = shift;
            Axis = axis;
            OnFence = true;
            FenceSize = size;
            FenceGap = gap;
        }

        public override Vector2 ModifyVelocity(Vector2 desired)
        {
            float speed = Chase.Speed;
            if (OnFence)
            {
                // To its slot: the slots creep at you and spread apart; a little faster than walking so the line stays a line.
                Vector2 to = Slot - Position;
                return Vector2.ClampMagnitude(to * 2.2f, speed * 1.35f);
            }
            // Alone: to the nearest ( (to link up), else at you.
            BracketAbility other = NearestOfKind(BracketRules.FenceSeek);
            if (other != null && (other.Position - Position).sqrMagnitude > 1f) return (other.Position - Position).normalized * speed;
            return desired;
        }

        protected override void Act()
        {
            // Open side to you: a fence round you reads like brackets round a word.
            if (Player != null) FaceOpenSide(Player.transform.position);
        }
    }
}
