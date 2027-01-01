using System;
using System.Collections.Generic;

namespace Coast
{
    public sealed partial class WarCombat
    {
        // Rows are numbered from the coast towards the interior. On a raid
        // the formation faces north, so the last column is still the vanguard.
        public static int SlotX(int slot,bool raid)
        {
            if(slot>=20)return raid?9+2*(slot-20):0;
            if(slot>=16)return raid?4+4*(slot-16):2+3*(slot-16);
            return raid?10+slot/4:1+slot%4;
        }
        public static int SlotY(int slot,bool raid)
        {
            if(slot>=20)return raid?23:6+3*(slot-20);
            if(slot>=16)return raid?-2:1+slot%2;
            return raid?23-slot%4:8+slot/4;
        }

        // Contract IDs stay stable for rewards and save files. National missions
        // can have a different battlefield objective from the local contract.
        public static int ObjectiveType(WarRun r)=>r.Site>=0 && r.Mission==6?15:
            r.Site>=0 && r.Mission==7?16:r.Mission;
        public static bool IsRaid(int mission)=>mission==8||mission==9||mission==13;
        public static bool Occupation(int m)=>IsRaid(m)||m==1||m==2||m==5||m==6||m==12;
        public static int MaxUnits(int m)=>m==0||m==1||m==10?4:6;
        public static int Cargo(int kind)=>kind==Heavy?4:kind==Tank||kind==Artillery?3:kind==Carrier?2:1;
        static int SlotDomain(int slot)=>slot<16?0:slot<20?1:2;
        static readonly int[] InfantrySlots={6,9,10,5,2,14,1,13,7,11,3,15,0,4,8,12};
        static readonly int[] ArmorSlots={7,11,3,15,6,10,2,14,5,9,1,13,4,8,0,12};
        static readonly int[] GunSlots={4,8,0,12,5,9,1,13,6,10,2,14,3,7,11,15};

        static int FreeSlot(int kind,bool[] used)
        {
            int domain=WarData.Domain(kind);
            if(domain!=0)
            {
                int start=domain==1?16:20;
                for(int i=start;i<start+4;i++)if(!used[i])return i;
            }
            else
            {
                int[] pref=kind==Artillery?GunSlots:kind==Tank||kind==Heavy||kind==Carrier?ArmorSlots:InfantrySlots;
                foreach(int i in pref)if(!used[i])return i;
            }
            return -1;
        }

        // Contact is compulsory for the whole moving group, including the
        // reserve. Copy orders so a later contract keeps its own formation.
        internal static List<WarUnit> ContactLine(List<WarUnit> units)
        {
            var result=new List<WarUnit>(units.Count);
            var used=new bool[24];
            int extra=24;
            foreach(var original in units)
            {
                if(original.Health<=0)continue;
                var u=original.Copy();
                u.Order=Advance;
                u.Slot=FreeSlot(u.Kind,used);
                if(u.Slot<0)u.Slot=extra++;
                else used[u.Slot]=true;
                result.Add(u);
            }
            return result;
        }

        void DeployContact(List<WarUnit> units,bool enemy)
        {
            int ships=0,planes=0;
            foreach(var u in units)
            {
                if(u.Health<=0)continue;
                float x,y;
                switch(WarData.Domain(u.Kind))
                {
                    case 1:
                        x=2+2*(ships/2);y=.7f+1.7f*(ships%2);
                        ships++;
                        break;
                    case 2:
                        x=1+2*(planes/4);y=5+3*(planes%4);
                        planes++;
                        break;
                    default:
                        x=SlotX(u.Slot,false)+2;y=SlotY(u.Slot,false);
                        break;
                }
                var actor=AddUnit(u,enemy,u.Slot,enemy?23-x:x,y);
                actor.Ready=5+u.Slot%7;
                if(!enemy)Deployed++;
            }
        }

