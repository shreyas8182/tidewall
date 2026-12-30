using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Sun, sky, haze and ambient light, from golden hour (0) to sunset (1).</summary>
    [ExecuteAlways]
    public sealed class SkyLight : MonoBehaviour
    {
        public Light sun;
        public Material lamps;
        public ReflectionProbe probe;
        [Range(0, 1)] public float dusk;

        private float current = -1;
        private Texture2D noise;
        private static readonly int SunId = Shader.PropertyToID("_TwSunDirection"), DuskId = Shader.PropertyToID("_TwDusk"),
            PierId = Shader.PropertyToID("_TwPier"), Emission = Shader.PropertyToID("_EmissionColor"), FillId = Shader.PropertyToID("_TwFill");

        private void OnEnable()
        {
            current = -1;
            MakeNoise();
            Update();
            if (Application.isPlaying && probe != null) probe.RenderProbe();
        }

        private void OnDisable() { if (noise != null) DestroyImmediate(noise); }

        /// <summary>The random values behind the clouds, camouflage, dirt and puddles.</summary>
        private void MakeNoise()
        {
            const int size = 256;
            if (noise == null) noise = new Texture2D(size, size, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var random = new System.Random(7);
            var values = new ushort[size * size];
            for (var i = 0; i < values.Length; i++) values[i] = Mathf.FloatToHalf((float)random.NextDouble());
            noise.SetPixelData(values, 0);
            noise.Apply(false, false);
            Shader.SetGlobalTexture("_TwNoiseMap", noise);
        }

        private void Update()
        {
            if (Mathf.Abs(dusk - current) < 0.002f || sun == null) return;
            current = dusk;
            var h = Mathf.Lerp(World.SunHeight, World.SunsetHeight, dusk);
            var direction = new Vector3(Mathf.Sin(World.SunBearing) * Mathf.Cos(h), Mathf.Sin(h), Mathf.Cos(World.SunBearing) * Mathf.Cos(h));
            Shader.SetGlobalVector(SunId, direction);
            Shader.SetGlobalFloat(DuskId, dusk);
            Shader.SetGlobalVector(PierId, new Vector4(World.PierHalfWidth, World.PierEnd));

            // Shadows use a slightly higher sun so they stay readable on the deck.
            sun.transform.rotation = Quaternion.LookRotation(-new Vector3(direction.x, Mathf.Max(direction.y, 0.3f), direction.z));
            sun.color = Color.Lerp(World.Hex(0xffb86c), World.Hex(0xff6a2c), dusk);
            sun.intensity = Mathf.Lerp(3.5f, 3.1f, dusk);
            Shader.SetGlobalVector(FillId, Color.Lerp(new Color(0.78f, 0.82f, 0.90f), new Color(0.70f, 0.58f, 0.74f), dusk));
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.54f, 0.59f, 0.70f), new Color(0.46f, 0.39f, 0.56f), dusk);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.56f, 0.52f, 0.52f), new Color(0.48f, 0.35f, 0.40f), dusk);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.33f, 0.26f, 0.21f), new Color(0.26f, 0.17f, 0.17f), dusk);
            RenderSettings.fogColor = Color.Lerp(new Color(0.60f, 0.48f, 0.42f), new Color(0.50f, 0.28f, 0.27f), dusk);
            if (lamps != null) lamps.SetColor(Emission, new Color(1, 0.45f, 0.10f) * (0.8f + dusk * 5));
        }
    }
}
