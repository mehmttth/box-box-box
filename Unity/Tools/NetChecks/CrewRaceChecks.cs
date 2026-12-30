using System;

namespace BoxBoxBox
{
    public static class CrewRaceChecks
    {
        public static int Run()
        {
            int count = 0;
            const ulong epoch = 0xfedcba9876543210UL;
            void Check(bool ok, string label)
            {
                if (!ok) throw new InvalidOperationException("Crew race: " + label);
                ++count;
            }
            void RoundTrip(CrewRaceState value, string label)
            {
                Check(CrewRaceState.TryDecode(value.Encode(), epoch, value.Sequence - 1, out var read)
                    && read.Equals(value), label);
            }
            void Reject(byte[] data, string label)
            {
                Check(!CrewRaceState.TryDecode(data, epoch, 0, out var read)
                    && read.Equals(default(CrewRaceState)), label);
            }
            void Invalid(CrewRaceState value, string label)
            {
                try { value.Encode(); }
                catch (ArgumentException) { ++count; return; }
                throw new InvalidOperationException("Crew race accepted " + label);
            }

            var state = new CrewRaceState
            {
                Epoch = epoch, Sequence = 1, Stage = CrewStage.Grid, Lap = 1, Position = 4,
                Fuel = 72, Heat = 76, BotA = 14, BotB = 27, BotC = 40
            };
            RoundTrip(state, "first grid frame");
            state.Stage = CrewStage.Driving;
            state.Sequence = 29;
            state.Position = 1;
            state.Progress = 1600;
            state.Lap = 2;
            state.Speed = 259;
            state.Elapsed = 36.375f;
            state.LF = 100; state.RF = 79; state.LR = 23; state.RR = 8;
            state.Front = state.Box = true;
            state.Weather=RaceWeather.Rain;
            RoundTrip(state, "new lap at speed");
            state.Reply=PitReply.BoxThisLap;
            RoundTrip(state,"driver accepts on 55-byte telemetry");
            state.Reply=PitReply.StayOut;
            RoundTrip(state,"driver defers on 55-byte telemetry");
            var bad=state;
            bad.Reply=(PitReply)3;
            Invalid(bad,"unknown driver reply");
            bad=state; bad.Box=false;
            Invalid(bad,"reply without an engineer");
            bad=state; bad.Serviced=true;
            Invalid(bad,"reply after service");
            bad=state; bad.Paused=true;
            Invalid(bad,"reply during pause");
            state.Reply=PitReply.Pending;
            state.Stage = CrewStage.Parking;
            state.Progress = 3034.25f;
            state.Speed = -18;
            RoundTrip(state, "reverse in pit lane");
            state.Stage = CrewStage.Service;
            state.Speed = 0;
            state.Jobs = 7;
            state.Done = 4;
            state.PitTime = 8.5f;
            state.Front = state.Box = false;
            state.Weather=RaceWeather.Dry;
            state.Rear = state.Paused = true;
            RoundTrip(state, "paused service");
            var packet = state.Encode();
            Check(packet.Length == 55 && packet[3] == 2 && packet[4] == 0x10 && packet[17] == 34,
                "fixed layout and flags");
            Check(CrewRaceState.TryDecode(packet, epoch, 1, out _), "missing intermediate frames");
            Check(!CrewRaceState.TryDecode(packet, epoch + 1, 0, out _), "wrong session");
            Check(!CrewRaceState.TryDecode(packet, epoch, 29, out _), "duplicate");
            Check(!CrewRaceState.TryDecode(packet, epoch, 30, out _), "out of order");
            Reject(null, "null");
            Reject(new byte[56], "oversize");
            var shortFrame = new byte[54];
            Array.Copy(packet, shortFrame, shortFrame.Length);
            Reject(shortFrame, "truncated");
            void Corrupt(int index, byte value, string label)
            {
                var damaged = (byte[])packet.Clone();
                damaged[index] = value;
                Reject(damaged, label);
            }
            Corrupt(0, 0, "magic");
            Corrupt(3, 1, "legacy telemetry");
            Corrupt(16, 51, "unknown weather");
            Corrupt(17, 38, "wet flag on dry track");
            Corrupt(12, 0, "zero sequence");
            Corrupt(16, 5, "stage");
            Corrupt(17, 0x80, "no driver reply in service");
            Corrupt(17, 0xc8, "invalid reply bits");
            Corrupt(18, 3, "wrong lap for distance");
            Corrupt(20, 0, "position zero");
            Corrupt(20, 5, "position outside field");
            Corrupt(21, 101, "fuel");
            Corrupt(22, 251, "temperature");
            Corrupt(24, 2, "speed");
            for (int i = 25; i <= 28; ++i) Corrupt(i, 101, "wheel wear");
            Corrupt(29, 8, "job count");
            Corrupt(30, 8, "completed more than assigned");
            for (int i = 31; i < packet.Length; i += 4)
            {
                var damaged = (byte[])packet.Clone();
                damaged[i+2] = 0xc0;
                damaged[i+3] = 0x7f;
                Reject(damaged, "non-finite float at " + i);
            }
            state.Stage = CrewStage.Finish;
            state.Serviced = true;
            state.Paused = false;
            state.Done = 7;
            state.Lap = 5;
            state.Progress = 8000;
            state.BotA = state.BotB = state.BotC = 4800;
            state.Sequence = uint.MaxValue;
            RoundTrip(state, "finish after two missed stops");
            var invalid = state; invalid.Progress -= 1; Invalid(invalid, "premature flag");
            invalid = state; invalid.Epoch = 0; Invalid(invalid, "zero epoch");
            invalid = state; invalid.Sequence = 0; Invalid(invalid, "zero sequence");
            invalid = state; invalid.Speed = -5; Invalid(invalid, "reverse outside pit");
            invalid = state; invalid.LF = 256; Invalid(invalid, "truncating wear");
            invalid = state; invalid.Elapsed = float.PositiveInfinity; Invalid(invalid, "infinite time");
            invalid = state; invalid.PitTime = -1; Invalid(invalid, "negative pit time");
            invalid = state; invalid.BotB = -1; Invalid(invalid, "negative bot distance");

            var car=new CrewRaceState {Stage=CrewStage.Driving,Lap=1,Progress=1260,Speed=180,
                Fuel=59,LF=74,RF=73,LR=75,RR=0,Front=true};
            Check(CrewServiceBrief.Available(car,1) && !CrewServiceBrief.Available(car,2) &&
                !CrewServiceBrief.Available(car,3),"preview restricted to engineer");
            car.Box=true;
            var plan=new CrewServiceBrief(car);
            Check(CrewServiceBrief.Available(car,2) && CrewServiceBrief.Available(car,3) &&
                !CrewServiceBrief.Available(car,0),"shared mechanic brief and minimal cockpit");
            Check(plan.Lap==1 && plan.HasEta && Math.Abs(plan.Seconds-2)<.001f,"straight 100 m at 180 km/h");
            Check(plan.Tires==5 && plan.Front && !plan.Rear && plan.FuelToAdd==42,"straight crossing and fuel forecast");
            Check(car.LF==74 && car.Fuel==59 && car.Jobs==0,"forecast never assigns jobs");
            car.Progress=1360; car.Speed=0; car.Fuel=66;
            plan=new CrewServiceBrief(car);
            Check(plan.Lap==2 && !plan.HasEta && plan.FuelToAdd>40,"missed entry at rest targets next lap without ETA");
            car.Stage=CrewStage.Parking; car.Box=false; car.Speed=36;
            car.Fuel=60; car.RR=75; car.Rear=true;
            plan=new CrewServiceBrief(car);
            Check(CrewServiceBrief.Available(car,2) && plan.InLane && plan.Lap==1 && plan.Seconds==7,
                "manual entry switches target to box without an engineer call");
            Check(plan.Tires==12 && plan.FuelToAdd==0 && plan.Front && plan.Rear,"actual 74/75 wear and 60 fuel at entry");
            car.Progress=1435; car.Speed=-18; car.Fuel=59;
            plan=new CrewServiceBrief(car);
            Check(plan.Seconds==1 && plan.FuelToAdd==41,"reverse toward box at 5 m/s");
            car.Speed=18;
            Check(!new CrewServiceBrief(car).HasEta,"moving away cannot promise arrival");
            car.Progress=1430; car.Speed=0;
            Check(new CrewServiceBrief(car).Seconds==0,"at box");
            car.Paused=true;
            Check(!CrewServiceBrief.Available(car,1),"paused hides brief");
            car.Paused=false; car.Stage=CrewStage.Service;
            Check(!CrewServiceBrief.Available(car,3),"real service replaces brief");
            car.Stage=CrewStage.Driving; car.Serviced=true;
            Check(!CrewServiceBrief.Available(car,1),"no second forecast after service");
            return count;
        }

