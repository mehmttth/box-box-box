using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BoxBoxBox.EditorTools
{
    /// <summary>
    /// Scene dressing outside (and on the floor of) the garage: track-side props,
    /// pit-lane markings, floor wear, lighting balance. Called from SceneBuilder.
    ///
    /// Props come from Tools/Blender/export_env.py (Art/Models/Env/EnvProps.fbx,
    /// one merged mesh per source prop of Assets/Props/Models/08-Pist). Every
    /// row/group of props is combined here into ONE static mesh with one
    /// sub-mesh per material and saved under Art/Generated/Env, so the whole
    /// track side costs a few draw calls. Ground marks are unlit alpha quads
    /// (BBB/EnvDecal) using small procedural textures.
    ///
    /// World layout (Unity metres): garage x -5..5, z -6..0, opening +Z.
    /// Pit lane z 0..10, pit wall z 10..11, track z 11..25, far side beyond.
    /// Nothing here adds lights; props cast sun shadows only inside the shadow distance.
    /// </summary>
    public static class EnvironmentBuilder
    {
        const string EnvModel = "Assets/_Project/Art/Models/Env/EnvProps.fbx";
        const string EnvMatJson = "Assets/_Project/Art/Models/Env/env_materials.json";
        const string EnvMatDir = "Assets/_Project/Art/Materials/Env";
        const string GenEnv = PrefabBuilder.GenDir + "/Env";

        const float PitLaneHalfLength = 84f;   // pit lane / pit wall / pit buildings: x -84..84
        const float WorldHalf = 1000f;         // ground and track run out into the fog
        const float PitWallZ = 10.5f;
        const float TrackNear = 11f, TrackFar = 25f;

        [System.Serializable] class MatDef { public string name; public float[] color; public float roughness; public float metallic; public float[] emission; public float emissionStrength; public float alpha; }
        [System.Serializable] class MatFile { public MatDef[] materials; }

        class Prop { public Mesh mesh; public Material[] mats; public Matrix4x4 local; public Bounds bounds; }

        static Dictionary<string, Prop> props;
        static Dictionary<string, Material> envMats;
        static Transform root;
        static int meshCount, triCount, subCount;

        // ================================================================ entry points
        /// <summary>Called right after SceneBuilder.BuildSurroundings().</summary>
        public static void Build(Dictionary<string, Transform> garageMarkers)
        {
            Directory.CreateDirectory(GenEnv);
            Directory.CreateDirectory(EnvMatDir);
            foreach (var old in AssetDatabase.FindAssets("t:Mesh", new[] { GenEnv }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(old));
            meshCount = 0; triCount = 0; subCount = 0;

            LoadMaterials();
            if (!LoadProps())
            {
                Debug.LogWarning("[BBB] Env: EnvProps.fbx yok, cevre dekoru atlandi (Tools/Blender/export_env.py calistir).");
                return;
            }
            root = new GameObject("Environment").transform;
            GameObjectUtility.SetStaticEditorFlags(root.gameObject, StaticEditorFlags.BatchingStatic);

            Ground();
            PitWall();
            FarSide();
            Stands();
            PitBuildings();
            Trees();
            Markings();
            Decals(garageMarkers);
            Colliders();
            AssetDatabase.SaveAssets();
            Debug.Log($"[BBB] Env: cevre kuruldu ({meshCount} birlesik mesh, {subCount} alt-mesh/cizim, {triCount} ucgen).");
        }

        /// <summary>Called right after SceneBuilder.BuildLighting(); may tune lights/volume.</summary>
        public static void AfterLighting(Dictionary<string, Transform> garageMarkers)
        {
            // Aerial perspective: distant stands/trees fade slightly into the sky
            // so the horizon does not read as a cut-off diorama. Starts far
            // beyond the garage, so the interior is untouched.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.85f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 380f;

            // Interior vs exterior balance. The garage is lit by its ceiling lamps
            // plus the global ambient; with the ambient this strong the inside reads
            // flat and as bright as the sunlit lane. A slightly lower, cooler sky
            // ambient and a darker ground bounce give the interior depth (lamp pools,
            // darker corners and undersides) while sunlit surfaces outside barely
            // change, so the lane does not burn out when seen from inside.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.53f, 0.60f, 0.71f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.40f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.19f, 0.18f, 0.17f);
            var probe = GameObject.Find("ReflectionProbe_Garage");
            if (probe && probe.TryGetComponent<ReflectionProbe>(out var rp)) rp.intensity = 0.8f;
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Spot && l.name.StartsWith("CeilingLight")) l.intensity *= 1.1f;

            // keep the post stack mild: no motion blur, bloom only on real highlights
            var vol = Object.FindFirstObjectByType<Volume>();
            if (vol && vol.sharedProfile)
            {
                if (vol.sharedProfile.TryGet<Bloom>(out var bl)) { bl.intensity.Override(0.15f); bl.threshold.Override(1.2f); }
                if (vol.sharedProfile.TryGet<MotionBlur>(out var mb)) { mb.active = false; mb.intensity.Override(0f); }
                EditorUtility.SetDirty(vol.sharedProfile);
            }
        }

        // ================================================================ assets
        static void LoadMaterials()
        {
            envMats = new Dictionary<string, Material>();
            if (!File.Exists(EnvMatJson)) return;
            var file = JsonUtility.FromJson<MatFile>(File.ReadAllText(EnvMatJson));
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var d in file.materials)
            {
                string path = $"{EnvMatDir}/{d.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool isNew = mat == null;
                if (isNew) mat = new Material(shader);
                ApplyDef(mat, d);
                if (isNew) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
                envMats[d.name] = mat;
            }
        }

        // Same conversion as MaterialBuilder.Apply (linear Blender colour -> sRGB),
        // with the very saturated diorama greens of the tree/flag props muted.
        static void ApplyDef(Material mat, MatDef d)
        {
            var c = new Color(d.color[0], d.color[1], d.color[2]);
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (h > 0.15f && h < 0.45f && s > 0.6f) c = Color.HSVToRGB(h, s * 0.72f, v * 0.9f);
            var srgb = c.gamma; srgb.a = 1f;
            mat.SetColor("_BaseColor", srgb);
            mat.SetFloat("_Metallic", d.metallic);
            mat.SetFloat("_Smoothness", Mathf.Clamp01((1f - d.roughness) * 0.9f));
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            if (d.emissionStrength > 0f)
            {
                mat.SetColor("_EmissionColor", new Color(d.emission[0], d.emission[1], d.emission[2]) * Mathf.Min(d.emissionStrength, 6f));
                mat.EnableKeyword("_EMISSION");
            }
            else { mat.SetColor("_EmissionColor", Color.black); mat.DisableKeyword("_EMISSION"); }
            mat.enableInstancing = true;
        }

        static Material FindMat(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            name = name.Replace(" (Instance)", "");
            if (envMats.TryGetValue(name, out var m)) return m;
            m = PrefabBuilder.Mat(name);
            if (m != null) return m;
            m = AssetDatabase.LoadAssetAtPath<Material>($"{EnvMatDir}/{name}.mat");
            if (m == null) Debug.LogWarning("[BBB] Env: malzeme bulunamadi " + name);
            return m;
        }

        static bool LoadProps()
        {
            props = new Dictionary<string, Prop>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(EnvModel);
            if (model == null) return false;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                var mesh = mf.sharedMesh;
                if (mesh == null || r == null) continue;
                var p = new Prop
                {
                    mesh = mesh,
                    mats = r.sharedMaterials.Select(x => FindMat(x ? x.name : null)).ToArray(),
                    local = mf.transform.localToWorldMatrix, // as the model would sit when instantiated
                };
                // footprint in the root frame
                var b = mesh.bounds;
                var bb = new Bounds(p.local.MultiplyPoint3x4(b.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    bb.Encapsulate(p.local.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                p.bounds = bb;
                props[mf.name] = p;
            }
            return props.Count > 0;
        }

        static Prop P(string name)
        {
            if (props.TryGetValue(name, out var p)) return p;
            Debug.LogWarning("[BBB] Env: prop yok " + name);
            return null;
        }

        // ================================================================ mesh batching
        /// <summary>Collects prop instances and quads, writes one mesh with one sub-mesh per material.</summary>
        class Batch
        {
            readonly Dictionary<Material, List<CombineInstance>> parts = new();
            readonly List<Material> order = new();
            readonly List<Mesh> temp = new();
            public int Count => order.Count;

            public void Add(Mesh mesh, int sub, Material mat, Matrix4x4 m)
            {
                if (mat == null || mesh == null) return;
                if (!parts.TryGetValue(mat, out var l)) { l = new List<CombineInstance>(); parts[mat] = l; order.Add(mat); }
                l.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = m });
            }

            public void Add(Prop p, Vector3 pos, float yaw = 0f, Vector3? scale = null)
            {
                if (p == null) return;
                var m = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), scale ?? Vector3.one) * p.local;
                for (int i = 0; i < p.mesh.subMeshCount; i++)
                    Add(p.mesh, i, p.mats[Mathf.Min(i, p.mats.Length - 1)], m);
            }

            public void Add(Quads q, Material mat)
            {
                if (q.v.Count == 0) return;
                var mesh = q.ToMesh();
                temp.Add(mesh);
                Add(mesh, 0, mat, Matrix4x4.identity);
            }

            /// <param name="far">distant props: quantised storage (smaller asset/memory)</param>
            public GameObject Build(string name, Transform parent, ShadowCastingMode shadows = ShadowCastingMode.On, bool receiveShadows = true, bool far = false)
            {
                if (order.Count == 0) return null;
                var subs = new List<CombineInstance>();
                foreach (var mat in order)
                {
                    var part = new Mesh { indexFormat = IndexFormat.UInt32 };
                    part.CombineMeshes(parts[mat].ToArray(), true, true);
                    subs.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity });
                }
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(subs.ToArray(), false, false);
                foreach (var s in subs) Object.DestroyImmediate(s.mesh);
                foreach (var t in temp) Object.DestroyImmediate(t);
                mesh.RecalculateBounds();
                MeshUtility.Optimize(mesh);
                if (far) MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
                AssetDatabase.CreateAsset(mesh, $"{GenEnv}/{name}.asset");
                meshCount++;
                subCount += mesh.subMeshCount;
                for (int i = 0; i < mesh.subMeshCount; i++) triCount += (int)mesh.GetIndexCount(i) / 3;

                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = order.ToArray();
                r.shadowCastingMode = shadows;
                r.receiveShadows = receiveShadows;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                return go;
            }
        }

        /// <summary>Flat quads on the ground (markings, decals) with UVs and vertex alpha.</summary>
        class Quads
        {
            public readonly List<Vector3> v = new();
            readonly List<Vector2> uv = new();
            readonly List<Color> c = new();
            readonly List<int> t = new();

            /// <param name="center">world centre (y = height of the quad)</param>
            /// <param name="size">x = length along the yawed X axis, y = width along yawed Z</param>
            public void Ground(Vector3 center, Vector2 size, float yaw, Rect uvr, float alpha = 1f, Color? tint = null)
            {
                var rot = Quaternion.Euler(0, yaw, 0);
                Vector3 ax = rot * Vector3.right * (size.x * 0.5f), az = rot * Vector3.forward * (size.y * 0.5f);
                int i = v.Count;
                v.Add(center - ax - az); v.Add(center + ax - az); v.Add(center + ax + az); v.Add(center - ax + az);
                uv.Add(new Vector2(uvr.xMin, uvr.yMin)); uv.Add(new Vector2(uvr.xMax, uvr.yMin));
                uv.Add(new Vector2(uvr.xMax, uvr.yMax)); uv.Add(new Vector2(uvr.xMin, uvr.yMax));
                var col = tint ?? Color.white; col.a = alpha;
                for (int k = 0; k < 4; k++) c.Add(col);
                // clockwise seen from above -> faces up
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
            }

            public void Strip(float x0, float x1, float z, float width, float y, float alpha = 1f)
                => Ground(new Vector3((x0 + x1) * 0.5f, y, z), new Vector2(Mathf.Abs(x1 - x0), width), 0f, new Rect(0, 0, 1, 1), alpha);

            public Mesh ToMesh()
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
                m.SetNormals(Enumerable.Repeat(Vector3.up, v.Count).ToList());
                m.RecalculateBounds();
                return m;
            }
        }

        static GameObject Slab(Transform parent, string name, Vector3 min, Vector3 max, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = (min + max) * 0.5f;
            go.transform.localScale = max - min;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static Material LitMat(string name, Color srgb, float smooth, Texture2D tex = null, Vector2? tiling = null)
        {
            string path = $"{EnvMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = mat == null;
            if (isNew) mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", srgb);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.SetFloat("_SpecularHighlights", 0.5f);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            mat.enableInstancing = true;
            if (isNew) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material DecalMat(string name, Texture2D tex, Color c, float fadeStart, float fadeEnd)
        {
            string path = $"{EnvMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = mat == null;
            if (isNew) mat = new Material(Shader.Find("BBB/EnvDecal"));
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_Color", c);
            mat.SetVector("_Fade", new Vector4(fadeStart, fadeEnd, 0, 0));
            mat.enableInstancing = false;
            if (isNew) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        // ================================================================ ground
        static Material grass, gravel, runoff, road, concrete;

        static void Ground()
        {
            var noise = Tex("T_Env_GroundNoise", 256, true, GroundNoise);
            grass = LitMat("M_Env_Grass", new Color(0.45f, 0.51f, 0.37f), 0.04f, noise);
            gravel = LitMat("M_Env_Gravel", new Color(0.66f, 0.63f, 0.57f), 0.03f, noise);
            runoff = LitMat("M_Env_RunOff", new Color(0.47f, 0.47f, 0.48f), 0.12f, noise);
            road = LitMat("M_Env_ServiceRoad", new Color(0.40f, 0.40f, 0.41f), 0.1f, noise);
            concrete = PrefabBuilder.Mat("M_Pit_898e92") ?? runoff;

            // The boxes SceneBuilder.BuildSurroundings made stay as colliders; they are
            // resized so nothing overlaps and the grass ones are drawn by the quads below
            // (world-scaled UVs, one material for every grass area).
            void Fit(string n, Vector3 pos, Vector3 size, bool hide)
            {
                var go = GameObject.Find(n);
                if (!go) return;
                go.transform.position = pos; go.transform.localScale = size;
                if (hide) go.GetComponent<MeshRenderer>().enabled = false;
            }
            Fit("Verge", new Vector3(0, -0.13f, 33.6f + 150f), new Vector3(600f, 0.2f, 300f), true);
            Fit("Backlot", new Vector3(0, -0.13f, -150f), new Vector3(600f, 0.2f, 300f), true);
            Fit("Track", new Vector3(0, -0.11f, (TrackNear + TrackFar) * 0.5f), new Vector3(2 * WorldHalf, 0.2f, TrackFar - TrackNear), false);
            float laneLen = PitLaneHalfLength - 13f;
            Fit("PitLane_W", new Vector3(-(13f + laneLen * 0.5f), -0.106f, 5f), new Vector3(laneLen, 0.2f, 10f), false);
            Fit("PitLane_E", new Vector3(13f + laneLen * 0.5f, -0.106f, 5f), new Vector3(laneLen, 0.2f, 10f), false);
            var line = GameObject.Find("LaneLine");
            if (line) { var sc = line.transform.localScale; sc.x = 2 * PitLaneHalfLength; line.transform.localScale = sc; }

            void Area(Quads q, float x0, float x1, float z0, float z1, float y, float tile)
                => q.Ground(new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f), new Vector2(x1 - x0, z1 - z0), 0f,
                            new Rect(x0 / tile, z0 / tile, (x1 - x0) / tile, (z1 - z0) / tile));
            float W = WorldHalf, L = PitLaneHalfLength;
            var qGrass = new Quads();
            Area(qGrass, -W, W, 33.6f, W, -0.03f, 9f);            // beyond the service road
            Area(qGrass, -W, W, 29.2f, 31.8f, -0.03f, 9f);        // under the far barriers
            Area(qGrass, -W, W, -W, 0f, -0.03f, 9f);              // behind / under the pit buildings
            Area(qGrass, -W, -L, 0f, TrackNear, -0.03f, 9f);      // past the pit lane ends
            Area(qGrass, L, W, 0f, TrackNear, -0.03f, 9f);
            var qGravel = new Quads(); Area(qGravel, -W, W, 27.4f, 29.2f, -0.02f, 2.5f);
            var qRunoff = new Quads(); Area(qRunoff, -W, W, TrackFar, 27.4f, -0.012f, 6f);
            var qRoad = new Quads(); Area(qRoad, -W, W, 31.8f, 33.6f, -0.015f, 6f);
            var qFoot = new Quads(); Area(qFoot, -L, L, 9.95f, TrackNear, -0.004f, 4f); // pit wall footing
            // apron in front of / under the neighbouring pit buildings (their facades sit back from z=0)
            var qApron = new Quads();
            Area(qApron, -L, -13.2f, -6f, 0f, -0.008f, 6f);
            Area(qApron, 13.2f, L, -6f, 0f, -0.008f, 6f);
            var asphalt = PrefabBuilder.Mat("M_514f57") ?? road;
            var b = new Batch();
            b.Add(qGrass, grass); b.Add(qGravel, gravel); b.Add(qRunoff, runoff); b.Add(qRoad, road); b.Add(qFoot, concrete); b.Add(qApron, asphalt);
            b.Build("Ground", root, ShadowCastingMode.Off, true);
        }

        // ================================================================ pit wall
        static void PitWall()
        {
            var b = new Batch();
            var barrier = P("BetonBariyer");
            var rail = P("Korkuluk");
            float seg = 4f;
            // Concrete wall with a hand rail. (A full-height catch fence here was
            // tried: with the chunky stylised lattice it caged the whole view out
            // of the garage, so the catch fence lives on the far side only.)
            for (float x = -PitLaneHalfLength + seg * 0.5f; x < PitLaneHalfLength; x += seg)
            {
                b.Add(barrier, new Vector3(x, 0f, PitWallZ));
                b.Add(rail, new Vector3(x, 0.86f, PitWallZ), 0f, new Vector3(1.12f, 1f, 1f));
            }
            b.Build("PitWall", root);
        }

        // ================================================================ far side of the track
        static void FarSide()
        {
            var b = new Batch();
            var armco = P("MetalBariyer");
            var fence = P("TelOrgu");
            var tyres = P("LastikBariyeri");
            var kerb = P("Kerb");
            float L = 124f; // past this the fog has them anyway
            for (float x = -L + 2f; x < L; x += 4f)
            {
                b.Add(armco, new Vector3(x, 0f, 30.05f), 180f);
                b.Add(fence, new Vector3(x, 0f, 30.55f), 0f, new Vector3(1f, 2.2f, 1f));
            }
            // tyre wall in front of the armco along the stands
            float tw = tyres != null ? tyres.bounds.size.x - 0.06f : 4.3f;
            for (float x = -34f; x < 34f; x += tw)
                b.Add(tyres, new Vector3(x + tw * 0.5f, 0f, 29.35f), 180f);
            // kerbs where the straight bends away at both ends
            for (float x = 38f; x < 70f; x += 4f)
            {
                b.Add(kerb, new Vector3(x, -0.12f, TrackFar - 0.3f), 0f);
                b.Add(kerb, new Vector3(-x, -0.12f, TrackFar - 0.3f), 0f);
            }
            // 30 m+ from the garage, i.e. outside the sun's shadow distance seen from the
            // playable area: casting would only push the whole row into the shadow map.
            b.Build("FarSide_Barriers", root, ShadowCastingMode.Off, true, true);
        }

        // ================================================================ grandstands etc.
        static void Stands()
        {
            var b = new Batch();
            var stand = P("Tribun");
            float sw = stand != null ? stand.bounds.size.x : 13.4f;
            float sd = stand != null ? stand.bounds.size.z : 7f;
            float sz = 33.9f + sd * 0.5f;
            foreach (float x in new[] { -(sw * 0.5f + 0.4f), sw * 0.5f + 0.4f })
            {
                b.Add(stand, new Vector3(x, 0f, sz), 180f);
            }
            var board = P("ReklamPanosu");
            b.Add(board, new Vector3(-25.5f, 0f, 34.6f), 180f);
            b.Add(board, new Vector3(25.5f, 0f, 34.6f), 180f);
            b.Add(board, new Vector3(-62f, 0f, 34.6f), 180f);
            var flags = P("Bayraklar");
            b.Add(flags, new Vector3(-17.2f, 0f, 34.4f), 180f);
            b.Add(flags, new Vector3(17.2f, 0f, 34.4f), 180f);
            var flood = P("Projektor");
            foreach (float x in new[] { -86f, -44f, 44f, 86f })
                b.Add(flood, new Vector3(x, 0f, 31.2f), 180f);
            var tower = P("KontrolKulesi");
            if (tower != null) b.Add(tower, new Vector3(-44f, 0f, 34.2f + tower.bounds.size.z * 0.5f), 180f);
            var crane = P("Vinc");
            b.Add(crane, new Vector3(37f, 0f, 37.5f), 200f);
            b.Build("Stands", root, ShadowCastingMode.Off, true, true);

            // concrete pads under the grandstands (their source base plate was dropped)
            if (stand != null)
            {
                var pads = new GameObject("StandPads").transform;
                pads.SetParent(root, false);
                foreach (float x in new[] { -(sw * 0.5f + 0.4f), sw * 0.5f + 0.4f })
                {
                    const float y = 0.22f; // height of the dropped source base plate
                    Slab(pads, "Pad", new Vector3(x - sw * 0.5f, -0.05f, sz - sd * 0.5f), new Vector3(x + sw * 0.5f, y, sz + sd * 0.5f), concrete);
                }
            }
        }

        // ================================================================ neighbouring pit buildings
        static readonly List<Bounds> buildingBounds = new();

        static void PitBuildings()
        {
            buildingBounds.Clear();
            var gb = P("GarajBinasi");
            if (gb == null) return;
            var b = new Batch();
            float w = gb.bounds.size.x;
            float front = 0.25f; // flush with our garage block front (columns at z≈0.3)
            float zc = front - gb.bounds.max.z;
            for (float x = 13.25f + w * 0.5f; x - w * 0.5f < PitLaneHalfLength - 0.5f; x += w)
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pos = new Vector3(sx * x - gb.bounds.center.x, 0f, zc);
                    b.Add(gb, pos);
                    var bb = gb.bounds; bb.center += pos;
                    buildingBounds.Add(bb);
                }
            b.Build("PitBuildings", root, ShadowCastingMode.On, true, true);
        }

        // ================================================================ trees
        static void Trees()
        {
            var tree = P("Agaclar");
            if (tree == null) return;
            var rnd = new System.Random(7);
            var b = new Batch();
            var placed = new List<Vector2>();
            int tries = 0;
            while (placed.Count < 42 && tries++ < 2000)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * 170f;
                float z = 46f + (float)rnd.NextDouble() * 70f;
                if (Mathf.Abs(x) < 16f && z < 52f) continue;          // right behind the stands
                if (x > -58f && x < -30f && z < 62f) continue;         // race control
                var p2 = new Vector2(x, z);
                if (placed.Any(q => (q - p2).sqrMagnitude < 13f * 13f)) continue;
                placed.Add(p2);
                float s = 0.8f + (float)rnd.NextDouble() * 0.55f;
                b.Add(tree, new Vector3(x, 0f, z), (float)rnd.NextDouble() * 360f, Vector3.one * s);
            }
            // a few behind the pit building, seen from the pit lane ends
            for (int i = 0; i < 10; i++)
            {
                float x = -120f + i * 26f + (float)rnd.NextDouble() * 8f;
                b.Add(tree, new Vector3(x, 0f, -24f - (float)rnd.NextDouble() * 20f), (float)rnd.NextDouble() * 360f, Vector3.one * (0.9f + (float)rnd.NextDouble() * 0.4f));
            }
            // close the vista at both ends of the pit lane (between building line and track)
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < 7; i++)
                {
                    float x = sx * (PitLaneHalfLength + 10f + i * 11f + (float)rnd.NextDouble() * 5f);
                    float z = -16f + (float)rnd.NextDouble() * 22f;
                    b.Add(tree, new Vector3(x, 0f, z), (float)rnd.NextDouble() * 360f, Vector3.one * (0.9f + (float)rnd.NextDouble() * 0.5f));
                }
            b.Build("Trees", root, ShadowCastingMode.Off, true, true);
        }

        // ================================================================ paint
        static void Markings()
        {
            var white = PrefabBuilder.Mat("M_f2f3f1") ?? PrefabBuilder.Mat("M_Pit_e5ebf0");
            var q = new Quads();
            float y = 0.0015f;
            // working-lane line in front of the pit-lane barriers, continued past the garage model
            q.Strip(-PitLaneHalfLength, -11.97f, 4.94f, 0.08f, y);
            q.Strip(11.97f, PitLaneHalfLength, 4.94f, 0.08f, y);
            // fast-lane centre dashes (same 1.6 m rhythm as the model's)
            for (int k = 8; k * 1.6f + 0.45f < PitLaneHalfLength; k++)
                foreach (float s in new[] { -1f, 1f })
                    q.Strip(s * k * 1.6f - 0.455f, s * k * 1.6f + 0.455f, 7.905f, 0.13f, y);
            // pit lane edge along the pit wall
            q.Strip(-PitLaneHalfLength, PitLaneHalfLength, 9.78f, 0.12f, y);
            // pit boxes in front of the neighbouring buildings' doors
            foreach (var bb in buildingBounds)
                PitBoxFrame(q, bb.center.x, y);
            // track limits
            q.Strip(-WorldHalf, WorldHalf, TrackNear + 0.3f, 0.2f, 0.0f);
            q.Strip(-WorldHalf, WorldHalf, TrackFar - 0.3f, 0.2f, 0.0f);
            var b = new Batch();
            b.Add(q, white);
            b.Build("Markings", root, ShadowCastingMode.Off);
        }

        static void PitBoxFrame(Quads q, float cx, float y)
        {
            // open rectangle like the model's own box: 7 m long, 3.6 m deep, corner brackets
            float hx = 3.5f, z0 = 0.6f, z1 = 4.2f, w = 0.08f, arm = 1.1f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = cx + s * hx;
                q.Ground(new Vector3(x, y, (z0 + z1) * 0.5f), new Vector2(w, z1 - z0), 0, new Rect(0, 0, 1, 1));
                q.Strip(x - s * arm, x, z0, w, y);
                q.Strip(x - s * arm, x, z1, w, y);
            }
        }

        // ================================================================ ground decals
        static void Decals(Dictionary<string, Transform> markers)
        {
            var atlas = Tex("T_Env_DecalAtlas", 1024, false, DecalAtlas);
            var stains = Tex("T_Env_Stains", 512, true, Stains);
            var mAtlas = DecalMat("M_Env_DecalAtlas", atlas, new Color(0.03f, 0.03f, 0.035f, 1f), 70f, 150f);
            var mStains = DecalMat("M_Env_Stains", stains, new Color(0.04f, 0.04f, 0.045f, 1f), 60f, 130f);

            // atlas regions (see DecalAtlas)
            var rSkid = new Rect(0.01f, 0.01f, 0.98f, 0.23f);
            var rRubber = new Rect(0f, 0.26f, 1f, 0.23f);
            var rBlot = new Rect(0.01f, 0.51f, 0.48f, 0.48f);
            var rGrime = new Rect(0.51f, 0.51f, 0.48f, 0.48f);

            var rnd = new System.Random(11);
            float R() => (float)rnd.NextDouble();

            // ---- broad asphalt variation (tiled stains, one quad per surface)
            var st = new Quads();
            float yLane = 0.004f;
            st.Ground(new Vector3(0, yLane, 5f), new Vector2(2 * PitLaneHalfLength, 9.9f), 0, new Rect(0, 0, 2 * PitLaneHalfLength / 11f, 9.9f / 11f), 0.55f);
            st.Ground(new Vector3(0, -0.006f, 18f), new Vector2(480f, 13.8f), 0, new Rect(0, 0.3f, 480f / 15f, 13.8f / 15f), 0.4f);
            // garage floor: very light, larger scale
            st.Ground(new Vector3(0, 0.003f, -3f), new Vector2(9.9f, 5.9f), 0, new Rect(0.37f, 0.11f, 9.9f / 16f, 5.9f / 16f), 0.3f);

            // ---- rubber, tyre marks, oil, grime
            var d = new Quads();
            // racing line: two worn wheel tracks along the straight
            float seg = 16f;
            for (float x = -240f; x < 240f; x += seg)
            {
                d.Ground(new Vector3(x + seg * 0.5f, -0.005f, 19.2f), new Vector2(seg, 2.6f), 0, rRubber, 0.55f);
                d.Ground(new Vector3(x + seg * 0.5f, -0.005f, 15.0f), new Vector2(seg, 2.4f), 0, rRubber, 0.22f);
            }

            // pit box: wheel positions of the car at its stop marker
            if (markers.TryGetValue("Marker_Car", out var carMarker))
                PitBoxMarks(d, carMarker, rSkid, rBlot, R);

            // faint old marks along the working lane from other cars
            for (int i = 0; i < 26; i++)
            {
                float x = -PitLaneHalfLength + 6f + R() * (2 * PitLaneHalfLength - 12f);
                if (Mathf.Abs(x) < 6.5f) continue;
                float len = 5f + R() * 9f;
                float z = 2.2f + (R() - 0.5f) * 0.6f;
                float a = 0.12f + R() * 0.14f;
                foreach (float off in new[] { -0.78f, 0.78f })
                    d.Ground(new Vector3(x, yLane + 0.001f, z + off), new Vector2(len, 0.3f), 0, rSkid, a);
                if (R() < 0.5f)
                    d.Ground(new Vector3(x + (R() - 0.5f) * 4f, yLane + 0.001f, 2.2f + (R() - 0.5f) * 1.5f), Vector2.one * (0.6f + R() * 0.8f), R() * 360f, rBlot, 0.25f + R() * 0.2f);
            }

            // garage floor: dirt collecting along walls/benches, scuffs, a trolley track
            float yFloor = 0.002f;
            var grime = new (Vector3 c, Vector2 s, float yaw, float a)[]
            {
                (new Vector3(0f, yFloor, -5.65f), new Vector2(9.6f, 1.0f), 0f, 0.45f),    // back wall
                (new Vector3(-4.6f, yFloor, -3f), new Vector2(5.8f, 0.9f), 90f, 0.4f),    // left wall
                (new Vector3(4.6f, yFloor, -3f), new Vector2(5.8f, 0.9f), 90f, 0.4f),     // right wall
                (new Vector3(3.9f, yFloor, -3.6f), new Vector2(1.6f, 1.6f), 20f, 0.3f),   // compressor corner
                (new Vector3(-3.8f, yFloor, -3.0f), new Vector2(2.2f, 1.6f), 0f, 0.22f),  // engineer desk
                (new Vector3(0.4f, yFloor, -0.6f), new Vector2(7.5f, 1.1f), 0f, 0.18f),   // threshold traffic
            };
            foreach (var gr in grime) d.Ground(gr.c, gr.s, gr.yaw, rGrime, gr.a);
            // wheel-cart and jack tracks running in and out of the garage
            foreach (float x in new[] { -2.05f, -1.45f, 1.5f, 2.1f })
                d.Ground(new Vector3(x, yFloor, -2.2f), new Vector2(4.6f, 0.12f), 90f, rSkid, 0.16f);
            // small oil drips
            for (int i = 0; i < 6; i++)
                d.Ground(new Vector3(-4f + R() * 8f, yFloor, -5f + R() * 4.6f), Vector2.one * (0.25f + R() * 0.35f), R() * 360f, rBlot, 0.2f + R() * 0.15f);

            var b = new Batch();
            b.Add(st, mStains);
            b.Add(d, mAtlas);
            b.Build("GroundMarks", root, ShadowCastingMode.Off, false);
        }

        static void PitBoxMarks(Quads d, Transform marker, Rect rSkid, Rect rBlot, System.Func<float> R)
        {
            var carModel = PrefabBuilder.Model("Car");
            if (carModel == null) return;
            Vector3 W(string n)
            {
                var t = carModel.transform.Find(n);
                var p = t ? marker.position + marker.rotation * t.localPosition : marker.position;
                p.y = 0.006f;
                return p;
            }
            Vector3 lf = W("Wheel_LF"), rf = W("Wheel_RF"), lr = W("Wheel_LR"), rr = W("Wheel_RR");
            var fwd = ((lf + rf) - (lr + rr)); fwd.y = 0; fwd.Normalize();
            float yaw = Mathf.Atan2(-fwd.z, fwd.x) * Mathf.Rad2Deg; // quad X axis along fwd

            // launch marks from the rear wheels: strong at the start, fading forward
            foreach (var w in new[] { lr, rr })
            {
                for (int k = 0; k < 3; k++)
                {
                    float len = 6f + R() * 5f;
                    var side = Vector3.Cross(Vector3.up, fwd) * ((R() - 0.5f) * 0.22f);
                    var start = w + side + fwd * (0.1f + R() * 0.3f);
                    d.Ground(start + fwd * len * 0.5f, new Vector2(len, 0.34f), yaw, rSkid, k == 0 ? 0.55f : 0.25f);
                }
            }
            // braking into the box: front wheels, darkest where the car stops
            foreach (var w in new[] { lf, rf })
            {
                float len = 4f + R() * 2f;
                var flip = new Rect(rSkid.xMax, rSkid.yMin, -rSkid.width, rSkid.height);
                d.Ground(w - fwd * (len * 0.5f + 0.15f), new Vector2(len, 0.32f), yaw, flip, 0.22f);
            }
            // oil / coolant drops under the gearbox and engine
            var rearMid = (lr + rr) * 0.5f;
            d.Ground(rearMid + fwd * 0.9f, new Vector2(1.1f, 0.8f), R() * 360f, rBlot, 0.35f);
            d.Ground(rearMid + fwd * 1.8f + Vector3.Cross(Vector3.up, fwd) * 0.3f, new Vector2(0.5f, 0.45f), R() * 360f, rBlot, 0.25f);
        }

        // ================================================================ colliders (reachable areas only)
        static void Colliders()
        {
            var c = new GameObject("EnvColliders");
            c.transform.SetParent(root, false);
            GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.BatchingStatic);
            void Box(Vector3 center, Vector3 size)
            {
                var bc = c.AddComponent<BoxCollider>();
                bc.center = center; bc.size = size;
            }
            // pit wall incl. its fence: the player cannot climb onto the track
            Box(new Vector3(0, 2f, PitWallZ + 0.05f), new Vector3(2 * PitLaneHalfLength, 4f, 0.75f));
            // ends of the pit lane
            Box(new Vector3(-PitLaneHalfLength - 0.3f, 2f, 3f), new Vector3(0.6f, 4f, 16f));
            Box(new Vector3(PitLaneHalfLength + 0.3f, 2f, 3f), new Vector3(0.6f, 4f, 16f));
            // closed neighbouring pit buildings
            foreach (var bb in buildingBounds)
                Box(bb.center, bb.size);
        }

        // ================================================================ procedural textures
        static Texture2D Tex(string name, int size, bool repeat, System.Func<float, float, Color> f)
        {
            string path = $"{GenEnv}/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // tileable value noise on the unit square
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 362437);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }

        static float VNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period;
            int x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            float a = Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx);
            float b = Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * VNoise(u, v, period, seed + o * 17);
                norm += amp; amp *= 0.5f; period *= 2;
            }
            return sum / norm;
        }

        static Color GroundNoise(float u, float v)
        {
            float n = Fbm(u, v, 4, 5, 3);
            float g = Fbm(u, v, 32, 2, 9);
            float l = 0.8f + 0.16f * n + 0.06f * (g - 0.5f);
            return new Color(l, l * (0.99f + 0.02f * n), l * 0.98f, 1f);
        }

        static Color Stains(float u, float v)
        {
            float n = Fbm(u, v, 3, 5, 21);
            float blot = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.78f, n));
            float grain = Fbm(u, v, 48, 2, 5);
            float a = blot * 0.75f + Mathf.Max(0f, grain - 0.55f) * 0.5f;
            return new Color(1, 1, 1, Mathf.Clamp01(a));
        }

        /// <summary>
        /// 1024² atlas, alpha = mask:
        ///  v 0.00-0.25  skid streak (strong at u=0, fading towards u=1)
        ///  v 0.25-0.50  rubbered racing line, tileable along u (two wheel tracks)
        ///  u 0-0.5, v 0.5-1  oil blot;  u 0.5-1, v 0.5-1  grime patch
        /// </summary>
        static Color DecalAtlas(float u, float v)
        {
            float a = 0f;
            if (v < 0.25f)
            {
                float lv = Mathf.InverseLerp(0.01f, 0.24f, v);
                float lu = Mathf.InverseLerp(0.01f, 0.99f, u);
                if (lv > 0 && lv < 1 && lu > 0 && lu < 1)
                {
                    float band = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0f, 0.3f, lv)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, 0.7f, lv));
                    float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0f, 0.06f, lu)) * Mathf.Pow(1f - lu, 0.9f);
                    float tread = 0.82f + 0.18f * Mathf.Sin(lv * Mathf.PI * 10f);
                    float br = 0.55f + 0.45f * Mathf.PerlinNoise(lu * 14f, lv * 3f + 5f);
                    a = band * fade * tread * br;
                }
            }
            else if (v < 0.5f)
            {
                float lv = Mathf.InverseLerp(0.26f, 0.49f, v);
                if (lv > 0 && lv < 1)
                {
                    float edge = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0f, 0.2f, lv)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, 0.8f, lv));
                    float t1 = Mathf.Exp(-Mathf.Pow((lv - 0.27f) / 0.09f, 2f));
                    float t2 = Mathf.Exp(-Mathf.Pow((lv - 0.73f) / 0.09f, 2f));
                    float n = Fbm(u, lv * 0.25f, 8, 4, 31); // periodic in u
                    a = edge * (0.3f + 0.7f * Mathf.Max(t1, t2)) * (0.55f + 0.45f * n);
                }
            }
            else
            {
                bool blot = u < 0.5f;
                float lu = blot ? Mathf.InverseLerp(0.01f, 0.49f, u) : Mathf.InverseLerp(0.51f, 0.99f, u);
                float lv = Mathf.InverseLerp(0.51f, 0.99f, v);
                if (lu > 0 && lu < 1 && lv > 0 && lv < 1)
                {
                    float n = Fbm(lu, lv, 4, 4, blot ? 41 : 43);
                    if (blot)
                    {
                        float r = new Vector2(lu - 0.5f, lv - 0.5f).magnitude * 2f + (n - 0.5f) * 0.55f;
                        a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.95f, 0.45f, r)) * (0.6f + 0.4f * Fbm(lu, lv, 16, 2, 47));
                    }
                    else
                    {
                        float ex = Mathf.Min(lu, 1 - lu), ey = Mathf.Min(lv, 1 - lv);
                        float edge = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(ex, ey) / 0.3f));
                        a = edge * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.3f, 0.75f, n)) * (0.7f + 0.3f * Fbm(lu, lv, 32, 2, 49));
                    }
                }
            }
            return new Color(1, 1, 1, Mathf.Clamp01(a));
        }
    }
}
