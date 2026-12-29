using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Tidewall.Game
{
    /// <summary>
    /// Keeps the game smooth: draws the 3D view at a lower resolution while the computer cannot keep up. The HUD stays sharp.
    /// Every change costs a hitch, so in a fight it only ever goes down, in one good step. It goes back up on the title screen.
    /// </summary>
    public sealed class Pace : MonoBehaviour
    {
        private const float Slow = 1 / 48f, Fast = 1 / 57f, Lowest = 0.5f, Pixels = 1700f * 956;

        /// <summary>True while a round is being played.</summary>
        public static bool Busy { get; set; }

        private UniversalRenderPipelineAsset pipeline;
        private float original, scale, span;
        private int frames, calm, late, wide, high;

        private void OnEnable()
        {
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) { enabled = false; return; }
            original = pipeline.renderScale;
            pipeline.renderScale = scale = Best;
#if UNITY_EDITOR
            Application.targetFrameRate = 120; // measured in the editor: steadier than no limit, and far steadier than 60
#endif
        }

        /// <summary>Beyond this many pixels the extra ones cost more than they show.</summary>
        private static float Best => Mathf.Clamp(Mathf.Sqrt(Pixels / Mathf.Max(1, Screen.width * Screen.height)), 0.6f, 1);

        private void OnDisable()
        {
            if (pipeline != null) pipeline.renderScale = original; // the asset is shared with the editor
#if UNITY_EDITOR
            Application.targetFrameRate = -1;
#endif
        }

        private void Update()
        {
            if (Screen.width != wide || Screen.height != high) // the real size is only known once the first picture is drawn
            {
                wide = Screen.width;
                high = Screen.height;
                frames = calm = late = 0;
                span = 0;
                pipeline.renderScale = scale = Best;
                return;
            }
            // A pause, a loading hitch or a window in the background says nothing about the computer.
            if (Time.unscaledDeltaTime > 0.25f || !Application.isFocused) { frames = calm = late = 0; span = 0; return; }
            frames++;
            span += Time.unscaledDeltaTime;
            if (span < 0.8f) return;
            var frame = span / frames;
            frames = 0;
            span = 0;
            late = frame > Slow ? late + 1 : 0;
            calm = frame < Fast ? calm + 1 : 0;
            var next = scale;
            if (late >= 2) next = Mathf.Max(Lowest, scale * Mathf.Clamp(Mathf.Sqrt(Slow / frame) * 0.9f, 0.7f, 0.88f));
            else if (!Busy && calm >= 4) next = Mathf.Min(Best, scale + 0.1f);
            if (Mathf.Abs(next - scale) < 0.01f) return;
            late = calm = 0;
            pipeline.renderScale = scale = next;
        }
    }
}
