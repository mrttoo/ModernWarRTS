using System;
using System.Collections.Generic;
using System.Linq;

namespace Coast
{
    // The client submits intentions, never a balance, completion time, or battle result.
    public static partial class WarRules
    {
        public static WarCompany Create(WarFront w,int seat,string name)
        {
            var c=new WarCompany{Seat=seat,Name=name,Joined=w.Now,Day=w.Day};
            c.Buildings.Add(new WarBuilding{Id=c.Next(),Level=1,X=11,Y=7});
            return c;
        }

        public static string Apply(WarFront w,WarCompany c,WarCommand cmd)
        {
            if(cmd==null||w.Finished)return "시즌이 종료되었습니다.";
            if((uint)cmd.Column>=WarCompany.ColumnCount)return "부대 번호를 확인하세요.";
            using var scope=c.UseColumn(cmd.Column);
            int a=cmd.A,b=cmd.B;
            switch(cmd.Op)
            {
                case "build":return Build(w,c,a,b,cmd.C,cmd.Ids!=null&&cmd.Ids.Length==1?cmd.Ids[0]:0);
                case "walls":return Walls(w,c,cmd);
                case "upgrade":return Upgrade(w,c,a);
                case "train":
                    var trainingError=Train(w,c,a,b);
                    if(trainingError==null)UpdateRefillTimes(w,c);
                    return trainingError;
                case "cancel":return Cancel(w,c,a);
                case "move":return Move(c,a,b,cmd.C,cmd.Ids);
                case "priority":
                    var gun=c.Buildings.Find(x=>x.Id==a&&x.Kind>=13);
                    if(gun==null)return "방어 무기를 선택하세요.";
                    foreach(var x in c.Buildings)if(x.Kind>=13&&x.Priority<gun.Priority)x.Priority++;
                    gun.Priority=0;return null;
                case "saveplan":c.Blueprint=c.Buildings.Select(x=>x.Copy()).ToList();return null;
                case "loadplan":return Restore(c);
                case "guard":
                    var guard=c.Units.Find(x=>x.Id==a);
                    if(guard==null||Away(c,a)||guard.Ready>w.Now||guard.Kind==4||guard.Kind==7)return "준비된 전투 병력을 선택하세요.";
                    if(w.Seats[c.Seat].Defending>=0||w.Seats[c.Seat].Target>=0)return "교전 중에는 수비대를 변경할 수 없습니다.";
                    if(!guard.Guard&&c.Units.Count(u=>u.Guard)>=c.Level(0))return "수비대 정원에 도달했습니다.";
                    guard.Guard=!guard.Guard;return null;
                case "march":return March(w,c,cmd);
                case "aid":return DispatchAid(w,c,cmd);
                case "columnAid":return DispatchColumnAid(w,c,cmd);
                case "requestnpc":return RequestNpc(w,c,cmd);
                case "homeAuto":return SetHomeAuto(w,c,a,b);
                case "homeAutoColumn":return SetHomeRecall(w,c,1<<cmd.Column,a);
                case "homeRefillColumn":return SetRefillMode(w,c,cmd);
                case "homeSupport":return OrderHomeDefense(w,c,cmd,true);
                case "homeRecall":return OrderHomeDefense(w,c,cmd,false);
                case "npcAssault":return RequestNpcAssault(w,c,cmd);
                case "answerCall":return AnswerAttackCall(w,c,cmd);
                case "declineCall":return DeclineAttackCall(w,c,cmd);
                case "fight":return Fight(w,c,cmd);
                case "detour":return Detour(w,c);
                case "recall":
                    if(cmd.Text?.StartsWith("refill:",StringComparison.Ordinal)==true&&(c.ActiveRun?.WaitingRefill!=true||
                        cmd.Text!="refill:"+c.ActiveRun.RefillJobIds[0]))return "보충 생산이 종료되었거나 변경되었습니다.";
                    return c.ActiveRun?.WaitingRefill==true?CancelRefill(w,c,cmd.Column):Recall(w,c);
                case "report":
                    if(c.ActiveRun?.Phase!=4)return "귀환을 기다려 주세요.";
                    c.ActiveRun=null;return null;
                default:return "명령을 확인하세요.";
            }
        }

