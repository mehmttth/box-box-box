using System;
using UnityEngine;
using static BoxBoxBox.PitLayout;

namespace BoxBoxBox
{
    // Opt-in host bridge. Capture after PlayerHands (150) and CoopRig (220).
    // Never create a second physics scene or move an object from a guest packet.
    [DefaultExecutionOrder(450)]
    internal sealed class PitStateFeed : MonoBehaviour
    {
        FPSHands hostArms, guestArms;
        Transform core;
        readonly PitVersions versions=new();
        PitStopSession session;
        PlayerHands guest, partner;
        CrewLink crew;
        PitAuthority roster;
        Action<byte[]> transmit;
        ulong epoch, host, remote;
        float next;
        uint tick;
        PitInputStream stream;
        ushort missedGun;
        float missedUntil;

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

        internal void BindMechanic(PitStopSession pit,CrewLink link,bool first,ulong other,ulong self,Action<byte[]> send)
        {
            Bind(pit,null,link.Epoch,other,self,send);
            crew=link;
            guest=first?pit.hands:pit.Guest;
            partner=first?pit.Guest:pit.hands;
            guest.CheckRemoteAction=AllowAction;
        }

        internal bool Interrupt(ulong sender)
        {
            if(remote!=sender) return false;
            stream?.Interrupt();
            if(!guest || !guest.motor.Controls) return false;
            guest.motor.Controls.InterruptRemote();
            return true;
        }

        internal void Feed(CrewLink link,PitCrewAction action)
        {
            if(crew!=link || !guest || !stream.Stage(link,action,session.Paused)) return;
            var keys=action.Controls;
            guest.motor.Controls.Feed(new Vector2(BitConverter.ToSingle(keys,2),BitConverter.ToSingle(keys,6)),
                new Vector2(BitConverter.ToSingle(keys,10),BitConverter.ToSingle(keys,14)),keys[0],keys[1]);
        }

        bool AllowAction()
        {
            var item=FocusItem(out var action);
            ushort id=ItemId(item);
            ushort requested=stream.PendingGun;
            bool ok=stream.Consume(id,id==0?0:Sample(item,id,false,action:action).Revision);
            if(ok) missedGun=0;
            else RejectGun(requested);
            return ok;
        }

        void RejectGun(ushort id)
        {
            if(id==0) return;
            missedGun=id;
            missedUntil=Time.time+1f;
        }

        // A rescue must never turn into a push after automatic recovery.
        // Sample the action at both publication and consumption. PitVersions
        // invalidates the old request on a change without adding wire records.
        Component FocusItem(out MechanicAction action)
        {
            var item=guest.ActionItem;
            action=MechanicAction.None;
            // The other hands can pick up or release this tool earlier in
            // the same frame. Do not advertise a stale catch or ground pickup.
            if(item is WheelGun gun && gun!=guest.Gun &&
                (gun.IsHeld || gun.Flying && !gun.CatchTarget(guest,out _))) return null;
            if(item is Teammate mate)
            {
                action=mate.ActionFor(guest);
                return partner;
            }
            if(item is PressureTool tool)
            {
                action=guest.HeldPressure==tool
                    ? (tool.IsFoam ? MechanicAction.ReturnFoam : MechanicAction.ReturnAir)
                    : (tool.IsFoam ? MechanicAction.TakeFoam : MechanicAction.TakeAir);
                return guest;
            }
            return item;
        }

        ushort ItemId(Component item)
        {
            if(!item) return 0;
            if(item==partner) return Players;
            if(item==guest) return Players+1;
            if(item==session.gun) return Gun;
            if(item==session.car.Fuel) return Can;
            if(item is PitWing)
                for(int i=0;i<6;i++) if(item==Wing(session.car,i)) return (ushort)(Wings+i);
            if(session.Air.Shared && item==session.Air.Spare) return Spare;
            for(int i=0;i<session.jacks.Length;i++) if(item==session.jacks[i]) return (ushort)(Jacks+i);
            var tires=session.SpawnedTires;
            for(int i=0;i<tires.Count;i++) if(item==tires[i]) return (ushort)(Tires+i);
            return 0;
        }

        static bool Holds(PlayerHands player,Component item)
        {
            if(item==player || item==player.Gun || item==player.GrabbedJack ||
               item==player.HeldWing || item==player.HeldFuel) return true;
            if(item is Tire tire)
                for(int i=0;i<player.stack.Count;i++) if(tire==player.stack.Tires[i]) return true;
            return false;
        }

        internal static PitWing Wing(PitCar car,int index) =>
            (index<3 ? car.FrontWing : car.RearWing).Part(index%3);

