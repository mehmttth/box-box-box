using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Lifting point under the nose or the rear of the car. Lives on the
    /// car root at floor level; a floor jack docks here and pushes its axle up.
    /// Shows a small alignment marker while a grabbed jack is close.
    /// </summary>
    public sealed class JackPoint : MonoBehaviour
    {
        public Axle axle;
        public PitCar car;
        public float contactHeight = 0.14f;   // underside height at rest, measured at start
        public Renderer marker;               // ring on the floor
        public Renderer arrow;

        public FloorJack Docked { get; set; }
        /// <summary>How far the axle is raised at full jack travel (wheels ~10 cm off the ground).</summary>
        public float liftClearance = 0.10f;
        float _markerAlpha;
        float _markerGood;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        MaterialPropertyBlock _mpb;

        /// <summary>The jack's forward (saddle) direction when docked: pointing under the car.</summary>
        public Vector3 DockForward => axle == Axle.Front ? -car.transform.forward : car.transform.forward;

        public void ShowMarker(float alpha, float good)
        {
            _markerAlpha = Mathf.Max(_markerAlpha, alpha);
            _markerGood = good;
        }

        void LateUpdate()
        {
            _mpb ??= new MaterialPropertyBlock();
            float a = _markerAlpha;
            Color c = Color.Lerp(new Color(1f, 0.5f, 0.12f), new Color(0.35f, 0.95f, 0.45f), _markerGood);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            foreach (var r in new[] { marker, arrow })
            {
                if (!r) continue;
                r.enabled = a > 0.01f;
                c.a = a * (r == arrow ? pulse : 0.85f);
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, c);
                r.SetPropertyBlock(_mpb);
            }
            if (arrow) arrow.transform.localPosition = new Vector3(0, 0.01f, 0) + Vector3.forward * (0.05f * Mathf.Sin(Time.time * 5f));
            _markerAlpha = Mathf.MoveTowards(_markerAlpha, 0, Time.deltaTime * 4f);
        }
    }
}
