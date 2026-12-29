using System;

namespace BoxBoxBox
{
    public static class CircuitMapChecks
    {
        public static int Run()
        {
            int checks=0;
            void Check(bool ok,string label)
            {
                if(!ok) throw new InvalidOperationException("Circuit geometry: "+label);
                checks++;
            }
            bool Close(float x,float y) => Math.Abs(x-y)<.001f;
            var map=new CircuitMap();
            Check(CircuitMap.Wrap(-1)==1599 && CircuitMap.Wrap(9*1600+1)==1,"distance wrap");
            Check(CircuitMap.Bend(0)==0 && CircuitMap.Bend(325)==1 && CircuitMap.Bend(610)<0 &&
                CircuitMap.Bend(850)>0 && CircuitMap.Bend(1100)<0,"bend directions");
            Check(CircuitMap.Bend(RaceLoop.Entry)==0 && CircuitMap.Bend(RaceLoop.Box)==0,"straight lane");
            bool continuous=true, widths=true, turns=true;
            for(int d=0;d<1600;d+=4)
            {
                var a=map.Sample(d); var b=map.Sample(d+4);
                float dx=b.X-a.X,dz=b.Z-a.Z;
                continuous&=Close(MathF.Sqrt(dx*dx+dz*dz),4);
                var left=a.At(-CircuitMap.Radius); var right=a.At(CircuitMap.Radius);
                widths&=Close((right.X-left.X)*a.Cos-(right.Z-left.Z)*a.Sin,14.9f);
                turns&=Close(b.Yaw-a.Yaw,CircuitMap.Bend(d+2)*.018f);
            }
            Check(continuous,"400 segments use metre distances");
            Check(widths,"road width in moving frame");
            Check(turns,"curvature follows driving");
            var finish=map.Sample(1600);
            bool seam=true;
            for(int i=0;i<=320;i++)
            {
                var b=map.Sample(1600+i);
                var c=map.Sample(i);
                var expected=finish.At(c.X,0,c.Z);
                seam&=Close(expected.X,b.X) && Close(expected.Z,b.Z) && Close(b.Yaw-finish.Yaw,c.Yaw);
            }
            Check(seam,"continuous periodic view beyond finish");
            Check(CircuitMap.Gap(1596,4)==8 && CircuitMap.Gap(3,1590)==-13,"relative laps");
            Check(map.Rival(1596,1604,true,out var rival) && Close(rival.X,map.Sample(1604).X) &&
                Close(rival.Z,map.Sample(1604).Z),"opponent across line");
            Check(!map.Rival(100,107,false,out _) && !map.Rival(100,700,true,out _) &&
                !map.Rival(100,90,true,out _),"parked, distant and behind");
            var entry=map.Sample(RaceLoop.Entry); var box=map.Sample(RaceLoop.Box);
            var pit=entry.At(RaceLoop.PitSide,0,70);
            var center=box.At(RaceLoop.PitSide);
            Check(Close(pit.X,center.X) && Close(pit.Z,center.Z),"box centre and entry alignment");
            var panel=new EngineerMap();
            var road=panel.Road;
            float chord=MathF.Sqrt(finish.X*finish.X+finish.Z*finish.Z);
            float scale=EngineerMap.Width/chord;
            float PixelDistance(EngineerMap.Point a,EngineerMap.Point b) =>
                MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
            Check(Close(road[0].X,0) && Close(road[road.Length-1].X,EngineerMap.Width) &&
                Close(road[0].Y,road[road.Length-1].Y),"open local track has distinct line endpoints");
            bool shape=true;
            for(int i=1;i<road.Length;i++)
            {
                var a=map.Sample((i-1)*EngineerMap.Stride);
                var b=map.Sample(i*EngineerMap.Stride);
                float length=MathF.Sqrt((b.X-a.X)*(b.X-a.X)+(b.Z-a.Z)*(b.Z-a.Z));
                shape&=Close(PixelDistance(road[i-1],road[i]),scale*length);
            }
            Check(shape && road[9].Y<road[0].Y && road[35].Y>road[0].Y,"uniform map scale and bend orientation");
            Check(Close(PixelDistance(panel.Entry,panel.Box),scale*(RaceLoop.Box-RaceLoop.Entry)) &&
                panel.Entry.X<panel.Box.X,"pit gate and stop have true separation");
            var state=new CrewRaceState {Stage=CrewStage.Driving,Lap=2, Progress=1600,
                BotA=1599,BotB=3200,BotC=RaceLoop.TeamLaps*RaceLoop.Length};
            panel.Locate(state);
            Check(Close(panel.Pins[0].X,0) && panel.Pins[1].X>659 && Close(panel.Pins[2].X,0) &&
                !panel.Finished[2] && panel.Finished[3] && Close(panel.Pins[3].X,660),"independent laps and finished bot");
            state.Progress=RaceLoop.TeamLaps*RaceLoop.Length; state.Lap=11;
            panel.Locate(state);
            Check(!panel.Finished[0] && Close(panel.Pins[0].X,0),"extra lap is not the flag");
            state.Stage=CrewStage.Parking; state.Progress+=RaceLoop.Entry;
            panel.Locate(state);
            Check(PixelDistance(panel.Pins[0],panel.Entry)<.001f,"extra-lap pit entry");
            state.Stage=CrewStage.Service; state.Progress+=RaceLoop.Box-RaceLoop.Entry;
            panel.Locate(state);
            Check(PixelDistance(panel.Pins[0],panel.Box)<.001f,"parked pilot on pit lane");
            bool SafeTags()
            {
                for(int i=0;i<4;i++)
                {
                    var t=panel.Tags[i]; var p=panel.Pins[i];
                    if(!(t.X>=0 && t.X<=660 && t.Y>=0 && t.Y<=80 && p.X>=0 && p.X<=660 && p.Y>=0 && p.Y<90))
                        throw new InvalidOperationException($"Off map at {panel.Distances[i]} tag {t.X},{t.Y} pin {p.X},{p.Y}");
                    for(int j=0;j<i;j++)
                        if(Math.Abs(panel.Tags[j].X-t.X)<22 && Math.Abs(panel.Tags[j].Y-t.Y)<22) return false;
                }
                return true;
            }
            state.Stage=CrewStage.Driving;
            bool stacks=true,groups=true;
            for(int d=0;d<CircuitMap.Length;d+=CircuitMap.Step)
            {
                state.Progress=state.BotA=state.BotB=state.BotC=d;
                panel.Locate(state);
                stacks&=SafeTags() && PixelDistance(panel.Pins[0],panel.Pins[3])==0;
                state.BotA=d+14; state.BotB=d+27; state.BotC=d+40;
                panel.Locate(state);
                groups&=SafeTags();
            }
            Check(stacks,"all 400 coincident positions retain four legible tags and unshifted pins");
            Check(groups,"grid spacing stays in panel through all bends and the lap boundary");
            state.Stage=CrewStage.Finish; state.Progress=17600;
            state.BotA=state.BotB=state.BotC=16000;
            panel.Locate(state);
            Check(SafeTags() && panel.Finished[0] && Close(panel.Pins[0].X,660),"all four at the flag");
            var geo=new CircuitGeometry(map);
            int count=0;
            bool valid=true, fits=true;
            bool Finite(CircuitMap.Point p) => float.IsFinite(p.X) && float.IsFinite(p.Z) && p.Y>=0 && p.Y<30;
            void Inspect()
            {
                fits&=geo.Faces.Count>0 && geo.Faces.Count*4<65535;
                foreach(var f in geo.Faces)
                    valid&=Finite(f.A) && Finite(f.B) && Finite(f.C) && Finite(f.D);
                count+=geo.Faces.Count;
            }
            for(int d=CircuitMap.Start;d<CircuitMap.End;d+=128)
            {
                geo.Road(d,Math.Min(d+128,CircuitMap.End));
                Inspect();
            }
            Check(count>5000 && count<20000,"road face budget");
            geo.Pit(); Inspect();
            float Along(CircuitMap.Point p) => (p.X-box.X)*box.Sin+(p.Z-box.Z)*box.Cos;
            float Side(CircuitMap.Point p) => (p.X-box.X)*box.Cos-(p.Z-box.Z)*box.Sin;
            Check(geo.Faces.Exists(f=>f.RGB==CircuitGeometry.Mint && Close(Along(f.A),-RaceLoop.StopTolerance) &&
                Close(Along(f.B),RaceLoop.StopTolerance) && Close(Side(f.A),RaceLoop.PitSide-RaceLoop.SideTolerance) &&
                Close(Side(f.C),RaceLoop.PitSide+RaceLoop.SideTolerance)),"paint matches parking gate");
            Check(geo.Faces.Exists(f=>f.RGB==CircuitGeometry.Milk && Close(Along(f.A),-70) &&
                Close(Side(f.A),3.65f)),"paint matches entry gate");
            geo.Water(); Inspect();
            Check(geo.Faces.Count==36,"two 48 m puddles plus glints");
            geo.Car(0xe8453e); Inspect();
            Check(geo.Faces.Count<140 && geo.Faces.Exists(f=>f.RGB==0xe8453e),"bot budget and paint");
            Check(fits && valid,"finite geometry in 16-bit buffers");
            var frames=new CircuitFrames();
            Check(!frames.Visible && !frames.Lost(1000),"no camera before a race");
            frames.Start(12);
            Check(!frames.Visible && !frames.Lost(17) && frames.Lost(18),"first frame timeout");
            frames.Start(30);
            frames.Rendered(30);
            Check(frames.Visible && !frames.Lost(31),"rendered frame enables camera layer");
            frames.Rendered(34);
            Check(!frames.Lost(39) && frames.Lost(40),"lost camera falls back");
            frames.Suspend();
            frames.Rendered(41);
            Check(!frames.Visible && !frames.Lost(500),"garage suspends camera and ignores callbacks");
            frames.Start(510);
            frames.Rendered(509);
            Check(!frames.Visible,"pre-service target cannot leak");
            frames.Rendered(511);
            Check(frames.Visible && !frames.Lost(512),"resume with fresh frame");
            return checks;
        }
    }
}
