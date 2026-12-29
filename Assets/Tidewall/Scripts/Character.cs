using UnityEngine;

namespace Tidewall.Game
{
    public struct Pose
    {
        /// <summary>0 crouched behind cover, 1 standing to shoot.</summary>
        public float Rise;
        /// <summary>World point the marker points at.</summary>
        public Vector3 Aim;
        /// <summary>0 marker held low, 1 shouldered.</summary>
        public float Ready;
        /// <summary>Kick from firing and flinch from a hit. Both start at 1 and fade.</summary>
        public float Recoil, Hit;
        public float Down, Reload, Time;
        /// <summary>0 still, 1 sprinting. Stride is the running cycle in radians.</summary>
        public float Run, Stride;
        /// <summary>1 curled into a ball, for a roll. The caller turns the whole body.</summary>
        public float Tuck;
        /// <summary>Running bent double, below the top of the wall.</summary>
        public float Low;
        /// <summary>1 sliding in on one hip with the front leg out.</summary>
        public float Slide;
        /// <summary>In a roll, how straight each leg is: 0 folded, 1 thrown out.</summary>
        public float KickR, KickL;
        /// <summary>How firmly the left hand is planted, and where on the ground.</summary>
        public float Plant;
        public Vector3 Ground;
        /// <summary>Which side a hit came from, -1 to 1. It decides which way the body twists and falls.</summary>
        public float Side;
        /// <summary>0 for a body whose aim must not move by itself, 1 for natural sway and looking about.</summary>
        public float Alive;
    }

    /// <summary>Poses a whole body from a few numbers. Feet stay planted; arms always reach the marker.</summary>
    public sealed class Character : MonoBehaviour
    {
        public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, ArmR = 5, ForeR = 6, HandR = 7, ArmL = 8, ForeL = 9, HandL = 10,
            LegR = 11, ShinR = 12, FootR = 13, LegL = 14, ShinL = 15, FootL = 16;
        public static readonly int[] Parent = { -1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15 };

        private float upper = 0.285f, fore = 0.255f, thigh = 0.43f, shin = 0.42f;
        private static readonly Vector3 ForeGrip = new Vector3(0, 0.012f, 0.235f);

        public Transform[] bones;
        public Transform marker, muzzle, shield;
        public Renderer lens;
        /// <summary>Set while working a mounted gun: both hands go here, and the marker is put away.</summary>
        [System.NonSerialized] public Transform gripR, gripL;

        private readonly Quaternion[] unbind = new Quaternion[17];
        private Material lensMaterial;
        private Color lensColor;
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        public Vector3 HeadCenter => bones[Head].TransformPoint(0, 0.09f, 0.02f);
        public Vector3 ChestCenter => bones[Chest].TransformPoint(0, 0.05f, 0);
        public Vector3 Muzzle => muzzle.position;

        private void Awake() => Setup();

        /// <summary>Records the rest pose. The editor also calls this for preview pictures.</summary>
        public void Setup()
        {
            upper = bones[ForeR].localPosition.magnitude;
            fore = bones[HandR].localPosition.magnitude;
            thigh = bones[ShinR].localPosition.magnitude;
            shin = bones[FootR].localPosition.magnitude;
            for (var s = 1; s >= -1; s -= 2)
            {
                var arm = ArmDirection(s);
                unbind[s > 0 ? ArmR : ArmL] = unbind[s > 0 ? ForeR : ForeL] = Quaternion.Inverse(Frame(arm, Vector3.back));
                unbind[s > 0 ? LegR : LegL] = unbind[s > 0 ? ShinR : ShinL] = Quaternion.Inverse(Frame(Vector3.down, Vector3.forward));
                unbind[s > 0 ? HandR : HandL] = Quaternion.Inverse(Frame(arm, Vector3.forward));
            }
            if (lens == null || !Application.isPlaying) return;
            lensMaterial = lens.material;
            lensColor = lensMaterial.GetColor(Emission) / 0.021f;
        }

        public void SetLensGlow(float amount)
        {
            if (lensMaterial != null) lensMaterial.SetColor(Emission, lensColor * (0.021f + amount));
        }

