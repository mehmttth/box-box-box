#if UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoxBoxBox
{
    // Runs inside the offline PitGarage test. Raw PCM replaces the Steam codec.
    // Neither real recording nor a native Steam session is used.
    internal static class VoiceChecks
    {
        sealed class Device : IVoiceDevice
        {
            public int Rate => 16000;
            public int Starts, Stops, Reads, Decodes;
            public int? DecodeResult;
            public readonly Queue<byte[]> Blocks = new();
            bool recording;
            public void Start() { recording = true; Starts++; }
            public void Stop() { recording = false; Stops++; }
            public int Read(byte[] buffer)
            {
                Reads++;
                if (Blocks.Count == 0) return recording ? 0 : -1;
                var data = Blocks.Dequeue();
                data.CopyTo(buffer, 0);
                return data.Length;
            }
            public int Decode(byte[] data, int size, byte[] pcm)
            {
                Decodes++;
                Array.Copy(data, pcm, size);
                return DecodeResult ?? size;
            }
        }

        static byte[] Pcm(int frames, short value = 16384)
        {
            var data = new byte[2 * frames];
            for (int i = 0; i < data.Length; i += 2)
            {
                data[i] = (byte)value;
                data[i+1] = (byte)(value >> 8);
            }
            return data;
        }
        static bool Near(float a, float b) => Mathf.Abs(a - b) < .0001f;

        internal static void Run(Action<bool,string> check, SteamPit pit, PitStopSession session, CSteamID peer)
        {
            Capture(check);
            Packets(check);
            Playback(check);
            Room(check, pit, session, peer);
        }

        static void Capture(Action<bool,string> check)
        {
            var mic = new Device();
            var sent = new List<byte[]>();
            var voice = new VoiceLink(mic, b => { sent.Add(b); return true; });
            void Tick(bool down, bool fresh = false, bool connected = true, bool focus = true, bool overlay = false) =>
                voice.Tick(connected,down,fresh,focus,overlay);

            Tick(true,true);
            check(!voice.Enabled && mic.Starts == 0 && !voice.Talking &&
                VoicePrefs.Mic == (PlayerPrefs.GetInt("pit.voice.mic",0) == 1), "mic opt-in, silent by default");
            check(VoicePrefs.Allowed(Key.T) && !VoicePrefs.Allowed(Key.F8) && !VoicePrefs.Allowed(Key.E)
                && !VoicePrefs.Allowed(Key.Tab) && !VoicePrefs.Allowed(Key.None), "PTT key excludes game and overlay controls");
            voice.Enabled = true;
            Tick(true);
            Tick(true,true,false);
            Tick(true);
            check(mic.Starts == 0, "enabling or joining on held PTT cannot record");
            mic.Blocks.Enqueue(Pcm(2));
            Tick(true,true);
            Tick(true);
            check(voice.Talking && mic.Starts==1 && sent.Count==1 && sent[0][0]=='G', "one capture per press, guest sends G");

            // The last Steam blocks can outlive Stop, even across a fast re-press.
            for(int i=0; i<18; i++) mic.Blocks.Enqueue(Pcm(1,7));
            int before = mic.Reads;
            Tick(false);
            check(!voice.Talking && mic.Stops==1 && sent.Count==1 && mic.Reads-before==8, "release discards tail with bounded work");
            Tick(true,true);
            check(!voice.Talking && sent.Count==1 && mic.Starts==1, "new press waits for old capture to drain");
            Tick(true);
            check(voice.Talking && mic.Starts==2 && sent.Count==1 && mic.Blocks.Count==0, "fresh capture after drain, no stale audio");
            mic.Blocks.Enqueue(Pcm(1));
            Tick(true,false,true,false);
            Tick(true);
            check(!voice.Talking && sent.Count==1 && mic.Stops==2, "focus loss and held refocus do not transmit");
            Tick(true,true);
            Tick(true,false,true,true,true);
            Tick(true,true,true,true,true);
            Tick(true);
            check(!voice.Talking && mic.Stops==3 && mic.Starts==3, "overlay consumes press and cancels recording");
            Tick(true,true);
            voice.Enabled = false;
            Tick(true);
            voice.Enabled = true;
            Tick(true);
            check(!voice.Talking && mic.Stops==4 && mic.Starts==4, "opt-out stops immediately and does not resume");
            Tick(true,true);
            Tick(true,false,false);
            Tick(true);
            check(!voice.Talking && mic.Stops==5 && mic.Starts==5, "network loss cancels PTT until pressed again");
            mic.Blocks.Enqueue(new byte[VoicePacket.MaxBlock+1]);
            mic.Blocks.Enqueue(Pcm(1));
            Tick(true,true);
            check(sent.Count==2 && sent[1].Length==5, "oversized local block dropped, next block intact");
            voice.Reset();
            check(mic.Stops==6 && !voice.Talking, "leave closes active mic once");
        }

        static void Packets(Action<bool,string> check)
        {
            var mic = new Device();
            var voice = new VoiceLink(mic,_ => true);
            var chunk = Pcm(1600);
            byte[] Host(ushort n, Vector3 point) => VoicePacket.Write(n,chunk,chunk.Length,point);
            byte[] Guest(ushort n) => VoicePacket.Write(n,chunk,chunk.Length,null);
            bool Hear(byte[] b, float now=1) => voice.Hear(b,b.Length,now);
            var packet = Host(65535,Vector3.right);
            check(!Hear(packet) && mic.Decodes==0, "unlinked packet ignored");
            voice.Tick(true,false,false,true,false);
            check(!voice.Hear(null,1,1) && !voice.Hear(packet,-1,1) && !voice.Hear(packet,15,1)
                && !voice.Hear(packet,packet.Length+1,1) && !Hear(new byte[VoicePacket.MaxSize+1])
                && !Hear(new byte[16]) && !Hear(Guest(1)), "guest rejects malformed and wrong-direction packets");
            check(!Hear(Host(1,new Vector3(float.NaN,0,0))) && !Hear(Host(1,Vector3.one*float.MaxValue))
                && !Hear(Host(1,Vector3.one*float.PositiveInfinity)) && mic.Decodes==0, "bad coordinates rejected before codec");
            mic.DecodeResult = 3;
            bool odd = Hear(packet);
            mic.DecodeResult = 0;
            bool empty = Hear(packet);
            mic.DecodeResult = 32002;
            bool excess = Hear(packet);
            mic.DecodeResult = null;
            check(!odd && !empty && !excess && !voice.Hearing(1) && voice.Buffer.Queued==0, "invalid PCM length never enters playback");
            check(Hear(packet) && voice.Hearing(1) && Near(voice.Buffer.Queued,.1f)
                && voice.Buffer.Gains.y > voice.Buffer.Gains.x, "H contains guest-relative host position and PCM");
            check(!Hear(packet) && !Hear(Host(65534,Vector3.left)) && Hear(Host(0,Vector3.left))
                && voice.Buffer.Gains.x > voice.Buffer.Gains.y, "sequence rejects old packets and wraps to zero");
            voice.Volume = .5f;
            voice.Tick(true,false,false,true,false);
            check(Near(voice.Buffer.Gains.x,.5f), "guest volume applies to queued speech");
            voice.Muted=true;
            int decoded = mic.Decodes;
            check(!Hear(Host(1,Vector3.zero)) && mic.Decodes==decoded && voice.Buffer.Queued==0
                && !voice.Hearing(1), "mute purges audio and rejects packets before decoding");
            voice.Reset();
            voice.Tick(true,false,false,true,false);
            check(voice.Muted && !Hear(packet), "friend mute survives rejoin");
            voice.Muted=false;
            voice.Volume=1;
            check(Hear(Host(1,Vector3.right*14)) && voice.Buffer.Gains==Vector2.zero && !voice.Hearing(1),
                "rejoin accepts sequence one, silent beyond hearing range");
            voice.Reset();
            voice.Tick(true,false,false,true,false,Vector3.right,Vector3.left);
            var g=Guest(1);
            check(!Hear(packet) && !voice.Hear(g,3,1) && !voice.Hear(g,2,1) && !Hear(new byte[4100])
                && Hear(g) && voice.Buffer.Gains.x > voice.Buffer.Gains.y, "host accepts G using local position only");
            int accepted=1;
            for(ushort n=2;n<=18;n++) if(Hear(Guest(n))) accepted++;
            check(accepted==10 && Near(voice.Buffer.Queued,.5f) && Hear(Guest(19),2), "byte budget throttles bursts, refills after one second");
            voice.Reset();
            voice.Tick(true,false,false,true,false,Vector3.right,Vector3.left);
            check(Hear(g) && voice.Buffer.Queued<.101f, "new peer inherits neither backlog nor exhausted budget");
        }

        static void Playback(Action<bool,string> check)
        {
            const float reach = VoiceMix.DefaultCutoff;
            float Level(float d) => VoiceMix.Level(d, reach);
            check(reach==14f && Level(0)==1 && Level(2.5f)==1 && Near(Level(8.25f),.5f)
                && Level(14)==0 && Level(20)==0, "near 2.5 m, smooth midpoint, silent at 14 m");
            bool smooth=true;
            for(int i=1;i<=1400;i++)
            {
                float diff=Level((i-1)*.01f)-Level(i*.01f);
                smooth &= diff>=-.000001f && diff<.0014f;
            }
            check(smooth && Level(2.51f)>.99999f && Level(13.99f)<.00001f, "continuous monotone falloff at both ends");
            Vector2 Gain(Vector3 p) => VoiceMix.Gains(p,reach,1);
            check(Gain(Vector3.forward)==Vector2.one && Gain(Vector3.zero)==Vector2.one
                && Gain(Vector3.right)==new Vector2(.25f,1) && Gain(Vector3.left)==new Vector2(1,.25f),
                "stereo left, centre and right");
            check(VoiceMix.Level(8,6)==0 && VoiceMix.Level(14,30)>0 &&
                Gain(Vector3.one*float.NaN)==Vector2.zero && VoiceMix.Gains(Vector3.zero,14,float.NaN)==Vector2.zero,
                "custom range and invalid mix inputs");
            foreach (int rate in new[] { 11025, 16000, 44100, 48000 })
            {
                var probe = new VoiceBuffer(rate) { Gains = Vector2.one };
                int lead = (rate+9)/10;
                var first = new float[2];
                probe.Push(Pcm(lead-1),2*(lead-1));
                probe.Read(first,2,rate);
                bool waiting = first[0]==0;
                probe.Push(Pcm(1),2);
                probe.Read(first,2,rate);
                check(waiting && Near(first[0],.5f), "exact 100 ms lead at "+rate+" Hz");
            }
            var b = new VoiceBuffer(16000) { Gains = new Vector2(1,.25f) };
            var pcm = Pcm(1600);
            pcm[0]=0; pcm[1]=128;
            b.Push(pcm,pcm.Length);
            var output = new float[9600];
            b.Read(output,2,48000);
            check(Near(output[0],-1f) && Near(output[1],-.25f) && Near(output[2],-.5f)
                && Near(output[4],0) && Near(output[6],.5f) && Near(output[7],.125f)
                && b.Queued<=1f/16000, "signed little endian PCM and stereo interpolation 16 to 48 kHz");
            b = new VoiceBuffer(48000) { Gains = Vector2.one };
            pcm = Pcm(4800,-16384);
            b.Push(pcm,pcm.Length);
            output = new float[1600];
            b.Read(output,1,16000);
            check(Near(output[0],-.5f) && Near(output[1599],-.5f) && b.Queued==0, "48 to 16 kHz downsample and mono fallback");
            b.Clear();
            b.Gains=Vector2.one;
            pcm=Pcm(240);
            b.Push(pcm,pcm.Length);
            output=new float[2400];
            b.Read(output,1,48000);
            bool waited=output[0]==0;
            b.Read(output,1,48000);
            check(waited && Near(output[0],.5f) && output[2399]==0, "short syllable starts after lead, underrun decays to silence");
            b.Clear();
            b.Gains=Vector2.one;
            b.Push(Pcm(24000,-16384),48000);
            b.Push(Pcm(24000),48000);
            b.Read(output,1,48000);
            check(Near(output[0],.5f) && Near(b.Queued,.45f), "half-second ring discards oldest samples");
            b.Gains=Vector2.zero;
            b.Read(output,1,48000);
            check(output[0]>.49f && output[2399]<.1f && output[2399]>0, "gain changes are smoothed on audio thread");
            b.Clear();
            b.Read(output,1,48000);
            check(Array.TrueForAll(output,x=>x==0), "mute/teardown clears samples, gain and fade");
        }

        static void Room(Action<bool,string> check, SteamPit pit, PitStopSession session, CSteamID peer)
        {
            var host = session.hands.motor;
            var guest = session.Guest.motor;
            host.Teleport(new Vector3(0,.04f,-2.5f),0);
            guest.Teleport(new Vector3(2,.04f,-2.5f),0);
            var mic = new Device();
            byte[] wire = null;
            pit.Voice = new VoiceLink(mic, b => { wire=b; return true; }) { Enabled=true };
            var receiver = new VoiceLink(new Device(),_=>false);
            receiver.Tick(true,false,false,true,false);
            pit.ApplyInput(new byte[18]);
            mic.Blocks.Enqueue(Pcm(1600));
            pit.TickVoice(true,true,true);
            check(SteamPit.Channel!=SteamPit.VoiceChannel && pit.Linked && wire!=null && wire[0]=='H'
                && receiver.Hear(wire,wire.Length,1) && receiver.Buffer.Gains.x > receiver.Buffer.Gains.y,
                "live scene host sends H in guest space on dedicated voice path");
            if (wire == null) return; // the send assertion above failed
            var packet=VoicePacket.Write(1,Pcm(1600),3200,null);
            check(!pit.AcceptVoice(CSteamID.Nil,packet,packet.Length) && !pit.AcceptVoice(peer,wire,wire.Length)
                && pit.AcceptVoice(peer,packet,packet.Length) && pit.Voice.Buffer.Gains.y>pit.Voice.Buffer.Gains.x,
                "host validates sender and direction, hears guest on right");
            var a=new float[4];
            var b=new float[4];
            receiver.Buffer.Read(a,2,16000);
            pit.Voice.Buffer.Read(b,2,16000);
            check(a[0]>a[1] && b[1]>b[0], "different host and guest playback without JPEG audio");
            host.Teleport(host.transform.position,180);
            pit.TickVoice(true,false,true);
            check(pit.Voice.Buffer.Gains.x>pit.Voice.Buffer.Gains.y,"listener rotation reverses stereo");
            pit.SetOverlay(true);
            pit.TickVoice(true,true,true);
            pit.SetOverlay(false);
            pit.TickVoice(true,false,true);
            check(!pit.Voice.Talking && mic.Stops==1,"Steam overlay stops live capture and prevents held restart");
            GameInput.I.Blocked=true;
            pit.TickVoice(true,true,true);
            GameInput.I.Blocked=false;
            check(!pit.Voice.Talking,"key binding/menu cannot start recording");
            pit.TickVoice(true,true,true);
            pit.EndPeer();
            check(!pit.Linked && !pit.Voice.Talking && mic.Stops==2 && pit.Voice.Buffer.Queued==0
                && !pit.AcceptVoice(peer,packet,packet.Length),"disconnect stops mic, flushes sound, rejects old sender");
            pit.ChangePeer(peer);
            pit.TickVoice(true,true,true);
            check(!pit.Linked && !pit.Voice.Talking,"lobby seat alone does not enable voice");
            pit.ApplyInput(new byte[18]);
            pit.TickVoice(true,false,true);
            check(pit.Linked && !pit.Voice.Talking && pit.AcceptVoice(peer,packet,packet.Length),
                "rejoin only after first valid input, held key stays silent");
            pit.EndPeer();
            pit.Voice=null;
        }
    }
}
#endif