        PitObjectState Sample(Component item,ushort id,bool focused,int extra=0,MechanicAction action=MechanicAction.None)
        {
            ulong owner=Holds(partner,item)?host:Holds(guest,item)?remote:0;
            int flags=item switch
            {
                Tire t => (int)t.State | (t.IsWorn?8:0) |
                    (t.MountedOn && t.MountedOn.NutTight?16:0) | (t.MountedOn && t.MountedOn.Fitting?32:0),
                FloorJack j => (j.DockedAt?1:0) | (j.Down?2:0),
                WheelGun g => (g.Working?1:0) | (g.Flying?GunFlying:0),
                PlayerHands player => MechanicFlags(player.VisibleMode,action),
                PitWing w => (!w.gameObject.activeInHierarchy?Hidden:0) | (w.Damaged?1:0) |
                    (w.Moving?2:0) | (session.car.WingStop && (w.Damaged ||
                        session.car.RearWing.Wing==w || session.car.FrontWing.Wing==w)?4:0),
                FuelCan fuel => Mathf.RoundToInt(fuel.Level*100),
                WheelHub h => (h.NutTight?1:0) | (h.Tire?2:0) | (h.Fitting?4:0) |
                    (Mathf.RoundToInt(Mathf.Clamp01(h.NutProgress)*15)<<3),
                Camera c => Mathf.Clamp(Mathf.RoundToInt(c.fieldOfView),20,120),
                _ => extra
            };
            // A complete pickup and rethrow can happen between publications.
            // Transient HUD acknowledgement must not invalidate the next E.
            uint revision=versions.Observe(id,session.BayGeneration,owner,(byte)flags,
                item is WheelGun tool ? tool.Lifetime : 0);
            if(item is WheelGun caught && caught.JustCaught) flags|=GunCaught;
            if(id==missedGun && Time.time<missedUntil) flags|=GunMissed;
            var node=item is PitWing part ? part.Model.transform : item.transform;
            var p=node.position;
            var q=node.rotation;
            return new PitObjectState { Id=id,Owner=owner,Revision=revision,
                Flags=(byte)(flags | (focused?PitFocus.Highlight:0)),
                X=p.x,Y=p.y,Z=p.z,Qx=q.x,Qy=q.y,Qz=q.z,Qw=q.w };
        }

        void LateUpdate()
        {
            // GameInput (-100) samples before SteamPit (-80). Pair the next
            // frame's E edge with this frame's accepted input.
            // No E target left when the press arrived, e.g. a pass went by.
            RejectGun(stream.PendingGun);
            stream.NextFrame();
            if(stream.Negotiated && guest && guest.CheckRemoteAction==null) guest.CheckRemoteAction=AllowAction;
            if(!session || !session.Guest || (crew!=null ? !crew.Current : !roster.Playing) || Time.realtimeSinceStartup<next) return;
            next=Time.realtimeSinceStartup+.05f;
            if(crew==null) { guest=session.Guest; partner=session.hands; }
            var tires=session.SpawnedTires;
            var car=session.car;
            if(tires.Count!=TireCount || session.jacks.Length!=JackCount || !car.FrontWing ||
                !car.RearWing || !car.Fuel || car.hubs.Length!=4) return;
            if(!core) core=car.chassis.Find("Body/Core");
            if(!hostArms) hostArms=partner.GetComponentInChildren<FPSHands>();
            if(!guestArms) guestArms=guest.GetComponentInChildren<FPSHands>();
            if(!hostArms || !guestArms || !core) return;
            int count=Records+(session.Air.Shared?1:0);
            var objects=new PitObjectState[count];
            int n=0;
            var focus=FocusItem(out var action);
            void Add(Component item,int id,int extra=0)
            {
                if(item) objects[n++]=Sample(item,(ushort)id,item==focus,extra,
                    item==focus ? action : MechanicAction.None);
            }
            Add(partner,Players);
            Add(guest,Players+1);
            Add(session.gun,Gun);
            if(session.Air.Shared) Add(session.Air.Spare,Spare);
            Add(partner.cam.cam,HostEye);
            Add(guest.cam.cam,Eye);
            Add(hostArms.gripL,Arms); Add(hostArms.gripR,Arms+1);
            Add(guestArms.forearmL,Arms+2); Add(guestArms.forearmR,Arms+3);
            Add(guestArms.gripL,Arms+4); Add(guestArms.gripR,Arms+5);
            Add(core,Body,(int)car.Phase | (car.WingStop?4:0) | (car.ExitBlocked?8:0));
            Add(car.Fuel,Can);
            Add(car.Fuel.Inlet,Port,car.Fuel.Inlet.gameObject.activeInHierarchy?0:Hidden);
            for(int i=0;i<6;i++) Add(Wing(car,i),Wings+i);
            for(int i=0;i<4;i++) Add(car.hubs[i],Hubs+i);
            for(int i=0;i<session.jacks.Length;i++)
            {
                var jack=session.jacks[i];
                Add(jack,Jacks+i);
                Add(jack.handle,JackParts+i*3);
                Add(jack.liftArm,JackParts+i*3+1);
                Add(jack.saddle,JackParts+i*3+2);
            }
            for(int i=0;i<tires.Count;i++)
            {
                Add(tires[i],Tires+i);
                Add(tires[i].centerLock,Nuts+i,tires[i].State==TireState.OnHelmet?Hidden:0);
            }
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
