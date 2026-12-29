using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Tidewall.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using Pose = Tidewall.Game.Pose;

namespace Tidewall.Editor
{
    /// <summary>Turns the exported models into Unity assets and puts the game scene together. Safe to run again.</summary>
    public static class WorldBuilder
    {
        private const string Root = "Assets/Tidewall/", Data = "Tools/export/data/", Made = Root + "Generated/", ScenePath = Root + "Tidewall.unity";

        [Serializable] private sealed class WorldFile { public Group[] groups; }
        [Serializable] private sealed class Box { public float[] min, max; }
        [Serializable] private sealed class Group { public string name; public float[] origin, joints; public Box[] bounds; public Part[] parts; }
        [Serializable] private sealed class Part
        {
            public string texture; public float roughness, metallic, bump; public float[] emission; public bool doubleSided, skinned;
            public int vertices, indices, offset;
        }

        private static byte[] bytes;
        private static Dictionary<string, Group> groups;
        private static MeshLibrary library;
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        [MenuItem("Tidewall/Rebuild World")]
        public static void Build()
        {
            Directory.CreateDirectory(Made + "Materials");
            Paintbox.DrawAll();
            ImportTextures();
            Quality();

            bytes = File.ReadAllBytes(Data + "world.bytes");
            groups = JsonUtility.FromJson<WorldFile>(File.ReadAllText(Data + "world.json")).groups.ToDictionary(g => g.name);
            materials.Clear();
            Soldiers.Forget();
            AssetDatabase.DeleteAsset(Made + "Meshes.asset");
            library = ScriptableObject.CreateInstance<MeshLibrary>();
            AssetDatabase.CreateAsset(library, Made + "Meshes.asset");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Compose();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Tidewall world built");
        }

        // ---- Project settings ----

