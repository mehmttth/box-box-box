using System;
using UnityEngine;

namespace BoxBoxBox
{
    // The microphone and codec. Tests replace it and never open a real device.
    internal interface IVoiceDevice
    {
        int Rate { get; }
        void Start();
        void Stop();
        /// <summary>Size of the next compressed block, 0 when none is ready, -1 once recording has ended.</summary>
        int Read(byte[] block);
        /// <summary>Bytes of 16-bit mono PCM, 0 when the block is not valid.</summary>
        int Decode(byte[] block, int size, byte[] pcm);
    }

    internal static class VoiceMix
    {
        internal const float Near = 2.5f, MinCutoff = 6f, MaxCutoff = 30f, DefaultCutoff = 14f;

        internal static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        // Full up to Near, silent from the cutoff on, without a step at either end.
        internal static float Level(float distance, float cutoff)
        {
            if (!(distance >= 0f) || !float.IsFinite(cutoff)) return 0f;
            float t = Mathf.InverseLerp(Near, Mathf.Clamp(cutoff, MinCutoff, MaxCutoff), distance);
            return 1f - t * t * (3f - 2f * t);
        }

        // The far ear keeps a quarter of the sound. Someone standing on top of
        // the listener stays centred instead of jumping between the ears.
        internal static Vector2 Gains(Vector3 place, float cutoff, float volume)
        {
            if (!Finite(place) || !float.IsFinite(volume)) return Vector2.zero;
            float level = Level(place.magnitude, cutoff) * Mathf.Clamp01(volume);
            float flat = new Vector2(place.x, place.z).magnitude;
            float side = flat > .001f ? place.x / flat * Mathf.Min(1f, flat) * .75f : 0f;
            return new Vector2(level * (1f - Mathf.Max(0f, side)), level * (1f + Mathf.Min(0f, side)));
        }

        internal static Vector3 Relative(PlayerMotor listener, PlayerMotor speaker) =>
            Quaternion.Inverse(listener.transform.rotation) * (speaker.head.position - listener.head.position);
    }

    // Host to guest:  'H', sequence, where the host stands for the guest, block.
    // Guest to host:  'G', sequence, block. The host never takes a position from outside.
    internal static class VoicePacket
    {
        internal const int MaxBlock = 4096;
        const int GuestHead = 3, HostHead = 15;
        internal const int MaxSize = HostHead + MaxBlock;

        internal static byte[] Write(ushort sequence, byte[] block, int size, Vector3? place)
        {
            int head = place.HasValue ? HostHead : GuestHead;
            var data = new byte[head + size];
            data[0] = (byte)(place.HasValue ? 'H' : 'G');
            BitConverter.TryWriteBytes(data.AsSpan(1), sequence);
            if (place.HasValue)
            {
                BitConverter.TryWriteBytes(data.AsSpan(3), place.Value.x);
                BitConverter.TryWriteBytes(data.AsSpan(7), place.Value.y);
                BitConverter.TryWriteBytes(data.AsSpan(11), place.Value.z);
            }
            Buffer.BlockCopy(block, 0, data, head, size);
            return data;
        }

        internal static bool TryRead(byte[] data, int size, bool fromHost, out ushort sequence, out Vector3 place, out int head)
        {
            sequence = 0;
            place = Vector3.zero;
            head = fromHost ? HostHead : GuestHead;
            if (data == null || size > data.Length || size <= head || size > head + MaxBlock ||
                data[0] != (fromHost ? 'H' : 'G')) return false;
            sequence = BitConverter.ToUInt16(data, 1);
            if (!fromHost) return true;
            place = new Vector3(BitConverter.ToSingle(data, 3), BitConverter.ToSingle(data, 7), BitConverter.ToSingle(data, 11));
            return VoiceMix.Finite(place) && place.sqrMagnitude <= 200f * 200f;
        }
    }

