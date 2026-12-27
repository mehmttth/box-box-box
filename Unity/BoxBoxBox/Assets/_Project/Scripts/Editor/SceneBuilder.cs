using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BoxBoxBox.EditorTools
{
    /// <summary>
    /// Builds Scenes/PitGarage.unity from the exported models: static garage
    /// with colliders, the car with hubs and lifting points, two jacks, the
    /// wheel gun, the tire rack, lighting, post-processing, player and HUD.
    /// Re-running it rebuilds the scene from scratch.
    /// </summary>
    public static class SceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/PitGarage.unity";

        [MenuItem("BBB/2 - Pit Sahnesini Kur")]
        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            PrefabBuilder.EnsureDirs();
            MaterialBuilder.Build();
            ConfigureProject();
            PrefabBuilder.OutlineMaterial();
            var poses = HandPoseBaker.Bake();
            var tirePrefab = PrefabBuilder.BuildTire();
            var gunPrefab = PrefabBuilder.BuildWheelGun();
            var jackPrefab = PrefabBuilder.BuildJack();
            var carTop = RenderCarTopView();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------------------------------------------- garage
            var garage = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Model("Garage"));
            garage.name = "Garage";
            var markers = new Dictionary<string, Transform>();
            foreach (Transform t in garage.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Marker_")) markers[t.name] = t;
            foreach (var mr in garage.GetComponentsInChildren<MeshRenderer>())
            {
                var mc = mr.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mr.GetComponent<MeshFilter>().sharedMesh;
                GameObjectUtility.SetStaticEditorFlags(mr.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            }
            BuildSurroundings();
            EnvironmentBuilder.Build(markers);

            // ---------------------------------------------------- car
            var car = BuildCar(markers["Marker_Car"]);

            // ---------------------------------------------------- tools
            var jacks = new List<FloorJack>();
            var jm = markers["Marker_Jack"];
            var jackA = (GameObject)PrefabUtility.InstantiatePrefab(jackPrefab);
            jackA.name = "FloorJack_A";
            jackA.transform.SetPositionAndRotation(jm.position + Vector3.up * 0.01f, jm.rotation);
            jacks.Add(jackA.GetComponent<FloorJack>());
            var jackB = (GameObject)PrefabUtility.InstantiatePrefab(jackPrefab);
            jackB.name = "FloorJack_B";
            jackB.transform.SetPositionAndRotation(new Vector3(-1.75f, 0.01f, -0.95f), jm.rotation);
            jacks.Add(jackB.GetComponent<FloorJack>());

            var gm = markers["Marker_WheelGun"];
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(gunPrefab);
            gun.transform.SetPositionAndRotation(gm.position + Vector3.up * 0.03f, gm.rotation);

            // rack slots
            var slots = new List<RackSlot>();
            foreach (var kv in markers.Where(k => k.Key.StartsWith("Marker_TyreSlot")).OrderBy(k => k.Key))
            {
                var s = new GameObject("RackSlot_" + kv.Key.Substring(kv.Key.Length - 2));
                s.transform.SetPositionAndRotation(kv.Value.position, kv.Value.rotation);
                s.AddComponent<BoxCollider>();
                slots.Add(s.AddComponent<RackSlot>());
            }

            // ---------------------------------------------------- lighting
            BuildLighting(markers);
            EnvironmentBuilder.AfterLighting(markers);
            PitArtImporter.ApplyDecor();

            // ---------------------------------------------------- player
            var player = BuildPlayer(poses, out var motor, out var pcam, out var hands, out var camera);

            // ---------------------------------------------------- game
            var game = new GameObject("Game");
            game.AddComponent<GameInput>();
            game.AddComponent<Sfx>();
            game.AddComponent<AmbientAudio>();
            var session = game.AddComponent<PitStopSession>();
            session.car = car;
            session.player = motor;
            session.playerCamera = pcam;
            session.hands = hands;
            session.jacks = jacks.ToArray();
            session.gun = gun.GetComponent<WheelGun>();
            session.tirePrefab = tirePrefab;
            session.rackSlots = slots.ToArray();
            var hud = game.AddComponent<PitHUD>();
            hud.hands = hands;
            hud.session = session;
            hud.cam = camera;
            hud.fontBlack = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/Fonts/Roboto-Black.ttf");
            hud.fontBold = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/Fonts/Roboto-Bold.ttf");
            hud.fontMedium = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/Fonts/Roboto-Medium.ttf");
            hud.carTopView = carTop;
            game.AddComponent<AutoPlayTest>();

            BakeReflections();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[BBB] Sahne kuruldu: " + ScenePath);
        }

        // ------------------------------------------------------------ car
        static PitCar BuildCar(Transform marker)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Model("Car"));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var root = new GameObject("RaceCar");
            root.transform.SetPositionAndRotation(marker.position, marker.rotation);
            var chassis = new GameObject("Chassis").transform;
            chassis.SetParent(root.transform, false);
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var car = root.AddComponent<PitCar>();
            car.chassis = chassis;
            car.boxPosition = marker.position;

            var body = model.transform.Find("Body");
            body.SetParent(chassis, false);
            var mc = body.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;
            car.bodyColliders = new Collider[] { mc };

            string[] corners = { "LF", "RF", "LR", "RR" };
            for (int i = 0; i < 4; i++)
            {
                var w = model.transform.Find("Wheel_" + corners[i]);
                var hub = new GameObject("Hub_" + corners[i]);
                hub.transform.SetParent(chassis, false);
                hub.transform.localPosition = w.localPosition;
                hub.transform.localRotation = w.localRotation;
                var h = hub.AddComponent<WheelHub>();
                h.cornerName = corners[i];
                h.axle = i < 2 ? Axle.Front : Axle.Rear;
                h.car = car;
                car.hubs[i] = h;
            }
            Object.DestroyImmediate(model);
            car.frontAxleZ = car.hubs[0].transform.localPosition.z;
            car.rearAxleZ = car.hubs[2].transform.localPosition.z;

            // lifting points: scan the underside of the body for the nose and the rear structure
            Physics.SyncTransforms();
            car.frontPoint = MakeJackPoint(car, Axle.Front, mc, root.transform);
            car.rearPoint = MakeJackPoint(car, Axle.Rear, mc, root.transform);
            return car;
        }

        static JackPoint MakeJackPoint(PitCar car, Axle axle, MeshCollider body, Transform root)
        {
            float best = axle == Axle.Front ? 1.6f : -1.7f, bestH = 0.15f;
            for (float z = 1.2f; z <= 2.1f; z += 0.02f)
            {
                float lz = axle == Axle.Front ? z : -z;
                Vector3 from = root.TransformPoint(new Vector3(0, -0.05f, lz));
                if (body.Raycast(new Ray(from, Vector3.up), out var hit, 1f))
                {
                    float h = hit.point.y - root.position.y;
                    if (h > 0.04f && h < 0.32f) { best = lz; bestH = h; }
                }
            }
            // keep the saddle comfortably under the outermost structure
            best -= Mathf.Sign(best) * 0.08f;
            var go = new GameObject(axle == Axle.Front ? "JackPoint_Front" : "JackPoint_Rear");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0, 0, best);
            var p = go.AddComponent<JackPoint>();
            p.axle = axle;
            p.car = car;
            p.contactHeight = Mathf.Max(bestH, 0.14f);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.name = "Marker";
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0, 0.012f, 0);
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            ring.transform.localScale = Vector3.one * 0.5f;
            var rr = ring.GetComponent<MeshRenderer>();
            rr.sharedMaterial = PrefabBuilder.RingMaterial();
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.enabled = false;
            p.marker = rr;
            Debug.Log($"[BBB] {go.name}: z={best:0.00} temas={p.contactHeight:0.000}");
            return p;
        }

        // ------------------------------------------------------------ player
        static GameObject BuildPlayer(HandPoseSet poses, out PlayerMotor motor, out PlayerCamera pcam, out PlayerHands hands, out Camera camera)
        {
            var player = new GameObject("Player");
            player.layer = 2; // Ignore Raycast
            player.transform.SetPositionAndRotation(new Vector3(0, 0.02f, -3.3f), Quaternion.identity);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.3f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;
            motor = player.AddComponent<PlayerMotor>();

            var head = new GameObject("Head").transform;
            head.SetParent(player.transform, false);
            head.localPosition = new Vector3(0, 1.62f, 0);
            motor.head = head;

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(head, false);
            camera = camGo.GetComponent<Camera>();
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 400f;
            camera.fieldOfView = 72f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = true;

            pcam = player.AddComponent<PlayerCamera>();
            pcam.motor = motor; pcam.head = head; pcam.cam = camera;

            var stack = player.AddComponent<TireStack>();
            stack.motor = motor; stack.playerCamera = pcam; stack.anchor = camGo.transform;

            var gunHold = new GameObject("GunHold").transform;
            gunHold.SetParent(camGo.transform, false);
            gunHold.localPosition = Vector3.zero;          // carry / aim pose is driven by PlayerHands
            gunHold.localRotation = Quaternion.identity;

            hands = player.AddComponent<PlayerHands>();
            hands.motor = motor; hands.cam = pcam; hands.stack = stack; hands.gunHold = gunHold;

            // FPS hands under the camera
            var handsRoot = new GameObject("HandsRig").transform;
            handsRoot.SetParent(camGo.transform, false);
            handsRoot.localPosition = new Vector3(0, -0.22f, 0.10f);
            var handsModel = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Model("Hands"));
            PrefabUtility.UnpackPrefabInstance(handsModel, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var a in handsModel.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
            handsModel.transform.SetParent(handsRoot, false);
            foreach (var r in handsModel.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            var fps = handsRoot.gameObject.AddComponent<FPSHands>();
            fps.hands = hands; fps.motor = motor; fps.cam = camGo.transform; fps.poseSet = poses;
            fps.forearmL = handsModel.transform.Find("Forearm_L");
            fps.forearmR = handsModel.transform.Find("Forearm_R");
            fps.gripL = FindDeep(handsModel.transform, "Grip_L");
            fps.gripR = FindDeep(handsModel.transform, "Grip_R");
            return player;
        }

        static Transform FindDeep(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>()) if (c.name == name) return c;
            return null;
        }

        // ------------------------------------------------------------ world
        static void BuildSurroundings()
        {
            var asphalt = PrefabBuilder.Mat("M_514f57");
            var root = new GameObject("Surroundings").transform;
            // pit lane continues both ways past the garage block
            Box(root, "PitLane_W", new Vector3(-46.5f, -0.106f, 5f), new Vector3(67f, 0.2f, 10f), asphalt);
            Box(root, "PitLane_E", new Vector3(46.5f, -0.106f, 5f), new Vector3(67f, 0.2f, 10f), asphalt);
            // track beyond the pit wall and a muted verge
            var track = new Material(asphalt) { name = "M_Track" };
            track.SetColor("_BaseColor", asphalt.GetColor("_BaseColor") * 0.82f);
            AssetDatabase.CreateAsset(track, $"{PrefabBuilder.GenDir}/M_Track.mat");
            Box(root, "Track", new Vector3(0, -0.11f, 18f), new Vector3(160f, 0.2f, 14f), track);
            var grass = new Material(asphalt) { name = "M_Verge" };
            grass.SetColor("_BaseColor", new Color(0.42f, 0.5f, 0.36f));
            grass.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(grass, $"{PrefabBuilder.GenDir}/M_Verge.mat");
            Box(root, "Verge", new Vector3(0, -0.13f, 60f), new Vector3(220f, 0.2f, 70f), grass);
            Box(root, "Backlot", new Vector3(0, -0.13f, -40f), new Vector3(220f, 0.2f, 66f), grass);
            // white pit lane edge line
            var white = PrefabBuilder.Mat("M_Pit_e5ebf0") ?? asphalt;
            Box(root, "LaneLine", new Vector3(0, -0.004f, 0.35f), new Vector3(160f, 0.004f, 0.1f), white, false);
            // invisible catch fence above the pit wall: thrown tires stay in the pit lane
            Box(root, "TireCatch", new Vector3(0, 1.7f, 5.45f), new Vector3(160f, 3.0f, 0.35f), white);
            var tc = root.Find("TireCatch");
            Object.DestroyImmediate(tc.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(tc.GetComponent<MeshFilter>());
        }

        static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        static void BuildLighting(Dictionary<string, Transform> markers)
        {
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.85f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.03f; sun.shadowNormalBias = 0.3f;
            sunGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.42f, -0.62f, -0.66f).normalized);
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.67f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.47f, 0.47f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.21f, 0.2f);
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.03f);
            sky.SetFloat("_AtmosphereThickness", 0.75f);
            sky.SetColor("_SkyTint", new Color(0.52f, 0.62f, 0.78f));
            sky.SetColor("_GroundColor", new Color(0.35f, 0.38f, 0.4f));
            sky.SetFloat("_Exposure", 1.15f);
            AssetDatabase.CreateAsset(sky, $"{PrefabBuilder.GenDir}/M_Sky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            // fluorescent ceiling: downward spots, two of them cast soft shadows
            int i = 0;
            foreach (var kv in markers.Where(k => k.Key.StartsWith("Marker_Light_Ceiling")).OrderBy(k => k.Key))
            {
                var go = new GameObject("CeilingLight_" + i);
                go.transform.position = kv.Value.position + Vector3.down * 0.08f;
                go.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 150f; l.innerSpotAngle = 60f;
                l.range = 7.5f;
                l.intensity = 3.2f;
                l.color = new Color(1f, 0.95f, 0.86f);
                l.shadows = (i == 1 || i == 4) ? LightShadows.Soft : LightShadows.None;
                l.shadowStrength = 0.6f;
                i++;
            }

            var probeGo = new GameObject("ReflectionProbe_Garage");
            probeGo.transform.position = new Vector3(0, 1.6f, -2.5f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.size = new Vector3(11f, 3.6f, 12f);
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.intensity = 0.9f;

            // post processing: neutral, a touch of contrast, soft bloom only on lamps, no motion blur
            var volGo = new GameObject("PostProcess");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            string pp = $"{PrefabBuilder.GenDir}/PitVolume.asset";
            AssetDatabase.DeleteAsset(pp);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, pp);
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(0.18f); bl.threshold.Override(1.15f); bl.scatter.Override(0.55f);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(0.25f); ca.contrast.Override(10f); ca.saturation.Override(6f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.17f); vg.smoothness.Override(0.45f);
            var mb = prof.Add<MotionBlur>(true); mb.intensity.Override(0f);
            var wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(4f);
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            EditorUtility.SetDirty(prof);
            vol.sharedProfile = prof;
        }

        static void BakeReflections()
        {
            foreach (var p in Object.FindObjectsByType<ReflectionProbe>())
            {
                string path = $"{PrefabBuilder.GenDir}/{p.name}.exr";
                Lightmapping.BakeReflectionProbe(p, path);
            }
        }

        // ------------------------------------------------------------ project
        static void ConfigureProject()
        {
            PlayerSettings.companyName = "BOX BOX BOX";
            PlayerSettings.productName = "BOX BOX BOX!";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;

            Time.fixedDeltaTime = 1f / 60f;

            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (rp)
            {
                var so = new SerializedObject(rp);
                void SetI(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
                void SetF(string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }
                SetI("m_MSAA", 4);
                SetF("m_ShadowDistance", 32f);
                SetI("m_ShadowCascadeCount", 2);
                SetI("m_MainLightShadowmapResolution", 2048);
                SetI("m_AdditionalLightsShadowmapResolution", 1024);
                SetI("m_SoftShadowQuality", 2);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            // PC quality level by default on desktop
            QualitySettings.SetQualityLevel(1, true);
        }

        // ------------------------------------------------------------ HUD car icon
        static Sprite RenderCarTopView()
        {
            string path = "Assets/_Project/Art/Generated/CarTop.png";
            var model = (GameObject)Object.Instantiate(PrefabBuilder.Model("Car"));
            model.transform.position = new Vector3(0, -500, 0);
            var camGo = new GameObject("TopCam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 2.15f;
            cam.transform.SetPositionAndRotation(new Vector3(0, -490, 0), Quaternion.LookRotation(Vector3.down, Vector3.forward));
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.nearClipPlane = 1f; cam.farClipPlane = 30f;
            var light = new GameObject("TopLight").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.4f;
            light.transform.rotation = Quaternion.LookRotation(Vector3.down + Vector3.forward * 0.3f);
            var rt = new RenderTexture(512, 1024, 24, RenderTextureFormat.ARGB32);
            cam.aspect = 0.5f;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(512, 1024, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 512, 1024), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            // white silhouette with a hint of the shading
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                float a = px[i].a > 0.02f || px[i].maxColorComponent > 0.01f ? 1f : 0f;
                float lum = Mathf.Clamp01(px[i].grayscale * 2.2f);
                px[i] = new Color(0.62f + lum * 0.38f, 0.66f + lum * 0.34f, 0.74f + lum * 0.26f, a);
            }
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(model); Object.DestroyImmediate(camGo); Object.DestroyImmediate(light.gameObject);
            rt.Release();
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
