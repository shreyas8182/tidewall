using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Tidewall.Rules;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Top ten scores, kept on this computer, with today's champion next to them.</summary>
    public sealed class Leaderboard
    {
        public const int Size = 10;
        private const string Key = "tidewall.scores";
        private const string DateFormat = "yyyy-MM-dd";

        [Serializable] public struct Entry { public string initials; public int score; }
        [Serializable] private sealed class Saved
        {
            public List<Entry> entries = new List<Entry>();
            public string dailyDate = "";
            public string dailyInitials = "";
            public int dailyScore;
            public string reportDate = "";
            public int reportRounds;
            public double reportAverageScore;
            public int reportBestScore;
            public double reportAverageAccuracy;
            public int reportRoundsMetBoss;
            public int reportBossWinsCaptain;
            public int reportBossWinsTnt;
            public string recordsDate = "";
            /// <summary>0 means no reaction record yet; DayRecords uses PositiveInfinity for that, which JsonUtility cannot round-trip.</summary>
            public double recordsReaction;
            public double recordsAccuracy;
            public int recordsCombo;
        }

        private Saved saved = new Saved();
        private DailyBest daily;
        private DayReport report;
        private DayRecords records;
        public IReadOnlyList<Entry> Entries => saved.entries;

        /// <summary>Today's champion, or an empty one if no score has been saved yet today.</summary>
        public DailyBest Daily => daily.For(DateTime.Now.Date);

        /// <summary>Today's booth totals, or an empty one if no round has finished yet today.</summary>
        public DayReport Report => report.For(DateTime.Now.Date);

        /// <summary>Today's skill records, or empty ones if no round has finished yet today.</summary>
        public DayRecords Records => records.For(DateTime.Now.Date);

        private static DateTime ParseDate(string text) => DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : DateTime.MinValue;

        public Leaderboard()
        {
            try { saved = JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(Key, "{}")) ?? new Saved(); }
            catch (ArgumentException) { saved = new Saved(); }
            daily = new DailyBest(ParseDate(saved.dailyDate), saved.dailyInitials, saved.dailyScore);
            report = new DayReport(ParseDate(saved.reportDate), saved.reportRounds, saved.reportAverageScore, saved.reportBestScore,
                saved.reportAverageAccuracy, saved.reportRoundsMetBoss, saved.reportBossWinsCaptain, saved.reportBossWinsTnt);
            records = new DayRecords(ParseDate(saved.recordsDate), saved.recordsReaction > 0 ? saved.recordsReaction : double.PositiveInfinity,
                saved.recordsAccuracy, saved.recordsCombo);
        }

        public bool Qualifies(int score) => score > 0 && (saved.entries.Count < Size || score > saved.entries[saved.entries.Count - 1].score);

        /// <summary>True when this score would become today's new champion.</summary>
        public bool DailyBeats(int score) => daily.Beats(DateTime.Now.Date, score);

        /// <summary>Saves a score that reaches the top ten, beats today's champion, or both. Returns the top-ten rank from 1, or 0 if it did not make the board.</summary>
        public int Add(string initials, int score)
        {
            var clean = Clean(initials);
            var rank = 0;
            if (Qualifies(score))
            {
                var at = saved.entries.FindIndex(e => score > e.score);
                if (at < 0) at = saved.entries.Count;
                saved.entries.Insert(at, new Entry { initials = clean, score = score });
                if (saved.entries.Count > Size) saved.entries.RemoveRange(Size, saved.entries.Count - Size);
                rank = at + 1;
            }
            daily = daily.Record(DateTime.Now.Date, clean, score);
            saved.dailyDate = daily.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
            saved.dailyInitials = daily.Initials;
            saved.dailyScore = daily.Score;
            Persist();
            return rank;
        }

        /// <summary>Adds one finished round to today's booth totals. metBoss is whether the gunboat came in; bossWon and byTnt only matter when it did.</summary>
        public void AddRound(int score, double accuracy, bool metBoss, bool bossWon, bool byTnt)
        {
            report = report.Record(DateTime.Now.Date, score, accuracy, metBoss, bossWon, byTnt);
            saved.reportDate = report.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
            saved.reportRounds = report.RoundsFinished;
            saved.reportAverageScore = report.AverageScore;
            saved.reportBestScore = report.BestScore;
            saved.reportAverageAccuracy = report.AverageAccuracy;
            saved.reportRoundsMetBoss = report.RoundsMetBoss;
            saved.reportBossWinsCaptain = report.BossWinsCaptain;
            saved.reportBossWinsTnt = report.BossWinsTnt;
            Persist();
        }

        /// <summary>Which of today's three records this round's numbers would break.</summary>
        public BrokenRecords RecordsBeaten(int shots, double accuracy, int reactionsTimed, double bestReaction, int bestStreak) =>
            records.Breaks(DateTime.Now.Date, shots, accuracy, reactionsTimed, bestReaction, bestStreak);

        /// <summary>Saves this round's numbers against today's records.</summary>
        public void AddRecords(int shots, double accuracy, int reactionsTimed, double bestReaction, int bestStreak)
        {
            records = records.Record(DateTime.Now.Date, shots, accuracy, reactionsTimed, bestReaction, bestStreak);
            saved.recordsDate = records.Date.ToString(DateFormat, CultureInfo.InvariantCulture);
            saved.recordsReaction = records.HasReaction ? records.FastestReaction : 0;
            saved.recordsAccuracy = records.BestAccuracy;
            saved.recordsCombo = records.LongestCombo;
            Persist();
        }

        private void Persist()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(saved));
            PlayerPrefs.Save();
        }

        public static string Clean(string text) => new string((text ?? "").ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9').Take(3).ToArray());
    }
}
