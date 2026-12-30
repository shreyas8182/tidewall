namespace Tidewall.Rules
{
    /// <summary>A friend's score to beat, read from a page address. Equalling it does not beat it.</summary>
    public readonly struct Challenge
    {
        public readonly bool Active;
        public readonly int Score;

        private Challenge(bool active, int score) { Active = active; Score = score; }

        public static readonly Challenge None = new Challenge(false, 0);

        /// <summary>Reads a challenge out of a page address's query string. The address is untrusted: unless the first
        /// "beat" is 1 to 6 plain digits and above zero, there is no challenge. Never throws.</summary>
        public static Challenge From(string address)
        {
            if (string.IsNullOrEmpty(address)) return None;
            var end = address.IndexOf('#'); // a "?" after this is not part of the query
            if (end >= 0) address = address.Substring(0, end);
            var start = address.IndexOf('?');
            if (start < 0) return None;
            var query = address.Substring(start + 1);
            foreach (var pair in query.Split('&'))
            {
                var at = pair.IndexOf('=');
                if (at < 0 || pair.Substring(0, at) != "beat") continue;
                var value = pair.Substring(at + 1);
                if (value.Length < 1 || value.Length > 6) return None;
                foreach (var c in value) if (c < '0' || c > '9') return None;
                return !int.TryParse(value, out var score) || score <= 0 ? None : new Challenge(true, score);
            }
            return None;
        }

        /// <summary>A link that carries this score, built on the page's own address with its old "?" and "#" parts dropped.</summary>
        public static string LinkFor(string address, int score)
        {
            var page = address ?? "";
            var cut = page.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0) page = page.Substring(0, cut);
            return page + "?beat=" + score;
        }

        /// <summary>True when this score beats the challenge. A tie does not beat it.</summary>
        public bool Beats(int score) => Active && score > Score;

        /// <summary>How far above (positive) or below (negative or zero) the challenge this score is.</summary>
        public int Margin(int score) => score - Score;
    }
}
