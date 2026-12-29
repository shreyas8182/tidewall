using System;

namespace Tidewall.Rules
{
    /// <summary>One day's totals at the booth. A new day starts empty, and every average is 0 with no rounds.</summary>
    public readonly struct DayReport
    {
        public readonly DateTime Date;
        public readonly int RoundsFinished;
        public readonly double AverageScore;
        public readonly int BestScore;
        public readonly double AverageAccuracy;
        public readonly int RoundsMetBoss;
        public readonly int BossWinsCaptain;
        public readonly int BossWinsTnt;

        public DayReport(DateTime date, int roundsFinished, double averageScore, int bestScore, double averageAccuracy, int roundsMetBoss, int bossWinsCaptain, int bossWinsTnt)
        {
            Date = date.Date;
            RoundsFinished = roundsFinished;
            AverageScore = averageScore;
            BestScore = bestScore;
            AverageAccuracy = averageAccuracy;
            RoundsMetBoss = roundsMetBoss;
            BossWinsCaptain = bossWinsCaptain;
            BossWinsTnt = bossWinsTnt;
        }

        /// <summary>This report if it is still today's, or an empty one for a day that has not been recorded yet.</summary>
        public DayReport For(DateTime today) => Date == today.Date ? this : new DayReport(today, 0, 0, 0, 0, 0, 0, 0);

        /// <summary>Adds one finished round to today's totals. metBoss is whether the gunboat came in; bossWon and byTnt only matter when it did.</summary>
        public DayReport Record(DateTime today, int score, double accuracy, bool metBoss, bool bossWon, bool byTnt)
        {
            var was = For(today);
            var rounds = was.RoundsFinished + 1;
            return new DayReport(
                today,
                rounds,
                was.AverageScore + (score - was.AverageScore) / rounds,
                Math.Max(was.BestScore, score),
                was.AverageAccuracy + (accuracy - was.AverageAccuracy) / rounds,
                was.RoundsMetBoss + (metBoss ? 1 : 0),
                was.BossWinsCaptain + (metBoss && bossWon && !byTnt ? 1 : 0),
                was.BossWinsTnt + (metBoss && bossWon && byTnt ? 1 : 0));
        }
    }
}
