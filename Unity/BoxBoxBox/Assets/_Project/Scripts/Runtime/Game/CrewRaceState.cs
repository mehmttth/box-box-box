using System;
using System.IO;

namespace BoxBoxBox
{
    internal enum CrewStage : byte { Grid, Driving, Parking, Service, Finish }
    internal enum PitReply : byte { Pending, BoxThisLap, StayOut }

    // A read-only forecast from the same host snapshot on every screen.
    // No projected value goes into ServicePlan. On the pit lane wear and
    // fuel stop changing, so the checklist uses the exact reported integers.
    internal readonly struct CrewServiceBrief
    {
        internal readonly int Tires, FuelToAdd, Lap;
        internal readonly bool Front, Rear, InLane;
        internal readonly float Seconds;
        internal bool HasEta => Seconds>=0;
        internal bool Replace(int corner) => (Tires & (1<<corner))!=0;
        internal string TireText => Tires==0?"Yok":Tires==15?"Dört lastik":
            ((Replace(0)?"Sol ön  ":"")+(Replace(1)?"Sağ ön  ":"")+
             (Replace(2)?"Sol arka  ":"")+(Replace(3)?"Sağ arka":"")).TrimEnd();
        internal string WingText => Front?(Rear?"Ön + arka":"Ön"):Rear?"Arka":"Yok";
        internal string FuelText => FuelToAdd>0?$"+%{FuelToAdd}":"Yok";

        internal static bool Available(CrewRaceState s,int role) =>
            role>=1 && role<=3 && !s.Paused && !s.Serviced &&
            (s.Stage==CrewStage.Parking || (s.CanCall && (role==1 || s.Box)));

        internal CrewServiceBrief(CrewRaceState s)
        {
            InLane=s.Stage==CrewStage.Parking;
            Lap=InLane?s.Lap:DriverFrame.NextEntry(s);
            Front=s.Front;
            Rear=s.Rear;
            float remaining=InLane?RaceLoop.Box-CircuitMap.Wrap(s.Progress):RaceLoop.ToEntry(s.Progress);
            float dry=Math.Min(s.RainIn,remaining);
            float pace=s.Speed/3.6f;
            float dampPace=Math.Min(pace,CircuitConditions.TopSpeed(true));
            Seconds=InLane && Math.Abs(remaining)<=RaceLoop.StopTolerance ? 0 :
                remaining*s.Speed<=0 ? -1 : InLane ? remaining/pace :
                dry/pace+(remaining-dry)/dampPace;

            // Keep the observed pace, capped at wet top speed after the front. The sender
            // floors percentages. Use the midpoint for estimates, never at park.
            float fuel=s.Fuel, left=0, right=0;
            if(!InLane)
            {
                fuel=Math.Min(100,fuel+.5f);
                left=right=.5f;
                for(float d=0;d<remaining;d+=CircuitMap.Step)
                {
                    float step=Math.Min(CircuitMap.Step,remaining-d);
                    float bend=CircuitMap.Bend(s.Progress+d+.5f*step);
                    float load=Math.Abs(bend)*(d+.5f*step<dry?pace:dampPace)/72;
                    fuel-=step*RaceLoop.FuelRate(true,load);
                    left+=step*RaceLoop.TeamWearScale*RaceLoop.WearRate(load,bend);
                    right+=step*RaceLoop.TeamWearScale*RaceLoop.WearRate(load,-bend);
                }
            }
            int level=Math.Max(0,(int)fuel);
            FuelToAdd=PitServiceRules.NeedsFuel(level)?100-level:0;
            Tires=(PitServiceRules.NeedsTire((int)(s.LF+left))?1:0) |
                  (PitServiceRules.NeedsTire((int)(s.RF+right))?2:0) |
                  (PitServiceRules.NeedsTire((int)(s.LR+left))?4:0) |
                  (PitServiceRules.NeedsTire((int)(s.RR+right))?8:0);
        }
    }

    internal enum ExitTraffic { Unknown, Clear, Nearby, OtherLap, Waiting }
    internal enum StopReason { None, Damage, Fuel, LastEntry, Tires }

