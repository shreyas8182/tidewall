using System;
using System.Collections.Generic;

namespace Tidewall.Rules
{
    /// <summary>A full round with no drawing and no engine: feed it input and time, read its state and events.</summary>
    public sealed class Round
    {
        public readonly Scoring Scoring = new Scoring();
        public readonly Player Player;
        public readonly SpawnDirector Director;
        public readonly Boats Boats;

        public double Time { get; private set; }
        public bool Over { get; private set; }
        public bool Survived { get; private set; }
        public int Phase { get; private set; }
        /// <summary>Which wall the player is at, from 0 to 2. It changes when a run ends.</summary>
        public int Stage { get; private set; }
        public double MoveLeft { get; private set; }
        public bool Moving => MoveLeft > 0;
        public double MoveProgress => Moving ? 1 - MoveLeft / Config.Player.MoveTime : 0;
        /// <summary>Seconds taken off the clock by hits.</summary>
        public double TimeLost { get; private set; }
        public double TimeLeft => Math.Max(0, Config.Timing.Duration - Time - TimeLost);

        private readonly Action<GameEvent> emit;
        private List<GameEvent> events = new List<GameEvent>(), drained = new List<GameEvent>();
        private bool inFinal;
        private double mercy;

        public Round(SeededRandom random)
        {
            emit = e => events.Add(e);
            Player = new Player(emit);
            Director = new SpawnDirector(random, emit);
            Boats = new Boats(random, emit);
        }

        /// <summary>Events since the last call. The list is reused by the call after next.</summary>
        public List<GameEvent> Drain()
        {
            (events, drained) = (drained, events);
            events.Clear();
            return drained;
        }

        /// <summary>aim is only called if the marker really fires, so the raycast is skipped otherwise.</summary>
        public bool Shoot(Func<ShotTarget> aim)
        {
            if (Over || Moving || !Player.TryFire()) return false;
            var target = Live(aim());
            emit(new GameEvent { Type = EventType.Shot, Target = target });
            Scoring.Shots++;

            if (target.Kind == TargetKind.Rival && target.Zone != HitZone.Shield)
            {
                HitRival(target.Id, target.Zone, false);
                Scoring.ExtendCombo();
            }
            else if (target.Kind == TargetKind.Boat)
            {
                HitBoat(Boats.Find(target.Id));
                Scoring.ExtendCombo();
            }
            else
            {
                if (target.Kind == TargetKind.Rival) emit(new GameEvent { Type = EventType.ShieldBlock, Spot = target.Id });
                BreakCombo();
            }
            return true;
        }

        /// <summary>A paint grenade burst next to these cover spots. It reaches rivals who are hiding too.</summary>
        public void Explode(IEnumerable<int> spots)
        {
            if (Over || Moving) return;
            foreach (var spot in spots)
                if (Director.Rivals[spot] != null && Director.Rivals[spot].State != RivalState.Down) HitRival(spot, HitZone.Body, false, true);
        }

        private void StepMove(double dt)
        {
            MoveLeft -= dt;
            if (MoveLeft > 1e-9) return;
            MoveLeft = 0;
            Stage++;
            Player.EndRun();
            emit(new GameEvent { Type = EventType.MoveDone, Index = Stage });
        }

        public void Step(double dt)
        {
            if (Over) return;
            Time += dt;
            Player.Step(dt);

            var phase = SpawnDirector.PhaseIndex(Time);
            if (phase != Phase)
            {
                Phase = phase;
                emit(new GameEvent { Type = EventType.PhaseChange, Index = phase });
                MoveLeft = Config.Player.MoveTime;
                Player.StartRun();
                Director.Retreat();
                emit(new GameEvent { Type = EventType.MoveStart, Index = phase });
            }
            if (!inFinal && TimeLeft <= Config.Timing.FinalPhase)
            {
                inFinal = true;
                emit(new GameEvent { Type = EventType.FinalPhase });
            }
            if (TimeLeft <= 0)
            {
                End(true);
                return;
            }

            if (Boats.Step(dt, Time)) Director.DropSharpshooter();
            if (Moving)
            {
                StepMove(dt);
                return;
            }
            // A shot may only be let go when it could not break the peek grace promise.
            mercy = Math.Max(0, mercy - dt);
            var holdFire = mercy > 0 || Player.WantsPeek && Player.ProtectedByGrace;
            foreach (var spot in Director.Step(dt, Time, Player.Exposed && !holdFire, holdFire))
            {
                if (!Player.Exposed || Player.ProtectedByGrace || mercy > 0) continue;
                mercy = Config.Player.Mercy;
                Player.Health--;
                TimeLost += Config.Timing.HitPenalty;
                emit(new GameEvent { Type = EventType.PlayerHit, Spot = spot, Health = Player.Health });
                BreakCombo();
                if (Player.Health > 0) continue;
                End(false);
                return;
            }
        }

        /// <summary>Turns a shot at something already out into a miss.</summary>
        private ShotTarget Live(ShotTarget target)
        {
            if (target.Kind == TargetKind.Rival)
            {
                var rival = Director.Rivals[target.Id];
                return rival == null || rival.State == RivalState.Down ? ShotTarget.None : target;
            }
            if (target.Kind != TargetKind.Boat) return target;
            var boat = Boats.Find(target.Id);
            return boat == null || boat.Hit != null ? ShotTarget.None : target;
        }

        private void HitRival(int spot, HitZone zone, bool byBarrel, bool byGrenade = false)
        {
            var rival = Director.Rivals[spot];
            var splash = byBarrel || byGrenade;
            var risk = !splash && rival.State == RivalState.Aiming;
            var points = Scoring.RivalHit(zone, risk);
            var downed = rival.Damage(splash ? rival.Health : zone == HitZone.Head ? Config.Rivals.HeadDamage : 1);
            emit(new GameEvent
            {
                Type = EventType.RivalHit, Spot = spot, Rival = rival.Type, Zone = zone, Points = points,
                Risk = risk, Downed = downed, ByBarrel = byBarrel, ByGrenade = byGrenade,
            });
        }

        private void HitBoat(Boat boat)
        {
            boat.Hit = 0;
            var points = boat.Type == BoatType.Gold ? Scoring.Flat(Config.Score.GoldBoat)
                : boat.Type == BoatType.Ferry && !boat.Dropped ? Scoring.Flat(Config.Score.FerryFlag) : 0;
            emit(new GameEvent { Type = EventType.BoatHit, BoatId = boat.Id, Boat = boat.Type, Points = points });
            if (boat.Type != BoatType.Barge) return;
            for (var spot = 0; spot < Director.Rivals.Length; spot++)
                if (Director.Rivals[spot] != null && Director.Rivals[spot].Exposed) HitRival(spot, HitZone.Body, true);
        }

        private void BreakCombo()
        {
            var from = Scoring.ResetCombo();
            if (from > 1) emit(new GameEvent { Type = EventType.ComboReset, From = from });
        }

        private void End(bool survived)
        {
            Over = true;
            Survived = survived;
            if (survived) Scoring.Survive(Player.Health);
            emit(new GameEvent { Type = EventType.End, Survived = survived });
        }
    }
}
