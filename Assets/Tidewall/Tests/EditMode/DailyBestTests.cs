using System;
using NUnit.Framework;

namespace Tidewall.Rules.Tests
{
    public class DailyBestTests
    {
        private static readonly DateTime Today = new DateTime(2026, 1, 5);
        private static readonly DateTime Tomorrow = new DateTime(2026, 1, 6);

        [Test]
        public void NewDayStartsEmpty()
        {
            var best = new DailyBest();
            Assert.That(best.HasChampion, Is.False);
            Assert.That(best.For(Today).HasChampion, Is.False);
        }

        [Test]
        public void AHigherScoreWins()
        {
            var best = new DailyBest().Record(Today, "AAA", 100);
            best = best.Record(Today, "BBB", 150);
            Assert.That(best.Initials, Is.EqualTo("BBB"));
            Assert.That(best.Score, Is.EqualTo(150));
        }

        [Test]
        public void ALowerScoreDoesNotWin()
        {
            var best = new DailyBest().Record(Today, "AAA", 150);
            best = best.Record(Today, "BBB", 100);
            Assert.That(best.Initials, Is.EqualTo("AAA"));
            Assert.That(best.Score, Is.EqualTo(150));
        }

        [Test]
        public void ATieKeepsTheFirstPlayer()
        {
            var best = new DailyBest().Record(Today, "AAA", 150);
            best = best.Record(Today, "BBB", 150);
            Assert.That(best.Initials, Is.EqualTo("AAA"));
            Assert.That(best.Score, Is.EqualTo(150));
        }

        [Test]
        public void ANewDayStartsEmptyEvenAfterAChampion()
        {
            var best = new DailyBest().Record(Today, "AAA", 150);
            Assert.That(best.For(Tomorrow).HasChampion, Is.False);
            best = best.Record(Tomorrow, "CCC", 10);
            Assert.That(best.Initials, Is.EqualTo("CCC"));
            Assert.That(best.Score, Is.EqualTo(10));
        }

        [Test]
        public void BeatsTheFirstScoreOfTheDay()
        {
            Assert.That(new DailyBest().Beats(Today, 1), Is.True);
        }

        [Test]
        public void BeatsAHigherScore()
        {
            var best = new DailyBest().Record(Today, "AAA", 150);
            Assert.That(best.Beats(Today, 151), Is.True);
        }

        [Test]
        public void DoesNotBeatATie()
        {
            var best = new DailyBest().Record(Today, "AAA", 150);
            Assert.That(best.Beats(Today, 150), Is.False);
        }

        [Test]
        public void DoesNotBeatZero()
        {
            var best = new DailyBest().Record(Today, "AAA", 150);
            Assert.That(best.Beats(Today, 0), Is.False);
        }

        [Test]
        public void BeatsAnythingOnANewDay()
        {
            var best = new DailyBest().Record(Today, "AAA", 150);
            Assert.That(best.Beats(Tomorrow, 10), Is.True);
        }
    }
}
