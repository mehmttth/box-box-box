using System;

namespace BoxBoxBox
{
    public static class RaceLoopChecks
    {
        public static int Run()
        {
            int checks=0;
            void Check(bool ok,string name)
            {
                if(!ok) throw new InvalidOperationException("Race loop: "+name);
                checks++;
            }
            var loop=new RaceLoop();
            void Start(bool team)
            {
                loop.Start(team);
                loop.Tick(2.99f);
                Check(loop.Mode==RaceMode.Grid && loop.Elapsed==0 && !loop.Serviced,"grid resets race");
                loop.Tick(.02f);
                Check(loop.Mode==RaceMode.Driving && loop.Elapsed==0,"green light");
            }
            Start(true);
            Check(loop.Laps==10 && loop.FinishAt==16000 && loop.WearScale<1,"team format");
            Check(loop.InitialFuel-RaceLoop.Entry*loop.FuelRate(0)<60,"real refuel on first stop");
            Check(100-(loop.FinishAt-RaceLoop.Box)*loop.FuelRate(1)>0,"first stop reaches flag even at full load");
            Check(RaceLoop.ToEntry(0)==1360 && RaceLoop.ToEntry(1360)==1600 &&
                RaceLoop.ToEntry(2*1600+1359)==1,"entry distance wraps");
            Check(!loop.Resume(5) && loop.AccountService(10)==0,"cannot skip stop");
            Check(!RaceLoop.NearGate(1045,5) && RaceLoop.NearGate(1046,5),"approach information limited to last 315 metres");
            Check(!RaceLoop.NearGate(1359,3.64f) && RaceLoop.NearGate(1359,3.65f) &&
                RaceLoop.NearGate(1359,7.45f) && !RaceLoop.NearGate(1359,7.46f),"only physical entry lane gets a gate sign");
            Check(!RaceLoop.NearGate(1360,5) && RaceLoop.NearGate(2959,5),"gate clears at line and returns next lap");
            Check(loop.Cross(1359,1360,5,28)==RaceEvent.Missed,"speed limit");
            Check(loop.Cross(2959,2960,3.64f,14)==RaceEvent.Missed,"manual lane");
            Check(loop.Cross(2960,2961,5,14)==RaceEvent.None,"no late magnet");
            Check(loop.Cross(15999,16000,5,28)==RaceEvent.ExtraLap && loop.FinishAt==17600,"miss costs lap");
            Check(loop.Cross(17359,17360,3.65f,100f/3.6f)==RaceEvent.Entered &&
                loop.Mode==RaceMode.Parking && loop.PitOrigin==16000,"legal last chance");
            Check(!loop.Park(17434,5.35f,0,.1f) && !loop.Park(17430,7,0,.1f),"long and wide");
            bool Hold(float speed) => loop.Park(17430,5.35f,speed,.1f);
            Check(!Hold(0) && !Hold(0) && !Hold(0) && !Hold(-.5f),"reversing resets stop");
            Check(!Hold(0) && !Hold(0) && !Hold(0) && Hold(0) && !Hold(0),"single confirmed stop");
            loop.Tick(12);
            Check(loop.Mode==RaceMode.Service && loop.Elapsed==0,"no driving clock in garage");
            Check(loop.AccountService(5)==5 && loop.AccountService(5)==0 &&
                loop.AccountService(3)==0 && loop.AccountService(float.NaN)==0,"monotonic service clock");
            Check(!loop.Resume(4) && loop.Resume(9) && !loop.Resume(11) && loop.Elapsed==9 &&
                loop.ServiceTime==9 && loop.Serviced && loop.Mode==RaceMode.Driving,"exit charges only remainder");
            Check(loop.Cross(17599,17600,0,50)==RaceEvent.Flag && loop.Mode==RaceMode.Finish,"extra lap flag");
            loop.Tick(1);
            Check(loop.Elapsed==9 && loop.AccountService(14)==0,"flag freezes clock");
            loop.Cancel();
            Check(loop.Mode==RaceMode.Off && !loop.Resume(10),"cancel is terminal");
            Start(false);
            Check(loop.Laps==3 && loop.FinishAt==4800 && loop.InitialFuel==72 && loop.WearScale==1 &&
                loop.FuelRate(0)==.011f && loop.FuelRate(1)==.013f,"solo tuning unchanged");
            Check(loop.Cross(1359,1360,5,20)==RaceEvent.Entered,"solo parking");
            for(int n=0;n<4;n++) loop.Park(1430,5,0,.1f);
            Check(loop.Resume(42) && loop.Elapsed==42 && loop.Cross(2959,2960,5,20)==RaceEvent.None &&
                loop.Cross(4799,4800,5,50)==RaceEvent.Flag,"solo single stop and flag");
            Start(true);
            for(int i=0;i<3;i++)
            {
                float once=14+13*i, part=once, w1=-1, w2=-1;
                loop.AdvanceBot(i,false,260,ref once,ref w1);
                for(int j=0;j<260;j++) loop.AdvanceBot(i,false,1,ref part,ref w2);
                Check(Math.Abs(part-once)<.02f && w1==0 && w2==0 && once>4800,"bot pays once across service updates");
                loop.AdvanceBot(i,false,300,ref part,ref w2);
                Check(part==16000,"bot finishes at team flag");
            }
            // Representative moving averages, not a driving or rendering benchmark.
            // Include 70 m pit lane, stop settling, service and the run to the flag.
            foreach(var sample in new[]{(58f,30f),(50f,55f),(40f,70f)})
            {
                Start(true);
                float entry=4*RaceLoop.Length+RaceLoop.Entry;
                loop.Tick(entry/sample.Item1);
                Check(loop.Cross(entry-1,entry,5,20)==RaceEvent.Entered,"scheduled stop");
                loop.Tick(70f/12);
                for(int j=0;j<4;j++)
                {
                    loop.Tick(.1f);
                    loop.Park(entry+70,5.35f,0,.1f);
                }
                loop.AccountService(sample.Item2*.5f);
                Check(loop.Resume(sample.Item2),"scheduled exit");
                loop.Tick((loop.FinishAt-entry-70)/sample.Item1);
                Check(loop.Cross(15999,16000,0,sample.Item1)==RaceEvent.Flag &&
                    loop.Elapsed>=300 && loop.Elapsed<=480,"representative 5–8 min target");
                Console.WriteLine("Crew timing {0} m/s + {1} s pit = {2:F1} s",sample.Item1,sample.Item2,loop.Elapsed);
            }
            return checks;
        }
    }
}
