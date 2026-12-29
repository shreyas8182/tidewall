using System;

namespace Tidewall.Rules
{
    public enum OrderKind { None, Splats, Heads, Scopes }

    /// <summary>Short jobs from Overwatch that pay a bonus. They come at set moments, one at a time, and missing one costs nothing.</summary>
    public sealed class Orders
    {
        private readonly struct Job
        {
            public readonly int Stage, Goal, Bonus;
            public readonly double After, Time;
            public readonly OrderKind Kind;
            public Job(int stage, double after, OrderKind kind, int goal, double time, int bonus) { Stage = stage; After = after; Kind = kind; Goal = goal; Time = time; Bonus = bonus; }
        }

        private static readonly Job[] Jobs =
        {
            new Job(0, 8, OrderKind.Splats, 3, 15, 250),
            new Job(1, 3, OrderKind.Scopes, 2, 14, 400),
            new Job(1, 18, OrderKind.Heads, 1, 7, 250),
        };

        public OrderKind Kind { get; private set; }
        public int Done { get; private set; }
        public int Goal => job.Goal;
        public int Bonus => job.Bonus;
        /// <summary>1 when just given, 0 when time is up.</summary>
        public double Left => Kind == OrderKind.None ? 0 : left / job.Time;

        private readonly Action<GameEvent> emit;
        private Job job;
        private double left, inStage;
        private int next, stage;

        public Orders(Action<GameEvent> emit) { this.emit = emit; }

        public void Step(double dt, int at)
        {
            if (at != stage) { stage = at; inStage = 0; }
            inStage += dt;
            if (Kind != OrderKind.None)
            {
                if ((left -= dt) > 0) return;
                Kind = OrderKind.None;
                emit(new GameEvent { Type = EventType.OrderMissed });
                return;
            }
            while (next < Jobs.Length && Jobs[next].Stage < stage) next++;
            if (next >= Jobs.Length || Jobs[next].Stage != stage || inStage < Jobs[next].After) return;
            job = Jobs[next++];
            Kind = job.Kind;
            left = job.Time;
            Done = 0;
            emit(new GameEvent { Type = EventType.OrderGiven, Order = Kind, Index = job.Goal, Points = job.Bonus });
        }

        /// <summary>Drops the order without calling it missed, for when the player has to move.</summary>
        public void Cancel() => Kind = OrderKind.None;

        /// <summary>Counts a hit by the player. Returns the bonus if it finished the order.</summary>
        public int Hit(RivalType rival, HitZone zone, bool downed)
        {
            var counts = Kind == OrderKind.Splats && downed || Kind == OrderKind.Heads && zone == HitZone.Head || Kind == OrderKind.Scopes && downed && rival == RivalType.Sharpshooter;
            if (!counts || ++Done < job.Goal) return 0;
            Kind = OrderKind.None;
            return job.Bonus;
        }
    }
}