        public static bool Away(WarCompany c,int id)
        {
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var r=c.RunAt(i);
                if(r==null||r.Phase>=4)continue;
                if(r.WaitingRefill&&(Array.IndexOf(r.RefillJobIds,id)>=0||
                    r.RefillReserveIds!=null&&Array.IndexOf(r.RefillReserveIds,id)>=0))return true;
                if(r.Squad.Exists(u=>u.Id==id)||r.AidDetour&&c.SuspendedAt(i)?.Squad.Exists(u=>u.Id==id)==true)return true;
            }
            return false;
        }
        public static int Supply(WarCompany c)=>5+(c.Level(9)>0?3+2*c.Level(9):0);
        public static int Load(WarCompany c)=>c.Buildings.Sum(b=>WarData.Power(b.Kind));
        public static string Requirement(WarFront w,WarCompany c,int k,int l)
        {
            if(k<0||k>=WarData.Buildings.Length||l<1||l>3)return "최고 레벨입니다.";
            int hq=c.Level(0);
            if(k!=0&&l>hq)return "지휘소 Lv."+l+" 필요";
            if(k==0&&l==2&&(c.Level(2)<1||!c.Retaken))return "군수공장과 돌다리 탈환 1승 필요";
            if(k==0&&l==3&&(w.Phase<3||c.Level(3)<1||!c.SeaWin||c.Rep<32))return "3구간 · 해상 호위 1승 · 평판 32 필요";
            if(l>1)return null;
            var count=c.Buildings.Count(x=>x.Kind==k);
            int max=k==11?new[]{0,16,28,40}[hq]:k>=12?2:1;
            if(count>=max)return "건설 한도에 도달했습니다.";
            if(k==2&&c.Stage<2)return "첫 호위와 점령을 완료하세요.";
            if(k==3&&(w.Phase<2||hq<2||c.Rep<10))return "2구간 · 지휘소 Lv.2 · 평판 10 필요";
            if(k==4&&(w.Phase<2||!c.SeaWin||c.Level(3)<1))return "해군기지와 해상 호위 1승 필요";
            if((k==10||k==15)&&hq<2)return "지휘소 Lv.2 필요";
            if(k==16&&c.Level(3)<1)return "해군기지 필요";
            if(k>=13&&c.Buildings.Count(x=>x.Kind>=13)>=(hq==3?5:hq+1))return "지휘소 무장 한도 도달";
            if(Load(c)+WarData.Power(k)>Supply(c))return "전력 부족 · 발전소를 증축하세요.";
            return null;
        }

        // Keep the gate, the HQ capture tile and at least one infantry approach reachable.
        public static string CheckLayout(List<WarBuilding> list)
        {
            var cells=new bool[24,20];var solid=new bool[24,20];
            int goal=0;
            foreach(var b in list)
            {
                int x1=b.X+WarData.Width(b),y1=b.Y+WarData.Height(b);
                if(b.X<0||b.Y<0||b.X>=24||b.Y>=20||x1>24||y1>20)return "건설 구역 밖입니다.";
                if((b.Kind==3||b.Kind==16)&&b.Y!=0)return "해안 북쪽 끝에 배치하세요.";
                for(int y=b.Y;y<y1;y++)for(int x=b.X;x<x1;x++)
                {
                    if(cells[x,y])return "다른 건물과 겹칩니다.";
                    cells[x,y]=true;
                    solid[x,y]=b.Kind!=11&&b.Kind!=12;
                }
                if(b.Kind==0){if(y1==20)return "지휘소 앞 점령 칸을 비워 주세요.";goal=y1*24+b.X+1;}
            }
            if(cells[goal%24,goal/24])return "지휘소 앞 점령 칸을 비워 주세요.";
            var q=new Queue<int>();q.Enqueue(goal);
            while(q.Count>0)
            {
                int i=q.Dequeue(),x=i%24,y=i/24;
                if(solid[x,y])continue;
                solid[x,y]=true;
                if(y==19&&x>=10&&x<=13)return null;
                if(x>0)q.Enqueue(i-1);if(x<23)q.Enqueue(i+1);
                if(y>0)q.Enqueue(i-24);if(y<19)q.Enqueue(i+24);
            }
            return "정문에서 지휘소까지 통로를 남겨 주세요.";
        }

