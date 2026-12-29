using System;
using System.Collections.Generic;

namespace BoxBoxBox
{
    // Keep the flat road until the camera actually returns a frame. Do not
    // reuse a frame left in the target before service or a focus interruption.
    internal sealed class CircuitFrames
    {
        int first=-1,last=-1;
        internal bool Active => first>=0;
        internal bool Visible => Active && last>=first;
        internal void Start(int now) { first=now; last=-1; }
        internal void Rendered(int now) { if(Active && now>=first) last=now; }
        internal bool Lost(int now) => Active && now-Math.Max(first,last)>5;
        internal void Suspend() { first=last=-1; }
    }

    // Local metric frame. The car's distance and side offset remain authoritative.
    // The last 320 m repeat lap one's start in the finish line's tangent frame.
    internal sealed class CircuitMap
    {
        internal const int Length=(int)RaceLoop.Length, Step=4, Start=-16, End=Length+320;
        internal const float View=224, Radius=7.45f;
        readonly Pose[] samples=new Pose[(End-Start)/Step+1];

        internal readonly struct Point
        {
            internal readonly float X,Y,Z;
            internal Point(float x,float y,float z) { X=x; Y=y; Z=z; }
        }

        internal readonly struct Pose
        {
            internal readonly float X,Z,Yaw,Sin,Cos;
            internal Pose(float x,float z,float yaw)
            {
                X=x; Z=z; Yaw=yaw;
                Sin=MathF.Sin(yaw); Cos=MathF.Cos(yaw);
            }
            internal Point At(float side,float height=0,float along=0) =>
                new Point(X+Cos*side+Sin*along,height,Z-Sin*side+Cos*along);
        }

        internal static float Wrap(float distance)
        {
            float z=distance%Length;
            return z<0?z+Length:z;
        }

        internal static float Bend(float distance)
        {
            float z=Wrap(distance);
            if(z<160 || z>=1220) return 0;
            if(z<490) return MathF.Sin((z-160)*MathF.PI/330);
            if(z<730) return -.76f*MathF.Sin((z-490)*MathF.PI/240);
            if(z<970) return .87f*MathF.Sin((z-730)*MathF.PI/240);
            return -MathF.Sin((z-970)*MathF.PI/250);
        }

        internal CircuitMap()
        {
            double x=0,z=Start,yaw=0;
            for(int i=0;i<samples.Length;i++)
            {
                samples[i]=new Pose((float)x,(float)z,(float)yaw);
                double turn=Bend(Start+i*Step+Step*.5f)*.0045*Step;
                x+=Step*Math.Sin(yaw+turn*.5);
                z+=Step*Math.Cos(yaw+turn*.5);
                yaw+=turn;
            }
        }

        internal Pose Sample(float distance)
        {
            if(!(distance>=Start && distance<=End)) throw new ArgumentOutOfRangeException(nameof(distance));
            float u=(distance-Start)/Step;
            int n=Math.Min((int)u,samples.Length-2);
            float t=u-n;
            var a=samples[n]; var b=samples[n+1];
            return new Pose(a.X+(b.X-a.X)*t,a.Z+(b.Z-a.Z)*t,a.Yaw+(b.Yaw-a.Yaw)*t);
        }

        internal static float Gap(float pilot,float other) => Wrap(other-pilot+Length*.5f)-Length*.5f;

        internal bool Rival(float pilot,float distance,bool racing,out Pose pose)
        {
            pose=default;
            float gap=Gap(pilot,distance);
            if(!racing || !(gap>=-3 && gap<View)) return false;
            pose=Sample(Wrap(pilot)+gap);
            return true;
        }
    }

    // The driving model repeats a local road at the line. Its endpoints do
    // not meet in world space. Rotate the actual start-to-finish chord onto
    // the dashboard X axis without stretching bends or inventing a connector.
    internal sealed class EngineerMap
    {
        internal const int Width=660, Stride=32;
        internal readonly struct Point
        {
            internal readonly float X,Y;
            internal Point(float x,float y) { X=x; Y=y; }
        }
        readonly CircuitMap map=new();
        readonly float dx,dz,scale,top;
        internal readonly Point[] Road=new Point[CircuitMap.Length/Stride+1];
        internal readonly Point Entry,Box;
        internal readonly Point[] Pins=new Point[4], Tags=new Point[4];
        internal readonly bool[] Finished=new bool[4];
        internal readonly float[] Distances=new float[4];

        internal EngineerMap()
        {
            var finish=map.Sample(RaceLoop.Length);
            dx=finish.X; dz=finish.Z;
            scale=Width/(dx*dx+dz*dz);
            for(int d=0;d<=CircuitMap.Length;d+=CircuitMap.Step)
            {
                var p=map.Sample(d);
                top=Math.Min(top,(p.X*dz-p.Z*dx)*scale);
            }
            for(int i=0;i<Road.Length;i++) Road[i]=At(i*Stride);
            Entry=At(RaceLoop.Entry,RaceLoop.PitSide);
            Box=At(RaceLoop.Box,RaceLoop.PitSide);
        }

