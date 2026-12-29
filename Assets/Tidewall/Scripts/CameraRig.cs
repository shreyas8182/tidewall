using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Moves one camera between the first-person eye and an over-the-shoulder position. The rules never see it.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        private const float Fov = 50, LookYaw = 0.1f, LookPitch = 0.05f;
        private static readonly Vector3 DuckEye = new Vector3(0, 1.19f, -0.6f), PeekEye = new Vector3(0, 1.52f, -0.5f),
            ThirdDuck = new Vector3(1.15f, 1.72f, -2.75f), ThirdPeek = new Vector3(1, 2.05f, -2.35f);

        public Camera View { get; private set; }
        public bool Third { get; set; }
        /// <summary>0 first person, 1 third person.</summary>
        public float Blend { get; private set; }
        public float ShakeScale { get; set; } = 1;

        private float trauma, yaw, pitch, kick;

        private void Awake() => View = GetComponent<Camera>();

        public void Shake(float amount) => trauma = Mathf.Min(0.14f, trauma + amount * ShakeScale);
        public void Recoil() => kick = 1;

        public void Tick(float dt, float peek, Vector2 aim, float time)
        {
            Blend = Mathf.MoveTowards(Blend, Third ? 1 : 0, dt / 0.35f);
            float up = Mathf.SmoothStep(0, 1, peek), b = Mathf.SmoothStep(0, 1, Blend), follow = World.Damp(14, dt);
            yaw += (aim.x * LookYaw - yaw) * follow;
            pitch += (aim.y * LookPitch - pitch) * follow;
            kick *= Mathf.Exp(-dt * 13);
            trauma *= Mathf.Exp(-dt * 5);
            float N(float k) => Mathf.Sin(time * k) * Mathf.Sin(time * k * 0.37f + 1.3f);

            var position = Vector3.Lerp(Vector3.Lerp(DuckEye, PeekEye, up), Vector3.Lerp(ThirdDuck, ThirdPeek, up), b);
            position += new Vector3(trauma * N(71) * 0.6f, trauma * N(83) * 0.6f + Mathf.Sin(time * 1.5f) * 0.003f, 0);
            var tilt = Mathf.Lerp(-0.045f + 0.02f * (1 - up), -0.075f, b) + pitch + kick * 0.006f * ShakeScale + trauma * N(67) * 0.4f;
            transform.SetPositionAndRotation(position, Character.Turn(tilt, -yaw + trauma * N(59) * 0.4f, trauma * N(47) * 0.5f));

            // On narrow screens, widen the view so all the rivals stay in frame.
            var across = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * 1.5f;
            View.fieldOfView = Mathf.Max(Fov, 2 * Mathf.Atan(across / View.aspect) * Mathf.Rad2Deg);
        }

        public Ray Aim(Vector2 aim) => View.ViewportPointToRay(new Vector3(aim.x * 0.5f + 0.5f, aim.y * 0.5f + 0.5f, 0));
        /// <summary>Screen position from -1 to 1. Z is negative behind the camera.</summary>
        public Vector3 Project(Vector3 point)
        {
            var v = View.WorldToViewportPoint(point);
            return new Vector3(v.x * 2 - 1, v.y * 2 - 1, v.z);
        }
    }
}
