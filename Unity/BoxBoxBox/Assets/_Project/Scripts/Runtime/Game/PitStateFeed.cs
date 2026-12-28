using System;
using UnityEngine;

namespace BoxBoxBox
{
    // Opt-in host bridge. Capture after PlayerHands (150) and CoopRig (220).
    // Never create a second physics scene or move an object from a guest packet.
    [DefaultExecutionOrder(450)]
    internal sealed class PitStateFeed : MonoBehaviour
    {
        internal const ushort Gun=1, Spare=2, Jacks=10, Players=20, Tires=100;
        readonly PitVersions versions=new();
        PitStopSession session;
        PlayerHands guest;
        PitAuthority roster;
        Action<byte[]> transmit;
        ulong epoch, host, remote;
        float next;
        uint tick;
        PitInputStream stream;

        internal void Bind(PitStopSession pit,PitAuthority seats,ulong run,ulong owner,ulong other,Action<byte[]> send)
        {
            session=pit; roster=seats; epoch=run; host=owner; remote=other; transmit=send;
            stream=new PitInputStream(seats,other);
        }

        internal bool Input(ulong sender,byte[] packet,float now,out byte[] controls)
        {
            controls=null;
            if(!guest && packet.Length!=18) return false;
            return stream.Accept(sender,packet,now,session.Paused,out controls);
        }

        bool AllowAction()
        {
            var item=guest.ActionItem;
            ushort id=ItemId(item);
            return stream.Consume(id,id==0?0:Sample(item,id,false).Revision);
        }

        ushort ItemId(Component item)
        {
            if(!item) return 0;
            if(item==session.gun) return Gun;
            if(session.Air.Shared && item==session.Air.Spare) return Spare;
            for(int i=0;i<session.jacks.Length;i++) if(item==session.jacks[i]) return (ushort)(Jacks+i);
            var tires=session.SpawnedTires;
            for(int i=0;i<tires.Count;i++) if(item==tires[i]) return (ushort)(Tires+i);
            return 0;
        }

        static bool Holds(PlayerHands player,Component item)
        {
            if(item==player || item==player.Gun || item==player.GrabbedJack) return true;
            if(item is Tire tire)
                foreach(var wheel in player.stack.Tires) if(tire==wheel) return true;
            return false;
        }

        PitObjectState Sample(Component item,ushort id,bool focused)
        {
            ulong owner=Holds(session.hands,item)?host:Holds(guest,item)?remote:0;
            int flags=item switch
            {
                Tire t => (int)t.State | (t.IsWorn?8:0) |
                    (t.MountedOn && t.MountedOn.NutTight?16:0) | (t.MountedOn && t.MountedOn.Fitting?32:0),
                FloorJack j => (j.DockedAt?1:0) | (j.Down?2:0),
                WheelGun g => g.Working?1:0,
                _ => 0
            };
            uint revision=versions.Observe(id,session.BayGeneration,owner,(byte)flags);
            var p=item.transform.position;
            var q=item.transform.rotation;
            return new PitObjectState { Id=id,Owner=owner,Revision=revision,
                Flags=(byte)(flags | (focused?PitFocus.Highlight:0)),
                X=p.x,Y=p.y,Z=p.z,Qx=q.x,Qy=q.y,Qz=q.z,Qw=q.w };
        }

        void LateUpdate()
        {
            // GameInput (-100) samples before SteamPit (-80). Pair the next
            // frame's E edge with this frame's accepted input, even at 12.5 Hz.
            stream.NextFrame();
            if(stream.Negotiated && guest && guest.CheckRemoteAction==null) guest.CheckRemoteAction=AllowAction;
            if(!session || !session.Guest || !roster.Playing || Time.realtimeSinceStartup<next) return;
            next=Time.realtimeSinceStartup+.08f;
            guest=session.Guest;
            var tires=session.SpawnedTires;
            int count=3+(session.Air.Shared?1:0)+session.jacks.Length+tires.Count;
            if(count>PitSnapshot.MaxObjects || session.jacks.Length>Players-Jacks) return;
            var objects=new PitObjectState[count];
            int n=0;
            var focus=guest.ActionItem;
            void Add(Component item,int id)
            {
                if(item) objects[n++]=Sample(item,(ushort)id,item==focus);
            }
            Add(session.hands,Players+roster.Find(host).Slot);
            Add(guest,Players+roster.Find(remote).Slot);
            Add(session.gun,Gun);
            if(session.Air.Shared) Add(session.Air.Spare,Spare);
            for(int i=0;i<session.jacks.Length;i++) Add(session.jacks[i],Jacks+i);
            for(int i=0;i<tires.Count;i++) Add(tires[i],Tires+i);
            if(n!=count) return; // incomplete reset frame
            try { transmit(PitSnapshot.Encode(epoch,++tick,objects)); }
            catch(ArgumentException) { /* Keep the last complete frame during invalid physics poses. */ }
        }

        internal void Unbind()
        {
            enabled=false;
            if(guest) guest.CheckRemoteAction=null;
            transmit=null;
            stream=null;
        }
    }
}
