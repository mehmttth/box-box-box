using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BoxBoxBox.EditorTools
{
    /// <summary>Extra review shots of the environment (Logs/shots/env_*.png). Batch mode friendly.</summary>
    public static class EnvCapture
    {
        [MenuItem("BBB/Tani/Cevre Goruntuleri")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            Directory.CreateDirectory("Logs/shots");
            BBBCapture.Shot("env_01_lane_west", new Vector3(6f, 1.7f, 3.5f), Quaternion.Euler(4f, 285f, 0), 65f);
            BBBCapture.Shot("env_02_trackside", new Vector3(0f, 1.7f, 9.2f), Quaternion.Euler(2f, 0f, 0), 70f);
            BBBCapture.Shot("env_03_aerial", new Vector3(0f, 30f, -22f), Quaternion.Euler(32f, 0f, 0), 60f);
            BBBCapture.Shot("env_04_garage_floor", new Vector3(0.5f, 2.6f, 4.5f), Quaternion.Euler(38f, 180f, 0), 70f);
            BBBCapture.Shot("env_05_gantry_hose", new Vector3(1.6f, 1.6f, 1.2f), Quaternion.Euler(-8f, 75f, 0), 60f);
            BBBCapture.Shot("env_06_pitbox_marks", new Vector3(-4.5f, 2.4f, 5.8f), Quaternion.Euler(30f, 120f, 0), 65f);
            BBBCapture.Shot("env_07_lane_east", new Vector3(-6f, 1.7f, 6.5f), Quaternion.Euler(4f, 80f, 0), 65f);
            Debug.Log("[BBB] cevre goruntuleri Logs/shots altina yazildi");
        }

        public static void BuildAndCaptureAll()
        {
            BBBCapture.BuildAndCapture();
            Capture();
        }
    }
}
