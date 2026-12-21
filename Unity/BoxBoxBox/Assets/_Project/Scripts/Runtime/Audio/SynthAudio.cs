using System;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Procedurally generated sounds, so the prototype has real feedback without
    /// external audio files. Every clip is built once at startup (one-shots come in
    /// several seeded variants), DC-filtered, normalised to a per-sound peak,
    /// soft-clipped and faded at the edges; loops are cross-faded so they never click.
    /// Replace with recorded/library sounds later through Sfx ids.
    /// </summary>
    public static class SynthAudio
    {
        const int Rate = 44100;   // bright / metallic content
        const int LoRate = 22050; // low or distant content (half the synthesis cost)
        const float TwoPi = 2f * Mathf.PI;

        // ================================================================ core
        /// <summary>Fast deterministic noise source (xorshift32).</summary>
        sealed class Rng
        {
            uint _s;
            public Rng(uint seed) { _s = seed * 2654435761u ^ 0x9E3779B9u; if (_s == 0) _s = 1; }
            uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
            /// <summary>White noise in [-1, 1).</summary>
            public float N() => (Next() & 0xFFFFFF) / 8388608f - 1f;
            public float R(float a, float b) => a + (b - a) * ((Next() & 0xFFFFFF) / 16777216f);
        }

        static uint Seed(int salt, int variant) => (uint)(salt * 7919 + variant * 104729 + 17);

        // simple one-pole filters kept across samples
        sealed class LP
        {
            float _y; readonly float _a;
            public LP(float hz, int rate = Rate) { _a = 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Min(hz, rate * 0.45f) / rate); }
            public float Do(float x) => _y += _a * (x - _y);
        }
        sealed class HP
        {
            readonly LP _lp;
            public HP(float hz, int rate = Rate) { _lp = new LP(hz, rate); }
            public float Do(float x) => x - _lp.Do(x);
        }

        /// <summary>Chamberlin state-variable filter (band-pass output, low/high readable).</summary>
        sealed class SVF
        {
            float _low, _band, _f; readonly float _q; readonly int _rate;
            public float Low => _low;
            public SVF(float hz, float q, int rate = Rate) { _rate = rate; _q = Mathf.Clamp(q, 0.3f, 2f); Set(hz); }
            public void Set(float hz) { _f = 2f * Mathf.Sin(Mathf.PI * Mathf.Clamp(hz, 10f, _rate * 0.16f) / _rate); }
            public float BP(float x)
            {
                _low += _f * _band;
                float high = x - _low - _q * _band;
                _band += _f * high;
                return _band;
            }
        }

        /// <summary>
        /// Bank of exponentially decaying sine modes (phasor rotation, no trig per sample).
        /// Strike() re-excites every mode, so one bank models repeated hits on the same part.
        /// </summary>
        sealed class Modal
        {
            readonly int _n; readonly float[] _c, _s, _g, _amp, _re, _im; int _tick;
            public Modal(int rate, float[] hz, float[] decay, float[] amp)
            {
                _n = hz.Length;
                _c = new float[_n]; _s = new float[_n]; _g = new float[_n]; _amp = new float[_n];
                _re = new float[_n]; _im = new float[_n];
                for (int k = 0; k < _n; k++)
                {
                    float w = TwoPi * hz[k] / rate;
                    _c[k] = Mathf.Cos(w); _s[k] = Mathf.Sin(w);
                    _g[k] = Mathf.Exp(-1f / (Mathf.Max(0.0005f, decay[k]) * rate));
                    _amp[k] = hz[k] < rate * 0.45f ? amp[k] : 0f; // never alias
                }
            }
            public void Strike(float a) { for (int k = 0; k < _n; k++) _re[k] += a * _amp[k]; }
            public float Next()
            {
                float sum = 0f;
                for (int k = 0; k < _n; k++)
                {
                    float r = _re[k], i = _im[k];
                    _re[k] = (r * _c[k] - i * _s[k]) * _g[k];
                    _im[k] = (r * _s[k] + i * _c[k]) * _g[k];
                    sum += _im[k];
                }
                if (++_tick >= 512) // flush denormals
                {
                    _tick = 0;
                    for (int k = 0; k < _n; k++)
                        if (Mathf.Abs(_re[k]) + Mathf.Abs(_im[k]) < 1e-9f) { _re[k] = 0; _im[k] = 0; }
                }
                return sum;
            }
        }

        static float Env(float t, float attack, float decay) => t < 0 ? 0 : t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);
        /// <summary>Like Env but returns 0 before 'start'.</summary>
        static float EnvAt(float t, float start, float attack, float decay) => Env(t - start, attack, decay);
        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        /// <summary>Cheap tanh-like soft clipper (exact ±1 at ±3).</summary>
        static float SoftClip(float x)
        {
            if (x > 3f) return 1f;
            if (x < -3f) return -1f;
            float x2 = x * x;
            return x * (27f + x2) / (27f + 9f * x2);
        }
        /// <summary>Rounds a frequency to a whole number of cycles per loop, so tones loop seamlessly.</summary>
        static float LoopHz(float hz, float loopSeconds) => Mathf.Max(1f, Mathf.Round(hz * loopSeconds)) / loopSeconds;

        static float[] Render(int rate, float seconds, Func<float, float, float> f, int samples = 0)
        {
            int n = samples > 0 ? samples : Mathf.CeilToInt(seconds * rate);
            var d = new float[n];
            float inv = 1f / rate;
            for (int i = 0; i < n; i++)
            {
                float t = i * inv;
                d[i] = f(t, t / seconds);
            }
            return d;
        }

        /// <summary>Gentle 12 dB/oct low-pass (two one-poles) to take the fizz off noise-heavy sounds.</summary>
        static void Darken(float[] d, int rate, float hz)
        {
            if (hz <= 0f || hz >= rate * 0.45f) return;
            var a = new LP(hz, rate); var b = new LP(hz, rate);
            for (int i = 0; i < d.Length; i++) d[i] = b.Do(a.Do(d[i]));
        }

        static void RemoveDC(float[] d, int rate, float hz = 22f)
        {
            var hp = new HP(hz, rate);
            for (int i = 0; i < d.Length; i++) d[i] = hp.Do(d[i]);
        }

        /// <summary>Normalise to 1, optional soft saturation ('drive' &gt; 1), then scale to 'peak'.</summary>
        static void Level(float[] d, float peak, float drive)
        {
            float max = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float v = d[i];
                if (float.IsNaN(v) || float.IsInfinity(v)) { d[i] = 0; continue; }
                if (v > max) max = v; else if (-v > max) max = -v;
            }
            if (max < 1e-6f) return;
            float g = 1f / max;
            if (drive > 1.001f)
            {
                float norm = 1f / SoftClip(drive);
                for (int i = 0; i < d.Length; i++) d[i] = SoftClip(d[i] * g * drive) * norm;
                g = 1f;
            }
            g *= peak;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
        }

        static void FadeEdges(float[] d, int rate, float inSec, float outSec)
        {
            int a = Mathf.Min(d.Length / 4, Mathf.CeilToInt(inSec * rate));
            int b = Mathf.Min(d.Length / 2, Mathf.CeilToInt(outSec * rate));
            for (int i = 0; i < a; i++) d[i] *= i / (float)a;
            for (int i = 0; i < b; i++) { float w = i / (float)b; d[d.Length - 1 - i] *= w * w; }
        }

        /// <summary>
        /// 'd' holds loopLength + fade samples; the tail is blended over the head so the
        /// loop point is seamless. Equal-power suits noise beds, linear suits tonal loops.
        /// </summary>
        static float[] LoopCrossfade(float[] d, int loopLength, bool equalPower)
        {
            int fade = d.Length - loopLength;
            var o = new float[loopLength];
            Array.Copy(d, o, loopLength);
            for (int i = 0; i < fade; i++)
            {
                float w = (i + 0.5f) / fade;
                float a = equalPower ? Mathf.Sin(w * Mathf.PI * 0.5f) : w;
                float b = equalPower ? Mathf.Cos(w * Mathf.PI * 0.5f) : 1f - w;
                o[i] = d[i] * a + d[loopLength + i] * b;
            }
            return o;
        }

        /// <summary>Rendered mono samples; turned into an AudioClip on the main thread.</summary>
        public sealed class Pcm
        {
            public readonly string Name; public readonly float[] Data; public readonly int Rate;
            public Pcm(string name, float[] data, int rate) { Name = name; Data = data; Rate = rate; }
            public AudioClip ToClip()
            {
                var clip = AudioClip.Create(Name, Data.Length, 1, Rate, false);
                clip.SetData(Data, 0);
                return clip;
            }
        }
        static Pcm ToPcm(string name, float[] d, int rate) => new Pcm(name, d, rate);

        static Pcm OneShot(string name, int rate, float seconds, float peak, float lpHz, Func<float, float, float> f, float drive = 1f)
        {
            var d = Render(rate, seconds, f);
            return FinishOneShot(name, d, rate, peak, lpHz, drive);
        }

        static Pcm FinishOneShot(string name, float[] d, int rate, float peak, float lpHz, float drive = 1f)
        {
            Darken(d, rate, lpHz);
            RemoveDC(d, rate);
            Level(d, peak, drive);
            FadeEdges(d, rate, 0.0004f, 0.012f);
            return ToPcm(name, d, rate);
        }

        static float[] LoopData(int rate, float loopSeconds, float fadeSeconds, Func<float, float, float> f, bool equalPower, float lpHz = 0f)
        {
            int loopN = Mathf.RoundToInt(loopSeconds * rate);
            int fadeN = Mathf.Max(64, Mathf.RoundToInt(fadeSeconds * rate));
            var d = Render(rate, (loopN + fadeN) / (float)rate, f, loopN + fadeN);
            Darken(d, rate, lpHz);
            RemoveDC(d, rate);
            return LoopCrossfade(d, loopN, equalPower);
        }

        static Pcm Loop(string name, int rate, float loopSeconds, float fadeSeconds, float peak, Func<float, float, float> f, bool equalPower = false, float drive = 1f, float lpHz = 0f)
        {
            var d = LoopData(rate, loopSeconds, fadeSeconds, f, equalPower, lpHz);
            Level(d, peak, drive);
            return ToPcm(name, d, rate);
        }

        // ================================================================ catalogue
        /// <summary>How many variants Sfx builds for each id (one-shots are picked at random).</summary>
        public static int VariantCount(SfxId id)
        {
            switch (id)
            {
                case SfxId.Horn: case SfxId.UiTick: case SfxId.Success: return 1;
                case SfxId.AirHiss: case SfxId.Whoosh: case SfxId.JackRelease: case SfxId.GunStart: case SfxId.GunStop: return 3;
                default: return 4;
            }
        }

        /// <summary>Renders one variant of a one-shot sound (thread-safe, no Unity objects).</summary>
        static Pcm BuildPcm(SfxId id, int variant)
        {
            switch (id)
            {
                case SfxId.RubberThud: return RubberThudPcm(variant);
                case SfxId.RubberBounce: return RubberBouncePcm(variant);
                case SfxId.MetalClank: return MetalClankPcm(variant);
                case SfxId.Snap: return SnapPcm(variant);
                case SfxId.AirHiss: return AirHissPcm(variant);
                case SfxId.Pump: return PumpStrokePcm(variant);
                case SfxId.Horn: return HornPcm();
                case SfxId.Step: return FootstepPcm(variant);
                case SfxId.UiTick: return UiTickPcm();
                case SfxId.Success: return SuccessPcm();
                case SfxId.Whoosh: return WhooshPcm(variant);
                case SfxId.NutLoosened: return NutLoosenedPcm(variant);
                case SfxId.NutTightened: return NutTightenedPcm(variant);
                case SfxId.JackRelease: return JackReleasePcm(variant);
                case SfxId.TireSeat: return TireSeatPcm(variant);
                case SfxId.ToolDrop: return ToolDropPcm(variant);
                case SfxId.GunStart: return GunStartPcm(variant);
                case SfxId.GunStop: return GunStopPcm(variant);
                case SfxId.WingRelease:
                case SfxId.WingSeat:
                case SfxId.WingDrop: return WingPcm(id, variant);
                case SfxId.FuelCouple:
                case SfxId.FuelStop: return CouplingPcm(id, variant);
                case SfxId.FuelFlow: return FuelFlowPcm(variant);
            }
            return UiTickPcm();
        }

        /// <summary>Builds one variant of a one-shot sound.</summary>
        public static AudioClip Build(SfxId id, int variant = 0) => BuildPcm(id, variant).ToClip();

        // public clip builders (each call synthesizes a new clip; Sfx/AmbientAudio build them once)
        public static AudioClip RubberThud(int variant = 0) => RubberThudPcm(variant).ToClip();
        public static AudioClip RubberBounce(int variant = 0) => RubberBouncePcm(variant).ToClip();
        public static AudioClip MetalClank(int variant = 0) => MetalClankPcm(variant).ToClip();
        public static AudioClip Snap(int variant = 0) => SnapPcm(variant).ToClip();
        public static AudioClip AirHiss(int variant = 0) => AirHissPcm(variant).ToClip();
        public static AudioClip PumpStroke(int variant = 0) => PumpStrokePcm(variant).ToClip();
        public static AudioClip Horn() => HornPcm().ToClip();
        public static AudioClip Footstep(int variant = 0) => FootstepPcm(variant).ToClip();
        public static AudioClip UiTick() => UiTickPcm().ToClip();
        public static AudioClip Success() => SuccessPcm().ToClip();
        public static AudioClip Whoosh(int variant = 0) => WhooshPcm(variant).ToClip();
        public static AudioClip NutLoosened(int variant = 0) => NutLoosenedPcm(variant).ToClip();
        public static AudioClip NutTightened(int variant = 0) => NutTightenedPcm(variant).ToClip();
        public static AudioClip JackRelease(int variant = 0) => JackReleasePcm(variant).ToClip();
        public static AudioClip TireSeat(int variant = 0) => TireSeatPcm(variant).ToClip();
        public static AudioClip ToolDrop(int variant = 0) => ToolDropPcm(variant).ToClip();
        public static AudioClip GunStart(int variant = 0) => GunStartPcm(variant).ToClip();
        public static AudioClip GunStop(int variant = 0) => GunStopPcm(variant).ToClip();
        public static AudioClip GunMotorLoop() => GunMotorLoopPcm().ToClip();
        public static AudioClip GunHammerLoosenLoop() => GunHammerLoosenLoopPcm().ToClip();
        public static AudioClip GunHammerTightenLoop() => GunHammerTightenLoopPcm().ToClip();
        public static AudioClip GunTorqueLoop() => GunTorqueLoopPcm().ToClip();
        public static AudioClip WheelGunLoop() => WheelGunLoopPcm().ToClip();
        public static AudioClip RollLoop() => RollLoopPcm().ToClip();
        public static AudioClip EngineLoop() => EngineLoopPcm().ToClip();
        public static AudioClip RoomToneLoop() => RoomToneLoopPcm().ToClip();
        public static AudioClip DistantTink(int variant = 0) => DistantTinkPcm(variant).ToClip();
        public static AudioClip F1EngineLoop() => F1EngineLoopPcm().ToClip();

        // ================================================================ banks (parallel)
        /// <summary>Every clip Sfx needs. One-shots indexed by (int)SfxId, then by variant.</summary>
        public sealed class SfxBank
        {
            public AudioClip[][] OneShots;
            public AudioClip WheelGun, GunMotor, GunLoosen, GunTighten, GunTorque, Roll, Engine;
        }

        static void RenderAll(Func<Pcm>[] jobs, Pcm[] results)
        {
            try
            {
                System.Threading.Tasks.Parallel.For(0, jobs.Length, i => results[i] = jobs[i]());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BBB] parallel synth failed, rendering serially: " + e.Message);
            }
            for (int i = 0; i < jobs.Length; i++) if (results[i] == null) results[i] = jobs[i]();
        }

        /// <summary>
        /// Renders all one-shot variants and gun/roll/engine loops across worker threads,
        /// then creates the AudioClips. Must be called on the main thread.
        /// </summary>
        public static SfxBank BuildSfxBank()
        {
            var ids = (SfxId[])Enum.GetValues(typeof(SfxId));
            var jobs = new System.Collections.Generic.List<Func<Pcm>>
            {
                WheelGunLoopPcm, GunMotorLoopPcm, GunHammerLoosenLoopPcm, GunHammerTightenLoopPcm, GunTorqueLoopPcm, RollLoopPcm, EngineLoopPcm
            };
            const int loops = 7;
            foreach (var id in ids)
                for (int v = 0; v < VariantCount(id); v++) { var cid = id; int cv = v; jobs.Add(() => BuildPcm(cid, cv)); }
            var arr = jobs.ToArray();
            var res = new Pcm[arr.Length];
            RenderAll(arr, res);

            var bank = new SfxBank
            {
                WheelGun = res[0].ToClip(), GunMotor = res[1].ToClip(), GunLoosen = res[2].ToClip(), GunTighten = res[3].ToClip(),
                GunTorque = res[4].ToClip(), Roll = res[5].ToClip(), Engine = res[6].ToClip(),
                OneShots = new AudioClip[ids.Length][]
            };
            int k = loops;
            foreach (var id in ids)
            {
                var c = new AudioClip[VariantCount(id)];
                for (int v = 0; v < c.Length; v++) c[v] = res[k++].ToClip();
                bank.OneShots[(int)id] = c;
            }
            return bank;
        }

        /// <summary>
        /// Renders the ambience on a worker thread: [room tone, F1 engine loop, tink 0..2].
        /// Turn the results into clips with Pcm.ToClip() on the main thread once completed.
        /// </summary>
        public static System.Threading.Tasks.Task<Pcm[]> RenderAmbientAsync()
        {
            return System.Threading.Tasks.Task.Run(() =>
            {
                var jobs = new Func<Pcm>[] { RoomToneLoopPcm, F1EngineLoopPcm, () => DistantTinkPcm(0), () => DistantTinkPcm(1), () => DistantTinkPcm(2) };
                var res = new Pcm[jobs.Length];
                RenderAll(jobs, res);
                return res;
            });
        }

        // ================================================================ impacts
        /// <summary>Heavy tyre landing on concrete: body thump, cavity boom, rubber slap, tiny re-bounce.</summary>
        static Pcm RubberThudPcm(int variant)
        {
            var r = new Rng(Seed(1, variant));
            float f0 = r.R(56f, 70f), drop = r.R(22f, 34f), cav = r.R(150f, 205f);
            float bt = r.R(0.075f, 0.11f), ba = r.R(0.12f, 0.3f);
            var slap = new LP(r.R(480f, 760f), LoRate); var grit = new HP(2200f, LoRate);
            double ph = 0, ph2 = 0;
            return OneShot("rubber_thud_" + variant, LoRate, 0.6f, 0.92f, 1700f, (t, u) =>
            {
                ph += (f0 + drop * Mathf.Exp(-t / 0.035f)) / LoRate;
                ph2 += (f0 * 1.35f) / LoRate;
                float n = r.N();
                float s = slap.Do(n), g = grit.Do(n);
                float body = Mathf.Sin(TwoPi * (float)(ph % 1.0)) * Env(t, 0.0025f, 0.11f);
                float cavity = Mathf.Sin(TwoPi * cav * t) * Env(t, 0.001f, 0.045f) * 0.35f;
                float hit = s * Env(t, 0.0008f, 0.02f) * 3.2f + g * Env(t, 0.0003f, 0.005f) * 0.25f;
                float re = Mathf.Sin(TwoPi * (float)(ph2 % 1.0)) * EnvAt(t, bt, 0.002f, 0.05f) * ba
                         + s * EnvAt(t, bt, 0.001f, 0.012f) * ba * 2.4f;
                return body + cavity + hit + re;
            }, 1.6f);
        }

        /// <summary>Lighter tyre bounce.</summary>
        static Pcm RubberBouncePcm(int variant)
        {
            var r = new Rng(Seed(2, variant));
            float f0 = r.R(92f, 118f), cav = r.R(210f, 265f);
            var slap = new LP(r.R(850f, 1250f), LoRate);
            double ph = 0;
            return OneShot("rubber_bounce_" + variant, LoRate, 0.34f, 0.72f, 2600f, (t, u) =>
            {
                ph += (f0 + 30f * Mathf.Exp(-t / 0.03f)) / LoRate;
                float body = Mathf.Sin(TwoPi * (float)(ph % 1.0)) * Env(t, 0.002f, 0.06f);
                float cavity = Mathf.Sin(TwoPi * cav * t) * Env(t, 0.001f, 0.03f) * 0.3f;
                return body + cavity + slap.Do(r.N()) * Env(t, 0.0008f, 0.013f) * 2.6f;
            }, 1.4f);
        }

        /// <summary>Generic steel part clank (inharmonic modes + strike noise + low body).</summary>
        static Pcm MetalClankPcm(int variant)
        {
            var r = new Rng(Seed(3, variant));
            float fb = r.R(380f, 540f);
            var m = new Modal(Rate,
                new[] { fb, fb * r.R(1.5f, 1.9f), fb * 2.76f, fb * r.R(3.6f, 4.4f), fb * 5.40f, fb * 8.93f },
                new[] { 0.26f, 0.15f, 0.17f, 0.1f, 0.08f, 0.05f },
                new[] { 0.5f, 0.35f, 0.45f, 0.3f, 0.3f, 0.2f });
            m.Strike(1f);
            var hp = new HP(1600f);
            float body = r.R(120f, 160f);
            return OneShot("metal_clank_" + variant, Rate, 0.75f, 0.58f, 9000f, (t, u) =>
                m.Next() + hp.Do(r.N()) * Env(t, 0.0003f, 0.004f) * 0.9f
                + Mathf.Sin(TwoPi * body * t) * Env(t, 0.001f, 0.03f) * 0.45f, 1.3f);
        }

        /// <summary>Crisp mechanical click (nut seating, jack latch).</summary>
        static Pcm SnapPcm(int variant)
        {
            var r = new Rng(Seed(4, variant));
            float k = r.R(0.9f, 1.12f);
            var m = new Modal(Rate, new[] { 2100f * k, 3350f * k, 5200f * k }, new[] { 0.03f, 0.018f, 0.01f }, new[] { 0.5f, 0.4f, 0.3f });
            m.Strike(1f);
            var hp = new HP(1500f);
            float body = r.R(480f, 560f);
            return OneShot("snap_" + variant, Rate, 0.2f, 0.62f, 11000f, (t, u) =>
                hp.Do(r.N()) * Env(t, 0.0004f, 0.0025f) * 1.2f + m.Next() * 0.8f
                + Mathf.Sin(TwoPi * body * t) * Env(t, 0.001f, 0.025f) * 0.5f, 1.4f);
        }

        /// <summary>Pneumatic burst whose band sinks as pressure drops.</summary>
        static Pcm AirHissPcm(int variant)
        {
            var r = new Rng(Seed(5, variant));
            float hi = r.R(4800f, 6200f), lo = r.R(2200f, 3000f), dec = r.R(0.25f, 0.36f);
            var bp = new SVF(hi, 0.9f); var hp = new HP(3000f); var flut = new LP(35f);
            return OneShot("air_hiss_" + variant, Rate, 0.9f, 0.46f, 5000f, (t, u) =>
            {
                bp.Set(Mathf.Lerp(hi, lo, Smooth01(t / 0.6f)));
                float n = r.N();
                float a = Env(t, 0.012f, dec) * (1f + flut.Do(r.N()) * 3f);
                return (bp.BP(n) * 0.85f + hp.Do(n) * 0.2f) * a;
            });
        }

        /// <summary>Floor-jack pump stroke: ratchet clicks, hydraulic squeeze/groan, piston knock.</summary>
        static Pcm PumpStrokePcm(int variant)
        {
            var r = new Rng(Seed(6, variant));
            float k = r.R(0.92f, 1.08f);
            var ratchet = new Modal(Rate, new[] { 2400f * k, 3700f * k, 5600f * k }, new[] { 0.012f, 0.008f, 0.005f }, new[] { 0.5f, 0.35f, 0.25f });
            var knockM = new Modal(Rate, new[] { 620f * k, 1480f * k, 2350f * k }, new[] { 0.05f, 0.03f, 0.018f }, new[] { 0.5f, 0.3f, 0.2f });
            float[] clicks = { 0f, r.R(0.022f, 0.03f), r.R(0.047f, 0.06f) };
            float[] clickA = { 1f, 0.75f, 0.5f };
            int ci = 0;
            float knockT = r.R(.16f, .18f); bool knocked = false;
            var hp = new HP(2000f); var bp = new SVF(350f, 0.7f); var grLp = new LP(500f);
            float groan = r.R(80f, 95f);
            double gph = 0;
            return OneShot("pump_" + variant, Rate, 0.32f, 0.66f, 7000f, (t, u) =>
            {
                while (ci < clicks.Length && t >= clicks[ci]) { ratchet.Strike(clickA[ci]); ci++; }
                if (!knocked && t >= knockT) { knockM.Strike(1f); knocked = true; }
                float n = r.N();
                float hpn = hp.Do(n);
                float click = 0f;
                for (int j = 0; j < clicks.Length; j++) click += hpn * EnvAt(t, clicks[j], 0.0002f, 0.0012f) * clickA[j];
                float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 0.03f) / (knockT - 0.03f)));
                bp.Set(330f + 300f * Mathf.Clamp01(t / knockT));
                float squeeze = bp.BP(n) * s * 0.55f;
                gph += groan * (1f + 0.25f * Mathf.Clamp01(t / knockT)) / Rate;
                float gp = TwoPi * (float)(gph % 1.0);
                float grn = grLp.Do(Mathf.Sin(gp) + 0.5f * Mathf.Sin(2 * gp) + 0.33f * Mathf.Sin(3 * gp)) * s * 0.22f;
                float knock = Mathf.Sin(TwoPi * 150f * k * t) * EnvAt(t, knockT, 0.0015f, 0.045f) * 0.8f;
                return ratchet.Next() * 0.7f + click * 0.6f + squeeze + grn + knock + knockM.Next() * 0.35f;
            }, 1.3f);
        }

        // Two catches load the foil. Release begins with both catches and ends
        // with a muted knock. Fitting reverses that sequence.
        static Pcm WingPcm(SfxId id, int variant)
        {
            var r = new Rng(Seed(31 + (int)id, variant));
            bool drop = id == SfxId.WingDrop, release = id == SfxId.WingRelease;
            float k = r.R(.94f, 1.06f) * (drop ? .81f : 1f);
            var panel = new Modal(LoRate, new[] { 112f * k, 225f * k, 443f * k, 760f * k },
                new[] { .077f, .093f, .049f, .037f }, new[] { .62f, .38f, .3f, .2f });
            var clip = new Modal(LoRate, new[] { 971f * k, 2210f * k, 3650f * k },
                new[] { .034f, .022f, .012f }, new[] { .45f, .33f, .23f });
            float first = release ? 0f : .033f, second = first + r.R(.028f, .042f);
            float contact = release ? second + .025f : 0f;
            var scrape = new LP(920f, LoRate);
            bool touched = false, latchL = false, latchR = false;
            return OneShot(id + "_" + variant, LoRate, .42f, .77f, 6800f, (t, u) =>
            {
                if (!touched && t >= contact) { panel.Strike(release ? .6f : 1f); touched = true; }
                if (!latchL && t >= first) { clip.Strike(drop ? .13f : .9f); latchL = true; }
                if (!latchR && t >= second)
                {
                    if (drop) panel.Strike(.37f);
                    else clip.Strike(release ? .5f : 1.25f);
                    latchR = true;
                }
                float rub = scrape.Do(r.N()) * EnvAt(t, contact, .001f, drop ? .025f : .014f);
                return panel.Next() + clip.Next() + rub * 2.1f;
            }, 1.3f);
        }

        // The inlet coupling clicks into place. Closing the valve vents pressure.
        static Pcm CouplingPcm(SfxId id, int variant)
        {
            var r = new Rng(Seed(41, variant));
            bool opening = id == SfxId.FuelCouple;
            float k = r.R(.96f, 1.06f) * (opening ? 1.1f : .83f);
            var collar = new Modal(LoRate, new[] { 295f * k, 745f * k, 2080f * k },
                new[] { .05f, .026f, .012f }, new[] { .6f, .5f, .34f });
            collar.Strike(opening ? .53f : 1f);
            var vent = new SVF(opening ? 1420f : 2110f, .95f, LoRate);
            bool latched = false;
            return OneShot(id + "_" + variant, LoRate, .29f, .75f, 6200f, (t, u) =>
            {
                if (opening && !latched && t >= .041f) { collar.Strike(1f); latched = true; }
                float air = vent.BP(r.N()) * EnvAt(t, .006f, .009f, opening ? .022f : .058f);
                return collar.Next() + air * (opening ? .35f : .66f);
            }, 1.3f);
        }

        static Pcm FuelFlowPcm(int variant)
        {
            var r = new Rng(Seed(42, variant));
            var flow = new LP(600f, LoRate);
            var resonator = new SVF(r.R(270f, 390f), .48f, LoRate);
            float bubble = r.R(.06f, .12f), pitch = r.R(130f, 185f);
            return OneShot("fuel_flow_" + variant, LoRate, .43f, .57f, 3000f, (t, u) =>
            {
                float n = flow.Do(r.N());
                float pulse = t - bubble;
                float gulp = Mathf.Sin(TwoPi * pulse * (pitch + pulse * 450f)) * Env(pulse, .008f, .042f);
                float env = Smooth01(t / .045f) * Smooth01((.43f - t) / .098f);
                return env * (n + resonator.BP(n) * .68f + gulp * .34f);
            });
        }

        static Pcm HornPcm()
        {
            var lp = new LP(3800f, LoRate);
            return OneShot("horn", LoRate, 0.5f, 0.42f, 0f, (t, u) =>
            {
                float sq = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 420 * t)) * 0.3f + Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 528 * t)) * 0.25f;
                return lp.Do(sq) * Mathf.Clamp01(t * 60) * Mathf.Clamp01((0.5f - t) * 30);
            });
        }

        /// <summary>Boot on concrete: heel thump + scuff.</summary>
        static Pcm FootstepPcm(int variant)
        {
            var r = new Rng(Seed(8, variant));
            var lp = new LP(r.R(1100f, 1800f), LoRate); var hp = new HP(120f, LoRate); var grit = new HP(3200f, LoRate);
            float heel = r.R(85f, 120f), scuff = r.R(0.01f, 0.025f);
            return OneShot("step_" + variant, LoRate, 0.18f, 0.5f, 4000f, (t, u) =>
            {
                float n = r.N();
                return Mathf.Sin(TwoPi * heel * t) * Env(t, 0.002f, 0.018f) * 0.7f
                     + hp.Do(lp.Do(n)) * (Env(t, 0.002f, 0.028f) + EnvAt(t, scuff, 0.01f, 0.03f) * 0.4f) * 1.6f
                     + grit.Do(n) * Env(t, 0.0005f, 0.006f) * 0.15f;
            });
        }

        static Pcm UiTickPcm()
        {
            return OneShot("ui_tick", Rate, 0.08f, 0.4f, 0f, (t, u) =>
                (Mathf.Sin(TwoPi * 1650 * t) + 0.2f * Mathf.Sin(TwoPi * 3300 * t)) * Env(t, 0.001f, 0.02f));
        }

        static Pcm SuccessPcm()
        {
            return OneShot("success", Rate, 0.6f, 0.45f, 0f, (t, u) =>
            {
                float a = Mathf.Sin(TwoPi * 880 * t) * EnvAt(t, 0f, 0.003f, 0.12f) * (t < 0.12f ? 1f : Mathf.Exp(-(t - 0.12f) / 0.02f));
                float b = (Mathf.Sin(TwoPi * 1320 * t) + 0.25f * Mathf.Sin(TwoPi * 2640 * t)) * EnvAt(t, 0.12f, 0.003f, 0.14f);
                return a + b;
            });
        }

        /// <summary>Air swept by a moving object.</summary>
        static Pcm WhooshPcm(int variant)
        {
            var r = new Rng(Seed(11, variant));
            float c0 = r.R(350f, 500f), c1 = r.R(1200f, 1700f);
            var bp = new SVF(c0, 0.8f, LoRate); var hp = new HP(250f, LoRate);
            return OneShot("whoosh_" + variant, LoRate, 0.5f, 0.55f, 3500f, (t, u) =>
            {
                float shape = Mathf.Sin(Mathf.PI * u);
                bp.Set(Mathf.Lerp(c0, c1, shape));
                return hp.Do(bp.BP(r.N())) * shape * shape;
            });
        }

        // ================================================================ new pit-stop events
        /// <summary>Nut breaks free: sharp thread click, then a lower clunk as it drops into the socket.</summary>
        static Pcm NutLoosenedPcm(int variant)
        {
            var r = new Rng(Seed(12, variant));
            float k = r.R(0.93f, 1.08f), d1 = r.R(0.035f, 0.06f), d2 = d1 + r.R(0.045f, 0.07f);
            var click = new Modal(Rate, new[] { 2900f * k, 4400f * k, 6100f * k }, new[] { 0.012f, 0.009f, 0.006f }, new[] { 0.5f, 0.4f, 0.3f });
            var clunk = new Modal(Rate, new[] { 780f * k, 1240f * k, 2050f * k, 3300f * k }, new[] { 0.085f, 0.06f, 0.04f, 0.025f }, new[] { 0.55f, 0.45f, 0.3f, 0.2f });
            click.Strike(1f);
            bool c1 = false, c2 = false;
            var hp = new HP(1800f);
            float body = r.R(210f, 260f);
            return OneShot("nut_loosened_" + variant, Rate, 0.36f, 0.7f, 10000f, (t, u) =>
            {
                if (!c1 && t >= d1) { clunk.Strike(1f); c1 = true; }
                if (!c2 && t >= d2) { clunk.Strike(0.22f); c2 = true; }
                float n = hp.Do(r.N());
                return click.Next() * 0.8f + n * (Env(t, 0.0002f, 0.0015f) * 1.1f + EnvAt(t, d1, 0.0003f, 0.003f) * 0.6f)
                     + clunk.Next() + Mathf.Sin(TwoPi * body * (t - d1)) * EnvAt(t, d1, 0.001f, 0.035f) * 0.7f;
            }, 1.4f);
        }

        /// <summary>Nut torqued home: firm double clack + short air puff from the gun.</summary>
        static Pcm NutTightenedPcm(int variant)
        {
            var r = new Rng(Seed(13, variant));
            float k = r.R(0.94f, 1.06f), d2 = r.R(0.06f, 0.085f), puffT = d2 + r.R(0.015f, 0.03f);
            var m = new Modal(Rate, new[] { 1500f * k, 2350f * k, 3900f * k, 5300f * k }, new[] { 0.028f, 0.02f, 0.014f, 0.009f }, new[] { 0.55f, 0.45f, 0.35f, 0.2f });
            var m2 = new Modal(Rate, new[] { 1590f * k, 2490f * k, 4130f * k, 5600f * k }, new[] { 0.035f, 0.024f, 0.016f, 0.01f }, new[] { 0.55f, 0.45f, 0.35f, 0.2f });
            m.Strike(0.7f);
            bool hit2 = false;
            var hp = new HP(2000f); var puff = new SVF(r.R(2600f, 3400f), 0.9f);
            return OneShot("nut_tightened_" + variant, Rate, 0.5f, 0.74f, 9000f, (t, u) =>
            {
                if (!hit2 && t >= d2) { m2.Strike(1f); hit2 = true; }
                float n = r.N();
                float h = hp.Do(n);
                float clacks = m.Next() + m2.Next()
                    + h * (Env(t, 0.0002f, 0.002f) * 0.7f + EnvAt(t, d2, 0.0002f, 0.0025f) * 1.0f)
                    + Mathf.Sin(TwoPi * 300f * k * t) * (Env(t, 0.001f, 0.012f) * 0.5f + EnvAt(t, d2, 0.001f, 0.016f) * 0.75f);
                float air = puff.BP(n) * EnvAt(t, puffT, 0.008f, 0.06f) * 0.5f;
                return clacks + air;
            }, 1.5f);
        }

        /// <summary>Hydraulic release valve: tick, falling hiss and soft fluid gurgle (~0.8 s).</summary>
        static Pcm JackReleasePcm(int variant)
        {
            var r = new Rng(Seed(14, variant));
            var tick = new Modal(Rate, new[] { 1800f, 3100f, 4700f }, new[] { 0.012f, 0.008f, 0.005f }, new[] { 0.5f, 0.35f, 0.2f });
            tick.Strike(1f);
            float h0 = r.R(3000f, 3600f), h1 = r.R(1500f, 2000f);
            var hiss = new SVF(h0, 1.1f); var hp = new HP(2500f); var flut = new LP(12f); var flow = new LP(220f);
            int nb = 6 + (int)r.R(0f, 5f);
            var bT = new float[nb]; var bF = new float[nb]; var bD = new float[nb]; var bA = new float[nb];
            for (int i = 0; i < nb; i++)
            {
                bT[i] = r.R(0.08f, 0.68f); bF[i] = r.R(170f, 420f); bD[i] = r.R(0.022f, 0.04f); bA[i] = r.R(0.18f, 0.4f);
            }
            return OneShot("jack_release_" + variant, Rate, 0.85f, 0.55f, 6000f, (t, u) =>
            {
                float n = r.N();
                hiss.Set(Mathf.Lerp(h0, h1, Smooth01(t / 0.7f)));
                float env = Smooth01((t - 0.015f) / 0.04f) * (0.35f + 0.65f * Mathf.Exp(-(t - 0.05f) / 0.25f)) * Smooth01((0.84f - t) / 0.25f);
                float fl = 1f + flut.Do(r.N()) * 4f;
                float air = (hiss.BP(n) * 0.75f + hp.Do(n) * 0.2f) * env * fl;
                float gurgle = 0f;
                for (int i = 0; i < nb; i++)
                {
                    float tau = t - bT[i];
                    if (tau < 0f || tau > bD[i] * 5f) continue;
                    float f = bF[i] * (1f + 0.6f * tau / bD[i]); // bubbles rise in pitch
                    gurgle += Mathf.Sin(TwoPi * f * tau) * Env(tau, 0.002f, bD[i]) * bA[i];
                }
                float fluid = flow.Do(n) * env * 1.4f;
                return tick.Next() * 0.55f + air + gurgle * 0.6f + fluid;
            });
        }

        /// <summary>Tyre slides onto the hub and seats: scrape, rubber thump, rim-on-hub clunk.</summary>
        static Pcm TireSeatPcm(int variant)
        {
            var r = new Rng(Seed(15, variant));
            float ts = r.R(0.085f, 0.115f), k = r.R(0.92f, 1.08f);
            var rim = new Modal(Rate, new[] { 310f * k, 720f * k, 1450f * k, 2600f * k, 3900f * k },
                new[] { 0.09f, 0.07f, 0.05f, 0.03f, 0.018f }, new[] { 0.55f, 0.45f, 0.35f, 0.25f, 0.15f });
            bool seated = false;
            var scrape = new SVF(r.R(650f, 900f), 0.8f); var lp = new LP(900f); var hp = new HP(1800f);
            float f0 = r.R(72f, 88f);
            return OneShot("tire_seat_" + variant, Rate, 0.55f, 0.85f, 6000f, (t, u) =>
            {
                if (!seated && t >= ts) { rim.Strike(1f); seated = true; }
                float n = r.N();
                float slide = scrape.BP(n) * Smooth01(t / ts) * (t < ts ? 1f : Mathf.Exp(-(t - ts) / 0.01f)) * 0.35f;
                float thump = Mathf.Sin(TwoPi * f0 * (t - ts)) * EnvAt(t, ts, 0.002f, 0.07f)
                            + lp.Do(n) * EnvAt(t, ts, 0.001f, 0.015f) * 2.2f;
                float click = hp.Do(n) * EnvAt(t, ts, 0.0002f, 0.002f) * 0.5f;
                return slide + thump * 0.9f + rim.Next() * 0.7f + click;
            }, 1.4f);
        }

        /// <summary>Steel tool hitting concrete, with a couple of smaller rattling re-bounces.</summary>
        static Pcm ToolDropPcm(int variant)
        {
            var r = new Rng(Seed(16, variant));
            float fb = r.R(900f, 1300f);
            var m = new Modal(Rate, new[] { fb, fb * 2.4f, fb * 4.1f, fb * 5.9f, fb * r.R(1.4f, 1.7f) },
                new[] { 0.12f, 0.09f, 0.06f, 0.04f, 0.08f }, new[] { 0.5f, 0.4f, 0.3f, 0.2f, 0.3f });
            float t1 = r.R(0.09f, 0.14f), t2 = t1 + r.R(0.06f, 0.09f), t3 = t2 + r.R(0.04f, 0.06f);
            float[] hits = { 0f, t1, t2, t3 };
            float[] amps = { 1f, r.R(0.35f, 0.5f), r.R(0.15f, 0.25f), r.R(0.06f, 0.12f) };
            int hi = 0;
            var lp = new LP(300f); var hp = new HP(2000f);
            return OneShot("tool_drop_" + variant, Rate, 0.9f, 0.72f, 10000f, (t, u) =>
            {
                while (hi < hits.Length && t >= hits[hi]) { m.Strike(amps[hi]); hi++; }
                float n = r.N();
                float l = lp.Do(n), h = hp.Do(n);
                float thud = 0f, crack = 0f;
                for (int j = 0; j < hits.Length; j++)
                {
                    float e = EnvAt(t, hits[j], 0.0005f, 0.014f) * amps[j];
                    thud += e; crack += EnvAt(t, hits[j], 0.0002f, 0.003f) * amps[j];
                }
                return m.Next() * 0.75f + l * thud * 3f + h * crack * 0.8f;
            }, 1.5f);
        }

        // ================================================================ pneumatic wheel gun
        /// <summary>Trigger click + valve opening "pfft".</summary>
        static Pcm GunStartPcm(int variant)
        {
            var r = new Rng(Seed(17, variant));
            var trig = new Modal(Rate, new[] { 3000f, 4600f }, new[] { 0.006f, 0.004f }, new[] { 0.5f, 0.3f });
            trig.Strike(1f);
            var bp = new SVF(r.R(2200f, 2800f), 0.9f); var hp = new HP(1200f);
            return OneShot("gun_start_" + variant, Rate, 0.3f, 0.45f, 7000f, (t, u) =>
            {
                float n = r.N();
                bp.Set(2000f + 2500f * Smooth01(t / 0.08f));
                return trig.Next() * 0.4f + (bp.BP(n) * 0.8f + hp.Do(n) * 0.25f) * EnvAt(t, 0.004f, 0.006f, 0.06f);
            });
        }

        /// <summary>Hammer settles and the exhaust vents as the trigger is released.</summary>
        static Pcm GunStopPcm(int variant)
        {
            var r = new Rng(Seed(18, variant));
            var settle = new Modal(Rate, new[] { 900f, 1650f, 2700f }, new[] { 0.02f, 0.014f, 0.009f }, new[] { 0.5f, 0.35f, 0.2f });
            settle.Strike(1f);
            float h0 = r.R(3500f, 4200f);
            var bp = new SVF(h0, 1f); var hp = new HP(2500f);
            return OneShot("gun_stop_" + variant, Rate, 0.5f, 0.42f, 6500f, (t, u) =>
            {
                float n = r.N();
                bp.Set(Mathf.Lerp(h0, 1900f, Smooth01(t / 0.35f)));
                return settle.Next() * 0.35f + (bp.BP(n) * 0.75f + hp.Do(n) * 0.2f) * Env(t, 0.01f, 0.13f);
            });
        }

        /// <summary>Air-motor whine and exhaust only (free spin, no hammering). Pitch with rpm at runtime.</summary>
        static Pcm GunMotorLoopPcm() { var d = GunMotorData(1.0f); Level(d, 0.5f, 1f); return ToPcm("gun_motor", d, Rate); }

        static float[] GunMotorData(float loopSec)
        {
            var r = new Rng(Seed(19, 0));
            float fw = LoopHz(1180f, loopSec), fr = LoopHz(197f, loopSec), wob = LoopHz(7f, loopSec), fb = LoopHz(4300f, loopSec);
            var hp = new HP(1500f); var lp = new LP(9000f); var band = new SVF(fb, 0.6f);
            return LoopData(Rate, loopSec, 0.06f, (t, u) =>
            {
                float n = r.N();
                float whine = (Mathf.Sin(TwoPi * fw * t) + 0.45f * Mathf.Sin(TwoPi * 2 * fw * t) + 0.2f * Mathf.Sin(TwoPi * 3 * fw * t)
                              + 0.1f * Mathf.Sin(TwoPi * 5 * fw * t)) * (0.85f + 0.15f * Mathf.Sin(TwoPi * wob * t));
                float rotor = Mathf.Sin(TwoPi * fr * t) * 0.3f + Mathf.Sin(TwoPi * 2 * fr * t) * 0.12f;
                float air = lp.Do(hp.Do(n)) * 0.55f + band.BP(n) * 0.35f;
                return whine * 0.3f + rotor * 0.5f + air;
            }, false, 7500f);
        }

        /// <summary>Impact-hammer rattle (no motor). Seamless loop; layer over GunMotorLoop.</summary>
        static float[] HammerData(int salt, float loopSec, float hz, float bodyHz, float ringScale, float ringDecay, int burstLen, int burstGap)
        {
            var r = new Rng(Seed(salt, 0));
            float hitHz = LoopHz(hz, loopSec);
            int perLoop = Mathf.RoundToInt(hitHz * loopSec);
            float period = 1f / hitHz;
            var amp = new float[perLoop]; var jit = new float[perLoop];
            int cycle = burstLen + burstGap;
            for (int j = 0; j < perLoop; j++)
            {
                amp[j] = r.R(0.75f, 1f);
                jit[j] = r.R(0f, 0.0012f);
                if (burstGap > 0)
                {
                    int p = j % cycle;
                    amp[j] *= p < burstLen ? 0.65f + 0.35f * p / Mathf.Max(1, burstLen - 1) : 0f;
                }
            }
            var ring = new Modal(Rate,
                new[] { 1450f * ringScale, 2380f * ringScale, 3550f * ringScale, 4900f * ringScale, 760f * ringScale },
                new[] { 0.018f * ringDecay, 0.014f * ringDecay, 0.01f * ringDecay, 0.008f * ringDecay, 0.022f * ringDecay },
                new[] { 0.5f, 0.4f, 0.3f, 0.2f, 0.35f });
            var hp = new HP(1500f); var grit = new SVF(2600f * ringScale, 0.7f);
            int loopN = Mathf.RoundToInt(loopSec * Rate), fadeN = Mathf.RoundToInt(0.04f * Rate);
            var d = new float[loopN + fadeN];
            int next = 0; float nextT = jit[0], lastT = -1f, lastA = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                while (t >= nextT)
                {
                    float a = amp[next % perLoop];
                    if (a > 0f) { ring.Strike(a); lastT = nextT; lastA = a; }
                    next++;
                    nextT = next * period + jit[next % perLoop];
                }
                float n = r.N();
                float h = hp.Do(n), g = grit.BP(n);
                float tau = lastT < 0f ? 10f : t - lastT;
                float click = h * Mathf.Exp(-tau / 0.0012f) * lastA;
                float body = Mathf.Sin(TwoPi * bodyHz * tau) * Mathf.Exp(-tau / 0.009f) * lastA;
                float rattle = g * (Mathf.Exp(-tau / 0.006f) * 0.7f + 0.06f) * (burstGap > 0 ? lastA : 1f);
                d[i] = ring.Next() * 0.55f + click * 0.5f + body * 0.6f + rattle * 0.3f;
            }
            Darken(d, Rate, 8500f);
            RemoveDC(d, Rate);
            return LoopCrossfade(d, loopN, false);
        }

        /// <summary>Loosening: heavier, lower hammer at ~26 Hz.</summary>
        static Pcm GunHammerLoosenLoopPcm() { var d = HammerData(20, 1.5f, 26f, 170f, 1f, 1.15f, 0, 0); Level(d, 0.62f, 1.5f); return ToPcm("gun_hammer_loosen", d, Rate); }
        /// <summary>Tightening: brighter, faster hammer at ~32 Hz.</summary>
        static Pcm GunHammerTightenLoopPcm() { var d = HammerData(21, 1.5f, 32f, 230f, 1.18f, 0.85f, 0, 0); Level(d, 0.6f, 1.5f); return ToPcm("gun_hammer_tighten", d, Rate); }
        /// <summary>Final torque: high-pitched rattle in short bursts (~39 Hz, "brrt-brrt").</summary>
        static Pcm GunTorqueLoopPcm() { var d = HammerData(22, 1.2f, 39f, 290f, 1.42f, 0.7f, 6, 3); Level(d, 0.62f, 1.6f); return ToPcm("gun_torque", d, Rate); }

        /// <summary>Single combined loop (motor + loosening hammer) for the simple AttachLoop path.</summary>
        static Pcm WheelGunLoopPcm()
        {
            var m = GunMotorData(1.5f);
            var h = HammerData(23, 1.5f, 28f, 185f, 1.05f, 1f, 0, 0);
            Level(m, 1f, 1f); Level(h, 1f, 1.5f);
            int n = Mathf.Min(m.Length, h.Length);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = m[i] * 0.45f + h[i] * 0.8f;
            Level(d, 0.6f, 1.2f);
            return ToPcm("wheelgun", d, Rate);
        }

        // ================================================================ other loops
        static Pcm RollLoopPcm()
        {
            const float L = 1.2f;
            var r = new Rng(Seed(24, 0));
            var lp = new LP(260f, LoRate); var lp2 = new LP(1800f, LoRate);
            float tick = LoopHz(9f, L);
            return Loop("roll", LoRate, L, 0.08f, 0.36f, (t, u) =>
            {
                float n = r.N();
                float rumble = lp.Do(n) * 1.6f;
                float tk = Mathf.Pow(Mathf.Max(0, Mathf.Sin(TwoPi * tick * t)), 30) * lp2.Do(n) * 2f;
                return rumble + tk;
            }, true);
        }

        static Pcm EngineLoopPcm()
        {
            const float L = 2.0f;
            var r = new Rng(Seed(25, 0));
            var lp = new LP(900f, LoRate);
            float f = LoopHz(62f, L), half = f * 0.5f; // idle fundamental; pitch is raised with speed at runtime
            return Loop("engine", LoRate, L, 0.05f, 0.4f, (t, u) =>
            {
                float s = 0;
                for (int h = 1; h <= 7; h++) s += Mathf.Sin(TwoPi * f * h * t + h) / h;
                float grit = lp.Do(r.N()) * 0.3f;
                float pulse = 0.75f + 0.25f * Mathf.Sin(TwoPi * half * t);
                return s * 0.35f * pulse + grit;
            });
        }

        // ================================================================ ambience
        /// <summary>Garage room tone: air handling, mains hum, distant compressor chug. 8 s seamless loop.</summary>
        static Pcm RoomToneLoopPcm()
        {
            const float L = 8f;
            var r = new Rng(Seed(26, 0));
            var lp = new LP(650f, LoRate); var hp = new HP(55f, LoRate); var duct = new SVF(220f, 0.9f, LoRate);
            var comp = new LP(170f, LoRate); var compHp = new HP(30f, LoRate);
            float sw1 = LoopHz(0.125f, L), sw2 = LoopHz(0.375f, L), fan = LoopHz(23f, L);
            float h1 = LoopHz(50f, L), cp = LoopHz(16.5f, L), cpSlow = LoopHz(0.25f, L);
            return Loop("room_tone", LoRate, L, 0.5f, 0.5f, (t, u) =>
            {
                float n = r.N();
                float swell = 0.85f + 0.1f * Mathf.Sin(TwoPi * sw1 * t) + 0.05f * Mathf.Sin(TwoPi * sw2 * t + 1f);
                float hvac = (hp.Do(lp.Do(n)) * 1.6f + duct.BP(n) * 0.25f) * swell * (1f + 0.08f * Mathf.Sin(TwoPi * fan * t));
                float hum = Mathf.Sin(TwoPi * h1 * t) * 0.05f + Mathf.Sin(TwoPi * 2 * h1 * t) * 0.035f + Mathf.Sin(TwoPi * 3 * h1 * t) * 0.015f;
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(TwoPi * cp * t), 6f);
                float chug = compHp.Do(comp.Do(n * pulse * 3f + pulse * 0.5f)) * (0.8f + 0.2f * Mathf.Sin(TwoPi * cpSlow * t));
                return hvac + hum + chug * 0.55f;
            }, true, 1f, 1100f);
        }

        /// <summary>Small far-away metal tink (dropped washer, tool on a bench).</summary>
        static Pcm DistantTinkPcm(int variant)
        {
            var r = new Rng(Seed(27, variant));
            float fb = r.R(2300f, 3600f);
            var m = new Modal(Rate, new[] { fb, fb * 1.53f, fb * 2.21f, fb * 2.9f },
                new[] { r.R(0.12f, 0.25f), 0.08f, 0.05f, 0.03f }, new[] { 0.5f, 0.35f, 0.25f, 0.15f });
            m.Strike(1f);
            float second = r.R(0.07f, 0.16f); bool s2 = r.R(0f, 1f) > 0.4f, done = false;
            var hp = new HP(3000f);
            return OneShot("tink_" + variant, Rate, 0.45f, 0.5f, 12000f, (t, u) =>
            {
                if (s2 && !done && t >= second) { m.Strike(0.35f); done = true; }
                return m.Next() + hp.Do(r.N()) * Env(t, 0.0002f, 0.0015f) * 0.4f;
            });
        }

        /// <summary>
        /// High-revving hybrid V6 at ~8000 rpm (firing 402 Hz): crank harmonics with exhaust
        /// formants, combustion rasp and a faint turbo whistle. 0.5 s seamless loop;
        /// pitch it up to ~1.45 for 11-12k rpm and apply doppler at runtime.
        /// </summary>
        static Pcm F1EngineLoopPcm()
        {
            const float L = 0.5f;
            const int H = 60;
            var r = new Rng(Seed(28, 0));
            float crank = LoopHz(134f, L); // firing = 3 x crank for a 4-stroke V6
            int loopN = Mathf.RoundToInt(L * LoRate), fadeN = Mathf.RoundToInt(0.03f * LoRate);
            var d = new float[loopN + fadeN];
            // additive harmonics via phasor rotation (double for long-run stability)
            var c = new double[H]; var s = new double[H]; var re = new double[H]; var im = new double[H]; var a = new float[H];
            for (int k = 1; k <= H; k++)
            {
                float f = crank * k;
                double w = 2.0 * Math.PI * f / LoRate;
                c[k - 1] = Math.Cos(w); s[k - 1] = Math.Sin(w);
                double p = r.R(0f, TwoPi);
                re[k - 1] = Math.Cos(p); im[k - 1] = Math.Sin(p);
                float amp = 1f / Mathf.Pow(k, 0.7f);
                if (k % 3 == 0) amp *= 2.2f;               // firing order
                else if (k % 3 == 1 && k > 3) amp *= 0.7f;
                amp *= 1f + 1.2f * Mathf.Exp(-Mathf.Pow((f - 1200f) / 500f, 2f)) + 0.8f * Mathf.Exp(-Mathf.Pow((f - 3200f) / 900f, 2f));
                if (f > LoRate * 0.42f) amp = 0f;
                a[k - 1] = amp;
            }
            float firing = crank * 3f, whistle = LoopHz(7400f, L);
            var hp = new HP(800f, LoRate);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)LoRate;
                double sum = 0;
                for (int k = 0; k < H; k++)
                {
                    double x = re[k], y = im[k];
                    re[k] = x * c[k] - y * s[k];
                    im[k] = x * s[k] + y * c[k];
                    sum += im[k] * a[k];
                }
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(TwoPi * firing * t), 4f);
                float rasp = hp.Do(r.N()) * pulse;
                d[i] = (float)sum * 0.12f + rasp * 0.35f + Mathf.Sin(TwoPi * whistle * t) * 0.02f;
            }
            RemoveDC(d, LoRate);
            d = LoopCrossfade(d, loopN, false);
            Level(d, 0.6f, 1.4f);
            return ToPcm("f1_engine", d, LoRate);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor diagnostics: times the full startup synthesis and reports peak / loop-seam
        /// discontinuity per clip. If BBB_WAV_DIR is set, every clip is written there as WAV.
        /// </summary>
        public static void Benchmark()
        {
            string dir = Environment.GetEnvironmentVariable("BBB_WAV_DIR");
            var log = new System.Text.StringBuilder();
            // serial pass: per-clip cost, peak level and loop seam
            var ids = (SfxId[])Enum.GetValues(typeof(SfxId));
            var jobs = new System.Collections.Generic.List<Func<Pcm>>
            {
                WheelGunLoopPcm, GunMotorLoopPcm, GunHammerLoosenLoopPcm, GunHammerTightenLoopPcm, GunTorqueLoopPcm, RollLoopPcm, EngineLoopPcm,
                RoomToneLoopPcm, F1EngineLoopPcm, () => DistantTinkPcm(0), () => DistantTinkPcm(1), () => DistantTinkPcm(2)
            };
            foreach (var id in ids)
                for (int v = 0; v < VariantCount(id); v++) { var cid = id; int cv = v; jobs.Add(() => BuildPcm(cid, cv)); }
            double serial = 0;
            foreach (var job in jobs)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var p = job();
                double ms = sw.Elapsed.TotalMilliseconds; serial += ms;
                var d = p.Data;
                float pk = 0f, maxStep = 0f;
                for (int i = 0; i < d.Length; i++)
                {
                    pk = Mathf.Max(pk, Mathf.Abs(d[i]));
                    if (i > 0) maxStep = Mathf.Max(maxStep, Mathf.Abs(d[i] - d[i - 1]));
                }
                float seam = Mathf.Abs(d[d.Length - 1] - d[0]);
                log.AppendLine($"[BBB] clip {p.Name,-22} {d.Length / (float)p.Rate,5:0.00}s {ms,6:0.0} ms peak {pk:0.000} end {Mathf.Abs(d[d.Length - 1]):0.0000} seam {seam:0.0000} maxStep {maxStep:0.0000}");
                if (!string.IsNullOrEmpty(dir)) WriteWav(System.IO.Path.Combine(dir, p.Name + ".wav"), d, p.Rate);
            }
            log.AppendLine($"[BBB] serial render total {serial:0} ms over {jobs.Count} clips");
            Debug.Log(log.ToString());

            var sw2 = System.Diagnostics.Stopwatch.StartNew();
            BuildSfxBank();
            double sfxMs = sw2.Elapsed.TotalMilliseconds;
            sw2.Restart();
            var amb = RenderAmbientAsync().Result;
            foreach (var a in amb) a.ToClip();
            Debug.Log($"[BBB] parallel: Sfx bank {sfxMs:0} ms (main thread blocked), ambient {sw2.Elapsed.TotalMilliseconds:0} ms (background), cores {Environment.ProcessorCount}");
        }

        static void WriteWav(string path, float[] d, int rate)
        {
            using var fs = new System.IO.FileStream(path, System.IO.FileMode.Create);
            using var w = new System.IO.BinaryWriter(fs);
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + d.Length * 2);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(d.Length * 2);
            foreach (var v in d) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
        }
#endif
    }
}
