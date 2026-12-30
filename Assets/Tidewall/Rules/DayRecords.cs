using System;

namespace Tidewall.Rules
{
    /// <summary>Which of today's three records a round broke.</summary>
    public readonly struct BrokenRecords
    {
        public readonly bool Reaction, Accuracy, Combo;
        public BrokenRecords(bool reaction, bool accuracy, bool combo) { Reaction = reaction; Accuracy = accuracy; Combo = combo; }
        public bool Any => Reaction || Accuracy || Combo;
    }

    /// <summary>The three skill records of the day: fastest reaction, best accuracy and longest combo. A new day starts empty, and a tie does not break a record.</summary>
    public readonly struct DayRecords
    {
        private const int MinShotsForAccuracy = 12, MinCombo = 2;

        public readonly DateTime Date;
        /// <summary>Seconds. PositiveInfinity when nobody has a timed reaction yet today.</summary>
        public readonly double FastestReaction;
        public readonly double BestAccuracy;
        public readonly int LongestCombo;

        /// <summary>False for PositiveInfinity (the usual "none yet") and for 0 (a freshly defaulted struct).</summary>
        public bool HasReaction => FastestReaction > 0 && !double.IsPositiveInfinity(FastestReaction);
        public bool HasAccuracy => BestAccuracy > 0;
        public bool HasCombo => LongestCombo > 0;

        public DayRecords(DateTime date, double fastestReaction, double bestAccuracy, int longestCombo)
        {
            Date = date.Date;
            FastestReaction = fastestReaction;
            BestAccuracy = bestAccuracy;
            LongestCombo = longestCombo;
        }

        /// <summary>These records if they are still today's, or empty ones for a day that has not been recorded yet.</summary>
        public DayRecords For(DateTime today) => Date == today.Date ? this : new DayRecords(today, double.PositiveInfinity, 0, 0);

        /// <summary>Which records this round would break. reactionsTimed and shots are this round's own counts, not the day's.</summary>
        public BrokenRecords Breaks(DateTime today, int shots, double accuracy, int reactionsTimed, double bestReaction, int bestStreak)
        {
            var was = For(today);
            return new BrokenRecords(
                reactionsTimed >= 1 && bestReaction < was.FastestReaction,
                shots >= MinShotsForAccuracy && accuracy > was.BestAccuracy,
                bestStreak >= MinCombo && bestStreak > was.LongestCombo);
        }

        /// <summary>Returns today's records after this round.</summary>
        public DayRecords Record(DateTime today, int shots, double accuracy, int reactionsTimed, double bestReaction, int bestStreak)
        {
            var was = For(today);
            var broke = Breaks(today, shots, accuracy, reactionsTimed, bestReaction, bestStreak);
            return new DayRecords(
                today,
                broke.Reaction ? bestReaction : was.FastestReaction,
                broke.Accuracy ? accuracy : was.BestAccuracy,
                broke.Combo ? bestStreak : was.LongestCombo);
        }
    }
}
