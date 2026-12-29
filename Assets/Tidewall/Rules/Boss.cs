using System;

namespace Tidewall.Rules
{
    public enum BossState { Arriving, Waiting, Charging, Burst, Down }

    /// <summary>The gunboat that comes in for the last stretch. Its captain works a rotary paint gun: warning, burst, pause.</summary>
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
        /// <summary>How long it took to sink, or 0.</summary>
        public double DownAfter { get; private set; }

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

        /// <summary>Returns true if this hit sank it.</summary>
        public bool Damage(int amount)
        {
            if (!Active) return false;
            Health = Math.Max(0, Health - amount);
            if (Health > 0) return false;
            DownAfter = Age;
            Go(BossState.Down);
            return true;
        }

        private void Go(BossState state) { State = state; Time = 0; }
    }
}
