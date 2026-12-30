using NUnit.Framework;

namespace Tidewall.Rules.Tests
{
    public class PlayStyleTests
    {
        private static RoundSummary Make(bool survived, int hitsTaken, int shots, int hits, int headshots, int reactions, double averageReaction) => new RoundSummary
        {
            Survived = survived, HitsTaken = hitsTaken, Shots = shots, Hits = hits, Headshots = headshots,
            Reactions = reactions, AverageReaction = averageReaction,
        };

        [Test]
        public void SniperIsTheHighestAim()
        {
            var style = PlayStyle.Of(Make(false, 4, 8, 8, 8, 1, 1.7));
            Assert.That(style.Aim.Value, Is.EqualTo(100));
            Assert.That(style.Speed.Value, Is.EqualTo(0));
            Assert.That(style.Nerve.Value, Is.EqualTo(0));
            Assert.That(style.Name, Is.EqualTo("Sniper"));
        }

        [Test]
        public void EntryIsTheHighestSpeed()
        {
            var style = PlayStyle.Of(Make(false, 4, 8, 0, 0, 1, 0));
            Assert.That(style.Aim.Value, Is.EqualTo(0));
            Assert.That(style.Speed.Value, Is.EqualTo(100));
            Assert.That(style.Nerve.Value, Is.EqualTo(0));
            Assert.That(style.Name, Is.EqualTo("Entry"));
        }

        [Test]
        public void AQuickPersonWithFairAimAndTwoHitsTakenIsAnEntry()
        {
            var style = PlayStyle.Of(Make(true, 2, 40, 16, 4, 8, 0.6));
            Assert.That(style.Speed.Value, Is.EqualTo(92));
            Assert.That(style.Name, Is.EqualTo("Entry"));
        }

        [Test]
        public void AnchorIsTheHighestNerve()
        {
            var style = PlayStyle.Of(Make(true, 0, 8, 0, 0, 1, 1.7));
            Assert.That(style.Aim.Value, Is.EqualTo(0));
            Assert.That(style.Speed.Value, Is.EqualTo(0));
            Assert.That(style.Nerve.Value, Is.EqualTo(100));
            Assert.That(style.Name, Is.EqualTo("Anchor"));
        }

        [Test]
        public void AllRounderIsBalancedAndAtLeastFifty()
        {
            var style = PlayStyle.Of(Make(true, 3, 80, 39, 0, 1, 0.98));
            Assert.That(style.Aim.Value, Is.EqualTo(60));
            Assert.That(style.Speed.Value, Is.EqualTo(60));
            Assert.That(style.Nerve.Value, Is.EqualTo(62));
            Assert.That(style.Name, Is.EqualTo("All-rounder"));
        }

        [Test]
        public void APerfectRoundIsAnAllRounder()
        {
            var style = PlayStyle.Of(Make(true, 0, 8, 8, 8, 1, 0));
            Assert.That(style.Aim.Value, Is.EqualTo(100));
            Assert.That(style.Speed.Value, Is.EqualTo(100));
            Assert.That(style.Nerve.Value, Is.EqualTo(100));
            Assert.That(style.Name, Is.EqualTo("All-rounder"));
        }

        [Test]
        public void AVeryPoorRoundNeverGoesBelowZero()
        {
            var style = PlayStyle.Of(Make(false, 4, 8, 0, 0, 0, 0));
            Assert.That(style.Aim.Known, Is.True);
            Assert.That(style.Aim.Value, Is.EqualTo(0));
            Assert.That(style.Nerve.Known, Is.True);
            Assert.That(style.Nerve.Value, Is.EqualTo(0));
            Assert.That(style.Speed.Known, Is.False, "no timed reaction");
            Assert.That(style.Name, Is.EqualTo("Still warming up"));
        }

        [Test]
        public void ATieGoesToAimOverSpeed()
        {
            // Aim and Speed both land on 75; Nerve is 0 and well clear, so the tie decides the style.
            var style = PlayStyle.Of(Make(false, 4, 64, 39, 0, 1, 0.8));
            Assert.That(style.Aim.Value, Is.EqualTo(75));
            Assert.That(style.Speed.Value, Is.EqualTo(75));
            Assert.That(style.Nerve.Value, Is.EqualTo(0));
            Assert.That(style.Name, Is.EqualTo("Sniper"));
        }

        [Test]
        public void ATieGoesToSpeedOverNerve()
        {
            // Speed and Nerve both land on 75; Aim is 0 and well clear, so the tie decides the style.
            var style = PlayStyle.Of(Make(true, 2, 8, 0, 0, 1, 0.8));
            Assert.That(style.Aim.Value, Is.EqualTo(0));
            Assert.That(style.Speed.Value, Is.EqualTo(75));
            Assert.That(style.Nerve.Value, Is.EqualTo(75));
            Assert.That(style.Name, Is.EqualTo("Entry"));
        }

