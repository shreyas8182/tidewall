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

        private Pose pose;
        private float speed, sink;

        public void Begin(Vector3 aim)
        {
            pose = new Pose { Rise = 1, Ready = 1, Aim = aim, Alive = 0.6f, Side = 1 };
            speed = sink = 0;
            gameObject.SetActive(true);
        }

        public void Kick() => pose.Recoil = 1;
        public void Flinch() => pose.Hit = 1;

        public void Tick(float dt, Boss boss, Vector3 aim, float time)
        {
            boat.Sail((float)boss.X, Distance, 1, time, pose.Hit > 0 ? 1 - pose.Hit : -1);
            if (!boss.Active)
            {
                // Settles by the stern, rolling away from the pier.
                sink += dt;
                transform.position += Vector3.down * Mathf.Min(6, sink * sink * 0.16f);
                transform.rotation *= Quaternion.Euler(Mathf.Min(24, sink * 6), 0, Mathf.Min(16, sink * 4.5f));
                pose.Down = Mathf.Min(1, sink * 1.6f);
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

        /// <summary>What a shot at the boat would hit, and how far away it is. Shield means the armour.</summary>
        public bool Cast(Ray ray, out HitZone zone, out float distance)
        {
            zone = HitZone.Shield;
            distance = float.MaxValue;
            var local = new Ray(transform.InverseTransformPoint(ray.origin), transform.InverseTransformDirection(ray.direction));
            foreach (var box in armour) if (box.IntersectRay(local, out var d) && d > 0 && d < distance) distance = d;
            Vector3 head = captain.HeadCenter, hips = captain.bones[Character.Hips].position, chest = captain.ChestCenter;
            var along = Vector3.Dot(head - ray.origin, ray.direction);
            if ((ray.GetPoint(along) - head).magnitude < HeadRadius && along - 0.12f < distance) { distance = along - 0.12f; zone = HitZone.Head; }
            if (RoundView.NearSegment(ray, hips, chest, out var at) < BodyRadius && at - 0.16f < distance) { distance = at - 0.16f; zone = HitZone.Body; }
            return distance < float.MaxValue;
        }
    }
}
