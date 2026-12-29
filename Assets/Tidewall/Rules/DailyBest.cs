using System;

namespace Tidewall.Rules
{
    /// <summary>The best score set today. A new day starts empty, and a tie keeps the player who set it first.</summary>
    public readonly struct DailyBest
    {
        public readonly DateTime Date;
        public readonly string Initials;
        public readonly int Score;

        public DailyBest(DateTime date, string initials, int score) { Date = date.Date; Initials = initials ?? ""; Score = score; }

        public bool HasChampion => Score > 0;

        /// <summary>This record if it is still today's, or an empty one for a day that has not been recorded yet.</summary>
        public DailyBest For(DateTime today) => Date == today.Date ? this : new DailyBest(today, "", 0);

        /// <summary>Returns the champion after this score: unchanged if it does not beat today's best.</summary>
        public DailyBest Record(DateTime today, string initials, int score)
        {
            var current = For(today);
            return score > current.Score ? new DailyBest(today, initials, score) : current;
        }
    }
}