    // Short queue between the network and the audio thread. Playback starts with
    // a small lead, the oldest sound is dropped when too much piles up.
    internal sealed class VoiceBuffer
    {
        const int LeadMs = 100;
        internal const float Limit = .5f;
        readonly object _gate = new();
        readonly float[] _ring;
        readonly int _rate, _leadSamples;
        int _head, _count;
        double _phase;
        bool _playing;
        double _waitedMs;
        float _last;
        Vector2 _target, _gain;

        internal VoiceBuffer(int rate)
        {
            _rate = rate;
            // Keep the threshold integral: 0.1f * 16000 can exceed 1600 on Mono.
            _leadSamples = (LeadMs * rate + 999) / 1000;
            _ring = new float[Mathf.CeilToInt(rate * Limit)];
        }

        internal float Queued { get { lock (_gate) return _count / (float)_rate; } }
        internal Vector2 Gains
        {
            get { lock (_gate) return _target; }
            set { lock (_gate) _target = value; }
        }

        internal void Push(byte[] pcm, int size)
        {
            lock (_gate)
            {
                for (int i = 0; i + 1 < size; i += 2)
                {
                    if (_count == _ring.Length) { _head = (_head + 1) % _ring.Length; _count--; }
                    _ring[(_head + _count++) % _ring.Length] = (short)(pcm[i] | pcm[i + 1] << 8) / 32768f;
                }
            }
        }

        internal void Clear()
        {
            lock (_gate)
            {
                _head = _count = 0;
                _playing = false;
                _phase = 0;
                _waitedMs = 0;
                _last = 0f;
                _gain = _target = Vector2.zero;
            }
        }

        // Audio thread. Everything is counted in samples, so frame rate and
        // Time.timeScale have no effect.
        internal void Read(float[] data, int channels, int outputRate)
        {
            Array.Clear(data, 0, data.Length);
            if (channels < 1 || outputRate < 1) return;
            lock (_gate)
            {
                int frames = data.Length / channels;
                if (!_playing && _count > 0)
                {
                    // A word shorter than the lead still plays, one lead later.
                    _waitedMs += 1000d * frames / outputRate;
                    if (_count >= _leadSamples || _waitedMs >= LeadMs)
                    {
                        _playing = true;
                        _waitedMs = 0;
                        _phase = 0;
                        _gain = _target;
                    }
                }
                double step = _rate / (double)outputRate;
                float ease = 1f - Mathf.Exp(-1f / (.03f * outputRate));
                for (int f = 0; f < frames; f++)
                {
                    if (_playing && _count > 0)
                    {
                        float a = _ring[_head], b = _count > 1 ? _ring[(_head + 1) % _ring.Length] : a;
                        _last = a + (b - a) * (float)_phase;
                        _phase += step;
                        while (_phase >= 1 && _count > 0) { _phase--; _head = (_head + 1) % _ring.Length; _count--; }
                    }
                    else
                    {
                        // Ran dry: let the last sample die away without a click.
                        _playing = false;
                        _last = Mathf.Abs(_last) < .0001f ? 0f : _last * .99f;
                    }
                    _gain += (_target - _gain) * ease;
                    if (channels == 1) { data[f] = _last * (_gain.x + _gain.y) * .5f; continue; }
                    data[f * channels] = _last * _gain.x;
                    data[f * channels + 1] = _last * _gain.y;
                }
            }
        }
    }

    // Push-to-talk and playback for the one other mechanic in the room. Nothing
    // is written to disk. The owner says whether that mechanic is really there.
    internal sealed class VoiceLink
    {
        const int BytesPerSecond = 32 * 1024;
        const int BlocksPerTick = 8;
        readonly IVoiceDevice _device;
        readonly Func<byte[], bool> _send;
        readonly byte[] _block = new byte[64 * 1024];
        readonly byte[] _pcm;
        internal readonly VoiceBuffer Buffer;

