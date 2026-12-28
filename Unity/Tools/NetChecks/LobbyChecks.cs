using System;

namespace BoxBoxBox
{
    public static class LobbyChecks
    {
        public static int Run()
        {
            int count=0;
            void Check(bool ok,string title)
            {
                if(!ok) throw new InvalidOperationException(title);
                ++count;
            }

            var h=new DuoLobby();
            var g=new DuoLobby();
            h.Join(true);
            g.Join(false);
            string run=null;
            bool Publish(string value) { run=value; return true; }
            Check(h.PollDue(0) && !h.PollDue(.2f) && h.PollDue(.41f),"member polling interval");
            Check(h.ObserveMember(g.MemberData) && !h.CanStart && !h.Toggle(),"initial seats");
            Check(!h.Start(21,Publish) && !g.Start(21,Publish) && run==null,"no early start");
            Check(h.Epoch==0 && !h.AllowsState(true,null),"no early snapshot");
            for(int second=0;second<=45;second++)
                if(h.TimedOut(second) || g.TimedOut(second) || h.SendFrames || g.SendInput ||
                    g.SendFrames || h.SendInput || h.Playing || g.Playing)
                    throw new InvalidOperationException("waiting sent traffic or timed out");
            ++count;
            Check(g.Toggle() && h.ObserveMember(g.MemberData) && h.CanStart,"ready observed");
            string stale=g.MemberData.Substring(0,32);
            Check(g.Toggle() && !g.ObserveRun(stale,46) && h.ObserveMember(g.MemberData) && !h.CanStart,"withdraw");
            Check(g.Toggle() && !g.ObserveRun(stale,47) && h.ObserveMember(g.MemberData),"old ticket invalidated");
            Check(!g.Start(47,Publish) && !h.ObserveRun(stale,47) && run==null,"only host starts");
            Check(!h.Start(47,_=>false) && !h.Playing && h.CanStart,"publish failed");
            Check(h.ObserveMember("bad") && !h.CanStart && !h.Start(47,Publish),"invalid metadata");
            Check(h.ObserveMember(g.MemberData) && h.Start(48,Publish) && !g.SendInput,"host starts first");
            Check(g.ObserveRun(run,49) && g.SendInput && h.SendFrames && !h.SendInput && !g.SendFrames,"directions");
            Check(h.Epoch!=0 && h.Epoch==g.Epoch && !h.AllowsState(false,g.Run) &&
                !h.AllowsState(true,null) && !g.AllowsState(true,h.Run) && h.AllowsState(true,g.Run),
                "host and current guest opt in");
            string firstTicket=run;
            Check(!h.Start(49,Publish) && !g.Toggle() && !g.ObserveRun(run,49),"one start per seat");
            Check(!h.TimedOut(68) && h.TimedOut(68.1f) && !g.TimedOut(68.1f),"timeout since actual start");
            g.Packet(68.5f);
            Check(!g.TimedOut(88.5f) && g.TimedOut(89),"valid packet extends lifetime");
            g.Leave();
            Check(!g.Ready && !g.SendInput && !g.Toggle() && !g.TimedOut(100),"guest leaves");
            g.Join(false);
            Check(!g.ObserveRun(run,101) && !h.ObserveMember(g.MemberData),"old host run torn down");
            h.Leave();
            Check(!h.Playing && !h.SendFrames && !h.Ready && !h.CanStart,"host cleanup");
            h.Join(true);
            Check(h.ObserveMember(g.MemberData) && !h.CanStart && !g.Ready,"rejoin reset");
            Check(g.Toggle() && !g.ObserveRun(run,102) && h.ObserveMember(g.MemberData) &&
                h.Start(102,Publish) && g.ObserveRun(run,103),"new run");
            Check(!h.AllowsState(true,firstTicket) && h.AllowsState(true,g.Run),"old subscription rejected");
            return count;
        }
    }
}
