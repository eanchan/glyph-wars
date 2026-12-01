using GameOff.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Real Input System devices (isolated by <see cref="InputTestFixture"/>) driving the real bindings:
    /// proves WASD/arrows/click map to the player's intent without touching the designer's hardware.
    /// </summary>
    public class InputBindingTests : InputTestFixture
    {
        private Keyboard _kb;
        private Mouse _mouse;
        private GameObject _go;
        private PlayerInputReader _reader;

        public override void Setup()
        {
            base.Setup();
            _kb = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _go = new GameObject("InputReader");
            _reader = _go.AddComponent<PlayerInputReader>();
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(_go);
            base.TearDown();
        }

        [Test]
        public void WASD_MovesInFourDirections()
        {
            Press(_kb.wKey);
            Assert.That(Vector2.Distance(_reader.Move, Vector2.up), Is.LessThan(1e-3f));
            Release(_kb.wKey);
            Press(_kb.aKey);
            Assert.That(Vector2.Distance(_reader.Move, Vector2.left), Is.LessThan(1e-3f));
            Release(_kb.aKey);
            Press(_kb.sKey);
            Assert.That(Vector2.Distance(_reader.Move, Vector2.down), Is.LessThan(1e-3f));
            Release(_kb.sKey);
            Press(_kb.dKey);
            Assert.That(Vector2.Distance(_reader.Move, Vector2.right), Is.LessThan(1e-3f));
            Release(_kb.dKey);
            Assert.That(_reader.Move.magnitude, Is.LessThan(1e-3f));
        }

        [Test]
        public void Diagonals_AreNotFaster()
        {
            Press(_kb.wKey);
            Press(_kb.dKey);
            Assert.That(_reader.Move.magnitude, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(_reader.Move.x, Is.GreaterThan(0.6f));
            Assert.That(_reader.Move.y, Is.GreaterThan(0.6f));
        }

        [Test]
        public void ArrowKeys_AlsoMove()
        {
            Press(_kb.leftArrowKey);
            Assert.That(Vector2.Distance(_reader.Move, Vector2.left), Is.LessThan(1e-3f));
        }

        [Test]
        public void Shift_SpendsTheMeter_AndTheCapsLockKeyDoesNot()
        {
            Assert.IsFalse(_reader.ShiftHeld);
            Press(_kb.leftShiftKey);
            Assert.IsTrue(_reader.ShiftHeld);
            Release(_kb.leftShiftKey);
            // 2026-11-30: a Caps Lock left on must not SHIFT you by itself.
            Press(_kb.capsLockKey);
            Assert.IsFalse(_reader.ShiftHeld, "the Caps Lock key is not SHIFT");
            Release(_kb.capsLockKey);
            Assert.IsFalse(_reader.ShiftHeld);
        }

        [Test]
        public void RightClick_Q_AndGamepadB_DropABomb()
        {
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            Assert.IsFalse(_reader.BombHeld);
            Press(_mouse.rightButton);
            Assert.IsTrue(_reader.BombHeld, "right mouse");
            Release(_mouse.rightButton);
            Assert.IsFalse(_reader.BombHeld);
            Press(_kb.qKey);
            Assert.IsTrue(_reader.BombHeld, "Q");
            Release(_kb.qKey);
            Press(pad.buttonEast);
            Assert.IsTrue(_reader.BombHeld, "gamepad east (B)");
            Release(pad.buttonEast);
            Assert.IsFalse(_reader.BombHeld);
            Press(_mouse.leftButton);
            Assert.IsFalse(_reader.BombHeld, "firing isn't bombing");
            Assert.IsTrue(_reader.FireHeld);
        }

        [Test]
        public void LeftClick_Fires_AndCursorPositionIsTheAim()
        {
            Assert.IsFalse(_reader.FireHeld);
            Press(_mouse.leftButton);
            Assert.IsTrue(_reader.FireHeld);
            Release(_mouse.leftButton);
            Assert.IsFalse(_reader.FireHeld);

            Move(_mouse.position, new Vector2(123f, 456f));
            Assert.That(Vector2.Distance(_reader.ScreenAim, new Vector2(123f, 456f)), Is.LessThan(1e-3f));
        }
    }
}
