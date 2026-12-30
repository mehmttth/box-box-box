#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Steamworks;
using UnityEngine;

namespace BoxBoxBox
{
    public sealed partial class SteamPit
    {
        const string CrewKey="crew-v1", MemberKey="member-v1";
        Callback<LobbyChatUpdate_t> crewChange;
        internal bool CrewMode { get; private set; }
        internal bool SwapMode { get; private set; }
        internal CrewSeats Crew { get; private set; }
        internal int CrewCount { get; private set; }
        internal int Capacity => CrewMode ? 4 : 2;
        string RoomProtocol => SwapMode ? "pit-crew-swap-02" : CrewMode ? "pit-crew-02" : Protocol;
        float nextCrewPoll;
        string lastPublished, openState;
        readonly string[] crewNames=new string[4];
        readonly ulong[] known=new ulong[4];
        internal string CrewName(int slot) => crewNames[slot]??"Boş koltuk";

        void OpenCrew(CSteamID owner)
        {
            localId=SteamUser.GetSteamID().m_SteamID;
            expectedHost=owner;
            Crew=new CrewSeats(owner.m_SteamID,localId);
            PublishCrew();
            PollCrew();
        }

        bool SetRoster(string value)
        {
            if(!SteamMatchmaking.SetLobbyData(lobby,CrewKey,value)) return false;
            lastPublished=value;
            return true;
        }

        void PublishCrew()
        {
            if(Crew==null || !InRoom) return;
            if(hosting)
            {
                if(!string.IsNullOrEmpty(Crew.Roster) && Crew.Roster!=lastPublished && !SetRoster(Crew.Roster))
                    Tell("Koltuklar gönderilemedi • Yeniden deneniyor");
                string available=!Playing && CrewCount<4?"1":"0";
                if(openState!=available && SteamMatchmaking.SetLobbyData(lobby,"open",available)) openState=available;
            }
            else if(!string.IsNullOrEmpty(Crew.LocalData) && Crew.LocalData!=lastPublished)
            {
                SteamMatchmaking.SetLobbyMemberData(lobby,MemberKey,Crew.LocalData);
                lastPublished=Crew.LocalData;
            }
        }

        static void CloseRoute(ulong id)
        {
            var route=new SteamNetworkingIdentity();
            route.SetSteamID(new CSteamID(id));
            SteamNetworkingMessages.CloseSessionWithUser(ref route);
        }

        void PollCrew()
        {
            if(Crew==null || !InRoom) return;
            nextCrewPoll=Now+.35f;
            int count=SteamMatchmaking.GetNumLobbyMembers(lobby);
            if(count<1 || count>4 || SteamMatchmaking.GetLobbyOwner(lobby)!=expectedHost ||
                (!hosting && !SteamFriends.HasFriend(expectedHost,EFriendFlags.k_EFriendFlagImmediate)))
            { Leave(); Tell("Oda sahibi ayrıldı veya bağlantı değişti"); return; }
            var members=new ulong[count];
            for(int i=0;i<count;i++)
            {
                var id=SteamMatchmaking.GetLobbyMemberByIndex(lobby,i);
                if(!id.IsValid()) return;
                if(hosting && id.m_SteamID!=localId && !SteamFriends.HasFriend(id,EFriendFlags.k_EFriendFlagImmediate))
                { Leave(); Tell("Yalnızca ev sahibinin Steam arkadaşları katılabilir"); return; }
                members[i]=id.m_SteamID;
            }
            CrewCount=count;
            bool ok=Crew.Poll(members,
                id=>SteamMatchmaking.GetLobbyMemberData(lobby,new CSteamID(id),MemberKey),
                hosting?null:SteamMatchmaking.GetLobbyData(lobby,CrewKey));
            for(int slot=0;slot<4;slot++)
            {
                ulong id=Crew.Member(slot);
                if(known[slot]==id) continue;
                if(hosting && known[slot]!=0 && known[slot]!=localId) CloseRoute(known[slot]);
                known[slot]=id;
                crewNames[slot]=id==0 ? null : id==localId ? selfName :
                    CleanName(SteamFriends.GetFriendPersonaName(new CSteamID(id)));
            }
            PublishCrew();
            if(!ok) Tell("Koltuklar eşitleniyor…");
            else if(!Playing) Tell(CanStart?"Takım hazır":count<4?"Takım arkadaşları bekleniyor":"Hazır onayları bekleniyor");
        }

        internal void CycleCrewWeather()
        {
            if(hosting && InRoom && Crew!=null && Crew.SelectWeather((RaceWeather)(((int)Crew.Weather+1)%3)))
                PublishCrew();
        }

        void StartCrew()
        {
            PollCrew();
            if(!CanStart) return;
            if(!Crew.Start(SetRoster)) { Tell("Takım başlatılamadı • Yeniden dene"); return; }
            PublishCrew();
        }

        void AcceptCrew(SteamNetworkingIdentity route)
        {
            if(Crew==null || !InRoom) return;
            var sender=route.GetSteamID().m_SteamID;
            if(sender==0 || sender==localId) return;
            for(int i=hosting?1:0;i<(hosting?4:1);i++)
                if(Crew.Member(i)==sender)
                {
                    SteamNetworkingMessages.AcceptSessionWithUser(ref route);
                    return;
                }
        }

        void StepCrew()
        {
            if(Now>=nextCrewPoll) PollCrew();
            if(Crew!=null) UpdateCrewRun();
        }

        void CloseCrew()
        {
            StopCrewRun();
            for(int i=0;i<4;i++)
            {
                if((hosting || i==0) && known[i]!=0 && known[i]!=localId) CloseRoute(known[i]);
                known[i]=0;
                crewNames[i]=null;
            }
            lastPublished=openState=null;
            Crew=null;
            CrewCount=0;
        }

        partial void UpdateCrewRun();
        partial void StopCrewRun();
    }
}
#endif