        Point At(float offset,float side=0)
        {
            var p=map.Sample(offset).At(side);
            return new Point((p.X*dx+p.Z*dz)*scale,(p.X*dz-p.Z*dx)*scale-top);
        }

        internal void Locate(CrewRaceState state)
        {
            Distances[0]=state.Progress; Distances[1]=state.BotA;
            Distances[2]=state.BotB; Distances[3]=state.BotC;
            for(int i=0;i<4;i++)
            {
                // A missed mandatory stop can put the pilot on an extra lap.
                Finished[i]=i==0?state.Stage==CrewStage.Finish:Distances[i]>=RaceLoop.TeamLaps*RaceLoop.Length;
                bool inPit=i==0 && (state.Stage==CrewStage.Parking || state.Stage==CrewStage.Service);
                Pins[i]=At(Finished[i]?RaceLoop.Length:CircuitMap.Wrap(Distances[i]),inPit?RaceLoop.PitSide:0);
                Tags[i]=Label(i);
            }
        }

        // Keep the true road positions even for cars on top of each other.
        // Shift only their letter tags. Each earlier tag excludes at most
        // two 24 px positions, even at the start and finish boundaries.
        Point Label(int index)
        {
            Point pin=Pins[index];
            float y=pin.Y<20?pin.Y+20:pin.Y-20;
            for(int n=0;n<=index*4;n++)
            {
                float x=pin.X+(n%2==0?1:-1)*((n+1)/2)*24;
                if(x<0 || x>Width) continue;
                bool free=true;
                for(int j=0;j<index;j++)
                    if(Math.Abs(Tags[j].X-x)<23 && Math.Abs(Tags[j].Y-y)<23) free=false;
                if(free) return new Point(x,y);
            }
            return new Point(pin.X,y);
        }
    }

    // Faces are generated once. Tests inspect the same geometry Unity receives.
    internal readonly struct TrackFace
    {
        internal readonly CircuitMap.Point A,B,C,D;
        internal readonly int RGB;
        internal TrackFace(CircuitMap.Point a,CircuitMap.Point b,CircuitMap.Point c,CircuitMap.Point d,int rgb)
        { A=a; B=b; C=c; D=d; RGB=rgb; }
    }

    internal sealed class CircuitGeometry
    {
        internal const int Milk=0xfff2d1, Ink=0x17263a, Mint=0x57edb7, Red=0xea6040;
        internal readonly List<TrackFace> Faces=new();
        readonly CircuitMap map;
        internal CircuitGeometry(CircuitMap map) { this.map=map; }

        void Face(CircuitMap.Point a,CircuitMap.Point b,CircuitMap.Point c,CircuitMap.Point d,int color) =>
            Faces.Add(new TrackFace(a,b,c,d,color));

        void Stripe(float from,float to,float left,float right,float y,int color)
        {
            var a=map.Sample(from); var b=map.Sample(to);
            Face(a.At(left,y),b.At(left,y),b.At(right,y),a.At(right,y),color);
        }

        void Block(CircuitMap.Pose pose,float x,float y,float z,float width,float height,float depth,int color,int shade)
        {
            float u=x-width*.5f,v=x+width*.5f,l=z-depth*.5f,r=z+depth*.5f;
            var a=pose.At(u,y,l); var b=pose.At(u,y,r); var c=pose.At(v,y,r); var d=pose.At(v,y,l);
            var e=pose.At(u,y+height,l); var f=pose.At(u,y+height,r);
            var g=pose.At(v,y+height,r); var h=pose.At(v,y+height,l);
            Face(e,f,g,h,color); Face(a,e,h,d,color); Face(b,c,g,f,color);
            Face(a,b,f,e,shade); Face(c,d,h,g,shade); Face(a,d,c,b,shade);
        }

