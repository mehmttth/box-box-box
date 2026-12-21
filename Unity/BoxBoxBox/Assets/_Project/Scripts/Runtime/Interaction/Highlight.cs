using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Thin outline on the targeted object. Builds inverted-hull copies of the
    /// renderers the first time it is needed (BBB/Outline shader).
    /// </summary>
    public sealed class Highlight : MonoBehaviour
    {
        static Material _mat;
        static readonly int CenterId = Shader.PropertyToID("_Center");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public Renderer[] renderers;
        readonly List<MeshRenderer> _hulls = new();
        bool _built, _on;
        float _pulse;

        public static Material OutlineMaterial
        {
            get
            {
                if (_mat == null) _mat = Resources.Load<Material>("BBB_Outline");
                return _mat;
            }
        }

        void Build()
        {
            _built = true;
            if (OutlineMaterial == null) return;
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<MeshRenderer>();
            var mpb = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                if (r == null || r is not MeshRenderer) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var go = new GameObject(r.name + "_Outline");
                go.layer = r.gameObject.layer;
                go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mats = new Material[mf.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = OutlineMaterial;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mpb.SetVector(CenterId, mf.sharedMesh.bounds.center);
                mr.SetPropertyBlock(mpb);
                go.SetActive(false);
                _hulls.Add(mr);
            }
        }

        public void Set(bool on)
        {
            if (on == _on) return;
            if (on && !_built) Build();
            _on = on;
            foreach (var h in _hulls) if (h) h.gameObject.SetActive(on);
        }

        public void SetColor(Color c)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var h in _hulls)
            {
                if (!h) continue;
                h.GetPropertyBlock(mpb);
                mpb.SetColor(ColorId, c);
                h.SetPropertyBlock(mpb);
            }
        }

        /// <summary>Hulls must follow renderers that get re-parented or disabled.</summary>
        void LateUpdate()
        {
            if (!_on) return;
            _pulse += Time.deltaTime;
        }
    }
}
