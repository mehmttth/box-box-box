using System;

namespace BoxBoxBox
{
    public static class AuthorityChecks
    {
        public static int GunPasses()
        {
            int n=0;
            void Check(bool ok,string name)
            {
                if(!ok) throw new InvalidOperationException("Gun pass: "+name);
                n++;
            }
            bool Aim(float square=4,float ahead=2,float speed=36,float closing=12,float reach=4.5f,bool clear=true)
                => GunPass.Incoming(square,ahead,speed,closing,reach,clear);
            Check(Aim() && Aim(14.0625f,3.75f,36,22.5f),"incoming and outer limit");
            Check(!Aim(14.44f,3.8f) && !Aim(reach:1.95f),"cap and shorter scene reach");
            Check(!Aim(1,.9f) && !Aim(9,2.94f),"narrow near cone and far lateral cap");
            Check(!Aim(ahead:-2) && !Aim(.01f,.1f),"behind or inside eye");
            Check(!Aim(clear:false),"occluded");
            Check(!Aim(closing:-12) && !Aim(closing:2) && !Aim(speed:.81f),"outgoing, glancing and stalled");
            Check(!Aim(speed:float.NaN) && !Aim(closing:float.PositiveInfinity) && !Aim(reach:float.NaN),"invalid flight");
            GunPass pass=default;
            Check(pass.TryClaim(1,0,true,false) && !pass.TryClaim(2,0,true,true),"one ordinary pickup");
            pass.Release(1,true,1);
            Check(!pass.Offered(2,1.01f) && !pass.Offered(2,2.7f),"no launch-frame or expired catch");
            Check(!pass.TryClaim(1,1.5f,true,true) && !pass.TryClaim(0,1.5f,true,true),"no self or stranger");
            Check(!pass.TryClaim(2,1.2f,false,true) && !pass.TryClaim(2,1.2f,true,false),"empty hands and live aim");
            Check(pass.TryClaim(2,1.2f,true,Aim()) && pass.Held && !pass.Flying &&
                !pass.TryClaim(1,1.2f,true,true),"atomic catch");
            pass.Release(2,true,2);
            Check(pass.TryClaim(1,2.2f,true,Aim()),"return pass");
            pass.Release(1,true,3);
            pass.End(false);
            Check(pass.Flying && !pass.TryClaim(2,3.1f,true,true),"no catch or pickup after wall or disconnect");
            pass.End(true);
            Check(!pass.TryClaim(1,3.15f,true,true) && pass.TryClaim(1,3.31f,true,false),"short bounce self lock then normal pickup");
            pass.Release(1,false,4);
            Check(!pass.TryClaim(2,4.3f,true,true),"joining guest cannot inherit old offer");
            pass.Release(0,false,4.4f);
            Check(!pass.Flying && pass.TryClaim(2,4.4f,true,false),"recovery or reset returns ordinary pickup");

            const ulong host=60,guest=61,epoch=123;
            var seats=new PitAuthority(host,2,PitRole.Mechanic);
            Check(seats.Assign(host,guest,1,PitRole.Mechanic) && seats.SetReady(guest,true) && seats.Start(host,epoch),"duo");
            var wire=new PitInputStream(seats,guest);
            var replica=new PitReplica(host,epoch);
            var versions=new PitVersions();
            uint tick=0;
            var keys=new byte[18]; keys[0]=keys[1]=8;
            foreach(ushort id in new[]{PitLayout.Gun,PitLayout.Spare})
            {
                pass.Release(1,true,5);
                uint Observe() => versions.Observe(id,1,0,PitLayout.GunFlying,pass.Lifetime);
                var obj=new PitObjectState{Id=id,Qw=1,Flags=PitFocus.Highlight|PitLayout.GunFlying,Revision=Observe()};
                Check(replica.Apply(host,PitSnapshot.Encode(epoch,++tick,new[]{obj})) &&
                    replica.TryGet(id,out var live) && PitLayout.GunPrompt(live,guest)=="TABANCAYI YAKALA","focused snapshot");
                var input=replica.Input(keys);
                Check(wire.Accept(guest,input,5,false,out _) && !wire.Accept(guest,input,5,false,out _),"single E packet");
                wire.NextFrame();
                Check(wire.PendingGun==id && pass.TryClaim(2,5.2f,true,Aim()),"live receiver");
                // The feed observed neither the intervening pickup nor the rethrow.
                pass.Release(2,true,5.3f);
                Check(Observe()!=obj.Revision && !wire.Consume(id,Observe()) && wire.PendingGun==0,"reject identical-looking later flight");
                obj.Revision=Observe();
                Check(replica.Apply(host,PitSnapshot.Encode(epoch,++tick,new[]{obj})) &&
                    wire.Accept(guest,replica.Input(keys),6,false,out _),"new focus");
                wire.NextFrame();
                pass.End(false);
                Check(!wire.Consume(id,Observe()),"disarm invalidates flight before landing");
                Check(wire.Accept(guest,replica.Input(keys),7,false,out _),"delayed request");
                wire.NextFrame(); wire.Interrupt();
                Check(!wire.Consume(id,obj.Revision) && wire.PendingGun==0,"route loss cancels intent");
                pass.Release(1,true,8);
                obj.Revision=Observe();
                Check(replica.Apply(host,PitSnapshot.Encode(epoch,++tick,new[]{obj})) &&
                    wire.Accept(guest,replica.Input(keys),8,false,out _),"fresh pass after recovery");
                wire.NextFrame();
                Check(wire.Consume(id,Observe()) && pass.TryClaim(2,8.2f,true,Aim()) &&
                    !wire.Consume(id,obj.Revision),"duo focus and current aim claim exactly once");
                obj.Flags=PitLayout.GunCaught; obj.Owner=guest;
                Check(PitLayout.GunNotice(obj,guest)!=null && PitLayout.GunNotice(obj,host)==null &&
                    PitLayout.GunPrompt(obj,host)==null,"only holder gets acknowledgement");
                obj.Flags=PitLayout.GunMissed;
                Check(PitLayout.GunNotice(obj,guest)=="TABANCA HEDEFİ DEĞİŞTİ","stale feedback");
            }
            return n;
        }

