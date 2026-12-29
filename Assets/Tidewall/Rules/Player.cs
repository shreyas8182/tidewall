using System;

namespace Tidewall.Rules
{
    public sealed class Player
    {
        public int Health = Config.Player.Health;
        public int Ammo = Config.Player.Ammo;
        /// <summary>0 fully ducked, 1 fully up.</summary>
        public double Peek;
        /// <summary>Seconds since the current peek began. Infinite while no peek is under way.</summary>
        public double SincePeek = double.PositiveInfinity;
        public bool WantsPeek { get; private set; }
        public double ReloadLeft { get; private set; }

        private readonly Action<GameEvent> emit;
        private double cooldown;

        public Player(Action<GameEvent> emit) { this.emit = emit; }

        public bool IsUp => Peek >= 1;
        public bool IsDucked => Peek <= 0;
        public bool Reloading => ReloadLeft > 0;
        /// <summary>True when a rival shot landing right now would hit the player rather than the wall.</summary>
        public bool Exposed => Peek > Config.Player.ExposedAt;
        public bool ProtectedByGrace => SincePeek < Config.Player.PeekGrace;

        public void SetPeek(bool on)
        {
            if (on && !WantsPeek) SincePeek = 0;
            WantsPeek = on;
        }

        public void RequestReload()
        {
            if (!IsDucked || WantsPeek || Reloading || Ammo >= Config.Player.Ammo) return;
            ReloadLeft = Config.Player.ReloadTime;
            emit(new GameEvent { Type = EventType.ReloadStart });
        }

        /// <summary>Takes a round from the marker if it can fire.</summary>
        public bool TryFire()
        {
            if (!IsUp || cooldown > 0) return false;
            cooldown = Config.Player.FireInterval;
            if (Ammo == 0)
            {
                emit(new GameEvent { Type = EventType.DryFire });
                return false;
            }
            Ammo--;
            return true;
        }

        public void Step(double dt)
        {
            cooldown = Math.Max(0, cooldown - dt);
            Peek = Math.Min(1, Math.Max(0, Peek + (WantsPeek ? dt / Config.Player.PeekTime : -dt / Config.Player.DuckTime)));
            if (Peek > 1 - 1e-6) Peek = 1;
            if (Peek < 1e-6) Peek = 0;
            if (IsDucked && !WantsPeek) SincePeek = double.PositiveInfinity;
            else SincePeek += dt;

            if (!Reloading)
            {
                if (Ammo == 0) RequestReload();
                return;
            }
            if (!IsDucked || WantsPeek)
            {
                ReloadLeft = 0; // standing up cancels it
                return;
            }
            ReloadLeft -= dt;
            if (ReloadLeft > 1e-9) return;
            ReloadLeft = 0;
            Ammo = Config.Player.Ammo;
            emit(new GameEvent { Type = EventType.ReloadDone });
        }
    }
}
