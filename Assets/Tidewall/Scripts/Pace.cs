using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Tidewall.Game
{
    /// <summary>Keeps the game smooth: draws the 3D view at a lower resolution while the computer cannot keep up. The HUD stays sharp.</summary>
    public sealed class Pace : MonoBehaviour
    {
        private const float Slow = 1 / 48f, Fast = 1 / 57f, Lowest = 0.45f;

        private UniversalRenderPipelineAsset pipeline;
        private float original, scale, span;
        private int frames, calm;

        private void OnEnable()
        {
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) { enabled = false; return; }
            original = pipeline.renderScale;
            // Beyond about 1080p the extra pixels cost more than they show.
            scale = Mathf.Clamp(Mathf.Sqrt(1920f * 1080 / Mathf.Max(1, Screen.width * Screen.height)), 0.6f, 1);
            pipeline.renderScale = scale;
        }

        private void OnDisable() { if (pipeline != null) pipeline.renderScale = original; } // the asset is shared with the editor

        private void Update()
        {
            if (Time.unscaledDeltaTime > 0.5f) { frames = 0; span = 0; return; } // a pause or a loading hitch says nothing
            frames++;
            span += Time.unscaledDeltaTime;
            if (span < 0.8f) return;
            var frame = span / frames;
            frames = 0;
            span = 0;
            var next = scale;
            if (frame > Slow) { next = Mathf.Max(Lowest, scale * Mathf.Clamp(Mathf.Sqrt(Slow / frame), 0.75f, 0.94f)); calm = 0; }
            else if (frame > Fast) calm = 0;
            else if (++calm >= 8) { next = Mathf.Min(1, scale + 0.06f); calm = 0; }
            if (Mathf.Abs(next - scale) < 0.01f) return;
            pipeline.renderScale = scale = next;
        }
    }
}
