using Tidewall.Rules;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Draws the boss: the gunboat on the water, its captain, and the spinning gun.</summary>
    public sealed class BossView : MonoBehaviour
    {
        public const float Distance = 17.3f;
        private const float HeadRadius = 0.2f, BodyRadius = 0.34f;

        public BoatView boat;
        public Character captain;
        public Transform barrels;
        public Bounds[] armour;
        /// <summary>The crate of TNT on deck: what is drawn, and the box a shot has to hit.</summary>
        public GameObject tnt;
        public Bounds tntBox;
        /// <summary>Everything that is swapped for the wreck when it blows.</summary>
        public GameObject[] whole;
        public Wreck wreck;

        private Pose pose;
        private float speed;
        private bool blown;
        private Vector3 seat, thrown;
        private Quaternion facing;

        public Vector3 TntCenter => transform.TransformPoint(tntBox.center);
        public Vector3 FuseEnd => transform.TransformPoint(tntBox.center + new Vector3(0.1f, tntBox.extents.y + 0.12f, 0));

        public void Begin(Vector3 aim)
        {
            pose = new Pose { Rise = 1, Ready = 1, Aim = aim, Alive = 0.6f, Side = 1 };
            speed = 0;
            if (blown)
            {
                blown = false;
                captain.transform.localPosition = seat;
                captain.transform.localRotation = facing;
                captain.gameObject.SetActive(true);
                foreach (var part in whole) part.SetActive(true);
            }
            wreck.Hide();
            gameObject.SetActive(true);
        }

        /// <summary>Swaps the boat for its pieces and throws the captain clear, into the sea.</summary>
        public void Blow()
        {
            blown = true;
            seat = captain.transform.localPosition;
            facing = captain.transform.localRotation;
            thrown = new Vector3(2.6f, 9.5f, 3.4f);
            foreach (var part in whole) part.SetActive(false);
            wreck.Blow(TntCenter);
        }

        /// <summary>Moves the wreck and the captain's fall. Splash says where something hit the water and how big it was.</summary>
        public void TickWreck(float dt, Effects fx, System.Action<Vector3, float> splash, System.Action<Vector3> again)
        {
            wreck.Tick(dt, fx, splash, again);
            if (!captain.gameObject.activeSelf) return;
            thrown += Vector3.down * (9.8f * dt);
            captain.transform.position += thrown * dt;
            captain.transform.Rotate(new Vector3(200, 40, 0) * dt, Space.World);
            pose.Down = Mathf.Min(1, pose.Down + dt * 3);
            pose.Ready = 0;
            pose.Aim = captain.transform.position + captain.transform.forward * 5 + captain.transform.up;
            captain.Apply(pose);
            if (captain.transform.position.y > World.Water - 0.6f) return;
            splash?.Invoke(new Vector3(captain.transform.position.x, World.Water, captain.transform.position.z), 1);
            captain.gameObject.SetActive(false);
        }

        public void Kick() => pose.Recoil = 1;
        public void Flinch() => pose.Hit = 1;

        public void Tick(float dt, Boss boss, Vector3 aim, float time)
        {
            if (blown) return;
            boat.Sail((float)boss.X, Distance, 1, time, pose.Hit > 0 ? 1 - pose.Hit : -1);
            if (boss.CaptainOut)
            {
                pose.Down = Mathf.Min(1, pose.Down + dt * 1.6f);
                pose.Ready = 1 - pose.Down;
            }
            pose.Time += dt;
            pose.Aim = Vector3.Lerp(pose.Aim, aim, World.Damp(7, dt));
            pose.Recoil = Mathf.Max(0, pose.Recoil - dt * 9);
            pose.Hit = Mathf.Max(0, pose.Hit - dt * 3);
            captain.Apply(pose);
            speed = Mathf.MoveTowards(speed, boss.Attacking ? 1500 : 60, dt * 1900);
            barrels.Rotate(0, 0, speed * dt, Space.Self);
            captain.SetLensGlow((float)boss.Charge * 1.6f);
        }

        /// <summary>What a shot at the boat would hit, and how far away it is. Shield means the armour, Tnt the crate on deck.
        /// With the captain out the TNT is the only thing left to hit, so it gets a bigger box and comes first.</summary>
        public bool Cast(Ray ray, out HitZone zone, out float distance, bool tntLive = false)
        {
            zone = HitZone.Shield;
            distance = float.MaxValue;
            if (blown) return false;
            var local = new Ray(transform.InverseTransformPoint(ray.origin), transform.InverseTransformDirection(ray.direction));
            if (tntLive)
            {
                var wide = tntBox;
                wide.Expand(0.7f);
                if (wide.IntersectRay(local, out distance) && distance > 0) { zone = HitZone.Tnt; return true; }
                distance = float.MaxValue;
            }
            foreach (var box in armour) if (box.IntersectRay(local, out var d) && d > 0 && d < distance) distance = d;
            if (tntBox.IntersectRay(local, out var crate) && crate > 0 && crate < distance) { distance = crate; zone = HitZone.Tnt; }
            Vector3 head = captain.HeadCenter, hips = captain.bones[Character.Hips].position, chest = captain.ChestCenter;
            var along = Vector3.Dot(head - ray.origin, ray.direction);
            if ((ray.GetPoint(along) - head).magnitude < HeadRadius && along - 0.12f < distance) { distance = along - 0.12f; zone = HitZone.Head; }
            if (RoundView.NearSegment(ray, hips, chest, out var at) < BodyRadius && at - 0.16f < distance) { distance = at - 0.16f; zone = HitZone.Body; }
            return distance < float.MaxValue;
        }
    }
}
