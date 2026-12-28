using System;
using System.Collections.Generic;
using static BoxBoxBox.PitLayout;

namespace BoxBoxBox
{
    public static class LayoutChecks
    {
        public static int Run()
        {
            int n=0;
            void Check(bool ok,string label)
            {
                if(!ok) throw new InvalidOperationException(label);
                ++n;
            }
            var all=new List<PitObjectState>();
            void Add(int id,int count)
            {
                for(int i=0;i<count;i++)
                {
                    var item=new PitObjectState { Id=(ushort)(id+i),Revision=1,Qw=1 };
                    if(item.Id==Players) item.Owner=3;
                    if(item.Id==Players+1) item.Owner=4;
                    if(item.Id==Eye) item.Flags=72;
                    all.Add(item);
                }
            }
            Add(Gun,1); Add(Jacks,2); Add(Players,2); Add(HostEye,2);
            Add(Body,3); Add(Wings,6); Add(Arms,6); Add(JackParts,6); Add(Hubs,4);
            Add(Tires,14); Add(Nuts,14);
            var replica=new PitReplica(3,10);
            uint tick=0;
            bool Sync() => replica.Apply(3,PitSnapshot.Encode(10,++tick,all.ToArray()));
            Check(all.Count==Records && !Complete(replica,3,4),"no first frame");
            Check(Sync() && Complete(replica,3,4),"complete frame");
            Check(!Complete(replica,4,3) && !Complete(replica,3,5),"wrong player pair");
            for(int i=0;i<all.Count;i++)
            {
                var saved=all[i];
                all[i]=new PitObjectState{Id=200,Qw=1,Revision=1};
                Check(Sync() && !Complete(replica,3,4),"missing slot "+saved.Id);
                all[i]=saved;
            }
            int eye=all.FindIndex(x=>x.Id==Eye);
            var valid=all[eye];
            var invalid=valid; invalid.Flags=0; all[eye]=invalid;
            Check(Sync() && !Complete(replica,3,4),"bad field of view");
            all[eye]=valid;
            Add(Spare,1);
            Check(Sync() && Complete(replica,3,4),"second gun");
            Check(CanPresent(true,false,true,.39f) && !CanPresent(true,false,true,.4f),"stale drops to JPEG");
            Check(!CanPresent(true,false,false,0) && !CanPresent(false,false,true,0) &&
                !CanPresent(true,true,true,0) && !CanPresent(true,false,true,float.NaN),"guest only, compatible and recent");
            return n;
        }
    }
}
