using System.Collections.Generic;
using Tidewall.Rules;
using UnityEngine;
using EventType = Tidewall.Rules.EventType;

namespace Tidewall.Game
{
    /// <summary>Draws a Round. Reads its state each frame and turns its events into sound, paint and HUD.</summary>
    public sealed class RoundView : MonoBehaviour
    {
        private const float HeadRadius = 0.155f, BodyRadius = 0.23f;

        private enum Surface { Sky, Water, Deck, Cover, Rival, Shield, Boat }
        private struct Hit { public ShotTarget Target; public Vector3 Point, Normal; public Surface Surface; public Transform Parent; }
        private sealed class Actor { public Character Body; public Pose Pose; public RivalType Type; }
        private struct Drifter { public Transform Body; public float Height, Phase; public Quaternion Rest; }

        public CameraRig rig;
        public SkyLight sky;
        public Effects effects;
        public Character player, arms;
        /// <summary>Four spots for each rival type, in RivalType order.</summary>
        public Character[] rivals;
        public BoatView[] gold, barge, ferry, sails;
        public float[] sailSpeeds;
        public Bounds[] blockers;
        public Transform[] floating;

        /// <summary>Where the crosshair points, -1 to 1 on both axes.</summary>
        public Vector2 Aim { get; set; }
        public float Hurt { get; private set; }

        private Hud hud;
        private Sfx sfx;
        private readonly Actor[] actors = new Actor[4];
        private readonly Dictionary<int, BoatView> boats = new Dictionary<int, BoatView>();
        private Drifter[] drifters;
        private Pose self;
        private Vector3 aimPoint = new Vector3(0, 1.4f, 12);
        private float time, hop;
        private int nextGold;

        public void Init(Hud hud, Sfx sfx)
        {
            this.hud = hud;
            this.sfx = sfx;
            drifters = new Drifter[floating.Length];
            for (var i = 0; i < floating.Length; i++)
                drifters[i] = new Drifter { Body = floating[i], Height = floating[i].position.y, Phase = i * 2.7f, Rest = floating[i].rotation };
            ResetView();
        }

        public void ResetView()
        {
            effects.Clear();
            for (var i = 0; i < actors.Length; i++) actors[i] = null;
            foreach (var c in rivals) if (c != null) c.gameObject.SetActive(false);
            foreach (var set in new[] { gold, barge, ferry }) foreach (var b in set) b.gameObject.SetActive(false);
            boats.Clear();
            Hurt = 0;
            sky.dusk = 0;
            self.Recoil = self.Hit = self.Reload = 0;
        }

        /// <summary>What is under the crosshair right now. The same test serves both camera views.</summary>
        private Hit Cast(Round round)
        {
            var ray = rig.Aim(Aim);
            var best = 400f;
            var hit = new Hit { Point = ray.GetPoint(best), Normal = -ray.direction };
            void Take(float d, ShotTarget target, Vector3 normal, Surface surface, Transform parent = null)
            {
                if (d <= 0 || d >= best) return;
                best = d;
                hit = new Hit { Target = target, Point = ray.GetPoint(d), Normal = normal, Surface = surface, Parent = parent };
            }

            if (ray.direction.y < 0)
            {
                var deck = -ray.origin.y / ray.direction.y;
                var p = ray.GetPoint(deck);
                if (Mathf.Abs(p.x) <= World.PierHalfWidth && p.z <= World.PierEnd) Take(deck, default, Vector3.up, Surface.Deck);
                Take((World.Water - ray.origin.y) / ray.direction.y, default, Vector3.up, Surface.Water);
            }
            foreach (var b in blockers) if (b.IntersectRay(ray, out var d)) Take(d, default, BoxNormal(b, ray.GetPoint(d)), Surface.Cover);

            for (var spot = 0; spot < actors.Length; spot++)
            {
                var rival = round.Director.Rivals[spot];
                if (actors[spot] == null || rival == null || rival.State == RivalState.Down || rival.Exposure <= 0) continue;
                var body = actors[spot].Body;
                var shield = body.shield;
                if (shield != null)
                {
                    var box = new Bounds(new Vector3(0, 0, -0.015f), new Vector3(0.66f, 0.9f, 0.09f));
                    var local = new Ray(shield.InverseTransformPoint(ray.origin), shield.InverseTransformDirection(ray.direction));
                    if (box.IntersectRay(local, out var d)) Take(d, ShotTarget.Rival(spot, HitZone.Shield), shield.forward, Surface.Shield, shield);
                }
                Vector3 head = body.HeadCenter, chest = body.ChestCenter, hips = body.bones[Character.Hips].position;
                var along = Vector3.Dot(head - ray.origin, ray.direction);
                var near = ray.GetPoint(along);
                if ((near - head).sqrMagnitude < HeadRadius * HeadRadius)
                    Take(along - 0.11f, ShotTarget.Rival(spot, HitZone.Head), (ray.GetPoint(along - 0.11f) - head).normalized, Surface.Rival, body.bones[Character.Head]);
                // With a shield up, only the head counts.
                if (NearSegment(ray, hips, Vector3.Lerp(chest, head, 0.35f), out var at) < BodyRadius)
                    Take(at - 0.14f, ShotTarget.Rival(spot, shield != null ? HitZone.Shield : HitZone.Body), -ray.direction, Surface.Rival, body.bones[Character.Chest]);
            }
            foreach (var pair in boats)
                if (pair.Value.Hit(ray, out var p)) Take(Vector3.Distance(ray.origin, p), ShotTarget.Boat(pair.Key), -ray.direction, Surface.Boat, pair.Value.transform);
            return hit;
        }