        static string Move(WarCompany c,int id,int x,int y,int[] turn)
        {
            var b=c.Buildings.Find(i=>i.Id==id);
            if(b==null)return "건물을 선택하세요.";
            var old=b.Copy();b.X=x;b.Y=y;if(turn?.Length==1)b.Rotation=turn[0]&3;
            var error=CheckLayout(c.Buildings);
            if(error!=null){b.X=old.X;b.Y=old.Y;b.Rotation=old.Rotation;}
            return error;
        }
        static string Restore(WarCompany c)
        {
            if(c.Blueprint.Count==0)return "저장한 배치가 없습니다.";
            var copy=c.Buildings.Select(b=>b.Copy()).ToList();var used=new HashSet<int>();
            foreach(var plan in c.Blueprint)
            {
                var b=copy.Find(x=>x.Id==plan.Id&&x.Kind==plan.Kind&&!used.Contains(x.Id))??
                      copy.Find(x=>x.Kind==plan.Kind&&!used.Contains(x.Id));
                if(b==null)continue;
                b.X=plan.X;b.Y=plan.Y;b.Rotation=plan.Rotation;b.Priority=plan.Priority;used.Add(b.Id);
            }
            string e=CheckLayout(copy);if(e==null)c.Buildings=copy;return e;
        }
        static string Walls(WarFront w,WarCompany c,WarCommand cmd)
        {
            if(cmd.Ids?.Length!=1)return "방벽 끝 지점을 지정하세요.";
            int x=cmd.A,y=cmd.B,x2=cmd.C,y2=cmd.Ids[0];
            if(x<0||x>=24||x2<0||x2>=24||y<0||y>=20||y2<0||y2>=20||x!=x2&&y!=y2)
                return "방벽은 가로 또는 세로로 배치하세요.";
            int count=1+Math.Abs(x2-x)+Math.Abs(y2-y);
            int first=c.Buildings.Count,price=count*WarData.Cost[11];
            if(c.Gold<price)return "방벽 "+count+"칸에 "+price+" G가 필요합니다.";
            if(c.Gold-price<WarData.Cost[1]&&!c.Buildings.Exists(b=>b.Kind==1))return "먼저 병영을 건설하세요.";
            string error=null;
            for(int i=0;i<count;i++)
            {
                error=Requirement(w,c,11,1);
                if(error!=null)break;
                c.Buildings.Add(new WarBuilding{Kind=11,Level=1,X=x+i*Math.Sign(x2-x),Y=y+i*Math.Sign(y2-y)});
            }
            error??=CheckLayout(c.Buildings);
            if(error!=null){c.Buildings.RemoveRange(first,c.Buildings.Count-first);return error;}
            for(int i=first;i<c.Buildings.Count;i++)c.Buildings[i].Id=c.Next();
            c.Gold-=price;
            return null;
        }

