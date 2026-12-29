using System;
using System.Collections.Generic;
using System.Linq;
using Tidewall.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Tidewall.Editor
{
    /// <summary>Builds the sandbag and plank walls, the rivals' barricades and the timber obstacles, all from code.</summary>
    internal static class Fortify
    {
        private sealed class Shape
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Index = new List<int>();
        }

        private static readonly Random random = new Random(11);
        private static float R(float from, float to) => from + (float)random.NextDouble() * (to - from);

        /// <summary>What stops paint, matching the walls below.</summary>
        public static IEnumerable<Bounds> Blockers =>
            World.Base.Skip(1).Select(b => new Bounds(b + new Vector3(-0.3f, 0.51f, 0.66f), new Vector3(3.1f, 1.02f, 0.45f)))
                .Concat(World.Barricades.Select(b => new Bounds(b + new Vector3(0, 0.5f, 0), new Vector3(1.5f, 1, 0.42f))));

        public static void Build(Transform parent, Func<Mesh, Mesh> save, Func<string, Material> look)
        {
            Shape bags = new Shape(), wood = new Shape();
            foreach (var at in World.Base.Skip(1)) Wall(bags, wood, at);
            foreach (var at in World.Barricades) Stack(bags, at, 1.5f, 5, 1);
            // Dress the first wall with sandbags at the far end, clear of the line of fire.
            Stack(bags, new Vector3(-2.75f, 0, 1.25f), 1.3f, 6, 1);
            Stack(bags, new Vector3(1.72f, 0, 0.72f), 0.62f, 5, 1);
            foreach (var (at, turn, size) in new[]
            {
                (new Vector3(-10.6f, 0, 4.6f), 20f, 1.15f), (new Vector3(-9.2f, 0, 3.4f), 75f, 1f), (new Vector3(10.9f, 0, 3.9f), -30f, 1.2f), (new Vector3(9.6f, 0, 3.0f), 40f, 1f),
                (new Vector3(2.0f, 0, 12.8f), 10f, 0.95f), (new Vector3(3.4f, 0, 13.1f), 55f, 0.95f), (new Vector3(-4.7f, 0, 13.0f), -25f, 1.05f), (new Vector3(10.6f, 0, 12.6f), 15f, 1.1f),
            }) Hedgehog(wood, at, turn, size);
            // Loose planks on the deck.
            for (var i = 0; i < 9; i++)
                Box(wood, new Vector3(R(-8, 8), 0.025f, R(2.6f, 12.5f)), new Vector3(R(0.7f, 1.7f), 0.035f, 0.15f), Quaternion.Euler(0, R(0, 180), R(-1, 1)), 0.8f);
            // Burst and dropped bags lying about.
            foreach (var at in new[] { new Vector3(-5.9f, 0.09f, 8.9f), new Vector3(2.3f, 0.09f, 9.6f), new Vector3(7.0f, 0.09f, 6.6f), new Vector3(-8.1f, 0.09f, 6.2f), new Vector3(-1.9f, 0.09f, 12.3f) })
                Bag(bags, at, R(-80, 80), 0.29f);
            Make("Sandbags", parent, bags, save, look("bags"));
            Make("Timber", parent, wood, save, look("wood"));
        }

        /// <summary>One stack of sandbags on something that moves.</summary>
        public static void Bags(Transform parent, Vector3 at, float width, int rows, Func<Mesh, Mesh> save, Material look)
        {
            var bags = new Shape();
            Stack(bags, at, width, rows, 0);
            Make("Bags", parent, bags, save, look);
            parent.Find("Bags").gameObject.isStatic = false;
        }

        /// <summary>A plank wall between posts, topped with sandbags. Its top and front match the first wall.</summary>
        private static void Wall(Shape bags, Shape wood, Vector3 at)
        {
            const float left = -1.85f, right = 1.25f;
            for (var row = 0; row < 4; row++)
                for (var side = 0; side < 2; side++)
                    Box(wood, at + new Vector3((left + right) / 2 + R(-0.05f, 0.05f), 0.115f + row * 0.198f, side == 0 ? 0.47f : 0.85f),
                        new Vector3(right - left + R(-0.05f, 0.08f), 0.188f, 0.045f), Quaternion.Euler(R(-1.5f, 1.5f), 0, R(-0.5f, 0.5f)), R(0.6f, 1));
            for (var i = 0; i < 4; i++)
                Box(wood, at + new Vector3(Mathf.Lerp(left + 0.1f, right - 0.1f, i / 3f), 0.42f, 0.425f), new Vector3(0.11f, 0.84f, 0.08f), Quaternion.Euler(0, 0, R(-1.5f, 1.5f)), 0.62f);
            Box(wood, at + new Vector3((left + right) / 2, 0.80f, 0.66f), new Vector3(right - left, 0.03f, 0.42f), Quaternion.identity, 0.7f);
            for (var depth = 0; depth < 2; depth++)
                for (var x = left + 0.28f; x < right; x += 0.53f)
                    Bag(bags, at + new Vector3(x + depth * 0.2f + R(-0.03f, 0.03f), 0.905f, 0.55f + depth * 0.21f), R(-7, 7), 0.29f);
            Stack(bags, at + new Vector3(-2.3f, 0, 0.75f), 0.95f, 7, 1);
            Stack(bags, at + new Vector3(1.75f, 0, 0.72f), 0.8f, 5, 1);
        }

        /// <summary>Courses of bags, each offset from the one below like brickwork.</summary>
        private static void Stack(Shape bags, Vector3 at, float width, int rows, int depth)
        {
            for (var row = 0; row < rows; row++)
            {
                var offset = row % 2 == 0 ? 0 : 0.27f;
                var count = Mathf.Max(1, Mathf.RoundToInt((width - offset) / 0.52f));
                for (var d = 0; d <= depth; d++)
                    for (var i = 0; i < count; i++)
                        Bag(bags, at + new Vector3((i - (count - 1) / 2f) * 0.52f + (offset > 0 && count > 1 ? R(-0.05f, 0.05f) : R(-0.03f, 0.03f)), 0.10f + row * 0.185f, (d - depth / 2f) * 0.27f + R(-0.02f, 0.02f)), R(-9, 9), 0.29f);
            }
        }

        /// <summary>One stuffed sack: a rounded box that sags in the middle and pinches at the ends.</summary>
        private static void Bag(Shape s, Vector3 at, float turn, float half)
        {
            const int around = 20, down = 14;
            var size = new Vector3(half * R(0.95f, 1.05f), 0.110f * R(0.92f, 1.08f), 0.165f * R(0.95f, 1.06f));
            var pose = Quaternion.Euler(R(-4, 4), turn, R(-3, 3));
            var tan = Color.Lerp(new Color(0.50f, 0.37f, 0.21f), new Color(0.30f, 0.25f, 0.16f), R(0, 1)) * R(0.7f, 1.15f);
            float sag = R(0.05f, 0.16f), lumps = R(5, 8);
            float Soft(float v, float power) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), power);
            float phase = R(0, 6);
            var start = s.Points.Count;
            for (var j = 0; j <= down; j++) for (var i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2, b = (j / (float)down - 0.5f) * Mathf.PI;
                // The poles sit at the two ends of the bag.
                var d = new Vector3(Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a), Mathf.Cos(b) * Mathf.Cos(a));
                var p = new Vector3(Soft(d.x, 0.52f), Soft(d.y, 0.60f), Soft(d.z, 0.54f));
                var pinch = 1 - 0.52f * Mathf.Pow(Mathf.Abs(p.x), 7);
                var fold = 1 + 0.05f * Mathf.Sin(p.x * 8 + phase + p.z * 3) * Mathf.Cos(p.z * 5 + phase) + 0.05f * Mathf.Sin(p.x * 17 + phase * 2 + p.z * 6) * Mathf.Abs(p.x);
                // Sand settles: hollows on top, a flat underside, and a stitched seam along the front.
                var top = p.y > 0 ? 1 - sag * (0.5f + 0.5f * Mathf.Sin(p.x * lumps + phase)) * (1 - p.x * p.x) : 0.86f;
                var seam = 1 - 0.055f * Mathf.Exp(-Mathf.Pow((p.y + 0.12f + 0.08f * Mathf.Sin(p.x * 3 + phase)) * 13, 2));
                p = new Vector3(p.x * size.x, p.y * size.y * pinch * fold * top, p.z * size.z * pinch * fold * seam);
                var n = new Vector3(Soft(d.x, 1.35f) / size.x, Soft(d.y, 1.25f) / size.y, Soft(d.z, 1.3f) / size.z).normalized;
                n = (n + new Vector3(0.16f * Mathf.Cos(p.x * 31 + phase) + 0.30f * Mathf.Abs(d.x) * Mathf.Cos(a * 7 + phase), 0.12f * Mathf.Sin(p.x * 22 + a * 3 + phase), 0)).normalized;
                s.Points.Add(at + pose * p);
                s.Normals.Add(pose * n);
                s.Uv.Add(new Vector2(a / Mathf.PI * 3.1f, p.x * 9.3f));
                s.Colors.Add(tan * Mathf.Lerp(0.28f, 1.05f, Mathf.Clamp01(p.y / size.y * 0.5f + 0.6f)) * Mathf.Lerp(0.72f, 1, Mathf.Min(1, (1 - seam) < 0.02f ? 1 : 0))); // dirt in the seams
                if (i == around || j == down) continue;
                var k = start + j * (around + 1) + i;
                s.Index.AddRange(new[] { k, k + 1, k + around + 1, k + 1, k + around + 2, k + around + 1 });
            }
        }

        /// <summary>Three beams bolted across each other.</summary>
        private static void Hedgehog(Shape s, Vector3 at, float turn, float size)
        {
            var root = Quaternion.Euler(0, turn, 0);
            foreach (var tilt in new[] { Quaternion.Euler(0, 0, 45), Quaternion.Euler(0, 60, -45), Quaternion.Euler(0, -60, 45) })
                Box(s, at + Vector3.up * 0.47f * size, new Vector3(1.4f, 0.11f, 0.11f) * size, root * tilt, 0.5f);
        }

        private static void Box(Shape s, Vector3 at, Vector3 size, Quaternion turn, float shade)
        {
            var tint = new Color(0.80f, 0.60f, 0.42f) * shade;
            Vector3[] faces = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            float u0 = R(0, 1), v0 = R(0, 1);
            foreach (var n in faces)
            {
                // Run the grain along the longest side.
                var along = Mathf.Abs(n.x) > 0.5f ? Vector3.up : Vector3.right;
                if (size.y > size.x && Mathf.Abs(n.y) < 0.5f) along = Vector3.up;
                var across = Vector3.Cross(n, along);
                var k = s.Points.Count;
                for (var c = 0; c < 4; c++)
                {
                    float a = c == 1 || c == 2 ? 0.5f : -0.5f, b = c > 1 ? 0.5f : -0.5f;
                    var p = Vector3.Scale(n * 0.5f + along * a + across * b, size);
                    s.Points.Add(at + turn * p);
                    s.Normals.Add(turn * n);
                    s.Uv.Add(new Vector2(v0 + Vector3.Dot(p, across) * 0.5f, u0 + Vector3.Dot(p, along) * 0.5f));
                    s.Colors.Add(tint * (p.y + at.y < 0.12f ? 0.7f : 1));
                }
                s.Index.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
        }

        private static void Make(string name, Transform parent, Shape s, Func<Mesh, Mesh> save, Material material)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(s.Points); mesh.SetNormals(s.Normals); mesh.SetUVs(0, s.Uv); mesh.SetColors(s.Colors);
            mesh.SetTriangles(s.Index, 0);
            // Every face must point the way its normal does, whatever order it was made in.
            var t = mesh.triangles;
            for (var i = 0; i < t.Length; i += 3)
            {
                Vector3 a = s.Points[t[i]], b = s.Points[t[i + 1]], c = s.Points[t[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), s.Normals[t[i]] + s.Normals[t[i + 1]] + s.Normals[t[i + 2]]) < 0) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            }
            mesh.triangles = t;
            var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { isStatic = true };
            o.transform.SetParent(parent, false);
            o.GetComponent<MeshFilter>().sharedMesh = save(mesh);
            o.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
