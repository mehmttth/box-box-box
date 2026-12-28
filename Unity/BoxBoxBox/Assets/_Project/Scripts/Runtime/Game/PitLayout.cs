namespace BoxBoxBox
{
    // Wire IDs for the current classic garage only. Presentation records (eyes,
    // grips and moving submeshes) do not carry an independent physics owner.
    internal static class PitLayout
    {
        internal const ushort Gun=1, Spare=2, Jacks=10, Players=20, HostEye=26, Eye=27,
            Body=30, Can=31, Port=32, Wings=40, Arms=50, JackParts=60, Hubs=70, Tires=100, Nuts=140;
        internal const int TireCount=14, JackCount=2, Hidden=64;
        internal const int Records=60;

        internal static bool Complete(PitReplica view,ulong host,ulong guest)
        {
            if(view==null || host==0 || guest==0 || host==guest || !view.Synced) return false;
            bool Range(int start,int count)
            {
                for(int i=0;i<count;i++)
                    if(!view.TryGet((ushort)(start+i),out var s) || s.Revision==0 ||
                       (s.Owner!=0 && s.Owner!=host && s.Owner!=guest)) return false;
                return true;
            }
            if(view.Count!=Records && !(view.Count==Records+1 && Range(Spare,1))) return false;
            return Range(Gun,1) && Range(Jacks,JackCount) && Range(Players,2) &&
                view.TryGet(Players,out var a) && a.Owner==host &&
                view.TryGet(Players+1,out var b) && b.Owner==guest &&
                Range(HostEye,2) && view.TryGet(Eye,out var eye) && eye.Flags>=20 && eye.Flags<=120 &&
                Range(Body,3) && Range(Wings,6) && Range(Arms,6) &&
                Range(JackParts,JackCount*3) && Range(Hubs,4) && Range(Tires,TireCount) && Range(Nuts,TireCount);
        }

        internal static bool CanPresent(bool guestPlaying,bool forcedJpeg,bool complete,float age) =>
            guestPlaying && !forcedJpeg && complete && age>=0 && age<.4f;
    }
}
