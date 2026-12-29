using System;

namespace BoxBoxBox
{
    // Payloads are sentinel bytes, never microphone or codec data.
    public static class CrewRadioChecks
    {
        public static int Run()
        {
            int checks=0;
            void Check(bool ok,string message)
            {
                if(!ok) throw new InvalidOperationException(message);
                checks++;
            }
            ulong[] ids={20,21,22,23};
            var seats=Array.ConvertAll(ids,id=>new CrewSeats(ids[0],id));
            string Read(ulong id) => seats[(int)id-20].LocalData;
            bool Poll() => seats[0].Poll(ids,Read,null);
            bool Join(int i) => seats[i].Poll(ids,null,seats[0].Roster);
            Check(Poll(),"membership");
            for(int i=1;i<4;i++) Check(Join(i) && seats[i].ToggleReady(),"seat");
            Check(Poll() && seats[0].Start(),"start");
            var links=new CrewLink[4];
            var radios=new CrewRadio[4];
            for(int i=0;i<4;i++)
            {
                if(i>0 && !Join(i)) throw new InvalidOperationException("roster");
                links[i]=new CrewLink(seats[i],0);
                radios[i]=new CrewRadio(seats[i],links[i]);
            }
            var host=radios[0];
            var engineer=radios[1];
            var a=radios[2];
            var b=radios[3];
            byte[] G(int n) => new byte[]{(byte)'G',(byte)n,(byte)(n>>8),42};
            Check(!host.Live(0) && a.Uplink(G(1),0)==null,"no traffic before telemetry");
            for(int i=1;i<4;i++)
                if(!links[0].Route(ids[i],links[i].GuestCommand(false,new byte[18],default),1,out _))
                    throw new InvalidOperationException("heartbeat");
            var state=new CrewRaceState{Stage=CrewStage.Driving,Lap=1,Position=1};
            void Publish()
            {
                var data=links[0].Publish(state,1);
                for(int i=1;i<4;i++)
                    if(!links[i].Receive(ids[0],data,1)) throw new InvalidOperationException("telemetry");
            }
            Publish();
            Check(a.LocalActive(1,true,true,false,false,false),"opt-in while in race");
            Check(!a.LocalActive(1,false,true,false,false,false),"no opt-in");
            Check(!a.LocalActive(1,true,false,false,false,false),"focus lost");
            Check(!a.LocalActive(1,true,true,true,false,false),"overlay");
            Check(!a.LocalActive(1,true,true,false,true,false),"menu");
            Check(!a.LocalActive(1,true,true,false,false,true),"batch");
            Check(!host.CanTransmit(1,null) && !host.CanTransmit(1,engineer.Preference(true,true)) &&
                host.CanTransmit(1,engineer.Preference(true,false)),"pilot requires listening engineer");
            Check(!host.CanTransmit(2.5f,engineer.Preference(true,false)) &&
                !a.LocalActive(2.5f,true,true,false,false,false),"stale pilot and guest");
            Check(!host.Subscribed(null,false) && !host.Subscribed("stale+",true) &&
                !host.Subscribed(a.Preference(false,false),false),"default off, unknown and old votes");
            Check(host.Subscribed(a.Preference(true,true),false) && !host.Subscribed(a.Preference(true,true),true)
                && host.Subscribed(a.Preference(true,false),true),"mute vs send");
            for(int i=0;i<4;i++)
                for(int j=0;j<4;j++)
                    Check(host.Pair(i,j)==(i!=j && (i==1 || j==1)),"driving role matrix");
            Check(!host.Pair(4,1) && !host.Pair(1,-1),"invalid seat");
            Check(host.Uplink(G(1),1)==null && a.Downlink(2,1,G(1),0,0,0,1)==null,"relay authority");
            Check(a.Uplink(new byte[3],1)==null && a.Uplink(new byte[]{72,0,0,0},1)==null,"guest input type");
            var up=a.Uplink(G(65535),1);
            bool Accept(ulong id,byte[] packet,float now=1) => host.Receive(id,packet,now,out _,out _);
            Check(!Accept(20,up) && !Accept(21,up) && !Accept(0,up) && !Accept(25,up),"authenticated seat");
            Check(!Accept(22,null) && !Accept(22,new byte[17]) && !Accept(22,new byte[CrewRadio.MaxSize+1]),"bounds");
            foreach(int field in new[]{0,4,12,13,14})
            {
                var broken=(byte[])up.Clone();
                broken[field]^=1;
                Check(!Accept(22,broken),"bad header "+field);
            }
            Check(host.Receive(22,up,1,out int slot,out var block) && slot==2 && block[3]==42,"uplink");
            Check(!Accept(22,up) && Accept(22,a.Uplink(G(0),1)) && !Accept(22,up),"wrap and replay");
            Check(Accept(23,b.Uplink(G(0),1)),"independent sequences");
            var intercom=host.Downlink(2,1,block,0,0,0,1);
            Check(!engineer.Receive(22,intercom,1,out _,out _) && !b.Receive(20,intercom,1,out _,out _),"host only, correct destination");
            Check(engineer.Receive(20,intercom,1,out slot,out var payload) && slot==2 && payload[0]=='H' &&
                payload.Length==16 && payload[15]==42 && !engineer.Receive(20,intercom,1,out _,out _),"downlink and replay");
            Check(host.Downlink(1,0,G(1),1,0,0,1)==null && host.Downlink(0,2,G(1),0,0,0,1)==null,"no false position or bypass");
            Check(host.Downlink(2,3,G(1),0,0,0,1)==null,"no proximity before service");
            state.Stage=CrewStage.Service;
            Publish();
            var service=host.Downlink(2,3,G(1),-3,1,2,1);
            Check(host.Pair(3,2) && !host.Pair(0,3) && b.Receive(20,service,1,out slot,out payload)
                && slot==2 && BitConverter.ToSingle(payload,3)==-3 && BitConverter.ToSingle(payload,11)==2,"listener space");
            Check(host.Downlink(2,3,G(2),30,0,0,1)==null && host.Downlink(2,3,G(2),float.NaN,0,0,1)==null,"range");
            var malformed=host.Downlink(2,3,G(2),0,0,0,1);
            BitConverter.TryWriteBytes(malformed.AsSpan(17),float.NaN);
            Check(!b.Receive(20,malformed,1,out _,out _),"non-finite downlink");
            Check(VoiceDistance.Level(2.5f,14)==1 && VoiceDistance.Level(8.25f,14)==.5f &&
                VoiceDistance.Level(14,14)==0,"duo and crew smooth falloff");
            Check(VoiceDistance.Level(6,0)==0 && VoiceDistance.Level(30,99)==0 &&
                VoiceDistance.Level(float.NaN,14)==0 && VoiceDistance.Level(1,float.NaN)==0,"clamps and invalid distances");
            var large=new byte[CrewRadio.MaxBlock+3];
            large[0]=(byte)'G';
            int accepted=0;
            for(int i=1;i<=8;i++)
            {
                large[1]=(byte)i;
                if(Accept(21,engineer.Uplink(large,1))) accepted++;
            }
            Check(accepted==7 && Accept(21,engineer.Uplink(large,2),2),"byte budget and refill");
            int small=0;
            for(int i=1;i<=100;i++) if(Accept(23,b.Uplink(G(i),1))) small++;
            Check(small==99,"per speaker packet limit");
            Check(!Accept(22,a.Uplink(G(2),1),2.5f) && !b.Live(2.5f),"voice never extends peer life");
            Check(links[0].Interrupt(22) && !Accept(22,a.Uplink(G(2),1)) &&
                host.Downlink(1,2,G(1),0,0,0,1)==null,"interrupted peer isolated");
            state.Paused=true;
            Publish();
            Check(!host.Live(1) && !a.Live(1),"pause");
            state.Paused=false; state.Stage=CrewStage.Finish; state.Progress=1600;
            Publish();
            Check(!host.Live(1) && !engineer.Live(1),"finish");
            seats[0].ResetRun();
            Check(!links[0].Current && !Accept(22,up),"retired session");
            for(int i=1;i<4;i++)
                if(!Join(i) || seats[i].LocalReady || !seats[i].ToggleReady())
                    throw new InvalidOperationException("fresh votes");
            Check(Poll() && seats[0].Start(),"second race");
            for(int i=0;i<4;i++)
            {
                if(i!=0 && !Join(i)) throw new InvalidOperationException("second roster");
                links[i]=new CrewLink(seats[i],0);
                radios[i]=new CrewRadio(seats[i],links[i]);
                if(i!=0 && !links[0].Route(ids[i],links[i].GuestCommand(false,new byte[18],default),1,out _))
                    throw new InvalidOperationException("second heartbeat");
            }
            state.Stage=CrewStage.Driving; state.Progress=0;
            Publish();
            Check(!radios[0].Subscribed(a.Preference(true,false),true) &&
                radios[0].Subscribed(radios[2].Preference(true,false),true),"fresh subscription");
            Check(!radios[0].Receive(22,up,1,out _,out _) &&
                radios[0].Receive(22,radios[2].Uplink(G(65535),1),1,out _,out _),"old uplink isolated");
            Check(!radios[1].Receive(20,intercom,1,out _,out _) &&
                radios[1].Receive(20,radios[0].Downlink(2,1,G(65535),0,0,0,1),1,out _,out _),"old downlink isolated");
            return checks;
        }
    }
}
