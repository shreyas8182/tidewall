using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Paint splats, droplets, pellets and warning glints. Everything is pooled.</summary>
    public sealed class Effects : MonoBehaviour
    {
        private const int MaxSplats = 90;
        private const float SplatLife = 25, TracerSpeed = 95;

        public Mesh quad, ball;
        public Material[] splats;
        public Material pellet, glint;
        public ParticleSystem drops, puffs, flames, fumes;

        private sealed class Splat { public Transform Body; public MeshRenderer Renderer; public float Age, Life, Size; }
        private sealed class Pellet { public Transform Body; public MeshRenderer Renderer; public Vector3 From, To; public float Time, Duration, Arc; public Action Done; }

        private readonly List<Splat> live = new List<Splat>();
        private readonly Stack<Splat> spare = new Stack<Splat>();
        private readonly List<Pellet> flying = new List<Pellet>();
        private readonly Stack<Pellet> sparePellets = new Stack<Pellet>();
        private readonly Dictionary<(int, Color), Material> tints = new Dictionary<(int, Color), Material>();
        private sealed class Wave { public MeshRenderer Renderer; public float Age, Life, From, To; public Color Color; }
        private readonly Wave[] waves = new Wave[6];
        private int nextWave;
        private Light flare;
        private const float Dim = 0.001f;
        private readonly MeshRenderer[] glints = new MeshRenderer[5];
        private static readonly int Tint = Shader.PropertyToID("_Tint");

        private void Awake()
        {
            for (var i = 0; i < glints.Length; i++)
            {
                glints[i] = Make("Glint", quad, new Material(glint));
                glints[i].enabled = false;
            }
            var ring = RingTexture();
            for (var i = 0; i < waves.Length; i++)
            {
                var look = new Material(flames.GetComponent<ParticleSystemRenderer>().sharedMaterial) { mainTexture = ring };
                waves[i] = new Wave { Renderer = Make("Shock ring", quad, look), Life = 1, Age = 1 };
                waves[i].Renderer.enabled = false;
            }
            flare = new GameObject("Muzzle light", typeof(Light)).GetComponent<Light>();
            flare.transform.SetParent(transform, false);
            flare.type = LightType.Point;
            flare.range = 7;
            flare.shadows = LightShadows.None;
            flare.intensity = Dim; // never switched off: switching lights on and off swaps shaders in the middle of a fight
        }

        private static Texture2D RingTexture()
        {
            const int size = 128;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++)
            {
                float r = new Vector2(x - size / 2 + 0.5f, y - size / 2 + 0.5f).magnitude / (size / 2f);
                var a = r > 0.96f ? 0 : Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.06f, 2)) + 0.25f * Mathf.Pow(Mathf.Clamp01(r / 0.86f), 5) * (r < 0.86f ? 1 : 0);
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a)));
            }
            t.Apply();
            return t;
        }

        /// <summary>A shock ring that races outwards and fades.</summary>
        public void Ring(Vector3 at, Vector3 facing, Color color, float size, float life)
        {
            var w = waves[nextWave++ % waves.Length];
            w.Renderer.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
            w.Age = 0; w.Life = life; w.From = size * 0.08f; w.To = size; w.Color = color;
            w.Renderer.enabled = true;
        }

        /// <summary>The flash at a muzzle: a lick of flame and a blink of light on whatever is near.</summary>
        public void MuzzleFlash(Vector3 at, Vector3 way, Color color, float size)
        {
            Fire(at + way * (size * 0.4f), way * 2, size, 0.06f);
            flare.transform.position = at + way * 0.3f;
            flare.color = color;
            flare.intensity = 9 * size;
        }

        private MeshRenderer Make(string label, Mesh mesh, Material material)
        {
            var o = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(transform, false);
            o.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        private Material Tinted(int key, Material source, Color color)
        {
            if (tints.TryGetValue((key, color), out var m)) return m;
            m = new Material(source);
            m.SetColor(Tint, color);
            return tints[(key, color)] = m;
        }

        /// <summary>A glowing paint material in this colour.</summary>
        public Material Paint(Color color)
        {
            color *= 1.8f;
            color.a = 1; // more than 1 would blend to black
            return Tinted(-1, pellet, color);
        }

        /// <summary>Sticks paint to a surface. Give a parent to make it move with that object.</summary>
        public void AddSplat(Vector3 point, Vector3 normal, Color color, float size, Transform parent = null, float life = SplatLife)
        {
            if (live.Count >= MaxSplats) Retire(0);
            var s = spare.Count > 0 ? spare.Pop() : null;
            if (s == null || s.Body == null)
            {
                var r = Make("Splat", quad, splats[0]);
                s = new Splat { Body = r.transform, Renderer = r };
            }
            var shape = UnityEngine.Random.Range(0, splats.Length);
            s.Renderer.sharedMaterial = Tinted(shape, splats[shape], color);
            s.Renderer.enabled = true;
            s.Body.SetParent(transform, false);
            s.Body.SetPositionAndRotation(point + normal * 0.006f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, UnityEngine.Random.value * 360));
            s.Body.localScale = Vector3.one * size;
            if (parent != null) s.Body.SetParent(parent, true);
            s.Age = 0; s.Life = life; s.Size = s.Body.localScale.x;
            live.Add(s);
        }

        private void Retire(int index)
        {
            var s = live[index];
            live.RemoveAt(index);
            if (s.Body == null) return;
            s.Renderer.enabled = false;
            s.Body.SetParent(transform, false);
            spare.Push(s);
        }

        /// <summary>Removes the paint stuck to one object, for when it is reused.</summary>
        public void Clean(Transform owner)
        {
            for (var i = live.Count - 1; i >= 0; i--) if (live[i].Body == null || live[i].Body.IsChildOf(owner)) Retire(i);
        }

        public void Clear()
        {
            for (var i = live.Count - 1; i >= 0; i--) Retire(i);
            foreach (var p in flying) { p.Renderer.enabled = false; sparePellets.Push(p); }
            flying.Clear();
            drops.Clear();
            puffs.Clear();
            flames.Clear();
            fumes.Clear();
            foreach (var g in glints) g.enabled = false;
            foreach (var w in waves) { w.Age = w.Life; w.Renderer.enabled = false; }
            flare.intensity = Dim;
        }

        public void Burst(Vector3 point, Vector3 normal, Color color, int count, float speed, float size = 0.018f)
        {
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (var i = 0; i < count; i++)
            {
                p.position = point;
                p.velocity = UnityEngine.Random.onUnitSphere * (speed * UnityEngine.Random.Range(0.3f, 1.3f)) + normal * (speed * 0.8f);
                p.startLifetime = UnityEngine.Random.Range(0.45f, 0.95f);
                p.startSize = size * 2 * UnityEngine.Random.Range(0.5f, 1.5f);
                p.startColor = color;
                drops.Emit(p, 1);
            }
        }

        /// <summary>A rolling cloud of coloured mist, for grenades and shells.</summary>
        public void Cloud(Vector3 at, Color color, int count, float spread, float size)
        {
            for (var i = 0; i < count; i++)
            {
                var out_ = UnityEngine.Random.insideUnitSphere;
                out_.y = Mathf.Abs(out_.y);
                var tint = Color.Lerp(color, new Color(0.55f, 0.52f, 0.5f), UnityEngine.Random.Range(0.25f, 0.7f));
                tint.a = 0.5f;
                puffs.Emit(new ParticleSystem.EmitParams
                {
                    position = at + out_ * spread * 0.4f, velocity = out_ * spread * 1.3f, startColor = tint,
                    startSize = size * UnityEngine.Random.Range(0.6f, 1.3f), startLifetime = UnityEngine.Random.Range(0.6f, 1.5f),
                }, 1);
            }
        }

        /// <summary>One lick of flame. It cools from white to red as it fades.</summary>
        public void Fire(Vector3 at, Vector3 velocity, float size, float life) =>
            flames.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life }, 1);

        /// <summary>Thick black smoke that rolls and spreads.</summary>
        public void Fume(Vector3 at, Vector3 velocity, float size, float life, float thick = 0.55f)
        {
            var shade = UnityEngine.Random.Range(0.09f, 0.30f);
            fumes.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = new Color(shade * 1.14f, shade, shade * 0.9f, thick) }, 1);
        }

        /// <summary>A fireball with smoke boiling up behind it.</summary>
        public void Fireball(Vector3 at, float size)
        {
            for (var i = 0; i < 34; i++)
            {
                var out_ = UnityEngine.Random.insideUnitSphere;
                out_.y = Mathf.Abs(out_.y) * 1.2f;
                Fire(at + out_ * size * 0.5f, out_ * size * 2.6f + Vector3.up * size * 0.5f, size * UnityEngine.Random.Range(0.7f, 1.5f), UnityEngine.Random.Range(0.45f, 1.15f));
            }
            for (var i = 0; i < 38; i++)
            {
                var out_ = UnityEngine.Random.insideUnitSphere;
                out_.y = Mathf.Abs(out_.y) * 1.6f;
                Fume(at + out_ * size * 0.7f, new Vector3(out_.x * size * 2.6f + 0.6f, out_.y * size * 2.2f + size * UnityEngine.Random.Range(0.4f, 2.6f), out_.z * size * 2.2f), size * UnityEngine.Random.Range(0.7f, 1.6f), UnityEngine.Random.Range(1.8f, 4.2f), 0.3f); // thin, so what lingers is haze and not a black ball
            }
        }

        public void Puff(Vector3 at) => puffs.Emit(new ParticleSystem.EmitParams { position = at, startColor = new Color(1, 0.92f, 0.83f, 0.4f) }, 1);

        /// <summary>Sends a paintball along a slight arc, then calls back.</summary>
        public void Shoot(Vector3 from, Vector3 to, Color color, Action done, float maxTime, float scale = 1)
        {
            Pellet p;
            if (sparePellets.Count > 0) p = sparePellets.Pop();
            else
            {
                var r = Make("Pellet", ball, pellet);
                p = new Pellet { Body = r.transform, Renderer = r };
            }
            var d = Vector3.Distance(from, to);
            p.Renderer.sharedMaterial = Paint(color);
            p.Renderer.enabled = true;
            p.Body.SetPositionAndRotation(from, d > 0.001f ? Quaternion.LookRotation(to - from) : Quaternion.identity);
            p.Body.localScale = new Vector3(0.06f, 0.06f, 0.42f) * scale;
            p.From = from; p.To = to; p.Time = 0; p.Done = done;
            p.Duration = Mathf.Max(0.01f, Mathf.Min(maxTime, d / TracerSpeed));
            p.Arc = Mathf.Min(0.35f, d * 0.006f);
            flying.Add(p);
        }

        /// <summary>Strength 0 hides the glint. It swells and flickers as the shot gets close.</summary>
        public void Glint(int spot, Vector3 at, float strength, Transform view, float time)
        {
            var g = glints[spot];
            g.enabled = strength > 0;
            if (strength <= 0) return;
            var size = Vector3.Distance(at, view.position) * (0.045f + 0.085f * strength) * (0.82f + 0.18f * Mathf.Sin(time * (14 + strength * 34)));
            g.transform.SetPositionAndRotation(at, view.rotation * Quaternion.Euler(0, 0, (0.12f + time * 0.5f) * Mathf.Rad2Deg));
            g.transform.localScale = new Vector3(size * 1.25f, size, 1);
            g.sharedMaterial.SetColor(Tint, Color.Lerp(World.Hex(0xffd9a0), World.Hex(0xff5a3a), strength * strength) * (1.1f + strength * 1.6f));
        }

        public void Tick(float dt)
        {
            flare.intensity = Mathf.Max(Dim, flare.intensity * Mathf.Exp(-dt * 30));
            foreach (var w in waves)
            {
                if (w.Age >= w.Life) continue;
                w.Age += dt;
                var u = Mathf.Clamp01(w.Age / w.Life);
                w.Renderer.enabled = u < 1;
                w.Renderer.transform.localScale = Vector3.one * Mathf.Lerp(w.From, w.To, 1 - (1 - u) * (1 - u));
                w.Renderer.sharedMaterial.SetColor(Tint, w.Color * (1 - u) * (1 - u));
            }
            for (var i = flying.Count - 1; i >= 0; i--)
            {
                var p = flying[i];
                p.Time += dt;
                var u = Mathf.Min(1, p.Time / p.Duration);
                p.Body.position = Vector3.Lerp(p.From, p.To, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * p.Arc);
                if (u < 1) continue;
                p.Renderer.enabled = false;
                flying.RemoveAt(i);
                sparePellets.Push(p);
                p.Done?.Invoke();
            }
            for (var i = live.Count - 1; i >= 0; i--)
            {
                var s = live[i];
                s.Age += dt;
                var left = s.Life - s.Age;
                if (left <= 0 || s.Body == null) { Retire(i); continue; }
                if (left < 0.6f) s.Body.localScale = Vector3.one * (s.Size * left / 0.6f);
            }
        }
    }
}
