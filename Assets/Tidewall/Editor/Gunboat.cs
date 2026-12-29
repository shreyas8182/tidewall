using System;
using System.Collections.Generic;
using Tidewall.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tidewall.Editor
{
    /// <summary>Builds the boss's armoured gunboat from code. The bow points along +X and the pier is on the -Z side.</summary>
    internal static class Gunboat
    {
        private sealed class Shape
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<int> Index = new List<int>();
        }

        public const float GunX = 1.1f, GunDeck = 1.95f;
        private const float Half = 7.2f, Beam = 1.95f;
        private static readonly Color Grey = new Color(0.105f, 0.115f, 0.12f), Dark = new Color(0.03f, 0.032f, 0.035f), Red = new Color(0.30f, 0.035f, 0.025f);

        /// <summary>What stops a shot, in the boat's own space.</summary>
        public static readonly Bounds[] Armour =
        {
            new Bounds(new Vector3(0, 0.75f, 0), new Vector3(13.4f, 1.6f, 3.4f)),
            new Bounds(new Vector3(-3.5f, 2.55f, 0), new Vector3(3.3f, 2.1f, 2.4f)),
            new Bounds(new Vector3(GunX, 2.35f, -1.25f), new Vector3(2.5f, 0.95f, 0.3f)),
            new Bounds(new Vector3(-6.0f, 2.1f, 0), new Vector3(1.5f, 1.3f, 2.2f)),
        };

        public static void Build(Transform parent, Func<Mesh, Mesh> save, Material steel, Material rubber, Material tank, Material stripes)
        {
            Shape s = new Shape(), r = new Shape(), t = new Shape(), z = new Shape();
            Hull(s);
            // Deckhouse, sloped at the front, with slit windows and a roof lip.
            Prism(s, new Vector3(-3.5f, 1.5f, 0), 3.2f, 2.4f, 2.0f, 0.55f, Grey * 1.15f);
            Box(s, new Vector3(-3.65f, 3.54f, 0), new Vector3(3.2f, 0.09f, 2.3f), Quaternion.identity, Grey * 0.8f);
            for (var i = 0; i < 3; i++) Box(r, new Vector3(-4.6f + i * 0.85f, 2.95f, -1.2f), new Vector3(0.62f, 0.3f, 0.06f), Quaternion.identity, Dark * 0.5f);
            for (var i = 0; i < 3; i++) Box(s, new Vector3(-4.6f + i * 0.85f, 3.15f, -1.25f), new Vector3(0.74f, 0.05f, 0.14f), Quaternion.Euler(18, 0, 0), Grey * 0.9f);
            Box(s, new Vector3(-3.6f, 2.15f, -1.24f), new Vector3(2.7f, 0.8f, 0.05f), Quaternion.identity, Grey * 0.85f); // bolted plate
            for (var i = 0; i < 6; i++) for (var j = 0; j < 2; j++) Tube(r, new Vector3(-4.8f + i * 0.48f, 1.84f + j * 0.62f, -1.29f), Vector3.back, 0.03f, 0.03f, Dark, 6);
            // Mast, radar bar, aerials, searchlight.
            Tube(s, new Vector3(-4.1f, 3.5f, 0), Vector3.up, 2.3f, 0.06f, Grey, 8);
            Tube(s, new Vector3(-4.1f, 5.1f, -0.7f), Vector3.forward, 1.4f, 0.035f, Grey, 6);
            Box(r, new Vector3(-4.1f, 4.75f, 0), new Vector3(1.5f, 0.12f, 0.2f), Quaternion.Euler(0, 25, 0), Dark);
            Tube(r, new Vector3(-4.8f, 3.5f, 0.7f), new Vector3(-0.12f, 1, 0), 2.6f, 0.012f, Dark, 5);
            Tube(r, new Vector3(-2.7f, 3.5f, 0.8f), new Vector3(-0.1f, 1, 0.05f), 2.0f, 0.012f, Dark, 5);
            Tube(r, new Vector3(-2.35f, 3.8f, -0.6f), new Vector3(0.2f, 0, -1), 0.28f, 0.17f, Dark, 12);
            // Raised gun deck behind angled plates.
            Tube(s, new Vector3(GunX, 1.35f, 0), Vector3.up, GunDeck - 1.35f, 1.35f, Grey * 0.9f, 20);
            foreach (var side in new[] { -1, 1 })
                Box(s, new Vector3(GunX + side * 1.05f, 2.3f, -1.0f), new Vector3(1.0f, 0.95f, 0.06f), Quaternion.Euler(-8, -side * 38, 0), Grey * 1.1f);
            Box(s, new Vector3(GunX, 2.28f, -1.29f), new Vector3(1.35f, 0.9f, 0.07f), Quaternion.Euler(-8, 0, 0), Grey * 1.1f);
            Quad(z, new Vector3(GunX, 2.33f, -1.35f), new Vector3(1.1f, 0.2f, 0), Quaternion.Euler(-8, 0, 0));
            Tube(r, new Vector3(GunX, GunDeck, -0.52f), Vector3.up, 1.24f, 0.05f, Dark, 8);
            // Paint tanks on the stern, strapped down.
            for (var i = 0; i < 3; i++)
            {
                var at = new Vector3(-6.0f, 1.45f, -0.72f + i * 0.72f);
                Tube(t, at, Vector3.up, 1.15f, 0.31f, new Color(0.62f, 0.05f, 0.035f), 18);
                Tube(r, at + Vector3.up * 0.28f, Vector3.up, 0.05f, 0.322f, Dark, 18);
                Tube(r, at + Vector3.up * 0.82f, Vector3.up, 0.05f, 0.322f, Dark, 18);
                Tube(r, at + Vector3.up * 1.15f, Vector3.up, 0.14f, 0.07f, Dark, 8);
            }
            // Tyres hung along the side, and a rail round the bow.
            for (var i = 0; i < 6; i++) Tyre(r, new Vector3(-5.6f + i * 1.75f, 0.85f, -Width(-5.6f + i * 1.75f) - 0.08f));
            for (var side = -1; side <= 1; side += 2)
                for (var i = 0; i < 6; i++)
                {
                    float x = 2.7f + i * 0.75f, next = x + 0.75f;
                    var a = new Vector3(x, Deck(x), side * (Width(x) - 0.12f));
                    var b = new Vector3(next, Deck(next), side * Mathf.Max(0.02f, Width(next) - 0.12f));
                    Tube(s, a, Vector3.up, 0.75f, 0.022f, Grey, 6);
                    foreach (var h in new[] { 0.4f, 0.75f }) Tube(s, a + Vector3.up * h, b - a, (b - a).magnitude, 0.016f, Grey, 5);
                }
            Box(r, new Vector3(3.9f, 1.72f, 0), new Vector3(0.8f, 0.4f, 0.9f), Quaternion.identity, Dark * 1.5f); // hatch
            Make("Steel", parent, s, save, steel);
            Make("Fittings", parent, r, save, rubber);
            Make("Tanks", parent, t, save, tank);
            Make("Stripes", parent, z, save, stripes);
        }

        /// <summary>Six barrels in a ring that spins about +Z, and the drum that feeds them.</summary>
        public static Transform Rotary(Transform marker, Func<Mesh, Mesh> save, Material metal)
        {
            var spin = new GameObject("Barrels").transform;
            spin.SetParent(marker, false);
            spin.localPosition = new Vector3(0, 0.05f, 0.22f);
            var s = new Shape();
            for (var i = 0; i < 6; i++)
            {
                var a = i / 6f * Mathf.PI * 2;
                Tube(s, new Vector3(Mathf.Cos(a) * 0.062f, Mathf.Sin(a) * 0.062f, 0), Vector3.forward, 1.0f, 0.021f, Dark * 1.6f, 8);
            }
            foreach (var at in new[] { 0f, 0.42f, 0.86f }) Tube(s, new Vector3(0, 0, at), Vector3.forward, 0.05f, 0.1f, Dark, 14);
            Make("Barrel ring", spin, s, save, metal);
            var fixedPart = new Shape();
            Tube(fixedPart, new Vector3(0, 0.05f, -0.16f), Vector3.forward, 0.38f, 0.115f, Dark * 1.8f, 14);
            Tube(fixedPart, new Vector3(0.16f, -0.12f, -0.06f), Vector3.right, 0.26f, 0.2f, new Color(0.35f, 0.04f, 0.03f), 18);
            Make("Gun body", marker, fixedPart, save, metal);
            return spin;
        }

        private static float Width(float x) => Beam * (1 - Mathf.Pow(Mathf.Clamp01((x + 0.4f) / (Half + 0.4f)), 2.3f)) * Mathf.Lerp(0.9f, 1, Mathf.InverseLerp(-Half, -3, x));
        private static float Deck(float x) => 1.4f + 0.75f * Mathf.Pow(Mathf.Clamp01(x / Half), 2);

        private static void Hull(Shape s)
        {
            const int along = 48;
            // Each strip runs from bow to stern between two heights, as a share of the beam. The bow rakes forward.
            var rows = new[] { (-0.55f, 0.45f), (-0.05f, 0.80f), (0.22f, 0.87f), (0.24f, 0.875f), (0.62f, 0.95f), (0.95f, 1.0f), (1f, 1.0f) };
            for (var side = -1; side <= 1; side += 2)
                for (var row = 0; row + 1 < rows.Length; row++)
                {
                    var start = s.Points.Count;
                    for (var i = 0; i <= along; i++)
                        for (var k = 0; k < 2; k++)
                        {
                            var (h, w) = rows[row + k];
                            var x = Mathf.Lerp(-Half, Half, i / (float)along);
                            var y = h <= 0.24f ? h : Mathf.Lerp(0.24f, Deck(x), (h - 0.24f) / 0.76f);
                            var rake = Mathf.Clamp01((x - 3) / (Half - 3)) * (y - 1) * 0.55f;
                            s.Points.Add(new Vector3(x + rake, y, side * Width(x) * w));
                            s.Uv.Add(new Vector2(x * 0.35f, y * 0.35f));
                            s.Colors.Add(row < 2 ? Red : Grey * (row == 5 ? 0.6f : 1));
                            if (i == along || k == 1) continue;
                            var a = start + i * 2;
                            s.Index.AddRange(side < 0 ? new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 } : new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                        }
                }
            // Deck and transom.
            var d = s.Points.Count;
            for (var i = 0; i <= along; i++)
            {
                var x = Mathf.Lerp(-Half, Half, i / (float)along);
                var rake = Mathf.Clamp01((x - 3) / (Half - 3)) * (Deck(x) - 1) * 0.55f;
                for (var side = -1; side <= 1; side += 2)
                {
                    s.Points.Add(new Vector3(x + rake, Deck(x) - 0.03f, side * Width(x) * 0.99f));
                    s.Uv.Add(new Vector2(x * 0.35f, side * 0.6f));
                    s.Colors.Add(Grey * 0.55f);
                }
                if (i == along) continue;
                var a = d + i * 2;
                s.Index.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
            }
            Box(s, new Vector3(-Half, 0.42f, 0), new Vector3(0.06f, 1.95f, Beam * 1.6f), Quaternion.identity, Grey * 0.8f);
        }

        private static void Tyre(Shape s, Vector3 at)
        {
            const int around = 16, tube = 8;
            var start = s.Points.Count;
            for (var i = 0; i <= around; i++) for (var j = 0; j <= tube; j++)
            {
                float a = i / (float)around * Mathf.PI * 2, b = j / (float)tube * Mathf.PI * 2;
                var ring = 0.27f + Mathf.Cos(b) * 0.1f;
                s.Points.Add(at + new Vector3(Mathf.Cos(a) * ring, Mathf.Sin(a) * ring, Mathf.Sin(b) * 0.1f));
                s.Uv.Add(new Vector2(a, b));
                s.Colors.Add(Dark * 0.6f);
                if (i == around || j == tube) continue;
                var k = start + i * (tube + 1) + j;
                s.Index.AddRange(new[] { k, k + tube + 1, k + 1, k + 1, k + tube + 1, k + tube + 2 });
            }
        }

        private static void Tube(Shape s, Vector3 from, Vector3 direction, float length, float radius, Color color, int sides)
        {
            var turn = Quaternion.LookRotation(direction, Mathf.Abs(direction.normalized.y) > 0.9f ? Vector3.right : Vector3.up);
            var start = s.Points.Count;
            for (var i = 0; i <= sides; i++) for (var k = 0; k < 2; k++)
            {
                var a = i / (float)sides * Mathf.PI * 2;
                s.Points.Add(from + turn * new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, k * length));
                s.Uv.Add(new Vector2(a * radius, k * length));
                s.Colors.Add(color);
                if (i == sides || k == 1) continue;
                var n = start + i * 2;
                s.Index.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
            }
            for (var k = 0; k < 2; k++)
            {
                var c = s.Points.Count;
                for (var i = 0; i < sides; i++)
                {
                    var a = i / (float)sides * Mathf.PI * 2;
                    s.Points.Add(from + turn * new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, k * length));
                    s.Uv.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                    s.Colors.Add(color * 0.85f);
                    if (i < 2) continue;
                    s.Index.AddRange(k == 1 ? new[] { c, c + i - 1, c + i } : new[] { c, c + i, c + i - 1 });
                }
            }
        }

        private static void Box(Shape s, Vector3 at, Vector3 size, Quaternion turn, Color color)
        {
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u);
                var k = s.Points.Count;
                for (var c = 0; c < 4; c++)
                {
                    float a = c == 1 || c == 2 ? 0.5f : -0.5f, b = c > 1 ? 0.5f : -0.5f;
                    var p = Vector3.Scale(n * 0.5f + u * a + v * b, size);
                    s.Points.Add(at + turn * p);
                    s.Uv.Add(new Vector2(Vector3.Dot(p, v), Vector3.Dot(p, u)) * 0.5f);
                    s.Colors.Add(color);
                }
                s.Index.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
        }

        /// <summary>A box whose front (+X) face leans back.</summary>
        private static void Prism(Shape s, Vector3 foot, float length, float width, float height, float slope, Color color)
        {
            var from = s.Points.Count;
            Box(s, foot + Vector3.up * height / 2, new Vector3(length, height, width), Quaternion.identity, color);
            for (var i = from; i < s.Points.Count; i++)
                if (s.Points[i].x > foot.x && s.Points[i].y > foot.y + height / 2) s.Points[i] -= Vector3.right * slope;
        }

        private static void Quad(Shape s, Vector3 at, Vector3 size, Quaternion turn)
        {
            var k = s.Points.Count;
            foreach (var (u, v) in new[] { (0, 0), (0, 1), (1, 1), (1, 0) })
            {
                s.Points.Add(at + turn * new Vector3((u - 0.5f) * size.x, (v - 0.5f) * size.y, 0));
                s.Uv.Add(new Vector2(u, v));
                s.Colors.Add(Color.white);
            }
            s.Index.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }

        private static void Make(string name, Transform parent, Shape s, Func<Mesh, Mesh> save, Material material)
        {
            var mesh = new Mesh { name = "Gunboat " + name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(s.Points); mesh.SetUVs(0, s.Uv); mesh.SetColors(s.Colors);
            mesh.SetTriangles(s.Index, 0);
            mesh.RecalculateNormals();
            var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            o.transform.SetParent(parent, false);
            o.GetComponent<MeshFilter>().sharedMesh = save(mesh);
            o.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
