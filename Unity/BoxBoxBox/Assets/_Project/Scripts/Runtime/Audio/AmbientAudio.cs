using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Garage room tone (2D loop), occasional far-away metal tinks, and distant cars
    /// passing on the track (positional, doppler, gear shifts). Clips are synthesized
    /// once on a worker thread at startup; Update is allocation-free.
    /// </summary>
    public sealed class AmbientAudio : MonoBehaviour
    {
        [Header("Garage room tone")]
        [Range(0f, 1f)] public float roomToneVolume = 0.14f;
        [Range(0f, 1f)] public float tinkVolume = 0.12f;
        public Vector2 tinkInterval = new Vector2(6f, 16f);

        [Header("Track traffic")]
        [Range(0f, 1f)] public float passByVolume = 0.5f;
        public Vector2 passByInterval = new Vector2(8f, 20f);
        public float firstPassDelay = 5f;
        [Tooltip("Track line runs along X at this Z.")] public float trackZ = 18f;
        public float trackMinX = -120f, trackMaxX = 120f, trackY = 0.6f;
        [Tooltip("Chance that a second car follows closely (battle).")]
        [Range(0f, 1f)] public float followChance = 0.3f;

        const float SpeedOfSound = 343f;

        sealed class Car
        {
            public AudioSource src; public AudioLowPassFilter lpf;
            public bool active, audible; public float delay;
            public float x, z, speed, rpm, accel, dip, throttle;
            public bool braking; public float blipTimer;

            public Transform visual;
            public readonly Transform[] wheels = new Transform[4];
            public readonly Quaternion[] wheelRest = new Quaternion[4];
            public float spin;
        }

        AudioSource _room, _tink;
        AudioClip[] _tinks;
        AudioClip _engine;
        readonly Car[] _cars = new Car[2];
        Transform _listener;
        float _nextPass, _nextTink, _listenerSearch;
        float _visualRange, _degreesPerMetre;
        int _nextCar;
        bool _firstPass = true;

        System.Threading.Tasks.Task<SynthAudio.Pcm[]> _render;
        bool _ready;

        void Awake()
        {
            // synthesis runs on a worker thread; nothing plays until it is done (a few frames)
            _render = SynthAudio.RenderAmbientAsync();
        }

        void Setup(SynthAudio.Pcm[] pcm)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var room = pcm[0].ToClip();
            _engine = pcm[1].ToClip();
            _tinks = new[] { pcm[2].ToClip(), pcm[3].ToClip(), pcm[4].ToClip() };
            SynthMs = (float)sw.Elapsed.TotalMilliseconds;

            _room = gameObject.AddComponent<AudioSource>();
            _room.clip = room; _room.loop = true; _room.playOnAwake = false;
            _room.spatialBlend = 0f; _room.volume = 0f; _room.priority = 40;
            _room.timeSamples = Random.Range(0, room.samples - 1);
            _room.Play();

            _tink = NewSource("ambient_tink", 3f, 45f, 220);

            var session = GetComponent<PitStopSession>();
            var track = GameObject.Find("Track");
            float surface = track && track.TryGetComponent<Renderer>(out var road) ? road.bounds.max.y : -0.01f;
            var camera = Camera.main;
            _visualRange = (camera ? camera.farClipPlane : 400f) + 8f;
            if (session && session.car) _degreesPerMetre = Mathf.Rad2Deg / session.car.wheelRadius;
            for (int i = 0; i < _cars.Length; i++)
            {
                var c = new Car();
                c.src = NewSource("ambient_car" + i, 14f, 280f, 160);
                c.src.clip = _engine; c.src.loop = true;
                c.src.spread = 40f;
                c.lpf = c.src.gameObject.AddComponent<AudioLowPassFilter>();
                c.lpf.cutoffFrequency = 6000f;
                c.lpf.enabled = false;
                if (session && session.car && session.tirePrefab)
                    BuildVisual(c, session.car, session.tirePrefab, surface - trackY, i == 1);
                _cars[i] = c;
            }
            _nextPass = 0f; // the first car needs travel time before it can be heard
            _nextTink = Random.Range(tinkInterval.x, tinkInterval.y);
            _ready = true;
        }

        // Copy only the renderer and its shared assets. No PitCar, tire scripts,
        // physics, markers or service interactions are instantiated on the track.
        static MeshRenderer AddMesh(Transform parent, Transform source)
        {
            var part = new GameObject(source.name).transform;
            part.SetParent(parent, false);
            part.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            part.localScale = source.localScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        static void BuildVisual(Car c, PitCar car, Tire tire, float groundOffset, bool second)
        {
            var body = car.chassis.Find("Body");
            var rim = tire.transform.Find("Rim");
            if (!body || !rim || !tire.tireRenderer || car.hubs.Length != 4) return;
            c.visual = new GameObject("TrackCar").transform;
            c.visual.gameObject.SetActive(false);
            c.visual.SetParent(c.src.transform, false);
            // PitGarage's straight and pit lane run towards world -X.
            c.visual.SetLocalPositionAndRotation(Vector3.up * groundOffset, Quaternion.LookRotation(Vector3.left));
            var paint = AddMesh(c.visual, body);
            paint.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            // Override only the authored paint and accent slots on this renderer.
            // The shared materials on the service car remain untouched.
            var panels = paint.sharedMaterials;
            var block = new MaterialPropertyBlock();
            Color main = second ? new Color(0.02f, 0.78f, 0.79f) : new Color(0.91f, 0.08f, 0.12f);
            Color accent = second ? new Color(1f, 0.78f, 0.08f) : new Color(1f, 0.91f, 0.76f);
            for (int k = 0; k < panels.Length; k++)
            {
                string slot = panels[k].name;
                if (slot == "M_2444C6" || slot == "M_Pit_254784" || slot == "M_122373")
                    block.SetColor("_BaseColor", main);
                else if (slot == "M_Pit_fa7222" || slot == "M_ff6023")
                    block.SetColor("_BaseColor", accent);
                else continue;
                paint.SetPropertyBlock(block, k);
            }
            for (int i = 0; i < c.wheels.Length; i++)
            {
                var hub = car.hubs[i].transform;
                var wheel = new GameObject(hub.name).transform;
                wheel.SetParent(c.visual, false);
                wheel.SetLocalPositionAndRotation(hub.localPosition, hub.localRotation);
                c.wheels[i] = wheel;
                c.wheelRest[i] = hub.localRotation;
                AddMesh(wheel, tire.tireRenderer.transform);
                AddMesh(wheel, rim);
                if (tire.centerLock) AddMesh(wheel, tire.centerLock);
            }
        }

        /// <summary>Main-thread milliseconds spent turning the ambience into clips.</summary>
        public static float SynthMs { get; private set; }

        AudioSource NewSource(string n, float minD, float maxD, int priority)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minD; s.maxDistance = maxD;
            s.dopplerLevel = 0f; // doppler is computed by hand below
            s.priority = priority;
            return s;
        }

        Vector3 ListenerPos()
        {
            if (_listener == null && Time.unscaledTime >= _listenerSearch)
            {
                _listenerSearch = Time.unscaledTime + 2f;
                var l = FindAnyObjectByType<AudioListener>();
                if (l) _listener = l.transform;
            }
            return _listener ? _listener.position : Vector3.zero;
        }

        void Update()
        {
            if (!_ready)
            {
                if (_render == null || !_render.IsCompleted) return;
                if (_render.IsFaulted) { Debug.LogWarning("[BBB] ambience synthesis failed: " + _render.Exception); _render = null; enabled = false; return; }
                Setup(_render.Result);
                _render = null;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _room.volume = Mathf.MoveTowards(_room.volume, roomToneVolume, dt * 0.1f); // gentle fade-in
            Vector3 lis = ListenerPos();

            // far-away tinks
            _nextTink -= dt;
            if (_nextTink <= 0f)
            {
                _nextTink = Random.Range(tinkInterval.x, tinkInterval.y);
                float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(9f, 22f);
                _tink.transform.position = lis + new Vector3(Mathf.Cos(a) * d, Random.Range(0.3f, 2.5f), Mathf.Sin(a) * d);
                _tink.pitch = Random.Range(0.85f, 1.2f);
                _tink.PlayOneShot(_tinks[Random.Range(0, _tinks.Length)], tinkVolume * Random.Range(0.5f, 1f));
            }

            // A single can use either free slot. If a pair is still in view,
            // wait for a slot instead of reusing a car mid-pass.
            _nextPass -= dt;
            if (_nextPass <= 0f && (!_cars[0].active || !_cars[1].active))
            {
                if (_cars[_nextCar].active) _nextCar = 1 - _nextCar;
                Car lead = _cars[_nextCar];
                _nextCar = 1 - _nextCar;
                Car other = _cars[_nextCar];
                float start = Mathf.Max(trackMaxX + 10f, lis.x + _visualRange);
                Launch(lead, start, null);
                if (!other.active && Random.value < followChance)
                    Launch(other, start, lead);
                _nextPass = lead.delay + Random.Range(passByInterval.x, passByInterval.y);
                _firstPass = false;
            }

            for (int i = 0; i < _cars.Length; i++) StepCar(_cars[i], lis, dt);
        }

        void Launch(Car c, float start, Car leader)
        {
            c.active = true;
            c.x = start;
            // The two rubbered lines in PitGarage are at z=19.2 m and z=15 m.
            c.z = trackZ + (leader == null ? 1.2f : -3f) + Random.Range(-0.3f, 0.3f);
            c.braking = Random.value < 0.3f;
            c.speed = leader == null ? Random.Range(62f, 80f) * (c.braking ? 0.9f : 1f) : leader.speed;
            float approach = (start - (trackMaxX + 10f)) / c.speed;
            c.delay = leader != null ? leader.delay + Random.Range(0.35f, 0.6f)
                : _firstPass ? Mathf.Max(0f, firstPassDelay - approach) : 0f;
            c.rpm = c.braking ? Random.Range(0.85f, 0.98f) : Random.Range(0.6f, 0.8f);
            c.accel = Random.Range(0.22f, 0.36f);
            c.dip = 0f; c.throttle = 1f; c.blipTimer = Random.Range(0.3f, 0.6f);
            c.src.volume = 0f;
            c.src.timeSamples = Random.Range(0, _engine.samples - 1);
            c.src.transform.position = new Vector3(c.x, trackY, c.z);
        }

        void StepCar(Car c, Vector3 lis, float dt)
        {
            if (!c.active) return;
            if (c.delay > 0f) { c.delay -= dt; return; }

            float metres = c.speed * dt;
            c.x -= metres;
            Vector3 pos = new Vector3(c.x, trackY, c.z);
            c.src.transform.position = pos;
            if (c.visual)
            {
                if (!c.visual.gameObject.activeSelf) c.visual.gameObject.SetActive(true);
                c.spin = Mathf.Repeat(c.spin + metres * _degreesPerMetre, 360f);
                var turn = Quaternion.AngleAxis(c.spin, Vector3.right);
                for (int i = 0; i < c.wheels.Length; i++)
                    c.wheels[i].localRotation = turn * c.wheelRest[i];
            }

            // The visual travels beyond the far clip, but the existing engine
            // sound keeps its original fade and Doppler distances.
            if (c.x > trackMaxX + 10f) return;
            if (c.x < trackMinX - 10f)
            {
                if (c.audible)
                {
                    c.src.Stop(); c.lpf.enabled = false; c.audible = false;
                }
                if (c.x < lis.x - _visualRange)
                {
                    c.active = false;
                    if (c.visual) c.visual.gameObject.SetActive(false);
                }
                return;
            }
            if (!c.audible) { c.src.Play(); c.lpf.enabled = true; c.audible = true; }

            // engine: upshifts while accelerating, or downshift blips while braking
            c.dip = Mathf.MoveTowards(c.dip, 0f, dt * 12f);
            if (!c.braking)
            {
                c.rpm += c.accel * dt;
                c.throttle = 1f;
                if (c.rpm >= 0.98f) { c.rpm = Random.Range(0.72f, 0.78f); c.dip = 1f; }
            }
            else
            {
                c.throttle = Mathf.MoveTowards(c.throttle, 0.55f, dt * 2f);
                c.rpm -= 0.18f * dt;
                c.blipTimer -= dt;
                if (c.blipTimer <= 0f)
                {
                    c.blipTimer = Random.Range(0.3f, 0.5f);
                    c.rpm = Mathf.Min(1f, c.rpm + 0.22f); // throttle blip on downshift
                    c.throttle = 1f; c.dip = 0.6f;
                }
                c.rpm = Mathf.Max(0.45f, c.rpm);
            }

            Vector3 rel = pos - lis;
            float dist = rel.magnitude;
            float radial = dist > 0.01f ? -c.speed * rel.x / dist : 0f; // + = receding
            float doppler = Mathf.Clamp(SpeedOfSound / (SpeedOfSound + radial), 0.6f, 1.6f);
            c.src.pitch = (0.78f + 0.62f * c.rpm) * (1f - 0.04f * c.dip) * doppler;

            float edge = Mathf.Clamp01((c.x - (trackMinX - 10f)) / 25f) * Mathf.Clamp01(((trackMaxX + 10f) - c.x) / 25f);
            c.src.volume = passByVolume * edge * Mathf.Lerp(0.6f, 1f, c.throttle) * (1f - 0.55f * c.dip);
            // air absorption: distant cars lose their top end
            c.lpf.cutoffFrequency = Mathf.Lerp(8000f, 1600f, Mathf.Clamp01((dist - 18f) / 110f));
        }
    }
}