        public void Apply(Pose p)
        {
            float rise = Smooth(p.Rise), down = Smooth(p.Down), t = p.Time, breathe = Mathf.Sin(t * 1.9f) * 0.006f;
            var local = transform.InverseTransformPoint(p.Aim);
            var yaw = Mathf.Clamp(Mathf.Atan2(-local.x, local.z), -0.7f, 0.7f) * (1 - down);
            // Two slow, uneven rhythms so no two soldiers move together.
            float drift = (Mathf.Sin(t * 0.73f) + 0.6f * Mathf.Sin(t * 1.31f + 2)) * p.Alive, shift = (Mathf.Sin(t * 0.47f + 1) + 0.4f * Mathf.Sin(t * 1.07f)) * p.Alive;
            var fall = down * (p.Side < 0 ? -1 : 1);
            var lunge = Mathf.Sin(Mathf.Min(1, p.Rise) * Mathf.PI) * 0.03f;

            bones[Hips].localPosition = new Vector3(0.02f * Mathf.Sin(t * 0.9f) * rise + shift * 0.028f * rise - fall * 0.16f + p.Hit * p.Side * -0.05f, Mathf.Lerp(0.33f, 0.885f, rise) - down * 0.42f + breathe - Mathf.Abs(shift) * 0.012f * rise,
                -(Mathf.Lerp(0.1f, 0.04f, rise) + p.Hit * 0.07f + down * 0.16f));
            if (p.Run > 0)
                bones[Hips].localPosition = Vector3.Lerp(bones[Hips].localPosition, new Vector3(0, Mathf.Lerp(0.80f, 0.60f, p.Low) + Mathf.Abs(Mathf.Sin(p.Stride)) * 0.05f, -0.10f * p.Low), p.Run);
            bones[Hips].localRotation = Turn(Mathf.Lerp(-0.35f, -0.08f, rise) - lunge, yaw * 0.45f + 0.32f * rise + fall * 0.5f, shift * -0.03f * rise + fall * 0.22f + Mathf.Sin(p.Stride) * 0.07f * p.Run);
            var lean = Mathf.Lerp(-0.52f, -0.1f, rise) + p.Hit * 0.28f + down * 0.35f;
            lean = Mathf.Lerp(lean, Mathf.Lerp(-0.42f, -0.95f, p.Low), p.Run);
            var twist = Mathf.Sin(p.Stride) * 0.16f * p.Run;
            bones[Spine].localRotation = Turn(lean * 0.5f, yaw * 0.2f - 0.1f * rise + twist + p.Hit * p.Side * 0.22f + fall * 0.25f, p.Hit * p.Side * 0.1f + fall * 0.2f + shift * 0.025f * rise);
            bones[Chest].localRotation = Turn(lean * 0.5f + breathe * 0.8f, yaw * 0.35f - 0.12f * rise + p.Hit * p.Side * 0.3f - twist * 1.6f, p.Hit * p.Side * 0.12f + fall * 0.2f);
            bones[Neck].localRotation = Turn(-lean * 0.5f, 0, 0);
            if (p.Slide > 0)
            {
                bones[Hips].localPosition = Vector3.Lerp(bones[Hips].localPosition, new Vector3(0.03f, 0.27f, -0.16f), p.Slide);
                bones[Hips].localRotation = Quaternion.Slerp(bones[Hips].localRotation, Turn(0.10f, 0.35f, -0.16f), p.Slide);
                bones[Spine].localRotation = Quaternion.Slerp(bones[Spine].localRotation, Turn(-0.12f, -0.15f, 0.08f), p.Slide);
                bones[Chest].localRotation = Quaternion.Slerp(bones[Chest].localRotation, Turn(-0.22f, -0.2f, 0.08f), p.Slide);
            }
            if (p.Tuck > 0)
            {
                // Knees to the chest, back rounded, chin in.
                bones[Hips].localPosition = Vector3.Lerp(bones[Hips].localPosition, new Vector3(0, 0.27f, -0.17f), p.Tuck);
                bones[Hips].localRotation = Quaternion.Slerp(bones[Hips].localRotation, Turn(-0.30f, 0, 0), p.Tuck);
                bones[Spine].localRotation = Quaternion.Slerp(bones[Spine].localRotation, Turn(-0.62f, 0, 0), p.Tuck);
                bones[Chest].localRotation = Quaternion.Slerp(bones[Chest].localRotation, Turn(-0.62f, 0, 0), p.Tuck);
                bones[Neck].localRotation = Quaternion.Slerp(bones[Neck].localRotation, Turn(-0.45f, 0, 0), p.Tuck);
            }

            var root = transform.rotation;
            Vector3 Dir(float x, float y, float z) => root * new Vector3(x, y, z);
            var up = Dir(0, 1, 0);

            // The head looks at the aim point, tipped onto the marker while it is shouldered.
            bones[Head].rotation = Quaternion.LookRotation(p.Aim - bones[Head].position, up)
                * TurnXyz(p.Hit * 0.45f + down * 0.3f - p.Reload * 0.35f + drift * 0.05f * (1 - p.Ready), p.Hit * p.Side * 0.4f + drift * 0.30f * (1 - p.Ready) * (1 - p.Run), -0.13f * p.Ready * rise + p.Hit * p.Side * 0.25f + fall * 0.35f);

            if (p.Tuck > 0) bones[Head].rotation = Quaternion.Slerp(bones[Head].rotation, bones[Neck].rotation * Turn(-0.45f, 0, 0), p.Tuck);

            // The marker is shouldered along the aim line, or held low across the chest.
            var chest = bones[Chest].rotation;
            var shoulder = bones[ArmR].position;
            var ready = Smooth(p.Ready) * (1 - down);
            var aim = (p.Aim - shoulder).normalized;
            aim = (aim + root * new Vector3(drift * 0.011f, shift * 0.009f + breathe * 0.8f * p.Alive, 0)).normalized;
            var right = Vector3.Cross(up, aim).normalized;
            var hasShield = shield != null;
            var high = shoulder + aim * (0.27f - p.Recoil * 0.045f) + up * (0.035f + p.Recoil * 0.008f - (hasShield ? 0.09f : 0)) + right * (hasShield ? 0.1f : -0.075f);
            var low = ChestCenter + chest * new Vector3(0.1f, Mathf.Lerp(-0.16f, -0.12f, p.Tuck), Mathf.Lerp(0.3f, 0.2f, p.Tuck));
            var highTurn = Quaternion.LookRotation(aim, up) * Turn(p.Recoil * 0.07f, 0, 0);
            var lowTurn = chest * Turn(0.75f + p.Reload * 0.25f, 0.55f, 0.35f * p.Reload);
            var held = Quaternion.Slerp(lowTurn, highTurn, ready);
            marker.SetPositionAndRotation(Vector3.Lerp(low, high, ready), held);

            Vector3 Held(float x, float y, float z) => held * new Vector3(x, y, z);
            Hold(1, marker.TransformPoint(0, -0.012f, -0.006f), Held(0.12f, 0.2f, 1), Held(0, 1, -0.2f), Dir(0.75f, -0.6f, -0.35f));
            if (gripR != null)
            {
                // Spade grips: a fist on each, thumbs up, elbows out.
                Hold(1, gripR.position, gripR.rotation * new Vector3(-0.1f, 0.1f, 1), gripR.up, Dir(0.9f, -0.5f, -0.4f));
                Hold(-1, Vector3.Lerp(ChestCenter + root * new Vector3(-0.12f, -0.12f, 0.26f), gripL.position, Smooth(p.Rise * 2.5f)), gripL.rotation * new Vector3(0.1f, 0.1f, 1), gripL.up, Dir(-0.9f, -0.5f, -0.4f));
            }
            else if (hasShield)
            {
                var at = ChestCenter + root * new Vector3(-0.1f, Mathf.Lerp(-0.05f, -0.02f, rise), 0.4f - p.Recoil * 0.02f - p.Hit * 0.1f);
                at.y = Mathf.Min(at.y, HeadCenter.y - 0.6f) - down * 0.3f;
                shield.SetPositionAndRotation(at, root * TurnXyz(-0.06f + down * 0.7f, yaw, down * 0.4f));
                Hold(-1, shield.TransformPoint(-0.02f, -0.04f, -0.07f), Dir(0.7f, 0.1f, 0.6f), up, Dir(-0.7f, -0.6f, -0.3f));
            }
            else
            {
                var loading = Mathf.Sin(Mathf.Min(1, p.Reload) * Mathf.PI);
                var grip = marker.TransformPoint(Vector3.Lerp(ForeGrip, new Vector3(-0.02f, 0.26f, 0.1f), loading));
                Vector3 along = Held(0.35f, 0.35f, 0.85f), axis = Held(0, 1, -0.05f);
                if (p.Plant > 0)
                {
                    // The palm goes flat on the deck and takes the weight.
                    var level = Vector3.ProjectOnPlane(p.Aim - transform.position, Vector3.up).normalized;
                    grip = Vector3.Lerp(grip, p.Ground, p.Plant);
                    along = Vector3.Slerp(along, level, p.Plant);
                    axis = Vector3.Slerp(axis, Vector3.Cross(Vector3.up, level), p.Plant);
                }
                Hold(-1, grip, along, axis, Dir(-0.7f, -0.75f, -0.2f));
            }

            for (var s = 1; s >= -1; s -= 2)
            {
                var foot = transform.TransformPoint(Mathf.Lerp(0.17f, 0.13f, rise) * s, 0.085f, s > 0 ? -Mathf.Lerp(0.22f, 0.2f, rise) : 0.12f);
                if (p.Run > 0)
                {
                    var cycle = p.Stride + (s > 0 ? 0 : Mathf.PI);
                    var step = transform.TransformPoint(0.09f * s, 0.085f + Mathf.Max(0, Mathf.Cos(cycle)) * 0.27f, Mathf.Sin(cycle) * 0.42f - 0.04f);
                    foot = Vector3.Lerp(foot, step, p.Run);
                }
                if (p.Slide > 0) foot = Vector3.Lerp(foot, transform.TransformPoint(s > 0 ? 0.06f : -0.10f, s > 0 ? 0.10f : 0.07f, s > 0 ? 0.62f : 0.02f), p.Slide);
                if (p.Tuck > 0)
                {
                    var folded = new Vector3(0.12f * s, 0.10f, s > 0 ? 0.16f : 0.22f);
                    var thrown = new Vector3(0.12f * s, -0.44f, s > 0 ? -0.22f : 0.10f);
                    foot = Vector3.Lerp(foot, transform.TransformPoint(Vector3.Lerp(folded, thrown, s > 0 ? p.KickR : p.KickL)), p.Tuck);
                }
                Reach(s > 0 ? LegR : LegL, s > 0 ? ShinR : ShinL, thigh, shin, foot, Dir(0.35f * s, 0, 1));
                // Running, the toe trails as the foot leaves the ground and lifts before it lands.
                var swing = Mathf.Sin(p.Stride + (s > 0 ? 0 : Mathf.PI));
                bones[s > 0 ? FootR : FootL].rotation = root * Turn((swing < 0 ? swing * 0.95f : swing * 0.35f) * p.Run, (s > 0 ? -0.45f : 0.1f) * (1 - p.Run) * (1 - p.Tuck), 0);
            }
        }

