using System;
using System.Globalization;

namespace BoxBoxBox
{
    // Transport adapter for a single lobby membership. IDs and member fields come
    // from Steam, never a peer packet. Only the owner writes the atomic Roster.
    internal sealed class CrewSeats
    {
        const int Count=4;
        readonly ulong host, self;
        readonly ulong[] ids=new ulong[Count];
        readonly Guid[] tokens=new Guid[Count];
        readonly bool[] ready=new bool[Count];
        Guid ticket=Guid.NewGuid();
        ulong generation;
        internal PitCrewRoom Room { get; private set; }
        internal bool Hosting => host==self;
        internal ulong Epoch { get; private set; }
        internal bool Playing => Epoch!=0;
        internal RaceWeather Weather { get; private set; }
        internal bool SelectWeather(RaceWeather mode)
        {
            if(!Hosting || Playing || (uint)mode>2 || mode==Weather) return false;
            Weather=mode;
            ResetRun(); // All three peers must acknowledge the new conditions.
            return true;
        }
        internal int LocalSlot => Array.IndexOf(ids,self);
        internal bool LocalReady { get; private set; }
        internal string Roster { get; private set; }
        internal string LocalData => Hosting ? null : generation.ToString("X16")+ticket.ToString("N")+(LocalReady?"1":"0");
        internal bool CanStart => Hosting && !Playing && ready[1] && ready[2] && ready[3];
        internal ulong Member(int slot) => (uint)slot<Count ? ids[slot] : 0;
        internal bool Ready(int slot) => (uint)slot<Count && ready[slot];

        internal CrewSeats(ulong host,ulong self)
        {
            if(host==0 || self==0) throw new ArgumentException();
            this.host=host;
            this.self=self;
            if(!Hosting) return;
            ids[0]=host;
            tokens[0]=ticket;
            ready[0]=LocalReady=true;
            generation=BitConverter.ToUInt64(ticket.ToByteArray(),0)>>1;
            ResetRun();
        }

        // A fresh generation prevents delayed member data from re-arming the room.
        internal void ResetRun()
        {
            if(!Hosting) return;
            Room?.Leave(host);
            Room=new PitCrewRoom(host);
            Epoch=0;
            ++generation;
            for(int i=1;i<Count;i++)
            {
                tokens[i]=Guid.Empty;
                ready[i]=false;
                if(ids[i]!=0) Room.Assign(host,ids[i],i);
            }
            Roster=Encode();
        }

        internal bool ToggleReady()
        {
            if(Hosting || Playing || LocalSlot<1) return false;
            LocalReady=!LocalReady;
            if(!LocalReady) ticket=Guid.NewGuid();
            ready[LocalSlot]=LocalReady;
            return true;
        }

        internal bool Start() => Start(_=>true);
        internal bool Start(Func<string,bool> publish)
        {
            if(!CanStart || publish==null || !Room.Start(host)) return false;
            Epoch=Room.Epoch;
            Roster=Encode();
            if(publish(Roster)) return true;
            ResetRun();
            return false;
        }

        bool ValidMembers(ulong[] members)
        {
            if(members==null || members.Length<1 || members.Length>Count ||
                Array.IndexOf(members,host)<0 || Array.IndexOf(members,self)<0) return false;
            for(int i=0;i<members.Length;i++)
                if(members[i]==0 || Array.IndexOf(members,members[i])!=i) return false;
            return true;
        }

        internal bool Poll(ulong[] members,Func<ulong,string> memberData,string roster)
        {
            bool valid=ValidMembers(members);
            if(Hosting)
            {
                if(valid) return Collect(members,memberData);
                if(Playing || ready[1] || ready[2] || ready[3]) ResetRun();
                return false;
            }
            if(valid && Observe(members,roster)) return true;
            if(LocalReady || Playing) ticket=Guid.NewGuid();
            Epoch=0;
            LocalReady=false;
            Array.Clear(ids,0,Count);
            Array.Clear(ready,0,Count);
            return false;
        }

