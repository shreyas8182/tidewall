using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Tidewall.Editor
{
    /// <summary>Draws the small textures the game needs, so none of them have to be licensed.</summary>
    public static class Paintbox
    {
        public const string Folder = "Assets/Tidewall/Art/Textures/";

        public static void DrawAll()
        {
            for (var i = 0; i < 4; i++) Save($"splat_{i}", 256, 256, Splat(i + 1));
            Save("glint", 256, 256, (x, y) =>
            {
                float px = x - 128, py = y - 128, r = Mathf.Sqrt(px * px + py * py);
                var core = Mathf.Pow(Mathf.Clamp01(1 - r / 70), 2.2f);
                var wide = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(px) / 128), 1.6f) * Mathf.Exp(-py * py / 5);
                var tall = Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(py) / 80), 1.6f) * Mathf.Exp(-px * px / 5);
                var a = Mathf.Clamp01(core + wide + tall);
                return new Color(1, Mathf.Lerp(0.72f, 1, a), Mathf.Lerp(0.45f, 1, a * a), a);
            });
            Save("soft", 64, 64, (x, y) => new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt((x - 32) * (x - 32) + (y - 32) * (y - 32)) / 32), 1.5f)));
            // A knot of smoke or flame: lumpy at the edge, with lit tops and dark folds.
            Save("billow", 256, 256, (x, y) =>
            {
                float Lumps(float a, float b) { float s = 0, g = 0.5f; for (var o = 0; o < 5; o++) { s += g * Mathf.Abs(Mathf.PerlinNoise(a + o * 17, b + o * 9) * 2 - 1); a *= 2.05f; b *= 2.05f; g *= 0.52f; } return s; }
                float px = (x - 128) / 128, py = (y - 128) / 128, r = Mathf.Sqrt(px * px + py * py);
                float fold = Lumps(x * 0.016f + 3, y * 0.016f + 8), above = Lumps(x * 0.016f + 3, (y + 7) * 0.016f + 8);
                var a = Mathf.SmoothStep(0, 1, Mathf.Clamp01((0.98f - r - fold * 0.75f) * 2.6f));
                var light = Mathf.Clamp01(0.62f + (above - fold) * 1.9f + fold * 0.55f + py * 0.12f);
                return new Color(light, light, light, a);
            });
            Save("drop", 64, 64, (x, y) =>
            {
                float px = (x - 32) / 30, py = (y - 32) / 30, r = Mathf.Sqrt(px * px + py * py);
                var light = 0.72f + 0.28f * Mathf.Clamp01(py * 0.7f + px * 0.4f + 0.4f);
                var shine = Mathf.Clamp01(1 - ((px - 0.3f) * (px - 0.3f) + (py - 0.35f) * (py - 0.35f)) * 18);
                return new Color(light + shine, light + shine, light + shine, Mathf.Clamp01((1 - r) * 15));
            });
            Save("hazard", 256, 64, (x, y) => Mathf.Repeat(x + (64 - y) * 0.5f, 40) < 20 ? Hex(0x17181a) : Hex(0xe8b52c));
            Save("rival_flag", 340, 200, (x, y) =>
            {
                // Charcoal, with one torn orange stripe and drips.
                var edge = Mathf.Sin(x * 0.11f) * 4 + Mathf.Sin(x * 0.043f + 2) * 7;
                var drip = 34 * Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 0.052f + 0.6f)), 9);
                var band = y - (70 + x * 0.18f);
                return band < 34 + edge && band > -16 - drip - edge * 0.4f ? Hex(0xe0701c) : Hex(0x24272b);
            });
            Save("drum_label", 1024, 128, Label);
            Save("waves", 512, 512, Waves());
            Save("burlap_diff", 512, 512, (x, y) => { var h = Burlap(x, y); var s = Stain(x, y); return new Color(h * s, h * s * 0.97f, h * s * 0.92f, 1); });
            Save("burlap_nor", 512, 512, (x, y) =>
            {
                float dx = Burlap(x + 1, y) - Burlap(x - 1, y), dy = Burlap(x, y + 1) - Burlap(x, y - 1);
                var n = new Vector3(-dx * 1.6f, -dy * 1.6f, 1).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1);
            });
            AssetDatabase.Refresh();
        }

        /// <summary>Coarse over-and-under weave with uneven threads. Repeats every 512 pixels.</summary>
        private static float Burlap(float x, float y)
        {
            const float tau = Mathf.PI * 2, count = 40;
            float wobble = Mathf.Sin(y / 512 * tau * 3) * 0.12f, drift = Mathf.Sin(x / 512 * tau * 4) * 0.12f;
            float u = Mathf.Repeat(x / 512 + 1, 1) * count + wobble, v = Mathf.Repeat(y / 512 + 1, 1) * count + drift;
            float across = Mathf.Abs(Mathf.Sin(u * Mathf.PI)), along = Mathf.Abs(Mathf.Sin(v * Mathf.PI));
            var over = (Mathf.FloorToInt(u) + Mathf.FloorToInt(v)) % 2 == 0;
            var thread = over ? Mathf.Pow(across, 0.6f) * (0.7f + 0.3f * along) : Mathf.Pow(along, 0.6f) * (0.7f + 0.3f * across);
            var thick = 0.88f + 0.12f * Mathf.Sin((over ? Mathf.Floor(u) * 2.4f : Mathf.Floor(v) * 3.7f));
            return 0.28f + 0.72f * thread * thick;
        }

        private static float Stain(float x, float y)
        {
            const float tau = Mathf.PI * 2;
            float u = x / 512 * tau, v = y / 512 * tau;
            var n = Mathf.Sin(u * 2 + Mathf.Sin(v * 3) * 1.4f) * Mathf.Sin(v * 2 + Mathf.Sin(u * 2 + 1) * 1.7f) + 0.5f * Mathf.Sin(u * 5 + Mathf.Sin(v * 4 + 2) * 2) * Mathf.Sin(v * 6 + 1);
            return Mathf.Clamp(0.84f + n * 0.2f, 0.45f, 1);
        }

        private static Color Hex(int c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);

        private static void Save(string name, int w, int h, Func<float, float, Color> paint)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) pixels[y * w + x] = paint(x + 0.5f, y + 0.5f);
            t.SetPixels(pixels);
            File.WriteAllBytes(Folder + name + ".png", t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }

        private static Func<float, float, Color> Splat(int seed)
        {
            var random = new System.Random(seed * 7919);
            float R() => (float)random.NextDouble();
            // An uneven puddle, tapering streaks flung outwards, and loose specks past their tips.
            float[] wave = { R() * 6.28f, R() * 6.28f, R() * 6.28f };
            var streaks = new Vector4[22];
            var specks = new Vector3[34];
            for (var i = 0; i < streaks.Length; i++) streaks[i] = new Vector4(R() * Mathf.PI * 2, 30 + R() * R() * 32, 2.5f + R() * 4.5f, 0);
            for (var i = 0; i < specks.Length; i++)
            {
                float a = streaks[i % streaks.Length].x + (R() - 0.5f) * 0.5f, l = 36 + R() * 25;
                specks[i] = new Vector3(64 + Mathf.Cos(a) * l, 64 + Mathf.Sin(a) * l, 0.4f + R() * R() * 2.4f);
            }
            return (x, y) =>
            {
                var p = new Vector2(x, y) / 2;
                var c = p - new Vector2(64, 64);
                float angle = Mathf.Atan2(c.y, c.x), r = c.magnitude;
                var d = r - (24 + 3.5f * Mathf.Sin(angle * 3 + wave[0]) + 2.2f * Mathf.Sin(angle * 5 + wave[1]) + 1.4f * Mathf.Sin(angle * 9 + wave[2]));
                foreach (var s in streaks)
                {
                    var dir = new Vector2(Mathf.Cos(s.x), Mathf.Sin(s.x));
                    float along = Vector2.Dot(c, dir), t = Mathf.Clamp01(along / s.y), width = s.z * Mathf.Pow(1 - t, 0.7f) + 0.35f;
                    var streak = (c - dir * (t * s.y)).magnitude - width;
                    // A smooth join, so streaks grow out of the puddle.
                    var h = Mathf.Clamp01(0.5f + 0.5f * (d - streak) / 5);
                    d = Mathf.Lerp(d, streak, h) - 5 * h * (1 - h);
                }
                foreach (var s in specks) d = Mathf.Min(d, Vector2.Distance(p, s) - s.z);
                var shade = 0.9f + 0.1f * Mathf.Clamp01(-d / 9);
                return new Color(shade, shade, shade, Mathf.Clamp01(0.5f - d * 2));
            };
        }

        private static readonly string[] Letters =
        {
            "11110 10001 10001 11110 10000 10000 10000", "01110 10001 10001 11111 10001 10001 10001", "11111 00100 00100 00100 00100 00100 11111",
            "10001 11001 11001 10101 10011 10011 10001", "11111 00100 00100 00100 00100 00100 00100",
        };

        /// <summary>PAINT, stencilled four times round the drum.</summary>
        private static Color Label(float x, float y)
        {
            float u = Mathf.Repeat(x, 256) - 28, v = 128 - y - 22;
            int letter = Mathf.FloorToInt(u / 40), row = Mathf.FloorToInt(v / 12), column = Mathf.FloorToInt((u - letter * 40) / 6.6f);
            var ink = u >= 0 && letter < 5 && row >= 0 && row < 7 && column >= 0 && column < 5 && Letters[letter][row * 6 + column] == '1';
            return ink ? Hex(0xd4146a) : Hex(0xfff4e0);
        }

        /// <summary>Tiling wave normals, built from sines with whole-number frequencies so the edges always meet.</summary>
        private static Func<float, float, Color> Waves()
        {
            const float tau = Mathf.PI * 2;
            var random = new System.Random(7);
            float R() => (float)random.NextDouble();
            var waves = new Vector4[56];
            for (var i = 0; i < waves.Length; i++)
            {
                float f = 2 + Mathf.Pow(R(), 1.7f) * 34, a = R() * tau, kx = Mathf.Round(Mathf.Cos(a) * f), ky = Mathf.Round(Mathf.Sin(a) * f);
                if (kx == 0 && ky == 0) kx = 2;
                waves[i] = new Vector4(kx, ky, R() * tau, 0.5f / Mathf.Pow(Mathf.Sqrt(kx * kx + ky * ky), 1.05f));
            }
            return (x, y) =>
            {
                float dx = 0, dy = 0;
                foreach (var w in waves)
                {
                    var s = (w.x * x + w.y * y) / 512 * tau + w.z;
                    var c = Mathf.Cos(s) * Mathf.Exp(Mathf.Sin(s) * 0.7f) * w.w; // exp() sharpens the crests
                    dx += c * w.x;
                    dy += c * w.y;
                }
                var n = new Vector3(-dx * 0.16f, -dy * 0.16f, 1).normalized;
                return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1);
            };
        }
    }
}
