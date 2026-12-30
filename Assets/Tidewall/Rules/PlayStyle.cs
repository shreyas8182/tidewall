using System;

namespace Tidewall.Rules
{
    /// <summary>One of the three numbered skills PlayStyle reports. Unknown carries no number: never shown as 0.</summary>
    public readonly struct Skill
    {
        public readonly bool Known;
        public readonly int Value;

        public Skill(int value) { Known = true; Value = value; }

        public static readonly Skill Unknown = default;
    }

    /// <summary>Turns a finished round's numbers into three skills and a play style, the way esports teams talk about roles.</summary>
    public readonly struct PlayStyle
    {
        /// <summary>Fewer shots than this and Aim and Nerve are unknown. Nerve needs it too, so hiding the whole round never reads as nerve.</summary>
        private const int MinShotsForSkill = 8;
        /// <summary>Full marks at the same accuracy and headshot share as in Rank.cs.</summary>
        private const double AimAccuracyFull = 0.65, AimHeadshotShareFull = 0.45;
        /// <summary>Seconds, on average. Full marks have to be within human reach, or nobody would ever be an Entry.</summary>
        private const double SlowReaction = 1.7, QuickReaction = 0.5;
        /// <summary>Hits taken at or above this and the Nerve hits-taken share bottoms out.</summary>
        private const int NerveMaxHits = 4;

        public readonly Skill Aim, Speed, Nerve;
        public readonly string Name, Line;

        private PlayStyle(Skill aim, Skill speed, Skill nerve, string name, string line)
        {
            Aim = aim; Speed = speed; Nerve = nerve; Name = name; Line = line;
        }

        private static double Share(double value, double full) => full <= 0 ? 0 : Math.Max(0, Math.Min(1, value / full));
        private static int ToScore(double share) => (int)Math.Round(Share(share, 1) * 100);

        public static PlayStyle Of(RoundSummary r)
        {
            var known = r.Shots >= MinShotsForSkill;
            var aim = known ? new Skill(ToScore(0.8 * Share(r.Accuracy, AimAccuracyFull)
                + 0.2 * Share(r.Hits == 0 ? 0 : (double)r.Headshots / r.Hits, AimHeadshotShareFull))) : Skill.Unknown;
            var speed = r.Reactions > 0 ? new Skill(ToScore(Share(SlowReaction - r.AverageReaction, SlowReaction - QuickReaction))) : Skill.Unknown;
            var nerve = known ? new Skill(ToScore(0.5 * (r.Survived ? 1 : 0) + 0.5 * Share(NerveMaxHits - r.HitsTaken, NerveMaxHits))) : Skill.Unknown;

            var (name, line) = NameAndLine(aim, speed, nerve);
            return new PlayStyle(aim, speed, nerve, name, line);
        }

        private static (string, string) NameAndLine(Skill aim, Skill speed, Skill nerve)
        {
            if (!aim.Known || !speed.Known || !nerve.Known) return ("Still warming up", "Play a bit more to see your style.");
            var highest = Math.Max(aim.Value, Math.Max(speed.Value, nerve.Value));
            var lowest = Math.Min(aim.Value, Math.Min(speed.Value, nerve.Value));
            if (lowest >= 50 && highest - lowest <= 10) return ("All-rounder", "Strong in every part of the game.");
            // A tie goes to Aim, then Speed, then Nerve, so the same round always gives the same style.
            if (aim.Value >= speed.Value && aim.Value >= nerve.Value) return ("Sniper", "Patient aim, precise hits.");
            return speed.Value >= nerve.Value ? ("Entry", "First to shoot, first to score.") : ("Anchor", "Steady under fire, holds the line.");
        }
    }
}
