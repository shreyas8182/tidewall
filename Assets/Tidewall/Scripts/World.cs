using Tidewall.Rules;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Where things are. The player looks along +Z; the rules' boats use the web version's -Z, so flip them here.</summary>
    public static class World
    {
        /// <summary>Where the player stands at each of the three walls.</summary>
        public static readonly Vector3[] Base = { Vector3.zero, new Vector3(4.8f, 0, 0.4f), new Vector3(-4.8f, 0, 0.4f) };
        /// <summary>Rival cover for each wall. The fourth spot is the ferry's.</summary>
        private static readonly Vector3[,] Spots =
        {
            { new Vector3(-3.7f, 0, 7.6f), new Vector3(0.35f, 0, 10.8f), new Vector3(3.9f, 0, 8.5f), new Vector3(6.9f, 0, 11.6f) },
            { new Vector3(0.35f, 0, 10.8f), new Vector3(3.9f, 0, 8.5f), new Vector3(8.2f, 0, 9.4f), new Vector3(6.9f, 0, 11.6f) },
            { new Vector3(-6.6f, 0, 10.6f), new Vector3(-3.7f, 0, 7.6f), new Vector3(0.35f, 0, 10.8f), new Vector3(-1.2f, 0, 11.4f) },
        };
        /// <summary>Spots with a sandbag wall in front instead of one of the pier's crates.</summary>
        public static readonly Vector3[] Barricades = { new Vector3(8.2f, 0, 8.72f), new Vector3(-6.6f, 0, 9.85f), new Vector3(-1.2f, 0, 10.7f), new Vector3(-7.3f, 0, 6.75f) };
        /// <summary>Where the teammate fights from once backup comes, and where they run in from.</summary>
        public static readonly Vector3 Ally = new Vector3(-7.3f, 0, 6.0f), AllyFrom = new Vector3(-9.3f, 0, 0.4f);
        /// <summary>The mounted gun, measured from the last wall.</summary>
        public static readonly Vector3 Turret = new Vector3(-0.42f, 1.30f, 0.60f);
        public static Vector3 Spot(int stage, int spot) => Spots[stage, spot];
        public const float PierEnd = 14.2f, PierHalfWidth = 13, Water = -1.7f;
        public const float SunBearing = 0.36f, SunHeight = 0.2f, SunsetHeight = 0.075f;

        public static readonly Color Player = Hex(0x14d2dc), Barrel = Hex(0xff2f8a);
        public static Color Paint(RivalType type) => type == RivalType.Rookie ? Hex(0xff8a1f) : type == RivalType.Sharpshooter ? Hex(0xb45cff) : Hex(0xff3b30);
        public static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>Frame-rate independent smoothing factor.</summary>
        public static float Damp(float rate, float dt) => 1 - Mathf.Exp(-rate * dt);
    }
}
