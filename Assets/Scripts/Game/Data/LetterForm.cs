using UnityEngine;

namespace GameOff.Game.Data
{
    /// <summary>
    /// One shape a letter character can take (e.g. "a" or "A"). Holds the glyph, feel and the attack used in that form.
    /// The glyph sprite is authored pointing up: its top is the muzzle and always faces the cursor.
    /// </summary>
    [CreateAssetMenu(menuName = "GameOff/Letter Form", fileName = "Form_")]
    public sealed class LetterForm : ScriptableObject
    {
        public string displayName = "a";
        public Sprite sprite;
        public Color color = Color.white;
        [Min(0.1f)] public float moveSpeed = 6.5f;
        [Min(0.05f)] public float colliderRadius = 0.38f;
        [Tooltip("Distance from the glyph centre to its tip, where shots spawn.")]
        public float muzzleOffset = 0.45f;
        [Tooltip("Shooter movesets fire this. Roller movesets ignore it.")]
        public WeaponDefinition weapon;
        [Tooltip("Used instead of weapon while CAPS LOCKed (optional).")]
        public WeaponDefinition capsWeapon;
        [Tooltip("Glyph colour while CAPS LOCKed.")]
        public Color capsColor = new Color(0.97f, 0.88f, 0.29f);

        [Header("Turret moveset")]
        [Tooltip("The turret this form drops: the letter drawn small with a muzzle tick (T: its turrets fire this form's weapon).")]
        public Sprite turretSprite;
        [Tooltip("The turret's size (world scale).")]
        [Min(0.1f)] public float turretScale = 0.6f;

        [Header("Roller moveset")]
        [Min(0f)] public float acceleration = 22f;
        [Tooltip("Shield damage for a minimum-charge launch; a full charge adds launchPowerBonus on top.")]
        [Min(0)] public int ramDamage = 3;
        [Tooltip("Launch speed at minimum charge.")]
        [Min(0f)] public float dashSpeed = 15f;
        [Tooltip("Hold at least this long before a release launches (0 = instant).")]
        [Min(0f)] public float chargeMin = 0.35f;
        [Tooltip("Holding this long gives the strongest launch.")]
        [Min(0.05f)] public float chargeMax = 1.2f;
        [Tooltip("A full charge multiplies launch speed and shield damage by (1 + this).")]
        [Min(0f)] public float launchPowerBonus = 0.8f;
        [Tooltip("How long the shield arc stays up after launching.")]
        [Min(0.05f)] public float launchSeconds = 0.55f;
        [Tooltip("Smash through enemies (big O) instead of bouncing off them (small o).")]
        public bool passThrough;
        [Range(0f, 1f)] public float bounciness = 0.85f;
    }
}