        internal bool Enabled;  // microphone opt-in, independent of incoming mute
        internal float Volume = 1f, Cutoff = VoiceMix.DefaultCutoff;
        bool _muted, _open, _requested, _linked, _host, _hasSequence;
        float _heardAt = -9f, _budget = BytesPerSecond, _budgetAt;
        ushort _sent, _heard;
        Vector3 _other;

        internal bool Talking { get; private set; }
        internal bool Hearing(float now) => !_muted && now - _heardAt < .35f && Buffer.Gains.sqrMagnitude > 0;
        internal bool Muted
        {
            get => _muted;
            set
            {
                if (value && !_muted) { Buffer.Clear(); _heardAt = -9f; }
                _muted = value;
            }
        }

        internal VoiceLink(IVoiceDevice device, Func<byte[], bool> send)
        {
            _device = device;
            _send = send;
            _pcm = new byte[device.Rate * 2];
            Buffer = new VoiceBuffer(device.Rate);
        }

        // Closing, losing focus or switching peers always requires a fresh key
        // press. Steam may still produce samples after Stop. Discard all of them
        // up to NotRecording before starting another capture, even on quick taps.
        internal void StopTalking()
        {
            _requested = false;
            if (!Talking) return;
            Talking = false;
            _device.Stop();
        }

        // The host supplies both directions in the respective listener's space.
        // The guest never supplies either position.
        internal void Tick(bool linked, bool held, bool pressed, bool focused, bool covered,
            Vector3? localForPeer = null, Vector3? peerForLocal = null)
        {
            bool host = localForPeer.HasValue;
            if (host != peerForLocal.HasValue || (host &&
                (!VoiceMix.Finite(localForPeer.Value) || !VoiceMix.Finite(peerForLocal.Value)))) linked = false;
            if (_linked && (!linked || _host != host)) Reset();
            _linked = linked;
            _host = host;
            if (linked)
            {
                if (host) _other = peerForLocal.Value;
                ApplyMix();
            }

            if (!Enabled || !linked || !held || !focused || covered) StopTalking();
            else if (pressed) _requested = true;

            for (int i = 0; i < BlocksPerTick; i++)
            {
                if (!_open)
                {
                    if (!_requested) break;
                    _device.Start();
                    Talking = _open = true;
                }
                int size = _device.Read(_block);
                if (size < 0)
                {
                    if (Talking) StopTalking(); // Device unavailable. Don't retry while held.
                    _open = false;
                    continue;
                }
                if (size == 0) break;
                if (Talking && size <= VoicePacket.MaxBlock)
                    _send(VoicePacket.Write(unchecked(++_sent), _block, size, localForPeer));
            }
        }

        internal bool Hear(byte[] data, int size, float now)
        {
            if (!_linked || _muted || !float.IsFinite(now) ||
                !VoicePacket.TryRead(data, size, !_host, out var sequence, out var place, out int head)) return false;
            if (_hasSequence && unchecked((short)(sequence - _heard)) <= 0) return false;
            _budget = Mathf.Min(BytesPerSecond, _budget + Mathf.Max(0f, now - _budgetAt) * BytesPerSecond);
            _budgetAt = now;
            if (size > _budget) return false;
            _budget -= size;
            System.Buffer.BlockCopy(data, head, _block, 0, size - head);
            int decoded = _device.Decode(_block, size - head, _pcm);
            if (decoded < 2 || decoded > _pcm.Length || (decoded & 1) != 0) return false;
            _heard = sequence;
            _hasSequence = true;
            _heardAt = now;
            if (!_host) _other = place;
            ApplyMix();
            Buffer.Push(_pcm, decoded);
            return true;
        }

        void ApplyMix() => Buffer.Gains = VoiceMix.Gains(_other, Cutoff, _muted ? 0f : Volume);

        internal void Reset()
        {
            StopTalking();
            _linked = _hasSequence = false;
            _heardAt = -9f;
            _budget = BytesPerSecond;
            _budgetAt = 0f;
            _other = Vector3.zero;
            Buffer.Clear();
        }
    }
}
