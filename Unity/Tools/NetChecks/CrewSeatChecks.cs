using System;

namespace BoxBoxBox
{
    public static class CrewSeatChecks
    {
        public static int Run()
        {
            int count=0;
            void Check(bool ok,string label)
            {
                if(!ok) throw new InvalidOperationException("Crew seats: "+label);
                ++count;
            }
            const ulong owner=10, engineer=11, left=12, right=13;
            var h=new CrewSeats(owner,owner);
            var e=new CrewSeats(owner,engineer);
            var a=new CrewSeats(owner,left);
            var b=new CrewSeats(owner,right);
            var all=new[]{owner,engineer,left,right};
            var sorted=new[]{right,left,engineer,owner};
            string Read(ulong id) => id==engineer ? e.LocalData : id==left ? a.LocalData : b.LocalData;
            bool PollGuests() => e.Poll(sorted,null,h.Roster) && a.Poll(all,null,h.Roster) && b.Poll(all,null,h.Roster);
            bool AllReady() => PollGuests() && e.ToggleReady() && a.ToggleReady() && b.ToggleReady()
                && h.Poll(all,Read,null) && h.CanStart;
            Check(h.LocalSlot==0 && h.LocalReady && !h.ToggleReady() && !h.Start() && !e.ToggleReady(),"initial state");
            Check(h.Poll(new[]{engineer,owner},Read,null) && h.Member(1)==engineer &&
                !h.Start() && e.Poll(new[]{owner,engineer},null,h.Roster) && e.ToggleReady(),"first guest engineer");
            Check(h.Poll(all,Read,null) && PollGuests() && !e.LocalReady && e.LocalSlot==1
                && a.LocalSlot==2 && b.LocalSlot==3,"roster change clears stale ready");
            Check(h.Poll(sorted,Read,null) && h.Member(1)==engineer && h.Member(3)==right &&
                h.Roster.Length<1024 && h.Member(-1)==0 && !h.Ready(4),"stable host slots");
            Check(!a.Start() && !e.CanStart && !e.Hosting && e.Room==null && h.Room!=null,"only owner can start");
            Check(AllReady() && h.Ready(1) && h.Ready(2) && h.Ready(3),"all member acknowledgements");
            Check(h.Weather==RaceWeather.Dry && !h.SelectWeather(RaceWeather.Dry) &&
                !e.SelectWeather(RaceWeather.Rain) && !h.SelectWeather((RaceWeather)3) && h.CanStart,
                "only host can select supported weather");
            string oldRoster=h.Roster;
            Check(h.SelectWeather(RaceWeather.Rain) && !h.CanStart && h.Poll(all,Read,null) && !h.CanStart,
                "weather changes invalidate ready and delayed old tickets");
            Check(PollGuests() && !a.LocalReady && e.Weather==RaceWeather.Rain &&
                a.Weather==h.Weather && b.Weather==h.Weather,"new conditions visible to all seats");
            Check(!a.Poll(all,null,oldRoster) && !b.Poll(all,null,h.Roster.Replace("C2|","C1|")),
                "old roster and old schema rejected");
            Check(!e.Poll(all,null,h.Roster.Substring(0,237)+"2") &&
                !b.Poll(all,null,h.Roster.Substring(0,237)+"3"),"weather locked to valid generation");
            Check(AllReady(),"reconfirm rain");
            string staleSeat=a.LocalData;
            Check(a.ToggleReady() && a.ToggleReady() && a.LocalData!=staleSeat,"fresh nonce on withdrawal");
            Check(h.Poll(all,id=>id==left ? "bad" : Read(id),null) && !h.Start(),"invalid member data blocks start");
            Check(h.Poll(all,Read,null) && h.CanStart && !h.Start(_=>false) && !h.Playing && !h.CanStart,
                "publication failure closes tentative run");
            Check(AllReady(),"reconfirm after failed start");
            string published=null;
            Check(h.Start(text=>{ published=text; return true; }) && h.Playing && h.Epoch!=0 &&
                published==h.Roster && h.Room.Epoch==h.Epoch && !h.Start(),"single published start");
            Check(PollGuests() && a.Epoch==h.Epoch && b.Epoch==h.Epoch && e.Epoch==h.Epoch
                && !e.ToggleReady() && !a.Start(),"same epoch on all peers");
            Check(h.Poll(sorted,Read,null) && PollGuests() && h.Roster==published,"repeated poll preserves play");
            Check(!h.SelectWeather(RaceWeather.Dry) && h.Roster==published && h.Weather==RaceWeather.Rain,
                "no mid-race override");
            var old=h.Room;
            ulong first=h.Epoch;
            Check(old.Route(engineer,PitCrewRoom.Call(first,1,true),2,out var call) && call.Box,"host routing");
            h.ResetRun();
            Check(!h.Playing && old.Closed && !h.CanStart && h.Member(2)==left && !h.Ready(2)
                && PollGuests() && !e.LocalReady && !b.Playing,"host reset preserves roles and clears ready");
            Check(!a.Poll(all,null,published) && !a.Playing && !h.Start(),"old start after reset");
            Check(AllReady() && h.Start() && h.Epoch!=first && PollGuests(),"restart new epoch");
            var oldGuest=b;
            b=new CrewSeats(owner,right);
            Check(b.LocalData!=oldGuest.LocalData && !b.Poll(all,null,h.Roster) && !b.Playing,"rejoined ID misses old run");
            Check(h.Poll(all,Read,null) && !h.Playing && !h.CanStart && PollGuests() &&
                !e.LocalReady && !b.LocalReady,"new nonce tears down active run");
            Check(AllReady() && h.Start() && a.ToggleReady() && a.ToggleReady() &&
                !a.Poll(all,null,h.Roster) && !a.Playing,"withdrawal beats delayed start");
            Check(h.Poll(all,Read,null) && !h.Playing && AllReady() && h.Start() && PollGuests(),"recover delayed start");
            var partial=new[]{owner,engineer,right};
            Check(!e.Poll(partial,null,h.Roster) && !e.Playing && h.Poll(partial,Read,null)
                && !h.Playing && h.Member(2)==0 && h.Member(3)==right,"departure disables stream");
            Check(h.Poll(all,Read,null) && PollGuests() && !h.Ready(2) && !h.CanStart,"vacancy refill");
            Check(!e.Poll(all,null,h.Roster+"x") && !e.Poll(all,null,null)
                && !e.Poll(all,null,new string('x',1025)),"invalid roster sizes");
            var parts=h.Roster.Split('|');
            parts[6]=parts[5];
            Check(!e.Poll(all,null,string.Join("|",parts)),"duplicate seat");
            parts=h.Roster.Split('|');
            (parts[3],parts[4])=(parts[4],parts[3]);
            Check(!e.Poll(all,null,string.Join("|",parts)),"wrong owner");
            Check(!h.Poll(new[]{owner,left,left},Read,null) && !h.Poll(new[]{left,right},Read,null)
                && !h.Poll(new[]{owner,engineer,left,right,99UL},Read,null),"invalid Steam membership");
            return count;
        }
    }
}