        /// <summary>Smallest distance between a ray and a line segment, and how far along the ray it is.</summary>
        private static float NearSegment(Ray ray, Vector3 a, Vector3 b, out float along)
        {
            Vector3 u = ray.direction, v = b - a, w = ray.origin - a;
            float uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w), det = vv - uv * uv;
            var s = Mathf.Clamp01(det < 1e-6f ? vw / vv : (vw - uv * uw) / det);
            var p = a + v * s;
            along = Vector3.Dot(p - ray.origin, u);
            return Vector3.Distance(ray.GetPoint(along), p);
        }

        private static Vector3 BoxNormal(Bounds b, Vector3 p)
        {
            var d = p - b.center;
            d = new Vector3(d.x / b.extents.x, d.y / b.extents.y, d.z / b.extents.z);
            float x = Mathf.Abs(d.x), y = Mathf.Abs(d.y), z = Mathf.Abs(d.z);
            return x > y && x > z ? new Vector3(Mathf.Sign(d.x), 0, 0) : y > z ? new Vector3(0, Mathf.Sign(d.y), 0) : new Vector3(0, 0, Mathf.Sign(d.z));
        }

        /// <summary>World position of something the demo player wants to shoot.</summary>
        public bool Locate(ShotTarget target, out Vector3 point)
        {
            point = default;
            if (target.Kind == TargetKind.Rival && actors[target.Id] != null)
            {
                var c = actors[target.Id].Body;
                point = c.shield != null ? c.HeadCenter : c.ChestCenter;
                return true;
            }
            if (target.Kind != TargetKind.Boat || !boats.TryGetValue(target.Id, out var boat)) return false;
            point = boat.TargetCenter;
            return true;
        }

        /// <summary>Fires if the rules allow it, and shows where the paint goes.</summary>
        public bool Fire(Round round)
        {
            var hit = default(Hit);
            if (!round.Shoot(() => (hit = Cast(round)).Target)) return false;
            var from = (rig.Blend > 0.5f ? player : arms).Muzzle;
            self.Recoil = 1;
            rig.Recoil();
            rig.Shake(0.012f);
            effects.Puff(from);
            sfx.Play(Sound.Shoot);
            effects.Shoot(from, hit.Point, World.Player, () => Land(hit), 0.16f);
            return true;
        }

        private void Land(Hit hit)
        {
            if (hit.Surface == Surface.Sky) return;
            var pan = Pan(hit.Point);
            if (hit.Surface == Surface.Water)
            {
                effects.Burst(hit.Point, Vector3.up, World.Hex(0xdff2f5), 12, 2.4f, 0.03f);
                sfx.Play(Sound.Splash, pan);
                return;
            }
            var boat = hit.Surface == Surface.Boat;
            effects.AddSplat(hit.Point, hit.Normal, World.Player, hit.Surface == Surface.Rival ? 0.26f : boat ? 1.3f : 0.34f, hit.Parent);
            effects.Burst(hit.Point, hit.Normal, World.Player, boat ? 24 : 14, boat ? 6 : 2.6f, boat ? 0.09f : 0.018f);
            sfx.Play(hit.Surface == Surface.Shield ? Sound.Clang : Sound.Splat, pan, hit.Surface == Surface.Rival ? 1 : 0.5f);
        }

