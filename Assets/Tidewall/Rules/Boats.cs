using System;
using System.Collections.Generic;

namespace Tidewall.Rules
{
    public sealed class Boat
    {
        public int Id;
        public BoatType Type;
        /// <summary>1 sails left to right, -1 right to left.</summary>
        public int Direction;
        public double Speed, X, Z;
        /// <summary>Seconds since the target on this boat was hit, or null.</summary>
        public double? Hit;
        public bool Dropped;
    }

    /// <summary>Schedules and moves the boats that matter to the rules. Sailboats are scenery and live in the renderer.</summary>
    public sealed class Boats
    {
        public readonly List<Boat> Active = new List<Boat>();

        private readonly SeededRandom random;
        private readonly Action<GameEvent> emit;
        private readonly List<(double At, BoatType Type)> schedule = new List<(double, BoatType)>();
        private int nextId = 1;

        public Boats(SeededRandom random, Action<GameEvent> emit)
        {
            this.random = random;
            this.emit = emit;
            for (var t = Config.Boats.GoldFirst; t < Config.Timing.Duration - 5; t += Config.Boats.GoldEvery)
                schedule.Add((t + Jitter(Config.Boats.GoldJitter), BoatType.Gold));
            foreach (var t in Config.Boats.BargeTimes) schedule.Add((t + Jitter(Config.Boats.BargeJitter), BoatType.Barge));
            schedule.Add((Config.Boats.FerryTime, BoatType.Ferry));
            schedule.Sort((a, b) => a.At.CompareTo(b.At));
        }

        public Boat Find(int id) => Active.Find(b => b.Id == id);

        /// <summary>Moves everything. Returns true when the ferry drops its Sharpshooter this step.</summary>
        public bool Step(double dt, double time)
        {
            while (schedule.Count > 0 && schedule[0].At <= time)
            {
                var type = schedule[0].Type;
                schedule.RemoveAt(0);
                Launch(type);
            }
            var drop = false;
            foreach (var boat in Active)
            {
                boat.X += boat.Direction * boat.Speed * dt;
                if (boat.Hit != null) boat.Hit += dt;
                if (boat.Type != BoatType.Ferry || boat.Dropped || boat.Hit != null || boat.X < Config.Boats.FerryDropX) continue;
                boat.Dropped = drop = true;
                emit(new GameEvent { Type = EventType.FerryDrop, BoatId = boat.Id });
            }
            Active.RemoveAll(b => b.X * b.Direction > Config.Boats.HalfSpan);
            return drop;
        }

        public Boat Launch(BoatType type)
        {
            // The ferry always sails left to right, so its drop point is at the right-hand end of the pier.
            var direction = type == BoatType.Ferry || random.Next() < 0.5 ? 1 : -1;
            var boat = new Boat
            {
                Id = nextId++, Type = type, Direction = direction, Speed = Config.Boats.Speed(type), Z = Config.Boats.Z(type),
                X = -direction * Config.Boats.HalfSpan * (type == BoatType.Ferry ? 0.72 : 1),
            };
            Active.Add(boat);
            emit(new GameEvent { Type = EventType.BoatSpawn, BoatId = boat.Id, Boat = type });
            return boat;
        }

        private double Jitter(double amount) => random.Between(new Range(-amount, amount));
    }
}
