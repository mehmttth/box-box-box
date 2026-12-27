using System.IO;
using UnityEditor;
using UnityEngine;

namespace BoxBoxBox.EditorTools
{
    /// <summary>Builds the gameplay prefabs (Tire, WheelGun, Jack) from the imported models.</summary>
    public static class PrefabBuilder
    {
        public const string PrefabDir = "Assets/_Project/Prefabs";
        public const string GenDir = "Assets/_Project/Art/Generated";
        const string Models = "Assets/_Project/Art/Models/";

        public static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx");

        public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialBuilder.MatFolder}/{name}.mat");

        public static void EnsureDirs()
        {
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(GenDir);
            Directory.CreateDirectory("Assets/_Project/Resources");
        }

        // ------------------------------------------------------------ shared assets
        public static Material OutlineMaterial()
        {
            const string p = "Assets/_Project/Resources/BBB_Outline.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("BBB/Outline")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_Color", new Color(1f, 0.6f, 0.2f, 1f));
            m.SetFloat("_Width", 0.0032f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Texture2D RadialTexture(string name, System.Func<float, float> alpha)
        {
            string p = $"{GenDir}/{name}.png";
            if (!File.Exists(p))
            {
                const int s = 128;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                        tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(alpha(d))));
                    }
                File.WriteAllBytes(p, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(p);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        public static Material FadeMaterial(string name, Texture2D tex, Color c)
        {
            string p = $"{GenDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("BBB/UnlitFade")); AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_Color", c);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material ShadowMaterial() =>
            FadeMaterial("M_ContactShadow", RadialTexture("T_Blob", d => Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f)), new Color(0, 0, 0, 0.55f));

        public static Material RingMaterial() =>
            FadeMaterial("M_MarkerRing", RadialTexture("T_Ring", d => Mathf.Clamp01((d - 0.72f) * 20f) * Mathf.Clamp01((0.95f - d) * 20f) + Mathf.Clamp01((0.25f - d) * 8f) * 0.6f), Color.white);

        public static PhysicsMaterial Rubber()
        {
            string p = $"{GenDir}/PM_Rubber.asset";
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(p);
            if (m == null)
            {
                m = new PhysicsMaterial("Rubber") { bounciness = 0.38f, dynamicFriction = 0.75f, staticFriction = 0.9f, bounceCombine = PhysicsMaterialCombine.Maximum };
                AssetDatabase.CreateAsset(m, p);
            }
            return m;
        }

        public static PhysicsMaterial Steel()
        {
            string p = $"{GenDir}/PM_Steel.asset";
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(p);
            if (m == null)
            {
                m = new PhysicsMaterial("Steel") { bounciness = 0.12f, dynamicFriction = 0.45f, staticFriction = 0.6f };
                AssetDatabase.CreateAsset(m, p);
            }
            return m;
        }

