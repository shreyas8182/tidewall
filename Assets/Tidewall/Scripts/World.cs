using Tidewall.Rules;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Where things are. The player looks along +Z; the rules' boats use the web version's -Z, so flip them here.</summary>
    public static class World
    {
        public static readonly Vector3[] Cover = { new Vector3(-3.7f, 0, 7.6f), new Vector3(0.35f, 0, 10.8f), new Vector3(3.9f, 0, 8.5f), new Vector3(6.9f, 0, 11.6f) };
        public const float PierEnd = 14.2f, PierHalfWidth = 13, Water = -1.7f;
        public const float SunBearing = 0.36f, SunHeight = 0.2f, SunsetHeight = 0.075f;

        public static readonly Color Player = Hex(0x14d2dc), Barrel = Hex(0xff2f8a);
        public static Color Paint(RivalType type) => type == RivalType.Rookie ? Hex(0xff8a1f) : type == RivalType.Sharpshooter ? Hex(0xb45cff) : Hex(0xff3b30);
        public static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>Frame-rate independent smoothing factor.</summary>
        public static float Damp(float rate, float dt) => 1 - Mathf.Exp(-rate * dt);
    }
}
