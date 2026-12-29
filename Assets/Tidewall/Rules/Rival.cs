using System;

namespace Tidewall.Rules
{
    public struct RivalContext
    {
        /// <summary>True when another rival may start rising towards an aim.</summary>
        public bool MayAim;
        /// <summary>True while the peek grace period means no shot may be let go.</summary>
        public bool HoldFire;
        public bool PlayerExposed;
        public Range Hide;
    }

    /// <summary>One rival behind one piece of cover: hidden, rising, aiming, firing, ducking, and finally down.</summary>
    public sealed class Rival
    {
        public readonly RivalType Type;
        public readonly int Spot;
        /// <summary>Dropped by the ferry: not replaced once down.</summary>
        public readonly bool Extra;
        public RivalState State = RivalState.Hidden;
        /// <summary>Seconds spent in the current state.</summary>
        public double Time;
        public int Health { get; private set; }
        public int MaxHealth => stats.Health;

        private readonly SeededRandom random;
        private readonly Action<GameEvent> emit;
        private readonly RivalStats stats;
        private readonly double aim;
        private double wait;

        public Rival(RivalType type, int spot, SeededRandom random, Action<GameEvent> emit, bool extra = false, double aimScale = 1)
        {
            Type = type;
            Spot = spot;
            Extra = extra;
            this.random = random;
            this.emit = emit;
            stats = Config.Rivals.Of(type);
            Health = stats.Health;
            aim = stats.Aim * aimScale;
            wait = random.Between(Config.Rivals.FirstHide);
            emit(new GameEvent { Type = EventType.RivalSpawn, Spot = spot, Rival = type });
        }

        /// <summary>0 behind cover, 1 fully up.</summary>
        public double Exposure
        {
            get
            {
                switch (State)
                {
                    case RivalState.Rising: return Math.Min(1, Time / Config.Rivals.RiseTime);
                    case RivalState.Aiming:
                    case RivalState.Firing: return 1;
                    case RivalState.Ducking: return Math.Max(0, 1 - Time / Config.Rivals.DuckTime);
                    default: return 0;
                }
            }
        }

        public bool Exposed => Exposure > 0.35;
        public bool HoldsAimSlot => State == RivalState.Rising || State == RivalState.Aiming;
        /// <summary>0 to 1 while the warning glint grows.</summary>
        public double AimProgress => State == RivalState.Aiming ? Math.Min(1, Time / aim) : 0;

        /// <summary>Returns true if this hit put the rival out.</summary>
        public bool Damage(int amount)
        {
            if (State == RivalState.Down) return false;
            Health -= amount;
            if (Health > 0)
            {
                if (State == RivalState.Aiming) Time = Math.Max(0, Time - Config.Rivals.Flinch);
                return false;
            }
            Go(RivalState.Down);
            return true;
        }

        /// <summary>Near misses make a rival start aiming all over again.</summary>
        public void Suppress() { if (State == RivalState.Aiming) Time = 0; }

        /// <summary>Advances the state machine. Returns true on the step a shot reaches the player's position.</summary>
        public bool Step(double dt, RivalContext ctx)
        {
            Time += dt;
            switch (State)
            {
                case RivalState.Hidden:
                    if (Time >= wait && ctx.MayAim) Go(RivalState.Rising);
                    break;
                case RivalState.Rising:
                    if (Time < Config.Rivals.RiseTime) break;
                    Go(RivalState.Aiming);
                    emit(new GameEvent { Type = EventType.RivalAim, Spot = Spot, Rival = Type });
                    break;
                case RivalState.Aiming:
                    if (Time < aim || ctx.HoldFire) break;
                    Go(RivalState.Firing);
                    emit(new GameEvent { Type = EventType.RivalFire, Spot = Spot, Rival = Type, AtPlayer = ctx.PlayerExposed });
                    return true;
                case RivalState.Firing:
                    if (Time >= Config.Rivals.FireTime + stats.Linger) Go(RivalState.Ducking);
                    break;
                case RivalState.Ducking:
                    if (Time < Config.Rivals.DuckTime) break;
                    Go(RivalState.Hidden);
                    wait = random.Between(ctx.Hide);
                    break;
            }
            return false;
        }

        private void Go(RivalState state) { State = state; Time = 0; }
    }
}
