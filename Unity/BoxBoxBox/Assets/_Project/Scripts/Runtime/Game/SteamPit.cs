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
    public sealed class SteamPit : MonoBehaviour
    {
        const string Key = "bbb-pit", Protocol = "pit-duo-03";
        internal static string BuildId => Application.isEditor ? "editor" : Application.buildGUID;
        internal static bool Compatible(string protocol, string build) =>
            protocol == Protocol && !string.IsNullOrEmpty(build) && build == BuildId;
        static bool Compatible(CSteamID room) =>
            Compatible(SteamMatchmaking.GetLobbyData(room,Key), SteamMatchmaking.GetLobbyData(room,"build"));
        const int Channel = 48231;
        readonly IntPtr[] inbox = new IntPtr[12];
        Callback<LobbyDataUpdate_t> roomData;
        readonly Dictionary<ulong,CSteamID> candidates = new();
        readonly HashSet<ulong> waiting = new();
        public readonly List<(string name, ulong id)> Rooms = new();
        public bool Online => ready;
        public bool Hosting => hosting;
        public bool InRoom => lobby.IsValid();
        public bool HasPeer => peer.IsValid();
        public bool Busy => creating || pending.IsValid() || waiting.Count != 0;
        public string Status => status ?? "";
        float deadline;
        CSteamID expectedHost;
        Callback<LobbyEnter_t> entered;
        Callback<LobbyCreated_t> created;
        Callback<GameOverlayActivated_t> overlay;
        Callback<SteamNetworkingMessagesSessionRequest_t> request;
        CSteamID lobby, peer, pending;
        SteamNetworkingIdentity remote;
        bool ready, hosting, creating, covered, rigActive, gotImage, background;
        float nextDraw, nextInput, lastPacket, nextRoster;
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

        void Awake() => background = Application.runInBackground;

        void Start()
        {
            if (!Application.isEditor && !Application.isBatchMode) Init();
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
                SteamNetworkingUtils.InitRelayNetworkAccess();
                roomData=Callback<LobbyDataUpdate_t>.Create(RoomData);
                entered=Callback<LobbyEnter_t>.Create(Enter);
                created=Callback<LobbyCreated_t>.Create(Created);
                overlay=Callback<GameOverlayActivated_t>.Create(e=>covered=e.m_bActive!=0);
                request=Callback<SteamNetworkingMessagesSessionRequest_t>.Create(e=>{
                    RefreshPeer();
                    if (peer.IsValid() && e.m_identityRemote.GetSteamID()==peer)
                        SteamNetworkingMessages.AcceptSessionWithUser(ref remote);
                });
                return true;
            }
            catch (Exception e) { Debug.LogWarning(e.Message); Tell("Steam başlatılamadı"); Shutdown(); return false; }
        }

        public void RefreshRooms()
        {
            if (Busy || InRoom || !Init()) return;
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
            Rooms.Count==0 ? "Açık arkadaş odası bulunamadı" : "Katılmak için oda seç");

        void RoomData(LobbyDataUpdate_t e)
        {
            ulong id = e.m_ulSteamIDLobby;
            if (e.m_ulSteamIDMember != id || !waiting.Remove(id)) return;
            var room = new CSteamID(id);
            var owner = candidates[id];
            // GetLobbyOwner is only reliable after entering. Verify again in Enter.
            if (e.m_bSuccess != 0 && Compatible(room) &&
                SteamMatchmaking.GetLobbyData(room,"owner")==owner.m_SteamID.ToString() &&
                SteamMatchmaking.GetLobbyData(room,"open")=="1")
                Rooms.Add((SteamFriends.GetFriendPersonaName(owner),id));
            RoomStatus();
        }

        public void HostRoom()
        {
            if (Busy || InRoom || !Init()) return;
            creating=true;
            deadline=Now+15;
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly,2);
            Tell("Arkadaş odası açılıyor…");
        }

        public void JoinRoom(ulong id)
        {
            if (Busy || InRoom || !ready || !Rooms.Exists(r=>r.id==id) ||
                !candidates.TryGetValue(id,out expectedHost)) return;
            pending=new CSteamID(id);
            deadline=Now+15;
            SteamMatchmaking.JoinLobby(pending);
            Tell("Odaya bağlanılıyor…");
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
            SteamMatchmaking.SetLobbyData(lobby,Key,Protocol);
            SteamMatchmaking.SetLobbyData(lobby,"build",BuildId);
            SteamMatchmaking.SetLobbyData(lobby,"owner",SteamUser.GetSteamID().m_SteamID.ToString());
            SteamMatchmaking.SetLobbyData(lobby,"open","1");
            Tell("Oda açık • Arkadaş bekleniyor");
            Rooms.Clear();
        }

        void Enter(LobbyEnter_t e)
        {
            var id=new CSteamID(e.m_ulSteamIDLobby);
            if (id==lobby || creating) return;
            if (!pending.IsValid() || pending!=id) { if(id.IsValid()) SteamMatchmaking.LeaveLobby(id); return; }
            pending=CSteamID.Nil;
            if (e.m_EChatRoomEnterResponse!=1 || !Compatible(id) ||
                SteamMatchmaking.GetLobbyMemberLimit(id)!=2 || SteamMatchmaking.GetLobbyOwner(id)!=expectedHost ||
                !SteamFriends.HasFriend(expectedHost, EFriendFlags.k_EFriendFlagImmediate))
            {
                SteamMatchmaking.LeaveLobby(id);
                Tell("Uyumlu BOX BOX BOX lobisi bulunamadı");
                return;
            }
            lobby=id;
            Application.runInBackground=true;
            Rooms.Clear();
            PitStopSession.I.ViewingGuestStream=true;
            PitStopSession.I.SetPaused(true);
            GameInput.LockCursor(true);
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
            if (Guest && (!other.IsValid() || other!=SteamMatchmaking.GetLobbyOwner(lobby)))
            { Leave(); Tell("Ev sahibi ayrıldı"); return; }
            if (other.IsValid() && !SteamFriends.HasFriend(other, EFriendFlags.k_EFriendFlagImmediate))
            { Leave(); Tell("Yalnızca Steam arkadaşları katılabilir"); return; }
            ChangePeer(other);
        }

        internal void ChangePeer(CSteamID other)
        {
            if (other==peer) return;
            EndPeer();
            peer=other;
            if (hosting) SteamMatchmaking.SetLobbyData(lobby,"open",peer.IsValid()?"0":"1");
            Tell(peer.IsValid()?"İki oyuncu bağlı":"Oda açık • Arkadaş bekleniyor");
            if(!peer.IsValid()) return;
            if (ready) remote.SetSteamID(peer);
            lastPacket=Now;
            sequence=received=previous=0;
            nextDraw=nextInput=0;
            turn=Vector2.zero;
        }

        void Update()
        {
            var k=Keyboard.current;
            if (!ready) return;
            SteamAPI.RunCallbacks();
            if (Busy && Now>=deadline)
            {
                if (waiting.Count!=0) { waiting.Clear(); RoomStatus(); }
                else { Leave(); Tell("Steam isteği zaman aşımına uğradı"); }
            }
            if(!Application.isFocused && Guest) turn=Vector2.zero;
            if(k!=null && k.f8Key.wasPressedThisFrame && !covered)
            { Leave(); Tell("Tek oyuncu"); return; }
            if(!lobby.IsValid()) return;
            if(Now>=nextRoster) { nextRoster=Now+.4f; RefreshPeer(); }
            if(!peer.IsValid()) return;
            if(Guest) GuestInput();
            Receive();

            if(Now-lastPacket>20) { Leave(); Tell("Pit bağlantısı kesildi"); }
        }

        Vector2 turn;
        void GuestInput()
        {
            var input=GameInput.I;
            if (!input) return;
            bool active=!covered && Application.isFocused && gotImage;
            int held=active ? (input.Sprint?1:0)|(input.JumpDown?2:0)|(input.Crouch?4:0)|
                (input.InteractDown?8:0)|(input.UseHeld?16:0)|(input.ThrowHeld?32:0)|(input.CancelDown?64:0) : 0;
            turn=active?turn+input.Look:Vector2.zero;
            if (Now<nextInput && held==previous) return;
            nextInput=Now+1f/60;
            var move=active?input.Move:Vector2.zero;
            var data=new byte[18];
            data[0]=(byte)held;
            data[1]=(byte)(held & ~previous);
            BitConverter.TryWriteBytes(data.AsSpan(2),move.x);
            BitConverter.TryWriteBytes(data.AsSpan(6),move.y);
            BitConverter.TryWriteBytes(data.AsSpan(10),turn.x);
            BitConverter.TryWriteBytes(data.AsSpan(14),turn.y);
            if(Send(data,true)) { previous=held; turn=Vector2.zero; }
        }

        bool Send(byte[] bytes,bool reliable)
        {
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try
            {
                int flags=reliable?Constants.k_nSteamNetworkingSend_ReliableNoNagle:Constants.k_nSteamNetworkingSend_UnreliableNoNagle;
                return SteamNetworkingMessages.SendMessageToUser(ref remote,pin.AddrOfPinnedObject(),(uint)bytes.Length,flags,Channel)==EResult.k_EResultOK;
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
                        if(msg.m_cbSize!=18) continue;
                        var b=new byte[18];
                        Marshal.Copy(msg.m_pData,b,0,b.Length);
                        ApplyInput(b);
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
            if(!peer.IsValid() || seq<=received || !CoopView.ValidFrame(image)) return false;
            // Enter refreshes the roster, which tears down the previous peer.
            // Only allocate a decoder for a valid image of the current peer.
            if(!frame) frame=new Texture2D(2,2,TextureFormat.RGB24,false);
            if(!frame.LoadImage(image)) return false;
            received=seq;
            gotImage=true;
            lastPacket=Now;
            return true;
        }

        internal void ApplyInput(byte[] b)
        {
            if (b == null || b.Length != 18) return;
            Vector2 move=new(BitConverter.ToSingle(b,2),BitConverter.ToSingle(b,6));
            Vector2 look=new(BitConverter.ToSingle(b,10),BitConverter.ToSingle(b,14));
            if(!(move.sqrMagnitude<=1.01f && look.sqrMagnitude<=360f*360f)) return;
            if(!rigActive)
            {
                rig=GetComponent<CoopRig>();
                target=new RenderTexture(CoopView.Width,CoopView.Height,24);
                target.Create();
                frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                rig.Connect(target);
                rigActive=true;
            }
            lastPacket=Now;
            rig.Feed(move,look,b[0]&127,b[1]&127);
        }

        void LateUpdate()
        {
            if(!rigActive || Now<nextDraw || Now-lastPacket>2f) return;
            nextDraw=Now+1f/20;
            if(sequence==0) { sequence++; return; }
            var jpg=CoopView.Capture(target,frame);
            if(!CoopView.ValidFrame(jpg)) return;
            var data=new byte[4+jpg.Length];
            BitConverter.TryWriteBytes(data.AsSpan(),++sequence);
            Buffer.BlockCopy(jpg,0,data,4,jpg.Length);
            Send(data,false);
        }

        void OnGUI()
        {
            if(Guest)
            {
                GUI.depth=-100;
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture);
                if(gotImage) GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),frame,ScaleMode.ScaleToFit);
                else GUI.Box(new Rect(10,10,360,32),"Pit görüntüsü bekleniyor • F8 Ayrıl");
            }

        }

        internal void EndPeer()
        {
            if (ready && peer.IsValid()) SteamNetworkingMessages.CloseSessionWithUser(ref remote);
            peer=CSteamID.Nil;
            if (rigActive && rig) rig.Disconnect();
            rigActive=gotImage=false;
            received=previous=sequence=0;
            turn=Vector2.zero;
            if(target) { target.Release(); Destroy(target); }
            if(frame) Destroy(frame);
            target=null;
            frame=null;
        }

        void Leave()
        {
            waiting.Clear();
            Rooms.Clear();
            candidates.Clear();
            bool guest=Guest;
            EndPeer();
            if(lobby.IsValid()) SteamMatchmaking.LeaveLobby(lobby);
            pending=lobby=CSteamID.Nil;
            creating=hosting=false;
            Application.runInBackground=background;
            if(guest && PitStopSession.I) { PitStopSession.I.ViewingGuestStream=false; PitStopSession.I.SetPaused(false); }
        }

        void Shutdown()
        {
            if(!ready) return;
            Leave();
            roomData?.Dispose(); entered?.Dispose(); created?.Dispose(); overlay?.Dispose(); request?.Dispose();
            SteamAPI.Shutdown();
            ready=false;
        }
        void OnDestroy() => Shutdown();
    }
}
#endif