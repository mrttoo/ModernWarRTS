using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{

    sealed partial class WarScreen
    {
        static WarRun Draft(WarRun run)
        {
            return new WarRun{Mission=run.Encounter?14:run.Mission,Site=run.Site,Target=run.Target,Partner=run.Partner,
                Phase=1,Defenses=run.Defenses,Guards=run.Guards,Squad=run.Squad.Select(u=>u.Copy()).ToList()};
        }
        bool IsRaid=>formation!=null&&WarCombat.IsRaid(formation.Mission);
        void Remember()
        {
            if(undo.Count>=64)undo.Clear();
            undo.Push(Draft(formation));
        }
        Rect Card(int i)=>R(X+10+(i%4)*99,380+(i/4)*91,94,84);
        int Slot(Vector2 p)
        {
            if(formation==null)return -1;
            float best=IsRaid?60:94;int slot=-1;
            for(int i=0;i<24;i++)
            {
                var point=ui.ScreenPoint(view.SlotPoint(i,IsRaid));
                float dist=Vector2.Distance(point,p);
                if(dist<best){slot=i;best=dist;}
            }
            return slot;
        }
        int HitUnit(Vector2 p)
        {
            if(formation==null)return -1;
            for(int i=0;i<formation.Squad.Count;i++)if(Card(i).Contains(p))return i;
            if(p.x>=X)return -1;
            int slot=Slot(p);return slot<0?-1:formation.Squad.FindIndex(u=>u.Slot==slot);
        }
        void PickUnit(int index)
        {
            picked=index;
            Reply(formation.Squad[index].Kind,"Select");
        }
        void GiveOrder(WarUnit unit,int order)
        {
            Remember();
            unit.Order=order;
            Reply(unit.Kind,order switch{1=>"Hold",2=>"Join",0 or 3=>"Move",_=>"Attack"});
        }
        void Place(int index,int slot)
        {
            if(index<0||slot<0||formation==null||index>=formation.Squad.Count)return;
            var u=formation.Squad[index];
            if(Domain(u.Kind)!=(slot<16?0:slot<20?1:2)){Tell("육상 · 해상 · 항공 배치 구역을 확인하세요.");return;}
            var currentUnit=formation.Squad.Find(x=>x.Slot==slot);
            Remember();
            if(currentUnit!=null)currentUnit.Slot=u.Slot;
            u.Slot=slot;picked=index;sound?.Place(0);
            Reply(u.Kind,currentUnit==u?"Select":"Move");
            if(walking&&slot<16)walkPlaced=true;
        }
        void Reserve(WarUnit u)
        {
            if(u.Slot>=0){u.Slot=-1;Reply(u.Kind,"Hold");return;}
            int domain=Domain(u.Kind);
            int first=domain==0?0:domain==1?16:20;
            for(int i=first;i<(domain==0?16:first+4);i++)
                if(!formation.Squad.Exists(v=>v.Slot==i)){u.Slot=i;Reply(u.Kind,"Move");return;}
            Tell("빈 배치 칸이 없습니다.");
        }
        void Scouting(Rect box)
        {
            Plate(box,4);
            Text(R(box.x+6,box.y,104,box.height),"적 정찰",22,Salmon);
            int shown=0;
            // Only preview active hostile contacts materialized by the combat
            // initializer. Do not show scheduled waves or transported units.
            int seen=0;
            foreach(var actor in view.Recon.Actors)
            {
                if(!actor.Alive||!actor.Enemy||actor.Cover)continue;
                if(actor.Kind<0&&actor.Building<13)continue;
                int key=actor.Kind<0?actor.Building-13+16:actor.Kind;
                if((seen&(1<<key))!=0)continue;
                seen|=1<<key;
                float left=box.x+106+shown*78;
                var portrait=actor.Kind>=0?view.Portrait(actor.Kind,true):view.BuildingPortrait(actor.Building,true);
                ui.Photo(R(left,box.y+6,78,56),portrait);
                if(++shown==3)break;
            }
            if(shown==0)Text(R(box.x+100,box.y,228,box.height),"접촉 없음",20,Steel);
            ui.Hit(box,()=>view.Frame(view.Recon.GoalX,view.Recon.GoalY));
        }
        void Deployment()
        {
            var r=formation;
            int n=r.Squad.Count(v=>v.Slot>=0),max=r.Partner>=0?4:WarCombat.MaxUnits(r.Mission);
            Plate(R(393,9,230,67));
            Text(R(393,9,230,65),"출진  "+n+" / "+max,30,n>max?Salmon:White);
            if(!Run.Early||Run.Mission!=0)
            {
                Plate(R(632,9,213,67));Icon(Glyph.Time,R(644,17,51,51));Text(R(694,9,142,65),Clock(Run.End-Now),26,White);
            }
            bool joint=Run.Joint&&!Run.Encounter;
            Head(joint?$"{column+1}부대 선발 배치":"전술 배치",Run.Encounter?"적 순찰대 조우":Operation(r.Mission,r.Site)+"    /    예비 "+(r.Squad.Count-n));
            if(joint)
            {
                Plate(R(220,89,458,48),4);
                Text(R(228,90,442,46),"후속 부대   ·   "+AssaultSchedule(Run),18,Mint);
            }
            picked=Mathf.Clamp(picked,0,Math.Max(0,r.Squad.Count-1));
            if(r.Squad.Count==0){Main("회군",()=>Send("recall"),3);return;}
            var u=r.Squad[picked];
            Plate(R(X+10,130,392,162),1);
            ui.Photo(R(X+12,135,192,145),view.Portrait(u.Kind));
            Text(R(X+204,143,193,52),Units[u.Kind],31);
            Text(R(X+204,198,192,40),"사거리  "+WarCombat.Range(u.Kind).ToString("0.0"),18,Mint);
            Text(R(X+204,239,192,37),u.Slot<0?"예비대":"출진  ·  "+Orders[u.Order],18,Amber);
            Btn(R(X+9,302,113,59),"전진",()=>GiveOrder(u,0),u.Order==0?1:0,21);
            Btn(R(X+128,302,113,59),"고수",()=>GiveOrder(u,1),u.Order==1?1:0,21);
            Btn(R(X+247,302,156,59),u.Order>=2?Orders[u.Order]:"특수 명령",()=>{
                var opts=IsRaid?new[]{4,5,6,7,8}:u.Kind==0?new[]{2,3}:new[]{2};
                GiveOrder(u,opts[(Array.IndexOf(opts,u.Order)+1)%opts.Length]);
            },u.Order>=2?1:0,19);
            for(int i=0;i<r.Squad.Count;i++)
            {
                int id=i;var soldier=r.Squad[i];var rect=Card(i);
                Btn(rect,"",()=>{PickUnit(id);walkCard=true;view.FocusSlot(Domain(soldier.Kind)==1?16:0,IsRaid);},picked==i?1:0);
                ui.Photo(R(rect.x+6,rect.y,82,59),view.Portrait(soldier.Kind));
                Text(R(rect.x,rect.y+52,rect.width,27),soldier.Slot<0?"예비":Orders[soldier.Order],16,soldier.Slot<0?Grey:Mint);
                if(soldier.Slot<0)continue;
                var p=ui.ScreenPoint(view.SlotPoint(soldier.Slot,IsRaid));
                if(p.x<X-30&&p.y>78&&p.y<ui.H-92)
                {
                    ui.Hit(R(p.x-36,p.y-45,72,77),()=>PickUnit(id));
                    if(i==picked)Text(R(p.x-32,p.y-75,64,46),"▼",33,Amber);
                }
            }
            Btn(R(X+10,568,193,53),u.Slot<0?"출진 배치":"예비로",()=>{Remember();Reserve(u);});
            Btn(RecommendRect,"추천 진형",()=>{Remember();WarCombat.Recommend(r);walkPlaced=true;},5);
            Btn(R(X+10,629,193,53),"지난 진형",()=>{if(C.Formation.Count>0){Remember();WarRules.RestoreSlots(C,r);}else Tell("저장된 진형이 없습니다.");});
            Btn(R(X+210,629,192,53),"자동 출진 "+(automatic?"ON":"OFF"),()=>automatic=!automatic,automatic?1:0,18);
            int risk=r.Squad.Where(v=>v.Slot>=0).Sum(v=>Prices[v.Kind]);
            Text(R(X+8,694,397,62),Run.Practice?"모의전 · 실제 손실 없음":"전멸 시 최대 손실   "+risk.ToString("N0")+" G",21,Run.Practice?Mint:Salmon);
            Btn(R(20,ui.H-91,184,69),"회군",()=>Send("recall"),3);
            Btn(R(216,ui.H-91,233,69),"절반 손실 시 철수",()=>half=!half,half?1:0,19);
            if(Run.Encounter)
                Btn(R(464,ui.H-91,X-490,69),"우회   +"+Clock(WarRules.DetourDelay(Run.Duration)),()=>Send("detour"),1,22);
            else
            {
                Plate(R(460,ui.H-91,X-830,69),4);
                Text(R(464,ui.H-90,X-838,66),"카드를 끌어서 배치하세요.\n우클릭으로 예비대 복귀 · Ctrl+Z 되돌리기",17,White,false,true);
                if(view.Recon!=null)Scouting(R(X-363,ui.H-91,351,69));
            }
            if(dragUnit>=0&&dragging&&dragUnit<r.Squad.Count)
                ui.Photo(R(ui.pointer.x-55,ui.pointer.y-45,110,90),view.Portrait(r.Squad[dragUnit].Kind),.85f);
            Main(Run.Ready?"동반 부대 대기":"전투 시작",Run.Ready?null:()=>{
                string e=joint?WarRules.ValidateAssault(C,r):WarCombat.Validate(r,r.Partner<0||WarRules.Duel(C,r));
                if(e!=null){Tell(e);return;}
                Send("fight",half?1:0,automatic?1:0,ids:r.Squad.SelectMany(v=>new[]{v.Slot,v.Order}).ToArray());
            });
        }

        void Watch(WarRecord record)
        {
            recording=record;playback=record.Replay();
            live=record.Ticks==0;replayTime=0;lastTick=0;
        }
        void AdvancePlayback()
        {
            if(C==null||game.Lost){playback=null;return;}
            if(playback==followPlayback)
            {
                if(followSortie>=0)
                {
                    // Read the live arena after every snapshot. Never advance a
                    // simulation owned by the strategic clock from a spectator.
                    var run=C.RunAt(followSortie);
                    playback=followPlayback=run is {Phase:2,Battle:not null}&&
                        C.SortieAt(followSortie)?.Start==recording.Start?run:null;
                    return;
                }
                if(!WatchingHome){playback=null;return;}
            }
            if(live)
            {
                if(C.Defense?.Start!=recording.Start){playback=null;return;}
                recording=C.Defense;
                replayTime=(Now-recording.Start)/50f;
                if(recording.Ticks>0)live=false;
            }
            else replayTime+=Time.unscaledDeltaTime*WarCombat.Hz;
            recording.Watch(playback.Battle,(int)replayTime);
            if(playback.Battle.Ticks-lastTick>8)lastTick=playback.Battle.Ticks;
        }
        readonly Texture2D[] tacticalMaps=new Texture2D[2];
        static Texture2D TacticalTerrain(bool raid)
        {
            const int size=144;
            var map=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float v=Mathf.PerlinNoise(x*.12f,y*.12f),noise=Mathf.PerlinNoise(x*.04f,y*.04f);
                float shore=Mathf.Min(Mathf.Min(x,size-x),Mathf.Min(y-(raid?0:22),size-y))-(6*noise+2);
                float road=raid?Mathf.Abs(x-72):Mathf.Abs(y-70+Mathf.Sin(x*.056f)*16);
                var color=shore<0?Color.Lerp(Hex(0x004678),Hex(0x009EDA),v):
                    shore<2?Hex(0x98eff2):shore<4?Hex(0xF3DB88):
                    road<3?Hex(0xb8afa0):Color.Lerp(Hex(0x034F37),Hex(0xa7d742),noise*.64f+v*.46f);
                map.SetPixel(x,size-1-y,color);
            }
            map.Apply(false,true);
            return map;
        }
        void TacticalMap(WarCombat b,bool defender)
        {
            int id=b.Raid?1:0;
            if(!tacticalMaps[id])tacticalMaps[id]=TacticalTerrain(b.Raid);
            float left=24,top=ui.H-168,height=b.Raid?24:20;
            var box=R(left,top,144,144);
            Plate(R(left-9,top-9,162,162));
            ui.Photo(box,tacticalMaps[id]);
            if(b.FieldCell!=0)
            {
                float step=144/height;
                for(int y=b.Raid?0:4;y<height;y++)
                for(int x=0;x<24;x++)
                    if(b.HillAt(x,y))ui.Fill(R(left+x*6,top+144-(y+1)*step,6,step),Hex(0xbb904d,.85f));
            }
            Vector2 Spot(float x,float y)=>new(left+6*(Mathf.Clamp(x,0,23)+.5f),
                top+144*(Mathf.Clamp(y,0,height-1)+.5f)/height);
            var dots=b.Actors.Count>=48?ui.BeginArmyBars():null;
            foreach(var a in b.Actors)
            {
                if(!a.Alive||a.Cover)continue;
                Vector2 p=Spot(a.X,a.Y);
                Color tint=a.Support==C.Seat+1?Amber:a.Enemy!=defender?Hex(0xff3447):a.NpcRelief?Mint:Hex(0x13e7ff);
                if(a.Kind<0)
                {
                    float w=a.Width*5,h=a.Height*5;
                    Rect bounds=R(p.x-w/2,p.y-h/2,w,h);
                    var color=a.Fort?tint:Hex(0xe8dcc2);
                    if(dots!=null)dots.Dot(bounds,color);
                    else ui.Fill(bounds,color);
                    continue;
                }
                if(dots!=null)
                {
                    dots.Dot(R(p.x-4,p.y-4,8,8),Deep);
                    dots.Dot(R(p.x-3,p.y-3,6,6),tint);
                }
                else
                {
                    ui.Panel(R(p.x-5,p.y-5,10,10),Skin.Disc,Deep);
                    ui.Panel(R(p.x-3.5f,p.y-3.5f,7,7),Skin.Disc,tint);
                }
            }
            if(!b.FieldClash)
            {
                var goal=Spot(b.GoalX,b.GoalY);
                ui.Panel(R(goal.x-11,goal.y-11,22,22),Skin.Aim,Amber);
            }
            ui.Hit(box,()=>view.Frame((ui.pointer.x-left)/6-.5f,(ui.pointer.y-top)*height/144-.5f,1.67f));
        }

        void FocusCombatButton(WarCombat b)
        {
            Btn(R(190,ui.H-92,151,69),b.FieldClash?"교전 보기":"목표 보기",()=>{
                if(!b.FieldClash){view.Frame(b.GoalX,b.GoalY,1.7f);return;}
                var center=WarView.ContactCenter(b);
                view.Frame(center.x,center.y,1.48f);
            });
        }

        void ContactMeter(WarCombat b,bool defender)
        {
            int left=b.ContactStrength(defender),right=b.ContactStrength(!defender);
            int total=left+right;
            float split=total==0?.5f:left/(float)total;
            string first=npcBattle==null?"아군":defender?"방어 측":"공격 측";
            string second=npcBattle==null?"적군":defender?"공격 측":"방어 측";
            Text(R(408,12,160,34),first+"   "+left,20,Aqua);
            Text(R(568,12,171,34),"전투 병력 체력",18,White);
            Text(R(739,12,160,34),right+"   "+second,20,Salmon);
            ui.Fill(R(415,49,477,13),Salmon);
            ui.Fill(R(415,49,477*split,13),Aqua);
            ui.Fill(R(413+477*split,46,4,19),White);
        }
        void Combat(WarRun r)
        {
            var b=r.Battle;if(b==null)return;
            bool defender=view.Defending;
            bool helping=npcBattle==null&&playback==null&&r.AidStart>0;
            // Batch moving markers separately from the minimap so each group
            // stays in its original canvas layer, including in defense replays.
            var bars=b.Actors.Count>=48?ui.BeginArmyBars():null;
            float marker=b.Actors.Count>=96?view.BattleMarkerScale:1;
            foreach(var a in b.Actors)
            {
                if(a.Cover)continue;
                var p=ui.ScreenPoint(view.ActorPoint(a));
                if(p.x<0||p.x>ui.W||p.y<0||p.y>ui.H)continue;
                if(a.Alive&&(a.Kind>=0||a.Hp<a.MaxHp||a.Objective))
                {
                    float size=a.Objective?111:a.Domain==1?84:61;
                    float hp=a.Hp/(float)a.MaxHp;
                    if(bars!=null)
                    {
                        // Keep every health bar visible without covering the
                        // entire model in a dense, zoomed-out formation.
                        if(!a.Objective)size*=marker;
                        float height=a.Objective?13:5+8*marker;
                        bars.Add(R(p.x-size*.5f-2,p.y-10-height,size+4,height),hp,a.Enemy!=defender,false);
                    }
                    else Bar(p.x-size*.5f,p.y-21,size,hp,a.Support==C.Seat+1?Amber:a.Enemy!=defender?Hex(0xff3651):Hex(0x17f8ae),9);
                    if(a.Support==C.Seat+1)
                    {
                        ui.Panel(R(p.x-13,p.y-43,26,20),Skin.Chevron,Deep);
                        ui.Panel(R(p.x-11,p.y-42,22,17),Skin.Chevron,Amber);
                    }
                    else if(a.NpcRelief)
                    {
                        var mark=a.Enemy==defender?Mint:Salmon;
                        ui.Panel(R(p.x-10,p.y-43,20,20),Skin.Disc,Deep);
                        ui.Fill(R(p.x-7,p.y-35,14,4),mark);
                        ui.Fill(R(p.x-2,p.y-40,4,14),mark);
                    }
                }
            }
            Plate(R(396,9,515,67));
            string label=b.Raid?"파괴율 "+b.Damage+"%":b.Mission==15?"포대 "+b.Damage+"%":b.Mission==16?"차량 피해 "+b.Damage+"%":
                b.Mission==3?"방어 "+b.Wave+" / 3":WarCombat.Occupation(b.Mission)?"점령 "+b.Capture+"%":"임무 진행";
            float ratio=b.Raid||b.Mission==15||b.Mission==16?b.Damage/100f:WarCombat.Occupation(b.Mission)?b.Capture/100f:b.Ticks/(20f*b.Limit);
            if(b.FieldClash)
            {
                ContactMeter(b,defender);
                if(playback==null&&npcResult==null)ContactAidHud(r,b,defender);
            }
            else if((npcBattle!=null||helping||WatchingHome)&&b.Raid)
            {
                Bar(414,23,285,b.Damage/100f,Salmon,13);
                Bar(414,49,285,b.Capture/100f,Aqua,13);
                Text(R(712,15,181,27),"파괴율 "+b.Damage+"%",19,Salmon);
                Text(R(712,41,181,27),"점령 "+b.Capture+"%",19,Aqua);
            }
            else
            {
                Bar(415,31,275,ratio,Hex(0x08EAF5),23);
                Text(R(697,9,207,64),label,26,Amber);
            }
            if(!b.FieldClash&&npcResult==null&&(npcBattle!=null||helping))
                NpcAttackHud(b,npcBattle!=null?battleSeat:r.AidSeat,npcBattle!=null?battleStart:r.AidStart);
            if(npcBattle!=null)
            {
                NpcBattleHud(b);
                return;
            }
            bool joint=playback==null&&r.Joint&&!b.FieldClash&&!r.Encounter;
            if(WatchingHome&&homeRaid!=null)HomeBattleHud(b);
            else if(!b.FieldClash&&!r.JoinedAssault)ReliefHud(b);
            Plate(R(ui.W-512,9,163,67));Text(R(ui.W-512,9,163,65),"자동 전투",25);
            long clock=(b.FieldClash?b.Limit*WarCombat.Hz-b.Ticks:b.Ticks)*1000L/WarCombat.Hz;
            Plate(R(ui.W-341,9,170,67));Icon(Glyph.Time,R(ui.W-333,16,53,53));Text(R(ui.W-286,9,108,65),Clock(clock),26);
            if(helping)
            {
                AidCombatHud(r,b);
                return;
            }
            if(b.FieldClash&&playback==null)
            {
                OwnAidHud(r);
                TacticalMap(b,defender);
                FocusCombatButton(b);
                Btn(R(350,ui.H-92,151,69),"전체 전장",()=>view.Frame(11.5f,8.4f));
                Plate(R(510,ui.H-99,ui.W-532,81),4);
                string side=defender?"방어":"공격";
                Text(R(524,ui.H-97,ui.W-560,38),WarText.User(C.Name)+"  ("+side+")   VS   "+WarText.Company(W.Seats[r.ContactWith-1]),23,Amber);
                Text(R(524,ui.H-59,ui.W-560,32),"적 전멸 시 승리   ·   시간 종료 또는 교전 불가 시 남은 전투 병력 체력으로 판정   ·   동률이면 방어 측 승리",18,Steel);
                return;
            }
            if(joint&&r.JoinedAssault)
            {
                Btn(R(ui.W-274,ui.H-99,254,81),$"선발 {r.LeadColumn+1}부대 보기",()=>SelectColumn(r.LeadColumn),1,24);
            }
            else if(playback==null)
            {
                if(joint)Btn(R(ui.W-274,ui.H-99,254,81),b.Retreat?"퇴각 중":"전 부대 철수",
                    b.Retreat?null:()=>Ask("합동 공격을 중단하고 함께 철수할까요?",()=>Send("recall")),3,26);
                else
                {
                    Btn(R(ui.W-274,ui.H-99,254,81),"    "+(b.Retreat?"퇴각 중":"철수"),()=>Send("recall"),3,35);
                    Icon(Glyph.Flag,R(ui.W-243,ui.H-89,57,57));
                }
            }
            else
            {
                Btn(R(ui.W-258,ui.H-104,234,81),"관전 종료",()=>playback=null,1,28);
                if(b.Done)Btn(R(ui.W-503,ui.H-104,234,81),"다시 재생",()=>Watch(recording),2,26);
            }
            TacticalMap(b,defender);
            FocusCombatButton(b);
            Btn(R(350,ui.H-92,151,69),"전체 전장",()=>view.Frame(11.5f,b.Raid?11:8.4f));
            if(joint)
            {
                Plate(R(510,ui.H-99,ui.W-795,81),4);
                Text(R(519,ui.H-97,ui.W-813,39),$"{AssaultName(r)}  ·  합동 공격    /    선발 {r.LeadColumn+1}부대",21,Mint);
                Text(R(519,ui.H-58,ui.W-813,34),AssaultSchedule(r),19,Steel);
                return;
            }
            Plate(R(510,ui.H-92,400,69),4);
            Text(R(520,ui.H-92,380,69),b.FieldClash?"이동 중 조우전":defender?"적의 지휘소 점령을 저지하세요.":Goals[b.Mission],18,White,false,true);
        }

        void AidCombatHud(WarRun r,WarCombat b)
        {
            TacticalMap(b,r.AidDefender);
            int alive=0,allies=0,enemies=0;
            float x=0,y=0;
            foreach(var a in b.Actors)
            {
                if(a.Kind<0||a.Hp<=0||a.Cover)continue;
                if(a.Enemy==r.AidDefender)allies++;else enemies++;
                if(a.Support!=C.Seat+1||r.AidOwn&&a.SupportColumn!=column)continue;
                alive++;x+=a.X;y+=a.Y;
            }
            FocusCombatButton(b);
            Btn(R(350,ui.H-92,151,69),"전체 전장",()=>view.Frame(11.5f,b.Raid?11:8.4f));
            Plate(R(510,ui.H-99,ui.W-821,81),4);
            Text(R(520,ui.H-97,ui.W-841,38),AidAlly(r)+"   ·   "+(r.AidDefender?"방어선 유지":"작전 지원 중"),22,Mint);
            string after=r.AidDetour?"승리 시 원래 경로로 복귀":"교전 종료 후 자동 귀환";
            Text(R(520,ui.H-60,ui.W-841,34),$"아군 {allies}기    적군 {enemies}기    ·    "+after,18,Steel);
            Btn(R(ui.W-301,ui.H-99,282,81),alive==0?"지원대 전멸":$"내 지원대  {alive} / {r.Deployed}",
                alive>0?()=>view.Frame(x/alive,y/alive-1f,1.33f):null,alive>0?2:0,26);
        }

        void Report(WarRun r)
        {
            float x=ui.W-510;
            Plate(R(x,-8,522,ui.H+16),4);ui.Panel(R(x+111,22,288,102),Skin.Wings,Amber);
            ui.Panel(R(x+198,5,114,112),Skin.Medal);
            Text(R(x+16,109,478,84),r.AssaultOver?"합류 전 종료":r.Won?"임무 성공":r.Retreat?"작전 중단":"임무 실패",62,r.Won?Amber:Salmon);
            Plate(R(x+20,205,470,69),1);
            Text(R(x+16,205,478,67),r.Joint?$"{column+1}부대  ·  {AssaultName(r)} 합동 공격":
                r.AidStart>0?AidAlly(r)+"  ·  "+AidTitle(r):Operation(r.Mission,r.Site),r.Joint?24:r.AidStart>0?27:34);
            Plate(R(x+20,285,470,90),1);
            ui.Panel(R(x+77,292,80,74),Skin.Coin);
            if(r.JoinedAssault)Text(R(x+146,285,296,86),$"선발 {r.LeadColumn+1}부대에서 정산",24,Mint);
            else Text(R(x+146,285,296,86),r.Ticket>0?"모집권   "+r.Ticket+" G":"+"+(r.Pay+r.Bonus).ToString("N0")+" G",49,White);
            int refilled=r.RefilledLossIds?.Length??0;
            Info(R(x+21,389,468,70),Glyph.Army,refilled>0?"파견+보충 / 출진":"파견 / 출진",
                r.Original+(refilled>0?" + "+refilled:"")+"  /  "+r.Deployed);
            Info(R(x+21,464,468,70),Glyph.Helmet,r.Practice?"모의 손실":"전사 · 파괴",r.Dead.Count+"",Salmon);
            Info(R(x+21,539,468,70),Glyph.Heart,"생존 귀환",r.Squad.Count+"",Mint);
            int home=r.HomeOnReturn>=0?r.HomeOnReturn:C.Units.Count(u=>!WarRules.Away(C,u.Id));
            int returned=r.Practice?r.Original:r.Squad.Count;
            Info(R(x+21,614,468,70),Glyph.Fort,"기지 병력",Math.Max(0,home-returned)+"  →  "+home,Mint);
            string balance=refilled>0?$"손실 환산 {r.Loss} G":"보충 후 "+((r.Pay+r.Bonus)-(r.Practice?0:r.Loss))+" G";
            Text(R(x+17,688,476,50),r.Message+"    ·    "+balance,20,Steel,false,true);
            if(r.Battle!=null)
            {
                int sent=0,lost=0;
                foreach(var a in r.Battle.Actors)
                {
                    if(!a.NpcRelief||a.Enemy!=view.Defending)continue;
                    sent++;
                    if(a.Hp<=0)lost++;
                }
                if(sent>0)
                {
                    Plate(R(24,90,408,68),4);
                    Icon(Glyph.Army,R(35,99,54,50));
                    Text(R(95,91,326,66),$"자국 지원군   {sent}기 합류   ·   {lost}기 손실",21,Mint);
                }
            }
            var sortie=C.SortieAt(column);
            if(r.Battle!=null&&sortie?.Start>0)
                Btn(R(23,ui.H-99,250,73),"전투 다시보기",()=>Watch(sortie),1,23);
            Btn(ReportRect,"기지로",()=>Send("report"),2,62);
        }
    }
}
