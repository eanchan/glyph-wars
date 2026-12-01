using UnityEngine;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// What the player controller needs from "the hands". Real input, scripted bots, replays and tests
    /// all implement this, so gameplay never talks to devices directly.
    /// </summary>
    public interface IPlayerInput
    {
        /// <summary>Movement, length 0..1.</summary>
        Vector2 Move { get; }
        /// <summary>World-space point to face (the mouse cursor).</summary>
        Vector2 AimWorld { get; }
        bool FireHeld { get; }
        /// <summary>Press to spend the SHIFT meter (go UPPERCASE; CAPS LOCK when full).</summary>
        bool ShiftHeld { get; }
        /// <summary>Bomb button (right click / Q / gamepad B). A bomb goes off on the press, not while held.</summary>
        bool BombHeld { get; }
        /// <summary>Dash button (SPACE / gamepad right shoulder): Space Bar's dash, on the press.</summary>
        bool DashHeld { get; }
    }

    /// <summary>Settable input for tests, bots and scripted playtests.</summary>
    public sealed class ScriptedPlayerInput : IPlayerInput
    {
        public Vector2 Move { get; set; }
        public Vector2 AimWorld { get; set; }
        public bool FireHeld { get; set; }
        public bool ShiftHeld { get; set; }
        public bool BombHeld { get; set; }
        public bool DashHeld { get; set; }
    }
}
