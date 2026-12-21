using UnityEditor;
using UnityEngine;

namespace BoxBoxBox.EditorTools
{
    /// <summary>
    /// Import settings for the FBX files written by Tools/Blender/export_*.py.
    /// Geometry is already in metres; static exports have their axis conversion
    /// baked in Blender, the animated hands let Unity bake it instead.
    /// </summary>
    public class BBBModelPostprocessor : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/_Project/Art/Models/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            var mi = (ModelImporter)assetImporter;
            bool hands = assetPath.EndsWith("Hands.fbx");

            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = hands;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.importBlendShapes = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshPolygons = true;
            mi.optimizeMeshVertices = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.isReadable = !hands; // mesh colliders + handle grip lookup need CPU access
            mi.addCollider = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;

            mi.importAnimation = hands;
            mi.animationType = hands ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (hands)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.resampleCurves = false;
                mi.animationCompression = ModelImporterAnimationCompression.Off;
            }
        }
    }
}
