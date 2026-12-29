using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>A boat on the water: bobbing, wake, waving flag, and the box a shot has to hit.</summary>
    public sealed class BoatView : MonoBehaviour
    {
        public Bounds target;
        /// <summary>The ferry's flag or the barge's drum. Hidden once hit.</summary>
        public GameObject targetObject;
        public MeshFilter flag;
        public bool fast;
        /// <summary>Lean from the wind, in radians.</summary>
        public float heel;

        private Mesh cloth;
        private Vector3[] rest, moved;

        private void Awake()
        {
            if (flag == null) return;
            cloth = flag.mesh;
            rest = cloth.vertices;
            moved = new Vector3[rest.Length];
        }

        public Vector3 TargetCenter => transform.TransformPoint(target.center);

        /// <summary>Hit is the time in seconds since the target was hit, or negative.</summary>
        public void Sail(float x, float z, int direction, float t, float hit)
        {
            var y = World.Water + Mathf.Sin(t * 1.3f - z) * 0.12f + (fast ? Mathf.Abs(Mathf.Sin(t * 5.2f)) * 0.22f : 0);
            var rock = hit >= 0 && hit < 1 ? Mathf.Sin(hit * 18) * 0.12f * (1 - hit) : 0;
            var pitch = fast ? 0.07f + Mathf.Sin(t * 5.2f) * 0.025f : Mathf.Sin(t * 0.8f - z) * 0.014f;
            transform.SetPositionAndRotation(new Vector3(x, y, z), Character.TurnXyz(Mathf.Sin(t * 0.9f - z) * 0.03f + rock + heel, direction > 0 ? 0 : Mathf.PI, pitch));
            if (cloth == null) return;
            for (var i = 0; i < rest.Length; i++)
            {
                moved[i] = rest[i];
                moved[i].z += Mathf.Sin(rest[i].x * 2.1f + t * 7) * 0.2f * Mathf.Min(1, -rest[i].x / 1.6f);
            }
            cloth.vertices = moved;
            cloth.RecalculateNormals();
        }

        public bool Hit(Ray ray, out Vector3 point)
        {
            var local = new Ray(transform.InverseTransformPoint(ray.origin), transform.InverseTransformDirection(ray.direction));
            var hit = target.IntersectRay(local, out var d) && d > 0;
            point = hit ? transform.TransformPoint(local.GetPoint(d)) : default;
            return hit;
        }
    }
}
