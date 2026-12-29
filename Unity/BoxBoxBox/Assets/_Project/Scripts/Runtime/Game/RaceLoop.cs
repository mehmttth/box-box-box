using System;

namespace BoxBoxBox
{
    internal enum RaceMode { Off, Grid, Driving, Parking, Service, Finish }
    internal enum RaceEvent { None, Missed, Entered, ExtraLap, Flag }

    // One clock and one set of physical transition gates for solo and crew.
    // Only the pilot's simulation advances this object. A box call is advice.
    internal sealed class RaceLoop
    {
        internal const int TeamLaps=10, SoloLaps=3;
        internal const float Length=CircuitConditions.LapLength, Entry=1360, Box=1430, PitSide=5.35f;
        internal const float StopTolerance=2.6f, SideTolerance=1.15f;
        internal static bool EntryLane(float side) => side>=3.65f && side<=7.45f;
        internal static bool NearGate(float progress,float side) => EntryLane(side) && ToEntry(progress)<315;
        internal bool Team { get; private set; }
        internal int Laps => Team?TeamLaps:SoloLaps;
        internal float InitialFuel => Team?66:72;
        internal const float TeamWearScale=.58f;
        internal float WearScale => Team?TeamWearScale:1f;
        internal float FuelRate(float load) => FuelRate(Team,load);
        internal static float FuelRate(bool team,float load) => (team?.5f:1f)*(.011f+.002f*load);
        internal static float WearRate(float load,float outside) =>
            .012f+load*.014f+Math.Max(0,outside)*.006f;
        internal RaceMode Mode { get; private set; }
        internal bool Serviced { get; private set; }
        internal float FinishAt { get; private set; }
        internal float PitOrigin { get; private set; }
        internal float Countdown { get; private set; }
        internal float Elapsed { get; private set; }
        internal float ServiceTime { get; private set; }
        float stopped;

        internal void Start(bool team)
        {
            Team=team;
            Mode=RaceMode.Grid;
            Serviced=false;
            FinishAt=Laps*Length;
            Countdown=3;
            stopped=PitOrigin=Elapsed=ServiceTime=0;
        }

        internal void Cancel() => Mode=RaceMode.Off;

        internal void Tick(float dt)
        {
            if(!float.IsFinite(dt) || dt<=0) return;
            if(Mode==RaceMode.Grid)
            {
                Countdown=Math.Max(0,Countdown-dt);
                if(Countdown==0) Mode=RaceMode.Driving;
            }
            else if(Mode==RaceMode.Driving || Mode==RaceMode.Parking) Elapsed+=dt;
        }

        internal RaceEvent Cross(float before,float after,float side,float speed)
        {
            if(Mode!=RaceMode.Driving || !float.IsFinite(before) || !float.IsFinite(after) || after<before)
                return RaceEvent.None;
            if(after>=FinishAt)
            {
                if(!Serviced)
                {
                    FinishAt+=Length;
                    return RaceEvent.ExtraLap;
                }
                Mode=RaceMode.Finish;
                return RaceEvent.Flag;
            }
            float origin=(float)Math.Floor(before/Length)*Length;
            if(Serviced || before>=origin+Entry || after<origin+Entry) return RaceEvent.None;
            if(!(EntryLane(side) && speed>=0 && speed<=100f/3.6f)) return RaceEvent.Missed;
            Mode=RaceMode.Parking;
            PitOrigin=origin;
            return RaceEvent.Entered;
        }

        internal bool Park(float progress,float side,float speed,float dt)
        {
            if(Mode!=RaceMode.Parking) return false;
            bool aligned=Math.Abs(progress-PitOrigin-Box)<=StopTolerance && Math.Abs(side-PitSide)<SideTolerance;
            stopped=aligned && Math.Abs(speed)<.4f && dt>0 && dt<=.1f ? stopped+dt : 0;
            if(stopped<=.35f) return false;
            Mode=RaceMode.Service;
            return true;
        }

        // Called with the absolute stopwatch of this stop. Repeated snapshots
        // or a final result after live updates never charge service twice.
        internal float AccountService(float seconds)
        {
            if(Mode!=RaceMode.Service || !float.IsFinite(seconds) || seconds<=ServiceTime) return 0;
            float delta=seconds-ServiceTime;
            Elapsed+=delta;
            ServiceTime=seconds;
            return delta;
        }

        internal bool Resume(float seconds)
        {
            if(Mode!=RaceMode.Service || !float.IsFinite(seconds) || seconds<ServiceTime) return false;
            AccountService(seconds);
            Serviced=true;
            Mode=RaceMode.Driving;
            return true;
        }

        internal static float ToEntry(float progress)
        {
            float offset=progress%Length;
            return Entry-offset+(offset>=Entry?Length:0);
        }

        internal static float BotPace(int index,bool wet) => (wet?36:41)+index*3;
        internal static float BotStop(int index,bool team) => Box+(team?3+index:index==1?1:0)*Length;
        internal static float BotWait(int index) => 42-index*5;

        internal void AdvanceBot(int index,bool wet,float seconds,ref float distance,ref float wait) =>
            AdvanceBot(Team,index,wet,seconds,ref distance,ref wait);

        // The engineer projects copies of the telemetry through the same
        // stop and finish rules as the host, without touching its live bots.
        internal static void AdvanceBot(bool team,int index,bool wet,float seconds,ref float distance,ref float wait)
        {
            float pace=BotPace(index,wet);
            float stop=BotStop(index,team);
            if(wait<0 && distance+pace*seconds>=stop)
            {
                seconds=Math.Max(0,seconds-(stop-distance)/pace);
                distance=stop;
                wait=BotWait(index);
            }
            if(wait>0)
            {
                float paid=Math.Min(seconds,wait);
                seconds-=paid;
                wait-=paid;
            }
            distance=Math.Min(Length*(team?TeamLaps:SoloLaps),distance+pace*seconds);
        }
    }
}
