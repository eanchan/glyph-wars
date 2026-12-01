using UnityEngine;

namespace GameOff.Game.Data
{
    public enum MovesetKind
    {
        Shooter,
        Roller,
        /// <summary>Milestone 22: the T. Running drops turrets that shoot by themselves; click is focus fire.</summary>
        Turret,
    }

    /// <summary>
    /// A playable letter: a lowercase form (default) and an uppercase form (while SHIFTed), a moveset that decides
    /// what the controls do, and the SHIFT meter tuning. A shoots; O rolls and rams; T drops turrets.
    /// </summary>
    [CreateAssetMenu(menuName = "GameOff/Letter Character", fileName = "Character_")]
    public sealed class LetterCharacter : ScriptableObject
    {
        public char letter = 'a';
        public string displayName = "A";
        [TextArea] public string blurb = "";
        public LetterForm lowerForm;
        public LetterForm upperForm;
        [Min(1)] public int maxHealth = 5;
        [Tooltip("Seconds of invulnerability after taking a hit.")]
        [Min(0f)] public float hurtInvulnerability = 0.9f;
        [Tooltip("Shooter: aim and fire. Roller: momentum, bouncing and ramming. Turret: run to drop turrets.")]
        public MovesetKind moveset = MovesetKind.Shooter;

        [Header("SHIFT meter")]
        [Tooltip("Meter gained per SHIFT key (1 = full).")]
        [Range(0.01f, 1f)] public float shiftPerPickup = 0.2f;
        [Tooltip("Seconds a FULL meter lasts when activated normally (partial meters last proportionally less).")]
        [Min(0.1f)] public float shiftSeconds = 8f;
        [Tooltip("Seconds of CAPS LOCK: activating with a full meter.")]
        [Min(0.1f)] public float capsLockSeconds = 20f;
        [Tooltip("Send out a damaging shockwave when this letter SHIFTs (O does; A doesn't).")]
        public bool shiftRipple;
        [Min(0f)] public int rippleDamage = 6;
        [Min(0f)] public float rippleRadius = 7f;
        [Min(0f)] public int capsRippleDamage = 12;
        [Min(0f)] public float capsRippleRadius = 11f;
    }
}