        public void Handle(Round round, List<GameEvent> events)
        {
            foreach (var e in events)
            {
                switch (e.Type)
                {
                    case EventType.RivalSpawn:
                        var body = rivals[(int)e.Rival * 4 + e.Spot];
                        effects.Clean(body.transform);
                        body.gameObject.SetActive(true);
                        actors[e.Spot] = new Actor { Body = body, Type = e.Rival, Pose = new Pose { Aim = rig.transform.position, Time = Random.value * 20 } };
                        break;
                    case EventType.RivalAim:
                        sfx.Play(e.Rival == RivalType.Sharpshooter ? Sound.GlintFast : Sound.Glint, Pan(World.Cover[e.Spot] + Vector3.up * 1.4f));
                        break;
                    case EventType.RivalFire: RivalFire(e.Spot, e.AtPlayer); break;
                    case EventType.RivalHit: RivalHit(round, e); break;
                    case EventType.ShieldBlock: hud.Callout("Blocked. Aim for the head", Tone.Bad); break;
                    case EventType.ComboReset:
                        if (e.From >= 1.5) sfx.Play(Sound.ComboLost);
                        break;
                    case EventType.PlayerHit: hud.Callout(e.Health == 1 ? "Hit. One left" : "Hit", Tone.Bad); break;
                    case EventType.BoatSpawn: BoatSpawn(e); break;
                    case EventType.BoatHit: BoatHit(e); break;
                    case EventType.FerryDrop: hud.Callout("Sharpshooter dropped on the right", Tone.Bad); hop = 1; break;
                    case EventType.PhaseChange: hud.Callout(e.Index == 1 ? "Sharpshooters incoming" : "Shields up. Aim high", Tone.Info); break;
                    case EventType.FinalPhase: hud.Callout("Last 10 seconds", Tone.Info); sfx.Play(Sound.Final); sfx.Music(2); break;
                    case EventType.ReloadStart: sfx.Play(Sound.Reload); break;
                    case EventType.ReloadDone: sfx.Play(Sound.ReloadDone); break;
                    case EventType.DryFire: sfx.Play(Sound.Dry); hud.Callout("Empty. Duck to reload", Tone.Bad); break;
                }
            }
        }

        private void RivalHit(Round round, GameEvent e)
        {
            var a = actors[e.Spot];
            if (a == null) return;
            a.Pose.Hit = 1;
            var p = a.Body.HeadCenter;
            if (e.ByBarrel)
            {
                effects.AddSplat(a.Body.ChestCenter + Vector3.back * 0.16f, Vector3.back, World.Barrel, 0.5f, a.Body.bones[Character.Chest]);
                effects.Burst(p, Vector3.up, World.Barrel, 26, 3.4f, 0.028f);
            }
            hud.Popup(rig.Project(p + Vector3.up * 0.3f), e.Points, (e.Zone == HitZone.Head ? "HEAD " : e.ByBarrel ? "SPLASH " : "") + (e.Risk ? "RISK" : ""));
            hud.HitMarker(e.Downed, e.Zone == HitZone.Head);
            sfx.Hit(round.Scoring.Streak, e.Zone == HitZone.Head);
        }

        private void RivalFire(int spot, bool atPlayer)
        {
            var a = actors[spot];
            if (a == null) return;
            var from = a.Body.Muzzle;
            var color = World.Paint(a.Type);
            var third = rig.Blend > 0.5f;
            a.Pose.Recoil = 1;
            effects.Puff(from);
            sfx.Play(Sound.RivalShot, Pan(from));
            if (atPlayer)
            {
                var to = third ? player.ChestCenter : rig.transform.position + new Vector3(0, -0.06f, 0.2f);
                effects.Shoot(from, to, color, () =>
                {
                    Hurt = 1;
                    self.Hit = 1;
                    rig.Shake(0.09f);
                    hud.VisorSplat(color, third ? 2 : 4);
                    if (third) effects.AddSplat(player.ChestCenter + new Vector3(0, 0.05f, -0.15f), Vector3.back, color, 0.22f, player.bones[Character.Chest], 6);
                    sfx.Play(Sound.Hurt);
                }, 0.09f);
                return;
            }
            // The wall takes it: paint on the edge nearest to where the player is hiding.
            var x = Mathf.Clamp(Random.Range(-0.85f, 0.85f) + from.x * 0.05f, -1.7f, 0.95f);
            var top = Random.value < 0.65f;
            var wall = top ? new Vector3(x, 1.02f, 0.62f + Random.value * 0.2f) : new Vector3(x, 0.75f + Random.value * 0.22f, 0.885f);
            var normal = top ? new Vector3(0, 1, -0.12f).normalized : Vector3.forward;
            effects.Shoot(from, wall, color, () =>
            {
                effects.AddSplat(wall, normal, color, 0.26f);
                effects.Burst(wall, normal, color, 18, 2.4f);
                effects.Burst(wall, normal, World.Hex(0x9d9a94), 9, 1.8f, 0.012f);
                rig.Shake(0.03f);
                sfx.Play(Sound.Wall);
            }, 0.14f);
        }

