using System;

namespace Tidewall.Rules
{
    /// <summary>Plays the title-screen demo: waits, peeks, picks a target, and ducks before most shots land.</summary>
    public sealed class Bot
    {
        /// <summary>What it is aiming at. Kind is None when there is nothing to shoot.</summary>
        public ShotTarget Target { get; private set; }

        private double upFor, rest = 0.8, settle;
        private bool reloadSoon;

        /// <summary>onTarget says whether the crosshair is close enough. Returns true when it wants to shoot.</summary>
        public bool Step(Round round, double dt, bool onTarget)
        {
            var player = round.Player;
            var danger = false;
            foreach (var r in round.Director.Rivals) if (r != null && r.State == RivalState.Aiming && r.AimProgress > 0.82) danger = true;

            if (round.Boss != null && (round.Boss.State == BossState.Burst || round.Boss.Charge > 0.75)) danger = true;

            var next = Choose(round);
            if (next.Kind != Target.Kind || next.Id != Target.Id || next.Zone == HitZone.Tnt != (Target.Zone == HitZone.Tnt)) { Target = next; settle = 0; }
            var hasTarget = next.Kind != TargetKind.None;

            if (player.WantsPeek)
            {
                upFor += dt;
                if ((danger && upFor > 0.4) || player.Ammo == 0 || player.Overheated || upFor > 3.2 || (!hasTarget && upFor > 0.8))
                {
                    player.SetPeek(false);
                    reloadSoon |= player.Ammo < 3;
                    rest = player.Ammo < 3 ? 1.3 : 0.5;
                }
            }
            else
            {
                rest -= dt;
                if (reloadSoon && player.IsDucked) { player.RequestReload(); reloadSoon = false; }
                if (rest <= 0 && !player.Reloading && !player.Overheated && !danger && hasTarget) { player.SetPeek(true); upFor = 0; }
            }

            settle = onTarget && player.IsUp ? settle + dt : 0;
            if (settle < (player.Mounted ? 0.04 : 0.13)) return false;
            if (!player.Mounted) settle = -0.12; // the turret just keeps firing
            return true;
        }

        private static ShotTarget Choose(Round round)
        {
            var rivals = round.Director.Rivals;
            var best = -1;
            for (var i = 0; i < rivals.Length; i++)
            {
                var r = rivals[i];
                if (r == null || r.State == RivalState.Down || r.Exposure <= 0.5) continue;
                if (best < 0 || r.AimProgress > rivals[best].AimProgress) best = i;
            }
            var boat = round.Boats.Active.Find(b => b.Hit == null && Math.Abs(b.X) < 24 && !(b.Type == BoatType.Ferry && b.Dropped));
            if (boat != null && (best < 0 || boat.Type != BoatType.Gold)) return ShotTarget.Boat(boat.Id);
            if (best < 0 && round.Boss != null && round.Boss.Active && !round.Boss.FuseLit && round.Boss.State != BossState.Arriving) return ShotTarget.Boss(round.Boss.CaptainOut ? HitZone.Tnt : HitZone.Body);
            return best >= 0 ? ShotTarget.Rival(best, HitZone.Head) : ShotTarget.None;
        }
    }
}
