using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    // Append new ids at the end so existing values keep their numbers.
    public enum SfxId
    {
        RubberThud, RubberBounce, MetalClank, Snap, AirHiss, Pump, Horn, Step, UiTick, Success, Whoosh,
        NutLoosened, NutTightened, JackRelease, TireSeat, ToolDrop, GunStart, GunStop,
        WingRelease, WingSeat, WingDrop, FuelCouple, FuelFlow, FuelStop
    }

    /// <summary>
    /// One-shot 3D sounds from a small source pool, plus loop helpers. Every one-shot id
    /// has several synthesized variants; Play picks one at random (never the same twice
    /// in a row) and adds small pitch/volume jitter so repeated actions never sound identical.
    /// </summary>
    public sealed class Sfx : MonoBehaviour
    {
        public static Sfx I { get; private set; }

        /// <summary>Random pitch spread applied by Play (±, as a fraction). Explicit pitch is a multiplier on top.</summary>
        public static float PitchJitter = 0.05f;
        /// <summary>Random volume spread applied by Play (±, as a fraction).</summary>
        public static float VolumeJitter = 0.1f;

        const int PoolSize = 16;
        AudioClip[][] _clips;
        int[] _last;
        readonly List<AudioSource> _pool = new();
        int _next;

        public AudioClip WheelGunLoop { get; private set; }
        public AudioClip RollLoop { get; private set; }
        public AudioClip EngineLoop { get; private set; }
        /// <summary>Air-motor whine/exhaust only; pitch follows rpm.</summary>
        public AudioClip GunMotorLoop { get; private set; }
        /// <summary>Heavy ~26 Hz impact rattle (loosening).</summary>
        public AudioClip GunHammerLoosenLoop { get; private set; }
        /// <summary>Brighter ~32 Hz impact rattle (tightening).</summary>
        public AudioClip GunHammerTightenLoop { get; private set; }
        /// <summary>High-pitched burst rattle for the last part of tightening.</summary>
        public AudioClip GunTorqueLoop { get; private set; }

        /// <summary>Milliseconds spent synthesizing the bank at startup.</summary>
        public static float SynthMs { get; private set; }

        void Awake()
        {
            if (I != null && I != this) { Destroy(this); return; }
            I = this;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var bank = SynthAudio.BuildSfxBank(); // rendered in parallel, clips created here
            _clips = bank.OneShots;
            _last = new int[_clips.Length];
            for (int i = 0; i < _last.Length; i++) _last[i] = -1;
            WheelGunLoop = bank.WheelGun;
            GunMotorLoop = bank.GunMotor;
            GunHammerLoosenLoop = bank.GunLoosen;
            GunHammerTightenLoop = bank.GunTighten;
            GunTorqueLoop = bank.GunTorque;
            RollLoop = bank.Roll;
            EngineLoop = bank.Engine;
            SynthMs = (float)sw.Elapsed.TotalMilliseconds;

            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("sfx" + i);
                go.transform.SetParent(transform);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 1.5f;
                s.maxDistance = 30f;
                s.dopplerLevel = 0f;
                s.priority = 96;
                _pool.Add(s);
            }
        }

        void OnDestroy() { if (I == this) I = null; }

        /// <summary>Next free pool source (steals the oldest round-robin slot if all are busy).</summary>
        AudioSource Voice()
        {
            int n = _pool.Count;
            for (int k = 0; k < n; k++)
            {
                int i = (_next + k) % n;
                if (!_pool[i].isPlaying) { _next = (i + 1) % n; return _pool[i]; }
            }
            var s = _pool[_next];
            _next = (_next + 1) % n;
            return s;
        }

        AudioClip Pick(SfxId id)
        {
            var arr = _clips[(int)id];
            if (arr.Length == 1) return arr[0];
            int last = _last[(int)id];
            int v = Random.Range(0, arr.Length - (last >= 0 ? 1 : 0));
            if (last >= 0 && v >= last) v++; // never the same variant twice in a row
            _last[(int)id] = v;
            return arr[v];
        }

        /// <summary>A specific variant (or a random one when variant &lt; 0).</summary>
        public static AudioClip Clip(SfxId id, int variant = -1)
        {
            if (I == null) return null;
            var arr = I._clips[(int)id];
            return variant < 0 ? I.Pick(id) : arr[Mathf.Clamp(variant, 0, arr.Length - 1)];
        }

        /// <summary>Positional one-shot with variant choice and pitch/volume jitter (pitch is a multiplier).</summary>
        public static void Play(SfxId id, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (I == null) return;
            PlayInternal(id, pos, volume * (1f + Random.Range(-VolumeJitter, VolumeJitter)),
                pitch * (1f + Random.Range(-PitchJitter, PitchJitter)), 1f);
        }

        /// <summary>Positional one-shot without random pitch/volume (still rotates variants).</summary>
        public static void PlayExact(SfxId id, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (I == null) return;
            PlayInternal(id, pos, volume, pitch, 1f);
        }

        /// <summary>Non-positional one-shot (UI). Rotates variants, no pitch jitter.</summary>
        public static void Play2D(SfxId id, float volume = 1f, float pitch = 1f)
        {
            if (I == null) return;
            PlayInternal(id, Vector3.zero, volume, pitch, 0f);
        }

        static void PlayInternal(SfxId id, Vector3 pos, float volume, float pitch, float spatial)
        {
            var s = I.Voice();
            if (spatial > 0f) s.transform.position = pos;
            s.clip = I.Pick(id);
            s.volume = Mathf.Clamp01(volume);
            s.pitch = Mathf.Clamp(pitch, 0.05f, 3f);
            s.spatialBlend = spatial;
            s.Play();
        }

        /// <summary>Adds a looping 3D source to a GameObject (volume starts at 0, random start offset).</summary>
        public static AudioSource AttachLoop(GameObject host, AudioClip clip, float maxDistance = 25f)
        {
            var s = host.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.volume = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0f;
            if (clip) s.timeSamples = Random.Range(0, Mathf.Max(1, clip.samples - 1));
            s.Play();
            return s;
        }

        /// <summary>
        /// Layered pneumatic impact-wrench voice for a gun object (motor + hammer loops,
        /// spin-up/down, trigger/stop one-shots). Call Tick every frame. Returns null when
        /// Sfx is not ready. Remove the old single WheelGunLoop source when using this.
        /// </summary>
        public static WheelGunVoice AttachWheelGun(GameObject host, float maxDistance = 20f)
        {
            if (I == null || host == null) return null;
            return new WheelGunVoice(host, maxDistance);
        }
    }

    /// <summary>
    /// Runtime mixer for the wheel gun. Plain class (no MonoBehaviour); the owner calls
    /// Tick(...) from its Update. Allocation-free per frame.
    /// </summary>
    public sealed class WheelGunVoice
    {
        readonly Transform _host;
        readonly AudioSource _motor, _loosen, _tighten, _torque;
        float _rpm, _ham, _vLoosen, _vTighten, _vTorque, _vMotor;
        bool _wasRunning;

        /// <summary>Master gain for the whole gun voice.</summary>
        public float Volume = 1f;
        /// <summary>Current air-motor speed 0..1 (useful for visuals/haptics).</summary>
        public float Rpm01 => _rpm;

        internal WheelGunVoice(GameObject host, float maxDistance)
        {
            _host = host.transform;
            var sfx = Sfx.I;
            _motor = Sfx.AttachLoop(host, sfx.GunMotorLoop, maxDistance);
            _loosen = Sfx.AttachLoop(host, sfx.GunHammerLoosenLoop, maxDistance);
            _tighten = Sfx.AttachLoop(host, sfx.GunHammerTightenLoop, maxDistance);
            _torque = Sfx.AttachLoop(host, sfx.GunTorqueLoop, maxDistance);
            foreach (var s in new[] { _motor, _loosen, _tighten, _torque }) { s.priority = 64; s.Pause(); }
        }

        /// <summary>
        /// running: trigger held. working: socket engaged on a nut (hammering).
        /// direction: +1 tighten, -1 loosen. progress01: the nut job's progress (0..1);
        /// loosening speeds up and thins out as the nut frees, tightening ends in
        /// high-pitched torque bursts above ~0.7.
        /// </summary>
        public void Tick(bool running, bool working, float direction, float dt, float progress01 = 0f)
        {
            if (_motor == null || _host == null) return;
            working &= running;
            progress01 = Mathf.Clamp01(progress01);

            if (running != _wasRunning)
            {
                Sfx.Play(running ? SfxId.GunStart : SfxId.GunStop, _host.position, (running ? .5f : .27f) * Volume, direction > 0f ? 1.11f : .87f);
                _wasRunning = running;
            }

            // A loose nut spins free. A tightening motor slows as the torque builds.
            float load = working ? WheelGun.Load(direction, progress01) : 0f;
            float target = running ? Mathf.Lerp(1f, .58f, load) : 0f;
            float k = running ? 12f : 9f;
            _rpm += (target - _rpm) * (1f - Mathf.Exp(-k * dt));

            float motorTarget = Mathf.Clamp01(_rpm * 1.5f) * Mathf.Lerp(.68f, .38f, load) * Volume;
            _vMotor = Mathf.MoveTowards(_vMotor, motorTarget, dt * 7f);
            Drive(_motor, _vMotor, .36f + .82f * _rpm);

            // hammer layers
            _ham = Mathf.MoveTowards(_ham, working ? 1f : 0f, dt * (working ? 22f : 12f));
            bool tight = direction > 0f;
            float torque = tight ? Smooth(0.7f, 0.95f, progress01) : 0f;
            float h = _ham * Volume * Mathf.Lerp(.38f, 1f, load);
            float tl = tight ? 0f : h;
            float tt = tight ? h * (1f - torque * 0.75f) : 0f;
            float tq = tight ? h * torque : 0f;
            float rate = dt * 14f;
            _vLoosen = Mathf.MoveTowards(_vLoosen, tl, rate);
            _vTighten = Mathf.MoveTowards(_vTighten, tt, rate);
            _vTorque = Mathf.MoveTowards(_vTorque, tq, rate);
            float spin = 0.85f + 0.15f * _rpm;
            Drive(_loosen, _vLoosen * 0.9f, spin * (0.95f + 0.12f * progress01));
            Drive(_tighten, _vTighten * 0.85f, spin * (1f + 0.06f * progress01));
            Drive(_torque, _vTorque * 0.9f, spin * (1f + 0.08f * torque));
        }

        /// <summary>Immediately silences every layer (e.g. gun dropped or reset).</summary>
        public void Silence()
        {
            _rpm = _ham = _vLoosen = _vTighten = _vTorque = _vMotor = 0f;
            _wasRunning = false;
            Drive(_motor, 0f, 1f); Drive(_loosen, 0f, 1f); Drive(_tighten, 0f, 1f); Drive(_torque, 0f, 1f);
        }

        static void Drive(AudioSource s, float volume, float pitch)
        {
            if (s == null) return;
            s.volume = volume;
            s.pitch = pitch;
            if (volume > 0.0005f) { if (!s.isPlaying) s.UnPause(); }
            else if (s.isPlaying) s.Pause();
        }

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
    }
}
