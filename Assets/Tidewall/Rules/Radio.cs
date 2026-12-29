using System;
using System.Collections.Generic;

namespace Tidewall.Rules
{
    /// <summary>
    /// Overwatch: a voice on the radio that watches the round and says what matters most, in one short line at a time.
    /// Urgent lines cut in (patient ones let an order finish first), minor ones wait for quiet or are dropped, and nothing is repeated too soon.
    /// </summary>
    public sealed class Radio
    {
        /// <summary>The line on air, or null.</summary>
        public string Line { get; private set; }
        /// <summary>Seconds the line has been on air.</summary>
        public double Age { get; private set; }
        /// <summary>Goes up with every new line.</summary>
        public int Count { get; private set; }

        private const int Chat = 0, Tip = 1, Threat = 2, Order = 3;
        private const double Gap = 0.5, Stale = 2.5, HeardEnough = 2;

        private readonly Dictionary<string, double> said = new Dictionary<string, double>();
        private double now, hold, quiet, ducked, lastThrow;
        private int weight, pendingWeight;
        private string pending;
        private double pendingUntil;
        private bool late;

        public static double HoldFor(string line) => 1.3 + line.Length * 0.042;

        /// <summary>Says a line unless its topic came up less than `again` seconds ago.</summary>
        private void Say(string topic, string line, int importance, double again = 1000, bool patient = false)
        {
            if (said.TryGetValue(topic, out var last) && now - last < again) return;
            if (Line == null && (quiet <= 0 || importance >= Threat) || Line != null && importance > weight && !(patient && weight >= Order)) Air(topic, line, importance);
            else if (importance >= pendingWeight || now > pendingUntil)
            {
                pending = topic + "|" + line;
                pendingWeight = importance;
                pendingUntil = now + (patient ? Stale * 2 : Stale);
            }
        }

        private void Air(string topic, string line, int importance)
        {
            said[topic] = now;
            Line = line;
            Age = 0;
            hold = HoldFor(line);
            weight = importance;
            Count++;
        }

        private static string Side(int spot) => spot == 0 ? "on your left" : spot == 1 ? "dead ahead" : spot == 2 ? "on your right" : "at the end of the pier";

        /// <summary>Reacts to something that just happened.</summary>
        public void Hear(Round round, GameEvent e)
        {
            switch (e.Type)
            {
                case EventType.RivalSpawn:
                    if (round.Moving) break;
                    if (e.Rival == RivalType.Sharpshooter && e.Spot < Config.Rivals.Spots) Say("purple", $"Purple sharpshooter {Side(e.Spot)}. Take that one first.", Threat, 11);
                    else if (e.Rival == RivalType.Shield) Say("shield", $"Shield {Side(e.Spot)}. Go for the head.", Threat, 13);
                    break;
                case EventType.PlayerHit:
                    if (e.Health > 2 || e.Health < 1) break;
                    Say("hurt", round.Player.Wipes > 0 ? "You are covered in paint. Duck, then press Q." : "One more and you are out. Stay low.", Threat, 9);
                    break;
                case EventType.MoveStart:
                    pending = null;
                    Say("move" + e.Index, e.Index == 1 ? "That wall is finished. Roll right!" : "Too hot here. Roll left, now!", Order);
                    break;
                case EventType.MoveDone:
                    if (e.Index == 1) Say("scopes", "Purple scopes out there. They fire fast, so duck on the glint.", Threat);
                    break;
                case EventType.BackupIn: Say("backup", "Backup on your left. They will cover the purple scopes.", Order); break;
                case EventType.BackupShot: if (e.Downed) Say("assist", "Backup dropped a sharpshooter. Push!", Chat, 9); break;
                case EventType.OrderGiven:
                    Say("order" + now, e.Order == OrderKind.Splats ? $"New order. Take out {e.Index} of them, quickly." : e.Order == OrderKind.Scopes ? $"New order. Drop {e.Index} purple scopes." : "New order. Give me one clean headshot.", Order);
                    break;
                case EventType.OrderDone: Say("done" + now, "Order complete. Nice shooting.", Threat); break;
                case EventType.BoatSpawn:
                    if (round.Boss != null && round.Boss.Active) break; // one ship at a time
                    if (e.Boat == BoatType.Gold) Say("gold", "Gold speedboat crossing. 500 if you hit it.", Threat, 20);
                    else if (e.Boat == BoatType.Barge) Say("barge", "Paint barge. Shoot the barrel while they are standing.", Threat, 20);
                    else Say("ferry", "Ferry coming in. Hit its flag, or it drops a sharpshooter.", Threat);
                    break;
                case EventType.FerryDrop: Say("drop", "One got off the ferry. End of the pier.", Threat); break;
                case EventType.BossSpawn: Say("boss", "Gunboat! Get on the turret. Take out the captain first.", Order + 1, 1000, true); break;
                case EventType.BossAim: Say("spin", "Its gun is spinning up. Get down!", Order, 8); break;
                case EventType.Overheat: Say("hot", "Turret is too hot. Duck and let it cool.", Threat, 8); break;
                case EventType.TntLocked: Say("locked", "Captain first. Then the TNT.", Threat, 6); break;
                case EventType.CaptainDown: Say("captain", "Captain is out! Now hit the TNT and blow that ship!", Order + 1); break;
                case EventType.FuseLit: Say("fuse", "Fuse is lit. Heads down!", Order); break;
                case EventType.BossDown: Say("sunk", "Direct hit! She is coming apart!", Order + 2); break;
                case EventType.FinalPhase: late = true; Say("late", "Ten seconds. Hold that wall.", Threat); break;
                case EventType.GrenadeThrow: lastThrow = now; break;
                case EventType.End:
                    pending = null;
                    Say("end", e.Survived ? "The pier is ours. Good work." : "You are out. Regroup and go again.", Order + 3);
                    break;
            }
        }