        internal void Road(int start,int end)
        {
            Faces.Clear();
            for(int s=start;s<end;s+=CircuitMap.Step)
            {
                int next=s+CircuitMap.Step;
                int index=(int)CircuitMap.Wrap(s)/CircuitMap.Step;
                var a=map.Sample(s); var b=map.Sample(next);
                Stripe(s,next,-CircuitMap.Radius,CircuitMap.Radius,0,index%2==0?0x51596a:0x505868);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Stripe(s,next,sign*7.45f,sign*8.3f,0,index%2==0?Red:Milk);
                    Stripe(s,next,sign*7.23f,sign*7.41f,.009f,Milk);
                    Stripe(s,next,sign*8.3f,sign*10,0,0xc7b186);
                    Stripe(s,next,sign*10,sign*86,0,index%8<4?0x729e5d:0x78a663);
                    if(index%3==0) Stripe(s,next,sign*2.43f,sign*2.57f,.009f,0xbcb9ae);
                    float edge=sign*10;
                    Face(a.At(edge),a.At(edge,1),b.At(edge,1),b.At(edge),index%6<3?Milk:Red);
                    if(index%6==0)
                    {
                        Block(a,sign*10.5f,0,0,.14f,3.4f,.14f,Ink,Ink);
                        Block(a,sign*10.5f,2.5f,0,1.5f,.88f,.15f,index%12==0?0xffaf3a:Milk,Ink);
                    }
                    if(index%4==0)
                    {
                        float x=sign*(24+(index*7+sign*3+8)%16);
                        float h=5+(index*13+1)%7;
                        var top=a.At(x,h);
                        var p=a.At(x-5,0,-5); var q=a.At(x+5,0,-5);
                        var r=a.At(x+5,0,5); var t=a.At(x-5,0,5);
                        Face(p,top,q,p,0x397664); Face(q,top,r,q,0x498972);
                        Face(r,top,t,r,0x417e66); Face(t,top,p,t,0x336b62);
                    }
                }
                if(index==0)
                    for(int row=0;row<2;row++)
                        for(int x=-7;x<7;x++)
                            Stripe(s+row,s+row+1,x,x+1,.022f,((x+row)&1)==0?Milk:Ink);
            }
        }

        internal void Pit()
        {
            Faces.Clear();
            const float entry=RaceLoop.Entry, box=RaceLoop.Box, x=RaceLoop.PitSide;
            for(float s=entry-160;s<box+36;s+=4)
            {
                float end=Math.Min(s+4,box+36);
                Stripe(s,end,3.65f,7.22f,.016f,0x287862);
                Stripe(s,end,3.50f,3.65f,.018f,Mint);
                if(s<entry && (entry-s)%16==0)
                {
                    var a=map.Sample(s);
                    Face(a.At(x-.85f,.033f),a.At(x,.033f,2),a.At(x+.85f,.033f),a.At(x,.033f,.6f),Mint);
                }
            }
            Stripe(entry,entry+1,3.65f,7.22f,.036f,Milk);
            float left=x-RaceLoop.SideTolerance,right=x+RaceLoop.SideTolerance;
            float near=box-RaceLoop.StopTolerance,far=box+RaceLoop.StopTolerance;
            Stripe(near,far,left,right,.038f,Mint);
            Stripe(near+.18f,far-.18f,left+.18f,right-.18f,.05f,0x225b58);
            Stripe(box-.12f,box+.12f,left,right,.065f,Milk);
            var pose=map.Sample(box);
            Block(pose,8.2f,0,far-box+.5f,.18f,2.8f,.18f,Mint,0x348769);
            Block(pose,5.95f,2.74f,far-box+.5f,4.8f,.38f,.2f,Mint,0x348769);
        }

        internal void Water()
        {
            Faces.Clear();
            for(int s=0;s<CircuitMap.Length;s+=CircuitMap.Step)
            {
                int centre=CircuitConditions.Pool(true,s);
                if(centre==0) continue;
                float w=CircuitConditions.PuddleWidth*.5f;
                Stripe(s,s+CircuitMap.Step,centre-w,centre+w,.02f,0x6696b0);
                if(s%8==0) Stripe(s+.5f,s+.82f,centre-.8f,centre+1.5f,.034f,0xafd9e4);
            }
        }

        internal void Car(int color)
        {
            Faces.Clear();
            var pose=new CircuitMap.Pose(0,0,0);
            Block(pose,0,.08f,0,1.1f,.38f,3.5f,color,Ink);
            Block(pose,0,.4f,-.45f,.68f,.35f,1.6f,color,Ink);
            Block(pose,0,.69f,.02f,.43f,.35f,.45f,Milk,0xb4bdca);
            Block(pose,0,.34f,-1.68f,.2f,.47f,.2f,Ink,Ink);
            Block(pose,0,.75f,-1.76f,1.84f,.19f,.36f,color,Ink);
            Block(pose,0,.08f,1.75f,1.86f,.13f,.41f,color,Ink);
            Block(pose,0,.2f,-1.82f,.19f,.12f,.12f,0xff503b,Ink);
            for(int x=-1;x<=1;x+=2)
                for(int z=-1;z<=1;z+=2)
                {
                    float side=x*.8f, longitudinal=z*1.23f;
                    for(int j=0;j<10;j++)
                    {
                        CircuitMap.Point Rim(int n,float offset)
                        {
                            float angle=n*MathF.PI/5;
                            return pose.At(side+offset,.35f+MathF.Sin(angle)*.35f,longitudinal+MathF.Cos(angle)*.35f);
                        }
                        Face(Rim(j,-.2f),Rim(j,.2f),Rim(j+1,.2f),Rim(j+1,-.2f),j%3==0?0x253044:0x182235);
                        var hub=pose.At(side+x*.2f,.35f,longitudinal);
                        Face(hub,Rim(j,x*.2f),Rim(j+1,x*.2f),hub,Ink);
                    }
                }
        }
    }
}
