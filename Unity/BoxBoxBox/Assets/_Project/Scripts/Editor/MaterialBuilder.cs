using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BoxBoxBox.EditorTools
{
    /// <summary>
    /// Builds URP Lit materials from Art/Models/materials.json (written by the
    /// Blender exporter) and remaps every exported FBX to them.
    /// Colours in the json are linear (Blender), Unity material colours are sRGB.
    /// </summary>
    public static class MaterialBuilder
    {
        const string JsonPath = "Assets/_Project/Art/Models/materials.json";
        public const string MatFolder = "Assets/_Project/Art/Materials/Generated";

        [System.Serializable] class MatDef { public string name; public float[] color; public float roughness; public float metallic; public float[] emission; public float emissionStrength; public float alpha; }
        [System.Serializable] class MatFile { public MatDef[] materials; }

        [MenuItem("BBB/1 - Malzemeleri Uret ve Esle")]
        public static void Build()
        {
            var file = JsonUtility.FromJson<MatFile>(File.ReadAllText(JsonPath));
            Directory.CreateDirectory(MatFolder);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var map = new Dictionary<string, Material>();

            foreach (var d in file.materials)
            {
                string path = $"{MatFolder}/{d.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool isNew = mat == null;
                if (isNew) mat = new Material(shader);
                Apply(mat, d);
                if (isNew) AssetDatabase.CreateAsset(mat, path);
                else EditorUtility.SetDirty(mat);
                map[d.name] = mat;
            }
            AssetDatabase.SaveAssets();

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Project/Art/Models" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var mi = (ModelImporter)AssetImporter.GetAtPath(p);
                bool changed = false;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                {
                    if (o is not Material m) continue;
                    if (TryFind(map, m.name, out var target))
                    {
                        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), target);
                        changed = true;
                    }
                }
                if (changed) mi.SaveAndReimport();
            }
            Debug.Log($"[BBB] {map.Count} malzeme uretildi ve modellere eslendi.");
        }

        static bool TryFind(Dictionary<string, Material> map, string name, out Material m)
        {
            if (map.TryGetValue(name, out m)) return true;
            if (map.TryGetValue("M_" + name, out m)) return true;
            // hands keep Blender names without the M_ prefix and with .001 suffixes
            string trimmed = System.Text.RegularExpressions.Regex.Replace(name, @"\.\d{3}$", "");
            return map.TryGetValue("M_" + trimmed, out m) || map.TryGetValue(trimmed, out m);
        }

        static void Apply(Material mat, MatDef d)
        {
            var lin = new Color(d.color[0], d.color[1], d.color[2], 1f);
            var srgb = lin.gamma;
            srgb.a = d.alpha;
            mat.SetColor("_BaseColor", srgb);
            mat.SetFloat("_Metallic", d.metallic);
            // Blender roughness -> Unity smoothness. Low-poly flat faces read
            // better with slightly damped highlights.
            mat.SetFloat("_Smoothness", Mathf.Clamp01((1f - d.roughness) * 0.9f));
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);

            if (d.emissionStrength > 0f)
            {
                var e = new Color(d.emission[0], d.emission[1], d.emission[2]) * Mathf.Min(d.emissionStrength, 6f);
                mat.SetColor("_EmissionColor", e);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }

            bool transparent = d.alpha < 0.99f;
            mat.SetFloat("_Surface", transparent ? 1f : 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", transparent ? 0f : 1f);
            mat.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            mat.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            mat.renderQueue = transparent ? (int)RenderQueue.Transparent : -1;
            if (transparent) mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.enableInstancing = true;
        }
    }
}
