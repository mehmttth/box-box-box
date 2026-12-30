using System;

namespace BoxBoxBox
{
    // Keep 0/1 compatible with existing local season saves.
    internal enum RaceWeather { Dry, Rain, Changing }

    internal static class CircuitConditions
    {
        internal const float LapLength=1600, RainAt=1050, PuddleWidth=4;
        internal static RaceWeather Read(int value) => value>=0 && value<=2 ? (RaceWeather)value : RaceWeather.Dry;
        internal static int Reward(RaceWeather mode) => mode==RaceWeather.Changing ? 4 : mode==RaceWeather.Rain ? 3 : 2;
        internal static string Name(RaceWeather mode) => mode==RaceWeather.Changing ? "DEĞİŞKEN" : mode==RaceWeather.Rain ? "YAĞMUR" : "KURU";
        internal static bool Wet(RaceWeather mode,float metres) =>
            mode==RaceWeather.Rain || mode==RaceWeather.Changing && metres>=RainAt;
        internal static float TopSpeed(bool wet) => wet?64f:72f;
        internal static float RainIn(RaceWeather mode,float metres) =>
            Wet(mode,metres) ? 0 : mode==RaceWeather.Changing ? RainAt-metres : float.PositiveInfinity;

        // Centre in metres, negative left. The same bands drive both drawing
        // and tyre grip, leaving the pit entry and braking zone clear.
        internal static int Pool(bool wet,float metres)
        {
            if(!wet) return 0;
            float at=metres%LapLength;
            if(at>=392 && at<440) return -4;
            if(at>=784 && at<832) return 4;
            return 0;
        }

        internal static float Grip(bool wet,float metres,float lateral,float speed)
        {
            if(!wet) return 1f;
            int centre=Pool(true,metres);
            if(centre==0 || Math.Abs(lateral-centre)>PuddleWidth*.5f) return .8f;
            float loss=Math.Min(1,Math.Max(0,(speed-16)/36));
            return .8f-.32f*loss;
        }

        internal static float Fraction(float metres) => (metres%LapLength)/LapLength;
    }
}