        /// <summary>Moves time on, and gives advice when things are calm.</summary>
        public void Step(Round round, double dt)
        {
            now += dt;
            Age += dt;
            quiet -= dt;
            if (Line != null && Age >= hold) { Line = null; quiet = Gap; }
            if (pending != null && now > pendingUntil) pending = null;
            if (pending != null && (Line == null ? quiet <= 0 : pendingWeight > weight && Age >= HeardEnough))
            {
                var cut = pending.IndexOf('|');
                Air(pending.Substring(0, cut), pending.Substring(cut + 1), pendingWeight);
                pending = null;
            }
            if (round.Over || round.Moving) { ducked = 0; return; }
            Say("hello", "This is Overwatch. I am your eyes. Watch here for my calls.", Threat);
            var player = round.Player;
            ducked = player.IsDucked ? ducked + dt : 0;
            if (Line != null || quiet > 0 || pending != null || late) return;

            var boss = round.Boss;
            if (boss != null && boss.Active)
            {
                if (boss.FuseLit) return;
                if (boss.CaptainOut) Say("tnt", "The TNT on her deck. Hold fire on it, or press G for a grenade.", Tip, 6);
                else if (boss.Age > 6) Say("aim", "Aim for the captain, behind the big gun.", Tip, 9);
                if (Line != null) return;
                if (ducked > 2.2 && !boss.CaptainOut && !boss.Attacking && !player.Overheated) Say("now", "Gun is quiet. Up you get, light them up!", Tip, 7);
                return;
            }
            int behind = 0, aiming = 0;
            foreach (var r in round.Director.Rivals)
            {
                if (r == null || r.State == RivalState.Down) continue;
                if (r.State == RivalState.Aiming) aiming++; else behind++;
            }
            if (ducked > 3.5 && aiming == 0 && !player.Reloading && !player.Wiping) Say("clear", "Nobody has you in their sights. Peek now.", Tip, 12);
            else if (behind >= 2 && player.Grenades > 0 && now > 10 && now - lastThrow > 12) Say("nade" + round.Stage, "They are hiding. Lob a grenade with G.", Tip);
            else if (round.Scoring.Streak >= 6 && !player.Mounted) Say("streak" + round.Stage, $"{round.Scoring.Streak} in a row. Keep it going.", Chat);
        }
    }
}