        public static int Window()
        {
            int checks=0;
            void Check(bool ok,string label)
            {
                if(!ok) throw new InvalidOperationException("Pit window: "+label);
                checks++;
            }
            var s=new CrewRaceState{Stage=CrewStage.Driving,Epoch=9,Sequence=1,Position=3,Lap=5,
                Progress=7660,Speed=180,Fuel=59,BotA=6280,BotB=9200,BotC=11000};
            EngineerWindow Read() => EngineerWindow.For(s,1);
            bool Close(float x,float y) => Math.Abs(x-y)<.01f;
            var start=s;
            var w=Read();
            Check(w.Estimated && w.Service==30 && Close(w.Release,7830) &&
                Close(w.Horizon,2+70f/12+.4f+30),"arrival, lane and fuel-only stop");
            Check(w.A.Now==-1380 && w.A.Gap>0 && Close(w.A.Gap,6280+41*w.Horizon-7830) &&
                w.Traffic==ExitTraffic.Nearby,"chaser overtakes during service");
            Check(w.B.Now==1540 && w.B.Gap>3000 && w.C.Gap>4800,"unwrapped signed gaps");
            Check(s.Equals(start),"forecast never advances real race");
            Check(!EngineerWindow.For(s,0).Estimated && !EngineerWindow.For(s,2).Estimated &&
                !EngineerWindow.For(s,3).Estimated,"only engineer gets strategy");
            var shared=s; shared.Box=true;
            Check(!EngineerWindow.For(shared,3,out var mechanic).Estimated && mechanic.FuelToAdd==42,
                "shared preparation reaches mechanic without strategy");
            shared.Stage=CrewStage.Parking; shared.Progress=7760; shared.Box=false;
            Check(!EngineerWindow.For(shared,1,out var parked).Estimated && parked.InLane &&
                parked.FuelToAdd==41,"actual workload replaces strategy in pit lane");
            Check(CrewRaceState.TryDecode(s.Encode(),s.Epoch,0,out var decoded) &&
                Close(EngineerWindow.For(decoded,1).A.Gap,w.A.Gap),"production telemetry preserves advice");
            s.BotA+=1600;
            w=Read();
            Check(w.A.Gap>1600 && w.Traffic==ExitTraffic.OtherLap,"same asphalt but a lap ahead");
            s.BotA=4000;
            Check(Read().A.Gap< -1600 && Read().Traffic==ExitTraffic.Clear,"distant chaser and open road");
            s.BotA=RaceLoop.BotStop(0,true)-20;
            Check(Read().A.InPit && Read().A.Label=="PİT","approaching scheduled stop waits off track");
            s.BotA=RaceLoop.BotStop(0,true);
            Check(Read().Traffic==ExitTraffic.Waiting && Read().A.Uncertain && Read().A.Label=="PİT ?",
                "no fabricated countdown from stationary telemetry");
            s.BotA+=1;
            Check(!Read().A.InPit && !Read().A.Uncertain && Read().A.Gap<0 &&
                Read().Traffic==ExitTraffic.Nearby,"just back on track behind us does not pit twice");
            s=start; s.Weather=RaceWeather.Rain; w=Read();
            Check(Close(w.A.Gap,6280+36*w.Horizon-7830) && w.A.Traffic==ExitTraffic.Clear,
                "wet pace changes rejoin risk");
            s=start; s.Lap=1; s.Progress=978; s.Speed=259; s.BotA=800; s.BotB=1220; s.BotC=1200;
            s.Weather=RaceWeather.Changing;
            float dryTime=72*3.6f/259;
            w=EngineerWindow.For(s,1,out var forecast);
            Check(!s.Wet && s.RainIn==72 && s.Surface.Contains("72") &&
                Close(forecast.Seconds,dryTime+310f/64),"metres before rain, wet speed ceiling after it");
            Check(Close(w.A.Gap,800+41*dryTime+36*(w.Horizon-dryTime)-w.Release) &&
                Close(w.B.Gap,1220+44*dryTime+39*(w.Horizon-dryTime)-w.Release),
                "both sides of rain marker follow the same host weather clock");
            Check(CircuitConditions.Grip(s.Wet,s.Progress,0,50)==1 &&
                CircuitConditions.TopSpeed(s.Wet)==72,"dry surface while rain is forecast");
            s.Progress=1050;
            Check(s.Wet && s.RainIn==0 && CircuitConditions.Grip(s.Wet,s.Progress,0,50)==.8f &&
                CircuitConditions.TopSpeed(s.Wet)==64,"first lap rain is active at the trigger");
            s.Progress=2000; s.Lap=2;
            Check(s.Wet && CircuitConditions.Grip(s.Wet,s.Progress,-4,50)<.8f &&
                CircuitConditions.Grip(s.Wet,s.Progress,0,50)==.8f,"next lap puddle versus dry line");
            s.Speed=0;
            Check(!Read().Estimated && !new CrewServiceBrief(s).HasEta,"rain does not create ETA when stopped");
            s=start; s.Progress=1260; s.Lap=1; s.Fuel=60; s.LF=74;
            var estimated=new CrewServiceBrief(s);
            Check(estimated.Replace(0) && estimated.FuelToAdd>0,"preview could differ from actual service");
            s.Stage=CrewStage.Parking; s.Progress=1430; s.Speed=0; s.Rear=true; s.RR=75;
            var actual=new CrewServiceBrief(s);
            Check(actual.InLane && actual.Tires==8 && actual.FuelToAdd==0 && actual.Rear,
                "approach switches to exact readings with last minute rear damage");
            s.Stage=CrewStage.Service;
            var order=ServicePlan.FromVehicle(s);
            var garage=order.Copy();
            Check(order.Jobs==2 && order.Replace(3) && !order.Replace(0) && order.Rear &&
                !order.Refuel && !CrewServiceBrief.Available(s,1),"park uses physical state not projected service");
            s.Weather=RaceWeather.Rain; s.Front=true; s.Fuel=15; s.LF=100; s.RR=0;
            order.Wear[3]=0;
            Check(garage.Jobs==2 && garage.Wear[3]==75 && garage.Wear[0]==74 && garage.Rear &&
                !garage.Front && garage.Fuel==60,"parked order copy survives later weather and mutable readings");
            s=start; s.LF=s.RF=s.LR=75;
            Check(Read().Service==55 && Read().Reason==StopReason.Tires,"four-job timing and wear");
            s.RR=75; s.Front=s.Rear=true;
            Check(Read().Service==70 && Read().Reason==StopReason.Damage,"seven jobs and damage override");
            s=start; s.BotA=6000; s.Front=true; w=Read();
            float distance=s.BotA,wait=-1;
            var simulation=new RaceLoop(); simulation.Start(true);
            simulation.AdvanceBot(0,false,10,ref distance,ref wait);
            simulation.AdvanceBot(0,false,w.Horizon-10,ref distance,ref wait);
            Check(Close(distance-w.Release,w.A.Gap) && w.A.InPit==(wait>0),"bot crossing a stop agrees with live simulation");
            s=start; s.Fuel=20;
            Check(Read().Reason==StopReason.Fuel && Read().Traffic==ExitTraffic.Nearby,"critical fuel outweighs traffic");
            s.Box=true; s.Reply=PitReply.StayOut;
            Check(Read().Advice.Contains("Yakıt") && s.Reply==PitReply.StayOut,"driver decision remains independent from warning");
            s.Speed=0;
            Check(!Read().Estimated && Read().Reason==StopReason.Fuel,"stationary car retains fuel warning");
            s=start; s.Speed=1;
            Check(!Read().Estimated,"no multi-minute extrapolation at a crawl");
            s=start; s.Progress=15660; s.Lap=10;
            Check(Read().Reason==StopReason.LastEntry && Read().Release==15830,"last regular entry");
            s.Progress=15761;
            Check(Read().Release==17430 && Read().Reason==StopReason.LastEntry,"missed last entry targets extra lap");
            s.Progress=17260; s.Lap=11;
            s.BotA=s.BotB=s.BotC=16000;
            Check(Read().A.Finished && Read().Traffic==ExitTraffic.Clear &&
                Read().Reason==StopReason.LastEntry,"finished bots no longer create traffic");
            s=start; s.BotA=15998;
            Check(Read().A.Finished && Read().A.Label=="FİNİŞ","forecast excludes bot finishing before release");
            s=start; s.BotA=float.NaN;
            Check(!Read().Estimated,"nonfinite rival");
            s=start; s.BotB=16001;
            Check(!Read().Estimated,"bot cannot run extra lap");
            s=start; s.Progress=float.PositiveInfinity;
            Check(!Read().Estimated,"bad progress");
            s=start; s.Lap=4;
            Check(!Read().Estimated,"inconsistent telemetry");
            s=start; s.Paused=true;
            Check(!Read().Estimated,"paused");
            s=start; s.Serviced=true;
            Check(!Read().Estimated,"no second call after returning to track");
            foreach(var stage in new[]{CrewStage.Grid,CrewStage.Parking,CrewStage.Service,CrewStage.Finish})
            {
                s=start; s.Stage=stage;
                Check(!Read().Estimated,"no window in "+stage);
            }
            return checks;
        }
    }
}
