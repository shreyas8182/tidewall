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
        }

        private Saved saved = new Saved();
        private DailyBest daily;
        public IReadOnlyList<Entry> Entries => saved.entries;

        /// <summary>Today's champion, or an empty one if no score has been saved yet today.</summary>
        public DailyBest Daily => daily.For(DateTime.Now.Date);

        public Leaderboard()
        {
            try { saved = JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(Key, "{}")) ?? new Saved(); }
            catch (ArgumentException) { saved = new Saved(); }
            var date = DateTime.TryParseExact(saved.dailyDate, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : DateTime.MinValue;
            daily = new DailyBest(date, saved.dailyInitials, saved.dailyScore);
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
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(saved));
            PlayerPrefs.Save();
            return rank;
        }

        public static string Clean(string text) => new string((text ?? "").ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9').Take(3).ToArray());
    }
}
