using System;

namespace Tidewall.Rules
{
    public sealed class Scoring
    {
        public int Score { get; private set; }
        public int Streak { get; private set; }
        public int BestStreak { get; private set; }
        public int Shots { get; internal set; }
        public int Hits { get; private set; }
        public int Headshots { get; private set; }
        public int HealthBonus { get; private set; }
        public int RivalsOut { get; internal set; }
        /// <summary>Timed hits: from when a rival could be seen to the first shot that landed.</summary>
        public int Reactions { get; private set; }
        public double BestReaction { get; private set; }
        public double AverageReaction => Reactions == 0 ? 0 : reactionTotal / Reactions;
        private double reactionTotal;

        public double Multiplier => Math.Min(Config.Score.ComboMax, 1 + Streak * Config.Score.ComboStep);
        public double Accuracy => Shots == 0 ? 0 : (double)Hits / Shots;

        /// <summary>Points for a rival hit. The multiplier applies to the hit; the risk bonus is a flat extra.</summary>
        public int RivalHit(HitZone zone, bool risk)
        {
            var head = zone == HitZone.Head;
            var worth = head ? Config.Score.Head : Config.Score.Body;
            if (head) Headshots++;
            return Flat((int)Math.Floor(worth * Multiplier + 0.5) + (risk ? Config.Score.Risk : 0));
        }

        /// <summary>Nobody reacts faster than this. A quicker hit was already on its way, and would be an unbeatable record.</summary>
        public const double FastestHuman = 0.1;

        public void React(double seconds)
        {
            if (seconds < FastestHuman) return;
            BestReaction = Reactions == 0 ? seconds : Math.Min(BestReaction, seconds);
            Reactions++;
            reactionTotal += seconds;
        }

        /// <summary>Points for damage to the boss, with the multiplier.</summary>
        public int BossHit(int damage, bool head)
        {
            if (head) Headshots++;
            return Flat((int)Math.Floor(damage * Config.Score.BossDamage * Multiplier + 0.5));
        }

        public int Flat(int points)
        {
            Score += points;
            return points;
        }

        /// <summary>Call once per shot that connected, after its points are added.</summary>
        public void ExtendCombo()
        {
            Hits++;
            Streak++;
            BestStreak = Math.Max(BestStreak, Streak);
        }

        /// <summary>Returns the multiplier that was lost.</summary>
        public double ResetCombo()
        {
            var lost = Multiplier;
            Streak = 0;
            return lost;
        }

        public void Survive(int health)
        {
            HealthBonus = health * Config.Score.HealthBonus;
            Flat(HealthBonus);
        }
    }
}