    // Display only. Race order always uses unwrapped, signed metres.
    // A car one lap away can share the asphalt without being a position fight.
    internal readonly struct EngineerWindow
    {
        internal const float Finish=RaceLoop.TeamLaps*RaceLoop.Length;
        internal readonly struct Rival
        {
            internal readonly float Now,Gap;
            internal readonly bool AlreadyFinished,Finished,InPit,Uncertain;
            internal readonly ExitTraffic Traffic;

            internal Rival(int index,float distance,CrewRaceState s,float release,float horizon)
            {
                Now=distance-s.Progress;
                AlreadyFinished=distance>=Finish;
                float stop=RaceLoop.BotStop(index,true);
                // The packet has distance but no countdown. Never charge a
                // second stop or guess how much time a stationary car has left.
                float wait=distance<stop?-1:0;
                Uncertain=distance==stop;
                // Weather is global and follows the player's race distance.
                // The rival's own odometer must never start rain independently.
                float dry=Math.Min(horizon,s.RainIn*3.6f/s.Speed);
                if(dry>0) RaceLoop.AdvanceBot(true,index,false,dry,ref distance,ref wait);
                if(dry<horizon) RaceLoop.AdvanceBot(true,index,true,horizon-dry,ref distance,ref wait);
                Finished=!Uncertain && distance>=Finish;
                InPit=wait>0;
                Gap=Uncertain?0:distance-release;
                float margin=2*RaceLoop.BotPace(index,dry<horizon);
                Traffic=Uncertain?ExitTraffic.Waiting:
                    Finished || InPit?ExitTraffic.Clear:
                    Math.Abs(Gap)<=margin?ExitTraffic.Nearby:
                    Math.Abs(CircuitMap.Gap(release,distance))<=margin?ExitTraffic.OtherLap:ExitTraffic.Clear;
            }

            internal string Label => Uncertain?"PİT ?":Finished?"FİNİŞ":InPit?"PİT":Gap.ToString("+0;-0;0")+" m";
        }

        internal readonly StopReason Reason;
        internal readonly ExitTraffic Traffic;
        internal readonly int Service;
        internal readonly float Horizon,Release;
        internal readonly Rival A,B,C;
        internal bool Estimated => Traffic!=ExitTraffic.Unknown;

        // Same 30/55/70 s reference stops as the race timing checks.
        // Interpolate by work count, not by claims about the team's actual pace.
        internal static int ServiceSeconds(CrewServiceBrief plan)
        {
            int jobs=(plan.Front?1:0)+(plan.Rear?1:0)+(plan.FuelToAdd>0?1:0);
            for(int i=0;i<4;i++) if(plan.Replace(i)) ++jobs;
            return jobs<=1?30:jobs<=4?30+(int)Math.Round((jobs-1)*25/3.0):55+(jobs-4)*5;
        }

        internal static EngineerWindow For(CrewRaceState s,int role) => For(s,role,out _);

        internal static EngineerWindow For(CrewRaceState s,int role,out CrewServiceBrief plan)
        {
            plan=default;
            if(!CrewServiceBrief.Available(s,role) || !s.Valid()) return default;
            plan=new CrewServiceBrief(s);
            if(role!=1 || !s.CanCall || s.BotA>Finish || s.BotB>Finish || s.BotC>Finish)
                return default;
            return new EngineerWindow(s,plan);
        }

        EngineerWindow(CrewRaceState s,CrewServiceBrief plan)
        {
            this=default;
            Reason=s.Front || s.Rear?StopReason.Damage:
                s.Fuel<=20?StopReason.Fuel:plan.Lap>=RaceLoop.TeamLaps?StopReason.LastEntry:
                PitServiceRules.NeedsTire(Math.Max(Math.Max(s.LF,s.RF),Math.Max(s.LR,s.RR)))?StopReason.Tires:
                StopReason.None;
            if(s.Speed<36 || !plan.HasEta) return;
            Service=ServiceSeconds(plan);
            Horizon=plan.Seconds+(RaceLoop.Box-RaceLoop.Entry)/12f+.4f+Service;
            Release=(plan.Lap-1)*RaceLoop.Length+RaceLoop.Box;
            A=new Rival(0,s.BotA,s,Release,Horizon);
            B=new Rival(1,s.BotB,s,Release,Horizon);
            C=new Rival(2,s.BotC,s,Release,Horizon);
            Traffic=Has(ExitTraffic.Nearby)?ExitTraffic.Nearby:
                Has(ExitTraffic.OtherLap)?ExitTraffic.OtherLap:
                Has(ExitTraffic.Waiting)?ExitTraffic.Waiting:ExitTraffic.Clear;
        }

        bool Has(ExitTraffic t) => A.Traffic==t || B.Traffic==t || C.Traffic==t;

        internal string Advice => Reason switch
        {
            StopReason.Damage=>"Kanat hasarı, ilk girişte pit",
            StopReason.Fuel=>"Yakıt kritik, ilk girişte pit",
            StopReason.LastEntry=>"Zorunlu pit, ilk girişte dur",
            StopReason.Tires=>"Lastik değişimini öne al",
            _=>Traffic switch
            {
                ExitTraffic.Nearby=>"Yakın rakip, beklemeyi değerlendir",
                ExitTraffic.OtherLap=>"Tur trafiğine dikkat",
                ExitTraffic.Waiting=>"Rakibin çıkışını bekle",
                ExitTraffic.Clear=>"Çıkış açık, piti değerlendir",
                _=>"Hız verisi bekleniyor"
            }
        };
    }

