using System;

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
        /// <summary>Stretches how long rivals aim before they fire.</summary>
        public double AimScale = 1;
        public double Rookie, Sharpshooter, Shield;
    }

    /// <summary>Every tunable rule number. Times are seconds, distances are metres.</summary>
    public static class Config
    {
        public const double Step = 1.0 / 120;

        public static class Timing { public const double Duration = 90, Countdown = 3, FinalPhase = 10, HitPenalty = 2; }

        public static class Player
        {
            public const int Health = 5, Ammo = 8;
            public const double PeekTime = 0.18, DuckTime = 0.12, ReloadTime = 1.0, FireInterval = 0.14;
            /// <summary>No rival shot can land until this long after the player starts to peek.</summary>
            public const double PeekGrace = 0.35;
            /// <summary>Peek amount above which a shot can reach the player.</summary>
            public const double ExposedAt = 0.35;
            /// <summary>After a hit, rivals hold their fire this long, so two cannot land at once.</summary>
            public const double Mercy = 1.1;
            public const int Grenades = 2, MaxGrenades = 3, Wipes = 1, WipeHealth = 2;
            public const double WipeTime = 1.2, ThrowInterval = 0.9;
            /// <summary>Rolling to the next wall. Nobody can be hit on the way.</summary>
            private static readonly double[] MoveTimes = { 2.1, 2.9 };
            /// <summary>The run to the second wall is short. The one to the third is twice as far.</summary>
            public static double MoveTime(int phase) => MoveTimes[Math.Min(phase, MoveTimes.Length) - 1];
            /// <summary>Health regained by reaching the next wall.</summary>
            public const int RunHealth = 2;
        }

        public static class Boss
        {
            /// <summary>It comes in when this much is left on the clock.</summary>
            public const double At = 25;
            /// <summary>Set against the turret, which gets off about nine paintballs a second once cooling is counted.</summary>
            public const int Health = 120, HullDamage = 1, BodyDamage = 3, HeadDamage = 4, GrenadeDamage = 12;
            public const double ArriveTime = 3, StartX = -34, MiddleX = -1.5, Weave = 4.5, WeaveRate = 0.55;
            public const double Charge = 1.5, BurstTime = 1.1, Rest = 1.7, ShotEvery = 0.09;
            /// <summary>Hits on the TNT to light its fuse, what a grenade counts for, and how long the fuse burns. It ignores the boat's health.</summary>
            public const int TntHits = 40, TntGrenade = 20;
            public const double FuseTime = 1.0;
            public const double AngryAt = 0.4, AngryCharge = 1.1, AngryRest = 1.1;
            /// <summary>Rivals on the pier while it is there.</summary>
            public const int Escort = 1;
        }

        /// <summary>The mounted gun at the last wall. It never runs dry, but it overheats.</summary>
        public static class Turret
        {
            public const double Interval = 0.075, Heat = 0.022, CoolAfter = 0.2, Cool = 0.45, CoolDucked = 0.9;
            /// <summary>Once overheated, it locks until it has cooled to this.</summary>
            public const double Ready = 0.35;
        }

        /// <summary>The teammate who joins at the last wall, where the sharpshooters are thickest.</summary>
        public static class Backup
        {
            public const int Stage = 2;
            public const double First = 2.2, Every = 2.8;
            /// <summary>A rival must have been aiming for this share of its time, so the player gets the first chance.</summary>
            public const double Waits = 0.3;
        }

        public static class Score
        {
            public const int Body = 100, Head = 200, Risk = 50, HealthBonus = 100, GoldBoat = 500, FerryFlag = 200, BossDamage = 8, BossDown = 1500, BossBlown = 1000, Assist = 50;
            public const double ComboStep = 0.25, ComboMax = 3;
        }

        public static class Rivals
        {
            public const int Spots = 3, MaxAiming = 2, HeadDamage = 2;
            /// <summary>Only one rival aims at a time until this long into the round.</summary>
            public const double EaseIn = 10;
            /// <summary>With this little health left, rivals who come in aim this much slower, so a beginner still gets to meet the boss.</summary>
            public const int HurtAt = 2;
            public const double HurtScale = 1.6;
            /// <summary>A wounded rival loses this much of its aim.</summary>
            public const double Flinch = 0.5;
            public const double RiseTime = 0.38, FireTime = 0.12, DuckTime = 0.3, DownTime = 0.9;
            public static readonly Range Respawn = new Range(1.0, 2.0), FirstHide = new Range(0.3, 1.1);
            private static readonly RivalStats Rookie = new RivalStats(1.4, 0.9, 2);
            private static readonly RivalStats Sharpshooter = new RivalStats(0.8, 0.12, 1);
            private static readonly RivalStats Shield = new RivalStats(1.4, 0.8, 4);

            public static RivalStats Of(RivalType type) =>
                type == RivalType.Rookie ? Rookie : type == RivalType.Sharpshooter ? Sharpshooter : Shield;
        }

        /// <summary>The last entry whose From has passed is used.</summary>
        public static readonly Phase[] Phases =
        {
            new Phase { From = 0, Active = 2, Hide = new Range(1.1, 2.4), AimScale = 1.6, Rookie = 1 },
            new Phase { From = 30, Active = 3, Hide = new Range(1.0, 2.1), AimScale = 1.15, Rookie = 0.6, Sharpshooter = 0.4 },
            new Phase { From = 60, Active = 3, Hide = new Range(0.6, 1.4), AimScale = 1.2, Rookie = 0.35, Sharpshooter = 0.35, Shield = 0.3 },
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
