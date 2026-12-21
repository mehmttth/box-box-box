using System.Text;
using UnityEditor;
using UnityEngine;

namespace BoxBoxBox.EditorTools
{
    /// <summary>Batch-mode helpers: dump imported model hierarchies for checking.</summary>
    public static class BBBDiagnostics
    {
        public static void ImportAndDump()
        {
            AssetDatabase.Refresh();
            MaterialBuilder.Build();
            DumpModels();
        }

        [MenuItem("BBB/Tani/Model Hiyerarsilerini Yazdir")]
        public static void DumpModels()
        {
            var sb = new StringBuilder();
            foreach (var name in new[] { "Garage", "Car", "Wheel", "Jack", "WheelGun", "Hands" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/{name}.fbx");
                if (go == null) { sb.AppendLine($"MISSING {name}"); continue; }
                var inst = Object.Instantiate(go);
                sb.AppendLine($"== {name}");
                Dump(inst.transform, 0, sb, name == "Hands" ? 3 : 2);
                Object.DestroyImmediate(inst);
            }
            System.IO.File.WriteAllText("Logs/bbb_models.txt", sb.ToString());
            Debug.Log("[BBB] Logs/bbb_models.txt yazildi");
        }

        static void Dump(Transform t, int depth, StringBuilder sb, int maxDepth)
        {
            if (depth > maxDepth) return;
            string b = "";
            var r = t.GetComponent<Renderer>();
            if (r) b = $" bounds c={F(r.bounds.center)} s={F(r.bounds.size)} mats={r.sharedMaterials.Length}";
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name} pos={F(t.position)} rot={F(t.eulerAngles)} lpos={F(t.localPosition)} lrot={F(t.localEulerAngles)}{b}");
            foreach (Transform c in t) Dump(c, depth + 1, sb, maxDepth);
        }

        static string F(Vector3 v) => $"({v.x:0.###},{v.y:0.###},{v.z:0.###})";
    }
}
