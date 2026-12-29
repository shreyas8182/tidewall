using System;

namespace Tidewall.Rules
{
    public enum RivalType { Rookie, Sharpshooter, Shield }
    public enum RivalState { Hidden, Rising, Aiming, Firing, Ducking, Down }
    public enum BoatType { Gold, Barge, Ferry }
    public enum HitZone { Body, Head, Shield, Tnt }
    public enum TargetKind { None, Rival, Boat, Boss }

    /// <summary>What the raycast under the crosshair found. The renderer works this out; the rules only see this.</summary>
    public readonly struct ShotTarget
    {
        public readonly TargetKind Kind;
        /// <summary>Cover spot for a rival, id for a boat.</summary>
        public readonly int Id;
        public readonly HitZone Zone;

        private ShotTarget(TargetKind kind, int id, HitZone zone) { Kind = kind; Id = id; Zone = zone; }

        public static ShotTarget None => default;
        public static ShotTarget Rival(int spot, HitZone zone) => new ShotTarget(TargetKind.Rival, spot, zone);
        public static ShotTarget Boat(int id) => new ShotTarget(TargetKind.Boat, id, default);
        /// <summary>Head and Body are its captain. Shield is the boat itself. Tnt is the crate on its deck.</summary>
        public static ShotTarget Boss(HitZone zone) => new ShotTarget(TargetKind.Boss, 0, zone);
    }

    public enum EventType
    {
        Shot, DryFire, ReloadStart, ReloadDone, RivalSpawn, RivalAim, RivalFire, RivalHit, ShieldBlock,
        ComboReset, PlayerHit, BoatSpawn, BoatHit, FerryDrop, PhaseChange, FinalPhase, End,
        MoveStart, MoveDone, GrenadeThrow, WipeStart, WipeDone,
        BossSpawn, BossAim, BossFire, BossHit, BossDown, TntHit, FuseLit,
        Mounted, Overheat, Cooled, BackupIn, BackupShot,
        OrderGiven, OrderDone, OrderMissed,
    }

    /// <summary>Something that happened during a step. Only the fields that suit the type are set.</summary>
    public struct GameEvent
    {
        public EventType Type;
        /// <summary>Cover spot of the rival involved.</summary>
        public int Spot;
        public int BoatId;
        public RivalType Rival;
        public BoatType Boat;
        public OrderKind Order;
        public HitZone Zone;
        public ShotTarget Target;
        public int Points, Health, Index;
        public double From;
        /// <summary>RivalHit: the rival was aiming, so the risk bonus was paid.</summary>
        public bool Risk;
        /// <summary>RivalHit: this hit put the rival out.</summary>
        public bool Downed;
        /// <summary>RivalHit: caused by the barge's barrel, not by a direct shot.</summary>
        public bool ByBarrel;
        /// <summary>RivalHit: caught by a paint grenade.</summary>
        public bool ByGrenade;
        /// <summary>BossDown: the TNT blew the boat apart.</summary>
        public bool ByTnt;
        /// <summary>RivalFire: the shot reached the player instead of the wall.</summary>
        public bool AtPlayer;
        /// <summary>End: the clock ran out, so the player survived.</summary>
        public bool Survived;
    }

    /// <summary>Small seedable generator (mulberry32). Gives the same sequence as the web version.</summary>
    public sealed class SeededRandom
    {
        private uint state;

        public SeededRandom(uint seed) { state = seed; }

        public double Next()
        {
            unchecked
            {
                state += 0x6d2b79f5;
                var t = state;
                t = (t ^ (t >> 15)) * (t | 1);
                t ^= t + (t ^ (t >> 7)) * (t | 61);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        public double Between(Range range) => range.Min + (range.Max - range.Min) * Next();
        public int Index(int count) => (int)Math.Floor(Next() * count);
    }
}
