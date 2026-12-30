using NUnit.Framework;

namespace Tidewall.Rules.Tests
{
    public class CoachTests
    {
        /// <summary>A clean round with nothing in particular to flag.</summary>
        private static RoundSummary Default() => new RoundSummary
        {
            Survived = true, HitsTaken = 0, Shots = 20, Hits = 15, Headshots = 5,
            Reactions = 5, AverageReaction = 0.5, MetBoss = false, CaptainBeaten = false, ShipBlown = false,
            GrenadesUnused = false, WipesUnused = false,
        };

        [Test]
        public void SplattedOutNeedsToDuck()
        {
            var r = Default();
            r.Survived = false;
            Assert.That(Coach.Tip(r), Is.EqualTo("Let go of Space sooner to duck behind cover."));
        }

        [Test]
        public void ManyHitsTakenAlsoNeedsToDuck()
        {
            var r = Default();
            r.HitsTaken = 3;
            Assert.That(Coach.Tip(r), Is.EqualTo("Watch for the flash, then let go of Space."));
        }

        [Test]
        public void ARoundWithoutAShotExplainsHowToShoot()
        {
            var r = Default();
            r.Shots = r.Hits = r.Headshots = 0;
            r.MetBoss = true;
            Assert.That(Coach.Tip(r), Is.EqualTo("Hold Space to peek, then click to shoot."));
        }

        [Test]
        public void LowAccuracySuggestsTakingTime()
        {
            var r = Default();
            r.Shots = 10;
            r.Hits = 1;
            Assert.That(Coach.Tip(r), Is.EqualTo("Take your time aiming so more shots land."));
        }

        [Test]
        public void FewHeadshotsSuggestsAimingHigher()
        {
            var r = Default();
            r.Headshots = 0;
            Assert.That(Coach.Tip(r), Is.EqualTo("Aim a little higher. One headshot stops most rivals."));
        }

        [Test]
        public void SlowReactionsSuggestsShootingSooner()
        {
            var r = Default();
            r.Reactions = 3;
            r.AverageReaction = 1.5;
            Assert.That(Coach.Tip(r), Is.EqualTo("Shoot the moment a rival appears. Do not wait."));
        }

        [Test]
        public void CaptainNotBeatenSuggestsAimingForTheHead()
        {
            var r = Default();
            r.MetBoss = true;
            r.CaptainBeaten = false;
            Assert.That(Coach.Tip(r), Is.EqualTo("Aim for the captain's head. Headshots do more damage."));
        }

        [Test]
        public void CaptainBeatenButTheShipIsLeftSuggestsAGrenade()
        {
            var r = Default();
            r.MetBoss = true;
            r.CaptainBeaten = true;
            r.ShipBlown = false;
            Assert.That(Coach.Tip(r), Is.EqualTo("Throw a grenade (G) to blow the TNT instantly."));
        }

        [Test]
        public void UnusedSuppliesSuggestsTryingThem()
        {
            var grenades = Default();
            grenades.GrenadesUnused = true;
            Assert.That(Coach.Tip(grenades), Is.EqualTo("Try a grenade (G). It reaches rivals behind cover."));

            var wipes = Default();
            wipes.WipesUnused = true;
            wipes.HitsTaken = 1;
            Assert.That(Coach.Tip(wipes), Is.EqualTo("After a hit, duck and press Q to wipe clean."));
        }

        [Test]
        public void AWipeIsNotSuggestedToAPlayerWhoWasNeverHit()
        {
            var r = Default();
            r.WipesUnused = true;
            Assert.That(Coach.Tip(r), Is.EqualTo("Great round! Keep that up for an even higher score."));
        }

        [Test]
        public void AThrownGrenadeStillCountsAfterNewWallsRefillThem()
        {
            var p = new Player(_ => { });
            Assert.That(p.Thrown, Is.Zero);
            Assert.That(p.TryThrow(), Is.True);
            p.EndRun();
            p.EndRun();
            Assert.That(p.Grenades, Is.EqualTo(Config.Player.MaxGrenades));
            Assert.That(p.Thrown, Is.EqualTo(1));
        }

        [Test]
        public void AGreatRoundHasNothingToFix()
        {
            Assert.That(Coach.Tip(Default()), Is.EqualTo("Great round! Keep that up for an even higher score."));
        }

        [Test]
        public void BeingSplattedOutComesBeforeHeadshotsOrAnythingElse()
        {
            var r = Default();
            r.Survived = false;
            r.HitsTaken = 4;
            r.Shots = 10;
            r.Hits = 1;
            r.Headshots = 0;
            r.Reactions = 3;
            r.AverageReaction = 2;
            r.MetBoss = true;
            r.CaptainBeaten = false;
            r.GrenadesUnused = true;
            r.WipesUnused = true;
            Assert.That(Coach.Tip(r), Is.EqualTo("Let go of Space sooner to duck behind cover."));
        }

        [Test]
        public void TooFewShotsIsIgnoredForAccuracy()
        {
            var r = Default();
            r.Shots = 2;
            r.Hits = 0;
            r.Headshots = 0;
            Assert.That(Coach.Tip(r), Is.EqualTo("Great round! Keep that up for an even higher score."));
        }

        [Test]
        public void ABossNeverMetIsIgnoredForCaptainAndTnt()
        {
            var r = Default();
            r.MetBoss = false;
            r.CaptainBeaten = true;
            r.ShipBlown = false;
            Assert.That(Coach.Tip(r), Is.EqualTo("Great round! Keep that up for an even higher score."));
        }

        [Test]
        public void EveryTipIsAtMostTwelveWords()
        {
            var splatted = Default(); splatted.Survived = false;
            var manyHits = Default(); manyHits.HitsTaken = 3;
            var noShots = Default(); noShots.Shots = 0;
            var lowAccuracy = Default(); lowAccuracy.Shots = 10; lowAccuracy.Hits = 1;
            var fewHeadshots = Default(); fewHeadshots.Headshots = 0;
            var slowReactions = Default(); slowReactions.Reactions = 3; slowReactions.AverageReaction = 1.5;
            var captainNotBeaten = Default(); captainNotBeaten.MetBoss = true;
            var tntLeft = Default(); tntLeft.MetBoss = true; tntLeft.CaptainBeaten = true;
            var suppliesUnused = Default(); suppliesUnused.GrenadesUnused = true;
            var wipeUnused = Default(); wipeUnused.WipesUnused = true; wipeUnused.HitsTaken = 1;
            var great = Default();

            foreach (var r in new[] { splatted, manyHits, noShots, lowAccuracy, fewHeadshots, slowReactions, captainNotBeaten, tntLeft, suppliesUnused, wipeUnused, great })
            {
                var words = Coach.Tip(r).Split(' ');
                Assert.That(words.Length, Is.LessThanOrEqualTo(12), Coach.Tip(r));
            }
        }
    }
}
