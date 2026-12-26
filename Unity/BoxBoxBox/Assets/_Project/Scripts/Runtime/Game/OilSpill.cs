using UnityEngine;

namespace BoxBoxBox
{
    // Intermittent leaks during pit service. Entering slowly is safe.
    [RequireComponent(typeof(PitStopSession))]
    public sealed class OilSpill : MonoBehaviour
    {
        PitStopSession session;
        GameObject patch;
        Mesh puddle;
        Material oil, sheen;
        bool inside, guestInside;
        float readyAt, guestReadyAt;
        const float Radius = .67f;
        public bool Active => patch && patch.activeSelf;
        public Vector3 Center => patch.transform.position;

        void Start()
        {
            session = GetComponent<PitStopSession>();
            session.car.Stopped += OnStopped;
        }

        // Keep a clear walking route and never spill under a player's feet.
        static readonly Vector3[] Sites = {
            new(-.82f,0,-1.92f), new(.86f,0,-1.92f),
            new(-1.55f,0,1.92f), new(1.55f,0,1.92f),
            new(-2.20f,0,-1.84f), new(2.20f,0,-1.84f)
        };
        int previous = -1;
        float next, born, lifetime;

        void OnStopped(PitCar car)
        {
            if (patch) patch.SetActive(false);
            next = Time.time + (car.WingStop ? Random.Range(3f,6f) : Random.Range(7f,12f));
        }

        void TrySpill()
        {
            int start = Random.Range(0,Sites.Length);
            for (int i=0; i<Sites.Length; ++i)
            {
                int site = (start+i)%Sites.Length;
                if (site==previous) continue;
                var p = session.car.boxPosition + Sites[site];
                p.y = .009f;
                if ((session.player.transform.position-p).sqrMagnitude < 1.55f ||
                    (session.Guest && (session.Guest.transform.position-p).sqrMagnitude < 1.55f) ||
                    Physics.CheckSphere(p+Vector3.up*.32f,.28f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    continue;
                if (!patch) CreatePatch();
                previous=site;
                patch.transform.SetPositionAndRotation(p,Quaternion.Euler(0,Random.Range(-28f,28f),0));
                patch.transform.localScale=Vector3.zero;
                patch.SetActive(true);
                guestReadyAt=readyAt=born=Time.time;
                lifetime=Random.Range(16f,21f);
                guestInside=inside=false;
                return;
            }
            next=Time.time+2f;
        }

        void Clear()
        {
            patch.SetActive(false);
            next=Time.time+Random.Range(12f,19f);
        }

        void Update()
        {
            if (session.Paused) return;
            if (session.Phase != SessionPhase.Service)
            {
                if (Active) patch.SetActive(false);
                return;
            }
            if (!Active)
            {
                if (Time.time>=next) TrySpill();
                return;
            }
            float age=Time.time-born;
            if (age>=lifetime) { Clear(); return; }
            float size=Mathf.SmoothStep(0f,1f,Mathf.Min(age/.85f,(lifetime-age)/1.2f));
            patch.transform.localScale=new Vector3(size,1,size);
            if (size<.95f) return;
            Check(session.player, ref inside, ref readyAt);
            if (session.Guest) Check(session.Guest.motor, ref guestInside, ref guestReadyAt);
        }

        void Check(PlayerMotor motor, ref bool inside, ref float readyAt)
        {
            var d = motor.transform.position - Center;
            float dist = d.x * d.x + d.z * d.z;
            if (dist > .85f * .85f) inside = false;
            if (inside || dist > Radius * Radius || !motor.Grounded) return;
            inside = true;
            var v = motor.Velocity;
            if (Time.time < readyAt || v.x * v.x + v.z * v.z < 2.5f * 2.5f) return;
            readyAt = Time.time + 1.6f;
            motor.SlipOnOil();
        }

        public static void CleanAt(Vector3 point)
        {
            var s = PitStopSession.I;
            if (s && s.TryGetComponent<OilSpill>(out var leak) && leak.Active &&
                (point - leak.Center).sqrMagnitude < .85f * .85f)
            {
                leak.Clear();
                s.Feedback("YAĞ TEMİZLENDİ");
            }
        }

        void CreatePatch()
        {
            patch = new GameObject("Oil spill");
            patch.transform.SetParent(transform, true);
            const int n = 48;
            var vertices = new Vector3[n + 1];
            var indices = new int[n * 3];
            for (int i = 0; i < n; ++i)
            {
                float a = i * (2f * Mathf.PI / n);
                float r = 1 + .09f * Mathf.Sin(3*a) + .06f * Mathf.Cos(5*a) + .035f * Mathf.Sin(9*a);
                vertices[i+1] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r;
                indices[3*i+1] = i+1;
                indices[3*i+2] = (i+1)%n + 1;
            }
            puddle = new Mesh { name = "Oil surface", vertices = vertices, triangles = indices };
            puddle.RecalculateNormals();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            oil = new Material(shader) { color = new Color(.085f,.065f,.135f) };
            oil.SetFloat("_Smoothness", .93f);
            sheen = new Material(oil) { color = new Color(.32f,.49f,.61f) };
            Spot(oil, 0, 0, .74f, .58f);
            Spot(oil, .72f, -.28f, .115f, .075f);
            Spot(oil, .92f, -.34f, .055f, .042f);
            Spot(oil, -.67f, .36f, .09f, .07f);
            Spot(sheen, -.29f, -.29f, .19f, .028f);
            Spot(sheen, -.08f, -.36f, .068f, .018f);
            Spot(sheen, .36f, .21f, .11f, .024f);
        }

        void Spot(Material mat, float x, float z, float width, float depth)
        {
            var spot = new GameObject("Drop");
            spot.transform.SetParent(patch.transform, false);
            spot.transform.localPosition = new Vector3(x, mat == sheen ? .003f : 0, z);
            spot.transform.localScale = new Vector3(width, 1, depth);
            spot.AddComponent<MeshFilter>().sharedMesh = puddle;
            var renderer = spot.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (session && session.car) session.car.Stopped -= OnStopped;
            if (puddle) Destroy(puddle);
            if (oil) Destroy(oil);
            if (sheen) Destroy(sheen);
        }
    }
}
