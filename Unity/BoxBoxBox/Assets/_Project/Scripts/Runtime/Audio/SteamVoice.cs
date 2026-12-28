#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Steamworks;

namespace BoxBoxBox
{
    // Steam records, compresses and decodes. The game only passes blocks along.
    internal sealed class SteamMicrophone : IVoiceDevice
    {
        public int Rate { get; } = Mathf.Clamp(AudioSettings.outputSampleRate, 11025, 48000);

        public void Start()
        {
            if (Application.isBatchMode) throw new InvalidOperationException("Microphone disabled in batch mode.");
            SteamUser.StartVoiceRecording();
            SteamFriends.SetInGameVoiceSpeaking(SteamUser.GetSteamID(), true);
        }

        public void Stop()
        {
            SteamUser.StopVoiceRecording();
            SteamFriends.SetInGameVoiceSpeaking(SteamUser.GetSteamID(), false);
        }

        public int Read(byte[] block)
        {
            var state = SteamUser.GetVoice(true, block, (uint)block.Length, out uint size);
            if (state == EVoiceResult.k_EVoiceResultOK) return (int)size;
            return state == EVoiceResult.k_EVoiceResultNoData ? 0 : -1;
        }

        public int Decode(byte[] block, int size, byte[] pcm) =>
            SteamUser.DecompressVoice(block, (uint)size, pcm, (uint)pcm.Length, out uint written, (uint)Rate)
                == EVoiceResult.k_EVoiceResultOK ? (int)written : 0;
    }

    // The single source that plays the teammate. A silent loop keeps the filter
    // running and the filter replaces it. Level and panning are already in the
    // buffer, and the guest hears voice while its own scene is paused.
    internal sealed class VoiceSpeaker : MonoBehaviour
    {
        VoiceBuffer _buffer;
        AudioSource _source;
        AudioClip _carrier;
        volatile int _rate;

        internal static VoiceSpeaker Create(Transform parent, VoiceBuffer buffer)
        {
            var go = new GameObject("Teammate voice");
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.ignoreListenerPause = true;
            var speaker = go.AddComponent<VoiceSpeaker>();
            speaker._buffer = buffer;
            speaker._source = source;
            // A mono carrier would collapse our left and right filter gains.
            speaker._rate = AudioSettings.outputSampleRate;
            source.clip = speaker._carrier = AudioClip.Create("Voice carrier", 48000, 2, 48000, false);
            return speaker;
        }

        // Also restarts playback after the output device changes.
        void Update()
        {
            _rate = AudioSettings.outputSampleRate;
            if (!_source.isPlaying) _source.Play();
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (_buffer != null) _buffer.Read(data, channels, _rate);
        }

        void OnDestroy() { if (_carrier) Destroy(_carrier); }
    }

    internal static class VoicePrefs
    {
        // Game controls, F8, the keys GDD.md reserves (V, G), Steam's and Windows'
        // own keys, and right Alt, which also presses Ctrl on Turkish keyboards.
        static readonly Key[] Taken =
        {
            Key.W, Key.A, Key.S, Key.D, Key.LeftShift, Key.Space, Key.LeftCtrl, Key.C, Key.E, Key.Q, Key.R,
            Key.Escape, Key.F8, Key.V, Key.G, Key.Tab, Key.F12, Key.PrintScreen, Key.LeftAlt, Key.RightAlt,
            Key.LeftMeta, Key.RightMeta, Key.ContextMenu
        };

        internal static bool Allowed(Key key) => key > Key.None && key <= Key.OEM5 && Array.IndexOf(Taken, key) < 0;

        // Separate consent and binding. Existing duo users must explicitly
        // opt in before using the larger team channel.
        internal static bool CrewEnabled
        {
            get => PlayerPrefs.GetInt("pit.voice.crew", 0) == 1;
            set => PlayerPrefs.SetInt("pit.voice.crew", value ? 1 : 0);
        }
        static bool CrewAllowed(Key key) => Allowed(key) && key!=Key.B && key!=Key.F9 && key!=Key.F10 &&
            key!=Key.Enter && key!=Key.LeftArrow && key!=Key.RightArrow && key!=Key.UpArrow && key!=Key.DownArrow;
        internal static Key CrewTalkKey
        {
            get
            {
                var key=(Key)PlayerPrefs.GetInt("pit.voice.crew.key",(int)Key.T);
                return CrewAllowed(key)?key:Key.T;
            }
            set => PlayerPrefs.SetInt("pit.voice.crew.key",(int)value);
        }

        internal static bool Mic
        {
            get => PlayerPrefs.GetInt("pit.voice.mic", 0) == 1;
            set => PlayerPrefs.SetInt("pit.voice.mic", value ? 1 : 0);
        }
        internal static bool Muted
        {
            get => PlayerPrefs.GetInt("pit.voice.muted", 0) == 1;
            set => PlayerPrefs.SetInt("pit.voice.muted", value ? 1 : 0);
        }
        internal static float Volume
        {
            get => PlayerPrefs.GetFloat("pit.voice.volume", 1f);
            set => PlayerPrefs.SetFloat("pit.voice.volume", value);
        }
        internal static float Cutoff
        {
            get => PlayerPrefs.GetFloat("pit.voice.range", VoiceMix.DefaultCutoff);
            set => PlayerPrefs.SetFloat("pit.voice.range", value);
        }
        internal static Key TalkKey
        {
            get
            {
                var key = (Key)PlayerPrefs.GetInt("pit.voice.key", (int)Key.T);
                return Allowed(key) ? key : Key.T;
            }
            set => PlayerPrefs.SetInt("pit.voice.key", (int)value);
        }

        internal static string TalkLabel => Label(TalkKey);
        internal static string Label(Key key)
        {
            var name = Keyboard.current?[key].displayName;
            return string.IsNullOrEmpty(name) ? key.ToString() : name.ToUpperInvariant();
        }

        /// <summary>True once answered: a free key was pressed, or Escape kept the old one.</summary>
        internal static bool Bind(bool crew=false,bool swap=false)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || keyboard.escapeKey.wasPressedThisFrame) return true;
            foreach (var key in keyboard.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame || !Allowed(key.keyCode)) continue;
                if(crew && !CrewAllowed(key.keyCode)) continue;
                if(swap && ReservedTransferKey(key.keyCode)) continue;
                if(crew) CrewTalkKey=key.keyCode;
                else TalkKey = key.keyCode;
                return true;
            }
            return false;
        }

        static bool ReservedTransferKey(Key key) => key==Key.H || key==Key.Y;
        internal static Key TeamKey(bool swap) => swap && ReservedTransferKey(CrewTalkKey)?Key.T:CrewTalkKey;

        internal static void Apply(VoiceLink voice)
        {
            voice.Enabled = Mic;
            voice.Muted = Muted;
            voice.Volume = Volume;
            voice.Cutoff = Cutoff;
        }
    }
}
#endif