        static string Build(WarFront w,WarCompany c,int k,int x,int y,int rot)
        {
            string req=Requirement(w,c,k,1);if(req!=null)return req;
            var b=new WarBuilding{X=x,Y=y,Kind=k,Rotation=rot&3,Priority=c.Buildings.Count(g=>g.Kind>=13)};
            c.Buildings.Add(b);
            string err=CheckLayout(c.Buildings);
            if(err==null){b.Id=c.Next();err=Construct(w,c,b);}
            if(err!=null)c.Buildings.Remove(b);
            return err;
        }
        static string Upgrade(WarFront w,WarCompany c,int id)
        {
            var b=c.Buildings.Find(x=>x.Id==id);
            if(b==null||b.Level<1||c.Jobs.Exists(x=>x.Build&&x.Building==id))return "공사 중입니다.";
            return Requirement(w,c,b.Kind,b.Level+1)??Construct(w,c,b);
        }
        static string Construct(WarFront w,WarCompany c,WarBuilding b)
        {
            int price=WarData.Price(b.Kind,b.Level+1);
            if(c.Gold<price)return "골드가 부족합니다.";
            if(c.Gold-price<WarData.Cost[1]&&!c.Buildings.Exists(x=>x.Kind==1))return "먼저 병영을 건설하세요.";
            if(b.Kind==11||b.Kind==12){b.Level++;c.Gold-=price;return null;}
            if(c.Jobs.Count(j=>j.Build)>=4)return "건설반 대기열이 가득 찼습니다.";
            var j=new WarJob{Id=c.Next(),Building=b.Id,Kind=b.Kind,Price=price,Level=b.Level+1,Build=true};
            if(!Fits(w,c,j))return "시즌 종료 전 완공할 수 없습니다.";
            c.Gold-=price;c.Jobs.Add(j);StartQueue(w,c,j,w.Now);return null;
        }