    // Complete host telemetry. The transport must verify the sender is the host.
    internal struct CrewRaceState
    {
        const uint Magic = 0x02524242; // BBR v2, weather occupies the high nibble of stage.
        internal const int Bytes = 55;
        const float LapLength = CircuitConditions.LapLength;
        const int MaxLaps = 4096;

        internal ulong Epoch;
        internal uint Sequence;
        internal CrewStage Stage;
        internal int Lap, Position, Fuel, Heat, Speed, LF, RF, LR, RR, Jobs, Done;
        internal float Progress, Elapsed, PitTime, BotA, BotB, BotC;
        internal bool Front, Rear, Box, Serviced, Paused;
        internal RaceWeather Weather;
        internal bool Wet => CircuitConditions.Wet(Weather,Progress);
        internal float RainIn => CircuitConditions.RainIn(Weather,Progress);
        internal string Surface => Wet?"ISLAK":Weather==RaceWeather.Changing?$"YAĞMUR {Math.Ceiling(RainIn):0} m":"KURU";
        internal string ChangeFrom(CrewRaceState previous)
        {
            if(previous.Sequence==0 || Epoch!=previous.Epoch || Serviced || Paused ||
                (Stage!=CrewStage.Driving && Stage!=CrewStage.Parking)) return null;
            if((Front && !previous.Front) || (Rear && !previous.Rear)) return "KANAT HASARI";
            if(Fuel<=20 && previous.Fuel>20) return "YAKIT KRİTİK";
            bool NewTire(int now,int old) => PitServiceRules.NeedsTire(now) && !PitServiceRules.NeedsTire(old);
            if(NewTire(LF,previous.LF) || NewTire(RF,previous.RF) ||
                NewTire(LR,previous.LR) || NewTire(RR,previous.RR)) return "LASTİK AŞINDI";
            if(PitServiceRules.NeedsFuel(Fuel) && !PitServiceRules.NeedsFuel(previous.Fuel)) return "YAKIT GEREKİYOR";
            return Wet && !previous.Wet ? "YAĞMUR BAŞLADI" : null;
        }
        internal PitReply Reply;
        internal bool CanCall => Stage==CrewStage.Driving && !Serviced && !Paused;

        static bool Percent(int value) => value >= 0 && value <= 100;
        static bool Distance(float value) => value >= 0 && value <= MaxLaps * LapLength;
        static bool Seconds(float value) => value >= 0 && value <= 86400;

