using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace BoxBoxBox.PilotEditor
{
    // Manual sample only. No script component, camera movement or per-frame mesh readback.
    internal static class PilotLiveProbe
    {
        static void Need(bool ok,string message)
        {
            if (!ok) throw new InvalidOperationException("[BBB Pilot] "+message);
        }

        [InitializeOnLoadMethod]
        static void ArmBatchProbe()
        {
            if (!Application.isBatchMode || !Environment.GetCommandLineArgs().Contains("-bbbPilotProbe")) return;
            EditorApplication.update -= SampleWhenConnected;
            EditorApplication.update += SampleWhenConnected;
        }
        static void SampleWhenConnected()
        {
            if (!Application.isPlaying || Object.FindObjectsByType<PlayerHands>().Length!=2) return;
            var pair=Object.FindObjectsByType<PlayerHands>();
            if (pair.Any(p=>!p.transform.Find("Pit suit/Overalls"))) return;
            EditorApplication.update -= SampleWhenConnected;
            try { Check(); Debug.Log("[BBB Pilot] PASS both skins"); }
            catch (Exception e) { Debug.LogError("[BBB Pilot] FAIL "+e); }
        }

        [MenuItem("Tools/BBB Pilot/Check live teammate cameras once")]
        static void Check()
        {
            Need(Application.isPlaying,"Start a two-player service session");
            var players=Object.FindObjectsByType<PlayerHands>()
                .Where(p=>p.isActiveAndEnabled && p.cam && p.cam.cam).ToArray();
            Need(players.Length==2,"Expected exactly two active mechanics");
            var host=Object.FindAnyObjectByType<PitStopSession>().hands;
            Need(players.Contains(host),"Local host not found");
            foreach (var person in players)
            {
                var own=person.cam.cam;
                var other=players.Single(p=>p!=person).cam.cam;
                int layer=person==host?29:28, ownLayer=person==host?28:29;
                var model=person.transform.Find("Pit suit/Overalls");
                Need(model && model.gameObject.activeInHierarchy,"Inactive visual root");
                var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
                Need(skin && skin.enabled && skin.rootBone && skin.rootBone.name=="root" &&
                    AssetDatabase.GetAssetPath(skin.sharedMesh)=="Assets/_Project/Art/Teammate/Mechanic_Pilot.fbx",
                    "Expected the pilot rig. Fallback does not count.");
                Need(skin.gameObject.layer==layer && (own.cullingMask&(1<<layer))==0 &&
                    (other.cullingMask&(1<<layer))!=0,"Shell camera masks");
                var arms=person.GetComponentInChildren<FPSHands>(true);
                Need(arms && arms.gripL && arms.gripR && arms.GetComponentsInChildren<Renderer>(true)
                    .All(r=>r.gameObject.layer==ownLayer),"FPS arm layers or missing grips");
                Need(!skin.updateWhenOffscreen && !model.GetComponentInChildren<Collider>(true)
                    && !model.GetComponentInChildren<Rigidbody>(true) &&
                    !model.GetComponentsInChildren<Animator>(true).Any(a=>a.enabled),"Skin, motion or authority");
                Need(skin.sharedMaterials.All(m=>m && m.shader.name=="BBB/Pilot/Painted"
                    && !ShaderUtil.ShaderHasError(m.shader)),"Pilot shaders missing");
                var block=new MaterialPropertyBlock();
                int paintIndex=Array.FindIndex(skin.sharedMaterials,m=>m.name=="M_BBB_Mechanic_Paint");
                Need(paintIndex>=0,"Missing paint slot");
                skin.GetPropertyBlock(block,paintIndex);
                Need(block.GetFloat("_TeamMix")>.99f,"Team tint override");
                var bones=model.GetComponentsInChildren<Transform>(true);
                float LeftRightGap(string name,Transform grip)=>Vector3.Distance(
                    bones.Single(b=>b.name==name).position,grip.position);
                var missL=LeftRightGap("prop_L",arms.gripL);
                var missR=LeftRightGap("prop_R",arms.gripR);
                // Snapshot the engine's culling volume before CPU skin evaluation.
                var actual=skin.bounds;
                var visible=GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(other),actual);
                actual.Expand(.004f);
                var sample=new Mesh();
                try
                {
                    skin.BakeMesh(sample,false);
                    var m=skin.transform.localToWorldMatrix;
                    int outside=sample.vertices.Count(v=>!actual.Contains(m.MultiplyPoint3x4(v)));
                    Need(sample.vertexCount>0 && outside==0,$"{outside} skinned vertices out of culling bounds");
                    string who=person==host?"Host":"Guest";
                    Debug.Log($"[BBB Pilot] {who} -> opposite view, layer {layer}, in frustum={visible}, "+
                        $"bounds ok ({sample.vertexCount} verts), free={person.HandsFree}, "+
                        $"grip distance L {missL*1000:F1} / R {missR*1000:F1} mm. Check only sustained holds.");
                    if (!person.HandsFree && Mathf.Max(missL,missR)>.03f)
                        Debug.LogWarning("[BBB Pilot] Grip gap above 30 mm. Check reach, transitions and item state.");
                }
                finally { Object.DestroyImmediate(sample); }
            }
        }
    }
}



