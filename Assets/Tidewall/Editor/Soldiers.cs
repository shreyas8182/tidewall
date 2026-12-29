using System;
using System.Collections.Generic;
using System.Linq;
using Tidewall.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Tidewall.Editor
{
    /// <summary>
    /// Fits the Microsoft Rocketbox soldiers to the game's 17-bone skeleton. Their fingers are curled round a grip and their
    /// arms are put in the skeleton's rest position first, so Character.cs can pose them like any other body.
    /// </summary>
    internal static class Soldiers
    {
        public const string Folder = "Assets/Tidewall/Art/Soldiers/";

        public sealed class Baked
        {
            public Mesh Mesh;
            /// <summary>One name for each part of the mesh, such as sm004_body.</summary>
            public string[] Parts;
            public Vector3[] Joints;
            public Vector3 Eyes;
        }

        private static readonly Dictionary<string, Baked> done = new Dictionary<string, Baked>();
        public static void Forget() => done.Clear();

        public static Baked Bake(string model, bool armsOnly, Func<Mesh, Mesh> save)
        {
            if (done.TryGetValue(model + armsOnly, out var ready)) return ready;
            var path = $"{Folder}{model}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer.isReadable || importer.importAnimation || importer.optimizeGameObjects)
            {
                importer.isReadable = true;
                importer.importAnimation = false;
                importer.optimizeGameObjects = false;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.SaveAndReimport();
            }
            var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                var all = o.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Transform B(string name) => all["Bip01 " + name];
                var root = o.transform;

                // Face +Z, with legs as long as the skeleton expects.
                var ahead = B("L Toe0").position - B("L Foot").position + B("R Toe0").position - B("R Foot").position;
                ahead.y = 0;
                root.rotation = Quaternion.FromToRotation(ahead.normalized, Vector3.forward) * root.rotation;
                var leg = Vector3.Distance(B("R Thigh").position, B("R Calf").position) + Vector3.Distance(B("R Calf").position, B("R Foot").position);
                root.localScale *= 0.805f / leg;
                root.position -= new Vector3(B("Pelvis").position.x, 0, B("Pelvis").position.z);
                foreach (var side in new[] { 1, -1 }) PoseArm(B, side);

                var skins = o.GetComponentsInChildren<SkinnedMeshRenderer>();
                var points = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var weights = new List<BoneWeight>();
                var parts = new SortedDictionary<string, List<int>>();
                foreach (var skin in skins)
                {
                    var mesh = skin.sharedMesh;
                    var start = points.Count;
                    var bones = skin.bones;
                    var to = bones.Select((b, i) => b.localToWorldMatrix * mesh.bindposes[i]).ToArray();
                    var slot = bones.Select(b => Slot(b.name)).ToArray();
                    Vector3[] p = mesh.vertices, n = mesh.normals;
                    var w = mesh.boneWeights;
                    uv.AddRange(mesh.uv);
                    for (var i = 0; i < p.Length; i++)
                    {
                        var share = new float[17];
                        Vector3 at = Vector3.zero, up = Vector3.zero;
                        void Add(int bone, float weight)
                        {
                            if (weight <= 0) return;
                            at += to[bone].MultiplyPoint3x4(p[i]) * weight;
                            up += to[bone].MultiplyVector(n[i]) * weight;
                            share[slot[bone]] += weight;
                        }
                        Add(w[i].boneIndex0, w[i].weight0); Add(w[i].boneIndex1, w[i].weight1); Add(w[i].boneIndex2, w[i].weight2); Add(w[i].boneIndex3, w[i].weight3);
                        points.Add(at);
                        normals.Add(up.normalized);
                        var top = Enumerable.Range(0, 17).OrderByDescending(k => share[k]).Take(4).ToArray();
                        var sum = top.Sum(k => share[k]);
                        weights.Add(new BoneWeight
                        {
                            boneIndex0 = top[0], boneIndex1 = top[1], boneIndex2 = top[2], boneIndex3 = top[3],
                            weight0 = share[top[0]] / sum, weight1 = share[top[1]] / sum, weight2 = share[top[2]] / sum, weight3 = share[top[3]] / sum,
                        });
                    }
                    for (var s = 0; s < mesh.subMeshCount; s++)
                    {
                        var name = skin.sharedMaterials[s].name;
                        if (name.Contains("pistol") || armsOnly && !name.Contains("body")) continue; // no real guns in a paintball game
                        if (!parts.TryGetValue(name, out var list)) parts[name] = list = new List<int>();
                        list.AddRange(mesh.GetTriangles(s).Select(k => k + start));
                    }
                }
                // Take off the night-vision scope: it would stick through the goggles.
                var eyes = (B("REye").position + B("LEye").position) / 2;
                foreach (var pair in parts.Where(q => q.Key.Contains("helmet")))
                {
                    bool Scope(int v) => points[v].z > eyes.z - 0.01f && Mathf.Abs(points[v].y - eyes.y) < 0.055f && Mathf.Abs(points[v].x) < 0.075f || points[v].z > eyes.z + 0.045f && points[v].y < eyes.y + 0.075f;
                    var kept = new List<int>();
                    for (var i = 0; i < pair.Value.Count; i += 3)
                        if (!Scope(pair.Value[i]) && !Scope(pair.Value[i + 1]) && !Scope(pair.Value[i + 2])) kept.AddRange(pair.Value.GetRange(i, 3));
                    pair.Value.Clear();
                    pair.Value.AddRange(kept);
                }
                if (armsOnly)
                {
                    bool Arm(int v) => weights[v].boneIndex0 >= Character.ArmR && weights[v].boneIndex0 <= Character.HandL;
                    foreach (var list in parts.Values)
                    {
                        var kept = new List<int>();
                        for (var i = 0; i < list.Count; i += 3) if (Arm(list[i]) && Arm(list[i + 1]) && Arm(list[i + 2])) kept.AddRange(list.GetRange(i, 3));
                        list.Clear();
                        list.AddRange(kept);
                    }
                }

                var floor = new Vector3(0, points.Min(q => q.y), 0);
                for (var i = 0; i < points.Count; i++) points[i] -= floor;
                var joints = new[]
                {
                    "Pelvis", "Spine", "Spine1", "Neck", "Head", "R UpperArm", "R Forearm", "R Hand", "L UpperArm", "L Forearm", "L Hand",
                    "R Thigh", "R Calf", "R Foot", "L Thigh", "L Calf", "L Foot",
                }.Select(name => B(name).position - floor).ToArray();

                // Drop the vertices nothing uses, such as the holster's pistol.
                var used = parts.Values.SelectMany(l => l).Distinct().OrderBy(i => i).ToArray();
                var index = used.Select((v, i) => (v, i)).ToDictionary(e => e.v, e => e.i);
                var made = new Mesh { name = $"{model}{(armsOnly ? " arms" : "")}", indexFormat = used.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                made.SetVertices(used.Select(i => points[i]).ToArray());
                made.SetNormals(used.Select(i => normals[i]).ToArray());
                made.SetUVs(0, used.Select(i => uv[i]).ToArray());
                made.SetUVs(1, used.Select(i => points[i]).ToArray()); // the resting body, for the armbands
                made.SetColors(Enumerable.Repeat(new Color32(255, 255, 255, 255), used.Length).ToArray());
                made.boneWeights = used.Select(i => weights[i]).ToArray();
                made.bindposes = joints.Select(j => Matrix4x4.Translate(-j)).ToArray();
                made.subMeshCount = parts.Count;
                var at2 = 0;
                foreach (var list in parts.Values) made.SetTriangles(list.Select(i => index[i]).ToArray(), at2++);
                Debug.Log($"SOLDIER {made.name}: {used.Length} points, {parts.Values.Sum(l => l.Count) / 3} triangles, {string.Join(" ", parts.Keys)}, tall {points.Max(q => q.y):0.00}, joints {string.Join(" ", joints.Select(j => j.ToString("0.00")))}, eyes {(B("REye").position + B("LEye").position) / 2 - floor}");
                return done[model + armsOnly] = new Baked { Mesh = save(made), Parts = parts.Keys.ToArray(), Joints = joints, Eyes = (B("REye").position + B("LEye").position) / 2 - floor };
            }
            finally { Object.DestroyImmediate(o); }
        }

        /// <summary>Straightens one arm along the skeleton's rest direction, turns the palm in, and curls the fingers.</summary>
        private static void PoseArm(Func<string, Transform> bone, int side)
        {
            Transform B(string name) => bone((side > 0 ? "R " : "L ") + name);
            var along = new Vector3(0.5f * side, -0.866f, 0);
            void Point(Transform joint, Vector3 tip) => joint.rotation = Quaternion.FromToRotation(tip - joint.position, along) * joint.rotation;
            Point(B("UpperArm"), B("Forearm").position);
            Point(B("Forearm"), B("Hand").position);
            var hand = B("Hand");
            Point(hand, B("Finger2").position);
            Vector3 Palm() => Vector3.Cross(along, B("Finger1").position - B("Finger4").position).normalized * side;
            var turn = Vector3.SignedAngle(Palm(), new Vector3(-0.866f * side, -0.5f, 0), along);
            // Share the twist with the forearm, so the wrist does not wring.
            B("Forearm").Rotate(along, turn * 0.5f, Space.World);
            hand.Rotate(along, turn * 0.5f, Space.World);
            var palm = Palm();
            var axis = Vector3.Cross(along, palm);
            for (var finger = 1; finger <= 4; finger++)
            {
                var bend = finger == 1 && side > 0 ? new[] { 20f, 45, 30 } : new[] { 52f, 72, 38 }; // the right index finger rests on the trigger
                for (var k = 0; k < 3; k++) B($"Finger{finger}{(k == 0 ? "" : k.ToString())}").Rotate(axis, bend[k], Space.World);
            }
            for (var k = 0; k < 3; k++) B($"Finger0{(k == 0 ? "" : k.ToString())}").Rotate(axis, k == 0 ? 18 : 22, Space.World);
        }

        private static int Slot(string bone)
        {
            var right = bone.Contains(" R ");
            if (bone.Contains("UpperArm")) return right ? Character.ArmR : Character.ArmL;
            if (bone.Contains("Forearm")) return right ? Character.ForeR : Character.ForeL;
            if (bone.Contains("Hand") || bone.Contains("Finger")) return right ? Character.HandR : Character.HandL;
            if (bone.Contains("Thigh")) return right ? Character.LegR : Character.LegL;
            if (bone.Contains("Calf")) return right ? Character.ShinR : Character.ShinL;
            if (bone.Contains("Foot") && !bone.Contains("Footsteps") || bone.Contains("Toe")) return right ? Character.FootR : Character.FootL;
            if (bone.Contains("Clavicle") || bone.EndsWith("Spine1") || bone.EndsWith("Spine2")) return Character.Chest;
            if (bone.EndsWith("Spine")) return Character.Spine;
            if (bone.EndsWith("Neck")) return Character.Neck;
            if (bone.EndsWith("Pelvis") || bone.EndsWith("Bip01") || bone.EndsWith("Footsteps")) return Character.Hips;
            return Character.Head; // the head and every face bone
        }
    }
}
