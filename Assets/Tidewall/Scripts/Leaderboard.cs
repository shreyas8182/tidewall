using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Top ten scores, kept on this computer.</summary>
    public sealed class Leaderboard
    {
        public const int Size = 10;
        private const string Key = "tidewall.scores";

        [Serializable] public struct Entry { public string initials; public int score; }
        [Serializable] private sealed class Saved { public List<Entry> entries = new List<Entry>(); }

        private Saved saved = new Saved();
        public IReadOnlyList<Entry> Entries => saved.entries;

        public Leaderboard()
        {
            try { saved = JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(Key, "{}")) ?? new Saved(); }
            catch (ArgumentException) { saved = new Saved(); }
        }

        public bool Qualifies(int score) => score > 0 && (saved.entries.Count < Size || score > saved.entries[saved.entries.Count - 1].score);

        /// <summary>Returns the rank from 1, or 0 if the score did not make the board.</summary>
        public int Add(string initials, int score)
        {
            if (!Qualifies(score)) return 0;
            var at = saved.entries.FindIndex(e => score > e.score);
            if (at < 0) at = saved.entries.Count;
            saved.entries.Insert(at, new Entry { initials = Clean(initials), score = score });
            if (saved.entries.Count > Size) saved.entries.RemoveRange(Size, saved.entries.Count - Size);
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(saved));
            PlayerPrefs.Save();
            return at + 1;
        }

        public static string Clean(string text) => new string((text ?? "").ToUpperInvariant().Where(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9').Take(3).ToArray());
    }
}
