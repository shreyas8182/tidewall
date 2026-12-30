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

        public int Grenades = Config.Player.Grenades;
        /// <summary>Counted apart, because every new wall hands out another grenade.</summary>
        public int Thrown { get; private set; }
        /// <summary>Each one wipes paint off, which gives health back.</summary>
        public int Wipes = Config.Player.Wipes;
        public double WipeLeft { get; private set; }
        /// <summary>True while running between walls: no peeking, shooting or throwing.</summary>
        public bool Running { get; private set; }

        /// <summary>True once the player has the turret instead of the marker.</summary>
        public bool Mounted { get; private set; }
        /// <summary>Turret heat, 0 to 1. At 1 it locks until it has cooled.</summary>
        public double Heat;
        public bool Overheated { get; private set; }

        private readonly Action<GameEvent> emit;
        private double cooldown, throwCooldown, sinceShot;

        public Player(Action<GameEvent> emit) { this.emit = emit; }

        public bool IsUp => Peek >= 1;
        public bool IsDucked => Peek <= 0;
        public bool Reloading => ReloadLeft > 0;
        public bool Wiping => WipeLeft > 0;
        /// <summary>True when a rival shot landing right now would hit the player rather than the wall.</summary>
        public bool Exposed => Peek > Config.Player.ExposedAt;
        public bool ProtectedByGrace => SincePeek < Config.Player.PeekGrace;

        public void SetPeek(bool on)
        {
            if (Running) on = false;
            if (on && !WantsPeek) SincePeek = 0;
            WantsPeek = on;
        }

        public void RequestReload()
        {
            if (Mounted || !IsDucked || WantsPeek || Reloading || Wiping || Ammo >= Config.Player.Ammo) return;
            ReloadLeft = Config.Player.ReloadTime;
            emit(new GameEvent { Type = EventType.ReloadStart });
        }

        public void RequestWipe()
        {
            if (!IsDucked || WantsPeek || Running || Reloading || Wiping || Wipes == 0 || Health >= Config.Player.Health) return;
            WipeLeft = Config.Player.WipeTime;
            emit(new GameEvent { Type = EventType.WipeStart });
        }

        /// <summary>Takes a paint grenade. It can be thrown from behind the wall.</summary>
        public bool TryThrow()
        {
            if (Running || Wiping || Grenades == 0 || throwCooldown > 0) return false;
            throwCooldown = Config.Player.ThrowInterval;
            Grenades--;
            Thrown++;
            emit(new GameEvent { Type = EventType.GrenadeThrow });
            return true;
        }

        public void Mount()
        {
            Mounted = true;
            Ammo = Config.Player.Ammo;
            ReloadLeft = 0;
            emit(new GameEvent { Type = EventType.Mounted });
        }

        public void StartRun()
        {
            Running = true;
            WantsPeek = false;
            ReloadLeft = WipeLeft = 0;
        }

        /// <summary>New cover comes with a full hopper and one more grenade.</summary>
        public void EndRun()
        {
            Health = Math.Min(Config.Player.Health, Health + Config.Player.RunHealth);
            Running = false;
            ReloadLeft = 0;
            Ammo = Config.Player.Ammo;
            Grenades = Math.Min(Config.Player.MaxGrenades, Grenades + 1);
        }

        /// <summary>Takes a round from the marker if it can fire.</summary>
        public bool TryFire()
        {
            if (!IsUp || cooldown > 0) return false;
            if (Mounted)
            {
                if (Overheated) return false;
                cooldown += Config.Turret.Interval; // what is left over from the last frame counts, so the gun keeps an even beat
                sinceShot = 0;
                Heat = Math.Min(1, Heat + Config.Turret.Heat);
                if (Heat < 1) return true;
                Overheated = true;
                emit(new GameEvent { Type = EventType.Overheat });
                return true;
            }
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
            cooldown = Math.Max(Mounted ? -0.02 : 0, cooldown - dt);
            throwCooldown = Math.Max(0, throwCooldown - dt);
            sinceShot += dt;
            if (Heat > 0 && sinceShot > Config.Turret.CoolAfter) Heat = Math.Max(0, Heat - dt * (IsDucked ? Config.Turret.CoolDucked : Config.Turret.Cool));
            if (Overheated && Heat <= Config.Turret.Ready)
            {
                Overheated = false;
                emit(new GameEvent { Type = EventType.Cooled });
            }
            Peek = Math.Min(1, Math.Max(0, Peek + (WantsPeek ? dt / Config.Player.PeekTime : -dt / Config.Player.DuckTime)));
            if (Peek > 1 - 1e-6) Peek = 1;
            if (Peek < 1e-6) Peek = 0;
            if (IsDucked && !WantsPeek) SincePeek = double.PositiveInfinity;
            else SincePeek += dt;

            if (Wiping)
            {
                if (WantsPeek) { WipeLeft = 0; return; } // standing up cancels it, and keeps the towel
                WipeLeft -= dt;
                if (WipeLeft > 1e-9) return;
                WipeLeft = 0;
                Wipes--;
                Health = Math.Min(Config.Player.Health, Health + Config.Player.WipeHealth);
                emit(new GameEvent { Type = EventType.WipeDone, Health = Health });
                return;
            }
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
