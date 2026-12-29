using System;
using System.Collections.Generic;

namespace Tidewall.Rules
{
    /// <summary>Decides who is behind which cover, and enforces the ramp and the aim limit.</summary>
    public sealed class SpawnDirector
    {
        public const int FerrySpot = Config.Rivals.Spots;

        /// <summary>Index is the cover spot. The last one is only used by the ferry's Sharpshooter.</summary>
        public readonly Rival[] Rivals = new Rival[Config.Rivals.Spots + 1];

        private readonly SeededRandom random;
        private readonly Action<GameEvent> emit;
        private readonly List<double> queue = new List<double>();
        private readonly List<int> fired = new List<int>();
        private readonly List<int> free = new List<int>();
        private int lastSpot = -1;

        public SpawnDirector(SeededRandom random, Action<GameEvent> emit) { this.random = random; this.emit = emit; }

        public static int PhaseIndex(double time)
        {
            var index = 0;
            for (var i = 0; i < Config.Phases.Length; i++) if (time >= Config.Phases[i].From) index = i;
            return index;
        }

        public int Aiming
        {
            get
            {
                var count = 0;
                foreach (var rival in Rivals) if (rival != null && rival.HoldsAimSlot) count++;
                return count;
            }
        }

        /// <summary>Everyone falls back, for when the player runs to new cover.</summary>
        public void Retreat()
        {
            Array.Clear(Rivals, 0, Rivals.Length);
            queue.Clear();
            lastSpot = -1;
        }

        /// <summary>Drops the ferry's extra Sharpshooter at the end of the pier.</summary>
        public void DropSharpshooter() =>
            Rivals[FerrySpot] = new Rival(RivalType.Sharpshooter, FerrySpot, random, emit, true);

        /// <summary>Returns the spots whose shots arrived during this step. The list is reused.</summary>
        public IReadOnlyList<int> Step(double dt, double time, bool playerExposed, bool holdFire, int most = 9, bool letAim = true, double aimScale = 1)
        {
            var phase = Config.Phases[PhaseIndex(time)];
            var mayAim = time < Config.Rivals.EaseIn ? 1 : Config.Rivals.MaxAiming;
            fired.Clear();

            for (var spot = 0; spot < Rivals.Length; spot++)
            {
                var rival = Rivals[spot];
                if (rival == null) continue;
                var context = new RivalContext
                {
                    MayAim = letAim && Aiming < mayAim, HoldFire = holdFire, PlayerExposed = playerExposed, Hide = phase.Hide,
                };
                if (rival.Step(dt, context)) fired.Add(spot);
                if (rival.State != RivalState.Down || rival.Time < Config.Rivals.DownTime) continue;
                Rivals[spot] = null;
                // Counted from the moment of the hit, so the replacement arrives 1 to 2 s after it.
                if (!rival.Extra) queue.Add(Math.Max(0, random.Between(Config.Rivals.Respawn) - rival.Time));
            }

            var present = 0;
            for (var spot = 0; spot < Config.Rivals.Spots; spot++) if (Rivals[spot] != null) present++;
            for (var i = queue.Count - 1; i >= 0; i--)
            {
                queue[i] -= dt;
                if (queue[i] <= 0) queue.RemoveAt(i);
            }
            var wanted = Math.Min(most, phase.Active) - present - queue.Count;
            for (var i = 0; i < wanted; i++) Spawn(phase, aimScale);
            return fired;
        }

        private void Spawn(Phase phase, double aimScale)
        {
            free.Clear();
            for (var i = 0; i < Config.Rivals.Spots; i++) if (Rivals[i] == null) free.Add(i);
            if (free.Count == 0) return;
            // Prefer somewhere new, so the player has to move their aim.
            if (free.Count > 1) free.Remove(lastSpot);
            var spot = free[random.Index(free.Count)];
            lastSpot = spot;
            Rivals[spot] = new Rival(Pick(phase), spot, random, emit, false, phase.AimScale * aimScale);
        }

        private RivalType Pick(Phase phase)
        {
            var roll = random.Next() * (phase.Rookie + phase.Sharpshooter + phase.Shield);
            if ((roll -= phase.Rookie) < 0) return RivalType.Rookie;
            if ((roll -= phase.Sharpshooter) < 0) return RivalType.Sharpshooter;
            return roll - phase.Shield < 0 ? RivalType.Shield : RivalType.Rookie;
        }
    }
}