        public static void Recommend(WarRun run)
        {
            bool[] used=new bool[24];
            int mission=ObjectiveType(run);
            int cap=run.Partner>=0?4:MaxUnits(mission);
            int count=0;
            bool escort=false,rush=false;
            var candidates=new List<WarUnit>(run.Squad);
            foreach(var u in candidates)u.Slot=-1;
            var selected=new int[Units.Length];
            // A required squad or transport should never lose its place to
            // extra damage dealers, regardless of the order in the company.
            int Rank(WarUnit u)
            {
                int k=u.Kind,d=WarData.Domain(k);
                if(mission==5&&k==Transport||mission==7&&k==Airlift)return selected[k]==0?0:15;
                if(k==Transport||k==Airlift)return 99;
                if(mission==4)return d==1?1:d==2?2:20;
                if(mission==15&&d==2)return 1;
                if(mission==16&&(k==Carrier||k==Tank||k==Jet||k==Heli))return 1;
                if(k==Infantry&&selected[k]==0&&(Occupation(mission)||mission==7))return 1;
                if(k==Infantry&&selected[k]==1&&Occupation(mission))return 2;
                if(d==0&&(mission==0||mission==10||mission==7))return 2;
                if(mission==5&&d==1||mission==7&&d==2)return 3;
                if(k==Heavy||k==Tank||k==Artillery||k==Dreadnought)return 4+selected[k]*2;
                return 5+selected[k]*2;
            }
            // Re-rank after each choice so a large infantry reserve never pushes
            // all supporting armor and artillery out of a six-unit formation.
            while(candidates.Count>0&&count<cap)
            {
                candidates.Sort((a,b)=>{
                    int n=Rank(a)-Rank(b);
                    if(n==0)n=b.XP.CompareTo(a.XP);
                    return n==0?a.Id.CompareTo(b.Id):n;
                });
                var u=candidates[0];
                candidates.RemoveAt(0);
                if(Rank(u)>=20||u.Health<=0)continue;
                int slot=FreeSlot(u.Kind,used);
                if(slot<0)continue;
                used[slot]=true;
                u.Slot=slot;
                if(mission==5||mission==7)
                {
                    if(!Pack(run.Squad,mission,null))
                    {
                        u.Slot=-1; used[slot]=false; continue;
                    }
                }
                u.Order=Advance;
                if(u.Kind==Infantry && Occupation(mission) && !rush)
                {
                    rush=true; u.Order=Rush;
                }
                else if(u.Kind!=Artillery && !escort &&
                    ((mission==0||mission==7)&&WarData.Domain(u.Kind)==0||mission==4))
                {
                    escort=true; u.Order=Escort;
                }
                else if(u.Kind==Artillery&&(mission==3||mission==10))u.Order=Hold;
                else if(IsRaid(mission)&&u.Kind==Sapper)u.Order=Breach;
                else if(IsRaid(mission)&&u.Kind==Artillery||mission==15)u.Order=Suppress;
                selected[u.Kind]++;count++;
            }
        }

        // One owner can neither commandeer a partner's transport nor use the
        // same transport twice. Up to eight passengers makes exact packing cheap.
        static bool Pack(List<WarUnit> squad,int mission,int[] assigned)
        {
            int kind=mission==5?Transport:Airlift;
            int[] free=new int[squad.Count];
            for(int i=0;i<squad.Count;i++)
                if(squad[i].Kind==kind&&squad[i].Slot>=0)free[i]=mission==5?8:4;
            return Place(0);
            bool Place(int idx)
            {
                while(idx<squad.Count&&(squad[idx].Slot<0||WarData.Domain(squad[idx].Kind)!=0))idx++;
                if(idx>=squad.Count)return true;
                int size=Cargo(squad[idx].Kind);
                for(int i=0;i<free.Length;i++)
                {
                    if(free[i]<size||squad[i].Id/100000!=squad[idx].Id/100000)continue;
                    free[i]-=size;
                    if(assigned!=null)assigned[idx]=i;
                    if(Place(idx+1))return true;
                    free[i]+=size;
                }
                return false;
            }
        }