        public static int Run()
        {
            int n=0;
            void Check(bool ok,string title)
            {
                if(!ok) throw new InvalidOperationException(title);
                n++;
            }
            const ulong host=45, engineer=46, a=47, b=48, run=12345;
            var h=new PitAuthority(host,4,PitRole.Pilot);
            Check(!h.Assign(a,b,1,PitRole.Mechanic) && !h.Assign(host,a,1,PitRole.Pilot),"host allocates unique role");
            Check(h.Assign(host,engineer,1,PitRole.Engineer) && !h.Assign(host,a,1,PitRole.Mechanic),"slot occupied");
            Check(h.Assign(host,a,2,PitRole.Mechanic) && h.Assign(host,b,3,PitRole.Mechanic),"independent mechanics");
            Check(!h.Assign(host,b,4,PitRole.Mechanic) && !h.SetReady(99,true),"outsiders");
            Check(h.Find(a).Slot==2 && h.Find(b).Role==PitRole.Mechanic && !h.Find(b).Ready,"identity");
            var v=new PitVersions();
            var rev=v.Observe(1,1,0,0);
            var snapshot=PitSnapshot.Encode(run,1,new[]{
                new PitObjectState{Id=1,Revision=rev,Qw=1,Flags=PitFocus.Highlight},
                new PitObjectState{Id=100,Revision=v.Observe(100,1,0,0),Qw=1}
            });
            var r=new PitReplica(host,run);
            Check(r.Apply(host,snapshot) && PitFocus.From(r).Matches(1,rev),"guest reads item and version");
            var keys=new byte[18];
            keys[0]=keys[1]=8;
            var msg=PitCommand.Encode(run,1,PitFocus.From(r),keys);
            bool Receive(ulong sender,byte[] packet) => h.Receive(sender,packet,51,out _,out _);
            Check(!Receive(a,msg) && !h.Start(host,run),"waiting");
            Check(h.SetReady(a,true) && h.SetReady(b,true) && !h.Start(host,run),"engineer pending");
            Check(h.SetReady(engineer,true) && !h.Start(b,run) && h.Start(host,run),"only host starts");
            Check(!h.SetReady(a,false) && !h.Start(host,run+1),"frozen roster");
            Check(!Receive(99,msg) && !Receive(engineer,msg) && !Receive(host,msg),"role gate");
            Check(!Receive(a,PitCommand.Encode(run+1,1,default,keys)) && !Receive(a,new byte[18]),"wrong run and legacy");
            Check(!Receive(a,null) && !Receive(a,new byte[41]),"invalid length");
            var invalid=(byte[])msg.Clone();
            BitConverter.TryWriteBytes(invalid.AsSpan(24),float.NaN);
            Check(!Receive(a,invalid) && h.Find(a).LastSequence==0,"non-finite command cannot advance cursor");
            Check(h.Receive(a,msg,52,out var input,out var focus) && input[0]==8 && input[1]==8 &&
                focus.Matches(1,v.Observe(1,1,0,PitFocus.Highlight)),"accepted grab");
            Check(!Receive(a,msg) && h.Find(a).LastSeen==52 && h.Find(b).LastSequence==0,"repeat has no side effects");
            var owned=v.Observe(1,1,a,0);
            Check(h.Receive(b,msg,53,out _,out var other) && !other.Matches(1,owned),"same sequence, competing grab rejected");
            Check(!other.Matches(100,rev) && !other.Matches(1,v.Observe(1,1,0,0)),"changed target and dropped gun");
            uint wheel=v.Observe(100,1,0,0);
            Check(wheel!=v.Observe(100,2,0,0),"new bay invalidates old wheel");
            Check(Receive(a,PitCommand.Encode(run,3,default,keys)) && !Receive(a,PitCommand.Encode(run,2,default,keys)),
                "out-of-order input");
            var rejoin=new PitAuthority(host,2);
            Check(rejoin.Assign(host,a,1,PitRole.Mechanic) && !rejoin.Find(a).Ready && rejoin.SetReady(a,true)
                && rejoin.Start(host,run+1) && !rejoin.Receive(a,msg,55,out _,out _),"rejoin rejects old epoch");
            var wire=new PitInputStream(rejoin,a);
            var view=new PitReplica(host,run+1);
            bool Take(byte[] bytes,bool paused=false) => wire.Accept(a,bytes,56,paused,out _);
            var badKeys=new byte[18];
            badKeys[0]=128;
            Check(!Take(badKeys),"legacy reserved bit");
            badKeys[0]=0;
            badKeys[1]=8;
            Check(!Take(badKeys),"legacy E edge without button");
            badKeys[1]=0;
            BitConverter.TryWriteBytes(badKeys.AsSpan(10),float.NaN);
            Check(!Take(badKeys),"legacy invalid look");
            Check(view.Input(keys)==keys && Take(keys) && !wire.Negotiated,"legacy controls until first snapshot");
            Check(!view.Apply(b,snapshot) && !view.Apply(host,snapshot) && view.Input(keys)==keys,"stale snapshot cannot upgrade");
            Check(view.Apply(host,PitSnapshot.Encode(run+1,0,new[]{new PitObjectState{
                Id=100,Revision=9,Flags=PitFocus.Highlight,Qw=1}})) && view.Synced,"sync at tick zero");
            var first=view.Input(keys);
            Check(Take(first) && wire.Negotiated && !Take(keys) && !Take(first),"upgrade once, no fallback replay");
            Check(!wire.Consume(100,9),"current frame has no E yet");
            wire.NextFrame();
            Check(Take(view.Input(new byte[18])) && wire.Consume(100,9) && !wire.Consume(100,9),"next frame E consumed once");
            Check(Take(view.Input(keys)) && Take(view.Input(new byte[18])),"press then release in one frame");
            wire.NextFrame();
            Check(!wire.Consume(100,10) && !wire.Consume(100,9),"stale grab spent");
            Check(Take(view.Input(keys),true),"paused heartbeat");
            wire.NextFrame();
            Check(!wire.Consume(100,9),"pause clears interaction");
            Check(!wire.Accept(b,first,57,false,out _),"sender mismatch");

            // The two player records carry versioned actions without changing
            // their owners or the visual grip bits. Feed the actual input stream.
            foreach(MechanicAction action in Enum.GetValues(typeof(MechanicAction)))
            {
                foreach(HoldMode grip in Enum.GetValues(typeof(HoldMode)))
                {
                    int packed=PitLayout.MechanicFlags(grip,action);
                    if((packed&PitFocus.Highlight)!=0 || PitLayout.Grip(packed)!=grip ||
                       PitLayout.ReadAction(packed|PitFocus.Highlight)!=action)
                        throw new InvalidOperationException("Mechanic flags: "+action+" "+grip);
                }
                Check((PitLayout.Label(action)==null)==(action==MechanicAction.None),"prompt "+action);
            }
            uint Sequence(ushort id, MechanicAction action) => v.Observe(id,2,id==PitLayout.Players?host:a,
                PitLayout.MechanicFlags(HoldMode.Empty,action));
            uint tick=1;
            void Queue(ushort id,MechanicAction action)
            {
                var state=new PitObjectState{Id=id,Owner=id==PitLayout.Players?host:a,Qw=1,
                    Revision=Sequence(id,action),Flags=(byte)(PitLayout.MechanicFlags(HoldMode.Empty,action)|PitFocus.Highlight)};
                if(!view.Apply(host,PitSnapshot.Encode(run+1,tick++,new[]{state})) || !Take(view.Input(keys)))
                    throw new InvalidOperationException("action round trip "+action);
                wire.NextFrame();
            }
            const ushort friend=PitLayout.Players, self=PitLayout.Players+1;
            Queue(friend,MechanicAction.Recover);
            Check(!wire.Consume(friend,Sequence(friend,MechanicAction.Push)),"old rescue cannot push");
            Queue(friend,MechanicAction.Helmet);
            Check(!wire.Consume(friend,Sequence(friend,MechanicAction.Recover)),"helmet gone");
            Queue(friend,MechanicAction.Support);
            Check(!wire.Consume(friend,Sequence(friend,MechanicAction.StopSupport)),"no accidental toggle");
            Queue(self,MechanicAction.TakeFoam);
            Check(!wire.Consume(self,Sequence(self,MechanicAction.TakeAir)),"different pressure tool");
            Queue(self,MechanicAction.TakeAir);
            Check(!wire.Consume(self,Sequence(self,MechanicAction.ReturnAir)),"no pickup as return");
            Queue(friend,MechanicAction.Untangle);
            Check(!wire.Consume(0,0),"help cannot become untracked interaction");
            Queue(friend,MechanicAction.CoolGun);
            uint rescue=Sequence(friend,MechanicAction.CoolGun);
            Check(wire.Consume(friend,rescue) && !wire.Consume(friend,rescue),"help once only");
            Queue(self,MechanicAction.ReturnFoam);
            Check(wire.Consume(self,Sequence(self,MechanicAction.ReturnFoam)),"return held extinguisher");
            Queue(friend,MechanicAction.Recover);
            var pending=view.Input(keys);
            Check(Take(pending),"second help request queued");
            wire.Interrupt();
            uint help=Sequence(friend,MechanicAction.Recover);
            Check(!wire.Consume(friend,help),"disconnect clears current rescue");
            wire.NextFrame();
            Check(!wire.Consume(friend,help) && !Take(pending) && !Take(keys),"disconnect clears queued rescue but retains sequence and protocol");
            Queue(friend,MechanicAction.Recover);
            Check(wire.Consume(friend,help),"new rescue after interruption");

            RemoteThrowGate gate=default;
            int last=0;
            int Send(int buttons,bool active=true,bool delivered=true)
            {
                int held=gate.Filter(buttons,last,active);
                var raw=new byte[18];
                raw[0]=(byte)held;
                raw[1]=(byte)(held & ~last);
                if(!delivered) return held;
                if(!wire.Accept(a,view.Input(raw),56,false,out var received))
                    throw new InvalidOperationException("filtered controls rejected");
                last=received[0];
                return last;
            }
            Check(Send(32)==32 && Send(0)==0,"ordinary throw releases without cancel");
            Check(Send(32)==32 && Send(0,false,false)==64 && Send(0,false)==64,"retry dropped cancel");
            Check(Send(0,false)==0 && Send(33)==1,"overlay idle is not physical Q-up, sprint works");
            Check(Send(0)==0 && Send(32)==32,"release rearms Q");
            gate.Interrupt(last);
            Check(Send(32)==64 && Send(32)==0,"focus break between two sends");
            Check(Send(0)==0 && Send(96)==96,"explicit cancel still available");
            RemoteThrowGate hostGate=default, partnerGate=default;
            hostGate.Interrupt(32);
            Check(hostGate.Filter(32,0,true)==0 && partnerGate.Filter(32,0,true)==32,"timeout suppresses only interrupted mechanic");
            Check(hostGate.Filter(0,0,true)==0 && hostGate.Filter(32,0,true)==32,"fresh charge after timeout");
            return n;
        }
    }
}
