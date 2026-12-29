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
        public readonly Orders Orders;
        /// <summary>The gunboat, once it has come in.</summary>
        public Boss Boss { get; private set; }

        public double Time { get; private set; }
        public bool Over { get; private set; }
        public bool Survived { get; private set; }
        public int Phase { get; private set; }
        /// <summary>Which wall the player is at, from 0 to 2. It changes when a run ends.</summary>
        public int Stage { get; private set; }
        public double MoveLeft { get; private set; }
        public bool Moving => MoveLeft > 0;
        public double MoveProgress => Moving ? 1 - MoveLeft / moveTime : 0;
        /// <summary>Seconds taken off the clock by hits.</summary>
        public double TimeLost { get; private set; }
        public double TimeLeft => Math.Max(0, Config.Timing.Duration - Time - TimeLost);

        private readonly Action<GameEvent> emit;
        private List<GameEvent> events = new List<GameEvent>(), drained = new List<GameEvent>();
        private bool inFinal, due;
        private double mercy, backupWait, moveTime = 1;
        /// <summary>True once a teammate is covering the player.</summary>
        public bool Backup { get; private set; }
        private readonly double[] seen = new double[Config.Rivals.Spots + 1];
        private readonly bool[] timed = new bool[Config.Rivals.Spots + 1];

        public Round(SeededRandom random)
        {
            emit = e => events.Add(e);
            Player = new Player(emit);
            Director = new SpawnDirector(random, emit);
            Boats = new Boats(random, emit);
            Orders = new Orders(emit);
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
            if (Player.Mounted) { Spray(target); return true; }
            Scoring.Shots++;

            if (target.Kind == TargetKind.Rival && target.Zone != HitZone.Shield)
            {
                if (seen[target.Id] > 0 && !timed[target.Id]) Scoring.React(seen[target.Id]);
                timed[target.Id] = true;
                Array.Clear(seen, 0, seen.Length); // the next one is timed from here
                HitRival(target.Id, target.Zone, false);
                Scoring.ExtendCombo();
            }
            else if (target.Kind == TargetKind.Boss)
            {
                StrikeBoss(target.Zone);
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

        /// <summary>A shot from the turret. It scores, but it neither builds nor breaks the combo, and leaves accuracy alone.</summary>
        private void Spray(ShotTarget target)
        {
            if (target.Kind == TargetKind.Rival)
            {
                if (target.Zone != HitZone.Shield) HitRival(target.Id, target.Zone, false);
            }
            else if (target.Kind == TargetKind.Boat) HitBoat(Boats.Find(target.Id));
            else if (target.Kind == TargetKind.Boss) StrikeBoss(target.Zone);
        }

        private void StrikeBoss(HitZone zone)
        {
            if (Boss.CaptainOut)
            {
                if (zone == HitZone.Tnt) HitTnt(1);
                return;
            }
            if (zone == HitZone.Tnt) emit(new GameEvent { Type = EventType.TntLocked });
            HitBoss(zone == HitZone.Head ? Config.Boss.HeadDamage : zone == HitZone.Body ? Config.Boss.BodyDamage : Config.Boss.HullDamage, zone);
        }

        /// <summary>A paint grenade burst next to these cover spots. It reaches rivals who are hiding too.</summary>
        public void Explode(IEnumerable<int> spots, bool boss = false)
        {
            if (Over || Moving) return;
            if (boss && Boss != null && Boss.CaptainOut) HitTnt(Config.Boss.TntHits);
            else if (boss && Boss != null) HitBoss(Config.Boss.GrenadeDamage, HitZone.Shield);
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
            if (Stage != Config.Backup.Stage) return;
            Backup = true;
            backupWait = Config.Backup.First;
            emit(new GameEvent { Type = EventType.BackupIn });
        }

        public void Step(double dt)
        {
            if (Over) return;
            Time += dt;
            Player.Step(dt);

            // The clock on screen decides, not the time played, so hits bring the runs forward and the boss always comes after them.
            var clock = Time + TimeLost;
            var phase = SpawnDirector.PhaseIndex(clock);
            // Wait for a hit to pass first: it takes time off the clock, and could start the move in the same instant.
            if (phase != Phase && mercy <= 0)
            {
                Phase = phase;
                emit(new GameEvent { Type = EventType.PhaseChange, Index = phase });
                MoveLeft = moveTime = Config.Player.MoveTime(phase);
                Orders.Cancel();
                Player.StartRun();
                Director.Retreat();
                emit(new GameEvent { Type = EventType.MoveStart, Index = phase });
            }
            due = phase != Phase; // nobody can land a hit while the move is about to start
            if (!inFinal && TimeLeft <= Config.Timing.FinalPhase)
            {
                inFinal = true;
                emit(new GameEvent { Type = EventType.FinalPhase });
            }
            if (TimeLeft <= 0)
            {
                if (Boss != null && Boss.FuseLit) { Boss.Blow(); BlowUp(); } // a lit fuse always counts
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
            var holdFire = due || mercy > 0 || Player.WantsPeek && Player.ProtectedByGrace;
            if (Boss == null && !due && TimeLeft <= Config.Boss.At)
            {
                Boss = new Boss(emit);
                Player.Mount();
                Director.Retreat(); // the pier clears, and one escort comes back
            }
            var fight = Boss != null && Boss.Active;
            foreach (var spot in Director.Step(dt, clock, Player.Exposed && !holdFire, holdFire, fight ? Config.Boss.Escort : 9, !fight || !Boss.Attacking,
                Player.Health <= Config.Rivals.HurtAt ? Config.Rivals.HurtScale : 1))
                if (Struck(spot)) return;
            if (Boss == null) Orders.Step(dt, Stage);
            if (Backup) Cover(dt);
            var whole = Boss != null && !Boss.Blown;
            var shot = Boss != null && Boss.Step(dt);
            if (whole && Boss.Blown) BlowUp();
            if (shot)
            {
                emit(new GameEvent { Type = EventType.BossFire, AtPlayer = Player.Exposed && !Player.ProtectedByGrace && mercy <= 0 });
                if (Struck(-1)) return;
            }
            Watch(dt);
        }

        /// <summary>The teammate picks whoever is closest to firing: sharpshooters go down, others have to start aiming again.</summary>
        private void Cover(double dt)
        {
            if ((backupWait -= dt) > 0) return;
            Rival worst = null;
            foreach (var r in Director.Rivals)
            {
                if (r == null || r.State != RivalState.Aiming || r.AimProgress < Config.Backup.Waits) continue;
                if (worst == null || (r.Type == RivalType.Sharpshooter) != (worst.Type == RivalType.Sharpshooter) ? r.Type == RivalType.Sharpshooter || worst == null : r.AimProgress > worst.AimProgress) worst = r;
            }
            if (worst == null) return;
            backupWait = Config.Backup.Every;
            var down = worst.Type == RivalType.Sharpshooter && worst.Damage(worst.Health);
            if (!down) worst.Suppress();
            emit(new GameEvent { Type = EventType.BackupShot, Spot = worst.Spot, Rival = worst.Type, Downed = down, Points = down ? Scoring.Flat(Config.Score.Assist) : 0 });
        }

        /// <summary>Paint reached the wall. Costs health and time if the player is up. Returns true if that ended the round.</summary>
        private bool Struck(int spot)
        {
            if (!Player.Exposed || Player.ProtectedByGrace || due || mercy > 0) return false;
            mercy = Config.Player.Mercy;
            Player.Health--;
            TimeLost += Config.Timing.HitPenalty;
            emit(new GameEvent { Type = EventType.PlayerHit, Spot = spot, Health = Player.Health });
            BreakCombo();
            if (Player.Health > 0) return false;
            End(false);
            return true;
        }

        /// <summary>Times how long each rival has been in plain view, for the reaction stat.</summary>
        private void Watch(double dt)
        {
            for (var spot = 0; spot < seen.Length; spot++)
            {
                var rival = Director.Rivals[spot];
                if (rival == null || !rival.Exposed) { seen[spot] = 0; timed[spot] = false; }
                else if (Player.IsUp) seen[spot] += dt;
                else if (Player.IsDucked) seen[spot] = 0;
            }
        }

        private void HitBoss(int damage, HitZone zone)
        {
            damage = Math.Min(damage, Boss.Health);
            var points = Scoring.BossHit(damage, zone == HitZone.Head);
            var down = Boss.Damage(damage);
            emit(new GameEvent { Type = EventType.BossHit, Zone = zone, Points = points, Health = Boss.Health, Downed = down });
            if (!down) return;
            emit(new GameEvent { Type = EventType.CaptainDown, Points = Scoring.Flat(Config.Score.CaptainDown) });
        }

        private void HitTnt(int amount)
        {
            if (!Boss.Active || Boss.FuseLit) return;
            var points = Scoring.BossHit(amount, false);
            var lit = Boss.HitTnt(amount);
            emit(new GameEvent { Type = EventType.TntHit, Points = points, Index = Boss.Tnt });
            if (lit) emit(new GameEvent { Type = EventType.FuseLit });
        }

        private void BlowUp()
        {
            emit(new GameEvent { Type = EventType.BossDown, Points = Scoring.Flat(Config.Score.BossBlown) });
            // The blast covers whoever is standing up.
            for (var spot = 0; spot < Director.Rivals.Length; spot++)
                if (Director.Rivals[spot] != null && Director.Rivals[spot].Exposed) HitRival(spot, HitZone.Body, true);
        }

        /// <summary>Turns a shot at something already out into a miss.</summary>
        private ShotTarget Live(ShotTarget target)
        {
            if (target.Kind == TargetKind.Rival)
            {
                var rival = Director.Rivals[target.Id];
                return rival == null || rival.State == RivalState.Down ? ShotTarget.None : target;
            }
            if (target.Kind == TargetKind.Boss) return Boss == null || !Boss.Active ? ShotTarget.None : target;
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
            if (downed) Scoring.RivalsOut++;
            emit(new GameEvent
            {
                Type = EventType.RivalHit, Spot = spot, Rival = rival.Type, Zone = zone, Points = points,
                Risk = risk, Downed = downed, ByBarrel = byBarrel, ByGrenade = byGrenade,
            });
            var bonus = Orders.Hit(rival.Type, zone, downed);
            if (bonus > 0) emit(new GameEvent { Type = EventType.OrderDone, Spot = spot, Points = Scoring.Flat(bonus) });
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
