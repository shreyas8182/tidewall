namespace Tidewall.Rules
{
    /// <summary>The numbers Coach needs from a finished round. Kept apart from Round so a case is just a few field values.</summary>
    public struct RoundSummary
    {
        public bool Survived;
        /// <summary>Hits the player took.</summary>
        public int HitsTaken;
        public int Shots, Hits, Headshots;
        /// <summary>Timed reactions: from when a rival could be seen to the first shot that landed.</summary>
        public int Reactions;
        public double AverageReaction;
        /// <summary>Whether the gunboat came in at all.</summary>
        public bool MetBoss;
        /// <summary>Only meaningful when MetBoss is true.</summary>
        public bool CaptainBeaten, ShipBlown;
        public bool GrenadesUnused, WipesUnused;

        public double Accuracy => Shots == 0 ? 0 : (double)Hits / Shots;
    }

    /// <summary>Picks the one tip that would have helped a finished round most. Friendly, short, never a blame.</summary>
    public static class Coach
    {
        private const int ManyHitsTaken = 3, MinShotsForAccuracy = 5, MinHitsForHeadshots = 3;
        private const double LowAccuracy = 0.3, SlowReaction = 1.0;

        public static string Tip(RoundSummary r)
        {
            if (!r.Survived) return "Let go of Space sooner to duck behind cover.";
            if (r.HitsTaken >= ManyHitsTaken) return "Watch for the flash, then let go of Space.";
            if (r.Shots == 0) return "Hold Space to peek, then click to shoot.";
            if (r.Shots >= MinShotsForAccuracy && r.Accuracy < LowAccuracy) return "Take your time aiming so more shots land.";
            if (r.Hits >= MinHitsForHeadshots && r.Headshots == 0) return "Aim a little higher. One headshot stops most rivals.";
            if (r.Reactions > 0 && r.AverageReaction > SlowReaction) return "Shoot the moment a rival appears. Do not wait.";
            if (r.MetBoss && !r.CaptainBeaten) return "Aim for the captain's head. Headshots do more damage.";
            if (r.MetBoss && r.CaptainBeaten && !r.ShipBlown) return "Throw a grenade (G) to blow the TNT instantly.";
            if (r.GrenadesUnused) return "Try a grenade (G). It reaches rivals behind cover.";
            if (r.WipesUnused && r.HitsTaken > 0) return "After a hit, duck and press Q to wipe clean."; // does nothing at full health
            return "Great round! Keep that up for an even higher score.";
        }
    }
}