        private void BoatSpawn(GameEvent e)
        {
            var boat = e.Boat == BoatType.Gold ? gold[nextGold++ % gold.Length] : e.Boat == BoatType.Barge ? barge[0] : ferry[0];
            effects.Clean(boat.transform);
            boat.gameObject.SetActive(true);
            if (boat.targetObject != null) boat.targetObject.SetActive(true);
            boats[e.BoatId] = boat;
            if (e.Boat == BoatType.Gold) hud.Alert("Gold speedboat", "500 points", World.Hex(0xffd257));
            else if (e.Boat == BoatType.Barge) hud.Alert("Paint barge", "Shoot the barrel", World.Hex(0xff7db6));
            else hud.Alert("Rival ferry", "Hit the flag to stop the drop", World.Hex(0xff8d7a));
            sfx.Play(e.Boat == BoatType.Gold ? Sound.BoatGold : Sound.BoatHorn);
        }

        private void BoatHit(GameEvent e)
        {
            if (!boats.TryGetValue(e.BoatId, out var boat)) return;
            var p = boat.TargetCenter;
            hud.HitMarker(true, false);
            if (e.Points > 0) hud.Popup(rig.Project(p + Vector3.up * 1.5f), e.Points, e.Boat == BoatType.Gold ? "GOLD" : "DROP STOPPED");
            if (boat.targetObject != null) boat.targetObject.SetActive(false);
            switch (e.Boat)
            {
                case BoatType.Gold:
                    effects.Burst(p, Vector3.up, World.Hex(0xffc53a), 60, 9, 0.12f);
                    hud.Callout("Gold boat", Tone.Gold);
                    sfx.Play(Sound.Gold);
                    break;
                case BoatType.Barge:
                    effects.Burst(p, Vector3.up, World.Barrel, 170, 17, 0.22f);
                    for (var i = 0; i < 16; i++) effects.AddSplat(new Vector3(Random.Range(-10f, 10f), 0.001f, Random.Range(7f, 13.5f)), Vector3.up, World.Barrel, Random.Range(0.5f, 1.7f));
                    rig.Shake(0.1f);
                    hud.Callout("Paint blast", Tone.Gold);
                    sfx.Play(Sound.Explosion);
                    break;
                default:
                    effects.Burst(p, Vector3.up, World.Hex(0xd3221f), 50, 7, 0.12f);
                    sfx.Play(Sound.Gold);
                    break;
            }
        }

        private float Pan(Vector3 p) => Mathf.Clamp(rig.Project(p).x, -1, 1);

        public void Tick(float dt, Round round)
        {
            time += dt;
            if (round != null) sky.dusk = Mathf.Clamp01(sky.dusk + (round.TimeLeft < Config.Timing.FinalPhase ? dt / 5 : -dt));
            Hurt = Mathf.Max(0, Hurt - dt * 2.2f);
            var peek = round == null ? 0 : (float)round.Player.Peek;
            rig.Tick(dt, peek, Aim, time);
            TickPlayer(dt, round, peek);
            for (var spot = 0; spot < actors.Length; spot++) TickRival(dt, spot, round?.Director.Rivals[spot]);
            TickBoats(dt, round);
            effects.Tick(dt);
        }

        private void TickPlayer(float dt, Round round, float peek)
        {
            aimPoint = Vector3.Lerp(aimPoint, rig.Aim(Aim).GetPoint(14), World.Damp(28, dt));
            self.Time = time;
            self.Rise = peek;
            self.Ready = Mathf.Max(0, peek * 1.15f - 0.15f);
            self.Aim = aimPoint;
            self.Recoil = Mathf.Max(0, self.Recoil - dt * 8);
            self.Hit = Mathf.Max(0, self.Hit - dt * 3.5f);
            self.Reload = round != null && round.Player.Reloading ? 1 - (float)(round.Player.ReloadLeft / Config.Player.ReloadTime) : 0;

            var third = rig.Blend > 0.35f;
            player.gameObject.SetActive(third);
            arms.gameObject.SetActive(!third);
            if (third) { player.Apply(self); return; }

            var low = 1 - peek;
            var yaw = Quaternion.Euler(0, rig.transform.eulerAngles.y, 0);
            var offset = new Vector3(0.09f + low * 0.03f, -1.755f + low * 0.05f + Mathf.Sin(time * 1.9f) * 0.003f, 0.2f - self.Recoil * 0.03f);
            arms.transform.SetPositionAndRotation(rig.transform.position + yaw * offset, yaw);
            var p = self;
            p.Rise = 1;
            p.Hit *= 0.3f;
            p.Ready = self.Reload > 0 ? 0.1f : 0.4f + 0.6f * self.Ready;
            arms.Apply(p);
        }

