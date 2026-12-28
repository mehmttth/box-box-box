using System;

namespace BoxBoxBox
{
    public static class CrewRoomChecks
    {
        public static int Run()
        {
            int n=0;
            void Check(bool ok,string title)
            {
                if(!ok) throw new InvalidOperationException("Crew room: "+title);
                n++;
            }
            const ulong pilot=95, engineer=96, left=97, right=98, outside=99;
            var room=new PitCrewRoom(pilot);
            bool Route(ulong id,byte[] data) => room.Route(id,data,10,out _);
            bool GuestsReady() => room.SetReady(engineer,true) && room.SetReady(left,true) && room.SetReady(right,true);
            Check(room.Member(0)==pilot && room.Ready(pilot) && !room.Playing && !room.Closed,"initial host");
            Check(!room.Assign(left,engineer,1) && !room.Assign(pilot,left,0) && !room.Assign(pilot,0,1)
                && !room.Assign(pilot,right,4) && !room.Assign(pilot,left,-1),"host controls seats");
            Check(room.Assign(pilot,engineer,1) && !room.Assign(pilot,engineer,2)
                && !room.Assign(pilot,left,1) && room.Assign(pilot,left,2),"unique identities and slots");
            Check(!room.Start(pilot) && !room.SetReady(outside,true) && !Route(pilot,PitCrewRoom.Drive(1,1,0,1,0)),
                "incomplete roster");
            Check(room.Assign(pilot,right,3) && GuestsReady() && room.SetReady(right,false) && !room.Start(pilot),
                "withdrawn ready");
            Check(room.SetReady(right,true) && !room.Start(engineer) && room.Start(pilot) && room.Playing,
                "only host starts");
            ulong run=room.Epoch;
            Check(run!=0 && !room.Start(pilot) && !room.SetReady(left,false) && !room.Leave(outside)
                && room.Epoch==run,"run stable until member departure");
            var drive=PitCrewRoom.Drive(run,1,-.5f,.75f,.125f);
            var call=PitCrewRoom.Call(run,1,true);
            var keys=new byte[18];
            keys[0]=keys[1]=8;
            var grab=PitCommand.Encode(run,1,new PitFocus(100,3),keys);
            Check(!Route(outside,drive) && !Route(outside,call) && !Route(outside,grab),"outsider blocked");
            Check(!Route(pilot,grab) && !Route(pilot,call) && !Route(engineer,drive) && !Route(engineer,grab)
                && !Route(left,drive) && !Route(right,call),"role mismatch");
            Check(!Route(pilot,null) && !Route(engineer,new byte[15]) && !Route(right,keys)
                && !Route(pilot,new byte[29]),"no truncated, raw or oversized packet");
            bool Corrupt(int offset,float value)
            {
                var data=(byte[])drive.Clone();
                BitConverter.TryWriteBytes(data.AsSpan(offset),value);
                return !Route(pilot,data);
            }
            Check(Corrupt(16,float.NaN) && Corrupt(20,float.PositiveInfinity) && Corrupt(24,-.1f)
                && Corrupt(16,1.01f) && Corrupt(20,1.01f) && Corrupt(24,1.01f),"drive ranges");
            var invalid=(byte[])call.Clone();
            invalid[16]=2;
            Check(!Route(engineer,invalid),"call boolean");
            invalid=(byte[])drive.Clone();
            invalid[3]++;
            Check(!Route(pilot,invalid),"protocol version");
            invalid=(byte[])call.Clone();
            Array.Clear(invalid,12,4);
            Check(!Route(engineer,invalid) && !room.Route(left,grab,float.NaN,out _),"zero sequence or invalid time");
            Check(room.Route(pilot,drive,10,out var d) && d.Role==PitRole.Pilot && d.Sender==pilot && d.Slot==0
                && d.Steer==-.5f && d.Throttle==.75f && d.Brake==.125f && d.Sequence==1,"pilot drive");
            Check(room.Route(engineer,call,10,out var e) && e.Role==PitRole.Engineer && e.Box && e.Slot==1,
                "engineer requests pit");
            Check(room.Route(left,grab,10,out var a) && room.Route(right,grab,10,out var b)
                && a.Role==PitRole.Mechanic && b.Role==a.Role && a.Slot==2 && b.Slot==3
                && a.Focus.Matches(100,3) && b.Controls[0]==8 && a.Controls!=b.Controls,"independent mechanic streams");
            Check(!Route(pilot,drive) && !Route(engineer,call) && !Route(left,grab) && !Route(right,grab),"duplicate commands");
            Check(room.Route(engineer,PitCrewRoom.Call(run,4,false),11,out var cancel) && !cancel.Box
                && !room.Route(engineer,PitCrewRoom.Call(run,3,true),12,out _),"ordered call cancellation");
            Check(room.Leave(right) && !room.Playing && !room.Ready(left) && !room.Ready(engineer)
                && room.Member(3)==0 && !Route(pilot,drive),"disconnect resets run and guest readiness");
            Check(room.Assign(pilot,right,3) && !room.Ready(right) && !room.Start(pilot)
                && GuestsReady() && room.Start(pilot) && room.Epoch!=0 && room.Epoch!=run,"fresh run on rejoin");
            Check(!Route(pilot,drive) && !Route(engineer,call) && !Route(left,grab) && !Route(right,grab),"stale run");
            Check(Route(pilot,PitCrewRoom.Drive(room.Epoch,1,0,0,1)) && Route(engineer,PitCrewRoom.Call(room.Epoch,1,true))
                && Route(right,PitCommand.Encode(room.Epoch,1,default,keys)),"sequences restart");
            Check(room.Leave(pilot) && room.Closed && !room.Playing && !room.Start(pilot) && !room.Leave(left)
                && !room.Assign(pilot,outside,1) && !room.SetReady(right,true) && !Route(right,grab),"host closes room");
            return n;
        }
    }
}