        bool Collect(ulong[] members,Func<ulong,string> read)
        {
            // Keep existing positions even if Steam returns a different enumeration order.
            bool changed=false;
            for(int i=1;i<Count;i++)
                if(ids[i]!=0 && Array.IndexOf(members,ids[i])<0) { ids[i]=0; changed=true; }
            foreach(ulong member in members)
                if(Array.IndexOf(ids,member)<0) { ids[Array.IndexOf(ids,0UL)]=member; changed=true; }
            if(changed) ResetRun();
            for(int i=1;i<Count;i++)
            {
                if(ids[i]==0) continue;
                if(!Field(read?.Invoke(ids[i]),out ulong gen,out Guid token,out bool on) ||
                    gen!=generation || token==Guid.Empty)
                { token=Guid.Empty; on=false; }
                if(Playing && (tokens[i]!=token || !on)) { ResetRun(); return true; }
                if(Playing) continue;
                tokens[i]=token;
                ready[i]=on;
                Room.SetReady(ids[i],on);
            }
            if(!Playing) Roster=Encode();
            return true;
        }

        // C2 publishes conditions, membership and start in one Steam value.
        string Encode()
        {
            string value="C2|"+generation.ToString("X16")+"|"+Epoch.ToString("X16");
            for(int i=0;i<Count;i++)
                value+="|"+ids[i].ToString("X16")+tokens[i].ToString("N")+(ready[i]?"1":"0");
            return value+"|"+(char)('0'+(int)Weather);
        }

        static bool Number(string text,out ulong value) =>
            ulong.TryParse(text,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out value) &&
            text.Length==16 && text.IndexOf('\0')<0;

        static bool Field(string text,out ulong value,out Guid token,out bool on)
        {
            value=0; token=Guid.Empty; on=false;
            if(text==null || text.Length!=49 || (text[48]!='0' && text[48]!='1')) return false;
            on=text[48]=='1';
            return Number(text.Substring(0,16),out value) && Guid.TryParseExact(text.Substring(16,32),"N",out token);
        }

        bool Observe(ulong[] members,string roster)
        {
            if(roster==null || roster.Length!=238) return false;
            var fields=roster.Split('|');
            if(fields.Length!=8 || fields[0]!="C2" || fields[7].Length!=1 || !Number(fields[1],out ulong gen) ||
                gen==0 || gen<generation || !Number(fields[2],out ulong run)) return false;
            var weather=(RaceWeather)(fields[7][0]-'0');
            if((uint)weather>2 || gen==generation && weather!=Weather) return false;
            var next=new ulong[Count];
            var flags=new bool[Count];
            Guid ownerToken=Guid.Empty;
            int occupied=0;
            for(int i=0;i<Count;i++)
            {
                if(!Field(fields[i+3],out ulong id,out Guid token,out bool on)) return false;
                if(i==0 && (id!=host || !on)) return false;
                if((id==0 && token!=Guid.Empty) || (on && token==Guid.Empty) || (run!=0 && !on)) return false;
                if(gen==generation && ids[0]!=0 && (id!=ids[i] || (i==0 && token!=tokens[0]))) return false;
                if(id!=0)
                {
                    if(Array.IndexOf(members,id)<0 || Array.IndexOf(next,id)>=0) return false;
                    ++occupied;
                }
                if(id==self && run!=0 && (!LocalReady || token!=ticket || gen!=generation)) return false;
                next[i]=id;
                flags[i]=on;
                if(i==0) ownerToken=token;
            }
            if(occupied!=members.Length || (Playing && generation==gen && Epoch!=run)) return false;
            if(gen!=generation)
            {
                LocalReady=false;
                ticket=Guid.NewGuid();
            }
            generation=gen;
            Weather=weather;
            Epoch=run;
            tokens[0]=ownerToken;
            Array.Copy(next,ids,Count);
            Array.Copy(flags,ready,Count);
            ready[LocalSlot]=LocalReady;
            return true;
        }
    }
}
