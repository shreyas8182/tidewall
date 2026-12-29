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
        private sealed class Grenade { public Transform Body; public Vector3 From, To; public float Time; public bool Boss, Tnt; }
        private const float ThrowTime = 0.85f, BlastRadius = 2.4f;
        private sealed class Actor { public Character Body; public Pose Pose; public RivalType Type; }
        private struct Drifter { public Transform Body; public float Height, Phase; public Quaternion Rest; }

        public CameraRig rig;
        public SkyLight sky;
        public Effects effects;
        public Character player, arms;
        /// <summary>Four spots for each rival type, in RivalType order.</summary>
        public Character[] rivals;
        public BossView boss;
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
        private int nextGold, stage, rolled;
        private Vector3 anchor;
        private float run, tuck, roll, throwing, nextTracer, nextShell, nextRunShot, nextRunHit;
        private readonly List<Grenade> grenades = new List<Grenade>();
        private readonly List<int> caught = new List<int>();

        public void Init(Hud hud, Sfx sfx)
        {
            this.hud = hud;
            this.sfx = sfx;
            drifters = new Drifter[floating.Length];
            for (var i = 0; i < floating.Length; i++)
                drifters[i] = new Drifter { Body = floating[i], Height = floating[i].position.y, Phase = i * 2.7f, Rest = floating[i].rotation };
            rig.Depth = Depth;
            ResetView();
        }

        /// <summary>
        /// Distance to what the player is aiming at: a boat under the crosshair, or else the nearest place a rival can stand.
        /// It must not depend on who is up right now, or standing up and ducking would use different distances and the view would creep.
        /// </summary>
        public float Depth(Ray ray)
        {
            if (boss.gameObject.activeSelf && boss.Cast(ray, out _, out var far)) return far;
            foreach (var pair in boats) if (pair.Value.Hit(ray, out var p)) return Vector3.Distance(ray.origin, p);
            float best = 360, found = 10;
            for (var spot = 0; spot < 3; spot++)
            {
                var to = World.Spot(stage, spot) + Vector3.up * 1.35f - ray.origin;
                var angle = Vector3.Angle(ray.direction, to);
                if (angle < best) { best = angle; found = to.magnitude; }
            }
            return found;
        }

        public void ResetView()
        {
            effects.Clear();
            for (var i = 0; i < actors.Length; i++) actors[i] = null;
            foreach (var c in rivals) if (c != null) c.gameObject.SetActive(false);
            foreach (var set in new[] { gold, barge, ferry }) foreach (var b in set) b.gameObject.SetActive(false);
            boss.gameObject.SetActive(false);
            effects.Glint(4, default, 0, rig.transform, 0);
            boats.Clear();
            Hurt = 0;
            sky.dusk = 0;
            self.Recoil = self.Hit = self.Reload = self.Run = self.Tuck = throwing = run = tuck = roll = 0;
            rig.Level();
            stage = 0;
            anchor = World.Base[0];
            ClearGrenades();
            nextShell = 6;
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
            if (round.Boss != null && round.Boss.Active && boss.gameObject.activeSelf && boss.Cast(ray, out var zone, out var reach))
                Take(reach, ShotTarget.Boss(zone), -ray.direction, zone == HitZone.Shield || zone == HitZone.Tnt ? Surface.Boat : Surface.Rival, zone == HitZone.Tnt ? boss.tnt.transform : zone == HitZone.Shield ? boss.transform : boss.captain.bones[zone == HitZone.Head ? Character.Head : Character.Chest]);
            foreach (var pair in boats)
                if (pair.Value.Hit(ray, out var p)) Take(Vector3.Distance(ray.origin, p), ShotTarget.Boat(pair.Key), -ray.direction, Surface.Boat, pair.Value.transform);
            return hit;
        }

        /// <summary>Smallest distance between a ray and a line segment, and how far along the ray it is.</summary>
        public static float NearSegment(Ray ray, Vector3 a, Vector3 b, out float along)
        {
            Vector3 u = ray.direction, v = b - a, w = ray.origin - a;
            float uv = Vector3.Dot(u, v), vv = Vector3.Dot(v, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w), det = vv - uv * uv;
            var s = Mathf.Clamp01(det < 1e-6f ? vw / vv : (vw - uv * uw) / det);
            var p = a + v * s;
            along = Vector3.Dot(p - ray.origin, u);
            return Vector3.Distance(ray.GetPoint(along), p);
        }

        // ---- Paint grenades ----

        private void ClearGrenades()
        {
            foreach (var g in grenades) Destroy(g.Body.gameObject);
            grenades.Clear();
        }

        /// <summary>Lobs a grenade at the rival cover nearest the crosshair, or at the deck if none is close.</summary>
        public bool Throw(Round round)
        {
            if (round.Moving || round.Over || !round.Player.TryThrow()) return false;
            var to = anchor + Quaternion.Euler(0, rig.transform.eulerAngles.y + Aim.x * 30, 0) * Vector3.forward * 9;
            to.y = 0;
            var best = 0.3f;
            for (var spot = 0; spot < actors.Length; spot++)
            {
                if (spot == SpawnDirector.FerrySpot && round.Director.Rivals[spot] == null) continue;
                var at = rig.Project(World.Spot(stage, spot) + Vector3.up);
                var d = at.z < 0 ? 9 : Vector2.Distance(at, Aim);
                if (d >= best) continue;
                best = d;
                to = World.Spot(stage, spot);
            }
            bool atBoss = false, atTnt = false;
            if (round.Boss != null && round.Boss.Active)
            {
                var at = rig.Project(boss.captain.ChestCenter);
                atBoss = at.z >= 0 && Mathf.Abs(at.x - Aim.x) < 0.35f && Vector2.Distance(at, Aim) < best + 0.1f;
                atTnt = atBoss && Vector2.Distance(rig.Project(boss.TntCenter), Aim) < Vector2.Distance(at, Aim) + 0.05f;
            }
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(0.13f, 0.17f, 0.13f);
            body.GetComponent<Renderer>().sharedMaterial = effects.Paint(World.Player);
            var from = anchor + new Vector3(0.1f, 1.55f, 0);
            body.transform.position = from;
            grenades.Add(new Grenade { Body = body.transform, From = from, To = atTnt ? boss.TntCenter : atBoss ? boss.captain.ChestCenter : new Vector3(Mathf.Clamp(to.x, -12.5f, 12.5f), 0.1f, Mathf.Min(to.z, 13.5f)), Boss = atBoss, Tnt = atTnt });
            throwing = 1;
            sfx.Play(Sound.Throw);
            return true;
        }

        private void TickGrenades(float dt, Round round)
        {
            for (var i = grenades.Count - 1; i >= 0; i--)
            {
                var g = grenades[i];
                g.Time += dt;
                if (g.Boss && round?.Boss != null && round.Boss.Active) g.To = g.Tnt ? boss.TntCenter : boss.captain.ChestCenter;
                var u = Mathf.Min(1, g.Time / ThrowTime);
                g.Body.position = Vector3.Lerp(g.From, g.To, u) + Vector3.up * (4 * 2.3f * u * (1 - u));
                g.Body.Rotate(520 * dt, 90 * dt, 0);
                if (Random.value < dt * 60) effects.Burst(g.Body.position, Vector3.up, World.Player, 1, 0.3f, 0.012f);
                if (u < 1) continue;
                Destroy(g.Body.gameObject);
                grenades.RemoveAt(i);
                if (g.Boss)
                {
                    effects.Burst(g.To, Vector3.up, World.Player, 90, 7.5f, 0.06f);
                    effects.Cloud(g.To, World.Player, 12, 1.6f, 2);
                    sfx.Play(Sound.Burst, Pan(g.To));
                    round?.Explode(System.Array.Empty<int>(), true, g.Tnt);
                    continue;
                }
                Blast(g.To, World.Player, 1);
                sfx.Play(Sound.Burst, Pan(g.To));
                caught.Clear();
                for (var spot = 0; spot < actors.Length; spot++)
                    if (Vector3.Distance(World.Spot(stage, spot), g.To) < BlastRadius) caught.Add(spot);
                round?.Explode(caught);
            }
        }

        /// <summary>A burst of paint on the deck, with mist, flying drops and splats all round.</summary>
        private void Blast(Vector3 at, Color color, float size)
        {
            at.y = 0.05f;
            effects.Burst(at, Vector3.up, color, (int)(90 * size), 7.5f * size, 0.045f);
            effects.Burst(at, Vector3.up, World.Hex(0x6b5646), 22, 5, 0.03f);
            effects.Cloud(at, color, 12, 1.5f * size, 1.7f * size);
            effects.AddSplat(new Vector3(at.x, 0.002f, at.z), Vector3.up, color, 2.4f * size);
            for (var i = 0; i < 6; i++)
            {
                var p = Random.insideUnitCircle * 2.2f * size;
                effects.AddSplat(new Vector3(at.x + p.x, 0.001f, at.z + p.y), Vector3.up, color, Random.Range(0.3f, 0.9f) * size);
            }
            rig.Shake(0.07f * size);
        }

        /// <summary>The fight around you: paint streaking overhead and shells landing out in the water.</summary>
        private void TickBattle(float dt, Round round)
        {
            if ((nextTracer -= dt) <= 0)
            {
                nextTracer = Random.Range(0.12f, 0.9f);
                var side = Random.value < 0.5f ? -1 : 1;
                var from = new Vector3(side * Random.Range(15f, 75f), Random.Range(1f, 4f), Random.Range(70f, 110f));
                var to = new Vector3(from.x - side * Random.Range(20f, 90f), Random.Range(26f, 60f), Random.Range(25f, 60f));
                var color = Random.value < 0.6f ? World.Hex(0xffa040) : Random.value < 0.5f ? World.Hex(0xb45cff) : World.Player;
                for (var i = 0; i < 3; i++) effects.Shoot(Vector3.LerpUnclamped(from, to, -0.05f * i), Vector3.LerpUnclamped(from, to, 1 - 0.05f * i), color * 1.5f, null, 1.5f, 3.6f);
            }
            if (round == null || round.Over) return;
            if ((nextShell -= dt) <= 0)
            {
                nextShell = Random.Range(5f, 9f);
                var at = new Vector3(Random.Range(-24f, 24f), World.Water, Random.Range(18f, 34f));
                effects.Burst(at, Vector3.up, World.Hex(0xe8eef0), 70, 9, 0.13f);
                effects.Burst(at, Vector3.up, Random.value < 0.5f ? World.Hex(0xff8a1f) : World.Hex(0xb45cff), 40, 8, 0.12f);
                effects.Cloud(at, World.Hex(0xd8dee0), 8, 3, 4);
                rig.Shake(0.02f);
                sfx.Play(Sound.Boom, Pan(at), 0.7f);
            }
            if (round.Moving && round.MoveProgress < 0.88) CoveringFire(dt);
        }

        /// <summary>Paint aimed at the player while they roll. All of it hits the far side of the cover or goes over the top: nothing lands on them.</summary>
        private void CoveringFire(float dt)
        {
            var color = Random.value < 0.5f ? World.Hex(0xff8a1f) : World.Hex(0xb45cff);
            var ahead = Mathf.Sign(run) * Random.Range(-0.2f, 2.2f);
            var from = World.Spot(stage, Random.Range(0, 3)) + new Vector3(Random.Range(-0.6f, 0.6f), 1.35f, 0.4f);
            if ((nextRunShot -= dt) <= 0)
            {
                nextRunShot = Random.Range(0.12f, 0.26f);
                effects.Shoot(from, new Vector3(anchor.x + ahead * 2.5f, Random.Range(4.4f, 6f), -4), color, null, 0.3f); // well over the camera
                sfx.Play(Sound.RivalShot, Pan(from), 0.35f);
            }
            if ((nextRunHit -= dt) > 0) return;
            nextRunHit = Random.Range(0.16f, 0.32f);
            var wall = new Vector3(anchor.x + ahead, Random.Range(0.55f, 0.93f), World.Base[1].z + 0.62f);
            effects.Shoot(from, wall, color, () =>
            {
                effects.Burst(wall + Vector3.up * 0.08f, new Vector3(0, 0.6f, 0.8f), color, 14, 2.1f);
                effects.Burst(wall, Vector3.forward, World.Hex(0xa8937a), 8, 1.6f, 0.012f);
                sfx.Play(Sound.Wall, Pan(wall), 0.4f);
            }, 0.2f);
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
            if (target.Kind == TargetKind.Boss) { point = target.Zone == HitZone.Tnt ? boss.TntCenter : boss.captain.ChestCenter; return boss.gameObject.activeSelf; }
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
            effects.Burst(from, rig.transform.forward, World.Player, 3, 1.2f, 0.008f);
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
                        if (actors[e.Spot] != null) actors[e.Spot].Body.gameObject.SetActive(false);
                        var place = World.Spot(stage, e.Spot);
                        body.transform.SetPositionAndRotation(place, Quaternion.LookRotation(World.Base[stage] - place));
                        body.gameObject.SetActive(true);
                        actors[e.Spot] = new Actor { Body = body, Type = e.Rival, Pose = new Pose { Aim = rig.transform.position, Time = Random.value * 20, Alive = 1, Side = 1 } };
                        break;
                    case EventType.RivalAim:
                        sfx.Play(e.Rival == RivalType.Sharpshooter ? Sound.GlintFast : Sound.Glint, Pan(World.Spot(stage, e.Spot) + Vector3.up * 1.4f));
                        break;
                    case EventType.RivalFire: RivalFire(round, e.Spot, e.AtPlayer); break;
                    case EventType.RivalHit: RivalHit(round, e); break;
                    case EventType.ShieldBlock: hud.Callout("Blocked. Aim for the head", Tone.Bad); break;
                    case EventType.ComboReset:
                        if (e.From >= 1.5) sfx.Play(Sound.ComboLost);
                        break;
                    case EventType.PlayerHit: hud.Callout(e.Health == 1 ? "Hit. One health left" : "Hit", Tone.Bad); break;
                    case EventType.BoatSpawn: BoatSpawn(e); break;
                    case EventType.BoatHit: BoatHit(e); break;
                    case EventType.FerryDrop: hud.Callout("Sharpshooter dropped on the pier", Tone.Bad); hop = 1; break;
                    case EventType.BossSpawn:
                        effects.Clean(boss.transform);
                        boss.Begin(rig.transform.position);
                        hud.Alert("Final boss: the Iron Tide", "Hit the captain, or blow up the TNT on deck", World.Hex(0xff6a52));
                        sfx.Play(Sound.BoatHorn);
                        sfx.Music(2);
                        break;
                    case EventType.BossAim: sfx.Play(Sound.Spin, Pan(boss.transform.position)); hud.Callout("Get down!", Tone.Bad); break;
                    case EventType.BossFire:
                        boss.Kick();
                        Incoming(round, boss.captain.Muzzle, World.Paint(RivalType.Shield), e.AtPlayer, 1.7f);
                        break;
                    case EventType.BossHit: BossHit(round, e); break;
                    case EventType.BossDown: if (e.ByTnt) BossBlown(e); else BossDown(e); break;
                    case EventType.TntHit:
                        hud.Popup(rig.Project(boss.TntCenter + Vector3.up * 0.3f), e.Points, "TNT");
                        hud.HitMarker(e.Index == 0, false);
                        sfx.Hit(round.Scoring.Streak, false);
                        effects.Burst(boss.TntCenter, Vector3.up, World.Hex(0xffb347), 14, 3.4f, 0.03f);
                        if (e.Index > 0) hud.Callout(e.Index == 1 ? "TNT hit. One more" : $"TNT hit. {e.Index} more", Tone.Info);
                        break;
                    case EventType.FuseLit:
                        hud.Callout("Fuse lit. Get down!", Tone.Gold);
                        sfx.Play(Sound.Fuse, Pan(boss.TntCenter));
                        break;
                    case EventType.PhaseChange: break;
                    case EventType.MoveStart:
                        hud.Callout("Stay low! Rolling to new cover", Tone.Gold);
                        sfx.Play(Sound.Move);
                        nextRunShot = 0.25f;
                        nextRunHit = 0.4f;
                        rolled = 0;
                        ClearGrenades();
                        break;
                    case EventType.MoveDone:
                        hud.Callout(e.Index == 1 ? "Patched up. Sharpshooters fire fast" : "Patched up. Aim for the head", Tone.Info);
                        sfx.Play(Sound.Healed);
                        break;
                    case EventType.WipeStart: sfx.Play(Sound.Wipe); break;
                    case EventType.WipeDone: sfx.Play(Sound.Healed); hud.Callout("Wiped clean", Tone.Gold); hud.CleanVisor(); break;
                    case EventType.FinalPhase: hud.Callout("Last 10 seconds", Tone.Info); sfx.Play(Sound.Final); break;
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
            a.Pose.Side = Random.value < 0.5f ? -1 : 1;
            var p = a.Body.HeadCenter;
            if (e.ByBarrel || e.ByGrenade)
            {
                var paint = e.ByBarrel ? World.Barrel : World.Player;
                effects.AddSplat(a.Body.ChestCenter + Vector3.back * 0.16f, Vector3.back, paint, 0.5f, a.Body.bones[Character.Chest]);
                effects.Burst(p, Vector3.up, paint, 26, 3.4f, 0.028f);
            }
            hud.Popup(rig.Project(p + Vector3.up * 0.3f), e.Points, (e.Zone == HitZone.Head ? "HEADSHOT " : e.ByBarrel ? "SPLASH " : e.ByGrenade ? "GRENADE " : "") + (e.Risk ? "RISK" : ""));
            hud.HitMarker(e.Downed, e.Zone == HitZone.Head);
            sfx.Hit(round.Scoring.Streak, e.Zone == HitZone.Head);
        }

        private void RivalFire(Round round, int spot, bool atPlayer)
        {
            var a = actors[spot];
            if (a == null) return;
            a.Pose.Recoil = 1;
            Incoming(round, a.Body.Muzzle, World.Paint(a.Type), atPlayer);
        }

        private void BossHit(Round round, GameEvent e)
        {
            boss.Flinch();
            var captain = e.Zone != HitZone.Shield;
            var p = captain ? boss.captain.HeadCenter : boss.transform.position + Vector3.up * 2.6f;
            hud.Popup(rig.Project(p + Vector3.up * 0.5f), e.Points, e.Zone == HitZone.Head ? "HEADSHOT" : captain ? "CAPTAIN" : "");
            hud.HitMarker(e.Downed, e.Zone == HitZone.Head);
            sfx.Hit(round.Scoring.Streak, e.Zone == HitZone.Head);
            if (!captain) sfx.Play(Sound.Clang, Pan(p), 0.5f);
        }

        private void BossDown(GameEvent e)
        {
            var p = boss.transform.position + Vector3.up * 2;
            var red = World.Paint(RivalType.Shield);
            for (var i = -2; i <= 2; i++)
            {
                effects.Burst(p + Vector3.right * i * 2.2f, Vector3.up, i % 2 == 0 ? red : World.Hex(0xff8a1f), 70, 13, 0.16f);
                effects.Cloud(p + Vector3.right * i * 2.2f, World.Hex(0x3a3532), 9, 3.2f, 4.5f);
            }
            for (var i = 0; i < 12; i++) effects.AddSplat(new Vector3(Random.Range(-9f, 6f), 0.001f, Random.Range(9f, 13.5f)), Vector3.up, red, Random.Range(0.5f, 1.6f));
            effects.Glint(4, default, 0, rig.transform, time);
            rig.Shake(0.14f);
            hud.Popup(rig.Project(p + Vector3.up * 2), e.Points, "BOSS");
            hud.Callout("Iron Tide is going down", Tone.Gold);
            sfx.Play(Sound.Explosion);
            sfx.Play(Sound.Gold);
        }

        /// <summary>The TNT goes: a fireball, a wall of water, the boat in pieces, and a second blast from its tanks.</summary>
        private void BossBlown(GameEvent e)
        {
            var p = boss.TntCenter;
            boss.Blow();
            effects.Fireball(p, 2.3f);
            effects.Fireball(p + new Vector3(1.6f, 0.6f, 0.6f), 1.5f);
            // Sparks, splinters, and water thrown up all along the hull.
            effects.Burst(p, Vector3.up, World.Hex(0xffc35a), 90, 15, 0.045f);
            effects.Burst(p, Vector3.up, World.Hex(0x2a2522), 80, 12, 0.07f);
            for (var i = -3; i <= 3; i++) effects.Burst(new Vector3(p.x + i * 1.7f, World.Water, p.z - 1.2f), Vector3.up, World.Hex(0xe8eef0), 26, 8.5f - Mathf.Abs(i), 0.13f);
            // A ring of spray running out over the sea.
            for (var i = 0; i < 48; i++)
            {
                var a = i / 48f * Mathf.PI * 2;
                var way = new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a));
                effects.Burst(new Vector3(p.x, World.Water + 0.1f, p.z + 1) + way * 2.5f, way * 11, World.Hex(0xe8eef0), 2, 1, 0.10f);
            }
            for (var i = 0; i < 9; i++) effects.AddSplat(new Vector3(p.x + Random.Range(-6f, 6f), 0.001f, Random.Range(10f, 13.8f)), Vector3.up, World.Hex(0x14110f), Random.Range(0.6f, 1.7f));
            effects.Glint(4, default, 0, rig.transform, time);
            rig.Shake(0.14f);
            hud.Flash(World.Hex(0xffe2b0), 0.2f);
            hud.Popup(rig.Project(p + Vector3.up * 0.4f), e.Points, "BLOWN UP");
            hud.Callout("Iron Tide blown apart", Tone.Gold);
            sfx.Play(Sound.Blast);
            sfx.Play(Sound.Gold, 0, 0.6f);
        }

        private void Splash(Vector3 at, float size)
        {
            if (size < 0) { sfx.Play(Sound.Clang, Pan(at), 0.6f); rig.Shake(0.02f); return; }
            effects.Burst(at, Vector3.up, World.Hex(0xe8eef0), (int)(10 + 14 * size), 3.2f + 1.8f * size, 0.06f + 0.03f * size);
            sfx.Play(Sound.Splash, Pan(at), 1);
        }

        private void SecondBlast(Vector3 at)
        {
            effects.Fireball(at, 1.7f);
            effects.Burst(at, Vector3.up, World.Paint(RivalType.Shield), 80, 12, 0.11f); // its paint tanks
            rig.Shake(0.1f);
        }

        private void TickBoss(float dt, Round round)
        {
            var b = round?.Boss;
            if (b == null || !boss.gameObject.activeSelf) { hud.BossBar(0, false); return; }
            if (b.Blown)
            {
                hud.BossBar(0, false);
                boss.TickWreck(dt, effects, Splash, SecondBlast);
                return;
            }
            if (b.FuseLit)
            {
                effects.Burst(boss.FuseEnd, Vector3.up, World.Hex(0xffd27a), Random.value < dt * 90 ? 3 : 1, 2.2f, 0.022f);
                if (Random.value < dt * 30) effects.Fire(boss.FuseEnd, Vector3.up, 0.5f, 0.15f);
            }
            boss.Tick(dt, b, rig.Blend > 0.5f ? player.HeadCenter : rig.transform.position, time);
            hud.BossBar((float)b.Health / Config.Boss.Health, b.Active);
            var from = boss.captain;
            effects.Glint(4, Vector3.Lerp(from.Muzzle, from.HeadCenter, 0.2f), b.State == BossState.Charging ? 0.2f + 0.8f * (float)b.Charge : 0, rig.transform, time);
            // Smoke pours out as it takes damage.
            var hurt = 1 - (float)b.Health / Config.Boss.Health;
            if (hurt > 0.3f && Random.value < dt * 11 * hurt) effects.Cloud(boss.transform.TransformPoint(-3.2f, 3.4f, 0), World.Hex(0x201d1c), 1, 1.3f, 2.4f);
            if (b.State == BossState.Arriving && Random.value < dt * 40)
                effects.Burst(boss.transform.TransformPoint(6.2f, 0.3f, -1), Vector3.up, World.Hex(0xfff1df), 3, 3, 0.09f);
        }

        /// <summary>A rival paintball on its way: onto the player, or into the wall they are behind.</summary>
        private void Incoming(Round round, Vector3 from, Color color, bool atPlayer, float scale = 1)
        {
            var third = rig.Blend > 0.5f;
            effects.Puff(from);
            sfx.Play(Sound.RivalShot, Pan(from));
            if (atPlayer)
            {
                var to = third ? player.ChestCenter : rig.transform.position + new Vector3(0, -0.06f, 0.2f);
                effects.Shoot(from, to, color, () =>
                {
                    Hurt = 1;
                    self.Hit = 1;
                    self.Side = Random.value < 0.5f ? -1 : 1;
                    rig.Shake(0.09f);
                    hud.VisorSplat(color, third ? 2 : 4);
                    if (third) effects.AddSplat(player.ChestCenter + new Vector3(0, 0.05f, -0.15f), Vector3.back, color, 0.22f, player.bones[Character.Chest], 6);
                    sfx.Play(Sound.Hurt);
                }, 0.09f, scale);
                return;
            }
            if (round.Moving) return;
            // The wall takes it: paint on the edge nearest to where the player is hiding.
            var x = Mathf.Clamp(Random.Range(-0.85f, 0.85f) + (from.x - anchor.x) * 0.05f, -1.7f, 0.95f);
            var top = Random.value < 0.65f;
            var wall = top ? new Vector3(x, 1.02f, 0.62f + Random.value * 0.2f) : new Vector3(x, 0.75f + Random.value * 0.22f, 0.885f);
            wall += anchor;
            var normal = top ? new Vector3(0, 1, -0.12f).normalized : Vector3.forward;
            effects.Shoot(from, wall, color, () =>
            {
                effects.AddSplat(wall, normal, color, 0.26f);
                effects.Burst(wall, normal, color, 18, 2.4f);
                effects.Burst(wall, normal, World.Hex(0x9d9a94), 9, 1.8f, 0.012f);
                rig.Shake(0.03f);
                sfx.Play(Sound.Wall, 0, scale > 1 ? 0.45f : 1);
            }, 0.14f, scale);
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
            if (round != null) sky.dusk = Mathf.MoveTowards(sky.dusk, round.TimeLeft < Config.Timing.FinalPhase ? 1 : round.Stage * 0.28f, dt / 5);
            Hurt = Mathf.Max(0, Hurt - dt * 2.2f);
            var peek = round == null ? 0 : (float)round.Player.Peek;
            Travel(dt, round);
            rig.Tick(dt, peek, Aim, time, anchor, run);
            TickPlayer(dt, round, peek);
            for (var spot = 0; spot < actors.Length; spot++) TickRival(dt, spot, round?.Director.Rivals[spot]);
            TickBoats(dt, round);
            TickBoss(dt, round);
            TickGrenades(dt, round);
            TickBattle(dt, round);
            effects.Tick(dt);
        }

        /// <summary>Moves the player between walls in a string of low rolls, close behind the cover. Turning is tied to ground covered, so nothing slides.</summary>
        private void Travel(float dt, Round round)
        {
            stage = round?.Stage ?? 0;
            run = tuck = roll = 0;
            anchor = World.Base[stage];
            if (round == null || !round.Moving || stage + 1 >= World.Base.Length) return;
            var u = (float)round.MoveProgress;
            var next = World.Base[stage + 1];
            var away = Mathf.SmoothStep(0, 1, Mathf.Clamp01(u / 0.12f)) * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((u - 0.88f) / 0.12f)));
            run = Mathf.Sign(next.x - anchor.x) * Mathf.Max(0.001f, away);
            // Gentle at both ends and steady in between.
            var t = Mathf.Clamp01((u - 0.1f) / 0.8f);
            var gone = Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), 0.6f);
            var turns = Mathf.Abs(next.x - anchor.x) > 7 ? 4 : 2;
            var turned = gone * turns;
            var part = turned >= turns ? 1 : turned % 1;
            tuck = away * (1 - 0.35f * Mathf.Pow(Mathf.Abs(part * 2 - 1), 6)); // opens up a little between rolls
            roll = (turned >= turns ? turns : (int)turned + Mathf.SmoothStep(0, 1, part) * 0.4f + part * 0.6f) * 360;
            anchor = Vector3.Lerp(anchor, next, gone) + Vector3.back * (0.45f * away);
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
            throwing = Mathf.Max(0, throwing - dt * 2.4f);
            self.Tuck = tuck;
            var half = Mathf.FloorToInt(roll / 360 + 0.6f);
            if (tuck > 0.4f && half > rolled)
            {
                rolled = half; // a shoulder meets the deck
                sfx.Play(Sound.Roll, 0, 0.8f);
                effects.Burst(anchor + Vector3.up * 0.05f, Vector3.up, World.Hex(0xb9a890), 12, 1.3f, 0.014f);
                rig.Shake(0.012f);
            }
            self.Reload = round != null && round.Player.Reloading ? 1 - (float)(round.Player.ReloadLeft / Config.Player.ReloadTime)
                : round != null && round.Player.Wiping ? 0.5f + 0.3f * Mathf.Sin(time * 11) : throwing;

            var third = rig.Blend > 0.35f;
            player.gameObject.SetActive(third);
            arms.gameObject.SetActive(!third);
            RollBody(player.transform, anchor + Vector3.Lerp(new Vector3(-0.42f, 0, -0.12f), Vector3.zero, Mathf.Abs(run)), run, roll, tuck);
            if (third)
            {
                if (tuck > 0) self.Aim = Vector3.Lerp(self.Aim, player.transform.TransformPoint(0, 0.7f, 6), Mathf.Clamp01(tuck * 2));
                player.Apply(self);
                return;
            }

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

        /// <summary>Turns a curled-up body about its own middle, a little over one shoulder, travelling the way run points.</summary>
        public static void RollBody(Transform body, Vector3 foot, float run, float degrees, float tuck)
        {
            const float middle = 0.42f;
            var over = Mathf.Pow(Mathf.Sin(degrees * 0.5f * Mathf.Deg2Rad), 2); // 1 when upside down, where a rounded back sits lower
            var turn = Quaternion.Euler(0, 90 * run, 0) * Quaternion.Euler(degrees, 0, 0) * Quaternion.Euler(0, 0, 16 * tuck * over);
            body.SetPositionAndRotation(foot + Vector3.up * (middle - 0.1f * over * tuck) - turn * Vector3.up * middle, turn);
        }

        private void TickRival(float dt, int spot, Rival rival)
        {
            var a = actors[spot];
            if (a == null) return;
            if (rival == null && a.Pose.Down <= 0 && a.Pose.Rise > 0)
            {
                // Falling back: sink behind the cover instead of vanishing.
                a.Pose.Rise = Mathf.Max(0, a.Pose.Rise - dt * 3.5f);
                a.Pose.Ready = 0;
                a.Body.Apply(a.Pose);
                a.Body.SetLensGlow(0);
                effects.Glint(spot, default, 0, rig.transform, time);
                hud.RivalBar(spot, default, 0, 0);
                return;
            }
            if (rival == null)
            {
                hud.RivalBar(spot, default, 0, 0);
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
                a.Body.transform.position = World.Spot(stage, spot) + Vector3.up * (Mathf.Sin(hop * Mathf.PI) * 0.7f);
            }
            a.Body.Apply(p);
            var over = rig.Project(a.Body.HeadCenter + Vector3.up * 0.34f);
            var near = Mathf.Clamp01(1.6f - Vector2.Distance(over, Aim) * 5);
            hud.RivalBar(spot, over, (float)rival.Health / rival.MaxHealth, down || !rival.Exposed || over.z < 0 ? 0 : rival.Health < rival.MaxHealth ? 1 : near);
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