        internal bool Valid()
        {
            if (Epoch == 0 || Sequence == 0 || (byte)Stage > (byte)CrewStage.Finish || (uint)Weather>2) return false;
            if ((byte)Reply>2 || (Reply!=PitReply.Pending && (!CanCall || !Box))) return false;
            if (!Distance(Progress) || !Distance(BotA) || !Distance(BotB) || !Distance(BotC)
                || !Seconds(Elapsed) || !Seconds(PitTime)) return false;

            // A missed stop can add laps. PilotRace.Lap counts the completed lap at the flag.
            if (Lap < 1 || Lap > MaxLaps) return false;
            if (Stage == CrewStage.Finish ? Progress != Lap * LapLength :
                Progress < (Lap - 1) * LapLength || Progress >= Lap * LapLength) return false;
            return Position >= 1 && Position <= 4 && Heat >= 0 && Heat <= 250
                && Speed >= -30 && Speed <= 400 && (Speed >= 0 || Stage == CrewStage.Parking)
                && Percent(Fuel) && Percent(LF) && Percent(RF) && Percent(LR) && Percent(RR)
                && Jobs >= 0 && Jobs <= 7 && Done >= 0 && Done <= Jobs;
        }

        internal byte[] Encode()
        {
            if (!Valid()) throw new ArgumentException("Invalid crew race telemetry");
            var bytes = new byte[Bytes];
            using var writer = new BinaryWriter(new MemoryStream(bytes, true));
            writer.Write(Magic);
            writer.Write(Epoch);
            writer.Write(Sequence);
            writer.Write((byte)((int)Stage | ((int)Weather<<4)));
            writer.Write((byte)((Front ? 1 : 0) | (Rear ? 2 : 0) | (Wet ? 4 : 0) |
                (Box ? 8 : 0) | (Serviced ? 16 : 0) | (Paused ? 32 : 0) | ((int)Reply << 6)));
            writer.Write((ushort)Lap);
            writer.Write((byte)Position);
            writer.Write((byte)Fuel);
            writer.Write((byte)Heat);
            writer.Write((short)Speed);
            writer.Write((byte)LF); writer.Write((byte)RF);
            writer.Write((byte)LR); writer.Write((byte)RR);
            writer.Write((byte)Jobs); writer.Write((byte)Done);
            writer.Write(Progress); writer.Write(Elapsed); writer.Write(PitTime);
            writer.Write(BotA); writer.Write(BotB); writer.Write(BotC);
            return bytes;
        }

        internal static bool TryDecode(byte[] data, ulong expectedEpoch, uint previous, out CrewRaceState state)
        {
            state = default;
            if (data == null || data.Length != Bytes || expectedEpoch == 0) return false;
            using var reader = new BinaryReader(new MemoryStream(data, false));
            if (reader.ReadUInt32() != Magic || reader.ReadUInt64() != expectedEpoch) return false;
            uint sequence = reader.ReadUInt32();
            if (sequence <= previous) return false;
            byte stage = reader.ReadByte();
            byte flags = reader.ReadByte();
            var value = new CrewRaceState
            {
                Epoch = expectedEpoch, Sequence = sequence, Stage = (CrewStage)(stage&15), Weather=(RaceWeather)(stage>>4),
                Front = (flags & 1) != 0, Rear = (flags & 2) != 0,
                Box = (flags & 8) != 0, Serviced = (flags & 16) != 0, Paused = (flags & 32) != 0,
                Reply = (PitReply)(flags >> 6),
                Lap = reader.ReadUInt16(), Position = reader.ReadByte(), Fuel = reader.ReadByte(),
                Heat = reader.ReadByte(), Speed = reader.ReadInt16(),
                LF = reader.ReadByte(), RF = reader.ReadByte(), LR = reader.ReadByte(), RR = reader.ReadByte(),
                Jobs = reader.ReadByte(), Done = reader.ReadByte(),
                Progress = reader.ReadSingle(), Elapsed = reader.ReadSingle(), PitTime = reader.ReadSingle(),
                BotA = reader.ReadSingle(), BotB = reader.ReadSingle(), BotC = reader.ReadSingle()
            };
            if (!value.Valid() || value.Wet!=((flags&4)!=0)) return false;
            state = value;
            return true;
        }
    }
}
