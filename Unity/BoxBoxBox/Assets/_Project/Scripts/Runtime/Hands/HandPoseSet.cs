using System;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Finger/wrist poses sampled from the team's FPS-AGY hand animation
    /// (idle, reach, grip, release, tool, trigger). Baked in the editor.
    /// </summary>
    public sealed class HandPoseSet : ScriptableObject
    {
        public string[] jointPaths;            // relative to the hands root
        public Pose[] poses;

        [Serializable]
        public class Pose
        {
            public string name;
            public Quaternion[] rotations;     // localRotation per joint path
        }

        public int IndexOf(string name)
        {
            for (int i = 0; i < poses.Length; i++) if (poses[i].name == name) return i;
            return 0;
        }
    }
}
