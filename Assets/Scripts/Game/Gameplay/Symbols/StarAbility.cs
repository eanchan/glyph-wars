using GameOff.Game.Audio;
using GameOff.Game.Core;
using GameOff.Game.Data;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// "*" — slowly turns as it advances on you, firing a shot down each of its 6 arms about every half second;
    /// the shots always leave along the arms, so the pattern rotates with it. Never more than those 6 (milestone 26).
    /// </summary>
    public sealed class StarAbility : SymbolAbility
    {
        public float Interval = 0.5f;
        public int Arms = 6;
        public float Range = 14f;
        public float SpinDegreesPerSecond = 40f;

        private float _next;

        public int Volleys { get; private set; }
        /// <summary>Shots in its last volley (milestone 26: never more than 6) and how fast they flew (tests).</summary>
        public int LastVolleyShots { get; private set; }
        public float LastShotSpeed { get; private set; }

        protected override float ChaseSpeed => 2.4f;
        protected override float StopDistance => 1.5f;

        public override void Begin(EnemyController enemy)
        {
            base.Begin(enemy);
            _next = Now + 0.6f;
            Visual.rotation = Quaternion.identity;
        }

        /// <summary>The direction of the arm that started pointing up.</summary>
        public Vector2 ArmDirection => AimMath.UpFromAngle(Visual.eulerAngles.z);

        private void Update()
        {
            Visual.Rotate(0f, 0f, SpinDegreesPerSecond * Dt);
            if (!PlayerAlive || Now < _next || ToPlayer.magnitude > Range) return;
            float rate = LateLevel >= 2 ? SymbolRules.StarLateRate : 1f;
            _next = Now + Interval / (Mathf.Lerp(1f, Power, 0.5f) * rate * FireEase);
            Volleys++;
            // The drawn asterisk has arms at 90°, 30°, -30°, -90°, -150°, 150°: one shot down each.
            // FireVolley fans shots symmetrically around its direction, so start the fan half a turn back from an arm
            // so that every shot (0°, 60°, … 300°) leaves exactly along an arm.
            // Milestone 26 (playtest, E3: "never more than the 6 around it"): one shot down each arm, always. Empowered, its
            // shots fly faster and so further (milestone 19's shots between the arms are gone).
            int arms = Mathf.Min(Arms, SymbolRules.StarShots);
            float fan = 360f - 360f / arms;
            WeaponDefinition def = Enemy.Pellet;
            if (def == null) return;
            float speed = def.projectileSpeed * (LateLevel >= 1 ? SymbolRules.StarLateShot : 1f);
            ShotStats shot = ShotStats.Of(def.damage, speed, def.projectileScale, def.lifetime, arms, fan, def.fireInterval, def.clearsShots);
            Enemy.Weapon.FireVolley(def, transform.position, AimMath.Rotate(ArmDirection, fan / 2f), shot);
            LastVolleyShots = arms;
            LastShotSpeed = speed;
            AudioService.Play(SfxId.Burst, 0.25f, 0.1f);
        }
    }
}
