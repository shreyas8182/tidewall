using System;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>The gunboat in torn pieces. Small ones fly, splash and sink; the bow and stern flood, tip up and go under burning.</summary>
    public sealed class Wreck : MonoBehaviour
    {
        /// <summary>Pieces in the boat's own space. The first two are the bow and the stern.</summary>
        public Transform[] pieces;
        public float[] sizes;
        public Light flash;

        private struct Flying { public Vector3 Home, At, Velocity, Axis; public Quaternion Turn; public float Spin, Trail; public bool Wet, Landed; }
        private Flying[] flying;
        private Vector3[] homes;
        private float age;
        private int secondary;
        private const float Gravity = 9.8f, Flood = 13;

        public bool Going => gameObject.activeSelf;

        private void Awake() => Remember();

        private void Remember()
        {
            if (homes != null) return;
            homes = new Vector3[pieces.Length];
            for (var i = 0; i < pieces.Length; i++) homes[i] = pieces[i].localPosition;
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Breaks the boat up where it is. Blast is the middle of the explosion.</summary>
        public void Blow(Vector3 blast)
        {
            Remember();
            gameObject.SetActive(true);
            flying = new Flying[pieces.Length];
            age = 0;
            secondary = 0;
            for (var i = 0; i < pieces.Length; i++)
            {
                var at = transform.TransformPoint(homes[i]);
                var away = at - blast;
                // Light pieces near the charge go fastest. The sea is behind the boat, so most of it goes that way.
                var speed = 15f / (1 + away.magnitude * 0.22f) / Mathf.Sqrt(Mathf.Max(0.35f, sizes[i])) * UnityEngine.Random.Range(0.75f, 1.2f);
                var velocity = (away.normalized + Vector3.up * UnityEngine.Random.Range(0.7f, 1.3f)).normalized * speed + UnityEngine.Random.insideUnitSphere * 1.5f;
                velocity.z = Mathf.Clamp(velocity.z + 1, -2.4f, 7);
                velocity.y = Mathf.Clamp(velocity.y, 3, 14);
                flying[i] = new Flying
                {
                    Home = at, At = at, Turn = transform.rotation, Velocity = velocity, Axis = UnityEngine.Random.onUnitSphere,
                    Spin = UnityEngine.Random.Range(90, 330) / Mathf.Max(0.6f, sizes[i]),
                };
            }
            Place();
        }

        private void Place()
        {
            for (var i = 0; i < pieces.Length; i++) pieces[i].SetPositionAndRotation(flying[i].At, flying[i].Turn);
        }

        /// <summary>Moves every piece on. Effects may be null for preview pictures.</summary>
        public void Tick(float dt, Effects fx, Action<Vector3, float> splash, Action<Vector3> again)
        {
            age += dt;
            if (flash != null)
            {
                flash.intensity = 260 * Mathf.Exp(-age * 5) + (age > 0.45f ? 130 * Mathf.Exp(-(age - 0.45f) * 6) : 0) + (age < Flood ? 9 * (0.7f + 0.3f * Mathf.Sin(age * 23) * Mathf.Sin(age * 9.1f)) * Mathf.Clamp01((Flood - age) / 4) : 0);
                flash.enabled = flash.intensity > 0.05f;
            }
            // The paint tanks at the stern cook off a moment later.
            if (secondary == 0 && age > 0.45f) { secondary = 1; again?.Invoke(flying[1].At + Vector3.up * 1.6f); }

            for (var i = 0; i < 2; i++) Sink(ref flying[i], i == 0 ? 1 : -1, dt, fx);
            for (var i = 2; i < pieces.Length; i++) Fly(ref flying[i], sizes[i], dt, fx, splash);
            Place();
        }

        /// <summary>Side is 1 for the bow and -1 for the stern: each floods at its torn end, so its other end lifts.</summary>
        private void Sink(ref Flying p, int side, float dt, Effects fx)
        {
            float jolt = Mathf.Exp(-age * 2.4f) * Mathf.Sin(Mathf.Min(age * 5, Mathf.PI)) * 0.9f, flood = Mathf.Clamp01((age - 0.5f) / (side > 0 ? Flood : Flood * 0.78f));
            var tip = Mathf.SmoothStep(0, 1, flood * 1.5f) * (side > 0 ? 58 : 40);
            var drift = side * (1 - Mathf.Exp(-age * 1.6f)) * 1.5f;
            var down = flood * flood * 8.5f - Mathf.SmoothStep(0, 1, flood * 2) * 0.7f;
            p.At = p.Home + new Vector3(drift, jolt - down + Mathf.Sin(age * 1.7f + side) * 0.07f * (1 - flood), age * 0.10f);
            p.Turn = Quaternion.Euler(side * 9 * flood + Mathf.Sin(age * 1.3f) * 1.5f, 0, side * (tip + jolt * 9)) * transform.rotation;
            if (fx == null) return;
            var torn = p.At - p.Turn * Vector3.right * (side * 1.7f);
            torn.y = Mathf.Max(torn.y, World.Water + 0.3f);
            var burning = Mathf.Clamp01((Flood * 0.8f - age) / 3);
            if (UnityEngine.Random.value < dt * 17 * burning) fx.Fire(torn + UnityEngine.Random.insideUnitSphere * 0.7f, Vector3.up * UnityEngine.Random.Range(1.2f, 2.6f), UnityEngine.Random.Range(0.8f, 1.7f), UnityEngine.Random.Range(0.4f, 0.8f));
            if (UnityEngine.Random.value < dt * 9 * burning) fx.Fume(torn + Vector3.up * 0.9f + UnityEngine.Random.insideUnitSphere * 0.5f, new Vector3(0.5f, UnityEngine.Random.Range(2f, 3.2f), 0.3f), UnityEngine.Random.Range(1.6f, 2.8f), UnityEngine.Random.Range(2.2f, 3.6f));
            // Air boiling out where the hull goes under.
            if (flood > 0.15f && flood < 1 && UnityEngine.Random.value < dt * 22) fx.Burst(new Vector3(torn.x + UnityEngine.Random.Range(-1.4f, 1.4f), World.Water + 0.05f, p.At.z - 1.6f), Vector3.up, World.Hex(0xe8eef0), 3, 1.3f, 0.09f);
        }

        private static void Fly(ref Flying p, float size, float dt, Effects fx, Action<Vector3, float> splash)
        {
            if (p.Landed) return;
            if (p.Wet)
            {
                p.Velocity = Vector3.Lerp(p.Velocity, new Vector3(0, -0.75f, 0), World.Damp(3.5f, dt));
                p.Spin *= Mathf.Exp(-dt * 2.2f);
                if (p.At.y < World.Water - 6) p.Landed = true;
            }
            else
            {
                p.Velocity += Vector3.down * (Gravity * dt);
                p.Velocity *= Mathf.Exp(-dt * 0.12f);
                // Burning bits leave a thin trail for the first second or so.
                p.Trail += dt;
                if (fx != null && p.Trail < 1.3f && UnityEngine.Random.value < dt * 20)
                {
                    fx.Fume(p.At, p.Velocity * 0.12f, 0.45f + size * 0.35f, UnityEngine.Random.Range(0.8f, 1.5f));
                    if (p.Trail < 0.8f) fx.Fire(p.At, p.Velocity * 0.4f, 0.35f + size * 0.3f, 0.25f);
                }
            }
            p.At += p.Velocity * dt;
            p.Turn = Quaternion.AngleAxis(p.Spin * dt, p.Axis) * p.Turn;
            if (p.Wet || p.Velocity.y > 0) return;
            if (p.At.z < World.PierEnd && Mathf.Abs(p.At.x) < World.PierHalfWidth && p.At.y < 0.12f + size * 0.12f)
            {
                p.Landed = true; // came down on the pier
                p.At.y = 0.1f + size * 0.12f;
                fx?.Fume(p.At, Vector3.up, 0.9f, 1.4f);
                splash?.Invoke(p.At, -size);
            }
            else if (p.At.y < World.Water)
            {
                p.Wet = true;
                p.Velocity *= 0.3f;
                splash?.Invoke(new Vector3(p.At.x, World.Water, p.At.z), size);
            }
        }
    }
}
