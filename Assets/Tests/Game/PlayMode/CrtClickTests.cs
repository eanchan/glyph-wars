using System.Collections;
using System.Collections.Generic;
using GameOff.Game.Core;
using GameOff.Game.Feel;
using GameOff.Game.Gameplay;
using GameOff.Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GameOff.Game.Tests
{
    /// <summary>
    /// Milestone 23: with the CRT screen on, a real mouse still lands where things are drawn: a click on a draft card picks
    /// that card, and hovering an end-screen DPS tile opens its tooltip (the UI isn't bent, only the picture under it).
    /// </summary>
    public class CrtClickTests : InputTestFixture
    {
        private bool _on;

        public override void Setup()
        {
            base.Setup();
            Records.Store = new MemoryRecordStore();
            _on = GameSettings.CrtScreen;
            GameSettings.CrtScreen = true;
        }

        public override void TearDown()
        {
            GameSettings.CrtScreen = _on;
            Records.Store = null;
            Time.timeScale = 1f;
            base.TearDown();
        }

        private static GameLoop LoadArena()
        {
            var loop = Object.FindFirstObjectByType<GameLoop>();
            loop.Player.SetInput(new ScriptedPlayerInput());
            loop.Spawner.Seed = 4321;
            loop.OpeningPreview = false;
            return loop;
        }

        private static Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));

        private IEnumerator ClickAt(Mouse mouse, Vector2 at)
        {
            Move(mouse.position, at, queueEventOnly: true);
            yield return null;
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            yield return null;
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Click_OnADraftCard_PicksThatCard_WithTheCrtOn()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = LoadArena();
            Assert.IsTrue(CrtScreen.Active, "the TV look is on");
            loop.StartTestMode();
            yield return null;
            Assert.IsTrue(loop.OpenDraft());
            UpgradeDef third = loop.Offer[2];
            var view = Object.FindFirstObjectByType<DraftView>();
            yield return new WaitForSecondsRealtime(DraftView.InputGuardSeconds + 0.1f);

            // The third card sits right of the middle, where the picture under it is bent: the click goes by what's drawn.
            Vector2 at = Centre(view.CardRect(2));
            Assert.Greater((CrtScreen.ScreenToPicture(at) - at).magnitude, 0.01f, "the picture is bent there");
            yield return ClickAt(mouse, at);
            for (int i = 0; i < 30 && loop.Stage == DraftStage.Cards; i++) yield return null;
            Assert.AreEqual(DraftStage.Shop, loop.Stage, "the click picked a card");
            Assert.IsTrue(loop.Upgrades.Owns(third.Id), "the one under the cursor");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Hover_OnAnEndScreenTile_OpensItsTooltip_WithTheCrtOn()
        {
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            SceneManager.LoadScene("Arena");
            yield return null;
            yield return null;
            GameLoop loop = LoadArena();
            loop.StartRun();
            yield return null;
            foreach (EnemyController e in new List<EnemyController>(loop.Spawner.Alive))
                if (e != null) e.Damageable.ApplyDamage(99999, Team.Player, Vector2.up);
            loop.Player.Damageable.GodMode = false;
            loop.Player.Damageable.EndInvulnerability();
            loop.Player.Damageable.ApplyDamage(9999, Team.Enemy, Vector2.up);
            yield return null;
            var results = Object.FindFirstObjectByType<ResultsView>();
            Assert.IsTrue(results.Visible, "the end screen");
            yield return new WaitForSecondsRealtime(1f);

            for (int tile = 0; tile < 3; tile++)
            {
                RectTransform rt = results.TileRect(tile);
                Assert.IsNotNull(rt, $"tile {tile}");
                Move(mouse.position, Centre(rt), queueEventOnly: true);
                for (int i = 0; i < 4; i++) yield return null;
                StringAssert.Contains("DPS", results.TileTooltip, $"hovering tile {tile} opens its tooltip");
            }
            Move(mouse.position, new Vector2(4f, 4f), queueEventOnly: true);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual("", results.TileTooltip, "off the tiles it closes");
        }
    }
}
