using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Over the shoulder and low in cover, pushing in when the player peeks. There is a first-person view too. The rules never see it.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        private const float LookYaw = 0.1f, LookPitch = 0.05f, ThirdYaw = 0.2f, ThirdPitch = 0.09f;
        private static readonly Vector3 DuckEye = new Vector3(0, 1.19f, -0.6f), PeekEye = new Vector3(0, 1.52f, -0.5f),
            ThirdDuck = new Vector3(0.95f, 1.5f, -2.35f), ThirdPeek = new Vector3(0.62f, 1.8f, -1.75f), Chase = new Vector3(0.05f, 1.30f, -2.9f);

        public Camera View { get; private set; }
        public bool Third { get; set; }
        /// <summary>On the turret the view is always from behind: from the player's own eyes the gun would hide the fight.</summary>
        public bool Mounted { get; set; }
        /// <summary>0 first person, 1 third person.</summary>
        public float Blend { get; private set; }
        public float ShakeScale { get; set; } = 1;

        /// <summary>How far away the thing under the crosshair is. Without it the aim is not held while peeking.</summary>
        public System.Func<Ray, float> Depth { get; set; }

        /// <summary>0 to 1 through the middle of a roll: the camera ducks with the player and tips a little.</summary>
        public float Dip { get; set; }

        private float trauma, yaw, pitch, kick, drag;
        private Vector3 lastAnchor;
        // Holding the aim: the camera moves when the player stands up or ducks, so it turns to keep the same point under the crosshair.
        private Vector3 heldPoint;
        private Vector2 heldAim, lastAim, offset;
        /// <summary>How far the view is turned from normal to hold the aim, in radians.</summary>
        public float Turned => offset.magnitude;
        private bool holding;
        private float lastPeek, lastDirection;

        /// <summary>Forgets any held aim, for a new round.</summary>
        public void Level() { holding = false; offset = Vector2.zero; Dip = drag = 0; lastPeek = lastDirection = 0; }

        private static Vector2 Angles(Vector2 aim, float up, float b) => new Vector2(
            aim.x * Mathf.Lerp(LookYaw, ThirdYaw, b),
            Mathf.Lerp(-0.045f + 0.02f * (1 - up), Mathf.Lerp(-0.035f, -0.07f, up), b) + aim.y * Mathf.Lerp(LookPitch, ThirdPitch, b));

        private static Vector3 Eye(float up, float b) => Vector3.Lerp(Vector3.Lerp(DuckEye, PeekEye, up), Vector3.Lerp(ThirdDuck, ThirdPeek, up), b);

        private float Fov(float up, float b, float running)
        {
            // On narrow screens, widen the view so all the rivals stay in frame.
            var fov = Mathf.Lerp(Mathf.Lerp(50, 46, up), Mathf.Lerp(54, 42, up), b) + running * 9;
            var across = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.5f;
            return Mathf.Max(fov, 2 * Mathf.Atan(across / View.aspect) * Mathf.Rad2Deg);
        }

        private Vector3 Through(Vector2 aim, float fov)
        {
            var t = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            return new Vector3(aim.x * t * View.aspect, aim.y * t, 1).normalized;
        }

        /// <summary>Remembers the point under the crosshair, before the camera starts to move.</summary>
        private void Hold(Vector2 aim, Vector3 anchor, float up, float b)
        {
            var turn = Angles(aim, up, b) + offset;
            var ray = new Ray(Eye(up, b) + anchor, Character.Turn(turn.y, -turn.x, 0) * Through(aim, Fov(up, b, 0)));
            heldPoint = ray.GetPoint(Depth(ray));
            heldAim = aim;
            holding = true;
        }

        /// <summary>Yaw and pitch that put the held point back under the crosshair.</summary>
        private Vector2 Facing(Vector3 eye, float fov)
        {
            Vector3 to = (heldPoint - eye).normalized, d = Through(heldAim, fov);
            var reach = Mathf.Sqrt(d.y * d.y + d.z * d.z);
            var rise = Mathf.Asin(Mathf.Clamp(to.y / reach, -1, 1));
            return new Vector2(Mathf.Atan2(to.x, to.z) - Mathf.Atan2(d.x, reach * Mathf.Cos(rise)), rise - Mathf.Atan2(d.y, d.z));
        }

        private void Awake() => Setup();
        public void Setup() => View = GetComponent<Camera>();

        public void Shake(float amount) => trauma = Mathf.Min(0.14f, trauma + amount * ShakeScale);
        public void Recoil(float amount = 1) => kick = amount;
        /// <summary>A shake that goes past the usual limit, for the one big blast.</summary>
        public void Quake(float amount) => trauma = Mathf.Max(trauma, amount * ShakeScale);

        /// <summary>Anchor is where the player stands. Run is 0 to 1 while rolling to new cover, signed by direction: positive is to the right.</summary>
        public void Tick(float dt, float peek, Vector2 aim, float time, Vector3 anchor, float run)
        {
            var direction = peek > lastPeek ? 1 : peek < lastPeek ? -1 : 0;
            if (Depth != null && run == 0 && direction != 0 && direction != lastDirection)
                Hold(aim, anchor, Mathf.SmoothStep(0, 1, lastPeek), Mathf.SmoothStep(0, 1, Blend));
            if (direction != 0) lastDirection = direction;
            lastPeek = peek;
            Blend = Mathf.MoveTowards(Blend, Third || Mounted || run != 0 ? 1 : 0, dt / 0.35f);
            float up = Mathf.SmoothStep(0, 1, peek), b = Mathf.SmoothStep(0, 1, Blend), follow = World.Damp(24, dt);
            var running = Mathf.Abs(run);
            yaw += (aim.x * Mathf.Lerp(LookYaw, ThirdYaw, b) * (1 - running) - yaw) * follow;
            pitch += (aim.y * Mathf.Lerp(LookPitch, ThirdPitch, b) * (1 - running) - pitch) * follow;
            kick *= Mathf.Exp(-dt * 13);
            trauma *= Mathf.Exp(-dt * 5);
            float N(float k) => Mathf.Sin(time * k) * Mathf.Sin(time * k * 0.37f + 1.3f);

            var position = Eye(up, b);
            var fov = Fov(up, b, running);
            if (run != 0) { holding = false; offset *= 1 - running; lastDirection = 0; }
            if (holding)
            {
                offset = Facing(position + anchor, fov) - Angles(heldAim, up, b);
                offset = new Vector2(Mathf.Clamp(offset.x, -0.35f, 0.35f), Mathf.Clamp(offset.y, -0.35f, 0.35f));
                if (peek <= 0)
                {
                    holding = false;
                    offset = Vector2.ClampMagnitude(offset, 0.22f);
                }
            }
            // In cover the view eases back to normal, but only while the mouse is moving, so it is never felt.
            else offset *= Mathf.Exp(-2.5f * (aim - lastAim).magnitude);
            lastAim = aim;
            // Drop low and swing a little towards the new wall, so the roll and the cover in front of it are both in view.
            var heading = run * 26 * Mathf.Deg2Rad;
            position = Vector3.Lerp(position, Quaternion.Euler(0, heading * Mathf.Rad2Deg, 0) * Chase, running) + anchor;
            // It trails behind a fast mover and catches up as they slow, and drops with them into the roll.
            var pace = dt > 0 ? Mathf.Clamp((anchor.x - lastAnchor.x) / dt, -6, 6) : 0;
            lastAnchor = anchor;
            drag = running > 0 ? Mathf.Lerp(drag, pace * 0.16f, World.Damp(7, dt)) : 0;
            var dip = Dip * running;
            position += new Vector3(-drag * running, -0.24f * dip, 0.25f * dip);
            position += new Vector3(trauma * N(71) * 0.6f, trauma * N(83) * 0.6f + Mathf.Sin(time * 1.5f) * 0.003f, 0);
            var tilt = Mathf.Lerp(-0.045f + 0.02f * (1 - up), Mathf.Lerp(-0.035f, -0.07f, up), b) + pitch + offset.y + kick * 0.006f * ShakeScale + trauma * N(67) * 0.4f;
            transform.SetPositionAndRotation(position, Character.Turn(tilt, -yaw - offset.x - heading + trauma * N(59) * 0.4f, trauma * N(47) * 0.5f - Mathf.Sign(run) * dip * 0.045f));

            View.fieldOfView = fov;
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
