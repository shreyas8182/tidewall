using System;

namespace Tidewall.Rules
{
    public enum BossState { Arriving, Waiting, Charging, Burst, Adrift, Down }

    /// <summary>The gunboat that comes in for the last stretch. Its captain works a rotary paint gun: warning, burst, pause.
    /// Beat the captain first. Then it drifts, and the TNT on its deck can be set off.</summary>
    public sealed class Boss
    {
        public BossState State { get; private set; } = BossState.Arriving;
        /// <summary>Seconds in the current state.</summary>
        public double Time { get; private set; }
        /// <summary>Seconds since it came into view.</summary>
        public double Age { get; private set; }
        public int Health { get; private set; } = Config.Boss.Health;
        /// <summary>Sideways place on the water.</summary>
        public double X { get; private set; } = Config.Boss.StartX;
        /// <summary>How long it took to beat the captain, or 0.</summary>
        public double CaptainAfter { get; private set; }
        /// <summary>How long it took to blow up, or 0.</summary>
        public double DownAfter { get; private set; }

        /// <summary>Hits left before the TNT's fuse is lit.</summary>
        public int Tnt { get; private set; } = Config.Boss.TntHits;
        /// <summary>Seconds until the TNT goes off, once lit.</summary>
        public double Fuse { get; private set; }
        public bool FuseLit => Active && Tnt == 0;
        /// <summary>True once the TNT has blown it apart.</summary>
        public bool Blown { get; private set; }

        /// <summary>The captain is beaten, so the TNT can be hit.</summary>
        public bool CaptainOut => State == BossState.Adrift || State == BossState.Down;
        public bool Active => State != BossState.Down;
        /// <summary>Below this much health it attacks faster.</summary>
        public bool Angry => Health <= Config.Boss.Health * Config.Boss.AngryAt;
        public bool Attacking => State == BossState.Charging || State == BossState.Burst;
        /// <summary>0 to 1 while the warning grows.</summary>
        public double Charge => State == BossState.Charging ? Math.Min(1, Time / ChargeTime) : State == BossState.Burst ? 1 : 0;
        private double ChargeTime => Angry ? Config.Boss.AngryCharge : Config.Boss.Charge;

        private readonly Action<GameEvent> emit;
        private double nextShot;

        public Boss(Action<GameEvent> emit)
        {
            this.emit = emit;
            emit(new GameEvent { Type = EventType.BossSpawn });
        }

        /// <summary>Returns true when a paintball from the burst reaches the player's wall this step.</summary>
        public bool Step(double dt)
        {
            Time += dt;
            Age += dt;
            if (!Active) return false;
            var u = Math.Min(1, Age / Config.Boss.ArriveTime);
            var weave = Config.Boss.MiddleX + Config.Boss.Weave * Math.Sin(Math.Max(0, Age - Config.Boss.ArriveTime) * Config.Boss.WeaveRate);
            X = Config.Boss.StartX + (weave - Config.Boss.StartX) * (1 - (1 - u) * (1 - u));
            if (FuseLit)
            {
                Fuse -= dt;
                if (Fuse <= 0) Blow();
                return false; // everyone aboard has other things to think about
            }
            switch (State)
            {
                case BossState.Arriving:
                    if (u >= 1) Go(BossState.Waiting);
                    break;
                case BossState.Waiting:
                    if (Time < (Angry ? Config.Boss.AngryRest : Config.Boss.Rest)) break;
                    Go(BossState.Charging);
                    emit(new GameEvent { Type = EventType.BossAim });
                    break;
                case BossState.Charging:
                    if (Time < ChargeTime) break;
                    Go(BossState.Burst);
                    nextShot = 0;
                    break;
                case BossState.Burst:
                    if (Time >= Config.Boss.BurstTime) { Go(BossState.Waiting); break; }
                    if (Time < nextShot) break;
                    nextShot += Config.Boss.ShotEvery;
                    return true;
            }
            return false;
        }

        /// <summary>Returns true if this hit beat the captain.</summary>
        public bool Damage(int amount)
        {
            if (CaptainOut) return false;
            Health = Math.Max(0, Health - amount);
            if (Health > 0) return false;
            CaptainAfter = Age;
            Go(BossState.Adrift);
            return true;
        }

        /// <summary>Returns true if this hit lit the fuse.</summary>
        public bool HitTnt(int amount)
        {
            if (State != BossState.Adrift || Tnt == 0) return false;
            Tnt = Math.Max(0, Tnt - amount);
            if (Tnt > 0) return false;
            Fuse = Config.Boss.FuseTime;
            return true;
        }

        /// <summary>The TNT goes off and takes the whole boat with it.</summary>
        public void Blow()
        {
            if (!Active) return;
            Blown = true;
            DownAfter = Age;
            Go(BossState.Down);
        }

        private void Go(BossState state) { State = state; Time = 0; }
    }
}
