namespace BoxBoxBox
{
    // Actions on a mechanic use that mechanic's existing snapshot record.
    // Bits 0..2 keep the visible grip, 3..6 distinguish E actions, 7 is focus.
    internal enum MechanicAction : byte
    {
        None, Helmet, Recover, CoolGun, Untangle, Support, StopSupport, PushJack, Push,
        TakeFoam, TakeAir, ReturnFoam, ReturnAir
    }

    // Wire IDs for the current classic garage only. Presentation records (eyes,
    // grips and moving submeshes) do not carry an independent physics owner.
    internal static class PitLayout
    {
        internal const ushort Gun=1, Spare=2, Jacks=10, Players=20, HostEye=26, Eye=27,
            Body=30, Can=31, Port=32, Wings=40, Arms=50, JackParts=60, Hubs=70, Tires=100, Nuts=140;
        internal const int TireCount=14, JackCount=2, Hidden=64;
        internal const int Records=60;
        internal const int GunFlying=2, GunCaught=4, GunMissed=8;
        internal static string GunNotice(PitObjectState gun,ulong viewer)
        {
            if((gun.Flags&GunMissed)!=0) return "TABANCA HEDEFİ DEĞİŞTİ";
            return viewer!=0 && gun.Owner==viewer && (gun.Flags&GunCaught)!=0 ? "TABANCA YAKALANDI" : null;
        }
        internal static string GunPrompt(PitObjectState gun,ulong viewer) =>
            gun.Owner!=0 ? (gun.Owner==viewer ? "TABANCAYI BIRAK" : null) :
            (gun.Flags&GunFlying)!=0 ? "TABANCAYI YAKALA" : "TABANCAYI AL";

        internal static byte MechanicFlags(HoldMode mode, MechanicAction action) =>
            (byte)((int)mode | (int)action << 3);
        internal static HoldMode Grip(int flags) => (HoldMode)(flags & 7);
        internal static MechanicAction ReadAction(int flags) => (MechanicAction)((flags >> 3) & 15);
        internal static string Label(MechanicAction action) => action switch
        {
            MechanicAction.Helmet => "KASKTAKİ LASTİĞİ ÇIKAR",
            MechanicAction.Recover => "ARKADAŞINI KALDIR",
            MechanicAction.CoolGun => "TABANCAYI KURTAR",
            MechanicAction.Untangle => "HORTUMU AÇ",
            MechanicAction.Support => "KANADA DESTEK OL",
            MechanicAction.StopSupport => "DESTEĞİ BIRAK",
            MechanicAction.PushJack => "KRİKOYU İT",
            MechanicAction.Push => "HAFİFÇE İT",
            MechanicAction.TakeFoam => "YANGIN TÜPÜNÜ AL",
            MechanicAction.TakeAir => "HAVA TABANCASINI AL",
            MechanicAction.ReturnFoam or MechanicAction.ReturnAir => "TEZGÂHA KOY",
            _ => null
        };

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
