using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Tidewall.Rules.Tests
{
    public class RoundTests
    {
        private const double Dt = Config.Step;

        private static Round NewRound(uint seed) => new Round(new SeededRandom(seed));

        private static List<GameEvent> Run(Round round, double seconds)
        {
            var all = new List<GameEvent>();
            for (double t = 0; t < seconds; t += Dt) { round.Step(Dt); all.AddRange(round.Drain()); }
            return all;
        }

        private static void StandUp(Round round) { round.Player.SetPeek(true); round.Player.Peek = 1; }

        /// <summary>Puts a rival of a known type in spot 0, in a known state.</summary>
        private static Rival Place(Round round, RivalType type, RivalState state = RivalState.Aiming)
        {
            var rival = new Rival(type, 0, new SeededRandom(1), _ => { }) { State = state };
            // Its events go nowhere, so tests that need them use rivals the director made or read the round's own.
            round.Director.Rivals[0] = rival;
            return rival;
        }

        private static void Fire(Round round, ShotTarget target)
        {
            round.Player.Step(Config.Player.FireInterval);
            round.Shoot(() => target);
        }

        [Test]
        public void SeedGivesTheSameSequenceAsTheWebVersion()
        {
            var random = new SeededRandom(1);
            Assert.That(random.Next(), Is.EqualTo(0.6270739405881613).Within(1e-15));
            Assert.That(random.Next(), Is.EqualTo(0.002735721180215478).Within(1e-15));
            Assert.That(random.Next(), Is.EqualTo(0.5274470399599522).Within(1e-15));
        }

        [Test]
        public void MultiplierRisesAQuarterPerHitUpToThree()
        {
            var s = new Scoring();
            Assert.That(s.Multiplier, Is.EqualTo(1));
            s.ExtendCombo();
            Assert.That(s.Multiplier, Is.EqualTo(1.25));
            for (var i = 0; i < 20; i++) s.ExtendCombo();
            Assert.That(s.Multiplier, Is.EqualTo(3));
        }

        [Test]
        public void PaysBodyHeadAndRisk()
        {
            var s = new Scoring();
            Assert.That(s.RivalHit(HitZone.Body, false), Is.EqualTo(100));
            Assert.That(s.RivalHit(HitZone.Head, false), Is.EqualTo(200));
            Assert.That(s.RivalHit(HitZone.Body, true), Is.EqualTo(150));
        }

        [Test]
        public void PeekAndDuckTimingAndShootsOnlyWhenFullyUp()
        {
            var p = NewRound(1).Player;
            p.SetPeek(true);
            p.Step(0.17);
            Assert.That(p.IsUp, Is.False);
            Assert.That(p.TryFire(), Is.False);
            p.Step(0.011);
            Assert.That(p.IsUp, Is.True);
            Assert.That(p.TryFire(), Is.True);
            p.SetPeek(false);
            p.Step(0.11);
            Assert.That(p.IsDucked, Is.False);
            p.Step(0.011);
            Assert.That(p.IsDucked, Is.True);
        }

        [Test]
        public void ReloadsInCoverWhenEmptyAndStandingUpCancelsIt()
        {
            var p = NewRound(1).Player;
            p.Ammo = 0;
            p.Step(0.5);
            Assert.That(p.Reloading, Is.True);
            p.SetPeek(true);
            p.Step(0.1);
            Assert.That(p.Reloading, Is.False);
            Assert.That(p.Ammo, Is.Zero);
            p.SetPeek(false);
            p.Step(0.2);
            p.Step(0.01);
            p.Step(1.0);
            Assert.That(p.Ammo, Is.EqualTo(8));
        }

        [Test]
        public void WillNotReloadWhileUp()
        {
            var p = NewRound(1).Player;
            p.SetPeek(true);
            p.Step(0.2);
            p.Ammo = 3;
            p.RequestReload();
            Assert.That(p.Reloading, Is.False);
        }

        [Test]
        public void RookieTakesTwoBodyHitsAndRiskPaysOnlyWhileAiming()
        {
            var round = NewRound(2);
            StandUp(round);
            var rival = Place(round, RivalType.Rookie);
            Fire(round, ShotTarget.Rival(0, HitZone.Body));
            Assert.That(round.Scoring.Score, Is.EqualTo(150));
            Assert.That(rival.State, Is.EqualTo(RivalState.Aiming));
            rival.State = RivalState.Firing;
            Fire(round, ShotTarget.Rival(0, HitZone.Body));
            Assert.That(round.Scoring.Score, Is.EqualTo(150 + 125));
            Assert.That(rival.State, Is.EqualTo(RivalState.Down));
            Fire(round, ShotTarget.Rival(0, HitZone.Body));
            Assert.That(round.Scoring.Score, Is.EqualTo(150 + 125));
            Assert.That(round.Scoring.Streak, Is.Zero);
        }

        [Test]
        public void ShieldBlocksAndTakesTwoHeadHits()
        {
            var round = NewRound(2);
            StandUp(round);
            var rival = Place(round, RivalType.Shield, RivalState.Firing);
            Fire(round, ShotTarget.Rival(0, HitZone.Shield));
            Assert.That(round.Scoring.Score, Is.Zero);
            Fire(round, ShotTarget.Rival(0, HitZone.Head));
            Assert.That(rival.State, Is.EqualTo(RivalState.Firing));
            Fire(round, ShotTarget.Rival(0, HitZone.Head));
            Assert.That(rival.State, Is.EqualTo(RivalState.Down));
            Assert.That(round.Scoring.Score, Is.EqualTo(200 + 250));
        }

        [Test]
        public void OneHeadshotDownsARookieAndAWoundSpoilsItsAim()
        {
            var round = NewRound(2);
            StandUp(round);
            var rival = Place(round, RivalType.Rookie);
            rival.Time = 1.2;
            Fire(round, ShotTarget.Rival(0, HitZone.Body));
            Assert.That(rival.Time, Is.EqualTo(0.7).Within(1e-9));
            rival = Place(round, RivalType.Rookie);
            Fire(round, ShotTarget.Rival(0, HitZone.Head));
            Assert.That(rival.State, Is.EqualTo(RivalState.Down));
        }

        [Test]
        public void GrenadesReachHidingRivalsAndRunOut()
        {
            var round = NewRound(2);
            var rival = Place(round, RivalType.Shield, RivalState.Hidden);
            Assert.That(round.Player.TryThrow(), Is.True);
            Assert.That(round.Player.TryThrow(), Is.False, "too soon");
            round.Explode(new[] { 0, 1 });
            Assert.That(rival.State, Is.EqualTo(RivalState.Down));
            Assert.That(round.Scoring.Score, Is.EqualTo(100));
            round.Player.Step(1);
            Assert.That(round.Player.TryThrow(), Is.True);
            round.Player.Step(1);
            Assert.That(round.Player.TryThrow(), Is.False, "none left");
        }

        [Test]
        public void WipingInCoverGivesHealthOnceAndStandingUpCancelsIt()
        {
            var p = NewRound(1).Player;
            p.RequestWipe();
            Assert.That(p.Wiping, Is.False, "full health");
            p.Health = 2;
            p.RequestWipe();
            p.SetPeek(true);
            p.Step(0.1);
            Assert.That(p.Wiping, Is.False);
            Assert.That(p.Wipes, Is.EqualTo(1));
            p.SetPeek(false);
            p.Step(0.2);
            p.RequestWipe();
            p.Step(1.2);
            Assert.That(p.Health, Is.EqualTo(4));
            p.RequestWipe();
            Assert.That(p.Wiping, Is.False, "none left");
        }

        [Test]
        public void RunsToNewCoverTwiceSafelyWithNoRivals()
        {
            var round = NewRound(3);
            int starts = 0, ends = 0;
            while (!round.Over)
            {
                round.Player.Health = 5;
                round.Player.SetPeek(round.Time % 30 < 4); // only around the runs, or hits would use up the clock
                round.Step(Dt);
                foreach (var e in round.Drain())
                {
                    if (e.Type == EventType.MoveStart) starts++;
                    if (e.Type == EventType.MoveDone) ends++;
                    if (round.Moving && e.Type == EventType.PlayerHit) Assert.Fail("hit while running");
                }
                if (!round.Moving) continue;
                Assert.That(round.Player.WantsPeek, Is.False);
                Assert.That(round.Director.Rivals, Is.All.Null);
            }
            Assert.That((starts, ends, round.Stage), Is.EqualTo((2, 2, 2)));
        }

        [Test]
        public void ReachingNewCoverGivesHealthBackUpToFull()
        {
            foreach (var (from, to) in new[] { (1, 1 + Config.Player.RunHealth), (Config.Player.Health, Config.Player.Health) })
            {
                var round = NewRound(3);
                while (round.Stage == 0)
                {
                    round.Player.Health = round.Moving ? round.Player.Health : from;
                    round.Step(Dt);
                }
                Assert.That(round.Player.Health, Is.EqualTo(to));
            }
        }

        [Test]
        public void RivalsAimSlowerAtAPlayerWhoIsNearlyOut()
        {
            double FirstAim(int health)
            {
                var round = NewRound(3);
                round.Player.Health = health;
                double start = 0;
                while (true)
                {
                    round.Step(Dt);
                    foreach (var e in round.Drain())
                    {
                        if (e.Type == EventType.RivalAim && start == 0) start = round.Time;
                        if (e.Type == EventType.RivalFire) return round.Time - start;
                    }
                }
            }
            Assert.That(FirstAim(Config.Rivals.HurtAt), Is.EqualTo(FirstAim(5) * Config.Rivals.HurtScale).Within(0.05));
        }

        [Test]
        public void HitsNeverLandCloserThanTheMercyTime()
        {
            for (uint seed = 0; seed < 20; seed++)
            {
                var round = NewRound(seed);
                double last = -9;
                while (!round.Over)
                {
                    round.Player.Health = 5;
                    round.Player.SetPeek(true);
                    round.Step(Dt);
                    foreach (var e in round.Drain())
                    {
                        if (e.Type != EventType.PlayerHit) continue;
                        Assert.That(round.Time - last, Is.GreaterThanOrEqualTo(Config.Player.Mercy - 0.02));
                        last = round.Time;
                    }
                }
                Assert.That(last, Is.GreaterThan(0));
            }
        }

        [Test]
        public void MissResetsTheCombo()
        {
            var round = NewRound(2);
            StandUp(round);
            round.Scoring.ExtendCombo();
            Fire(round, ShotTarget.None);
            Assert.That(round.Scoring.Multiplier, Is.EqualTo(1));
        }

        [TestCase(RivalType.Rookie, 1.4)]
        [TestCase(RivalType.Sharpshooter, 0.8)]
        public void AimsForItsOwnTime(RivalType type, double aim)
        {
            var events = new List<GameEvent>();
            var rival = new Rival(type, 0, new SeededRandom(3), events.Add);
            var context = new RivalContext { MayAim = true, Hide = new Range(1, 1) };
            double t = 0, started = 0;
            while (events.All(e => e.Type != EventType.RivalFire))
            {
                rival.Step(Dt, context);
                t += Dt;
                if (started == 0 && events.Any(e => e.Type == EventType.RivalAim)) started = t;
                Assert.That(t, Is.LessThan(10));
            }
            Assert.That(t - started, Is.EqualTo(aim).Within(0.05));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ShotHitsTheWallWhenDuckedAndThePlayerWhenUp(bool up)
        {
            var round = NewRound(4);
            if (up) { StandUp(round); round.Player.SincePeek = 1; }
            var fired = new List<GameEvent>();
            round.Director.Rivals[0] = new Rival(RivalType.Sharpshooter, 0, new SeededRandom(1), fired.Add) { State = RivalState.Aiming, Time = 0.79 };
            Run(round, 0.05);
            Assert.That(fired.Single(e => e.Type == EventType.RivalFire).AtPlayer, Is.EqualTo(up));
            Assert.That(round.Player.Health, Is.EqualTo(up ? 4 : 5));
        }

        [Test]
        public void NeverHurtsThePlayerWithinTheGracePeriod()
        {
            var hits = 0;
            for (uint seed = 0; seed < 40; seed++)
            {
                var random = new SeededRandom(seed);
                var round = new Round(random);
                double flip = 0, peekedAt = -1;
                for (double t = 0; t < 90 && !round.Over; t += Dt)
                {
                    if (t >= flip)
                    {
                        var on = !round.Player.WantsPeek;
                        round.Player.SetPeek(on);
                        if (on) peekedAt = round.Time;
                        flip = t + 0.1 + random.Next() * 0.9;
                    }
                    round.Step(Dt);
                    foreach (var e in round.Drain())
                    {
                        if (e.Type != EventType.PlayerHit) continue;
                        hits++;
                        Assert.That(round.Time - peekedAt, Is.GreaterThanOrEqualTo(0.35 - 1e-9));
                    }
                }
            }
            Assert.That(hits, Is.GreaterThan(50));
        }

        [Test]
        public void KeepsToTheRampAndNeverLetsMoreThanTwoAim()
        {
            for (uint seed = 0; seed < 25; seed++)
            {
                var round = NewRound(seed);
                var random = new SeededRandom(seed + 999);
                var seen = new[] { new HashSet<RivalType>(), new HashSet<RivalType>(), new HashSet<RivalType>() };
                while (!round.Over)
                {
                    round.Step(Dt);
                    foreach (var e in round.Drain()) if (e.Type == EventType.RivalSpawn) seen[SpawnDirector.PhaseIndex(round.Time)].Add(e.Rival);
                    var main = 0;
                    for (var i = 0; i < 3; i++) if (round.Director.Rivals[i] != null && round.Director.Rivals[i].State != RivalState.Down) main++;
                    if (main > (round.Time < 30 ? 2 : 3)) Assert.Fail($"{main} rivals at {round.Time}");
                    if (round.Director.Aiming > 2) Assert.Fail($"{round.Director.Aiming} aiming at {round.Time}");
                    var target = Array.Find(round.Director.Rivals, r => r != null && r.Exposed);
                    if (target != null && random.Next() < 0.01) target.Damage(9);
                }
                Assert.That(seen[0], Is.EquivalentTo(new[] { RivalType.Rookie }));
                Assert.That(seen[1], Has.No.Member(RivalType.Shield));
            }
        }

        [Test]
        public void ReplacesADownedRivalOneToTwoSecondsLater()
        {
            for (uint seed = 0; seed < 30; seed++)
            {
                var round = NewRound(seed);
                Run(round, 0.1);
                Array.Find(round.Director.Rivals, r => r != null).Damage(9);
                double t = 0;
                while (round.Drain().All(e => e.Type != EventType.RivalSpawn))
                {
                    round.Step(Dt);
                    t += Dt;
                    Assert.That(t, Is.LessThan(3));
                }
                Assert.That(t, Is.InRange(0.95, 2.05));
            }
        }

        [Test]
        public void BoatsRunToSchedule()
        {
            var round = NewRound(5);
            var spawns = new List<(BoatType Type, double At)>();
            while (!round.Over)
            {
                round.Step(Dt);
                foreach (var e in round.Drain()) if (e.Type == EventType.BoatSpawn) spawns.Add((e.Boat, round.Time));
            }
            double[] Of(BoatType type) => spawns.Where(s => s.Type == type).Select(s => s.At).ToArray();
            var gold = Of(BoatType.Gold);
            Assert.That(gold.Length, Is.GreaterThanOrEqualTo(3));
            for (var i = 1; i < gold.Length; i++) Assert.That(Math.Abs(gold[i] - gold[i - 1] - 25), Is.LessThanOrEqualTo(4.1));
            Assert.That(Of(BoatType.Barge), Has.Length.EqualTo(2));
            Assert.That(Of(BoatType.Ferry), Has.Length.EqualTo(1));
            Assert.That(Of(BoatType.Ferry)[0], Is.EqualTo(60).Within(0.05));
        }

        [Test]
        public void GoldBoatPaysOnce()
        {
            var round = NewRound(5);
            StandUp(round);
            var boat = round.Boats.Launch(BoatType.Gold);
            Fire(round, ShotTarget.Boat(boat.Id));
            Fire(round, ShotTarget.Boat(boat.Id));
            Assert.That(round.Scoring.Score, Is.EqualTo(500));
        }

        [Test]
        public void BarrelSplatsExposedRivalsAndLeavesHiddenOnes()
        {
            var round = NewRound(5);
            StandUp(round);
            var exposed = Place(round, RivalType.Shield);
            var hidden = new Rival(RivalType.Rookie, 1, new SeededRandom(1), _ => { });
            round.Director.Rivals[1] = hidden;
            Fire(round, ShotTarget.Boat(round.Boats.Launch(BoatType.Barge).Id));
            Assert.That(exposed.State, Is.EqualTo(RivalState.Down));
            Assert.That(hidden.State, Is.EqualTo(RivalState.Hidden));
            Assert.That(round.Scoring.Score, Is.EqualTo(100));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FerryDropsASharpshooterUnlessItsFlagIsHit(bool hit)
        {
            var round = NewRound(6);
            var boat = round.Boats.Launch(BoatType.Ferry);
            if (hit) { StandUp(round); Fire(round, ShotTarget.Boat(boat.Id)); round.Player.SetPeek(false); }
            var events = Run(round, 12);
            Assert.That(events.Any(e => e.Type == EventType.FerryDrop), Is.EqualTo(!hit));
            Assert.That(events.Any(e => e.Type == EventType.RivalSpawn && e.Spot == SpawnDirector.FerrySpot), Is.EqualTo(!hit));
        }

        [Test]
        public void LastsNinetySecondsAndPaysForHealthLeft()
        {
            var round = NewRound(7);
            while (round.Stage < 2) round.Step(Dt); // each new cover gives health back
            round.Player.Health = 3;
            round.Drain();
            var assists = 0;
            while (!round.Over) { round.Step(Dt); assists += round.Drain().Where(e => e.Type == EventType.BackupShot).Sum(e => e.Points); }
            Assert.That(round.Time, Is.EqualTo(90).Within(0.05));
            Assert.That(round.Survived, Is.True);
            Assert.That(round.Scoring.HealthBonus, Is.EqualTo(300));
            Assert.That(round.Scoring.Score, Is.EqualTo(300 + assists), "only the teammate scored");
        }

        [Test]
        public void EachHitTakesTwoSecondsOffTheClock()
        {
            for (uint seed = 0; seed < 20; seed++)
            {
                var round = NewRound(seed);
                var hits = 0;
                while (!round.Over)
                {
                    if (hits < 4) round.Player.Health = 5;
                    round.Player.SetPeek(hits < 4);
                    round.Step(Dt);
                    hits += round.Drain().Count(e => e.Type == EventType.PlayerHit);
                    Assert.That(round.TimeLost, Is.EqualTo(hits * 2));
                }
                Assert.That(hits, Is.EqualTo(4));
                Assert.That(round.Survived, Is.True);
                Assert.That(round.Time, Is.EqualTo(82).Within(0.05));
            }
        }

        [Test]
        public void EndsAtZeroHealthWithNoBonus()
        {
            var round = NewRound(7);
            round.Player.Health = 1;
            StandUp(round);
            round.Player.SincePeek = 1;
            Place(round, RivalType.Rookie).Time = 1.39;
            var events = Run(round, 0.05);
            Assert.That(events.Any(e => e.Type == EventType.End && !e.Survived), Is.True);
            Assert.That(round.Survived, Is.False);
            Assert.That(round.Scoring.HealthBonus, Is.Zero);
        }

        /// <summary>Runs to the boss, ducked and safe, and waits until it has arrived.</summary>
        private static Round AtBoss(uint seed)
        {
            var round = NewRound(seed);
            while (round.Boss == null) round.Step(Dt);
            Assert.That(round.TimeLeft, Is.EqualTo(Config.Boss.At).Within(0.05));
            while (round.Boss.State == BossState.Arriving) round.Step(Dt);
            round.Drain();
            return round;
        }

        [Test]
        public void BossComesInOnceAtTheEndWithOneEscort()
        {
            for (uint seed = 0; seed < 10; seed++)
            {
                var round = NewRound(seed);
                int spawns = 0, bursts = 0;
                while (!round.Over)
                {
                    round.Step(Dt);
                    foreach (var e in round.Drain()) { if (e.Type == EventType.BossSpawn) spawns++; if (e.Type == EventType.BossAim) bursts++; }
                    if (round.Boss != null) Assert.That(round.Stage, Is.EqualTo(2), "the boss waits for the last wall");
                    if (round.Boss != null) Assert.That(round.Director.Rivals.Take(3).Count(r => r != null), Is.LessThanOrEqualTo(Config.Boss.Escort));
                }
                Assert.That(spawns, Is.EqualTo(1));
                Assert.That(bursts, Is.InRange(4, 9));
                Assert.That(round.Stage, Is.EqualTo(2));
            }
        }

        [Test]
        public void BossComesAfterTheLastRunEvenWhenHitsShortenTheRound()
        {
            for (uint seed = 0; seed < 10; seed++)
            {
                var round = NewRound(seed);
                round.Player.SetPeek(true);
                while (round.Boss == null)
                {
                    round.Player.Health = 5;
                    if (!round.Moving && !round.Player.WantsPeek) round.Player.SetPeek(true);
                    round.Step(Dt);
                    Assert.That(round.Over, Is.False);
                }
                Assert.That(round.TimeLost, Is.GreaterThan(4));
                Assert.That(round.Stage, Is.EqualTo(2));
            }
        }

        [Test]
        public void BossBurstHitsOnlyAPlayerWhoStaysUpAndOnlyOnce()
        {
            foreach (var up in new[] { true, false })
            {
                var round = AtBoss(3);
                Array.Clear(round.Director.Rivals, 0, 4);
                while (round.Boss.State != BossState.Charging) { round.Step(Dt); Array.Clear(round.Director.Rivals, 0, 4); }
                round.Player.Health = 5;
                round.Player.SetPeek(up);
                var hits = 0;
                while (round.Boss.Attacking) { Array.Clear(round.Director.Rivals, 0, 4); round.Step(Dt); hits += round.Drain().Count(e => e.Type == EventType.PlayerHit); }
                Assert.That(hits, Is.EqualTo(up ? 1 : 0));
            }
        }

        [Test]
        public void BossTakesMoreFromTheCaptainAndPaysWhenTheyAreBeaten()
        {
            var round = AtBoss(4);
            StandUp(round);
            Fire(round, ShotTarget.Boss(HitZone.Shield));
            Assert.That(round.Boss.Health, Is.EqualTo(Config.Boss.Health - Config.Boss.HullDamage));
            Fire(round, ShotTarget.Boss(HitZone.Body));
            Assert.That(round.Boss.Health, Is.EqualTo(Config.Boss.Health - Config.Boss.HullDamage - Config.Boss.BodyDamage));
            Fire(round, ShotTarget.Boss(HitZone.Head));
            var left = round.Boss.Health;
            Assert.That(left, Is.EqualTo(Config.Boss.Health - Config.Boss.HullDamage - Config.Boss.BodyDamage - Config.Boss.HeadDamage));
            round.Explode(new int[0], true);
            Assert.That(round.Boss.Health, Is.EqualTo(left - Config.Boss.GrenadeDamage));
            BeatCaptain(round);
            Assert.That(round.Boss.CaptainOut && round.Boss.Active && !round.Boss.Blown, Is.True, "the boat drifts until the TNT goes");
            Assert.That(round.Drain().Count(e => e.Type == EventType.CaptainDown && e.Points == Config.Score.CaptainDown), Is.EqualTo(1));
            var score = round.Scoring.Score;
            Fire(round, ShotTarget.Boss(HitZone.Head));
            Assert.That(round.Scoring.Score, Is.EqualTo(score), "a beaten captain cannot be hit");
            round.Player.SetPeek(false);
            Assert.That(Run(round, 6).Any(e => e.Type == EventType.BossFire || e.Type == EventType.BossAim), Is.False, "nobody is left to fire");
        }

        private static void BeatCaptain(Round round) { while (!round.Boss.CaptainOut) round.Explode(new int[0], true); }

        [Test]
        public void TheTntIsLockedUntilTheCaptainIsBeaten()
        {
            var round = AtBoss(4);
            StandUp(round);
            for (var i = 0; i < 3; i++) Fire(round, ShotTarget.Boss(HitZone.Tnt));
            Assert.That(round.Boss.Tnt, Is.EqualTo(Config.Boss.TntHits));
            Assert.That(round.Boss.Health, Is.EqualTo(Config.Boss.Health - 3 * Config.Boss.HullDamage), "it still counts as a hit on the boat");
            Assert.That(round.Drain().Count(e => e.Type == EventType.TntLocked), Is.EqualTo(3));
        }

        [Test]
        public void TntBlowsTheBoatApartAfterAFuse()
        {
            var round = AtBoss(4);
            BeatCaptain(round);
            StandUp(round);
            for (var i = 0; i < Config.Boss.TntHits; i++)
            {
                Assert.That(round.Boss.FuseLit, Is.False);
                round.Player.Heat = 0;
                Fire(round, ShotTarget.Boss(HitZone.Tnt));
            }
            Assert.That(round.Boss.FuseLit, Is.True);
            Assert.That(round.Drain().Count(e => e.Type == EventType.FuseLit), Is.EqualTo(1));
            round.Player.SetPeek(false);
            var before = round.Scoring.Score;
            Assert.That(Run(round, Config.Boss.FuseTime + 0.1).Count(e => e.Type == EventType.BossDown), Is.EqualTo(1));
            Assert.That(round.Boss.Blown, Is.True);
            Assert.That(round.Boss.Active, Is.False);
            Assert.That(round.Scoring.Score - before, Is.GreaterThanOrEqualTo(Config.Score.BossBlown));
            Assert.That(Run(round, 3).Any(e => e.Type == EventType.BossDown), Is.False);
        }

        [Test]
        public void OneGrenadeLightsTheTnt()
        {
            var round = AtBoss(4);
            BeatCaptain(round);
            Assert.That(round.Boss.FuseLit, Is.False);
            round.Explode(new int[0], true);
            Assert.That(round.Boss.FuseLit, Is.True);
        }

        [Test]
        public void AFuseLitAsTimeRunsOutStillCounts()
        {
            var round = AtBoss(4);
            BeatCaptain(round);
            while (round.TimeLeft > 0.3) round.Step(Dt);
            round.Drain();
            round.Explode(new int[0], true);
            var events = Run(round, 0.5);
            Assert.That(events.Count(e => e.Type == EventType.BossDown), Is.EqualTo(1));
            Assert.That(round.Over && round.Survived, Is.True);
        }

        [Test]
        public void AMoveNeverStartsInTheSameMomentAsAHit()
        {
            var moves = 0;
            for (uint seed = 0; seed < 12; seed++)
            {
                var round = NewRound(seed);
                var sinceHit = 9.0;
                while (round.Stage < 2)
                {
                    round.Player.Health = 5;
                    round.Player.SetPeek(true);
                    round.Step(Dt);
                    sinceHit += Dt;
                    foreach (var e in round.Drain())
                    {
                        if (e.Type == EventType.PlayerHit) { Assert.That(round.Moving, Is.False); sinceHit = 0; }
                        if (e.Type != EventType.MoveStart) continue;
                        moves++;
                        Assert.That(sinceHit, Is.GreaterThan(Config.Player.Mercy - 0.05));
                    }
                }
            }
            Assert.That(moves, Is.EqualTo(24));
        }

        [Test]
        public void TimesReactionsFromWhenARivalIsInPlainView()
        {
            var round = NewRound(5);
            StandUp(round);
            Place(round, RivalType.Shield);
            for (double t = 0; t < 0.5; t += Dt) round.Step(Dt);
            Fire(round, ShotTarget.Rival(0, HitZone.Head));
            Assert.That(round.Scoring.Reactions, Is.EqualTo(1));
            Assert.That(round.Scoring.BestReaction, Is.EqualTo(0.5).Within(0.03));
            round.Step(Dt);
            Fire(round, ShotTarget.Rival(0, HitZone.Head));
            Assert.That(round.Scoring.Reactions, Is.EqualTo(1), "only the first hit on each appearance is timed");
        }

        [Test]
        public void RankRisesWithBetterPlay()
        {
            var idle = NewRound(6);
            while (!idle.Over) idle.Step(Dt);
            Assert.That(Rank.Of(idle).Letter, Is.EqualTo("D"));
            var played = NewRound(6);
            var bot = new Bot();
            while (!played.Over) { if (bot.Step(played, Dt, true)) played.Shoot(() => bot.Target); played.Step(Dt); }
            Assert.That(Rank.Of(played).Grade, Is.GreaterThan(Rank.Of(idle).Grade + 20));
            Assert.That(Rank.Of(played).Grade, Is.InRange(0, 100));
        }

        [Test]
        public void TheTurretOverheatsLocksAndCoolsFasterInCover()
        {
            var cooled = new double[2];
            foreach (var ducked in new[] { false, true })
            {
                var round = AtBoss(4);
                StandUp(round);
                Assert.That(round.Player.Mounted, Is.True);
                int shots = 0, ammo = round.Player.Ammo;
                while (!round.Player.Overheated && shots < 500) { round.Player.Step(Config.Turret.Interval); if (round.Shoot(() => ShotTarget.None)) shots++; }
                Assert.That(shots, Is.EqualTo((int)Math.Ceiling(1 / Config.Turret.Heat)).Within(1));
                Assert.That(round.Player.Ammo, Is.EqualTo(ammo), "it never needs a reload");
                round.Player.Step(1);
                Assert.That(round.Player.Overheated && !round.Shoot(() => ShotTarget.None), Is.True, "locked until it cools");
                var player = new Player(_ => { });
                player.Mount();
                StandUpAlone(player);
                while (!player.Overheated) { player.Step(Config.Turret.Interval); player.TryFire(); }
                if (ducked) player.SetPeek(false);
                double time = 0;
                while (player.Overheated && time < 10) { player.Step(Dt); time += Dt; }
                cooled[ducked ? 1 : 0] = time;
            }
            Assert.That(cooled[1], Is.LessThan(cooled[0] * 0.75));
        }

        private static void StandUpAlone(Player player) { player.SetPeek(true); while (!player.IsUp) player.Step(Dt); }

        [Test]
        public void TurretShotsLeaveTheComboAndAccuracyAlone()
        {
            var round = AtBoss(4);
            StandUp(round);
            int shots = round.Scoring.Shots, streak = round.Scoring.Streak;
            Fire(round, ShotTarget.Boss(HitZone.Body));
            Fire(round, ShotTarget.None);
            Assert.That((round.Scoring.Shots, round.Scoring.Streak), Is.EqualTo((shots, streak)));
        }

        [Test]
        public void SteadyTurretFireBeatsTheCaptainThenBlowsTheShipInTime()
        {
            var round = AtBoss(4);
            var from = round.Time;
            while (round.Boss.Active && !round.Over)
            {
                round.Player.Health = 5;
                Array.Clear(round.Director.Rivals, 0, 4);
                round.Player.SetPeek(!round.Boss.Attacking && !round.Player.Overheated);
                round.Shoot(() => ShotTarget.Boss(round.Boss.CaptainOut ? HitZone.Tnt : HitZone.Body));
                round.Step(Dt);
            }
            Assert.That(round.Boss.Blown, Is.True);
            Assert.That(round.Time - from, Is.InRange(2.5, 14));
        }

        [Test]
        public void BackupComesAtTheLastWallAndDropsSharpshooters()
        {
            var round = NewRound(9);
            while (round.Stage < 2) { round.Player.Health = 5; Assert.That(round.Backup, Is.False); round.Step(Dt); }
            Assert.That(round.Drain().Count(e => e.Type == EventType.BackupIn), Is.EqualTo(1));
            Run(round, Config.Backup.First);
            Array.Clear(round.Director.Rivals, 0, 4);
            Place(round, RivalType.Sharpshooter);
            var score = round.Scoring.Score;
            var events = Run(round, 0.7);
            Assert.That(events.Count(e => e.Type == EventType.BackupShot && e.Downed), Is.EqualTo(1));
            Assert.That(events.Any(e => e.Type == EventType.RivalFire && e.Spot == 0), Is.False);
            Assert.That(round.Scoring.Score - score, Is.EqualTo(Config.Score.Assist));
        }

        [Test]
        public void AnOrderPaysOnceAndRunsOut()
        {
            foreach (var win in new[] { true, false })
            {
                var round = NewRound(5);
                while (round.Orders.Kind == OrderKind.None) { round.Player.Health = 5; round.Step(Dt); }
                Assert.That(round.Orders.Kind, Is.EqualTo(OrderKind.Splats));
                round.Drain();
                for (var i = 0; win && i < 3; i++) { Place(round, RivalType.Sharpshooter); StandUp(round); Fire(round, ShotTarget.Rival(0, HitZone.Body)); }
                var events = Run(round, 16);
                Assert.That(events.Count(e => e.Type == EventType.OrderDone && e.Points == 250), Is.EqualTo(win ? 1 : 0));
                Assert.That(events.Count(e => e.Type == EventType.OrderMissed), Is.EqualTo(win ? 0 : 1));
            }
        }

        [Test]
        public void OverwatchSpeaksUpButNeverTalksNonStop()
        {
            for (uint seed = 0; seed < 8; seed++)
            {
                var round = NewRound(seed);
                var bot = new Bot();
                var radio = new Radio();
                var lines = new List<string>();
                double talking = 0;
                while (!round.Over)
                {
                    if (bot.Step(round, Dt, true)) round.Shoot(() => bot.Target);
                    round.Step(Dt);
                    round.Player.Health = Math.Max(round.Player.Health, 2);
                    foreach (var e in round.Drain()) radio.Hear(round, e);
                    var before = radio.Count;
                    radio.Step(round, Dt);
                    if (radio.Line == null) continue;
                    talking += Dt;
                    if (lines.Count == 0 || radio.Count != before || lines[lines.Count - 1] != radio.Line) lines.Add(radio.Line);
                }
                Assert.That(lines.Count, Is.InRange(12, 45), $"seed {seed}");
                Assert.That(talking / round.Time, Is.InRange(0.3, 0.8), $"seed {seed}");
                Assert.That(lines.Any(l => l.Contains("Backup on your left")), $"seed {seed}: backup");
                Assert.That(lines.Any(l => l.StartsWith("Gunboat")), $"seed {seed}: boss");
                Assert.That(lines.All(l => l.Length < 72), "short enough to read");
            }
        }

        [Test]
        public void DemoPlayerFinishesFullRounds()
        {
            for (uint seed = 0; seed < 12; seed++)
            {
                var round = NewRound(seed);
                var bot = new Bot();
                while (!round.Over)
                {
                    if (bot.Step(round, Dt, true)) round.Shoot(() => bot.Target);
                    round.Step(Dt);
                    if (round.Player.Ammo < 0 || round.Player.Health < 0) Assert.Fail("Ammo or health went below zero");
                }
                Assert.That(round.Scoring.Score, Is.GreaterThan(1000));
                Assert.That(round.Scoring.Accuracy, Is.LessThanOrEqualTo(1));
            }
        }
    }
}