        private void TickRival(float dt, int spot, Rival rival)
        {
            var a = actors[spot];
            if (a == null) return;
            if (rival == null)
            {
                a.Body.gameObject.SetActive(false);
                actors[spot] = null;
                effects.Glint(spot, default, 0, rig.transform, time);
                return;
            }
            ref var p = ref a.Pose;
            var aiming = rival.State == RivalState.Aiming || rival.State == RivalState.Firing;
            var down = rival.State == RivalState.Down;
            p.Time += dt;
            p.Rise = down ? Mathf.Max(0.55f, p.Rise - dt * 0.6f) : (float)rival.Exposure;
            p.Ready += ((aiming ? 1 : rival.State == RivalState.Rising ? 0.45f : 0) - p.Ready) * World.Damp(13, dt);
            p.Recoil = Mathf.Max(0, p.Recoil - dt * 6);
            p.Hit = Mathf.Max(0, p.Hit - dt * 3);
            p.Down = down ? Mathf.Min(1, (float)(rival.Time / (Config.Rivals.DownTime * 0.8))) : 0;
            p.Aim = Vector3.Lerp(p.Aim, rig.Blend > 0.5f ? player.HeadCenter : rig.transform.position, World.Damp(9, dt));

            if (spot == SpawnDirector.FerrySpot)
            {
                hop = Mathf.Max(0, hop - dt * 1.6f);
                a.Body.transform.position = World.Cover[spot] + Vector3.up * (Mathf.Sin(hop * Mathf.PI) * 0.7f);
            }
            a.Body.Apply(p);
            var warn = rival.State == RivalState.Aiming ? 0.18f + 0.82f * (float)rival.AimProgress : 0;
            a.Body.SetLensGlow(warn * 1.4f);
            effects.Glint(spot, Vector3.Lerp(a.Body.Muzzle, a.Body.HeadCenter, 0.25f), warn, rig.transform, time);
        }

        private void TickBoats(float dt, Round round)
        {
            if (round != null)
            {
                List<int> gone = null;
                foreach (var pair in boats) if (round.Boats.Find(pair.Key) == null) (gone ??= new List<int>()).Add(pair.Key);
                if (gone != null) foreach (var id in gone) { boats[id].gameObject.SetActive(false); boats.Remove(id); }
                foreach (var b in round.Boats.Active)
                {
                    if (!boats.TryGetValue(b.Id, out var view)) continue;
                    view.Sail((float)b.X, -(float)b.Z, b.Direction, time, b.Hit.HasValue ? (float)b.Hit.Value : -1);
                    if (view.fast && Random.value < dt * 36)
                        effects.Burst(new Vector3((float)b.X + b.Direction * 1.4f, World.Water + 0.3f, -(float)b.Z - 1.1f), Vector3.up, World.Hex(0xfff1df), 2, 2.6f, 0.07f);
                }
            }
            for (var i = 0; i < sails.Length; i++)
            {
                var p = sails[i].transform.position;
                float edge = p.z * 1.05f, speed = sailSpeeds[i], x = p.x + speed * dt;
                if (Mathf.Abs(x) > edge) x = -Mathf.Sign(speed) * edge;
                sails[i].Sail(x, p.z, speed > 0 ? 1 : -1, time, -1);
            }
            foreach (var d in drifters)
            {
                var p = d.Body.position;
                d.Body.SetPositionAndRotation(new Vector3(p.x, d.Height + Mathf.Sin(time * 0.9f + d.Phase) * 0.12f, p.z),
                    Character.TurnXyz(Mathf.Sin(time * 0.8f + d.Phase) * 0.07f, 0, Mathf.Sin(time * 0.63f + d.Phase * 2) * 0.07f) * d.Rest);
            }
        }
    }
}
