using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Tidewall.Game
{
    /// <summary>
    /// Keeps the game smooth on any computer. It starts from the full picture, or from a lighter one on graphics chips known
    /// to be weak, and steps down until the game keeps up. The HUD always stays sharp.
    /// Every change costs a hitch, so in a fight it only ever goes down. It tries going back up on the title screen.
    /// </summary>
    public sealed class Pace : MonoBehaviour
    {
        private readonly struct Look
        {
            public readonly float Pixels;
            public readonly int Edges, Shadows;
            public readonly bool Contact;
            public readonly SoftShadowQuality Soft;
            /// <summary>Contact: the soft dark lines where things touch, the dearest effect. Edges: samples per pixel for smooth outlines.</summary>
            public Look(float pixels, int edges, bool contact, int shadows, SoftShadowQuality soft) { Pixels = pixels; Edges = edges; Contact = contact; Shadows = shadows; Soft = soft; }
        }

        private static readonly Look[] looks =
        {
            new Look(2000 * 1125, 4, true, 2048, SoftShadowQuality.High), // beyond this many pixels the extra ones cost more than they show
            new Look(1600 * 900, 2, false, 2048, SoftShadowQuality.High),
            new Look(1280 * 720, 1, false, 1024, SoftShadowQuality.Low),
            new Look(960 * 540, 1, false, 1024, SoftShadowQuality.Low),
            new Look(720 * 405, 1, false, 1024, SoftShadowQuality.Low),
        };

        private const float Slow = 1 / 48f, Fast = 1 / 57f;
        private const string Key = "tidewall.look";

        /// <summary>True while a round is being played.</summary>
        public static bool Busy { get; set; }

        private UniversalRenderPipelineAsset pipeline;
        private UniversalAdditionalCameraData view;
        private UniversalAdditionalLightData sun;
        private float originalScale, span, before;
        private int originalEdges, originalShadows, look, best, from, frames, calm, late, wide, high;
        private bool settled;

        private void OnEnable()
        {
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null || Camera.main == null || RenderSettings.sun == null) { enabled = false; return; }
            view = Camera.main.GetUniversalAdditionalCameraData();
            sun = RenderSettings.sun.GetUniversalAdditionalLightData();
            (originalScale, originalEdges, originalShadows) = (pipeline.renderScale, pipeline.msaaSampleCount, pipeline.mainLightShadowmapResolution);
            // Adding ?look=0 (full) to ?look=4 (lightest) to the address holds one look, to compare them.
            var at = (Application.absoluteURL ?? "").IndexOf("look=", System.StringComparison.Ordinal);
            settled = at > 0 && at + 5 < Application.absoluteURL.Length && char.IsDigit(Application.absoluteURL[at + 5]);
            Show(settled ? Application.absoluteURL[at + 5] - '0' : PlayerPrefs.GetInt(Key, Guess()));
#if UNITY_EDITOR
            OnApplicationFocus(Application.isFocused);
#endif
        }

        /// <summary>Where to start on a computer that has not played before.</summary>
        private static int Guess()
        {
            var chip = SystemInfo.graphicsDeviceName ?? "";
            bool Has(string name) => chip.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (Has("SwiftShader") || Has("Basic Render") || Has("llvmpipe")) return looks.Length - 1; // no graphics chip in use at all
            return Application.isMobilePlatform || Has("Intel") || Has("Radeon(TM) Graphics") || Has("Vega") ? 2 : 0;
        }

#if UNITY_EDITOR
        /// <summary>False keeps the game at full speed behind other windows, for scripted checks.</summary>
        public static bool RestInBackground = true;

        /// <summary>
        /// In front, 120 measured steadier than no limit and far steadier than 60. Behind another window the game is paused
        /// anyway, so let the computer cool down.
        /// </summary>
        private void OnApplicationFocus(bool focused) => Application.targetFrameRate = focused || !RestInBackground ? 120 : 5;
#endif

        private void Show(int next)
        {
            look = Mathf.Clamp(next, 0, looks.Length - 1);
            var l = looks[look];
            pipeline.renderScale = Mathf.Clamp(Mathf.Sqrt(l.Pixels / Mathf.Max(1, Screen.width * Screen.height)), 0.25f, 1);
            pipeline.msaaSampleCount = l.Edges;
            pipeline.mainLightShadowmapResolution = l.Shadows;
            view.SetRenderer(l.Contact ? 0 : 1); // the second renderer is the same without contact shading
            view.antialiasing = l.Edges > 1 ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
            sun.softShadowQuality = l.Soft;
            Forget();
            late = calm = 0;
        }

        private void Forget() { frames = 0; span = 0; }

        private void OnDisable()
        {
            if (sun != null) (pipeline.renderScale, pipeline.msaaSampleCount, pipeline.mainLightShadowmapResolution) = (originalScale, originalEdges, originalShadows); // the asset is shared with the editor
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
                Show(look);
                return;
            }
            // A pause, a loading hitch or a window in the background says nothing about the computer.
            if (settled || Time.unscaledDeltaTime > 1 || !Application.isFocused) { Forget(); late = calm = 0; return; }
            frames++;
            span += Time.unscaledDeltaTime;
            if (span < 0.8f) return;
            var frame = span / frames;
            Forget();
            late = frame > Slow ? late + 1 : 0;
            calm = frame < Fast ? calm + 1 : 0;
            if (late >= 2) Lighter(frame);
            else if (!Busy && calm >= 4)
            {
                calm = 0;
                before = 0;
                if (PlayerPrefs.GetInt(Key, -1) != look) PlayerPrefs.SetInt(Key, look); // it copes with this one, so start here next time
                if (look > best) Show(look - 1);
            }
        }

        private void Lighter(float frame)
        {
            if (before == 0) { before = frame; from = look; }
            if (look < looks.Length - 1)
            {
                best = look + 1; // this one is too much for the computer, so do not come back to it
                Show(look + (frame > Slow * 2 ? 2 : 1));
                PlayerPrefs.SetInt(Key, look);
            }
            else
            {
                // Nothing gained: a battery saver or a busy computer is holding it back, so give the picture back.
                settled = true;
                if (look > from && frame > before * 0.85f) { Show(from); PlayerPrefs.DeleteKey(Key); }
            }
        }
    }
}