        public static Material WornTireMaterial(Material fresh)
        {
            string p = $"{MaterialBuilder.MatFolder}/M_WH_Slick_Worn.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(fresh); AssetDatabase.CreateAsset(m, p); }
            m.CopyPropertiesFromMaterial(fresh);
            var c = fresh.GetColor("_BaseColor");
            // dusty, rubber-marbled grey-brown, no sheen
            m.SetColor("_BaseColor", Color.Lerp(c, new Color(0.30f, 0.27f, 0.24f), 0.55f));
            m.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Derived tire material (e.g. M_WH_Slick -> M_WH_Slick_New / _Worn) with its own colour and sheen.</summary>
        static Material TireVariant(Material src, string suffix, Color color, float smooth)
        {
            string p = $"{MaterialBuilder.MatFolder}/{src.name}_{suffix}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, p); }
            m.CopyPropertiesFromMaterial(src);
            m.name = $"{src.name}_{suffix}";
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// New tires use the imported palette, including the sidewall stripe. Worn tires: matte,
        /// dusty grey-brown rubber with marbles, faded stripe. Readable from across
        /// the garage without any text.
        /// </summary>
        internal static void TireMaterialSets(Tire tire, MeshRenderer r)
        {
            var fresh = new System.Collections.Generic.List<Material>();
            var worn = new System.Collections.Generic.List<Material>();
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                string n = m.name.Replace("_New", "").Replace("_Worn", "");
                var src = Mat(n) ?? m;
                Material f, w;
                if (n.Contains("Slick"))
                {
                    f = TireVariant(src, "New", src.GetColor("_BaseColor"), src.GetFloat("_Smoothness"));
                    w = TireVariant(src, "Worn", new Color(0.45f, 0.395f, 0.396f), 0.04f);
                }
                else if (n.Contains("Orange"))
                {
                    f = TireVariant(src, "New", src.GetColor("_BaseColor"), src.GetFloat("_Smoothness"));
                    w = TireVariant(src, "Worn", new Color(0.71f, 0.57f, 0.45f), 0.05f);
                }
                else if (n.Contains("Sidewall"))
                {
                    f = TireVariant(src, "New", src.GetColor("_BaseColor"), src.GetFloat("_Smoothness"));
                    w = TireVariant(src, "Worn", new Color(0.367f, 0.329f, 0.35f), 0.06f);
                }
                else continue;
                mats[i] = f;
                fresh.Add(f); worn.Add(w);
            }
            r.sharedMaterials = mats;
            tire.freshMaterials = fresh.ToArray();
            tire.wornMaterials = worn.ToArray();
        }

        static GameObject ContactShadow(Transform parent, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "ContactShadow";
            q.transform.SetParent(parent, false);
            q.transform.localScale = Vector3.one * size;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = ShadowMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q;
        }

        // ------------------------------------------------------------ tire
        // Four shoulder rings around local X keep the convex collision surface
        // below PhysX's face limit without treating painted markings as tread.
        internal static Mesh TireHull()
        {
            const string path = GenDir + "/TireHull.asset";
            var hull = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (hull) return hull;
            const int sides = 28;
            var vertices = new Vector3[4 * sides];
            var indices = new System.Collections.Generic.List<int>();
            float[] axles = { -.168f, -.111f, .111f, .168f };
            for (int ring = 0; ring < 4; ++ring)
            {
                float radius = ring == 0 || ring == 3 ? .308f : .36f;
                for (int j = 0; j < sides; ++j)
                {
                    float angle = j * (2f * Mathf.PI / sides);
                    int a = ring * sides + j, b = ring * sides + (j + 1) % sides;
                    vertices[a] = new Vector3(axles[ring], radius * Mathf.Cos(angle), radius * Mathf.Sin(angle));
                    if (ring < 3)
                        indices.AddRange(new[] { a, b, b+sides, a, b+sides, a+sides });
                    if (j > 0 && j < sides - 1)
                    {
                        if (ring == 0) indices.AddRange(new[] { 0, b, a });
                        if (ring == 3) indices.AddRange(new[] { 3*sides, a, b });
                    }
                }
            }
            hull = new Mesh { name = "TireHull", vertices = vertices, triangles = indices.ToArray() };
            hull.RecalculateBounds();
            AssetDatabase.CreateAsset(hull, path);
            return hull;
        }

        public static Tire BuildTire()
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(Model("Wheel"));
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "Tire";
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 11f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.12f;
            var tire = root.AddComponent<Tire>();
            tire.body = rb;

            var tireMesh = root.transform.Find("Tire");
            var mc = tireMesh.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = TireHull();
            mc.convex = true;
            mc.sharedMaterial = Rubber();
            tire.colliders = new Collider[] { mc };
            tire.tireRenderer = tireMesh.GetComponent<MeshRenderer>();
            tire.centerLock = root.transform.Find("CenterLock");
            TireMaterialSets(tire, tire.tireRenderer);

            var hl = root.AddComponent<Highlight>();
            hl.renderers = root.GetComponentsInChildren<MeshRenderer>();
            tire.highlight = hl;

            var sh = ContactShadow(root.transform, 0.95f);
            tire.contactShadow = sh.transform;
            sh.SetActive(false);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Tire.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Tire>();
        }

