using System;

namespace Tidewall.Rules
{
    /// <summary>Grades a finished round from S to D on how it was played, not just on points.</summary>
    public readonly struct Rank
    {
        public readonly string Letter, Title;
        /// <summary>0 to 100.</summary>
        public readonly double Grade;

        private Rank(string letter, string title, double grade) { Letter = letter; Title = title; Grade = grade; }

        public static Rank Of(Round r)
        {
            var s = r.Scoring;
            double Share(double value, double full) => Math.Max(0, Math.Min(1, value / full));
            var grade = 30 * Share(s.Accuracy, 0.65) * Share(s.Shots, 12)
                + 15 * Share(s.Hits == 0 ? 0 : (double)s.Headshots / s.Hits, 0.45)
                + 20 * (s.Reactions == 0 ? 0 : Share(1.7 - s.AverageReaction, 1))
                + 20 * Share(r.Player.Health, Config.Player.Health)
                + (r.Boss == null ? 0 : 10 * (1 - (double)r.Boss.Health / Config.Boss.Health) + (r.Boss.Blown ? 5 : 0));
            return grade >= 85 ? new Rank("S", "Tidewall legend", grade) : grade >= 68 ? new Rank("A", "Ace", grade)
                : grade >= 50 ? new Rank("B", "Marksman", grade) : grade >= 30 ? new Rank("C", "Deckhand", grade) : new Rank("D", "Recruit", grade);
        }
    }
}
