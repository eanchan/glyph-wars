using GameOff.Game.Audio;
using GameOff.Game.Gameplay;
using UnityEngine;

namespace GameOff.Game.Data
{
    /// <summary>What a click does for a given letter form. New attacks = new assets (or, later, ability scripts).</summary>
    [CreateAssetMenu(menuName = "GameOff/Weapon Definition", fileName = "Weapon_")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public Projectile projectilePrefab;
        [Min(1)] public int damage = 1;
        [Min(0.1f)] public float projectileSpeed = 18f;
        [Min(0.01f)] public float fireInterval = 0.14f;
        [Min(0.05f)] public float lifetime = 1.4f;
        [Min(1)] public int projectilesPerShot = 1;
        [Tooltip("Visual and hitbox size of each projectile (1 = the prefab's size).")]
        [Min(0.1f)] public float projectileScale = 1f;
        public Color projectileColor = new Color(0.97f, 0.88f, 0.29f);
        [Tooltip("Optional sprite instead of the prefab's bolt (e.g. the ¢ glyph).")]
        public Sprite projectileSprite;
        [Tooltip("Total fan angle when firing more than one projectile.")]
        public float spreadDegrees = 0f;
        [Tooltip("Visual kick on the shooter's glyph (scale punch).")]
        public float recoil = 0.12f;
        public SfxId fireSfx = SfxId.Shoot;
        [Tooltip("Heavy shots clear opposing shots and keep going. Light shots and opposing shots cancel each other.")]
        public bool clearsShots;
        [Tooltip("Enemy shots: how many of your light shots it takes to stop one (the * star's: 2, it cracks on the first). " +
                 "Heavy bolts, SHIFT waves and bombs clear it outright.")]
        [Min(1)] public int toughness = 1;
        [Tooltip("Hitbox radius in the projectile's own units (scaled with the shot); 0 = the prefab's. Glyph shots drawn small " +
                 "(Σ's +) keep a fair hitbox this way.")]
        [Min(0f)] public float hitRadius;
        [Tooltip("Glyph shots: degrees a second the glyph turns as it flies (0 = upright).")]
        public float spin;
    }
}