        // ------------------------------------------------------------ wheel gun
        public static GameObject BuildWheelGun()
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(Model("WheelGun"));
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "WheelGun";
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 3.6f;
            rb.angularDamping = 0.4f;
            var gun = root.AddComponent<WheelGun>();
            gun.body = rb;
            var body = root.transform.Find("GunBody");
            var bounds = body.GetComponent<MeshRenderer>().bounds;
            var bc = root.AddComponent<BoxCollider>();
            bc.center = root.transform.InverseTransformPoint(bounds.center);
            bc.size = bounds.size;
            bc.sharedMaterial = Steel();
            var sock = root.transform.Find("Socket");
            var sb = sock.gameObject.AddComponent<BoxCollider>();
            gun.colliders = new Collider[] { bc, sb };
            gun.socket = sock;
            gun.trigger = root.transform.Find("Trigger");
            gun.socketTip = root.transform.Find("Socket_Tip");

            // grip points for the hands: right on the pistol grip under the
            // trigger, left on the front of the body
            var hr = new GameObject("Hand_R").transform;
            hr.SetParent(root.transform, false);
            hr.localPosition = gun.trigger.localPosition + new Vector3(0, -0.035f, 0.035f);
            hr.localRotation = Quaternion.identity;
            var hlft = new GameObject("Hand_L").transform;
            hlft.SetParent(root.transform, false);
            hlft.localPosition = new Vector3(-0.065f, 0.06f, -0.15f);
            hlft.localRotation = Quaternion.Euler(0, 0, 70f);

            gun.sparks = BuildSparks(gun.socketTip);
            var hl = root.AddComponent<Highlight>();
            hl.renderers = root.GetComponentsInChildren<MeshRenderer>();
            gun.highlight = hl;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/WheelGun.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static ParticleSystem BuildSparks(Transform parent)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1f; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f), new Color(1f, 0.45f, 0.1f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = 0.02f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.6f), 0), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1f;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetColor("_BaseColor", new Color(1f, 0.7f, 0.3f));
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 2); // additive
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0);
            mat.renderQueue = 3000;
            string p = $"{GenDir}/M_Sparks.mat";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(mat, p);
            r.sharedMaterial = mat;
            return ps;
        }

        // ------------------------------------------------------------ jack
        public static GameObject BuildJack()
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(Model("Jack"));
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "FloorJack";
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 28f;
            rb.linearDamping = 1.5f;
            rb.angularDamping = 4f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var jack = root.AddComponent<FloorJack>();
            jack.body = rb;
            jack.handle = root.transform.Find("Handle");
            jack.liftArm = root.transform.Find("LiftArm");
            jack.saddle = jack.liftArm.Find("Saddle");
            jack.rollerL = root.transform.Find("Roller_L");
            jack.rollerR = root.transform.Find("Roller_R");

            var frame = root.transform.Find("Frame").GetComponent<MeshRenderer>().bounds;
            var bc = root.AddComponent<BoxCollider>();
            bc.center = root.transform.InverseTransformPoint(frame.center) + new Vector3(0, 0.01f, 0);
            bc.size = new Vector3(frame.size.x, frame.size.y * 0.9f, frame.size.z);
            bc.sharedMaterial = Steel();
            // a slim box along the handle so it can be targeted easily
            var hbox = jack.handle.gameObject.AddComponent<BoxCollider>();
            hbox.isTrigger = true;
            hbox.sharedMaterial = Steel();
            jack.colliders = new Collider[] { bc, hbox };

            var hl = root.AddComponent<Highlight>();
            hl.renderers = root.GetComponentsInChildren<MeshRenderer>();
            jack.highlight = hl;
            var js = ContactShadow(root.transform, 0.75f).transform; js.localRotation = Quaternion.Euler(90, 0, 0); js.localPosition = new Vector3(0, 0.004f, 0); js.localScale = new Vector3(0.45f, 0.75f, 1f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/FloorJack.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
