using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BoxBoxBox.EditorTools
{
    /// <summary>
    /// Samples the FPS-AGY hand animation at the frames the team authored
    /// (Notlar.md: 1-12 idle, 13-28 reach, 29-39 grip, 40-55 release,
    /// 56-71 tool, 72-83 trigger) and stores the joint rotations.
    /// </summary>
    public static class HandPoseBaker
    {
        public const string AssetPath = "Assets/_Project/Art/Generated/HandPoses.asset";

        static readonly (string name, int frame)[] Frames =
        {
            ("idle", 6), ("reach", 24), ("grip", 38), ("release", 48), ("tool", 66), ("trigger", 80),
        };

        [MenuItem("BBB/Tani/El Pozlarini Uret")]
        public static HandPoseSet Bake()
        {
            var model = PrefabBuilder.Model("Hands");
            var clip = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(model)).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            var inst = (GameObject)Object.Instantiate(model);
            var joints = new List<Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>())
            {
                if (t == inst.transform || t.name.EndsWith("_Geo") || t.name.StartsWith("Forearm")) continue;
                joints.Add(t);
            }
            var set = ScriptableObject.CreateInstance<HandPoseSet>();
            set.jointPaths = joints.Select(t => AnimationUtility.CalculateTransformPath(t, inst.transform)).ToArray();
            var poses = new List<HandPoseSet.Pose>();
            foreach (var (name, frame) in Frames)
            {
                if (clip) clip.SampleAnimation(inst, (frame - 1) / 30f);
                poses.Add(new HandPoseSet.Pose { name = name, rotations = joints.Select(t => t.localRotation).ToArray() });
            }
            set.poses = poses.ToArray();
            Object.DestroyImmediate(inst);
            AssetDatabase.DeleteAsset(AssetPath);
            AssetDatabase.CreateAsset(set, AssetPath);
            Debug.Log($"[BBB] El pozlari: {set.jointPaths.Length} eklem, {set.poses.Length} poz, klip={(clip ? clip.name + " " + clip.length + "s" : "YOK")}");
            return set;
        }
    }
}
