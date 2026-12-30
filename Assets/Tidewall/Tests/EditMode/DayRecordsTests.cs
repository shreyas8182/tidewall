using System;
using NUnit.Framework;

namespace Tidewall.Rules.Tests
{
    public class DayRecordsTests
    {
        private static readonly DateTime Today = new DateTime(2026, 1, 5);
        private static readonly DateTime Tomorrow = new DateTime(2026, 1, 6);

        [Test]
        public void ANewDayStartsEmpty()
        {
            var r = new DayRecords();
            Assert.That(r.HasReaction, Is.False);
            Assert.That(r.HasAccuracy, Is.False);
            Assert.That(r.HasCombo, Is.False);
            Assert.That(r.For(Today).HasReaction, Is.False);
        }

        [Test]
        public void TheFirstTimedReactionSetsTheRecord()
        {
            var broke = new DayRecords().Breaks(Today, shots: 0, accuracy: 0, reactionsTimed: 1, bestReaction: 0.8, bestStreak: 0);
            Assert.That(broke.Reaction, Is.True);
            var r = new DayRecords().Record(Today, 0, 0, 1, 0.8, 0);
            Assert.That(r.FastestReaction, Is.EqualTo(0.8));
        }

        [Test]
        public void ALowerReactionBeatsTheRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 1, 0.8, 0);
            var broke = r.Breaks(Today, 0, 0, 1, 0.5, 0);
            Assert.That(broke.Reaction, Is.True);
            r = r.Record(Today, 0, 0, 1, 0.5, 0);
            Assert.That(r.FastestReaction, Is.EqualTo(0.5));
        }

        [Test]
        public void AnEqualReactionDoesNotBreakTheRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 1, 0.8, 0);
            Assert.That(r.Breaks(Today, 0, 0, 1, 0.8, 0).Reaction, Is.False);
        }

        [Test]
        public void ASlowerReactionDoesNotBreakTheRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 1, 0.8, 0);
            Assert.That(r.Breaks(Today, 0, 0, 1, 1.1, 0).Reaction, Is.False);
        }

        [Test]
        public void NoTimedReactionNeverBreaksTheRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 1, 0.8, 0);
            Assert.That(r.Breaks(Today, 0, 0, 0, 0.1, 0).Reaction, Is.False);
        }

        [Test]
        public void TheFirstTwelveShotRoundSetsTheAccuracyRecord()
        {
            var r = new DayRecords().Record(Today, 12, 0.5, 0, 9, 0);
            Assert.That(r.BestAccuracy, Is.EqualTo(0.5));
        }

        [Test]
        public void AHigherAccuracyBeatsTheRecord()
        {
            var r = new DayRecords().Record(Today, 12, 0.5, 0, 9, 0);
            Assert.That(r.Breaks(Today, 12, 0.7, 0, 9, 0).Accuracy, Is.True);
        }

        [Test]
        public void AnEqualAccuracyDoesNotBreakTheRecord()
        {
            var r = new DayRecords().Record(Today, 12, 0.5, 0, 9, 0);
            Assert.That(r.Breaks(Today, 12, 0.5, 0, 9, 0).Accuracy, Is.False);
        }

        [Test]
        public void ALowerAccuracyDoesNotBreakTheRecord()
        {
            var r = new DayRecords().Record(Today, 12, 0.5, 0, 9, 0);
            Assert.That(r.Breaks(Today, 12, 0.3, 0, 9, 0).Accuracy, Is.False);
        }

        [Test]
        public void TooFewShotsNeverBreaksTheAccuracyRecord()
        {
            var r = new DayRecords().Record(Today, 12, 0.5, 0, 9, 0);
            Assert.That(r.Breaks(Today, 11, 0.99, 0, 9, 0).Accuracy, Is.False);
        }

        [Test]
        public void TheFirstTwoComboSetsTheComboRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 0, 9, 2);
            Assert.That(r.LongestCombo, Is.EqualTo(2));
        }

        [Test]
        public void ALongerComboBeatsTheRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 0, 9, 2);
            Assert.That(r.Breaks(Today, 0, 0, 0, 9, 4).Combo, Is.True);
        }

        [Test]
        public void AnEqualComboDoesNotBreakTheRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 0, 9, 2);
            Assert.That(r.Breaks(Today, 0, 0, 0, 9, 2).Combo, Is.False);
        }

        [Test]
        public void AShorterComboDoesNotBreakTheRecord()
        {
            var r = new DayRecords().Record(Today, 0, 0, 0, 9, 3);
            Assert.That(r.Breaks(Today, 0, 0, 0, 9, 2).Combo, Is.False);
        }

        [Test]
        public void ASingleHitNeverBreaksTheComboRecord()
        {
            var r = new DayRecords();
            Assert.That(r.Breaks(Today, 0, 0, 0, 9, 1).Combo, Is.False);
        }

        [Test]
        public void SeveralRecordsCanBreakInOneRound()
        {
            var broke = new DayRecords().Breaks(Today, 12, 0.8, 1, 0.3, 5);
            Assert.That(broke.Reaction, Is.True);
            Assert.That(broke.Accuracy, Is.True);
            Assert.That(broke.Combo, Is.True);
            Assert.That(broke.Any, Is.True);
            var r = new DayRecords().Record(Today, 12, 0.8, 1, 0.3, 5);
            Assert.That(r.FastestReaction, Is.EqualTo(0.3));
            Assert.That(r.BestAccuracy, Is.EqualTo(0.8));
            Assert.That(r.LongestCombo, Is.EqualTo(5));
        }

        [Test]
        public void ANewDayStartsEmptyEvenAfterRecords()
        {
            var r = new DayRecords().Record(Today, 12, 0.8, 1, 0.3, 5);
            Assert.That(r.For(Tomorrow).HasReaction, Is.False);
            Assert.That(r.For(Tomorrow).HasAccuracy, Is.False);
            Assert.That(r.For(Tomorrow).HasCombo, Is.False);
            r = r.Record(Tomorrow, 12, 0.4, 1, 0.6, 2);
            Assert.That(r.BestAccuracy, Is.EqualTo(0.4));
            Assert.That(r.FastestReaction, Is.EqualTo(0.6));
            Assert.That(r.LongestCombo, Is.EqualTo(2));
        }

        [Test]
        public void ALuckyShotIsNotAReaction()
        {
            var s = new Scoring();
            s.React(0.02);
            Assert.That(s.Reactions, Is.Zero);
            s.React(0.35);
            s.React(0.04);
            Assert.That(s.Reactions, Is.EqualTo(1));
            Assert.That(s.BestReaction, Is.EqualTo(0.35));
        }

        [Test]
        public void RestoringSavedValuesKeepsTheRecords()
        {
            var r = new DayRecords().Record(Today, 12, 0.8, 1, 0.3, 5);
            var loaded = new DayRecords(r.Date, r.FastestReaction, r.BestAccuracy, r.LongestCombo);
            Assert.That(loaded.Date, Is.EqualTo(r.Date));
            Assert.That(loaded.FastestReaction, Is.EqualTo(r.FastestReaction));
            Assert.That(loaded.BestAccuracy, Is.EqualTo(r.BestAccuracy));
            Assert.That(loaded.LongestCombo, Is.EqualTo(r.LongestCombo));
        }
    }
}