        public static string Validate(WarRun r,bool combined=true,bool alliedInfantry=false)
        {
            int ground=0,ships=0,shipsArmed=0,planes=0,deployed=0,combat=0,infantry=0,airArmed=0;
            int mission=ObjectiveType(r);
            var slots=new HashSet<int>();
            var ids=new HashSet<int>();
            var owners=new Dictionary<int,int>();
            foreach(var u in r.Squad)
            {
                if(u.Slot<0)continue;
                if(u.Kind<0||u.Kind>=Units.Length||u.Health<=0||!ids.Add(u.Id))
                    return "같은 병력이나 파괴된 병력은 배치할 수 없습니다.";
                int seat=r.Partner>=0?u.Id/100000:0;
                if(u.Slot>=24||SlotDomain(u.Slot)!=WarData.Domain(u.Kind))
                    return "병종에 맞는 지상·해상·항공 구역에 배치하세요.";
                if(!slots.Add(seat*24+u.Slot))return "한 칸에는 하나의 병력만 배치할 수 있습니다.";
                owners.TryGetValue(seat,out int current);
                owners[seat]=current+1;
                if(r.Partner>=0&&(current>=4||owners.Count>2))return "협동 계약은 두 용병단이 각 4개까지 배치합니다.";
                deployed++;
                if(u.Kind==Infantry)infantry++;
                if(WarData.Domain(u.Kind)==0)ground++;
                if(u.Kind==Transport)ships++;
                else if(u.Kind==Airlift)planes++;
                else
                {
                    if(WarData.Domain(u.Kind)==1)shipsArmed++;
                    if(WarData.Domain(u.Kind)==2)airArmed++;
                    combat++;
                }
            }
            if(deployed==0||combat==0)return "전투에 참가할 부대를 배치하세요.";
            if(deployed>(r.Partner>=0?8:MaxUnits(mission)))return "출진 한도를 초과했습니다.";
            if(ships+shipsArmed>4||deployed-ground-ships-shipsArmed>4)return "공용 해상·항공 구역은 각각 4칸입니다.";
            if(!combined&&r.Partner>=0)return null;
            if(Occupation(mission)&&infantry==0&&!alliedInfantry)return "거점을 점령할 일반 보병이 필요합니다.";
            if(mission==4&&shipsArmed==0)return "수송선을 지킬 전투 함선을 배치하세요.";
            if(mission==15&&airArmed==0)return "방공망을 제압할 전투 항공기를 배치하세요.";
            if(mission==0&&ground==0)return "보급차를 호위할 지상군이 필요합니다.";
            if(mission==7&&infantry==0)return "활주로에 내릴 일반 보병이 필요합니다.";
            if(mission==10&&ground<2)return "후방 경비에 지상군 2개를 배치하세요.";
            if(mission==5&&ships==0)return "상륙할 수송선을 배치하세요.";
            if(mission==7&&planes==0)return "고립된 활주로에 착륙할 수송기를 배치하세요.";
            if((mission==5||mission==7)&&!Pack(r.Squad,mission,null))return "수송 공간이 부족합니다. 수송선 8칸 · 수송기 4칸";
            return null;
        }

        public static bool CanSupport(int mission,int kind)
        {
            if(kind<0||kind>=Units.Length||kind==Transport||kind==Airlift)return false;
            int domain=WarData.Domain(kind);
            if(mission==7)return domain==2;
            if(mission==4)return domain!=0;
            return domain!=1||mission==5||mission==6;
        }

