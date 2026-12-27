using UnityEngine;

namespace BoxBoxBox
{
    // Both FBX libraries contain independent roots at the origin. Clone only
    // the requested visual. Gameplay owns the colliders, hand poses and UI.
    internal static class PitArt
    {
        internal static Transform Place(string library, string part, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(library);
            var source = prefab ? prefab.transform.Find(part) : null;
            if (!source) throw new System.InvalidOperationException($"[BBB] Missing {library}/{part}");
            var visual = Object.Instantiate(source, parent, false);
            visual.name = part;
            visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            return visual;
        }
    }
}
