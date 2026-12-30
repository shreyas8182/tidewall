using NUnit.Framework;

namespace Tidewall.Rules.Tests
{
    public class ChallengeTests
    {
        [Test]
        public void AGoodLinkIsRead()
        {
            var c = Challenge.From("https://shreyas8182.github.io/tidewall/?beat=12400");
            Assert.That(c.Active, Is.True);
            Assert.That(c.Score, Is.EqualTo(12400));
        }

        [Test]
        public void NoBeatIsNoChallenge()
        {
            Assert.That(Challenge.From("https://x/?other=1").Active, Is.False);
            Assert.That(Challenge.From("https://x/").Active, Is.False);
        }

        [Test]
        public void AnEmptyAddressIsNoChallenge()
        {
            Assert.That(Challenge.From("").Active, Is.False);
        }

        [Test]
        public void ANullAddressIsNoChallenge()
        {
            Assert.That(Challenge.From(null).Active, Is.False);
        }

        [Test]
        public void LettersAreNoChallenge()
        {
            Assert.That(Challenge.From("https://x/?beat=abc").Active, Is.False);
        }

        [Test]
        public void AMinusSignIsNoChallenge()
        {
            Assert.That(Challenge.From("https://x/?beat=-500").Active, Is.False);
        }

        [Test]
        public void ZeroIsNoChallenge()
        {
            Assert.That(Challenge.From("https://x/?beat=0").Active, Is.False);
        }

        [Test]
        public void TooManyDigitsIsNoChallenge()
        {
            Assert.That(Challenge.From("https://x/?beat=1234567").Active, Is.False);
        }

        [Test]
        public void OtherPartsBeforeAndAfterStillRead()
        {
            var c = Challenge.From("https://x/?a=1&beat=500&b=2");
            Assert.That(c.Active, Is.True);
            Assert.That(c.Score, Is.EqualTo(500));
        }

        [Test]
        public void AHashPartAfterItStillReads()
        {
            var c = Challenge.From("https://x/?beat=500#section");
            Assert.That(c.Active, Is.True);
            Assert.That(c.Score, Is.EqualTo(500));
        }

        [Test]
        public void ABeatInsideTheHashPartIsNoChallenge()
        {
            Assert.That(Challenge.From("https://x/#?beat=500").Active, Is.False);
        }

        [Test]
        public void MakingALinkDropsAnOldChallenge()
        {
            var link = Challenge.LinkFor("https://x/?beat=999#old", 500);
            Assert.That(link, Is.EqualTo("https://x/?beat=500"));
        }

        [Test]
        public void ReadingBackAMadeLinkGivesTheSameScore()
        {
            var link = Challenge.LinkFor("https://x/", 12400);
            var c = Challenge.From(link);
            Assert.That(c.Active, Is.True);
            Assert.That(c.Score, Is.EqualTo(12400));
        }

        [Test]
        public void AHigherScoreBeatsIt()
        {
            var c = Challenge.From("https://x/?beat=100");
            Assert.That(c.Beats(150), Is.True);
            Assert.That(c.Margin(150), Is.EqualTo(50));
        }

        [Test]
        public void AnEqualScoreDoesNotBeatIt()
        {
            var c = Challenge.From("https://x/?beat=100");
            Assert.That(c.Beats(100), Is.False);
            Assert.That(c.Margin(100), Is.EqualTo(0));
        }

        [Test]
        public void ALowerScoreMissesIt()
        {
            var c = Challenge.From("https://x/?beat=100");
            Assert.That(c.Beats(60), Is.False);
            Assert.That(c.Margin(60), Is.EqualTo(-40));
        }
    }
}