        /// <summary>How far each joint sits inside the body, from head to feet.</summary>
        private static readonly float[] Thick = { 0.13f, 0.13f, 0.15f, 0.10f, 0.04f, 0.09f, 0.05f, 0.05f, 0.09f, 0.05f, 0.05f, 0.10f, 0.065f, 0.085f, 0.10f, 0.065f, 0.085f };

        /// <summary>Drops or lifts the whole body so its lowest part just touches the deck. For rolls and slides, where that part keeps changing.</summary>
        public void Settle(float amount, float above)
        {
            var low = float.MaxValue;
            for (var i = 0; i < bones.Length; i++) low = Mathf.Min(low, bones[i].position.y - Thick[i]);
            low = Mathf.Min(low, HeadCenter.y - 0.14f);
            transform.position += Vector3.up * ((above - low) * amount);
        }

        private void Hold(int side, Vector3 grip, Vector3 along, Vector3 axis, Vector3 pole)
        {
            var hand = side > 0 ? HandR : HandL;
            var turn = Frame(along, axis) * unbind[hand];
            var palm = new Vector3(-0.866f * side, -0.5f, 0);
            Reach(side > 0 ? ArmR : ArmL, side > 0 ? ForeR : ForeL, upper, fore, grip - turn * (ArmDirection(side) * 0.082f + palm * 0.03f), pole);
            bones[hand].rotation = turn;
        }

