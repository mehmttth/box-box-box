#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoxBoxBox
{
    public sealed partial class SteamPit
    {
        const string RadioKey="crew-radio-v1";
        CrewRadio radio;
        readonly VoiceLink[] listeners=new VoiceLink[4];
        readonly VoiceSpeaker[] outputs=new VoiceSpeaker[4];
        readonly string[] subscriptions=new string[4];
        float nextSubscriptions;
        bool receiving;

        void BeginCrewRadio()
        {
            radio=new CrewRadio(Crew,run);
            nextSubscriptions=0;
            PublishRadioPreference();
        }

        void PublishRadioPreference()
        {
            string vote=radio.Preference(VoicePrefs.CrewEnabled,VoicePrefs.Muted);
            if(subscriptions[run.Slot]==vote) return;
            subscriptions[run.Slot]=vote;
            if(!hosting) SteamMatchmaking.SetLobbyMemberData(lobby,RadioKey,vote);
        }

        void EndCrewRadio()
        {
            Voice?.Reset();
            if(!hosting && InRoom) SteamMatchmaking.SetLobbyMemberData(lobby,RadioKey,"-");
            radio=null;
            Array.Clear(subscriptions,0,subscriptions.Length);
            ClearCrewSpeakers();
        }

        void ClearCrewSpeakers()
        {
            receiving=false;
            for(int i=0;i<4;i++)
            {
                listeners[i]?.Reset();
                listeners[i]=null;
                if(outputs[i]) Destroy(outputs[i].gameObject);
                outputs[i]=null;
            }
        }

        void TickCrewRadio()
        {
            float now=Now;
            if(radio==null)
            {
                // Steam can still produce blocks after Stop. Discard before reuse.
                Voice?.Tick(false,false,false,false,true);
                return;
            }
            if(radio.Driver!=run.Roles.Driver)
            {
                EndCrewRadio();
                BeginCrewRadio();
            }
            PublishRadioPreference();
            if(hosting && now>=nextSubscriptions)
            {
                for(int i=1;i<4;i++)
                    subscriptions[i]=SteamMatchmaking.GetLobbyMemberData(lobby,new CSteamID(Crew.Member(i)),RadioKey);
                nextSubscriptions=now+.35f;
            }

            // Cockpit and dashboard intentionally block garage controls and
            // pause the garage. Only the authenticated race clock gates radio.
            bool enabledHere=VoicePrefs.CrewEnabled;
            bool active=radio.LocalActive(now,enabledHere,Application.isFocused,covered,
                GetComponent<PitMenu>()?.Visible!=false,Application.isBatchMode);
            receiving=active && !VoicePrefs.Muted;
            if(enabledHere && Voice==null) Voice=new VoiceLink(new SteamMicrophone(),SendCrewVoice);
            if(Voice!=null)
            {
                Voice.Enabled=enabledHere;
                var key=Keyboard.current?[VoicePrefs.TeamKey(SwapMode)];
                bool linked=active && radio.CanTransmit(now,subscriptions[1]);
                Voice.Tick(linked,key?.isPressed==true,key?.wasPressedThisFrame==true,Application.isFocused,covered);
            }
            for(int i=0;i<4;i++)
                if(listeners[i]!=null) TickListener(i,now);
            // A silent pilot can still relay authorized guest pairs. No local
            // decoder, speaker or microphone is required for forwarding.
            ReceiveCrewRadio(now);
        }

        void TickListener(int source,float now)
        {
            var link=listeners[source];
            link.Volume=VoicePrefs.Volume;
            link.Cutoff=VoicePrefs.Cutoff;
            bool audible=receiving && radio.Pair(source,run.Slot) && radio.Ready(source,now) &&
                (!hosting || radio.Subscribed(subscriptions[source],false));
            link.Tick(audible,false,false,true,false);
        }

        bool SendCrewVoice(byte[] block)
        {
            float now=Now;
            if(radio==null || !radio.Live(now) || !VoicePrefs.CrewEnabled) return false;
            return hosting ? RelayCrewVoice(0,block,now) :
                SendCrew(run.Pilot,CrewRadio.Channel,radio.Uplink(block,now),false);
        }

        bool RelayCrewVoice(int source,byte[] block,float now)
        {
            if(!hosting || !radio.Subscribed(subscriptions[source],false)) return false;
            bool sent=false;
            for(int target=0;target<4;target++)
            {
                if(!radio.Pair(source,target) || !radio.Subscribed(subscriptions[target],true)) continue;
                Vector3 place=Vector3.zero;
                if(radio.Spatial(source,target))
                {
                    var s=PitStopSession.I;
                    if(!crewService || !s || !s.hands || !s.Guest || !s.hands.motor || !s.Guest.motor) continue;
                    var first=s.hands.motor;
                    var second=s.Guest.motor;
                    if(!first.head || !second.head) continue;
                    place=target==run.Roles.First ? VoiceMix.Relative(first,second) : VoiceMix.Relative(second,first);
                }
                var frame=radio.Downlink(source,target,block,place.x,place.y,place.z,now);
                if(frame==null) continue;
                if(target==0)
                {
                    if(receiving) sent|=HearCrewVoice(source,CrewRadio.Unwrap(frame),now);
                }
                else sent|=SendCrew(Crew.Member(target),CrewRadio.Channel,frame,false);
            }
            return sent;
        }

        bool HearCrewVoice(int source,byte[] block,float now)
        {
            if(!receiving) return false;
            if(listeners[source]==null)
            {
                // One decoder queue and one sequence space per speaker. These
                // links never request capture, even while the local key is down.
                listeners[source]=new VoiceLink(new SteamMicrophone(),_=>false);
                TickListener(source,now);
            }
            var listener=listeners[source];
            if(!listener.Hear(block,block.Length,now)) return false;
            if(!outputs[source]) outputs[source]=VoiceSpeaker.Create(transform,listener.Buffer);
            return true;
        }

        void ReceiveCrewRadio(float now)
        {
            int count=SteamNetworkingMessages.ReceiveMessagesOnChannel(CrewRadio.Channel,inbox,inbox.Length);
            for(int i=0;i<count;i++)
            {
                try
                {
                    var msg=SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    if(!radio.Live(now) || msg.m_cbSize<18 || msg.m_cbSize>CrewRadio.MaxSize) continue;
                    ulong sender=msg.m_identityPeer.GetSteamID().m_SteamID;
                    if(hosting)
                    {
                        if(sender!=Crew.Member(1) && sender!=Crew.Member(2) && sender!=Crew.Member(3)) continue;
                    }
                    else if(sender!=run.Pilot || !receiving) continue;
                    var data=new byte[msg.m_cbSize];
                    Marshal.Copy(msg.m_pData,data,0,data.Length);
                    if(!radio.Receive(sender,data,now,out int source,out var block)) continue;
                    if(hosting) RelayCrewVoice(source,block,now);
                    else HearCrewVoice(source,block,now);
                }
                finally { SteamNetworkingMessage_t.Release(inbox[i]); }
            }
        }

        void DrawCrewRadio()
        {
            if(radio==null || Voice==null || !Voice.Enabled || !radio.Live(Now) || Event.current.type!=EventType.Repaint) return;
            string label=Voice.Talking?"KONUŞUYORSUN":!radio.CanTransmit(Now,subscriptions[1])?
                "MÜHENDİS DİNLEMİYOR":"BAS KONUŞ   ["+VoicePrefs.Label(VoicePrefs.TeamKey(SwapMode))+"]";
            if(VoicePrefs.Muted) label+="   ·   DİNLEME KAPALI";
            else for(int i=0;i<4;i++)
            {
                if(listeners[i]?.Hearing(Now)!=true) continue;
                int role=run.Roles.Role(i);
                label+=role==0?"   ·   PİLOT":role==1?"   ·   MÜHENDİS":"   ·   M"+(role-1);
            }
            GUI.Box(new Rect(12,Screen.height*.62f,294,28),label);
        }
    }
}
#endif
