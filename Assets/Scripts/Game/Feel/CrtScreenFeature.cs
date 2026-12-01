using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameOff.Game.Feel
{
    /// <summary>
    /// Milestone 23: URP's own <see cref="FullScreenPassRendererFeature"/> (after post-processing, on the Renderer2D;
    /// <c>GameContentBuilder.BuildCrt</c> sets it up with the <c>GlyphWar/CrtScreen</c> material), run only while the CRT screen
    /// is on (<see cref="CrtScreen.Active"/>) and only for a game camera drawing to the screen: never the Scene view, previews,
    /// or the end screen's live bench (the main camera drawing into the panel's texture).
    /// </summary>
    public sealed class CrtScreenFeature : FullScreenPassRendererFeature
    {
        /// <summary>The pass ran for a camera this frame (for tests).</summary>
        public static int LastFrameRun { get; private set; } = -1;

        public static bool RunsFor(CameraType type, RenderTexture target) =>
            CrtScreen.Active && type == CameraType.Game && target == null;

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!RunsFor(renderingData.cameraData.cameraType, renderingData.cameraData.targetTexture)) return;
            LastFrameRun = Time.frameCount;
            base.AddRenderPasses(renderer, ref renderingData);
        }
    }
}
