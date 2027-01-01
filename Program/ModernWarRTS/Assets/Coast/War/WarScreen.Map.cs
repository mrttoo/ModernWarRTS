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
        static readonly string[] Goals={
            "수송차가 출구를 지날 때까지\n지상군으로 가까이 호위하세요.","일반 보병으로 깃발을 3초간 점령하세요.",
            "적 초소를 파괴하고 보병으로 점령하세요.","세 차례의 공세에서 중계소를 지키세요.",
            "전투 함정으로 수송선을 호위하세요.","수송선에 보병을 태워 상륙하세요.",
            "항만을 제압하고 보병으로 점령하세요.","수송기로 지상군을 공수하고 차량을 호위하세요.",
            "지휘소를 파괴하고 보병으로 점령하세요.","내 기지를 공격합니다. 병력 손실이 없습니다.",
            "지상 부대 2개로 45초간 버티세요.","고용주의 보급차로 재기 모집권을 받습니다.",
            "수도 수비대를 돌파한 뒤 깃발을 점령하세요.","적 지휘소를 파괴하고 보병으로 점령하세요.","매복 부대를 격파하세요.",
            "항공기를 출진시켜 방공포와 박격포를 파괴하세요.","보급 차량이 빠져나가기 전에 저지하세요."};
        static readonly int[] Contracts={0,1,2,3,4,5,6,7,8,9,10,11};
        void AutoPick()
        {
            squad.Clear();preview=null;
            if(mission==11)return;
            int Rank(WarUnit u)
            {
                int k=u.Kind;
                if(mission==4)return Domain(k)==1&&k!=4?0:Domain(k)==2?1:8;
                if(mission==5&&k==4||mission==7&&site<0&&k==7)return 0;
                if(site>=0&&mission==6&&Domain(k)==2&&k!=7)return 1;
                if(k==0)return 2;
                if(k==1||k==11)return 3;
                if(k==2||k==8)return 4;
                if(k==4||k==7)return 9;
                return 5;
            }
            var available=C.Units.Where(AvailableUnit).OrderBy(Rank).ThenByDescending(u=>u.XP).ToList();
            foreach(var u in available.GroupBy(u=>u.Kind).SelectMany(g=>g.Take(1)).Concat(available))
            {
                if(squad.Count>=(mission==0||mission==1?4:mission==10?2:8))break;
                if(!squad.Contains(u.Id)&&Rank(u)<8)squad.Add(u.Id);
            }
        }
        WarRun Preview()
        {
            if(preview!=null&&preview.Mission==mission&&preview.Site==site&&preview.Target==target&&preview.Safe==safe&&preview.Squad.Count==squad.Count)
            {
                int match=0;
                while(match<squad.Count&&preview.Squad[match].Id==squad[match])match++;
                if(match==squad.Count)return preview;
            }
            var r=new WarRun{Mission=mission,Site=site,Target=target,Safe=safe,X=Me.X,Y=Me.Y};
            foreach(int id in squad){var u=C.Units.Find(v=>v.Id==id);if(u!=null)r.Squad.Add(u);}
            var stops=via.ToArray();
            WarRules.Plan(W,C,r,stops);
            // Danger weights only affect road choices. A convoy's escort
            // and a pure fleet use the same sea lanes on either setting.
            view.Alternate=r.Path.Exists(p=>p.Mode==WarLeg.Bridge)?
                WarRules.Route(W,C,mission,site,target,!safe,stops,r.Squad):null;
            r.Duration=WarRules.Travel(W,C,r)*1000L;
            return preview=r;
        }
        void Choose(int m,int spot=-1,int opponent=-1)
        {
            addingStop=false;via.Clear();
            if(spot>=0||opponent>=0)
            {
                int active=WarRules.AssaultColumn(C,spot,opponent);
                if(active>=0)m=WarRules.AssaultOrder(C,active).Mission;
            }
            Change(Tab.Map);mission=m;site=spot;target=opponent;AutoPick();
        }
        float MapDistance(Vector2 p,Vector2 foot)
        {
            float height=view.MapIconPixels;
            // Accept the roof as well as the ground anchor on tall buildings.
            foot.y-=Mathf.Clamp(foot.y-p.y,0,height);
            return Vector2.Distance(p,foot);
        }
        void PickMap(Vector2 p)
        {
            float best=Mathf.Clamp(view.MapIconPixels*.82f,17,90);int location=-1,seat=-1;
            foreach(var s in W.Sites)
            {
                float distance=MapDistance(p,Screen(s.X,s.Y));
                if(distance<best){best=distance;location=s.Id;}
            }
            if(addingStop&&tab==Tab.Map)
            {
                if(location>=0)PickSite(location);
                else Tell("경유할 전략 거점을 선택하세요.");
                return;
            }
            foreach(var s in W.Seats)
            {
                float distance=MapDistance(p,Screen(s.X,s.Y));
                if(distance<best){best=distance;location=-1;seat=s.Id;}
            }
            int contract=-1;
            for(int m=2;m<=8;m++)
            {
                var q=WarFront.ContractPoint(Me.Nation,m);
                float distance=MapDistance(p,Screen(q.X,q.Y));
                if(distance<best){best=distance;contract=m;}
            }
            if(contract>=0)Choose(contract);
            else if(location>=0)PickSite(location);
            else if(seat==C.Seat)Change(Tab.Home);
            else if(seat>=0){person=seat;Change(Tab.Scout);}
        }
        void PickSite(int id)
        {
            if(addingStop&&tab==Tab.Map)
            {
                if(id==site||id==21&&W.Phase<4||via.Contains(id)){Tell("다른 경유지를 선택하세요.");return;}
                if(via.Count<3)via.Add(id);
                addingStop=false;preview=null;
                return;
            }
            var s=W.Sites[id];
            Choose(s.Nation==Me.Nation?3:id==21?12:s.Previous==Me.Nation?2:1,id);
        }
        string Operation(int m,int spot)
        {
            if(spot<0)return Missions[m];
            return m switch{0=>"보급 호위",1=>"영토 점령",2=>"영토 탈환",3=>spot==21?"수도 방어":"방어 지원",
                5=>"상륙 작전",6=>"공중 지원",7=>"보급로 차단",_=>Missions[m]};
        }
        static readonly (WarLeg Mode,string Label)[] RouteKey={
            (WarLeg.Road,"도로"),(WarLeg.Bridge,"교량"),(WarLeg.Transport,"수송선"),
            (WarLeg.Fleet,"함대"),(WarLeg.Air,"항공")
        };

        // Only show the travel modes used on this itinerary. Route labels
        // have no hit target, so clicking a coastal objective still selects it.
        void RouteGuide(WarRun r)
        {
            if(r.Path.Count<2)return;
            int used=r.Fleet is {Count:>0}?1<<(int)WarLeg.Fleet:0;
            Vector2 lastLabel=new(-400,-400);
            for(int i=1;i<r.Path.Count;i++)
            {
                var before=r.Path[i].Mode;
                if(before!=WarLeg.Landing)used|=1<<(int)before;
                if(i+1==r.Path.Count||view.MapZoom<2.2f)continue;
                bool water=before==WarLeg.Transport;
                if(water==(r.Path[i+1].Mode==WarLeg.Transport))continue;
                var pos=Screen(r.Path[i].X,r.Path[i].Y);
                if(pos.x<50||pos.x>X-50||pos.y<196||pos.y>ui.H-159||
                    Mathf.Abs(lastLabel.x-pos.x)<72&&Mathf.Abs(lastLabel.y-pos.y)<36)continue;
                bool boarding=water==(r.Phase==3);
                var label=R(pos.x-33,pos.y-49,66,32);
                Plate(label,4);Text(label,boarding?"승선":"하선",16,WarView.RouteTint(WarLeg.Transport));
                lastLabel=pos;
            }
            int count=0;
            foreach(var key in RouteKey)if((used&(1<<(int)key.Mode))!=0)count++;
            if(count==0)return;
            float width=Mathf.Min(92,(X-610)/count);
            if(width<68)return;
            // With an active sortie the bottom dock is absent. Leave room
            // just above the legend for a pinned card on a crowded chart.
            float left=(X-width*count)*.5f,top=ui.H-(marchPin!=MarchPin.None&&Run!=null?58:143);
            routeLegend=R(left-7,top,width*count+14,42);
            Plate(routeLegend,4);
            foreach(var key in RouteKey)
            {
                if((used&(1<<(int)key.Mode))==0)continue;
                ui.Fill(R(left+5,top+18,15,6),WarView.RouteTint(key.Mode));
                Text(R(left+22,top,width-24,42),key.Label,17);
                left+=width;
            }
        }
        string RouteDestination(WarRun r)
        {
            if(r.Phase==3||r.ContactReturn)return r.AidDetour?"경로 복귀 지점":"내 기지";
            if(r.AidOwn)return $"{r.AidColumn+1}부대 합류 지점";
            if(r.AidContact)return "조우전 합류 지점";
            if(r.Site>=0)return W.Sites[r.Site].Name;
            if(r.Target>=0)return WarText.Company(W.Seats[r.Target])+" 기지";
            return Missions[r.Mission];
        }

        (long left,float progress) MarchTiming(WarRun r,long? pausedAt=null)
        {
            // A scripted ambush ends this leg halfway through the march.
            // Include the remaining road, excluding any time spent fighting.
            long afterContact=!r.ContactReturn&&r.Phase!=3&&r.Ambush?r.Duration/2:0;
            long left=Math.Max(0,r.End-(pausedAt??view.ExpeditionTime))+afterContact;
            long span=Math.Max(1,r.End-r.Start+afterContact);
            return (left,1-left/(float)span);
        }

        void ShowRegion(float x,float y)
        {
            StopFollowingMarch();
            view.Region(x,y);
        }

        void ShowOverview()
        {
            StopFollowingMarch();
            view.Overview();
        }

        void MapMarks(WarRun r)
        {
            var home=Screen(Me.X,Me.Y);
            if(home.x>61&&home.x<X-61&&home.y>78&&home.y<ui.H-160&&view.MapZoom>1.35f)
                Btn(R(home.x-61,home.y+Mathf.Min(48,view.MapIconPixels*.75f),122,38),"내 기지",()=>ShowRegion(Me.X,Me.Y),1,17);
            foreach(var s in W.Sites)
            {
                var p=Screen(s.X,s.Y);
                if(p.x<30||p.x>X-43||p.y<125||p.y>ui.H-110)continue;
                if(s.Id==r.Site)continue;
                int index=Run==null?via.IndexOf(s.Id):-1;
                if(index>=0)
                {
                    Btn(R(p.x-36,p.y-43,72,39),(index+1)+"  ×",()=>{via.Remove(s.Id);preview=null;},2,18);
                    continue;
                }
                if((s.Kind==7||s.Id==Guild?.Site)&&view.MapZoom>1.5f||MapDistance(ui.pointer,p)<Mathf.Max(18,view.MapIconPixels*.77f))
                    Btn(R(Mathf.Clamp(p.x-62,4,X-128),Mathf.Max(80,p.y-44-view.MapIconPixels),124,34),s.Name,
                        Run==null?()=>PickSite(s.Id):null,4,16,Flag(s.Nation));
            }
            if(Run==null&&!addingStop)
            for(int m=2;m<=8;m++)
            {
                if(r.Mission==m&&r.Site<0)continue;
                var point=WarFront.ContractPoint(Me.Nation,m);
                var p=Screen(point.X,point.Y);
                if(p.x<0||p.x>X||p.y<80||p.y>ui.H-92||MapDistance(ui.pointer,p)>Mathf.Max(16,view.MapIconPixels*.77f))continue;
                int contract=m;
                Btn(R(Mathf.Clamp(p.x-92,4,X-188),Mathf.Max(80,p.y-48-view.MapIconPixels),184,38),
                    Missions[m],()=>Choose(contract),4,17,Amber);
                break;
            }
            RouteGuide(r);
            var end=r.Path[r.Phase==3?0:r.Path.Count-1];
            var q=Screen(end.X,end.Y);
            if(q.x>0&&q.x<X&&q.y>80&&q.y<ui.H-92&&(view.MapZoom>1.5f||MapDistance(ui.pointer,q)<24))
            {
                string goal=RouteDestination(r);
                var label=R(Mathf.Clamp(q.x-92,4,X-188),Mathf.Max(80,q.y-52-view.MapIconPixels),184,42);
                if(label.Overlaps(AutoSpectateRect))label.y=AutoSpectateRect.yMax+8;
                routeLabel=label;
                bool defending=r.Phase==3?RecalledHome(r):r.AidDefender&&!r.AidContact;
                Plate(label,defending?1:3);
                Text(label,defending?"방어  ·  "+goal:goal,defending?17:19,defending?Mint:White);
                if(r.AidOwn&&r.Phase==0)ui.Hit(label,()=>SelectColumn(r.AidColumn));
            }
            float y=RadarTop+33;
            Btn(R(164,y,128,50),"전체 지도",ShowOverview);
            Btn(R(164,y+58,128,50),"내 기지",()=>ShowRegion(Me.X,Me.Y));
            Btn(R(X-156,y,139,50),"경로 보기",()=>{StopFollowingMarch();view.FitRoute(r);});
            Btn(R(X-156,y+58,139,50),r.Phase==3?(r.AidDetour?"복귀 지점":"귀환 지점"):"목표 보기",()=>ShowRegion(end.X,end.Y));
            ZoomControls();
        }
        // The first entries match the zero-based dispatch slots. Names are saved in PlayerPrefs.
        enum WatchGroup { Column1, Column2, Column3, AlliedNpc, EnemyNpc }
        enum WatchScope { All, Columns, Npcs }
        readonly string autoSpectateKey;
        readonly bool[] autoSpectate=new bool[Slots+2];
        bool AutoSpectate(WatchGroup group)=>autoSpectate[(int)group];
        bool AutoWatchColumn=>AutoSpectate((WatchGroup)column);
        Rect AutoSpectateRect=>R(X-742,84,570,64);
        Rect SpectateActionRect(WatchScope scope,bool enable)
        {
            var bar=AutoSpectateRect;
            if(scope==WatchScope.All)return R(bar.x+(enable?8:82),bar.y+24,70,34);
            float right=bar.x+(scope==WatchScope.Columns?370:564);
            return R(right-(enable?98:47),bar.y+4,47,26);
        }

        Rect SpectateSwitchRect(WatchGroup group)
        {
            var bar=AutoSpectateRect;
            int index=(int)group;
            if(index<Slots)return R(bar.x+158+72*index,bar.y+32,68,28);
            return R(bar.x+378+95*(index-Slots),bar.y+32,91,28);
        }

        void LoadAutoSpectate()
        {
            // Inherit the last shared setting for each switch until it has its own value.
            int previous=PlayerPrefs.GetInt(autoSpectateKey,1);
            int player=PlayerPrefs.GetInt(autoSpectateKey+".Player",previous);
            int npc=PlayerPrefs.GetInt(autoSpectateKey+".NPC",previous);
            for(int i=0;i<Slots;i++)Load((WatchGroup)i,player);
            Load(WatchGroup.AlliedNpc,npc);
            Load(WatchGroup.EnemyNpc,npc);
            void Load(WatchGroup group,int fallback)=>
                autoSpectate[(int)group]=PlayerPrefs.GetInt(autoSpectateKey+"."+group,fallback)!=0;
        }

        void SetAutoSpectate(WatchGroup group,bool enabled)
        {
            autoSpectate[(int)group]=enabled;
            PlayerPrefs.SetInt(autoSpectateKey+"."+group,enabled?1:0);
        }

        void ToggleAutoSpectate(WatchGroup group)
        {
            SetAutoSpectate(group,!AutoSpectate(group));
            PlayerPrefs.Save();
        }

        void SetAutoSpectateRange(int start,int count,bool enabled)
        {
            for(int i=start;i<start+count;i++)SetAutoSpectate((WatchGroup)i,enabled);
            PlayerPrefs.Save();
        }

        void SpectateActions(WatchScope scope,string caption)
        {
            bool all=scope==WatchScope.All;
            int start=scope==WatchScope.Npcs?Slots:0;
            int count=scope==WatchScope.Columns?Slots:autoSpectate.Length-start;
            var bar=AutoSpectateRect;
            var on=SpectateActionRect(scope,true);
            float left=bar.x+(scope==WatchScope.Columns?158:378);
            var title=all?R(bar.x+8,bar.y+2,144,22):R(left,on.y,on.x-left-4,on.height);
            Text(title,caption,all?17:16,Steel);
            ActionButton(on,true,all?"전체 켜기":"켜기");
            ActionButton(SpectateActionRect(scope,false),false,all?"전체 끄기":"끄기");

            void ActionButton(Rect box,bool enable,string label)
            {
                bool available=Array.IndexOf(autoSpectate,!enable,start,count)>=0;
                int style=available&&box.Contains(ui.pointer)?CompactPanel+1:CompactPanel;
                Btn(box,label,available?()=>SetAutoSpectateRange(start,count,enable):null,
                    style,14,available?(enable?Mint:Salmon):Hex(0x8395B0));
            }
        }

        void SpectateSwitch(WatchGroup group,string label)
        {
            bool enabled=AutoSpectate(group);
            var box=SpectateSwitchRect(group);
            bool over=box.Contains(ui.pointer);
            Btn(box,"",()=>ToggleAutoSpectate(group),CompactPanel+(enabled||over?1:0));
            if(over)box.y+=down?2:-2;
            float x=box.x+7,y=box.center.y-6;
            ui.Fill(R(x,y,12,12),enabled?Mint:Steel);
            if(enabled)ui.Panel(R(x+1,y+1,10,10),Skin.Check,Deep);
            else ui.Fill(R(x+2,y+2,8,8),Deep);
            Text(R(box.x+20,box.y,box.width-25,26),label,15,enabled?White:Steel);
        }

        void ZoomControls()
        {
            var box=AutoSpectateRect;
            Plate(box,4);
            ui.Hit(box,()=>{});
            SpectateActions(WatchScope.All,"자동 관전");
            SpectateActions(WatchScope.Columns,"내 부대");
            SpectateActions(WatchScope.Npcs,"NPC 부대");
            SpectateSwitch(WatchGroup.Column1,"1부대");
            SpectateSwitch(WatchGroup.Column2,"2부대");
            SpectateSwitch(WatchGroup.Column3,"3부대");
            SpectateSwitch(WatchGroup.AlliedNpc,"자국 NPC");
            SpectateSwitch(WatchGroup.EnemyNpc,"적국 NPC");
            float x=box.xMax+8,y=box.y+6;
            Plate(R(x,y,148,52));
            Btn(R(x,y,44,52),"−",()=>view.ZoomMap(-1),0,26);
            Text(R(x+44,y,60,52),"× "+view.MapZoom.ToString("0.#"),18,Aqua);
            Btn(R(x+104,y,44,52),"+",()=>view.ZoomMap(1),0,26);
        }
        // Use the same unit and facility renders as the map, including the
        // correct ownership colours when the target is a friendly site.
        void Destination(WarRun r)
        {
            int objective=WarCombat.ObjectiveType(r);
            bool enemy=objective is not (0 or 3 or 4 or 7 or 10 or 11);
            int building=objective switch{4 or 5 or 6=>3,7 or 15=>4,0 or 10 or 11=>1,2 or 16=>2,_=>0};
            int unit=objective switch{4 or 5 or 6=>3,7 or 15=>5,3 or 10=>0,0 or 11 or 16=>10,_=>1};
            float x=X+18;
            Plate(R(x-8,157,395,158),1);
            for(int i=0;i<10;i++)ui.Fill(R(x,167+i*7,379,8),Color.Lerp(Hex(0x1367AF),Hex(0xa2edff),i*.104f));
            ui.Fill(R(x,235,379,18),Hex(0x98aa56));
            ui.Fill(R(x,252,379,52),Hex(building==3?0x067495:0x566577));
            for(int i=0;i<17;i++)
                ui.Fill(R(x+5+(i*103%336),254+(i*13%45),20+i%5*3,2),Hex(0xc1ebff,.47f));
            ui.Photo(R(x+153,162,194,117),view.BuildingPortrait(0,enemy));
            ui.Photo(R(x+2,162,218,141),view.BuildingPortrait(building,enemy));
            ui.Photo(R(x+190,204,185,102),view.Portrait(unit,enemy));
            if(target>=0)
            {
                var enemyBase=W.Seats[target];
                Plate(R(x+1,268,286,38));
                Text(R(x+6,270,276,34),WarText.Company(enemyBase)+"   ·   "+(enemyBase.AI?"AI":"플레이어"),18,Salmon);
            }
            if(site<0)return;
            var s=W.Sites[site];
            Plate(R(x+1,268,222,38));
            Text(R(x+6,270,212,34),s.Name+"   ·   "+(s.Nation<0?"중립":Countries[s.Nation]),18,Flag(s.Nation));
        }
        void MapPanel()
        {
            var r=Preview();MapMarks(r);
            if(tab==Tab.Dispatch){Army(true);return;}
            if(tab==Tab.Intel)
            {
                Head("임무 게시판","일반 수당   "+(3-C.Bonuses)+" / 3   ·   일일 갱신");
                Paging(Contracts.Length,7,711);
                for(int i=0;i<7&&page*7+i<Contracts.Length;i++)
                {
                    int m=Contracts[page*7+i];var e=WarRules.Gate(W,C,m);
                    var rect=R(X+10,129+i*81,395,76);
                    Btn(rect,"",()=>{if(e!=null)Tell(e);else Choose(m);},mission==m?1:0);
                    Text(R(rect.x+15,rect.y+4,364,36),Missions[m],22,e==null?White:Grey,true);
                    Text(R(rect.x+15,rect.y+38,364,31),e??(m==11?"전용 모집권":(WarRules.Payout(W,C,m,-1,false)+WarRules.Payout(W,C,m,-1,true))+" G"),17,e==null?Amber:Grey,true);
                }
                Main("국가 작전",()=>Change(Tab.Board));return;
            }
            if(tab!=Tab.Map){Social();return;}
            Head(GameText.F($"전략 지도  ·  {column+1}부대"));
            if(C.Stage>=2&&mission!=9&&mission!=10&&mission!=11)
            {
                Btn(R(16,RadarTop-57,140,50),addingStop?"선택 취소":"경유지 + "+via.Count+"/3",
                    via.Count<3?()=>addingStop=!addingStop:null,addingStop?2:1,17);
                if(via.Count>0)Btn(R(164,RadarTop-24,128,50),"되돌리기",()=>{via.RemoveAt(via.Count-1);preview=null;},0,17);
            }
            Btn(R(X+9,98,194,52),"임무 게시판",()=>Change(Tab.Intel),site<0?1:0,20);
            Btn(R(X+211,98,194,52),"국가 작전",()=>Change(Tab.Board),site>=0?1:0,20);
            Destination(r);
            int jointSlot=site<0&&target<0?-1:WarRules.AssaultColumn(C,site,target);
            bool joint=jointSlot>=0;
            bool liveAttack=joint&&C.RunAt(jointSlot) is {Phase:2,ContactWith:0,AidStart:0};
            // A cached path can become a forced march while the player is
            // editing the roster, or revert to a normal route after victory.
            if(site>=0||target>=0)r.Duration=WarRules.Travel(W,C,r)*1000L;
            Btn(R(X+10,320,395,60),joint?"합동 공격  ·  "+Operation(mission,site):Operation(mission,site),
                ()=>{if(target>=0)ShowSeat(target);else Change(site<0?Tab.Intel:Tab.Board);},2,joint?26:32);
            string need=WarRules.Gate(W,C,mission,site);
            if(!joint&&target>=0&&W.Seats[target].AI)need??=RaidRequirement(W.Seats[target]);
            string objective=liveAttack?$"{jointSlot+1}부대가 공격 중입니다.\n전투가 끝나기 전에 도착하면 자동 합류합니다.":
                joint?$"{jointSlot+1}부대와 같은 목표입니다.\n선발대가 지휘하고 후속 부대는 자동 합류합니다.":Goals[WarCombat.ObjectiveType(r)];
            Text(R(X+14,382,389,52),need??objective,joint?16:18,need==null?White:Salmon,false,true);
            int pay=WarRules.Payout(W,C,mission,site,false),bonus=WarRules.Payout(W,C,mission,site,true);
            Plate(R(X+10,435,395,56));
            ui.Panel(R(X+19,439,48,46),Skin.Coin);
            Text(R(X+76,435,132,56),joint?"공동 보상 1회":mission==11?"모집권":"보상",joint?18:25,White,true);
            string amount=mission==11?WarRules.Relief(C)+" G":pay.ToString("N0")+" G"+(bonus>0?" + "+bonus+" G":"");
            ui.Label(R(X+158,435,225,56),WarText.Display(amount),bonus>0?22:29,Amber,TextAnchor.MiddleRight,localizedText:true);
            Info(R(X+10,494,395,56),Glyph.Time,liveAttack?"긴급 합류":safe?"안전 우선":"최단 경로",Clock(r.Duration)+"  ⇄",liveAttack?Mint:Aqua);
            ui.Hit(R(X+10,494,395,56),()=>{safe=!safe;preview=null;});
            Info(R(X+10,553,395,56),Glyph.Army,"부대 편성",squad.Count+" / 8  ›");
            ui.Hit(R(X+10,553,395,135),()=>Change(Tab.Dispatch));
            int count=r.Squad.Count;
            for(int i=0;i<count&&i<4;i++)
            {
                float width=396f/Math.Max(3,Math.Min(4,count)),left=X+10+width*i;
                Plate(R(left,613,width-3,74));
                ui.Photo(R(left+4,616,width-11,66),view.Portrait(r.Squad[i].Kind));
                if(i==3&&count>4)
                {
                    Plate(R(left+width-58,647,56,41),1);
                    Text(R(left+width-58,647,56,41),"+"+(count-4),22);
                }
            }
            if(count==0&&mission!=11)Text(R(X+14,613,386,74),"부대를 선택하세요",22,Mint);
            if(site>=0&&Guild!=null)Btn(R(X+10,695,395,54),"길드 집결 목표 등록",()=>Send("guildmark",site));
            else Btn(R(X+10,695,395,54),mission==11?"후방 호송  ·  병력 불필요":"추천 부대 자동 편성",AutoPick);
            Main(joint?$"{column+1}부대 합동 출진":GameText.F($"{column+1}부대 출발"),()=>{
                if(need!=null){Tell(need);return;}
                if(squad.Count==0&&mission!=11){AutoPick();if(squad.Count==0){Tell("먼저 병력을 모집하세요.");return;}}
                void Start()
                {
                    if(joint&&WarRules.AssaultColumn(C,site,target)<0){Tell("합동 공격이 종료됐습니다. 목표를 다시 확인하세요.");return;}
                    if(Send("march",mission,site,target,safe?"safe":"fast",squad.ToArray()))sound?.Brief();
                }
                if(mission==13||Me.Partner>=0&&Me.Partner/32!=Me.Nation)
                    Ask((target>=0&&W.Seats[target].AI?"적 AI 기지를 습격합니다.":"적국 플레이어와 교전합니다.")+
                        "\n파괴된 병력은 영구 소실됩니다. 출발할까요?",Start);
                else Start();
            });
        }
        static string AidTitle(WarRun r)=>r.CallId>0?(r.AidDefender?"NPC 방어 지원":"NPC 합동 공격"):
            r.AidContact?"조우전 지원":r.AidDefender?"방어 지원":"공격 지원";
        string AidAlly(WarRun r)
        {
            if(r.AidOwn)return $"{r.AidColumn+1}부대";
            if(r.AidContact)return WarText.Company(W.Seats[r.AidAlly]);
            if(!r.AidDefender)return WarText.Company(W.Seats[r.AidSeat]);
            if(r.Site>=0)return W.Sites[r.Site].Name+" 수비대";
            return WarText.Company(W.Seats[r.Target]);
        }

        void RefillPanel(WarRun r)
        {
            ZoomControls();
            Head($"{column+1}부대 보충 생산",r.AidStart>0?AidTitle(r):Operation(r.Mission,r.Site));
            // A training job and the unit it creates share their ID. Completed
            // units stay in the progress count while the other lanes finish.
            Span<int> total=stackalloc int[Units.Length],done=stackalloc int[Units.Length];
            total.Clear();done.Clear();
            int gold=0,tickets=0,finished=0,kinds=0;
            foreach(int id in r.RefillJobIds)
            {
                int k=-1;
                foreach(var j in C.Jobs)
                    if(j.Id==id){k=j.Kind;gold+=j.Price;tickets+=j.Ticket;break;}
                if(k<0)
                    foreach(var u in C.Units)
                        if(u.Id==id){k=u.Kind;done[k]++;finished++;break;}
                if(k>=0&&total[k]++==0)kinds++;
            }
            int ready=r.Squad.Count+(r.RefillReserveIds?.Length??0)+finished;
            Plate(R(X+10,126,395,147),4);
            Text(R(X+31,136,197,47),"재출진까지",24,White,true);
            Text(R(X+218,130,171,58),Clock(r.End-Now),35,Mint);
            Text(R(X+31,184,195,43),$"확보   {ready} / {r.Original}기",21,White,true);
            Text(R(X+235,184,151,43),$"부족  {r.Original-ready}기",21,Amber);
            Bar(X+31,235,350,ready/(float)Math.Max(1,r.Original),Aqua,15);
            int row=0;
            for(int k=0;k<total.Length;k++)
            {
                if(total[k]==0)continue;
                WarJob active=null;
                foreach(var j in C.Jobs)
                    if(j.RefillColumn==column+1&&j.Kind==k&&j.End>0){active=j;break;}
                string timer=active!=null?Clock(active.End-Now):done[k]==total[k]?"완료":"예약";
                float progress=active==null?0:Mathf.Clamp01(1-(active.End-Now)/(float)Math.Max(1,active.End-active.Start));
                float h=304f/kinds;
                var box=R(X+10,283+row++*h,395,h-4);
                Plate(box,active!=null?1:0);
                if(kinds==1)
                {
                    ui.Photo(R(X+78,291,261,179),view.Portrait(k));
                    Text(R(X+20,468,375,47),Units[k]+$"   {done[k]} / {total[k]}기",25);
                    Text(R(X+20,515,375,34),active==null?timer:"다음 생산 완료   "+timer,20,Amber);
                }
                else
                {
                    float w=Mathf.Min(h*1.2f,110);
                    ui.Photo(R(box.x+6,box.center.y-w*.34f,w,w*.68f),view.Portrait(k));
                    Text(R(box.x+w+13,box.y,136,box.height),Units[k],19,White,true);
                    Text(R(box.x+235,box.y,65,box.height),$"{done[k]} / {total[k]}",18,Steel);
                    Text(R(box.x+302,box.y,83,box.height),timer,18,done[k]==total[k]?Mint:Amber);
                }
                if(kinds<=4)Bar(X+32,box.yMax-(kinds==1?25:15),348,(done[k]+progress)/total[k],Mint,kinds==1?10:6);
            }
            Text(R(X+10,588,395,43),$"미완료 생산 비용   {gold:N0} G"+(tickets>0?$"  ·  모집권 {tickets} G":""),19,Amber);
            int slot=column;
            Btn(R(X+10,633,395,55),"즉시 출진으로 변경",game.Busy?null:()=>ChooseRefill(slot,false),2,21);
            Btn(R(X+10,698,194,52),"내 기지",()=>ShowRegion(Me.X,Me.Y));
            Btn(R(X+211,698,194,52),"생산 대기열",()=>{OpenCompany();Change(Tab.Queue);},1);
            Main("재출진 취소",game.Busy?null:()=>CancelRefill(slot,r.RefillJobIds[0]),3);
        }

        void Trip(WarRun r)
        {
            if(r.WaitingRefill){RefillPanel(r);return;}
            r=view.MovingParty??r;
            if(r.HomeWaiting||r.HomeFighting)ZoomControls();
            else MapMarks(r);
            bool home=r.Phase==3;
            var (remaining,progress)=MarchTiming(r);
            if(home&&RecalledHome(r))
            {
                bool arrived=r.HomeWaiting||r.HomeFighting;
                Head($"{column+1}부대 기지 방어",WarText.User(C.Name)+"   ·   "+ColumnState(r));
                ui.Photo(R(X+55,132,300,209),view.Portrait(WarView.TravelKind(r,view.CurrentLeg(r))));
                Plate(R(X+21,351,373,46));
                Text(R(X+25,351,365,46),arrived?"내 기지 도착":r.AidDetour?"본대와 합류 후 기지 복귀":"방어선으로 복귀 중",21,Aqua);
                Text(R(X+10,402,395,72),arrived?HomeTiming():Clock(WarRules.HomeRecallEta(W,C,column)-(view.ExpeditionTime-Now)),arrived?27:42,Mint);
                Bar(X+34,493,342,arrived?1:progress,Aqua,14);
                Text(R(X+19,540,377,84),r.HomeFighting?"기지 방어전에 합류했습니다.":r.HomeWaiting?
                    "적이 도착하면 기지 수비대와 함께 싸웁니다.":HomeTiming()+"\n기지 도착 시 방어에 합류합니다.",20,Steel,false,true);
                if(r.ResumeAfterDefense)
                {
                    Text(R(X+10,630,194,58),"복귀 병력   "+r.Squad.Count+"기",21,Mint);
                    RefillSwitch(R(X+211,630,194,58),column,true);
                }
                else Text(R(X+15,630,385,58),"복귀 병력   "+r.Squad.Count+"기",25);
                Btn(R(X+10,698,194,52),"부대 위치",()=>ShowRegion(r.X,r.Y));
                Btn(R(X+211,698,194,52),"내 기지",()=>ShowRegion(Me.X,Me.Y),1);
                Main(HomeUnderFire?"방어전 보기":"방어 지휘",HomeUnderFire?ViewHomeDefense:()=>homeRaidOpen=true,2);
                return;
            }
            bool guard=!home&&r.CallId>0&&r.AidDefender;
            // On defense the caller record can be a route-free warning.
            // Focus only our own base or outpost, never the hidden column.
            var caller=!home&&r.CallId>0?WarRules.CalledExpedition(W,r):null;
            if(guard&&caller?.ContactWith>0)caller=null;
            bool waiting=!home&&r.WaitingForNpc;
            var mode=view.CurrentLeg(r);
            bool fleet=r.Fleet is { Count:>0 }&&WarView.TravelKind(r,WarLeg.Fleet)>=0;
            string travel=mode switch
            {
                WarLeg.Bridge=>"교량 통과 중",WarLeg.Transport=>"수송선으로 이동 중",
                WarLeg.Fleet=>"함대 항해 중",WarLeg.Air=>"비행 중",
                WarLeg.Landing=>"해안 이동 중",_=>"도로 행군 중"
            };
            Head(home?(r.AidDetour?"원래 경로로 복귀":"기지로 귀환"):waiting?$"{column+1}부대 합류 대기":r.Redeployed?$"{column+1}부대 재출진":r.AidStart>0?$"{column+1}부대 지원 중":$"{column+1}부대 이동",
                r.AidStart>0?AidAlly(r)+"   ·   "+AidTitle(r):Operation(r.Mission,r.Site));
            ui.Photo(R(X+55,132,300,209),view.Portrait(WarView.TravelKind(r,mode)));
            Plate(R(X+21,351,373,46));
            bool showDispatch=!home&&!r.Practice&&r.Mission!=11&&C.AutoRecall(column);
            string route=waiting?(guard?"방어선 도착  ·  개전 대기":"목표 도착  ·  개전 대기"):fleet?travel+"  ·  함대 동행":travel;
            Text(R(X+25,351,365,46),showDispatch?route+"  ·  "+r.Squad.Count+"기":route,21,WarView.RouteTint(mode));
            bool ambush=!home&&r.Ambush;
            string eta=waiting?(caller?.Phase==0?(guard?"적 도착  ":"아군 도착  ")+Clock(caller.End-view.ExpeditionTime):
                guard?"방어 대기 중":"아군 대기 중"):(ambush?"약  ":"")+Clock(remaining);
            Text(R(X+10,402,395,72),eta,waiting?34:42,Mint);
            Bar(X+34,493,342,waiting?1:progress,Aqua,14);
            bool hasMessage=!string.IsNullOrEmpty(r.Message);
            string status=ambush?"적 순찰대 조우까지  "+Clock(r.End-view.ExpeditionTime)+"\n도착 예상 시간은 교전 시간 제외":
                hasMessage?r.Message:r.Safe?"안전 우선 경로":"최단 경로";
            if(guard)
            {
                int allies=WarRules.NpcDefenseAllies(W,caller);
                status=AssaultName(r)+(allies>0?$"  ·  지원 {allies}개 용병단":"  ·  방어 지원")+"\n"+
                    (waiting?"적이 도착하면 함께 방어합니다.":
                    caller?.Phase==1&&caller.ContactWith==0?"교전 중  ·  도착하면 방어에 합류합니다.":"먼저 도착하면 방어선에서 대기합니다.");
            }
            else if(!home&&r.CallId>0)
            {
                int allies=WarRules.NpcAttackAllies(W,caller);
                status=AssaultName(r)+(allies>0?$"  ·  NPC {allies+1}개 용병단과 합동":"  ·  합동 공격")+"\n"+
                    (waiting?"요청 부대가 도착하면 함께 공격합니다.":
                    caller?.Phase==1&&caller.ContactWith==0?"교전 중  ·  도착하면 즉시 합류합니다.":"먼저 도착하면 요청 부대를 기다립니다.");
            }
            else if(!home&&r.Joint)status=AssaultName(r)+"  ·  합동 공격\n"+AssaultSchedule(r);
            else if(!ambush&&!hasMessage&&!r.Early&&!r.Practice&&r.Partner<0&&r.AidStart==0&&r.Mission!=11)
                status+="\n적 부대와 마주치면 자동 교전";
            if(!home&&!string.IsNullOrEmpty(r.RefillNotice))
            {
                Text(R(X+19,527,377,60),status,19,Steel,false,true);
                Plate(R(X+22,588,371,38),1);
                Text(R(X+27,588,361,38),r.RefillNotice,19,r.Squad.Count<r.Original?Amber:Mint);
            }
            else Text(R(X+19,540,377,84),status,21,!home&&r.Redeployed?Mint:Steel,false,true);
            if(!home&&!r.Practice&&r.Mission!=11)
            {
                if(showDispatch)RefillSwitch(R(X+10,630,179,58),column,true);
                else Text(R(X+10,630,179,58),"파견  "+r.Squad.Count+"기",21);
                ColumnRecallSwitch(R(X+196,630,209,58),column,true);
            }
            else Text(R(X+15,630,385,58),home?"생존 "+r.Squad.Count+"    손실 "+r.Dead.Count:"파견 병력   "+r.Squad.Count,25);
            var scene=!home&&r.AidContact?ActiveForce(r.AidSeat):null;
            bool own=!home&&r.AidOwn&&C.RunAt(r.AidColumn)?.ContactWith>0;
            bool watch=CanSpectate(scene)&&scene.Start==r.AidStart;
            bool toLead=!home&&r.Joint&&r.LeadColumn>=0&&r.LeadColumn!=column&&!fleet;
            bool follow=!fleet&&(guard||caller!=null&&caller.Phase==0);
            Btn(R(X+10,698,fleet||watch||own||toLead||follow?194:395,52),"부대 위치",()=>ShowRegion(r.X,r.Y));
            if(own)Btn(R(X+211,698,194,52),"조우전 보기",()=>SelectColumn(r.AidColumn),2);
            else if(follow&&guard)Btn(R(X+211,698,194,52),"방어 위치",()=>FrameDefense(r.Site,r.Target),1,19);
            else if(follow)Btn(R(X+211,698,194,52),"요청 부대 추적",()=>Observe(caller),1,19);
            else if(toLead)Btn(R(X+211,698,194,52),$"선발 {r.LeadColumn+1}부대",()=>SelectColumn(r.LeadColumn),2);
            else if(watch)Btn(R(X+211,698,194,52),"조우전 관전",()=>Observe(scene),2);
            else if(fleet)Btn(R(X+211,698,194,52),"함대 위치",()=>ShowRegion(r.FleetX,r.FleetY),0,22,WarView.RouteTint(WarLeg.Fleet));
            if(!home)
            {
                string question=r.Joint?"이 부대만 회군할까요?\n다른 부대는 작전을 계속합니다.":r.AidDetour?"지원을 취소하고 원래 경로로 복귀할까요?":
                    r.AidStart>0?"지원을 취소하고 기지로 회군할까요?":"계약을 포기하고 회군할까요?";
                Main(r.AidDetour?"지원 취소":"회군",()=>Ask(question,()=>Send("recall")),3);
            }
            else if(r.AidDetour)Main("복귀 중",()=>view.FitRoute(r),1);
            else Main("귀환 중",()=>ShowRegion(Me.X,Me.Y),1);
        }
    }
}
