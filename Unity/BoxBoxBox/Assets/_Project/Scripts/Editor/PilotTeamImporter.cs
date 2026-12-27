using System;

using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace BoxBoxBox.PilotEditor
{
    // Manual entry point, no auto-import hooks. Never saves a live scene or source prefab.
    internal static class PilotTeamImporter
    {
        const string Root="Assets/_Project/Art/Teammate";
        const string FBX=Root+"/Mechanic_Pilot.fbx";
        const string Tex=Root+"/";
        const string Mat=Root+"/Materials/";
        static T Load<T>(string p) where T:Object => AssetDatabase.LoadAssetAtPath<T>(p)
            ?? throw new InvalidOperationException("Missing "+p);
        static void Need(bool value,string message) { if (!value) throw new InvalidOperationException(message); }
        static Color ColorOf(string hex)
        {
            Need(ColorUtility.TryParseHtmlString("#"+hex,out var c),"Bad swatch "+hex);
            return c;
        }
        static Texture2D Texture(string file,bool srgb)
        {
            string path=Tex+file+".png";
            var t=(TextureImporter)AssetImporter.GetAtPath(path);
            t.textureType=TextureImporterType.Default;
            t.sRGBTexture=srgb; t.alphaSource=TextureImporterAlphaSource.None;
            t.mipmapEnabled=true; t.streamingMipmaps=false;
            t.wrapMode=TextureWrapMode.Clamp;
            t.filterMode=FilterMode.Trilinear;
            t.textureCompression=TextureImporterCompression.Uncompressed;
            t.maxTextureSize=512; t.isReadable=false;
            t.SaveAndReimport();
            Texture2D loaded=Load<Texture2D>(path);
            Need(loaded.width==512 && loaded.height==loaded.width,"Wrong size "+file);
            return loaded;
        }
        static void RigImport()
        {
            var m=(ModelImporter)AssetImporter.GetAtPath(FBX);
            m.animationType=ModelImporterAnimationType.Generic;
            m.avatarSetup=ModelImporterAvatarSetup.NoAvatar;
            m.importAnimation=true; m.animationCompression=ModelImporterAnimationCompression.Off;
            m.optimizeGameObjects=false; m.preserveHierarchy=true; m.optimizeBones=false;
            m.globalScale=1; m.useFileScale=true; m.bakeAxisConversion=false;
            m.importNormals=ModelImporterNormals.Import;
            m.normalSmoothingAngle=55; // Fallback threshold only, imported split normals take precedence.
            m.importTangents=ModelImporterTangents.None;
            m.meshCompression=ModelImporterMeshCompression.Off;
            m.addCollider=false; m.importCameras=false; m.importLights=false;
            m.importBlendShapes=true; m.isReadable=false;
            m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            m.materialLocation=ModelImporterMaterialLocation.InPrefab;
            m.materialName=ModelImporterMaterialName.BasedOnMaterialName;
            m.SaveAndReimport();
            Need(AssetDatabase.LoadAllAssetsAtPath(FBX).OfType<AnimationClip>().Any(c=>!c.name.StartsWith("__preview__") && c.length>1.9f),"Missing sample clip");
        }
        static Material Save(Material m,string name)
        {
            m.name=name;
            var path=Mat+name+".mat";
            Need(!AssetDatabase.LoadMainAssetAtPath(path),"Refusing overwrite "+path);
            AssetDatabase.CreateAsset(m,path);
            return m;
        }
        static void BuildRig(Material painted,Material visor)
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var obj=(GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(FBX),scene);
                PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                obj.name="BBB_Teammate";
                var skin=obj.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                Need(skin.sharedMesh && skin.sharedMesh.subMeshCount==2 && skin.sharedMesh.bindposeCount>=25,"Skin binding");
                var slots=skin.sharedMaterials;
                Need(slots.Length==2 && slots.All(m=>m) &&
                    slots.Count(m=>m.name=="M_BBB_Mechanic_Paint")==1 &&
                    slots.Count(m=>m.name=="M_BBB_Mechanic_Visor")==1,"Unexpected material names");
                var nodes=obj.GetComponentsInChildren<Transform>(true);
                foreach(var n in new[]{"root","prop_L","prop_R","hand_L","hand_R","head","pelvis"})
                    Need(nodes.Count(t=>t.name==n)==1,"Missing/duplicate rig transform "+n);
                Need(!obj.GetComponentInChildren<Collider>(true) && !obj.GetComponentInChildren<Rigidbody>(true),"Unexpected physics");
                foreach (var a in obj.GetComponentsInChildren<Animator>(true))
                {
                    a.applyRootMotion=false; a.runtimeAnimatorController=null; a.enabled=false;
                }
                skin.sharedMaterials=slots.Select(s=>s.name=="M_BBB_Mechanic_Paint"?painted:visor).ToArray();
                skin.updateWhenOffscreen=false;
                Need(PrefabUtility.SaveAsPrefabAsset(obj,Root+"/Resources/BBB_Teammate.prefab"),"Saving teammate failed");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        [MenuItem("Tools/BBB Pilot/Prepare teammate once")]
        public static void Prepare()
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Exit play mode");
            Need(!AssetDatabase.IsValidFolder(Root+"/Resources"),"Existing teammate prefab folder retained");
            var shader=Load<Shader>(Root+"/PilotPaint.shader");
            Need(!ShaderUtil.ShaderHasError(shader),"PilotPaint compile errors");
            RigImport();
            Texture2D color=Texture("T_BBB_Mechanic_BaseColor",true);
            Texture2D mask=Texture("T_BBB_Mechanic_Mask",false);
            var paint=new Material(shader);
            paint.SetTexture("_BaseMap",color);
            paint.SetTexture("_MaskMap",mask);
            var visor=new Material(shader);
            visor.SetColor("_BaseColor",ColorOf("11151D"));
            visor.SetFloat("_UseAtlas",0);
            visor.SetFloat("_Smoothness",.8f);
            visor.SetFloat("_SpecStrength",.35f);
            visor.SetFloat("_UnlitShare",.36f);
            var mesh=Load<GameObject>(FBX).GetComponentInChildren<SkinnedMeshRenderer>();
            Debug.Log("[BBB Pilot] imported "+string.Join(", ",mesh.sharedMaterials.Select(m=>m?m.name:"missing"))+
                " joints="+mesh.bones.Length+" vertices="+mesh.sharedMesh.vertexCount);
            Need(mesh.sharedMaterials.All(m=>m && m.name.StartsWith("M_BBB_Mechanic_")),"Bad import");
            AssetDatabase.CreateFolder(Root,"Materials");
            AssetDatabase.CreateFolder(Root,"Resources");
            BuildRig(Save(paint,"M_BBB_Mechanic_Paint"),Save(visor,"M_BBB_Mechanic_Visor"));
            Debug.Log("[BBB Pilot] PASS teammate prefab");
        }
    }
}