        public static int TrainTime(WarFront w,WarCompany c,int k,int before=0)
        {
            if(k==0&&c.Trained+before<6)return 5;
            float factor=(WarData.Facility[k]==2&&w.Has(c.Seat/32,0)||WarData.Facility[k]==3&&w.Has(c.Seat/32,2))?.95f:1;
            return (int)Math.Ceiling(WarData.Seconds[k]*factor*(w.Duration==14?.5:1)/w.Speed(c.Seat));
        }
        public static int BuildTime(WarFront w,WarCompany c,int k,int level)=>
            k==1&&level==1?15:(int)Math.Ceiling(WarData.BuildTime(k,level)*(w.Duration==14?.5:1)/w.Speed(c.Seat));
        static int Lane(WarJob j)=>j.Build?-1:j.Building;
        static int Seconds(WarFront w,WarCompany c,WarJob j,int before=0)=>j.Build?BuildTime(w,c,j.Kind,j.Level):TrainTime(w,c,j.Kind,before);
        static bool Fits(WarFront w,WarCompany c,WarJob job)
        {
            long at=w.Now;int infantry=0;
            foreach(var j in c.Jobs)if(Lane(j)==Lane(job))
            {
                at=j.End>0?j.End:at+(j.Remaining>0?j.Remaining:Seconds(w,c,j,infantry)*1000L);
                if(!j.Build&&j.Kind==0)infantry++;
            }
            return at+Seconds(w,c,job,infantry)*1000L<=w.End;
        }
        static string Train(WarFront w,WarCompany c,int k,int count,int refillColumn=0)
        {
            if(k<0||k>=16||count<1||count>10)return "생산 수량을 확인하세요.";
            var b=c.Buildings.Find(x=>x.Kind==WarData.Facility[k]);
            if(b==null||b.Level<WarData.Level(k))return WarData.Buildings[WarData.Facility[k]]+" Lv."+WarData.Level(k)+" 필요";
            int foot=c.Units.Count(u=>u.Kind==0)+c.Jobs.Count(j=>!j.Build&&j.Kind==0);
            int left=c.Capacity-c.Count-(k==0?0:Math.Max(0,2-foot));
            if(left<count)return "생활관을 증축하세요. 보병 두 자리 필요";
            if(c.Jobs.Count(j=>!j.Build&&j.Building==b.Id)+count>10+(k==0?Math.Max(0,2-foot):0))return "생산 대기열이 가득 찼습니다.";
            int price=count*WarData.Prices[k],tickets=k==0?Math.Min(c.Tickets,price):0;
            if(c.Gold+ tickets<price)return "골드가 부족합니다.";
            int n=c.Jobs.Count;
            for(int i=0;i<count;i++)
            {
                int use=Math.Min(WarData.Prices[k],tickets);
                var j=new WarJob{Id=c.Next(),Building=b.Id,Kind=k,Price=WarData.Prices[k]-use,Ticket=use,RefillColumn=refillColumn};
                if(!Fits(w,c,j)){c.Jobs.RemoveRange(n,c.Jobs.Count-n);return "시즌 종료 전 완료할 수 없습니다.";}
                c.Jobs.Add(j);tickets-=use;
            }
            for(int i=n;i<c.Jobs.Count;i++){c.Gold-=c.Jobs[i].Price;c.Tickets-=c.Jobs[i].Ticket;}
            if(k==0&&foot<2)
            {
                // Preserve work already paid for while making room for the recovery squads.
                int urgent=Math.Min(2-foot,count);
                var batch=c.Jobs.GetRange(n,urgent);
                c.Jobs.RemoveRange(n,urgent);
                int ahead=c.Jobs.FindIndex(j=>!j.Build&&j.Building==b.Id&&j.Kind!=0);
                if(ahead<0)ahead=c.Jobs.Count;
                else if(c.Jobs[ahead].End>0)
                {
                    var paused=c.Jobs[ahead];
                    paused.Remaining=Math.Max(1,paused.End-w.Now);
                    paused.Start=w.Now-paused.Start;paused.End=0;
                }
                c.Jobs.InsertRange(ahead,batch);
                StartQueue(w,c,batch[0],w.Now);
            }
            else StartQueue(w,c,c.Jobs[n],w.Now);
            return null;
        }
        static void StartQueue(WarFront w,WarCompany c,WarJob job,long at)
        {
            var next=c.Jobs.Find(x=>Lane(x)==Lane(job));
            if(next==null||next.End>0)return;
            if(next.Remaining>0)
            {
                next.Start=at-next.Start;
                next.End=at+next.Remaining;next.Remaining=0;
            }
            else {next.Start=at;next.End=at+Seconds(w,c,next)*1000L;}
        }
        static string Cancel(WarFront w,WarCompany c,int id)
        {
            var j=c.Jobs.Find(x=>x.Id==id);if(j==null)return "이미 완료되었습니다.";
            if(j.RefillColumn>0)return CancelRefill(w,c,j.RefillColumn-1);
            RefundJob(w,c,j);
            UpdateRefillTimes(w,c);
            return null;
        }
        static void RefundJob(WarFront w,WarCompany c,WarJob j)
        {
            c.Gold+=j.Price;c.Tickets+=j.Ticket;c.Jobs.Remove(j);
            if(j.Build&&j.Level==1)c.Buildings.RemoveAll(b=>b.Id==j.Building);
            StartQueue(w,c,j,w.Now);
        }
        public static void Tick(WarFront w,WarCompany c)
        {
            if(c.Day!=w.Day){c.Day=w.Day;c.Bonuses=0;}
            bool trained=false;
            while(true)
            {
                WarJob first=null;
                foreach(var job in c.Jobs)if(job.End>0&&job.End<=w.Now&&(first==null||job.End<first.End))first=job;
                if(first==null)break;
                if(first.Build)
                {
                    c.Buildings.Find(b=>b.Id==first.Building).Level=first.Level;c.Built+=first.Price;
                }
                else
                {
                    c.Units.Add(new WarUnit{Id=first.Id,Kind=first.Kind});
                    trained=true;
                    if(first.Kind==0)c.Trained++;
                }
                c.Jobs.Remove(first);StartQueue(w,c,first,first.End);
            }
            if(trained)UpdateRefillTimes(w,c);
            StageAssaults(w,c);
            for(int i=0;i<WarCompany.ColumnCount;i++)
            {
                var run=c.RunAt(i);
                if(run==null||run.ContactWith!=0||run.Phase==4)continue;
                using var scope=c.UseColumn(i);
                Advance(w,c,run);
            }
        }
    }
}