        // Attackers join just behind their advancing ground line. Defenders
        // muster beside the objective. Aircraft and ships enter from the edge.
        internal void AddSupport(WarAidWave wave)
        {
            bool defense=wave.Defender;
            int line=Raid?21:Mission==5?9:3;
            if(!defense)
            {
                foreach(var u in Actors)
                {
                    if(!u.Alive||u.Enemy||!Soldier(u)||u.Domain!=0)continue;
                    line=Raid?Math.Min(line,Cell(u.Y)+2):Math.Max(line,Cell(u.X)-2);
                }
                line=Raid?Math.Max(line,Cell(GoalY)+3):Math.Min(line,Cell(GoalX)-2);
            }
            else line=Raid?Cell(GoalY)+1:Cell(GoalX)+2;

            int first=Actors.Count;
            for(int i=0;i<wave.Units.Count;i++)
            {
                var u=wave.Units[i];
                int domain=WarData.Domain(u.Kind);
                int offset=i%2==0?-1-i:i;
                int x=Raid?Cell(GoalX)+offset:line;
                int y=Raid?line:Cell(GoalY)+offset;
                if(FieldClash)
                {
                    // Enter on our own flank, outside the ongoing exchange.
                    x=defense?21-i/4:1+i/4;
                    y=6+(i%4)*3;
                }
                if(domain==1)
                {
                    x=defense?22-i%4*2:1+i%4*2;y=1;
                }
                else if(domain==2)
                {
                    if(Raid)y=defense?1:22;
                    else x=defense?22:1;
                }
                FindSpace(ref x,ref y,domain);
                var a=AddUnit(u,defense,-1,x,y);
                a.Support=wave.Seat+1;
                a.SupportColumn=wave.Column;
                a.NpcRelief=wave.Npc;
                a.UnitId=i+1;
                a.Ready+=Ticks;
                a.Active=true;a.DelayAir=false;
                a.Order=Advance;
                if(!defense)
                {
                    Deployed++;
                    if(u.Kind==Infantry&&Occupation(Mission))a.Order=Rush;
                    if(Raid&&u.Kind==Sapper)a.Order=Breach;
                    if(Raid&&u.Kind==Artillery)a.Order=Suppress;
                }
                else if(Raid)
                {
                    a.DirX=0;a.DirY=1;a.Heading=(float)Math.PI/2;
                }
            }
            // A late landing still needs its own transport, just like the
            // first wave. No passengers can transfer to another column.
            if(wave.Assault&&Mission==5)
            {
                var links=new int[wave.Units.Count];
                if(Pack(wave.Units,Mission,links))
                    for(int i=0;i<links.Length;i++)
                    {
                        var a=Actors[first+i];
                        if(a.Domain!=0)continue;
                        a.Active=false;a.Carrier=Actors[first+links[i]].Id;
                    }
            }
            AidCount++;
        }

        void Deploy(List<WarUnit> squad,bool enemy)
        {
            bool[] used=new bool[24];
            int[] created=new int[squad.Count];
            for(int i=0;i<squad.Count;i++)
            {
                var u=squad[i];
                if(u.Slot<0||u.Slot>=24||u.Health<=0)continue;
                int slot=used[u.Slot]?FreeSlot(u.Kind,used):u.Slot;
                if(slot<0)continue;
                used[slot]=true;
                int x=SlotX(slot,Raid),y=SlotY(slot,Raid);
                if(enemy)
                {
                    x=23-x;
                    if(WarData.Domain(u.Kind)==0)FindSpace(ref x,ref y);
                }
                created[i]=AddUnit(u,enemy,slot,x,y).Id;
                if(!enemy)Deployed++;
            }
            if(!enemy&&(Mission==5||Mission==7))
            {
                var links=new int[squad.Count];
                if(!Pack(squad,Mission,links))return;
                for(int i=0;i<created.Length;i++)
                {
                    var a=Actor(created[i]);
                    if(a==null||a.Domain!=0)continue;
                    a.Active=false;
                    a.Carrier=created[links[i]];
                }
            }
        }

        void AssignEscorts()
        {
            foreach(var a in Actors)
            {
                if(a.Order!=Escort)continue;
                if(a.Enemy&&Mission==16){a.Escort=GoalActor;continue;}
                if(!a.Enemy&&(Mission==0||Mission==4||Mission==7))
                {
                    a.Escort=GoalActor; continue;
                }
                float best=float.MaxValue;
                foreach(var buddy in Actors)
                {
                    if(a.Enemy!=buddy.Enemy||buddy==a||buddy.Kind<0||buddy.Order==Escort)continue;
                    float score=Distance(a,buddy)-(buddy.Kind==Infantry?30f:0f);
                    if(score<best){a.Escort=buddy.Id;best=score;}
                }
            }
        }
    }
}
