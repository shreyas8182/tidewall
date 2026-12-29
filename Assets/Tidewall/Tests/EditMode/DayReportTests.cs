using System;
using NUnit.Framework;

namespace Tidewall.Rules.Tests
{
    public class DayReportTests
    {
        private static readonly DateTime Today = new DateTime(2026, 1, 5);
        private static readonly DateTime Tomorrow = new DateTime(2026, 1, 6);

        [Test]
        public void NoRoundsAveragesAreZero()
        {
            var report = new DayReport();
            Assert.That(report.RoundsFinished, Is.Zero);
            Assert.That(report.AverageScore, Is.Zero);
            Assert.That(report.BestScore, Is.Zero);
            Assert.That(report.AverageAccuracy, Is.Zero);
        }

        [Test]
        public void AveragesAndBestScoreAccumulate()
        {
            var report = new DayReport().Record(Today, 100, 0.5, false, false, false);
            report = report.Record(Today, 200, 1.0, false, false, false);
            Assert.That(report.RoundsFinished, Is.EqualTo(2));
            Assert.That(report.AverageScore, Is.EqualTo(150).Within(1e-9));
            Assert.That(report.BestScore, Is.EqualTo(200));
            Assert.That(report.AverageAccuracy, Is.EqualTo(0.75).Within(1e-9));
        }

        [Test]
        public void ARoundWithZeroShotsAveragesInAsZero()
        {
            var report = new DayReport().Record(Today, 100, 1.0, false, false, false);
            report = report.Record(Today, 0, 0, false, false, false);
            Assert.That(report.RoundsFinished, Is.EqualTo(2));
            Assert.That(report.AverageAccuracy, Is.EqualTo(0.5).Within(1e-9));
        }

        [Test]
        public void ARoundThatNeverMetTheBossDoesNotCount()
        {
            var report = new DayReport().Record(Today, 100, 0.5, false, false, false);
            Assert.That(report.RoundsMetBoss, Is.Zero);
            Assert.That(report.BossWinsCaptain, Is.Zero);
            Assert.That(report.BossWinsTnt, Is.Zero);
        }

        [Test]
        public void CaptainAndTntWinsAreCountedApart()
        {
            var report = new DayReport().Record(Today, 100, 0.5, true, true, false);
            report = report.Record(Today, 200, 0.5, true, true, true);
            report = report.Record(Today, 50, 0.5, true, false, false);
            Assert.That(report.RoundsMetBoss, Is.EqualTo(3));
            Assert.That(report.BossWinsCaptain, Is.EqualTo(1));
            Assert.That(report.BossWinsTnt, Is.EqualTo(1));
        }

        [Test]
        public void ANewDayStartsEmpty()
        {
            var report = new DayReport().Record(Today, 100, 0.5, true, true, false);
            Assert.That(report.For(Tomorrow).RoundsFinished, Is.Zero);
            report = report.Record(Tomorrow, 40, 0.2, false, false, false);
            Assert.That(report.RoundsFinished, Is.EqualTo(1));
            Assert.That(report.AverageScore, Is.EqualTo(40).Within(1e-9));
            Assert.That(report.RoundsMetBoss, Is.Zero);
        }

        [Test]
        public void SavingThenLoadingKeepsTheTotals()
        {
            var report = new DayReport().Record(Today, 100, 0.5, true, true, false);
            report = report.Record(Today, 200, 1.0, true, true, true);
            var loaded = new DayReport(report.Date, report.RoundsFinished, report.AverageScore, report.BestScore,
                report.AverageAccuracy, report.RoundsMetBoss, report.BossWinsCaptain, report.BossWinsTnt);
            Assert.That(loaded.Date, Is.EqualTo(report.Date));
            Assert.That(loaded.RoundsFinished, Is.EqualTo(report.RoundsFinished));
            Assert.That(loaded.AverageScore, Is.EqualTo(report.AverageScore));
            Assert.That(loaded.BestScore, Is.EqualTo(report.BestScore));
            Assert.That(loaded.AverageAccuracy, Is.EqualTo(report.AverageAccuracy));
            Assert.That(loaded.RoundsMetBoss, Is.EqualTo(report.RoundsMetBoss));
            Assert.That(loaded.BossWinsCaptain, Is.EqualTo(report.BossWinsCaptain));
            Assert.That(loaded.BossWinsTnt, Is.EqualTo(report.BossWinsTnt));
        }
    }
}
