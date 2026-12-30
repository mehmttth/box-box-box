#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using Steamworks;

namespace BoxBoxBox
{
    // Friends-only, two-player prototype. The host simulates both mechanics.
    [DefaultExecutionOrder(-80)]
    public sealed partial class SteamPit : MonoBehaviour
    {
        const string Key = "bbb-pit";
        internal const string Protocol = "pit-duo-05";
        internal static string BuildId => Application.isEditor ? "editor" : Application.buildGUID;
        internal static bool Compatible(string protocol, string build) =>
            protocol == Protocol && !string.IsNullOrEmpty(build) && build == BuildId;
        bool Compatible(CSteamID room) =>
            SteamMatchmaking.GetLobbyData(room,Key)==RoomProtocol && !string.IsNullOrEmpty(BuildId) &&
            SteamMatchmaking.GetLobbyData(room,"build")==BuildId;
        internal const int Channel = 48231, VoiceChannel = 48232;
        const int StateChannel=48233;
        const string StateKey="bbb-state-v2";
        const string ViewKey="bbb-local-view";
        bool stateEnabled;
        PitLocalView localView;
        bool preferStream, viewFailed, complete, announcedLocal, warmStream;
        float lastState;
        ulong localId;
        bool Local => localView?.Active==true;
        PitAuthority seats;
        PitStateFeed stateFeed;
        PitReplica replica;
        ulong stateRun;
        readonly IntPtr[] inbox = new IntPtr[12];
        Callback<LobbyDataUpdate_t> roomData;
        readonly Dictionary<ulong,CSteamID> candidates = new();
        readonly HashSet<ulong> waiting = new();
        public readonly List<(string name, ulong id)> Rooms = new();
        public bool Online => ready;
        public bool Hosting => hosting;
        public bool InRoom => lobby.IsValid();
        public bool HasPeer => peer.IsValid();
        readonly DuoLobby duo=new();
        public bool Playing => CrewMode ? Crew?.Playing==true : duo.Playing;
        public bool Waiting => InRoom && !Playing;
        public bool GuestReady => duo.Ready;
        public bool CanStart => InRoom && (CrewMode ? hosting && Crew?.CanStart==true : HasPeer && duo.CanStart);
        public string HostName => hosting ? selfName : peerName;
        public string GuestName => hosting ? peerName : selfName;
        internal bool SoloRace { get; set; }
        const string SeatKey = "seat", RunKey = "run";
        const string VersionHint = "Sürüm veya mod farklı • Aynı paketi ve oda modunu kullanın";
        string selfName, peerName;
        bool differentBuild;
        /// <summary>Packets from the other mechanic are arriving, not just the lobby seat.</summary>
        public bool Linked => peer.IsValid() && alive && Now-duo.LastPacket<3;
        public bool Busy => creating || pending.IsValid() || waiting.Count != 0;
        public string Status => status ?? "";
        float deadline;
        CSteamID expectedHost;
        readonly HashSet<IDisposable> requests = new();
        int roomAttempt;
        internal bool ShowInvitation { get; set; }
        Callback<GameOverlayActivated_t> overlay;
        Callback<SteamNetworkingMessagesSessionRequest_t> request;
        Callback<SteamNetworkingMessagesSessionFailed_t> failed;
        Callback<GameLobbyJoinRequested_t> invitation;
        ulong invited;
        internal VoiceLink Voice;
        VoiceSpeaker speaker;
        readonly byte[] heard = new byte[VoicePacket.MaxSize];
        GUIStyle voiceText;
        CSteamID lobby, peer, pending;
        SteamNetworkingIdentity remote;
        bool ready, hosting, creating, covered, rigActive, gotImage, background, alive;
        float nextDraw, nextInput;
        int sequence, received, previous;
        RenderTexture target;
        Texture2D frame;
        string status;
        CoopRig rig;
        bool Guest => lobby.IsValid() && !hosting;
        float Now => Time.realtimeSinceStartup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(),"-bbbautotest")>=0) return;
            var session=UnityEngine.Object.FindAnyObjectByType<PitStopSession>();
            if(session && !session.GetComponent<SteamPit>()) session.gameObject.AddComponent<SteamPit>();
            if(session && !session.GetComponent<PitMenu>()) session.gameObject.AddComponent<PitMenu>();
        }

        void Awake()
        {
            background=Application.runInBackground;
            CrewMode=Array.IndexOf(Environment.GetCommandLineArgs(),"-bbb-crew4")>=0;
            SwapMode=CrewMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-bbb-swap")>=0;
            stateEnabled=!CrewMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-bbb-pit-state")>=0;
        }

        void Start()
        {
            if (Application.isEditor || Application.isBatchMode || !Init()) return;
            var args=Environment.GetCommandLineArgs();
            int at=Array.IndexOf(args,"+connect_lobby");
            if(at>=0 && at+1<args.Length && ulong.TryParse(args[at+1],out var id))
                AcceptInvite(new CSteamID(id));
        }

        void Tell(string text) => status=text;

        bool Init()
        {
            if (Application.isBatchMode) return false;
            if (ready) return true;
            try
            {
                if (!SteamAPI.Init()) { Tell("Steam bağlantısı yok • Steam açıkken tekrar dene"); return false; }
                ready=true;
                selfName=CleanName(SteamFriends.GetPersonaName());
                SteamNetworkingUtils.InitRelayNetworkAccess();
                roomData=Callback<LobbyDataUpdate_t>.Create(RoomData);
                overlay=Callback<GameOverlayActivated_t>.Create(e=>SetOverlay(e.m_bActive!=0));
                request=Callback<SteamNetworkingMessagesSessionRequest_t>.Create(e=>{
                    if(CrewMode) { AcceptCrew(e.m_identityRemote); return; }
                    RefreshPeer();
                    if (peer.IsValid() && e.m_identityRemote.GetSteamID()==peer)
                        SteamNetworkingMessages.AcceptSessionWithUser(ref remote);
                });
                failed=Callback<SteamNetworkingMessagesSessionFailed_t>.Create(e=>{
                    if(CrewMode)
                    {
                        if(run?.Interrupt(e.m_info.m_identityRemote.GetSteamID().m_SteamID)==true)
                        {
                            if(hosting)
                            {
                                ulong failedPeer=e.m_info.m_identityRemote.GetSteamID().m_SteamID;
                                foreach(var feed in feeds) if(feed) feed.Interrupt(failedPeer);
                            }
                            else throwGate.Interrupt(previous);
                            // A newer heartbeat may arrive later in this same
                            // frame. Do not resume a held key across that break.
                            if(!hosting || e.m_info.m_identityRemote.GetSteamID().m_SteamID==Crew.Member(1))
                            {
                                Voice?.Reset();
                                ClearCrewSpeakers();
                            }
                            nextCrewPoll=0;
                            Tell("Takım bağlantısı kesildi • Yeniden deneniyor");
                        }
                        return;
                    }
                    if (!peer.IsValid() || e.m_info.m_identityRemote.GetSteamID()!=peer) return;
                    if(hosting)
                    {
                        bool interrupted=stateFeed && stateFeed.Interrupt(peer.m_SteamID);
                        if(!interrupted && rigActive && rig) rig.InterruptGuest();
                    }
                    else throwGate.Interrupt(previous);
                    alive=false;
                    Voice?.Reset();
                    Tell("Bağlantı koptu • Yeniden deneniyor");
                });
                invitation=Callback<GameLobbyJoinRequested_t>.Create(Invited);
                if(CrewMode)
                {
                    crewChange=Callback<LobbyChatUpdate_t>.Create(e=>{
                        if(InRoom && e.m_ulSteamIDLobby==lobby.m_SteamID) nextCrewPoll=0;
                    });
                    return true;
                }
                Voice=new VoiceLink(new SteamMicrophone(),
                    b=>Send(b,Constants.k_nSteamNetworkingSend_UnreliableNoDelay,VoiceChannel));
                speaker=VoiceSpeaker.Create(transform,Voice.Buffer);
                return true;
            }
            catch (Exception e) { Debug.LogWarning(e.Message); Tell("Steam başlatılamadı"); Shutdown(); return false; }
        }

        public void RefreshRooms()
        {
            if (Busy || InRoom || SoloRace || !Init()) return;
            differentBuild=false;
            Rooms.Clear();
            candidates.Clear();
            deadline = Now + 5f;
            var flags = EFriendFlags.k_EFriendFlagImmediate;
            int count = SteamFriends.GetFriendCount(flags);
            for (int i=0; i<count; i++)
            {
                var friend = SteamFriends.GetFriendByIndex(i, flags);
                if (!SteamFriends.GetFriendGamePlayed(friend, out var game) ||
                    game.m_gameID.AppID() != SteamUtils.GetAppID() || !game.m_steamIDLobby.IsLobby()) continue;
                var room = game.m_steamIDLobby;
                if (SteamMatchmaking.RequestLobbyData(room))
                {
                    candidates[room.m_SteamID] = friend;
                    waiting.Add(room.m_SteamID);
                }
            }
            RoomStatus();
        }

        void RoomStatus() => Tell(waiting.Count>0 ? "Arkadaş odaları aranıyor…" :
            Rooms.Count==0 && differentBuild ? VersionHint :
            Rooms.Count==0 ? "Açık arkadaş odası bulunamadı" : "Katılmak için oda seç");

        void RoomData(LobbyDataUpdate_t e)
        {
            ulong id = e.m_ulSteamIDLobby;
            if (e.m_ulSteamIDMember != id || !waiting.Remove(id)) return;
            var room = new CSteamID(id);
            bool invite = id == invited;
            string protocol=SteamMatchmaking.GetLobbyData(room,Key);
            if (e.m_bSuccess!=0 && !string.IsNullOrEmpty(protocol) &&
                (protocol.StartsWith("pit-duo-",StringComparison.Ordinal) || protocol.StartsWith("pit-crew-",StringComparison.Ordinal)) && !Compatible(room))
            {
                differentBuild=true;
                if(invite) invited=0;
                RoomStatus();
                return;
            }
            if (invite || CrewMode)
            {
                // The sender is not always the host, so go by the room's owner
                // and only when that is a friend. Enter checks it once more.
                if(invite) invited = 0;
                if (!ulong.TryParse(SteamMatchmaking.GetLobbyData(room,"owner"),out var raw) ||
                    !SteamFriends.HasFriend(new CSteamID(raw),EFriendFlags.k_EFriendFlagImmediate))
                { if(invite) Tell("Davet edilen odaya katılınamıyor"); else RoomStatus(); return; }
                candidates[id] = new CSteamID(raw);
            }
            var owner = candidates[id];
            // GetLobbyOwner is only reliable after entering. Verify again in Enter.
            if (e.m_bSuccess != 0 && Compatible(room) &&
                SteamMatchmaking.GetLobbyData(room,"owner")==owner.m_SteamID.ToString() &&
                SteamMatchmaking.GetLobbyData(room,"open")=="1")
                Rooms.Add((CleanName(SteamFriends.GetFriendPersonaName(owner)),id));
            RoomStatus();
            if (!invite) return;
            if (Rooms.Count == 0) Tell("Davet edilen oda dolu ya da farklı sürümde");
            else JoinRoom(id);
        }

        public void InviteFriend()
        {
            if (hosting && InRoom && !Playing && (CrewMode ? CrewCount<4 : !HasPeer))
                SteamFriends.ActivateGameOverlayInviteDialog(lobby);
        }

        // An invitation or "Join game" accepted in Steam while the game is open.
        void Invited(GameLobbyJoinRequested_t e) => AcceptInvite(e.m_steamIDLobby);

        void AcceptInvite(CSteamID room)
        {
            if (!room.IsLobby() || room == lobby) return;
            if(CrewMode && Playing) { Tell("Önce takım yarışından ayrıl"); return; }
            if (SoloRace) { Tell("Önce yarışı bitir veya yarıştan ayrıl"); return; }
            ShowInvitation=true;
            if (InRoom || creating || pending.IsValid()) { Tell("Davet için önce odadan ayrıl"); return; }
            differentBuild=false;
            waiting.Clear();
            Rooms.Clear();
            candidates.Clear();
            if (!SteamMatchmaking.RequestLobbyData(room)) { Tell("Davet edilen odaya ulaşılamadı"); return; }
            invited = room.m_SteamID;
            waiting.Add(invited);
            deadline = Now + 5f;
            Tell("Davet edilen oda açılıyor…");
        }

        // Steam can still put us in a room after cancellation. Keep the specific
        // call alive to leave that room, without completing a newer operation.
        void AwaitRoom<T>(SteamAPICall_t handle, Func<T,ulong> joined, Action<T> apply)
        {
            int attempt=++roomAttempt;
            if(handle==SteamAPICall_t.Invalid) { Leave(); Tell("Steam isteği gönderilemedi"); return; }
            var callback=CallResult<T>.Create();
            requests.Add(callback);
            callback.Set(handle,(data,error)=>{
                requests.Remove(callback);
                callback.Dispose();
                if(attempt!=roomAttempt)
                {
                    if(error) return;
                    var old=new CSteamID(joined(data));
                    if(old.IsValid() && old!=lobby && old!=pending) SteamMatchmaking.LeaveLobby(old);
                    return;
                }
                if(error) { Leave(); Tell("Steam bağlantı hatası • Tekrar dene"); return; }
                apply(data);
            });
        }

        public void HostRoom()
        {
            if (Busy || InRoom || SoloRace || !Init()) return;
            creating=true;
            deadline=Now+15;
            Tell("Arkadaş odası açılıyor…");
            AwaitRoom<LobbyCreated_t>(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly,Capacity),
                e=>e.m_eResult==EResult.k_EResultOK ? e.m_ulSteamIDLobby : 0,Created);
        }

        public void JoinRoom(ulong id)
        {
            if (Busy || InRoom || SoloRace || !ready || !Rooms.Exists(r=>r.id==id) ||
                !candidates.TryGetValue(id,out expectedHost)) return;
            pending=new CSteamID(id);
            deadline=Now+15;
            Tell("Odaya bağlanılıyor…");
            AwaitRoom<LobbyEnter_t>(SteamMatchmaking.JoinLobby(pending),
                e=>e.m_EChatRoomEnterResponse==1 ? e.m_ulSteamIDLobby : 0,Enter);
        }

        public void LeaveRoom()
        {
            if (ready) Leave();
            Tell("Odadan ayrıldın");
        }

        void Created(LobbyCreated_t e)
        {
            var id=new CSteamID(e.m_ulSteamIDLobby);
            if (!creating) { if(id.IsValid()) SteamMatchmaking.LeaveLobby(id); return; }
            creating=false;
            if(e.m_eResult!=EResult.k_EResultOK) { Tell("Lobi açılamadı"); return; }
            lobby=id;
            hosting=true;
            Application.runInBackground=true;
            SteamMatchmaking.SetLobbyData(lobby,Key,RoomProtocol);
            SteamMatchmaking.SetLobbyData(lobby,"build",BuildId);
            SteamMatchmaking.SetLobbyData(lobby,"owner",SteamUser.GetSteamID().m_SteamID.ToString());
            SteamMatchmaking.SetLobbyData(lobby,"open","1");
            SteamMatchmaking.SetLobbyData(lobby,RunKey,"-");
            Tell("Oda açık • Arkadaş bekleniyor");
            Rooms.Clear();
            if(CrewMode) OpenCrew(SteamUser.GetSteamID());
        }

        void Enter(LobbyEnter_t e)
        {
            var id=new CSteamID(e.m_ulSteamIDLobby);
            var requested=pending;
            pending=CSteamID.Nil;
            if (e.m_EChatRoomEnterResponse!=1 || requested!=id)
            {
                if(e.m_EChatRoomEnterResponse==1 && id.IsValid()) SteamMatchmaking.LeaveLobby(id);
                Tell("Oda dolu veya artık açık değil");
                return;
            }
            bool compatible=Compatible(id);
            if (!compatible ||
                SteamMatchmaking.GetLobbyMemberLimit(id)!=Capacity || SteamMatchmaking.GetLobbyOwner(id)!=expectedHost ||
                !SteamFriends.HasFriend(expectedHost, EFriendFlags.k_EFriendFlagImmediate))
            {
                SteamMatchmaking.LeaveLobby(id);
                Tell(compatible ? "Oda sahibi veya arkadaşlık değişti" : VersionHint);
                return;
            }
            lobby=id;
            Application.runInBackground=true;
            Rooms.Clear();
            if(CrewMode) { OpenCrew(expectedHost); return; }
            RefreshPeer();
        }

        void RefreshPeer()
        {
            if(!lobby.IsValid()) return;
            var other=CSteamID.Nil;
            for(int i=0;i<SteamMatchmaking.GetNumLobbyMembers(lobby);i++)
            {
                var id=SteamMatchmaking.GetLobbyMemberByIndex(lobby,i);
                if (id!=SteamUser.GetSteamID()) other=id;
            }
            if (Guest && (!other.IsValid() || other!=expectedHost || other!=SteamMatchmaking.GetLobbyOwner(lobby)))
            { Leave(); Tell("Ev sahibi ayrıldı"); return; }
            if (other.IsValid() && !SteamFriends.HasFriend(other, EFriendFlags.k_EFriendFlagImmediate))
            { Leave(); Tell("Yalnızca Steam arkadaşları katılabilir"); return; }
            ChangePeer(other);
            if (HasPeer) SyncSeat();
        }

        static string CleanName(string value)
        {
            var text=(value??"").Replace('<','‹').Replace('>','›').Replace('\n',' ').Replace('\r',' ').Trim();
            return text.Length==0 ? "Mekaniker" : text;
        }

        // Each join gets a new guest nonce. Old readiness and start messages cannot
        // start a later connection to the same friend in the same Steam lobby.
        internal static bool ReadSeat(string value,out string id,out bool isReady) =>
            DuoLobby.ReadSeat(value,out id,out isReady);

        public void ToggleReady()
        {
            if(CrewMode) { if(Crew?.ToggleReady()==true) PublishCrew(); return; }
            if(Guest && HasPeer && duo.Toggle())
                SteamMatchmaking.SetLobbyMemberData(lobby,SeatKey,duo.MemberData);
        }

        void SyncSeat()
        {
            if(hosting)
            {
                string data=SteamMatchmaking.GetLobbyMemberData(lobby,peer,SeatKey);
                if(!duo.ObserveMember(data)) { ChangePeer(CSteamID.Nil); return; }
                if(seats!=null && !Playing) seats.SetReady(peer.m_SteamID,duo.Ready);
                if(seats!=null && Playing && !stateFeed &&
                    duo.AllowsState(stateEnabled,SteamMatchmaking.GetLobbyMemberData(lobby,peer,StateKey)))
                    StartFeed();
                if(stateFeed) warmStream=duo.AllowsState(stateEnabled,SteamMatchmaking.GetLobbyMemberData(lobby,peer,ViewKey));
            }
            else if(!Playing && duo.ObserveRun(SteamMatchmaking.GetLobbyData(lobby,RunKey),Now))
                BeginMatch();
        }

        public void StartMatch()
        {
            if(!CanStart) return;
            if(CrewMode) { StartCrew(); return; }
            RefreshPeer();
            if(!CanStart) return;
            if(!duo.Start(Now,ticket=>SteamMatchmaking.SetLobbyData(lobby,RunKey,ticket)))
            { Tell("Başlatılamadı • Tekrar dene"); return; }
            BeginMatch();
        }

        void BeginMatch()
        {
            PitStopSession.I.ViewingGuestStream=Guest;
            if(stateEnabled)
            {
                stateRun=duo.Epoch;
                if(Guest)
                {
                    localId=SteamUser.GetSteamID().m_SteamID;
                    replica=new PitReplica(peer.m_SteamID,stateRun);
                    SteamMatchmaking.SetLobbyMemberData(lobby,StateKey,duo.Run);
                }
            }
            Tell("Servis başlıyor • Bağlantı kuruluyor");
        }

        void StartFeed()
        {
            ulong owner=SteamUser.GetSteamID().m_SteamID;
            if(!seats.Start(owner,stateRun)) return;
            stateFeed=gameObject.AddComponent<PitStateFeed>();
            stateFeed.Bind(PitStopSession.I,seats,stateRun,owner,peer.m_SteamID,
                bytes=>Send(bytes,Constants.k_nSteamNetworkingSend_UnreliableNoNagle,StateChannel));
        }

        internal void ChangePeer(CSteamID other)
        {
            if (other==peer) return;
            EndPeer();
            peer=other;
            if (hosting) SteamMatchmaking.SetLobbyData(lobby,"open",peer.IsValid()?"0":"1");
            Tell(peer.IsValid()?"Arkadaşın odada":"Oda açık • Arkadaş bekleniyor");
            if(!peer.IsValid()) return;
            duo.Join(hosting);
            if (ready)
            {
                remote.SetSteamID(peer);
                peerName=CleanName(SteamFriends.GetFriendPersonaName(peer));
                if(hosting && stateEnabled)
                {
                    ulong owner=SteamUser.GetSteamID().m_SteamID;
                    seats=new PitAuthority(owner,2);
                    seats.Assign(owner,peer.m_SteamID,1,PitRole.Mechanic);
                }
                if(Guest)
                {
                    SteamMatchmaking.SetLobbyMemberData(lobby,SeatKey,duo.MemberData);
                }
            }
            sequence=received=previous=0;
            throwGate=default;
            nextDraw=nextInput=0;
            turn=Vector2.zero;
        }

        void Update()
        {
            if (!ready) return;
            SteamAPI.RunCallbacks();
            Step();
            if(CrewMode) { TickCrewRadio(); return; }
            // Runs without a room too: a closing microphone still has to be emptied.
            VoicePrefs.Apply(Voice);
            var key = Keyboard.current?[VoicePrefs.TalkKey];
            TickVoice(key?.isPressed == true, key?.wasPressedThisFrame == true, Application.isFocused);
            if (peer.IsValid()) ReceiveVoice();
        }

        void Step()
        {
            var k=Keyboard.current;
            if (Busy && Now>=deadline)
            {
                if (waiting.Count!=0) { waiting.Clear(); invited=0; RoomStatus(); }
                else { Leave(); Tell("Steam isteği zaman aşımına uğradı"); }
            }
            if(!Application.isFocused && Guest) turn=Vector2.zero;
            if(k!=null && k.f8Key.wasPressedThisFrame && !covered && (InRoom || Busy))
            { Leave(); Tell("Tek oyuncu"); return; }
            if(!lobby.IsValid()) return;
            if(CrewMode) { StepCrew(); return; }
            if(duo.PollDue(Now)) RefreshPeer();
            if(!peer.IsValid() || !Playing) return;
            if(replica!=null) ReceiveState();
            if(replica!=null && !covered && k!=null && k.f10Key.wasPressedThisFrame)
                preferStream=!preferStream;
            if(duo.SendInput) GuestInput();
            Receive();

            if(!duo.TimedOut(Now)) return;
            // A dead transport may still own a lobby seat. Do not silently reuse its start.
            Leave();
            Tell("Pit bağlantısı kesildi • Yeni oda aç veya tekrar katıl");
        }

        internal void SetOverlay(bool active)
        {
            covered = active;
            if (active) SuspendLocalInput();
        }

        void SuspendLocalInput()
        {
            throwGate.Interrupt(previous);
            turn=Vector2.zero;
            Voice?.StopTalking();
        }

        void OnApplicationFocus(bool focused) { if (!focused) SuspendLocalInput(); }
        void OnApplicationPause(bool paused) { if (paused) SuspendLocalInput(); }
        void OnDisable()
        {
            localView?.Suspend();
            Voice?.Reset();
            if(CrewMode) ClearCrewSpeakers();
        }

        internal void TickVoice(bool held, bool pressed, bool focused)
        {
            if (Voice == null) return;
            Vector3? localForPeer = null, peerForLocal = null;
            var s = PitStopSession.I;
            if (!Guest && rigActive && s && s.Guest)
            {
                localForPeer = VoiceMix.Relative(s.Guest.motor, s.hands.motor);
                peerForLocal = VoiceMix.Relative(s.hands.motor, s.Guest.motor);
            }
            Voice.Tick(Linked && (Guest || localForPeer.HasValue), held, pressed, focused,
                covered || (GameInput.I && GameInput.I.Blocked), localForPeer, peerForLocal);
        }

        internal bool AcceptVoice(CSteamID sender, byte[] data, int size) =>
            Linked && peer == sender && Voice != null && Voice.Hear(data, size, Now);

        void ReceiveVoice()
        {
            int count=SteamNetworkingMessages.ReceiveMessagesOnChannel(VoiceChannel,inbox,inbox.Length);
            for(int i=0;i<count;i++)
            {
                try
                {
                    var msg=SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    if(!Linked || msg.m_identityPeer.GetSteamID()!=peer || msg.m_cbSize<1 || msg.m_cbSize>heard.Length) continue;
                    Marshal.Copy(msg.m_pData,heard,0,msg.m_cbSize);
                    AcceptVoice(msg.m_identityPeer.GetSteamID(),heard,msg.m_cbSize);
                }
                finally { SteamNetworkingMessage_t.Release(inbox[i]); }
            }
        }

        void Alive()
        {
            duo.Packet(Now);
            if(alive) return;
            alive=true;
            Tell("İki oyuncu bağlı");
        }

        Vector2 turn;
        RemoteThrowGate throwGate;
        byte[] ReadControls(bool visible)
        {
            var input=GameInput.I;
            if (!input) return null;
            bool active=!covered && Application.isFocused && visible && !input.Blocked;
            int held=active ? (input.Sprint?1:0)|(input.JumpDown?2:0)|(input.Crouch?4:0)|
                (input.InteractDown?8:0)|(input.UseHeld?16:0)|(input.ThrowHeld?32:0)|(input.CancelDown?64:0) : 0;
            held=throwGate.Filter(held,previous,active);
            turn=active?turn+input.Look:Vector2.zero;
            if (Now<nextInput && held==previous) return null;
            nextInput=Now+1f/60;
            var move=active?input.Move:Vector2.zero;
            var data=new byte[18];
            data[0]=(byte)held;
            data[1]=(byte)(held & ~previous);
            BitConverter.TryWriteBytes(data.AsSpan(2),move.x);
            BitConverter.TryWriteBytes(data.AsSpan(6),move.y);
            BitConverter.TryWriteBytes(data.AsSpan(10),turn.x);
            BitConverter.TryWriteBytes(data.AsSpan(14),turn.y);
            return data;
        }

        void GuestInput()
        {
            var data=ReadControls(gotImage || Local);
            if(data==null) return;
            int held=data[0];
            // Stay on the original 18-byte format until the first validated
            // snapshot. Exactly one reliable command goes out in either mode.
            if(replica!=null) data=replica.Input(data);
            if(Send(data,Constants.k_nSteamNetworkingSend_ReliableNoNagle|Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession)) { previous=held; turn=Vector2.zero; }
        }

        void ReceiveState()
        {
            int count=SteamNetworkingMessages.ReceiveMessagesOnChannel(StateChannel,inbox,inbox.Length);
            for(int i=0;i<count;i++)
            {
                try
                {
                    var msg=SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    var sender=msg.m_identityPeer.GetSteamID();
                    if(sender!=peer || msg.m_cbSize<17 || msg.m_cbSize>PitSnapshot.MaxBytes) continue;
                    var bytes=new byte[msg.m_cbSize];
                    Marshal.Copy(msg.m_pData,bytes,0,bytes.Length);
                    if(!replica.Apply(sender.m_SteamID,bytes)) continue;
                    complete=PitLayout.Complete(replica,peer.m_SteamID,localId);
                    if(complete)
                    {
                        lastState=Now;
                        Alive();
                    }
                }
                finally { SteamNetworkingMessage_t.Release(inbox[i]); }
            }
        }

        // Video and input reopen a broken session. Otherwise one lost route would
        // refuse every later packet until the timeout.
        bool Send(byte[] bytes,int flags,int channel=Channel)
        {
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try
            {
                return SteamNetworkingMessages.SendMessageToUser(ref remote,pin.AddrOfPinnedObject(),(uint)bytes.Length,flags,channel)==EResult.k_EResultOK;
            }
            finally { pin.Free(); }
        }

        void Receive()
        {
            int count=SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel,inbox,inbox.Length);
            byte[] newest=null;
            int candidate=received;
            for(int i=0;i<count;i++)
            {
                try
                {
                    var msg=SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    if(msg.m_identityPeer.GetSteamID()!=peer) continue;
                    if(hosting)
                    {
                        if(msg.m_cbSize!=18 && (!stateFeed || msg.m_cbSize!=PitCommand.Size)) continue;
                        var b=new byte[msg.m_cbSize];
                        Marshal.Copy(msg.m_pData,b,0,b.Length);
                        if(!stateFeed) ApplyInput(b);
                        else if(stateFeed.Input(peer.m_SteamID,b,Now,out var controls)) ApplyInput(controls);
                    }
                    else if(msg.m_cbSize>16 && msg.m_cbSize<=120004)
                    {
                        int seq=Marshal.ReadInt32(msg.m_pData);
                        if(seq<=candidate) continue;
                        newest=new byte[msg.m_cbSize-4];
                        Marshal.Copy(msg.m_pData+4,newest,0,newest.Length);
                        candidate=seq;
                    }
                }
                finally { SteamNetworkingMessage_t.Release(inbox[i]); }
            }
            if(newest!=null) Decode(candidate,newest);
        }

        internal bool Decode(int seq, byte[] image)
        {
            if((ready && !duo.SendInput) || !peer.IsValid() || seq<=received || !CoopView.ValidFrame(image)) return false;
            // Enter refreshes the roster, which tears down the previous peer.
            // Only allocate a decoder for a valid image of the current peer.
            if(!frame) frame=new Texture2D(2,2,TextureFormat.RGB24,false);
            if(!frame.LoadImage(image)) return false;
            received=seq;
            gotImage=true;
            Alive();
            return true;
        }

        internal void ApplyInput(byte[] b)
        {
            if ((ready && !duo.SendFrames) || b == null || b.Length != 18 || !PitCommand.ValidInput(b,0)) return;
            Vector2 move=new(BitConverter.ToSingle(b,2),BitConverter.ToSingle(b,6));
            Vector2 look=new(BitConverter.ToSingle(b,10),BitConverter.ToSingle(b,14));
            if(!rigActive)
            {
                rig=GetComponent<CoopRig>();
                target=new RenderTexture(CoopView.Width,CoopView.Height,24);
                target.Create();
                frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                rig.Connect(target);
                rigActive=true;
            }
            Alive();
            rig.Feed(move,look,b[0]&127,b[1]&127);
        }

        void LateUpdate()
        {
            if(CrewMode) { PresentCrew(); return; }
            if(replica!=null) PresentGuest();
            if(!duo.SendFrames || !rigActive || Now-duo.LastPacket>2f) return;
            if(!PitStopSession.I || !PitStopSession.I.Guest) return;
            // A local renderer needs only a warm fallback. Camera rendering
            // happens after LateUpdate, so arm the camera one frame ahead.
            var camera=PitStopSession.I.Guest.cam.cam;
            if(Now<nextDraw) return;
            if(stateFeed && !camera.enabled) { camera.enabled=true; return; }
            nextDraw=Now+(warmStream?.35f:.05f);
            if(sequence==0) { sequence++; return; }
            var jpg=CoopView.Capture(target,frame);
            if(warmStream) camera.enabled=false;
            if(!CoopView.ValidFrame(jpg)) return;
            var data=new byte[4+jpg.Length];
            BitConverter.TryWriteBytes(data.AsSpan(),++sequence);
            Buffer.BlockCopy(jpg,0,data,4,jpg.Length);
            Send(data,Constants.k_nSteamNetworkingSend_UnreliableNoNagle|Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession);
        }

        void PresentGuest()
        {
            var s=PitStopSession.I;
            if(PitLayout.CanPresent(duo.SendInput && s && s.ViewingGuestStream && s.Paused,
                preferStream || viewFailed,complete,Now-lastState))
            {
                try
                {
                    localView??=new PitLocalView(s);
                    localView.Present(replica);
                }
                catch(Exception e)
                {
                    localView?.Dispose();
                    localView=null;
                    viewFailed=true;
                    Debug.LogWarning("Local view unavailable, keeping JPEG: "+e.Message);
                }
            }
            else localView?.Suspend();
            if(announcedLocal==Local || !Guest) return;
            announcedLocal=Local;
            SteamMatchmaking.SetLobbyMemberData(lobby,ViewKey,Local?duo.Run:"-");
        }

        void OnGUI()
        {
            if(CrewMode) { DrawCrew(); DrawCrewRadio(); return; }
            if(!CrewMode && Guest && Playing)
            {
                GUI.depth=-100;
                if(Local) DrawLocalStatus();
                else
                {
                    GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture);
                    if(gotImage) GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),frame,ScaleMode.ScaleToFit);
                    else GUI.Box(new Rect(10,10,360,32),"Pit görüntüsü bekleniyor • F8 Ayrıl");
                }
                if(replica!=null && !covered && Keyboard.current?.f9Key.isPressed==true)
                    DrawReplica();
            }
            if(Playing && Voice!=null) VoiceStatus();
        }

        void DrawLocalStatus(string preparation=null)
        {
            if(Event.current.type!=EventType.Repaint || GameInput.I.Blocked) return;
            replica.TryGet(PitLayout.Body,out var car);
            replica.TryGet(PitLayout.Can,out var fuel);
            int secure=0;
            for(int i=0;i<4;i++)
                if(replica.TryGet((ushort)(PitLayout.Hubs+i),out var hub) && (hub.Flags&7)==3) secure++;
            string job=(car.Flags&4)==0 ? "LASTİK SERVİSİ" : "KANAT VE YAKIT";
            if((car.Flags&8)!=0) job="ÇIKIŞI AÇ";
            GUI.Box(new Rect(14,14,preparation==null?330:Mathf.Min(630,Screen.width-280),34),
                preparation ?? $"{job}   ·   {secure}/4 sıkı   ·   Yakıt %{fuel.Flags&127}");
            GUI.Box(new Rect(Screen.width-256,14,242,34),CrewMode?"TAKIM   ·   F9 harita   ·   F8 ayrıl":"YEREL   ·   F9 harita   ·   F10 yayın");
            float x=Screen.width*.5f,y=Screen.height*.5f;
            GUI.DrawTexture(new Rect(x-2,y-2,4,4),Texture2D.whiteTexture);
            var focus=PitFocus.From(replica);
            for(ushort id=PitLayout.Gun;id<=PitLayout.Spare;id++)
            {
                if(!replica.TryGet(id,out var tool)) continue;
                string notice=PitLayout.GunNotice(tool,localId);
                if(notice!=null) GUI.Box(new Rect(x-132,y-72,264,32),notice);
                if(focus.Id!=id) continue;
                string prompt=PitLayout.GunPrompt(tool,localId);
                if(prompt!=null) GUI.Box(new Rect(x-118,y+26,236,32),"E    /    "+prompt);
                return;
            }
            if(focus.Id==PitLayout.Players || focus.Id==PitLayout.Players+1)
            {
                if(replica.TryGet(focus.Id,out var mechanic))
                {
                    string help=PitLayout.Label(PitLayout.ReadAction(mechanic.Flags));
                    if(help!=null) GUI.Box(new Rect(x-128,y+26,256,32),"E    /    "+help);
                }
                return;
            }
            if(focus.Id!=0)
            {
                string item=focus.Id>=PitLayout.Tires?"LASTİK":focus.Id>=PitLayout.Wings?"KANAT":
                    focus.Id==PitLayout.Can?"YAKIT":focus.Id>=PitLayout.Jacks?"KRİKO":"TABANCA";
                GUI.Box(new Rect(x-84,y+26,168,32),"E    /    "+item);
            }
        }

        // Diagnostic overhead view drawn entirely from the guest replica. F9
        // never mutates the garage or requests a second camera from the host.
        void DrawReplica()
        {
            if(Event.current.type!=EventType.Repaint) return;
            var color=GUI.color;
            float left=Screen.width-308;
            GUI.color=new Color(.04f,.07f,.12f,.94f);
            GUI.DrawTexture(new Rect(left,64,292,240),Texture2D.whiteTexture);
            GUI.color=Color.white;
            GUI.Label(new Rect(left+10,68,270,24),replica.Synced
                ? $"PİT   /   #{replica.Tick}    ·    {replica.Count} nesne"
                : "Standart bağlantı · durum paketi yok");
            if(replica.TryGet(PitLayout.Players+1,out var me))
            {
                for(int i=replica.Count-1;i>=0;i--)
                {
                    var item=replica[i];
                    bool person=item.Id==PitLayout.Players || item.Id==PitLayout.Players+1;
                    if(!person && item.Id!=PitLayout.Gun && item.Id!=PitLayout.Spare &&
                        item.Id!=PitLayout.Can && item.Id!=PitLayout.Body &&
                        !(item.Id>=PitLayout.Jacks && item.Id<PitLayout.Jacks+2) &&
                        !(item.Id>=PitLayout.Tires && item.Id<PitLayout.Tires+PitLayout.TireCount) &&
                        !(item.Id>=PitLayout.Wings && item.Id<PitLayout.Wings+6 && (item.Flags&PitLayout.Hidden)==0)) continue;
                    bool focus=(item.Flags&PitFocus.Highlight)!=0;
                    float size=focus?12:person?10:6;
                    float x=Mathf.Clamp((item.X-me.X)*10,-132,132);
                    float y=Mathf.Clamp((me.Z-item.Z)*10,-84,84);
                    GUI.color=focus ? Color.yellow : person ? (item.Id==me.Id?Color.cyan:Color.white)
                        : item.Id>=PitLayout.Tires ? new Color(.48f,.88f,.7f) : new Color(1,.5f,.18f);
                    GUI.DrawTexture(new Rect(left+146+x-size/2,185+y-size/2,size,size),Texture2D.whiteTexture);
                }
                GUI.color=Color.white;
                GUI.Label(new Rect(left+10,277,270,24),"Turuncu alet   ·   Yeşil lastik   ·   Sarı hedef");
            }
            GUI.color=color;
        }

        // Left edge, between the work order and the balance bar. The words change
        // along with the dot, so the state never depends on color alone.
        void VoiceStatus()
        {
            if(Event.current.type!=EventType.Repaint) return;
            float unit=Screen.height/1080f, y=Screen.height*.62f;
            voiceText??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,fontStyle=FontStyle.Bold};
            voiceText.fontSize=Mathf.Max(11,Mathf.RoundToInt(19*unit));
            void Line(string text,Color dot)
            {
                var box=new Rect(36*unit,y,268*unit,34*unit);
                GUI.color=new Color(.034f,.062f,.115f,.82f);
                GUI.DrawTexture(box,Texture2D.whiteTexture);
                GUI.color=dot;
                GUI.DrawTexture(new Rect(box.x+11*unit,box.y+11*unit,12*unit,12*unit),Texture2D.whiteTexture);
                GUI.color=Color.white;
                GUI.Label(new Rect(box.x+34*unit,box.y,box.width-38*unit,box.height),text,voiceText);
                y+=40*unit;
            }
            var idle=new Color(.45f,.5f,.58f);
            if(Voice.Talking) Line("KONUŞUYORSUN",new Color(1,.3f,.12f));
            else if(Voice.Enabled) Line("KONUŞ   ["+VoicePrefs.TalkLabel+"]",idle);
            else Line("MİKROFON KAPALI",idle);
            if(Voice.Muted) Line("ARKADAŞ SUSTURULDU",idle);
            else if(Voice.Hearing(Now)) Line("ARKADAŞIN KONUŞUYOR",new Color(.2f,.85f,.6f));
        }

        internal void EndPeer()
        {
            localView?.Dispose();
            localView=null;
            if(warmStream && PitStopSession.I && PitStopSession.I.Guest)
                PitStopSession.I.Guest.cam.cam.enabled=true;
            announcedLocal=warmStream=preferStream=complete=viewFailed=false;
            lastState=0;
            localId=0;
            if(stateFeed) { stateFeed.Unbind(); Destroy(stateFeed); }
            stateFeed=null;
            seats=null;
            replica=null;
            stateRun=0;
            if(hosting && InRoom && Playing) SteamMatchmaking.SetLobbyData(lobby,RunKey,"-");
            peerName=null;
            duo.Leave();
            Voice?.Reset();
            alive=false;
            if (ready && peer.IsValid()) SteamNetworkingMessages.CloseSessionWithUser(ref remote);
            peer=CSteamID.Nil;
            if (rigActive && rig) rig.Disconnect();
            rigActive=gotImage=false;
            received=previous=sequence=0;
            throwGate=default;
            turn=Vector2.zero;
            if(target) { target.Release(); Destroy(target); }
            if(frame) Destroy(frame);
            target=null;
            frame=null;
        }

        void Leave()
        {
            ++roomAttempt;
            waiting.Clear();
            Rooms.Clear();
            candidates.Clear();
            invited=0;
            bool guest=Guest;
            if(CrewMode) CloseCrew();
            EndPeer();
            if(lobby.IsValid()) SteamMatchmaking.LeaveLobby(lobby);
            pending=lobby=CSteamID.Nil;
            creating=hosting=false;
            Application.runInBackground=background;
            if(guest && PitStopSession.I) PitStopSession.I.ViewingGuestStream=false;
        }

        void Shutdown()
        {
            if(!ready) return;
            Leave();
            foreach(var result in requests) result.Dispose();
            requests.Clear();
            roomData?.Dispose(); overlay?.Dispose(); request?.Dispose();
            failed?.Dispose(); invitation?.Dispose();
            crewChange?.Dispose(); crewChange=null;
            if(speaker) Destroy(speaker.gameObject);
            Voice=null;
            SteamAPI.Shutdown();
            ready=false;
        }
        void OnDestroy() => Shutdown();
    }
}
#endif