        [Test]
        public void FewerThanEightShotsLeavesAimAndNerveUnknown()
        {
            var style = PlayStyle.Of(Make(true, 0, 7, 7, 7, 1, 0));
            Assert.That(style.Aim.Known, Is.False);
            Assert.That(style.Nerve.Known, Is.False);
            Assert.That(style.Speed.Known, Is.True);
        }

        [Test]
        public void EightShotsIsEnoughForAimAndNerve()
        {
            var style = PlayStyle.Of(Make(true, 0, 8, 8, 8, 1, 0));
            Assert.That(style.Aim.Known, Is.True);
            Assert.That(style.Nerve.Known, Is.True);
        }

        [Test]
        public void NoTimedReactionLeavesSpeedUnknown()
        {
            var style = PlayStyle.Of(Make(true, 0, 8, 8, 8, 0, 0));
            Assert.That(style.Speed.Known, Is.False);
        }

        [Test]
        public void AnUnknownSkillMakesTheStyleStillWarmingUp()
        {
            Assert.That(PlayStyle.Of(Make(true, 0, 7, 7, 7, 1, 0)).Name, Is.EqualTo("Still warming up"));
            Assert.That(PlayStyle.Of(Make(true, 0, 8, 8, 8, 0, 0)).Name, Is.EqualTo("Still warming up"));
        }

        [Test]
        public void NothingPassesZeroOrAHundredOnExtremeNumbers()
        {
            var negativeReaction = PlayStyle.Of(Make(true, 0, 8, 8, 8, 1, -10));
            Assert.That(negativeReaction.Speed.Value, Is.InRange(0, 100));

            var hugeReaction = PlayStyle.Of(Make(true, 0, 8, 8, 8, 1, 1000));
            Assert.That(hugeReaction.Speed.Value, Is.InRange(0, 100));

            var moreHitsThanShots = PlayStyle.Of(Make(true, 0, 8, 20, 20, 1, 0));
            Assert.That(moreHitsThanShots.Aim.Value, Is.InRange(0, 100));

            var hugeHitsTaken = PlayStyle.Of(Make(false, 999, 8, 0, 0, 1, 0));
            Assert.That(hugeHitsTaken.Nerve.Value, Is.InRange(0, 100));
        }

        [Test]
        public void MoreAccurateShootingNeverLowersAim()
        {
            var worse = PlayStyle.Of(Make(true, 0, 20, 5, 0, 1, 0));
            var better = PlayStyle.Of(Make(true, 0, 20, 10, 0, 1, 0));
            Assert.That(better.Aim.Value, Is.GreaterThanOrEqualTo(worse.Aim.Value));
        }

        [Test]
        public void AFasterReactionNeverLowersSpeed()
        {
            var worse = PlayStyle.Of(Make(true, 0, 8, 8, 0, 1, 1.0));
            var better = PlayStyle.Of(Make(true, 0, 8, 8, 0, 1, 0.5));
            Assert.That(better.Speed.Value, Is.GreaterThanOrEqualTo(worse.Speed.Value));
        }

        [Test]
        public void FewerHitsTakenAndSurvivingNeverLowersNerve()
        {
            var worse = PlayStyle.Of(Make(true, 3, 8, 0, 0, 1, 0));
            var better = PlayStyle.Of(Make(true, 1, 8, 0, 0, 1, 0));
            Assert.That(better.Nerve.Value, Is.GreaterThanOrEqualTo(worse.Nerve.Value));

            var splatted = PlayStyle.Of(Make(false, 1, 8, 0, 0, 1, 0));
            var survived = PlayStyle.Of(Make(true, 1, 8, 0, 0, 1, 0));
            Assert.That(survived.Nerve.Value, Is.GreaterThanOrEqualTo(splatted.Nerve.Value));
        }

        [Test]
        public void EveryLineIsShortEnough()
        {
            var styles = new[]
            {
                PlayStyle.Of(Make(false, 4, 8, 8, 8, 1, 1.7)), // Sniper
                PlayStyle.Of(Make(false, 4, 8, 0, 0, 1, 0)), // Entry
                PlayStyle.Of(Make(true, 0, 8, 0, 0, 1, 1.7)), // Anchor
                PlayStyle.Of(Make(true, 0, 8, 8, 8, 1, 0)), // All-rounder
                PlayStyle.Of(Make(true, 0, 7, 7, 7, 1, 0)), // Still warming up
            };
            foreach (var style in styles) Assert.That(style.Line.Length, Is.LessThan(45), style.Line);
        }
    }
}
