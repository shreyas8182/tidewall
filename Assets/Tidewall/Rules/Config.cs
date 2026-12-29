namespace Tidewall.Rules
{
    public readonly struct Range
    {
        public readonly double Min, Max;
        public Range(double min, double max) { Min = min; Max = max; }
    }

    public readonly struct RivalStats
    {
        public readonly double Aim, Linger;
        public readonly int Health;
        public RivalStats(double aim, double linger, int health) { Aim = aim; Linger = linger; Health = health; }
    }

    /// <summary>One step of the difficulty ramp. Weights pick the next rival's type.</summary>
    public sealed class Phase
    {
        public double From;
        public int Active;
        public Range Hide;
        public double Rookie, Sharpshooter, Shield;
    }

    /// <summary>Every tunable rule number. Times are seconds, distances are metres.</summary>
    public static class Config
    {
        public const double Step = 1.0 / 120;

        public static class Timing { public const double Duration = 90, Countdown = 3, FinalPhase = 10; }

        public static class Player
        {
            public const int Health = 5, Ammo = 8;
            public const double PeekTime = 0.18, DuckTime = 0.12, ReloadTime = 1.0, FireInterval = 0.14;
            /// <summary>No rival shot can land until this long after the player starts to peek.</summary>
            public const double PeekGrace = 0.35;
            /// <summary>Peek amount above which a shot can reach the player.</summary>
            public const double ExposedAt = 0.35;
        }

        public static class Score
        {
            public const int Body = 100, Head = 200, Risk = 50, HealthBonus = 100, GoldBoat = 500, FerryFlag = 200;
            public const double ComboStep = 0.25, ComboMax = 3;
        }

        public static class Rivals
        {
            public const int Spots = 3, MaxAiming = 2;
            public const double RiseTime = 0.38, FireTime = 0.12, DuckTime = 0.3, DownTime = 0.9;
            public static readonly Range Respawn = new Range(1.0, 2.0), FirstHide = new Range(0.3, 1.1);
            private static readonly RivalStats Rookie = new RivalStats(1.4, 0.9, 1);
            private static readonly RivalStats Sharpshooter = new RivalStats(0.8, 0.12, 1);
            private static readonly RivalStats Shield = new RivalStats(1.4, 0.8, 2);

            public static RivalStats Of(RivalType type) =>
                type == RivalType.Rookie ? Rookie : type == RivalType.Sharpshooter ? Sharpshooter : Shield;
        }

        /// <summary>The last entry whose From has passed is used.</summary>
        public static readonly Phase[] Phases =
        {
            new Phase { From = 0, Active = 2, Hide = new Range(1.1, 2.4), Rookie = 1 },
            new Phase { From = 30, Active = 3, Hide = new Range(1.0, 2.1), Rookie = 0.6, Sharpshooter = 0.4 },
            new Phase { From = 60, Active = 3, Hide = new Range(0.5, 1.2), Rookie = 0.35, Sharpshooter = 0.35, Shield = 0.3 },
        };

        public static class Boats
        {
            /// <summary>Half-width of the crossing. Boats start at one side and leave at the other.</summary>
            public const double HalfSpan = 62;
            public const double GoldEvery = 25, GoldFirst = 14, GoldJitter = 2, BargeJitter = 3, FerryTime = 60, FerryDropX = 7;
            public static readonly double[] BargeTimes = { 24, 70 };

            public static double Speed(BoatType type) => type == BoatType.Gold ? 15 : type == BoatType.Barge ? 6.5 : 8.5;
            public static double Z(BoatType type) => type == BoatType.Gold ? -52 : type == BoatType.Barge ? -40 : -30;
        }
    }
}
