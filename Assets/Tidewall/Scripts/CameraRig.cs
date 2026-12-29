using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Over the shoulder and low in cover, pushing in when the player peeks. There is a first-person view too. The rules never see it.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        private const float LookYaw = 0.1f, LookPitch = 0.05f, ThirdYaw = 0.2f, ThirdPitch = 0.09f;
        private static readonly Vector3 DuckEye = new Vector3(0, 1.19f, -0.6f), PeekEye = new Vector3(0, 1.52f, -0.5f),
            ThirdDuck = new Vector3(0.95f, 1.5f, -2.35f), ThirdPeek = new Vector3(0.62f, 1.8f, -1.75f), Chase = new Vector3(0.5f, 1.75f, -2.9f);

        public Camera View { get; private set; }
        public bool Third { get; set; }
        /// <summary>0 first person, 1 third person.</summary>
        public float Blend { get; private set; }
        public float ShakeScale { get; set; } = 1;

        private float trauma, yaw, pitch, kick;

        private void Awake() => Setup();
        public void Setup() => View = GetComponent<Camera>();

        public void Shake(float amount) => trauma = Mathf.Min(0.14f, trauma + amount * ShakeScale);
        public void Recoil() => kick = 1;

        /// <summary>Anchor is where the player stands. Run is 0 to 1 while dashing, signed by direction: positive is to the right.</summary>
        public void Tick(float dt, float peek, Vector2 aim, float time, Vector3 anchor, float run)
        {
            Blend = Mathf.MoveTowards(Blend, Third || run != 0 ? 1 : 0, dt / 0.35f);
            float up = Mathf.SmoothStep(0, 1, peek), b = Mathf.SmoothStep(0, 1, Blend), follow = World.Damp(24, dt);
            var running = Mathf.Abs(run);
            yaw += (aim.x * Mathf.Lerp(LookYaw, ThirdYaw, b) * (1 - running) - yaw) * follow;
            pitch += (aim.y * Mathf.Lerp(LookPitch, ThirdPitch, b) * (1 - running) - pitch) * follow;
            kick *= Mathf.Exp(-dt * 13);
            trauma *= Mathf.Exp(-dt * 5);
            float N(float k) => Mathf.Sin(time * k) * Mathf.Sin(time * k * 0.37f + 1.3f);

            var position = Vector3.Lerp(Vector3.Lerp(DuckEye, PeekEye, up), Vector3.Lerp(ThirdDuck, ThirdPeek, up), b);
            // Swing round behind the player for a run, like a camera operator keeping up.
            var heading = run * 62 * Mathf.Deg2Rad;
            position = Vector3.Lerp(position, Quaternion.Euler(0, heading * Mathf.Rad2Deg, 0) * Chase, running) + anchor;
            position.y += running * Mathf.Abs(Mathf.Sin(time * 9.5f)) * 0.035f;
            position += new Vector3(trauma * N(71) * 0.6f, trauma * N(83) * 0.6f + Mathf.Sin(time * 1.5f) * 0.003f, 0);
            var tilt = Mathf.Lerp(-0.045f + 0.02f * (1 - up), Mathf.Lerp(-0.035f, -0.07f, up), b) + pitch + kick * 0.006f * ShakeScale + trauma * N(67) * 0.4f;
            transform.SetPositionAndRotation(position, Character.Turn(tilt, -yaw - heading + trauma * N(59) * 0.4f, trauma * N(47) * 0.5f));

            // On narrow screens, widen the view so all the rivals stay in frame.
            var fov = Mathf.Lerp(Mathf.Lerp(50, 46, up), Mathf.Lerp(54, 42, up), b) + running * 8;
            var across = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.5f;
            View.fieldOfView = Mathf.Max(fov, 2 * Mathf.Atan(across / View.aspect) * Mathf.Rad2Deg);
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
