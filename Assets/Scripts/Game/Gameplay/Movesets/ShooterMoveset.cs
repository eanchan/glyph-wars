using GameOff.Game.Core;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// A's moveset: move directly, the glyph's tip faces the cursor, hold click to fire the form's weapon — with the run's
    /// shot patterns on top (bursts, rear/side shots, the spiral stream: <see cref="ShotPatterns"/>).
    /// </summary>
    public sealed class ShooterMoveset : LetterMoveset
    {
        public ShotPatterns Patterns { get; private set; }

        protected override void OnAttach()
        {
            Player.SetPhysicsMaterial(null);
            Patterns = new ShotPatterns(Player);
        }

        public override void Tick(IPlayerInput input, float deltaTime)
        {
            if (AimMath.TryGetFacingAngle(Player.transform.position, input.AimWorld, out float angle))
                Player.FacingDegrees = angle;

            var form = Player.CurrentForm;
            var weapon = Player.CapsLocked && form.capsWeapon != null ? form.capsWeapon : form.weapon;
            Patterns.Tick(weapon, input.FireHeld, Time.time, deltaTime);
        }

        public override Vector2 Velocity(IPlayerInput input, Vector2 current, float deltaTime, bool controlsEnabled)
        {
            if (!controlsEnabled || input == null) return Vector2.zero;
            return Vector2.ClampMagnitude(input.Move, 1f) * (Player.CurrentForm.moveSpeed * Player.SpeedMultiplier);
        }
    }
}