        private static void Quality()
        {
            PlayerSettings.productName = "Tidewall";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.WebGL.template = "PROJECT:Tidewall";
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.runInBackground = false;
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var s = new SerializedObject(pipeline);
            s.FindProperty("m_MSAA").intValue = 4;
            s.FindProperty("m_ShadowDistance").floatValue = 42;
            s.FindProperty("m_ShadowCascadeCount").intValue = 2;
            s.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            s.FindProperty("m_SoftShadowsSupported").boolValue = true;
            s.FindProperty("m_RequireOpaqueTexture").boolValue = false; // nothing reads it
            s.ApplyModifiedPropertiesWithoutUndo();
            var renderer = new SerializedObject(AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/PC_Renderer.asset"));
            renderer.FindProperty("m_RenderingMode").intValue = 0; // plain forward: one sun, no clusters
            renderer.ApplyModifiedPropertiesWithoutUndo();
            foreach (var feature in AssetDatabase.LoadAllAssetsAtPath("Assets/Settings/PC_Renderer.asset").OfType<ScriptableRendererFeature>().Where(f => f.name == "ScreenSpaceAmbientOcclusion"))
            {
                var ao = new SerializedObject(feature);
                ao.FindProperty("m_Settings.Intensity").floatValue = 1.6f;
                ao.FindProperty("m_Settings.Radius").floatValue = 0.55f;
                ao.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.35f;
                ao.FindProperty("m_Settings.Samples").intValue = 2; // low: at full size this shading was the dearest thing on screen
                ao.FindProperty("m_Settings.BlurQuality").intValue = 1;
                ao.FindProperty("m_Settings.Downsample").boolValue = false; // half size draws dotted lines along the planks
                ao.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ImportTextures()
        {
            foreach (var path in Directory.GetFiles(Paintbox.Folder).Concat(Directory.GetFiles(Soldiers.Folder)).Where(f => f.EndsWith(".jpg") || f.EndsWith(".png")))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var name = Path.GetFileNameWithoutExtension(path);
                var before = EditorJsonUtility.ToJson(importer);
                var shape = name.StartsWith("splat") || name == "glint" || name == "soft" || name == "drop" || name == "billow";
                importer.textureType = name.EndsWith("_nor") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !(name.EndsWith("_nor") || name.EndsWith("_arm") || name == "waves");
                importer.maxTextureSize = 1024;
                importer.anisoLevel = 8;
                importer.alphaIsTransparency = shape;
                importer.npotScale = TextureImporterNPOTScale.ToNearest;
                importer.wrapMode = shape ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.textureCompression = name == "waves" || shape ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport();
            }
        }

        private static Texture2D Texture(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(Paintbox.Folder + name + ".jpg") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(Paintbox.Folder + name + ".png");

        // ---- Materials and meshes ----

        private static Material Save(string name, string shader, Action<Material> set)
        {
            if (materials.TryGetValue(name, out var m)) return m;
            var path = $"{Made}Materials/{name}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var isNew = m == null;
            if (isNew) m = new Material(Shader.Find(shader));
            m.shader = Shader.Find(shader);
            set(m);
            if (isNew) AssetDatabase.CreateAsset(m, path);
            EditorUtility.SetDirty(m);
            return materials[name] = m;
        }

        private static Material Look(Part p, string special = null, float camo = 0, float wet = 0)
        {
            var glow = p.emission.Max() > 0;
            var name = special ?? $"{(p.texture == "" ? "plain" : p.texture)}_r{p.roughness * 100:0}_m{p.metallic * 100:0}{(p.doubleSided ? "_2s" : "")}{(camo > 0 ? "_camo" : "")}{(wet > 0 ? "_wet" : "")}{(glow ? "_e" + string.Join("-", p.emission.Select(e => (e * 1000).ToString("0"))) : "")}";
            return Save(name, "Tidewall/Lit", m =>
            {
                var cloth = p.texture == "denim_fabric";
                if (p.texture != "" && !cloth)
                {
                    m.SetTexture("_BaseMap", Texture(p.texture + "_diff") ?? Texture(p.texture));
                    m.SetTexture("_ArmMap", Texture(p.texture + "_arm"));
                }
                m.SetTexture("_BumpMap", p.texture == "" ? null : Texture(p.texture + "_nor"));
                m.SetFloat("_Camo", camo);
                m.SetFloat("_Wet", wet);
                m.SetFloat("_Grime", camo > 0 || glow ? 0 : p.texture == "" ? 0.75f : 0.5f);
                m.SetFloat("_Fade", p.texture == "wood_floor_deck" ? 0.72f : p.texture == "wooden_crate_02" ? 0.3f : p.texture == "ocean_buoy" || p.texture == "lateral_sea_marker" || p.texture == "barrel_03" || p.texture == "drum_label" ? 0.35f : p.texture == "" && camo == 0 ? 0.25f : 0);
                m.SetFloat("_Relief", special == "hills" ? 1 : 0);
                m.SetFloat("_BumpScale", p.bump);
                m.SetFloat("_Roughness", p.roughness);
                m.SetFloat("_Metallic", p.metallic);
                m.SetColor("_EmissionColor", new Color(p.emission[0], p.emission[1], p.emission[2]));
                m.SetFloat("_Cull", (float)(p.doubleSided ? CullMode.Off : CullMode.Back));
            });
        }

        private static T[] Read<T>(ref int at, int count, int size) where T : struct
        {
            var a = new T[count];
            Buffer.BlockCopy(bytes, at, a, 0, count * size);
            at += count * size;
            return a;
        }

        private static Mesh MakeMesh(string name, Part p, float[] joints)
        {
            int at = p.offset, n = p.vertices;
            float[] pos = Read<float>(ref at, n * 3, 4), nor = Read<float>(ref at, n * 3, 4), uv = Read<float>(ref at, n * 2, 4), col = Read<float>(ref at, n * 3, 4);
            float[] bone = p.skinned ? Read<float>(ref at, n * 4, 4) : null, weight = p.skinned ? Read<float>(ref at, n * 4, 4) : null;
            var index = Read<int>(ref at, p.indices, 4);

            var mesh = new Mesh { name = name, indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(Enumerable.Range(0, n).Select(i => new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2])).ToArray());
            mesh.SetNormals(Enumerable.Range(0, n).Select(i => new Vector3(nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2])).ToArray());
            mesh.SetUVs(0, Enumerable.Range(0, n).Select(i => new Vector2(uv[i * 2], uv[i * 2 + 1])).ToArray());
            var colors = Enumerable.Range(0, n).Select(i => new Color(col[i * 3], col[i * 3 + 1], col[i * 3 + 2], 1)).ToArray();
            if (colors.Max(c => c.maxColorComponent) > 1) mesh.SetColors(colors);
            else mesh.SetColors(colors.Select(c => (Color32)c).ToArray());
            if (name.StartsWith("Dock_") && p.texture == "" && p.vertices > 3000)
                index = Enumerable.Range(0, index.Length / 3).Where(t => pos[index[t * 3] * 3 + 1] < 2.6f).SelectMany(t => new[] { index[t * 3], index[t * 3 + 1], index[t * 3 + 2] }).ToArray();
            mesh.SetIndices(index, MeshTopology.Triangles, 0);
            mesh.RecalculateTangents();
            if (p.skinned)
            {
                mesh.SetUVs(1, mesh.vertices); // the resting body, for the camouflage
                mesh.boneWeights = Enumerable.Range(0, n).Select(i => new BoneWeight
                {
                    boneIndex0 = (int)bone[i * 4], boneIndex1 = (int)bone[i * 4 + 1], boneIndex2 = (int)bone[i * 4 + 2], boneIndex3 = (int)bone[i * 4 + 3],
                    weight0 = weight[i * 4], weight1 = weight[i * 4 + 1], weight2 = weight[i * 4 + 2], weight3 = weight[i * 4 + 3],
                }).ToArray();
                mesh.bindposes = Enumerable.Range(0, joints.Length / 3).Select(i => Matrix4x4.Translate(-Joint(joints, i))).ToArray();
            }
            mesh.RecalculateBounds();
            mesh.Optimize();
            return Keep(mesh);
        }

        private static Mesh Keep(Mesh mesh)
        {
            MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
            AssetDatabase.AddObjectToAsset(mesh, library);
            return mesh;
        }

        private static Vector3 Joint(float[] j, int i) => new Vector3(j[i * 3], j[i * 3 + 1], j[i * 3 + 2]);
        private static Vector3 Vec(float[] v) => new Vector3(v[0], v[1], v[2]);
        private static Bounds ToBounds(Box b) { var r = new Bounds(); r.SetMinMax(Vec(b.min), Vec(b.max)); return r; }

        private static GameObject Child(string name, Transform parent, params Type[] parts)
        {
            var o = new GameObject(name, parts);
            if (parent != null) o.transform.SetParent(parent, false);
            return o;
        }

        private static GameObject Model(string group, Transform parent, bool shadows = true, Func<Part, string> special = null)
        {
            var g = groups[group];
            var o = Child(group, parent);
            for (var i = 0; i < g.parts.Length; i++)
            {
                var part = Child($"{group}_{i}", o.transform, typeof(MeshFilter), typeof(MeshRenderer));
                part.GetComponent<MeshFilter>().sharedMesh = MakeMesh(part.name, g.parts[i], null);
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterial = Look(g.parts[i], special?.Invoke(g.parts[i]), 0, group == "Dock" && g.parts[i].texture == "weathered_planks" ? 1 : 0);
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return o;
        }

        // ---- The scene ----

        private static void Compose()
        {
            var world = Child("World", null).transform;
            // No party bunting or string over a battlefield.
            groups["Dock"].parts = groups["Dock"].parts.Where(p => !(p.doubleSided && p.texture == "" && p.vertices < 200)).ToArray();
            var dock = Model("Dock", world, true, p => p.emission.Max() > 0 ? "lamps" : null);
            foreach (var t in dock.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            Fortify.Build(Child("Forts", world).transform, SaveMesh, FortLook);
            BuildSmoke(world);
            Model("Islands", world, false, _ => "hills");
            BuildAsh(world);
            BuildOcean(world);
            var sky = BuildSky(world);

            var view = Child("Round", null, typeof(RoundView)).GetComponent<RoundView>();
            view.sky = sky;
            view.rig = BuildCamera();
            view.effects = BuildEffects(view.transform);
            view.blockers = groups["Dock"].bounds.Select(ToBounds).Concat(Fortify.Blockers).ToArray();
            view.floating = Enumerable.Range(0, 4).Select(i =>
            {
                var f = Model($"Float_{i}", world, false).transform;
                f.position = Vec(groups[$"Float_{i}"].origin);
                return f;
            }).ToArray();

            view.player = BuildCharacter("player", view.transform);
            view.player.transform.position = new Vector3(-0.42f, 0, -0.12f);
            view.arms = BuildCharacter("arms", view.transform);
            foreach (var r in view.arms.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            view.rivals = new Character[12];
            foreach (var (name, type) in new[] { ("rookie", 0), ("sharpshooter", 1), ("shield", 2) })
            {
                var first = BuildCharacter(name, view.transform);
                for (var spot = 0; spot < 4; spot++)
                {
                    if (spot == 3 && type != 1) continue;
                    var c = spot == 0 ? first : Object.Instantiate(first, view.transform);
                    c.name = $"{name} {spot}";
                    c.transform.SetPositionAndRotation(World.Spot(0, spot), Quaternion.LookRotation(-World.Spot(0, spot)));
                    view.rivals[type * 4 + spot] = c;
                }
            }

            view.gold = new[] { BuildBoat("gold", view.transform), BuildBoat("gold", view.transform) };
            view.barge = new[] { BuildBoat("barge", view.transform) };
            view.ferry = new[] { BuildBoat("ferry", view.transform) };
            view.boss = BuildBoss(view.transform);
            view.ally = Object.Instantiate(view.player, view.transform);
            view.ally.name = "ally";
            view.turret = Gunboat.Turret(view.transform, SaveMesh, materials["boss_steel"], materials["boss_fittings"]);
            view.turret.transform.position = World.Base[2] + World.Turret;
            view.sailSpeeds = new[] { 1.5f, -1.9f, 2.4f, 2.1f };
            var places = new[] { new Vector3(-45, World.Water, 95), new Vector3(40, World.Water, 140), new Vector3(95, World.Water, 210), new Vector3(-120, World.Water, 170) };
            var sizes = new[] { 1, 1.15f, 1.3f, 1.1f };
            view.sails = Enumerable.Range(0, 4).Select(i =>
            {
                var b = Child($"Sailboat {i}", world, typeof(BoatView)).GetComponent<BoatView>();
                Model($"Sail_{i}", b.transform, false);
                BuildWake(b.transform, 20 * sizes[i], 7 * sizes[i], -9 * sizes[i], 0.4f);
                b.transform.position = places[i];
                b.heel = 0.1f;
                return b;
            }).ToArray();

            var game = Child("Game", null, typeof(UIDocument), typeof(Sfx), typeof(GameLoop), typeof(Pace)).GetComponent<GameLoop>();
            game.view = view;
            game.rig = view.rig;
            game.sfx = game.GetComponent<Sfx>();
            game.document = game.GetComponent<UIDocument>();
            game.document.panelSettings = BuildPanel();
            game.visorSplats = Enumerable.Range(0, 4).Select(i => Texture($"splat_{i}")).ToArray();
        }

        private static PanelSettings BuildPanel()
        {
            var panel = Asset<PanelSettings>("Panel");
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "UI/Tidewall.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static T Asset<T>(string name) where T : ScriptableObject
        {
            var path = $"{Made}{name}.asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        private static CameraRig BuildCamera()
        {
            var o = Child("Camera", null, typeof(Camera), typeof(AudioListener), typeof(CameraRig));
            o.tag = "MainCamera";
            o.transform.SetPositionAndRotation(new Vector3(0, 1.52f, -0.5f), Quaternion.Euler(2.6f, 0, 0));
            var c = o.GetComponent<Camera>();
            c.fieldOfView = 50;
            c.nearClipPlane = 0.05f;
            c.farClipPlane = 4000;
            c.allowHDR = true;
            var extra = c.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = true;
            extra.antialiasing = AntialiasingMode.None;

            var profile = Asset<VolumeProfile>("Grade");
            foreach (var old in profile.components.ToArray()) Object.DestroyImmediate(old, true);
            profile.components.Clear();
            T Add<T>() where T : VolumeComponent { var v = profile.Add<T>(true); v.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(v, profile); return v; }
            Add<Tonemapping>().mode.value = TonemappingMode.ACES;
            var bloom = Add<Bloom>();
            bloom.threshold.value = 1.0f; bloom.intensity.value = 0.6f; bloom.scatter.value = 0.62f; bloom.tint.value = new Color(1, 0.9f, 0.78f);
            var grade = Add<ColorAdjustments>();
            grade.postExposure.value = 0.72f; grade.contrast.value = 6; grade.saturation.value = 2;
            var split = Add<SplitToning>();
            split.shadows.value = new Color(0.40f, 0.47f, 0.55f); split.highlights.value = new Color(0.62f, 0.52f, 0.40f); split.balance.value = 10;
            var grain = Add<FilmGrain>();
            grain.type.value = FilmGrainLookup.Thin1; grain.intensity.value = 0.22f; grain.response.value = 0.8f;
            var vignette = Add<Vignette>();
            vignette.intensity.value = 0.28f; vignette.smoothness.value = 0.5f;
            EditorUtility.SetDirty(profile);
            var volume = Child("Grade", o.transform, typeof(Volume)).GetComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return o.GetComponent<CameraRig>();
        }

        private static SkyLight BuildSky(Transform world)
        {
            var sun = Child("Sun", world, typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            RenderSettings.sun = sun;
            RenderSettings.skybox = Save("sky", "Tidewall/Sky", _ => { });
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0016f;

            var probe = Child("Sky reflections", world, typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.hdr = true;
            probe.cullingMask = 0; // the sky only
            probe.size = Vector3.one * 5000;
            probe.farClipPlane = 4000;
            probe.transform.position = new Vector3(0, 3, 6);

            var sky = Child("Sky", world, typeof(SkyLight)).GetComponent<SkyLight>();
            sky.sun = sun;
            sky.probe = probe;
            sky.lamps = materials["lamps"];
            sky.enabled = false; // run OnEnable again now that everything is set
            sky.enabled = true;
            return sky;
        }

        private static Mesh SaveMesh(Mesh mesh) { mesh.RecalculateTangents(); mesh.RecalculateBounds(); return Keep(mesh); }

        private static Material FortLook(string kind) => Save("fort_" + kind, "Tidewall/Lit", m =>
        {
            var wood = kind == "wood";
            m.SetTexture("_BaseMap", Texture(wood ? "weathered_planks_diff" : "burlap_diff"));
            m.SetTexture("_ArmMap", wood ? Texture("weathered_planks_arm") : null);
            m.SetTexture("_BumpMap", Texture(wood ? "weathered_planks_nor" : "burlap_nor"));
            m.SetFloat("_BumpScale", wood ? 1.4f : 1.2f);
            m.SetFloat("_Roughness", wood ? 1 : 0.95f);
        });

        /// <summary>Smoke columns far out, as if other piers are fighting too.</summary>
        private static void BuildSmoke(Transform world)
        {
            var card = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Quad.fbx"));
            card.name = "Smoke card";
            Keep(card);
            var places = new[] { (new Vector3(-150, 0, 330), 260f, 230f, 0.45f, 1.3f), (new Vector3(-20, 0, 420), 190f, 200f, 0.42f, 5.1f), (new Vector3(330, 0, 380), 260f, 250f, 0.38f, 8.7f) };
            for (var i = 0; i < places.Length; i++)
            {
                var (at, width, height, lean, seed) = places[i];
                var o = Surface($"Smoke {i}", world, card, Save($"smoke_{i}", "Tidewall/Smoke", m =>
                {
                    m.SetFloat("_Seed", seed);
                    m.SetFloat("_Lean", lean);
                    m.SetColor("_Color", new Color(0.030f, 0.026f, 0.028f, 0.94f));
                }));
                o.transform.position = at + Vector3.up * (height / 2 + World.Water);
                o.transform.localScale = new Vector3(width, height, 1);
            }
        }

        /// <summary>Ash and a few embers drifting over the pier.</summary>
        private static void BuildAsh(Transform world)
        {
            var p = Particles("Ash", world, Save("ash", "Tidewall/Effect", m =>
            {
                m.SetTexture("_BaseMap", Texture("soft"));
                m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
                m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
                m.SetFloat("_Lit", 0);
            }), 170, 0, 0);
            var main = p.main;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7, 11);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.66f, 0.58f, 0.55f), new Color(1.6f, 0.62f, 0.22f, 0.8f));
            var emission = p.emission; emission.enabled = true; emission.rateOverTime = 16;
            var shape = p.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(-3, 2.6f, 5); shape.scale = new Vector3(24, 5, 14);
            var drift = p.velocityOverLifetime; drift.enabled = true;
            drift.x = new ParticleSystem.MinMaxCurve(0.25f, 0.7f); drift.y = new ParticleSystem.MinMaxCurve(-0.12f, 0.1f); drift.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var sway = p.noise; sway.enabled = true; sway.strength = 0.25f; sway.frequency = 0.35f;
        }

        private static Mesh Flat(string name, float width, float depth, int cells = 1)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (var z = 0; z <= cells; z++) for (var x = 0; x <= cells; x++)
            {
                float a = x / (float)cells, b = z / (float)cells;
                v.Add(new Vector3((a - 0.5f) * width, 0, (b - 0.5f) * depth));
                uv.Add(new Vector2(a, b));
                if (x == cells || z == cells) continue;
                var i = z * (cells + 1) + x;
                t.AddRange(new[] { i, i + cells + 1, i + 1, i + 1, i + cells + 1, i + cells + 2 });
            }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, library);
            return mesh;
        }

        /// <summary>A round sheet of water: fine near the pier so it can roll, coarse at the horizon.</summary>
        private static Mesh Rings(string name)
        {
            const int around = 176;
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            var v = new List<Vector3>(); var t = new List<int>();
            for (var r = 9f; ; r = r < 60 ? r + 0.75f + r * 0.012f : r * 1.13f)
            {
                r = Mathf.Min(r, 3600);
                for (var i = 0; i <= around; i++) v.Add(new Vector3(Mathf.Sin(i * Mathf.PI * 2 / around) * r, 0, Mathf.Cos(i * Mathf.PI * 2 / around) * r));
                if (r >= 3600) break;
            }
            for (var k = 0; k + around + 1 < v.Count; k++)
                if (k % (around + 1) != around) t.AddRange(new[] { k, k + around + 1, k + 1, k + 1, k + around + 1, k + around + 2 });
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (mesh.normals[0].y < 0) { mesh.triangles = t.AsEnumerable().Reverse().ToArray(); mesh.RecalculateNormals(); }
            AssetDatabase.AddObjectToAsset(mesh, library);
            return mesh;
        }

        private static GameObject Surface(string name, Transform parent, Mesh mesh, Material material)
        {
            var o = Child(name, parent, typeof(MeshFilter), typeof(MeshRenderer));
            o.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return o;
        }

        private static void BuildOcean(Transform world)
        {
            var o = Surface("Ocean", world, Rings("Ocean"), Save("ocean", "Tidewall/Ocean", m => m.SetTexture("_Waves", Texture("waves"))));
            o.transform.position = new Vector3(0, World.Water, 0);
        }

        private static void BuildWake(Transform boat, float length, float width, float x, float strength)
        {
            var o = Surface("Wake", boat, Flat($"Wake {length:0}x{width:0}", length, width), Save($"wake_{strength * 100:0}", "Tidewall/Wake", m => m.SetFloat("_Strength", strength)));
            o.transform.localPosition = new Vector3(x, 0.05f, 0);
        }

        private static BoatView BuildBoat(string type, Transform parent)
        {
            var b = Child($"Boat {type}", parent, typeof(BoatView)).GetComponent<BoatView>();
            Model($"Boat_{type}", b.transform, false);
            b.target = ToBounds(groups[$"Boat_{type}"].bounds[0]);
            b.fast = type == "gold";
            if (groups.TryGetValue($"Boat_{type}_target", out var g))
            {
                var t = Model(g.name, b.transform, false);
                t.transform.localPosition = Vec(g.origin);
                b.targetObject = t;
                if (type == "ferry") b.flag = t.GetComponentInChildren<MeshFilter>();
            }
            float length = type == "gold" ? 30 : type == "ferry" ? 34 : 20, hull = type == "gold" ? 8.6f : type == "ferry" ? 19 : 14;
            BuildWake(b.transform, length, type == "gold" ? 8 : 10, -length / 2 + hull * 0.42f, type == "gold" ? 1.2f : 0.7f);
            return b;
        }

        /// <summary>Which soldier each side uses, the colour its cloth is dyed, and its armband.</summary>
        private static (string model, Color cloth, Color band) Kit(string outfit) => outfit switch
        {
            "rookie" => ("Military_Male_04", new Color(0.62f, 0.50f, 0.34f), World.Paint(Rules.RivalType.Rookie)),
            "sharpshooter" => ("Military_Male_03", new Color(0.36f, 0.36f, 0.40f), World.Paint(Rules.RivalType.Sharpshooter)),
            "shield" => ("Military_Male_04", new Color(0.30f, 0.27f, 0.26f), World.Paint(Rules.RivalType.Shield)),
            "captain" => ("Military_Male_03", new Color(0.52f, 0.24f, 0.18f), World.Paint(Rules.RivalType.Shield)),
            _ => ("Military_Male_03", new Color(0.56f, 0.59f, 0.56f), World.Player),
        };

        private static Material Uniform(string part, string outfit, Color cloth, Color band, Vector3 shoulder) => Save($"{part}_{(outfit == "arms" ? "player" : outfit)}", "Tidewall/Lit", m =>
        {
            m.SetTexture("_BaseMap", Skin(part + "_diff"));
            m.SetTexture("_BumpMap", Skin(part + "_nor"));
            m.SetFloat("_BumpScale", 1.1f);
            m.SetFloat("_Roughness", part.EndsWith("head") ? 0.62f : part.EndsWith("helmet") ? 0.82f : 0.9f);
            cloth.a = 1;
            m.SetColor("_Team", cloth);
            band.a = part.EndsWith("body") ? 1 : 0;
            m.SetColor("_Band", band);
            m.SetVector("_Shoulder", shoulder);
        });

        private static Texture2D Skin(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Soldiers.Folder + name + ".jpg");

        private static BossView BuildBoss(Transform parent)
        {
            var boss = Child("Boss", parent, typeof(BoatView), typeof(BossView)).GetComponent<BossView>();
            boss.boat = boss.GetComponent<BoatView>();
            Material Metal(string name, float roughness, float metallic, float grime) => Save(name, "Tidewall/Lit", m =>
            {
                m.SetTexture("_BumpMap", Texture("rusty_painted_metal_nor"));
                m.SetTexture("_ArmMap", Texture("rusty_painted_metal_arm"));
                m.SetFloat("_BumpScale", 0.8f);
                m.SetFloat("_Roughness", roughness);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Grime", grime);
                m.SetFloat("_Cull", (float)CullMode.Off);
            });
            var fittings = Metal("boss_fittings", 0.8f, 0, 0.3f);
            Gunboat.Build(boss.transform, SaveMesh, Metal("boss_steel", 0.9f, 0.35f, 1), fittings, Metal("boss_tanks", 0.6f, 0, 0.8f), Save("boss_stripes", "Tidewall/Lit", m => { m.SetTexture("_BaseMap", Texture("hazard")); m.SetFloat("_Roughness", 0.7f); m.SetFloat("_Grime", 0.8f); }));
            Fortify.Bags(boss.transform, new Vector3(3.4f, 1.5f, -0.75f), 1.6f, 3, SaveMesh, FortLook("bags"));
            var hull = new List<GameObject>();
            foreach (Transform t in boss.transform) hull.Add(t.gameObject);
            boss.wreck = Gunboat.Break(boss.transform, hull, SaveMesh);
            boss.tnt = Gunboat.Tnt(boss.transform, SaveMesh, FortLook("wood"), Metal("tnt_sticks", 0.75f, 0, 0.25f), fittings);
            boss.tntBox = Gunboat.TntBox;
            var flag = Model("Boat_ferry_target", boss.transform);
            flag.transform.localPosition = new Vector3(-4.15f, 5.35f, 0);
            flag.transform.localScale = Vector3.one * 0.55f;
            boss.boat.flag = flag.GetComponentInChildren<MeshFilter>();
            BuildWake(boss.transform, 24, 9, -7, 0.8f);
            boss.whole = hull.Concat(new[] { boss.tnt, flag, boss.transform.Find("Wake").gameObject }).ToArray();
            boss.captain = BuildCharacter("captain", boss.transform);
            boss.captain.transform.localPosition = new Vector3(Gunboat.GunX, Gunboat.GunDeck, -0.05f);
            boss.captain.transform.localRotation = Quaternion.Euler(0, 180, 0);
            boss.barrels = Gunboat.Rotary(boss.captain.marker, SaveMesh, fittings);
            boss.captain.muzzle.localPosition = new Vector3(0, 0.05f, 1.25f);
            boss.armour = Gunboat.Armour;
            return boss;
        }

        private static Character BuildCharacter(string outfit, Transform parent)
        {
            var parts = outfit == "captain" ? "shield" : outfit; // the captain borrows a marker and goggles
            var c = Child(outfit, parent, typeof(Character)).GetComponent<Character>();
            var kit = Kit(outfit);
            var soldier = Soldiers.Bake(kit.model, outfit == "arms", SaveMesh);
            c.bones = new Transform[soldier.Joints.Length];
            for (var i = 0; i < c.bones.Length; i++)
            {
                var up = Character.Parent[i];
                c.bones[i] = Child($"Bone {i}", up < 0 ? c.transform : c.bones[up]).transform;
                c.bones[i].localPosition = soldier.Joints[i] - (up < 0 ? Vector3.zero : soldier.Joints[up]);
            }
            var body = Child("Body", c.transform, typeof(SkinnedMeshRenderer)).GetComponent<SkinnedMeshRenderer>();
            body.sharedMesh = soldier.Mesh;
            body.sharedMaterials = soldier.Parts.Select(part => Uniform(part, outfit, kit.cloth, kit.band, soldier.Joints[Character.ArmR])).ToArray();
            body.bones = c.bones;
            body.rootBone = c.bones[0];
            body.localBounds = new Bounds(new Vector3(0, 0, 0.1f), new Vector3(2.4f, 2.8f, 2.4f));
            body.updateWhenOffscreen = false;
            c.marker = Model($"Marker_{parts}", c.transform).transform;
            c.muzzle = Child("Muzzle", c.marker).transform;
            c.muzzle.localPosition = Vec(groups[$"Marker_{parts}"].origin);
            if (groups.ContainsKey($"Lens_{parts}"))
            {
                var lens = Model($"Lens_{parts}", c.bones[Character.Head], false);
                c.lens = lens.GetComponentInChildren<Renderer>();
                // The goggles were made for another head: move them over these eyes, with a dark frame behind the glass.
                var glass = c.lens.GetComponent<MeshFilter>().sharedMesh.bounds;
                var eyes = soldier.Eyes - soldier.Joints[Character.Head];
                lens.transform.localScale = new Vector3(0.86f, 1, 0.94f);
                lens.transform.localPosition = new Vector3(0, eyes.y - glass.center.y, eyes.z + 0.060f - glass.max.z * 0.94f);
                // Tinted mirror glass, so it picks up the sky.
                c.lens.sharedMaterial = Save($"lens_{outfit}", "Tidewall/Lit", m =>
                {
                    var glow = c.lens.sharedMaterial.GetColor("_EmissionColor");
                    m.SetColor("_EmissionColor", glow * 0.35f);
                    m.SetColor("_Team", new Color(0.12f + glow.r * 11, 0.12f + glow.g * 11, 0.12f + glow.b * 11, 1));
                    m.SetVector("_Shoulder", new Vector4(glass.center.x, glass.center.y, 1 / glass.extents.x, 1 / glass.extents.y));
                    m.SetFloat("_Glass", 1); m.SetFloat("_Roughness", 0.10f); m.SetFloat("_Metallic", 0.75f);
                });
                var frame = Object.Instantiate(lens, c.bones[Character.Head]);
                frame.name = "Goggle frame";
                frame.transform.localScale = new Vector3(0.93f, 1.26f, 0.95f);
                frame.transform.localPosition = lens.transform.localPosition + Vector3.Scale(glass.center, Vector3.one - frame.transform.localScale) + Vector3.back * 0.016f;
                frame.GetComponentInChildren<Renderer>().sharedMaterial = Save("goggle_frame", "Tidewall/Lit", m => { m.SetFloat("_Glass", 0.3f); m.SetFloat("_Roughness", 0.6f); m.SetColor("_Team", new Color(0.03f, 0.03f, 0.033f, 1)); });
            }
            if (outfit == "shield") c.shield = Model("Shield", c.transform).transform;
            return c;
        }

        private static Effects BuildEffects(Transform parent)
        {
            var fx = Child("Effects", parent, typeof(Effects)).GetComponent<Effects>();
            fx.quad = Keep(Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Quad.fbx")));
            fx.ball = Keep(Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Sphere.fbx")));
            White(fx.quad);
            White(fx.ball);
            Material Paint(string name, string texture, bool lit, bool add, bool through) => Save(name, "Tidewall/Effect", m =>
            {
                m.SetTexture("_BaseMap", texture == null ? null : Texture(texture));
                m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
                m.SetFloat("_Dst", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                m.SetFloat("_ZTest", (float)(through ? CompareFunction.Always : CompareFunction.LessEqual));
                m.SetFloat("_Lit", lit ? 1 : 0);
                if (lit) m.EnableKeyword("_LIT"); else m.DisableKeyword("_LIT");
                if (through) m.renderQueue = 3100;
            });
            fx.splats = Enumerable.Range(0, 4).Select(i => Paint($"splat_{i}", $"splat_{i}", true, false, false)).ToArray();
            fx.pellet = Paint("pellet", null, false, false, false);
            fx.glint = Paint("glint", "glint", false, true, true);
            fx.drops = Particles("Drops", fx.transform, Paint("drop", "drop", false, false, false), 600, 1, 0);
            fx.puffs = Particles("Puffs", fx.transform, Paint("puff", "soft", false, false, false), 140, 0, 1);
            fx.flames = Billows("Flames", fx.transform, Paint("flame", "billow", false, true, false), 420, true);
            fx.fumes = Billows("Fumes", fx.transform, Paint("fume", "billow", false, false, false), 520, false);
            fx.flames.GetComponent<ParticleSystemRenderer>().sortingFudge = -20; // fire shows through its own smoke
            fx.flames.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetColor("_Tint", new Color(3.4f, 3.2f, 3.0f, 1));
            return fx;
        }

        /// <summary>Tumbling, spreading puffs that slow down in the air: hot ones for fire, dark ones for smoke.</summary>
        private static ParticleSystem Billows(string name, Transform parent, Material material, int max, bool hot)
        {
            var p = Particles(name, parent, material, max, hot ? -0.05f : -0.03f, 1);
            var main = p.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var turn = p.rotationOverLifetime; turn.enabled = true; turn.z = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
            var size = p.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1, hot ? new AnimationCurve(new Keyframe(0, 0.35f), new Keyframe(0.25f, 1), new Keyframe(1, 1.25f)) : new AnimationCurve(new Keyframe(0, 0.45f), new Keyframe(0.3f, 1.15f), new Keyframe(1, 2.1f)));
            var slow = p.limitVelocityOverLifetime; slow.enabled = true; slow.limit = 100; slow.dampen = 0; slow.drag = hot ? 3.2f : 1.9f;
            var g = new Gradient();
            if (hot) g.SetKeys(new[] { new GradientColorKey(new Color(1, 0.86f, 0.55f), 0), new GradientColorKey(new Color(1, 0.47f, 0.12f), 0.3f), new GradientColorKey(new Color(0.62f, 0.12f, 0.02f), 0.75f), new GradientColorKey(new Color(0.2f, 0.03f, 0.01f), 1) },
                new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0.75f, 0.4f), new GradientAlphaKey(0, 1) });
            else g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.14f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0, 1) });
            var fade = p.colorOverLifetime; fade.enabled = true; fade.color = g;
            return p;
        }

