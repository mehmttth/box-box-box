using System;

namespace BoxBoxBox
{
    public static class CircuitChecks
    {
        public static int Run()
        {
            int count=0;
            void Check(bool ok,string name)
            {
                if(!ok) throw new InvalidOperationException(name);
                count++;
            }
            Check(CircuitConditions.Read(0)==RaceWeather.Dry && CircuitConditions.Read(1)==RaceWeather.Rain
                && CircuitConditions.Read(2)==RaceWeather.Changing && CircuitConditions.Read(-1)==RaceWeather.Dry,
                "existing and new selections");
            Check(CircuitConditions.Reward(RaceWeather.Dry)==2 && CircuitConditions.Reward(RaceWeather.Rain)==3 &&
                CircuitConditions.Reward(RaceWeather.Changing)==4,"finish points");
            Check(!CircuitConditions.Wet(RaceWeather.Dry,5000) && CircuitConditions.Wet(RaceWeather.Rain,0),"static modes");
            Check(!CircuitConditions.Wet(RaceWeather.Changing,1049) && CircuitConditions.Wet(RaceWeather.Changing,1050)
                && CircuitConditions.Wet(RaceWeather.Changing,3200),"changing rain persists");
            Check(CircuitConditions.Pool(true,392)==-4 && CircuitConditions.Pool(true,440)==0 &&
                CircuitConditions.Pool(true,784)==4 && CircuitConditions.Pool(true,832)==0,"pool boundaries");
            Check(CircuitConditions.Pool(false,400)==0 && CircuitConditions.Pool(true,2000)==-4,"dry and lap wrap");
            Check(CircuitConditions.Grip(true,400,-4,60)<CircuitConditions.Grip(true,400,-4,20)
                && CircuitConditions.Grip(true,400,0,60)==.8f,"speed and lane change grip");
            Check(CircuitConditions.Grip(true,800,4,0)==.8f && CircuitConditions.Grip(false,800,4,70)==1,"low speed");
            for(int m=1050;m<=1500;m++)
                if(CircuitConditions.Pool(true,m)!=0) throw new Exception("pit lane water");
            Check(CircuitConditions.Fraction(1600)==0 && CircuitConditions.Fraction(2400)==.5f,"map scale");
            return count;
        }
    }
}
