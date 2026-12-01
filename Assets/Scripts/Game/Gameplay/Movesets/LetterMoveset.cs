using System;
using GameOff.Game.Data;
using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// What the controls DO for a letter. <see cref="PlayerController"/> owns health, forms, the SHIFT meter and
    /// external forces; the moveset turns input into velocity, facing and attacks. A shoots; O rolls and rams; T drops turrets.
    /// A new letter with a new verb = a new moveset (+ a <see cref="MovesetKind"/> entry).
    /// </summary>
    public abstract class LetterMoveset
    {
        protected PlayerController Player { get; private set; }

        public void Attach(PlayerController player)
        {
            Player = player;
            OnAttach();
        }

        public virtual void Detach() { }
        protected virtual void OnAttach() { }

        /// <summary>Per frame while controls are enabled: aim, attack triggers.</summary>
        public abstract void Tick(IPlayerInput input, float deltaTime);

        /// <summary>Per physics step: the letter's own velocity (external pulls and knockback are added on top).</summary>
        public abstract Vector2 Velocity(IPlayerInput input, Vector2 current, float deltaTime, bool controlsEnabled);

        public virtual void OnCollision(Collision2D collision) { }

        /// <summary>True while touching enemies shouldn't hurt (e.g. ramming at speed).</summary>
        public virtual bool ContactImmune => false;

        /// <summary>True while nothing at all should hurt (e.g. the O charging or launching).</summary>
        public virtual bool DamageImmune => false;

        /// <summary>
        /// An enemy shot reached you: true if the letter dealt with it itself (milestone 27: the O's launch erases it and slows),
        /// so it neither hurts nor flies on.
        /// </summary>
        public virtual bool CatchShot(Projectile shot) => false;

        /// <summary>Incoming damage multiplier (rounded down).</summary>
        public virtual float DamageMultiplier => 1f;

        public static LetterMoveset Create(MovesetKind kind) => kind switch
        {
            MovesetKind.Shooter => new ShooterMoveset(),
            MovesetKind.Roller => new RollerMoveset(),
            MovesetKind.Turret => new TurretMoveset(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }
}
