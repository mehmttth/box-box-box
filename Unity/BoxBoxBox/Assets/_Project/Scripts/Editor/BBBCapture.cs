using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BoxBoxBox.EditorTools
{
    /// <summary>Renders review screenshots of the pit scene into Logs/shots (batch mode friendly).</summary>
    public static class BBBCapture
    {
        [MenuItem("BBB/Tani/Ekran Goruntuleri")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            Directory.CreateDirectory("Logs/shots");
            var gameCam = Camera.main;
            Shot("01_player_start", gameCam.transform.position, gameCam.transform.rotation, 72f);
            Shot("02_exterior", new Vector3(3.6f, 2.1f, 10.8f), Quaternion.Euler(8f, 200f, 0), 55f);
            Shot("03_car_side", new Vector3(-1.2f, 1.25f, -0.4f), Quaternion.Euler(18f, 150f, 0), 60f);
            Shot("04_jack", new Vector3(-2.2f, 1.3f, -2.4f), Quaternion.Euler(32f, 200f, 0), 60f);
            Shot("05_rack", new Vector3(1.6f, 1.6f, -1.6f), Quaternion.Euler(15f, 90f, 0), 65f);
            Shot("06_garage_wide", new Vector3(0f, 1.7f, 6.5f), Quaternion.Euler(6f, 180f, 0), 70f);
            Debug.Log("[BBB] ekran goruntuleri Logs/shots altina yazildi");
        }

        public static void Shot(string name, Vector3 pos, Quaternion rot, float fov)
        {
            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            go.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 400f;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"Logs/shots/{name}.png", tex.EncodeToJPG(88));
            Object.DestroyImmediate(go);
            rt.Release();
        }

        public static void BuildAndCapture()
        {
            SceneBuilder.BuildAll();
            Capture();
        }
    }
}
