using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BoxBoxBox.EditorTools
{
    // Rebind unpacked meshes without rebuilding the player's scene or baking
    // probes. Existing components, serialized links and pose transforms stay put.
    public static class PitArtImporter
    {
        static void Require(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("[Mandalina] " + what);
        }

        static void Bind(Transform source, Transform target)
        {
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(filter.transform, source);
                var dst = string.IsNullOrEmpty(path) ? target : target.Find(path);
                Require(dst && dst.GetComponent<MeshFilter>(), "Missing " + target.name + "/" + path);
                var mesh = filter.sharedMesh;
                var slots = filter.GetComponent<MeshRenderer>().sharedMaterials;
                Require(mesh && slots.Length == mesh.subMeshCount && slots.All(m => m), "Missing material on " + path);
                dst.GetComponent<MeshFilter>().sharedMesh = mesh;
                dst.GetComponent<MeshRenderer>().sharedMaterials = slots;
                foreach (var col in dst.GetComponents<MeshCollider>())
                    col.sharedMesh = col.convex && dst.name == "Tire" ? PrefabBuilder.TireHull() : mesh;
            }
        }

        static void RefreshPrefab(string model, string name)
        {
            string path = PrefabBuilder.PrefabDir + "/" + name + ".prefab";
            using var edit = new PrefabUtility.EditPrefabContentsScope(path);
            var go = edit.prefabContentsRoot;
            Bind(PrefabBuilder.Model(model).transform, go.transform);
            if (go.TryGetComponent<Tire>(out var tire))
            {
                PrefabBuilder.TireMaterialSets(tire, tire.tireRenderer);
                Require(tire.freshMaterials.Length == 3, "Tire material variants");
            }
        }

        public static void ApplyDecor()
        {
            var library = PrefabBuilder.Model("Resources/Stations").transform;
            var garage = GameObject.Find("Garage").transform;
            void Replace(string id, string model, float yaw, Vector3 size)
            {
                var original = garage.Find(id);
                var renderer = original.GetComponent<MeshRenderer>();
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                var visual = original.Find(model);
                if (!visual)
                {
                    visual = Object.Instantiate(library.Find(model), original, false);
                    visual.name = model;
                }
                visual.SetPositionAndRotation(original.position, Quaternion.Euler(0, yaw, 0));
                visual.localScale = size;
                // The authored station is one rigid unit. Preserve the old
                // gameplay collider until its replacement has a matching surface.
            }
            Replace("Warmer", "HeatNest", 0, new Vector3(.89f, 1, .89f));
            Replace("Warmer_001", "HeatNest", 0, new Vector3(.89f, 1, .89f));
            Replace("Takim-Dolabi", "ToolDock", 90, new Vector3(.94f, 1.02f, 1.12f));

            var sun = GameObject.Find("Sun").GetComponent<Light>();
            sun.color = new Color(1f, .916f, .798f);
            RenderSettings.ambientSkyColor = new Color(.57f, .65f, .765f);
            RenderSettings.ambientEquatorColor = new Color(.465f, .442f, .46f);
            RenderSettings.ambientGroundColor = new Color(.27f, .212f, .20f);
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.name.StartsWith("CeilingLight_")) l.color = new Color(1f, .944f, .84f);
            var volume = Object.FindFirstObjectByType<Volume>();
            if (volume && volume.sharedProfile)
            {
                if (volume.sharedProfile.TryGet<Bloom>(out var b)) { b.intensity.Override(.08f); EditorUtility.SetDirty(b); }
                if (volume.sharedProfile.TryGet<Vignette>(out var v)) { v.intensity.Override(.08f); EditorUtility.SetDirty(v); }
            }
        }

        public static void Refresh()
        {
            var scene = EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            RefreshPrefab("Wheel", "Tire");
            RefreshPrefab("Jack", "FloorJack");
            RefreshPrefab("WheelGun", "WheelGun");
            var car = Object.FindFirstObjectByType<PitCar>();
            Bind(PrefabBuilder.Model("Car").transform.Find("Body"), car.chassis.Find("Body"));
            Bind(PrefabBuilder.Model("Hands").transform, GameObject.Find("HandsRig/Hands").transform);
            var garage = GameObject.Find("Garage");
            foreach (var col in garage.GetComponentsInChildren<MeshCollider>(true))
            {
                var mesh = col.GetComponent<MeshFilter>().sharedMesh;
                Require(mesh, "Garage mesh " + col.name);
                if (col.sharedMesh == mesh) continue;
                col.sharedMesh = mesh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(col);
            }
            ApplyDecor();
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Could not save pit");
            AssetDatabase.SaveAssets();
            Verify();
        }

        public static void Verify()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            foreach (var n in new[] { "Car", "Garage", "Jack", "Wheel", "WheelGun", "Hands",
                                      "Resources/WingKit", "Resources/FuelKit", "Resources/Stations", "Resources/Pressure" })
            {
                var go = PrefabBuilder.Model(n);
                Require(go, n);
                var filters = go.GetComponentsInChildren<MeshFilter>(true);
                foreach (var f in filters)
                {
                    var mats = f.GetComponent<MeshRenderer>().sharedMaterials;
                    Require(f.sharedMesh && mats.Length == f.sharedMesh.subMeshCount &&
                        mats.All(m => m && m.shader && m.shader.name == "Universal Render Pipeline/Lit"),
                        "Material mapping " + n + "/" + f.name + " " + string.Join(",", mats.Select(m => m ? m.name : "null")));
                }
                Debug.Log($"[Mandalina] {n}: {filters.Length} meshes");
            }
            var stations = Resources.Load<GameObject>("Stations").transform;
            foreach (var key in new[] {"PitMonitor/PitMonitor_ScreenArt", "PitMonitor/Telemetry", "EntrySignal/EntrySignal_Stop",
                     "EntrySignal/EntrySignal_Caution", "EntrySignal/EntrySignal_Go", "UsedTyreBay/UsedSlot_A",
                     "UsedTyreBay/UsedSlot_B", "PressureStand/AirMount", "PressureStand/FoamMount"})
                Require(stations.Find(key), "Missing station anchor " + key);
            var pressure = Resources.Load<GameObject>("Pressure").transform;
            foreach (string name in new[]{"Foam","Air"})
            {
                var tool = pressure.Find(name);
                float sign = Mathf.Sign(tool.Find(name+"_Grip_R").localPosition.x);
                var tip = tool.Find(name+"_Muzzle").localPosition;
                tip.x *= sign;
                var expected = name=="Foam" ? new Vector3(-.084f,0,.24f) : new Vector3(0,0,.255f);
                Require(Vector3.Distance(tip,expected)<.0005f, "Muzzle " + name + " " + tip);
            }
            var game = Object.FindFirstObjectByType<PitStopSession>();
            Require(game && game.car && game.gun && game.jacks.Length == 2 && game.jacks.All(j => j && j.handle && j.saddle)
                && game.tirePrefab && game.tirePrefab.centerLock && game.car.hubs.All(h => h)
                && game.rackSlots.Length == 10 && game.rackSlots.All(s => s), "Pit links");
            foreach (var path in new[]{"Garage/Warmer/HeatNest","Garage/Warmer_001/HeatNest","Garage/Takim-Dolabi/ToolDock"})
                Require(GameObject.Find(path), "Missing decor " + path);
            foreach (var root in new[]{game.car.transform, game.gun.transform, game.tirePrefab.transform,
                    game.jacks[0].transform, game.jacks[1].transform, GameObject.Find("HandsRig").transform, GameObject.Find("Garage").transform})
                foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mats = f.GetComponent<MeshRenderer>().sharedMaterials;
                    Require(f.sharedMesh && mats.All(m => m) && f.sharedMesh.subMeshCount==mats.Length, "Missing mesh or slot: " + f.name);
                }
            Debug.Log("[Mandalina] PASS - models, materials, station anchors, prefabs and saved pit");
        }
    }
}