        /// <summary>Bends a two-bone limb so its end reaches the target, with the joint pushed towards the pole.</summary>
        private void Reach(int a, int b, float la, float lb, Vector3 target, Vector3 pole)
        {
            var from = bones[a].position;
            var to = target - from;
            var d = Mathf.Clamp(to.magnitude, 0.08f, la + lb - 0.002f);
            to.Normalize();
            var side = Vector3.ProjectOnPlane(pole, to).normalized;
            var cos = Mathf.Clamp((la * la + d * d - lb * lb) / (2 * la * d), -1, 1);
            var mid = from + to * (la * cos) + side * (la * Mathf.Sqrt(1 - cos * cos));
            bones[a].rotation = Frame(mid - from, side) * unbind[a];
            bones[b].rotation = Frame(from + to * d - mid, side) * unbind[b];
        }

        private static Vector3 ArmDirection(int side) => new Vector3(0.5f * side, -0.866f, 0);
        private static Quaternion Frame(Vector3 direction, Vector3 pole) => Quaternion.LookRotation(direction, pole);
        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }

        /// <summary>Radians: positive x leans back, positive y turns left, positive z tips left.</summary>
        public static Quaternion Turn(float x, float y, float z) => Quaternion.Euler(-x * Mathf.Rad2Deg, -y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);
        public static Quaternion TurnXyz(float x, float y, float z) =>
            Quaternion.AngleAxis(-x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
    }
}