        private static void White(Mesh mesh)
        {
            mesh.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), mesh.vertexCount).ToArray();
        }

        private static ParticleSystem Particles(string name, Transform parent, Material material, int max, float gravity, float grow)
        {
            var p = Child(name, parent, typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            var main = p.main;
            main.loop = true; main.playOnAwake = true; main.maxParticles = max; main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0; main.startLifetime = 0.28f; main.startSize = 0.2f;
            var emission = p.emission; emission.enabled = false;
            var shape = p.shape; shape.enabled = false;
            var size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, grow > 0 ? AnimationCurve.Linear(0, 0.4f, 1, 1.8f) : new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.7f, 1), new Keyframe(1, 0)));
            if (grow > 0)
            {
                var fade = p.colorOverLifetime;
                fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
                fade.color = g;
            }
            var r = p.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return p;
        }

        // ---- Preview pictures ----

        public static void BuildAndLook() { Build(); AimCheck(); Still(); Lineup(); }

        public static void AimAndLook() { AimCheck(); Still(); Lineup(); }

        public static void BuildAndStill() { Build(); Still(); }

        public static void BuildAndLineup() { Build(); Lineup(); }

        /// <summary>Aims at a rival from cover, stands up, ducks again, and logs how far the crosshair slid off them.</summary>
        public static void AimCheck()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var rig = Object.FindFirstObjectByType<CameraRig>();
            rig.Setup();
            rig.View.aspect = 16 / 9f;
            foreach (var third in new[] { true, false }) foreach (var hold in new[] { false, true })
            {
                float worst = 0, back = 0;
                for (var stage = 0; stage < 3; stage++) for (var spot = 0; spot < 3; spot++)
                {
                    var target = World.Spot(stage, spot) + Vector3.up * 1.35f;
                    rig.Third = third;
                    rig.Depth = null;
                    rig.Level();
                    var aim = Vector2.zero;
                    // Settle in cover with the crosshair on the target.
                    for (var i = 0; i < 400; i++) { rig.Tick(1 / 60f, 0, aim, 0, World.Base[stage], 0); aim = Vector2.Lerp(aim, rig.Project(target), 0.3f); }
                    rig.Depth = hold ? ray => Vector3.Distance(ray.origin, target) : (Func<Ray, float>)null;
                    float Off() { var ray = rig.Aim(aim); return Vector3.Cross(ray.direction, target - ray.origin).magnitude; }
                    void Go(float from, float to, ref float most) { for (var i = 1; i <= 40; i++) { rig.Tick(1 / 60f, Mathf.Lerp(from, to, i / 11f), aim, 0, World.Base[stage], 0); most = Mathf.Max(most, Off()); } }
                    Go(0, 1, ref worst);
                    Go(1, 0, ref back);
                    for (var i = 0; i < 5; i++) { Go(0, 1, ref worst); Go(1, 0, ref back); }
                }
                Debug.Log($"AIM {(third ? "shoulder" : "first person")} {(hold ? "held" : "not held")}: slides {worst * 100:0.0} cm standing up, {back * 100:0.0} cm ducking");
            }
            // Like a real player: line one up in cover, stand up, swing to another, duck, and do it again.
            var view = Object.FindFirstObjectByType<RoundView>();
            view.boss.gameObject.SetActive(false);
            rig.Third = true;
            rig.Depth = view.Depth;
            rig.Level();
            Random.InitState(4);
            var at = Vector2.zero;
            float up = 0, down = 0, turned = 0;
            void Settle(float peek, Vector3 on) { for (var i = 0; i < 200; i++) { rig.Tick(1 / 60f, peek, at, 0, Vector3.zero, 0); at = Vector2.Lerp(at, rig.Project(on), 0.2f); } }
            float Slide(float from, float to, Vector3 on)
            {
                float most = 0;
                for (var i = 1; i <= 25; i++) { rig.Tick(1 / 60f, Mathf.Lerp(from, to, i / 11f), at, 0, Vector3.zero, 0); var ray = rig.Aim(at); most = Mathf.Max(most, Vector3.Cross(ray.direction, on - ray.origin).magnitude); }
                return most;
            }
            for (var n = 0; n < 60; n++)
            {
                Vector3 a = World.Spot(0, Random.Range(0, 3)) + Vector3.up * 1.35f, b = World.Spot(0, Random.Range(0, 3)) + Vector3.up * 1.35f;
                Settle(0, a);
                up = Mathf.Max(up, Slide(0, 1, a));
                Settle(1, b);
                down = Mathf.Max(down, Slide(1, 0, b));
                turned = Mathf.Max(turned, rig.Turned);
            }
            Debug.Log($"AIM 60 peeks, switching targets: slides {up * 100:0.0} cm standing up, {down * 100:0.0} cm ducking, view off by {turned * Mathf.Rad2Deg:0.0} degrees at most in cover");
            // The same against the boss, from the last wall: its captain, and points on and just off the hull.
            view.boss.gameObject.SetActive(true);
            view.boss.captain.Setup();
            view.boss.transform.position = new Vector3(-1.5f, World.Water, BossView.Distance);
            view.boss.captain.Apply(new Pose { Rise = 1, Ready = 1, Aim = rig.transform.position });
            up = down = 0;
            Vector3 home = World.Base[2];
            void Hold(float peek, Vector3 on) { for (var i = 0; i < 200; i++) { rig.Tick(1 / 60f, peek, at, 0, home, 0); at = Vector2.Lerp(at, rig.Project(on), 0.2f); } }
            float Drift(float from, float to, Vector3 on)
            {
                float most = 0;
                for (var i = 1; i <= 25; i++) { rig.Tick(1 / 60f, Mathf.Lerp(from, to, i / 11f), at, 0, home, 0); var ray = rig.Aim(at); most = Mathf.Max(most, Vector3.Cross(ray.direction, on - ray.origin).magnitude); }
                return most;
            }
            foreach (var on in new[] { view.boss.captain.HeadCenter, view.boss.captain.ChestCenter, view.boss.transform.TransformPoint(-3.5f, 2.6f, -1.2f), view.boss.transform.TransformPoint(4, 1, -1.5f) })
            {
                rig.Level();
                Hold(0, on);
                var rise = Drift(0, 1, on);
                var fall = Drift(1, 0, on);
                Debug.Log($"AIM boss {on}: slides {rise * 100:0.0} cm standing up, {fall * 100:0.0} cm ducking");
            }
            rig.Depth = null;
        }

        /// <summary>Draws a staged moment to Logs/still-*.png without starting the game.</summary>
        public static void Still()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var view = Object.FindFirstObjectByType<RoundView>();
            var eye = view.rig.transform;
            foreach (var c in view.GetComponentsInChildren<Character>(true)) { c.Setup(); c.gameObject.SetActive(false); }
            void Show(Character c, Pose p) { c.gameObject.SetActive(true); c.Apply(p); }
            Show(view.rivals[0], new Pose { Rise = 1, Ready = 1, Aim = eye.position });
            Show(view.rivals[4 + 1], new Pose { Rise = 1, Ready = 1, Aim = eye.position });
            Show(view.rivals[8 + 2], new Pose { Rise = 1, Ready = 1, Aim = eye.position });
            view.gold[0].transform.position = new Vector3(-12, World.Water, 52);
            view.gold[1].gameObject.SetActive(false);
            view.ferry[0].transform.position = new Vector3(14, World.Water, 40);
            view.barge[0].transform.position = new Vector3(-26, World.Water, 40);
            view.boss.transform.position = new Vector3(0, -40, 60);
            var rig = view.rig;
            rig.Setup();
            rig.Third = true;
            view.arms.gameObject.SetActive(false);
            void Shot(string name, int stage, float peek, float run, float dusk, Vector2 aim)
            {
                foreach (var c in view.rivals) if (c != null) c.gameObject.SetActive(false);
                var at = World.Base[stage] + Vector3.right * run * 2.2f + Vector3.back * Mathf.Abs(run) * 0.7f;
                for (var i = 0; i < 4; i++) rig.Tick(10, peek, aim, 1, at, run);
                for (var spot = 0; spot < 3 && run == 0; spot++)
                {
                    var c = view.rivals[new[] { 0, 5, 10 }[spot]];
                    var place = World.Spot(stage, spot);
                    c.transform.SetPositionAndRotation(place, Quaternion.LookRotation(World.Base[stage] - place));
                    Show(c, new Pose { Rise = 1, Ready = 1, Aim = eye.position });
                }
                view.player.transform.SetPositionAndRotation(at + (run == 0 ? new Vector3(-0.42f, 0, -0.12f) : Vector3.zero), Quaternion.Euler(0, 90 * run, 0));
                Show(view.player, new Pose { Rise = peek, Ready = peek, Run = Mathf.Abs(run), Stride = 1.1f, Aim = run == 0 ? rig.Aim(aim).GetPoint(14) : at + Vector3.right * run * 8 + Vector3.up * 1.2f });
                Debug.Log($"POSE {name} hips {view.player.bones[0].position.y:0.00} head {view.player.HeadCenter.y:0.00}");
                Picture(view, name, dusk);
            }
            Shot("cover", 0, 0, 0, 0, Vector2.zero);
            Shot("aim", 0, 1, 0, 0, new Vector2(-0.3f, 0));
            // The stages of a roll, side by side.
            foreach (var c in view.rivals) if (c != null) c.gameObject.SetActive(false);
            for (var i = 0; i < 4; i++) rig.Tick(10, 0, Vector2.zero, 1, World.Base[0] + new Vector3(2.2f, 0, -0.45f), 1);
            foreach (var r in new[] { 0.08f, 0.2f, 0.32f, 0.45f, 0.6f, 0.75f, 0.9f })
            {
                var at = World.Base[0] + new Vector3(2.2f, 0, -0.45f);
                var pose = new Pose { Low = 1, Run = 1, Stride = 5, Ground = at + new Vector3(0.62f - (r - 0.0f) * 2.5f + 0.4f, 0.05f, 0.2f), Aim = at + new Vector3(8, 0.8f, 0.6f) };
                RoundView.RollPose(ref pose, r);
                RoundView.RollBody(view.player.transform, at, 1, RoundView.RollTurn(r));
                Show(view.player, pose);
                view.player.Settle(Mathf.Clamp01(pose.Tuck * 3), 0);
                Picture(view, $"roll{(int)(r * 100):00}", 0.1f);
            }
            var home = World.Base[0] + new Vector3(2.2f, 0, -0.45f);
            foreach (var (name, pose) in new[] { ("low", new Pose { Low = 1, Run = 1, Stride = 1.2f, Aim = home + new Vector3(8, 0.8f, 0.6f) }), ("slide", new Pose { Slide = 1, Aim = home + new Vector3(8, 0.8f, 0.6f) }) })
            {
                RoundView.RollBody(view.player.transform, home, 1, 0);
                Show(view.player, pose);
                if (pose.Slide > 0) view.player.Settle(1, 0);
                Picture(view, name, 0.1f);
            }
            RoundView.RollBody(view.player.transform, World.Base[0], 0, 0);
            Shot("second", 1, 1, 0, 0.28f, Vector2.zero);
            Shot("third", 2, 0, 0, 0.56f, Vector2.zero);
            Shot("last", 2, 1, 0, 1, new Vector2(0.2f, 0));
            view.barge[0].gameObject.SetActive(false);
            view.ferry[0].gameObject.SetActive(false);
            view.boss.transform.position = new Vector3(-1.5f, World.Water, BossView.Distance);
            Show(view.boss.captain, new Pose { Rise = 1, Ready = 1, Aim = eye.position });
            view.ally.transform.SetPositionAndRotation(World.Ally, Quaternion.identity);
            Show(view.ally, new Pose { Rise = 1, Ready = 1, Aim = view.boss.captain.ChestCenter });
            view.player.gripR = view.turret.gripR; view.player.gripL = view.turret.gripL;
            view.player.marker.gameObject.SetActive(false);
            view.turret.Tick(10, true, rig.Aim(new Vector2(0.25f, 0.05f)).GetPoint(14), 0, false, null);
            Shot("bossduck", 2, 0, 0, 0.8f, new Vector2(0.25f, 0.05f));
            Shot("boss", 2, 1, 0, 0.8f, new Vector2(0.25f, 0.05f));
            eye.SetPositionAndRotation(new Vector3(-1.5f, 1.6f, 9.5f), Quaternion.Euler(3, 0, 0));
            Picture(view, "gunboat", 0.6f);
            rig.Third = true;
            for (var i = 0; i < 4; i++) rig.Tick(10, 1, new Vector2(0.15f, 0.05f), 1, World.Base[2], 0);
            // The same boat a moment after the TNT goes, and as it sinks. The fire only shows in the running game.
            view.boss.wreck.transform.SetParent(view.boss.transform, false);
            foreach (var part in view.boss.whole) part.SetActive(false);
            view.boss.captain.gameObject.SetActive(false);
            view.boss.wreck.Blow(view.boss.TntCenter);
            var steps = 0;
            foreach (var (name, until) in new[] { ("wreck1", 36), ("wreck2", 90), ("wreck3", 300) })
            {
                for (; steps < until; steps++) view.boss.wreck.Tick(1 / 60f, null, null, null);
                Picture(view, name, 0.6f);
            }
        }

        /// <summary>A close look at every body, standing and crouching, to Logs/still-lineup.png and still-back.png.</summary>
        public static void Lineup()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var view = Object.FindFirstObjectByType<RoundView>();
            foreach (var c in view.GetComponentsInChildren<Character>(true)) { c.Setup(); c.gameObject.SetActive(false); }
            var eye = view.rig.transform;
            view.rig.GetComponent<Camera>().fieldOfView = 34;
            foreach (var b in view.GetComponentsInChildren<BoatView>(true)) b.gameObject.SetActive(false);
            var cast = new[] { view.rivals[0], view.rivals[5], view.rivals[10], view.player, view.rivals[1] };
            foreach (var back in new[] { false, true })
            {
                eye.SetPositionAndRotation(new Vector3(-1, 1.35f, 1.4f), Quaternion.Euler(4, 0, 0));
                for (var i = 0; i < cast.Length; i++)
                {
                    var at = new Vector3(-1 + (i - 2) * 1.05f, 0, 5.9f);
                    cast[i].gameObject.SetActive(true);
                    cast[i].transform.SetPositionAndRotation(at, Quaternion.Euler(0, back ? 20 : 180 - (i - 2) * 9, 0));
                    cast[i].Apply(new Pose { Rise = i == 4 ? 0 : 1, Ready = i == 3 || i == 4 ? 0 : 1, Aim = back ? at + new Vector3(3, 1.4f, 8) : eye.position + Vector3.right * 0.5f });
                }
                Picture(view, back ? "back" : "lineup", 0);
            }
            for (var i = 0; i < cast.Length; i++)
            {
                var at = new Vector3(-1 + (i - 2) * 1.05f, 0, 5.9f);
                cast[i].transform.SetPositionAndRotation(at, Quaternion.Euler(0, 90, 0));
                cast[i].Apply(new Pose { Run = 1, Stride = i * Mathf.PI * 0.4f, Aim = at + new Vector3(8, 1.2f, 0) });
            }
            Picture(view, "stride", 0);
        }

        private static void Picture(RoundView view, string name, float dusk)
        {
            // Without this, bodies keep the pose of the picture before.
            foreach (var skin in view.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
            view.sky.dusk = dusk;
            view.sky.enabled = false;
            view.sky.enabled = true;
            view.sky.probe.RenderProbe();
            var camera = view.rig.GetComponent<Camera>();
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            for (var i = 0; i < 2; i++)
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes($"Logs/still-{name}.png", image.EncodeToPNG());
            RenderTexture.active = null;
        }
    }
}
