using System;
using UnityEngine;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{
    sealed partial class WarScreen
    {
        WarExpedition observed;
        bool followingNpc;
        // A pin follows the selected slot or the observation resolved from
        // Sight every frame. Never hold a second copy of an online formation.
        enum MarchPin { None, Main, Fleet, Npc }
        MarchPin marchPin;
        Rect pinnedBox;
        bool followingColumn;
        bool FollowingExpedition=>observed!=null&&followingNpc&&trackingRelief<0;
        bool FollowingMarch=>followingColumn||FollowingExpedition;
        float marchZoom;
        (int Seat,long Start) followedFight;
        double lastMarchClick=double.NegativeInfinity;
        Vector2 marchClickPoint;
        Rect clickedLabel;
        const double MarchDoubleClick=.35;
        bool AwaitingMarchClick=>Time.unscaledTimeAsDouble-lastMarchClick<=MarchDoubleClick;
        Vector2 savedMapFocus;
        float savedMapZoom;
        int npcPage;
        readonly System.Collections.Generic.List<Rect> aidLabels=new();
        int lastAidSeat=-1,lastReliefSeat=-1;

        WarExpedition ActiveForce(int seat)
        {
            foreach(var e in view.Sight.Forces)if(e.Seat==seat)return e;
            return null;
        }

        // Supporting NPCs share the leader's deployment. A march encounter
        // is a different battle from the one at their joint objective.
        WarExpedition PublicBattle(WarExpedition e)
        {
            if(e is {NpcJoint:true,Phase:1,AssaultWaiting:false})
            {
                var leader=WarRules.NpcAttackLeader(W,e);
                return CanSpectate(leader)&&leader.ContactWith==0&&leader.Start==e.ReliefStart&&
                    view.Sight.Tracked(leader.Seat)?leader:null;
            }
            if(e?.AssistStart>0&&e.Phase==1)
            {
                var primary=ActiveForce(e.AssistFor);
                return CanSpectate(primary)&&primary.Start==e.AssistStart?primary:null;
            }
            if(e?.ContactWith>0&&e.ContactDefender)
            {
                var other=ActiveForce(e.ContactWith-1);
                if(other==null||other.Start!=e.Start||other.ContactWith!=e.Seat+1)return null;
                e=other;
            }
            return CanSpectate(e)?e:null;
        }

        void PinMarch(MarchPin pin)
        {
            marchPin=pin;
            pinnedBox=default;
            followingColumn=false;
            followedFight=default;
            marchZoom=0;
            lastMarchClick=double.NegativeInfinity;
        }

        void StopFollowingMarch()
        {
            followingColumn=followingNpc=false;
            marchZoom=0;
            lastMarchClick=double.NegativeInfinity;
        }

        // The current pin identifies the first click across online snapshots.
        // A valid second target always wins over the tolerance for a moving icon.
        bool ClickMarch(Vector2 p,int slot,bool fleet,WarExpedition force)
        {
            bool same=force!=null?marchPin==MarchPin.Npc&&observed?.Seat==force.Seat:
                slot>=0?slot==column&&marchPin==(fleet?MarchPin.Fleet:MarchPin.Main):
                marchPin!=MarchPin.None&&(marchClickPoint-p).sqrMagnitude<=14*14;
            if(same&&AwaitingMarchClick)
            {
                lastMarchClick=double.NegativeInfinity;
                followingNpc=marchPin==MarchPin.Npc;
                followingColumn=!followingNpc;
                // Keep a closer user zoom. At overview scale the map limits
                // prevent centering a formation near the edge of the world.
                view.Frame(view.MapFocus.x,view.MapFocus.y,Mathf.Max(16,view.MapZoom));
                return true;
            }
            if(force!=null)Observe(force,pin:true,follow:false);
            else if(slot>=0)PinColumn(slot,fleet);
            else return false;
            if(marchPin!=MarchPin.None&&npcBattle==null)
            {
                marchClickPoint=p;
                clickedLabel=slot>=0&&columnLabels[slot].Contains(p)?columnLabels[slot]:default;
                lastMarchClick=Time.unscaledTimeAsDouble;
            }
            return true;
        }

        void DismissMarch()
        {
            if(marchPin==MarchPin.Npc)StopObserving(false);
            PinMarch(MarchPin.None);
        }

        void Observe(WarExpedition e,bool pin=false,bool follow=true)
        {
            if(e==null||current!=1||addingStop)return;
            var force=ActiveForce(e.Seat);
            if(force==null)return;
            var battle=PublicBattle(force);
            if(battle!=null){EnterNpcBattle(battle);return;}
            if(observed==null)
            {
                savedMapFocus=view.MapFocus;
                savedMapZoom=view.MapZoom;
            }
            observed=force;
            PinMarch(pin?MarchPin.Npc:MarchPin.None);
            followingNpc=follow;
            npcPage=view.Sight.Forces.IndexOf(force)/4;
            if(!follow)return;
            var p=force.Sample(game.ExpeditionTime);
            view.Frame(p.X,p.Y,28);
        }

        void StopObserving(bool restore=true)
        {
            if(observed==null)return;
            if(marchPin==MarchPin.Npc)PinMarch(MarchPin.None);
            observed=null;
            followingNpc=false;
            view.TrackedSeat=-1;
            if(restore&&current==1)view.Frame(savedMapFocus.x,savedMapFocus.y,savedMapZoom);
        }

        // The force that owns the arena can be a different company from the
        // one we are following. Keep resolving the original seat, even in combat.
        void RefreshObserved()
        {
            if(observed==null)return;
            var e=ActiveForce(observed.Seat);
            if(e==null||e.Mission!=observed.Mission||e.Site!=observed.Site||e.Target!=observed.Target||
                e.ReliefFor!=observed.ReliefFor||e.JointAttack!=observed.JointAttack||
                (e.JointAttack?e.NpcAssaultId!=observed.NpcAssaultId:e.ReliefStart!=observed.ReliefStart))
            {
                Tell(WarText.Company(W.Seats[observed.Seat])+(W.Seats[observed.Seat].Nation==Me.Nation?"  ·  작전 종료":"  ·  시야에서 사라짐"));
                if(FollowingExpedition)
                {
                    if(npcBattle!=null)LeaveNpcBattle();
                    if(playback==followPlayback)playback=null;
                }
                StopObserving();
                return;
            }
            observed=e;
            view.TrackedSeat=e.Seat;
        }

        void SyncObservation()
        {
            // Tactical zoom is independent. On the first frame back, sample
            // the moving formation now, not where the combat started.
            float zoom=marchZoom>0?marchZoom:view.ResumeChart?.Zoom??view.MapZoom;
            marchZoom=0;
            if(followingColumn)
            {
                var r=Run;
                if(r!=null&&(r.HomeWaiting||r.HomeFighting||r.WaitingRefill))
                {
                    view.ResumeChart=(new Vector2(Me.X,Me.Y),zoom);
                    return;
                }
                bool fleet=marchPin==MarchPin.Fleet;
                if(r==null||r.Phase>=4||r.Squad.Count==0||
                    fleet&&(r.Fleet is not {Count:>1}||WarView.TravelKind(r,WarLeg.Fleet)<0))
                {
                    PinMarch(MarchPin.None);
                    return;
                }
                // MapColumn still belongs to the preceding draw. Project at
                // the same instant as the models, after automatic route fitting.
                var party=view.SampleColumn(r,column,W);
                var center=fleet?new Vector2(party.FleetX,party.FleetY):new Vector2(party.X,party.Y);
                view.ResumeChart=(center,Mathf.Max(2,zoom));
                return;
            }
            if(!FollowingExpedition)return;
            if(observed.Count<=0){StopFollowingMarch();return;}
            var q=observed.Sample(view.ExpeditionTime);
            view.ResumeChart=(new Vector2(q.X,q.Y),Mathf.Max(2,zoom));
        }

        WarExpedition FormationAt(Vector2 cursor,float limit=float.MaxValue)
        {
            if(addingStop||cursor.x<0||cursor.x>=X||cursor.y<78||cursor.y>=ui.H-(Run==null?79:0))return null;
            float scale=view.MapIconPixels;
            float best=Mathf.Min(limit,Mathf.Clamp(scale*.92f,15,52));
            WarExpedition result=null;
            float closest=limit;
            foreach(var mark in view.FormationMarkers)
            {
                float d=Vector2.Distance(cursor,ui.ScreenPoint(mark.Pixel));
                if(d>mark.Radius||d>=closest)continue;
                closest=d;result=mark.Force;
            }
            if(result!=null)return result;
            foreach(var e in view.Sight.Forces)
            {
                if(e.Count==0)continue;
                var p=ui.ScreenPoint(view.ExpeditionPixel(e));
                float offset=Mathf.Clamp(p.y-cursor.y,0,19+scale*.94f);
                p.y-=offset;
                float d=Vector2.Distance(cursor,p);
                if(d<best||d==best&&result!=null&&result.ReliefStart>0&&CanSpectate(e))
                {best=d;result=e;}
            }
            return result;
        }

        void ExpeditionRadar(float y)
        {
            long time=game.ExpeditionTime;
            foreach(var signal in view.Sight.Signals)
            {
                float x=23+signal.X*RadarScale,v=y+7+signal.Y*RadarScale;
                ui.Panel(R(x-4,v-4,8,8),Skin.Disc,Amber);
                ui.Panel(R(x-2.5f,v-2.5f,5,5),Skin.Disc,Salmon);
            }
            foreach(var e in view.Sight.Forces)
            {
                if(e.Count==0)continue;
                var p=e.Sample(time);
                float u=23+p.X*RadarScale,v=y+7+p.Y*RadarScale;
                bool relief=e.ReliefStart>0||e.AssistStart>0,fighting=e.Phase==1&&!relief;
                float r=observed==e?5:fighting||relief?3.9f:2.8f;
                if(fighting)r+=.7f*Mathf.Sin(Time.unscaledTime*6);
                if(e.ExposedUntil>time)ui.Panel(R(u-6,v-6,12,12),Skin.Disc,Amber);
                ui.Panel(R(u-r,v-r,2*r,2*r),Skin.Disc,observed==e?White:relief?Mint:fighting?Amber:Deep);
                r-=1.2f;
                ui.Panel(R(u-r,v-r,2*r,2*r),Skin.Disc,Flag(W.Seats[e.Seat].Nation));
            }
        }

        static string TaskName(WarExpedition e)=>e.AssistStart>0?"조우전 증원":e.ContactWith>0?"이동 중 조우":e.JointAttack?(e.ReliefDefender?"방어 지원":"합동 공격"):e.ReliefStart>0?(e.ReliefDefender?"방어 증원":"전선 증원"):
            e.Target>=0?"기지 습격":e.Site<0?"의뢰":
            e.Mission==3?"방어 지원":"거점 점령";
        string ObjectiveName(WarExpedition e)=>e.AssistStart>0?(e.AssistDefender?"방어 측":"공격 측"):
            e.ContactWith>0?WarText.Company(W.Seats[e.ContactWith-1]):e.ReliefStart>0&&!e.JointAttack?WarText.Company(W.Seats[e.ReliefFor]):e.Target>=0?WarText.Company(W.Seats[e.Target]):
            e.Site>=0?W.Sites[e.Site].Name:Missions[e.Mission];
        string PhaseName(WarExpedition e)=>e.ContactWith>0?(PublicBattle(e)!=null?"조우전 관전":"교전 중"):
            e.JointAttack?(e.Phase==0?(e.ReliefDefender?"방어 출진":"합동 출진"):e.AssaultWaiting?"개전 대기":e.Phase==1?"합류 완료":e.Count>0?"기지 복귀":"전멸"):
            e.ReliefStart>0||e.AssistStart>0?
            (e.Phase==0?"지원 출동":e.Phase==1?"지원 합류":e.Count>0?"지원 복귀":"지원군 전멸"):
            e.Phase==0?"행군 중":e.Phase==1?
            e.Mission==3&&e.Site>=0?"수비대 배치":CanSpectate(e)?"전투 관전":"방어전 진행 중":
            e.Count==0?"전멸":e.Won?"임무 성공 · 귀환":"철수 중";
        static Color PhaseColor(WarExpedition e)=>e.ReliefStart>0||e.AssistStart>0?(e.Count==0?Salmon:Mint):
            e.Phase==0?Aqua:e.Phase==1?Amber:e.Won?Mint:Salmon;

        void ExpeditionOverlay()
        {
            if(addingStop||view.Sight.Forces.Count==0)return;
            if(observed==null)
            {
                float top=HomeAlert?155:95;
                int fights=0,raids=0,sites=0,allies=0,reliefCount=0,contacts=0;
                WarExpedition support=null,afterLast=null;
                WarExpedition relief=null,nextRelief=null;
                WarExpedition battle=null,raid=null,siteForce=null,contact=null;
                foreach(var e in view.Sight.Forces)
                {
                    if(CanSpectate(e)&&(CanJoinNpcAttack(e)||(Run==null||e.ContactWith>0)&&AidEstimate(e,out _)==null))
                    {
                        allies++;
                        if(support==null||e.Seat<support.Seat)support=e;
                        if(e.Seat>lastAidSeat&&(afterLast==null||e.Seat<afterLast.Seat))afterLast=e;
                    }
                    if(e.ContactWith>0)
                    {
                        if(CanSpectate(e)){contacts++;contact??=e;}
                        continue;
                    }
                    if(e.ReliefStart>0||e.AssistStart>0)
                    {
                        // A reinforcement is a trackable column, never another
                        // public battle for the private engagement it joined.
                        if(e.Count>0)
                        {
                            reliefCount++;
                            if(relief==null||e.Seat<relief.Seat)relief=e;
                            if(e.Seat>lastReliefSeat&&(nextRelief==null||e.Seat<nextRelief.Seat))nextRelief=e;
                        }
                        continue;
                    }
                    if(e.Phase==2)continue;
                    if(CanSpectate(e)){fights++;battle??=e;}
                    if(e.Target>=0){raids++;if(raid==null||e.Phase>raid.Phase)raid=e;}
                    if(e.Site>=0){sites++;if(siteForce==null||e.Phase>siteForce.Phase)siteForce=e;}
                }
                var first=contact??battle??siteForce??raid??view.Sight.Forces[0];
                Btn(R(16,top,170,48),"NPC 부대  "+view.Sight.Forces.Count+"  ›",()=>Observe(first),1,20);
                float next=192;
                Rect Badge(float width)
                {
                    float limit=top<AutoSpectateRect.yMax?AutoSpectateRect.x-8:X-16;
                    if(next+width>limit){next=16;top+=54;}
                    var rect=R(next,top,width,48);
                    next+=width+6;
                    return rect;
                }
                if(sites>0)Btn(Badge(113),"거점  "+sites,()=>Observe(siteForce),0,18,Mint);
                if(raids>0)Btn(Badge(113),"습격  "+raids,()=>Observe(raid),0,18,Salmon);
                if(fights>0)Btn(Badge(113),"교전  "+fights,()=>Observe(battle),3,18);
                if(contacts>0)Btn(Badge(128),"조우전  "+contacts+"  ›",()=>Observe(contact),3,18);
                if(allies>0)
                {
                    var ally=afterLast??support;
                    Btn(Badge(166),"지원 가능  "+allies+"  ›",()=>{
                        lastAidSeat=ally.Seat;
                        Observe(ally);
                    },2,19);
                }
                if(reliefCount>0)
                {
                    var group=nextRelief??relief;
                    Btn(Badge(142),"증원대  "+reliefCount+"  ›",()=>{
                        lastReliefSeat=group.Seat;
                        Observe(group);
                    },0,19,Mint);
                }
            }
            aidLabels.Clear();
            var leader=WarRules.NpcAttackLeader(W,observed);
            if(leader!=null)
            {
                if(W.Seats[leader.Seat].Nation==Me.Nation)NpcAttackRoster(leader,false);
                else if(WarRules.DefendingCall(W,C,leader))NpcAttackRoster(leader,true);
            }
            if(view.MapZoom>2.25f)
            foreach(var e in view.Sight.Forces)
            {
                if(e.ReliefStart>0||!CanSpectate(e))continue;
                var point=ui.ScreenPoint(view.ExpeditionPixel(e));
                var button=R(point.x-66,point.y-75-1.4f*view.MapIconPixels,132,38);
                if(button.x<8||button.xMax>X-12||button.y<155||button.yMax>ui.H-256)continue;
                if(aidLabels.Exists(button.Overlaps))continue;
                bool canAid=CanJoinNpcAttack(e)||(Run==null||e.ContactWith>0)&&AidEstimate(e,out _)==null;
                string label=e.ContactWith>0?(canAid?"조우전 지원  ›":"조우전 관전  ›"):canAid?"지원 · 관전  ›":"전투 관전  ›";
                Btn(button,label,()=>Observe(e),canAid?2:3,17);
                aidLabels.Add(button);
            }
            // Keep the battle button clickable as incoming formations converge.
            if(view.MapZoom>4)
            foreach(var e in view.Sight.Forces)
            {
                bool allied=e.NpcJoint&&W.Seats[e.Seat].Nation==Me.Nation;
                if(e.Phase!=0||e.AssistStart<=0&&!allied&&(!e.JointAttack||e.ReliefFor!=C.Seat))continue;
                var p=ui.ScreenPoint(view.ExpeditionPixel(e));
                var badge=R(p.x-65,p.y-76-view.MapIconPixels,130,37);
                if(badge.x<(Run==null?8:212)||badge.xMax>X-12||badge.y<203||badge.yMax>ui.H-256||badge.Overlaps(routeLabel))continue;
                bool covered=false;
                foreach(var label in aidLabels)if(badge.Overlaps(label)){covered=true;break;}
                if(covered)continue;
                Btn(badge,(e.ReliefDefender?"방어  ":e.JointAttack?"합동  ":"증원  ")+Clock(e.End-game.ExpeditionTime),()=>Observe(e),4,17,Mint);
                aidLabels.Add(badge);
            }
        }

        string ExpeditionDestination(WarExpedition e)
        {
            string BaseName(int id)=>id==C.Seat?"내 기지":WarText.Company(W.Seats[id])+" 기지";
            if(e.AssistStart>0)return e.Phase==2?"경로 복귀 지점":"조우전 합류 지점";
            if(e.Phase==2||e.ContactReturn)return BaseName(e.Seat);
            if(e.Target>=0)return BaseName(e.Target);
            if(e.Site>=0)return W.Sites[e.Site].Name;
            if(e.ReliefStart>0)return e.ReliefHome?BaseName(e.ReliefFor):WarText.Company(W.Seats[e.ReliefFor])+" 합류 지점";
            return Missions[e.Mission];
        }

        readonly System.Collections.Generic.List<Vector2> routePixels=new();
        Rect ExpeditionTipBounds(float width,float height)
        {
            bool pinned=marchPin!=MarchPin.None;
            bool protectClick=pinned&&AwaitingMarchClick;
            var p=ui.pointer;
            if(marchPin==MarchPin.Npc)p=ui.ScreenPoint(view.ExpeditionPixel(observed));
            else if(pinned)
            {
                var r=view.MapColumn(column);
                p=marchPin==MarchPin.Fleet&&r.Fleet is {Count:>1}?
                    Screen(r.FleetX,r.FleetY):Screen(r.X,r.Y);
            }
            float gap=Mathf.Clamp(view.MapIconPixels*1.45f+18,32,115);
            float bottom=ui.H-(Run==null?84:12)-height;
            float right=X-width-16;
            float x=Mathf.Clamp(p.x-width*.5f,12,right);
            float y=Mathf.Clamp(p.y-height*.5f,84,bottom);
            bool Fits(Rect r)
            {
                if(r.x<12||r.x>right||r.y<84||r.y>bottom||r.Overlaps(routeLabel)||r.Overlaps(routeLegend)||ui.WarControlOverlaps(r))return false;
                // The new pin must not swallow the second press on a moving unit.
                if(protectClick&&r.Overlaps(R(marchClickPoint.x-14,marchClickPoint.y-14,28,28)))return false;
                foreach(var label in columnLabels)if(r.Overlaps(label))return false;
                return true;
            }
            var above=R(x,p.y-height-gap,width,height);
            var below=R(x,p.y+gap,width,height);
            routePixels.Clear();
            foreach(var point in view.HoverRoute)routePixels.Add(Screen(point.x,point.y));
            var fallback=default(Rect);
            bool Clear(Rect r)
            {
                if(!Fits(r))return false;
                if(fallback.width==0)fallback=r;
                // Prefer a side that leaves the route and destination visible.
                var bounds=new Bounds(r.center,new Vector3(r.width+32,r.height+32,1));
                if(pinned&&bounds.Contains(p))return false;
                Vector2 last=p;
                foreach(var next in routePixels)
                {
                    var span=next-last;
                    if(span.sqrMagnitude>0&&bounds.IntersectRay(new Ray(last,span),out float hit)&&hit<=span.magnitude)return false;
                    last=next;
                }
                return true;
            }
            if(pinned)
            {
                // Prefer a stable screen corner. Reposition only if a control,
                // route or moving formation needs the space. Let the user
                // reach the close button even when the unit is moving fast.
                if(pinnedBox.size==new Vector2(width,height)&&
                    (pinnedBox.Contains(ui.pointer)&&Fits(pinnedBox)||Clear(pinnedBox)))return pinnedBox;
                var dock=R(right,158,width,height);
                if(Clear(dock))return dock;
                dock.x=216;
                if(Clear(dock))return dock;
                dock.x=(X-width)*.5f;
                dock.y=routeLegend.width>0?routeLegend.y-height-8:bottom;
                if(Clear(dock))return dock;
            }
            if(Clear(above))return above;
            if(Clear(below))return below;
            var side=R(p.x+gap,y,width,height);
            if(Clear(side))return side;
            side.x=p.x-width-gap;
            if(Clear(side))return side;
            // A bend can cross every adjacent position. Find the nearest
            // free patch without letting the card jump under the pointer.
            if(pinned||routePixels.Count>0)
            {
                float best=float.MaxValue;
                for(int i=0;i<=9;i++)
                for(int j=0;j<=8+Slots;j++)
                {
                    // A narrow gap often opens immediately beside the column
                    // controls and below another column's nameplate.
                    float left=i==9?216:Mathf.Lerp(12,right,i/8f);
                    float top=j<=8?Mathf.Lerp(84,bottom,j/8f):columnLabels[j-9].yMax+8;
                    var box=R(left,top,width,height);
                    float score=(box.center-p).sqrMagnitude;
                    float margin=gap*.6f;
                    if(score>=best||R(box.x-margin,box.y-margin,width+2*margin,height+2*margin).Contains(p))continue;
                    if(Clear(box)){fallback=box;best=score;}
                }
            }
            if(fallback.width>0)return fallback;
            // The pinned formation can be off-screen after a pan.
            if(pinned)return R(right,158,width,height);
            return above.y>=84?above:below;
        }

        readonly int[] expeditionCounts=new int[Units.Length];

        void ExpeditionRouteRadar(Color tint)
        {
            var route=view.HoverRoute;
            if(route.Count<2)return;
            var dots=ui.BeginArmyBars();
            var origin=new Vector2(23,RadarTop+7);
            var from=origin+route[0]*RadarScale;
            for(int i=1;i<route.Count;i++)
            {
                var to=origin+route[i]*RadarScale;
                int count=Mathf.CeilToInt(Vector2.Distance(from,to));
                for(int j=0;j<count;j++)
                {
                    var p=Vector2.Lerp(from,to,j/(float)count);
                    dots.Dot(R(p.x-1,p.y-1,2,2),tint);
                }
                from=to;
            }
            ui.Panel(R(from.x-5,from.y-5,10,10),Skin.Disc,Deep);
            ui.Panel(R(from.x-3,from.y-3,6,6),Skin.Disc,tint);
        }

        // Hover and map clicks share the same hit targets, including the rear
        // of a convoy, the aircraft above a ring and a separate fleet.
        (int Slot,bool Fleet,WarExpedition Force) MarchAt(Vector2 p)
        {
            for(int i=0;i<Slots;i++)
                if(columnLabels[i].Contains(p))return (i,columnFleet[i],null);
            if(!OnChart(p))return (-1,false,null);
            int slot=-1;
            bool fleet=false;
            float closest=float.MaxValue;
            foreach(var mark in view.PlayerMarkers)
            {
                float d=Vector2.Distance(p,ui.ScreenPoint(mark.Pixel));
                if(d>mark.Radius||d>=closest)continue;
                slot=mark.Slot;fleet=mark.Fleet;closest=d;
            }
            return (slot,fleet,FormationAt(p,closest));
        }

        void ExpeditionTooltip()
        {
            if(guidePage>=0||addingStop)return;
            if(marchPin==MarchPin.Npc)
            {
                if(observed is {Count:>0}){NpcTooltip(observed);return;}
                PinMarch(MarchPin.None);
            }
            else if(marchPin!=MarchPin.None)
            {
                if(followingColumn&&Run is {} waiting&&(waiting.HomeWaiting||waiting.HomeFighting||waiting.WaitingRefill))return;
                if(view.MapColumn(column) is {} r)
                {
                    bool fleet=marchPin==MarchPin.Fleet&&r.Fleet is {Count:>1}&&WarView.TravelKind(r,WarLeg.Fleet)>=0;
                    ColumnTooltip(column,fleet);
                    return;
                }
                PinMarch(MarchPin.None);
            }
            if(pressed&&dragging)return;
            var p=ui.pointer;
            var (slot,atFleet,e)=MarchAt(p);
            if(ui.At(p)!=null&&(slot<0||!columnLabels[slot].Contains(p)))return;
            if(e!=null)NpcTooltip(e);
            else if(slot>=0)ColumnTooltip(slot,atFleet);
        }

        void NpcTooltip(WarExpedition e)
        {
            if(e==null||e.Count<=0)return;
            var seat=W.Seats[e.Seat];
            bool moving=e.Phase is 0 or 2,paused=e.ContactWith>0;
            Array.Clear(expeditionCounts,0,expeditionCounts.Length);
            for(int i=0;i<e.Count;i++)expeditionCounts[WarNpcTactics.ColumnKind(W,e,i)]++;

            var nation=Flag(seat.Nation);
            var color=moving?(e.Phase==2?Amber:Mint):PhaseColor(e);
            if(moving||paused)
            {
                view.HighlightMarch(e,color);
                ExpeditionRouteRadar(color);
            }
            string task=paused?"교전 중 · 이동 정지":e.Phase==2?PhaseName(e):e.Phase==1?TaskName(e):TaskName(e)+" · 이동 중";
            var box=MarchPlate(seat.Nation,nation,WarText.Company(seat),task,color,ExpeditionDestination(e));
            if(moving||paused)
            {
                // During a roadside battle End is a combat deadline. Freeze
                // the route clock at contact until marching actually resumes.
                long remaining=paused?e.MarchEnd-e.Start:e.End-view.ExpeditionTime;
                float progress=paused?1-remaining/(float)Math.Max(1,e.MarchEnd-e.MarchStart):e.Progress(view.ExpeditionTime);
                MarchTimer(box,(remaining,progress),paused,color);
            }
            else
            {
                string status=e.AssaultWaiting?"개전 대기":CanSpectate(e)?"도착 · 교전 중":"도착 완료";
                MarchArrived(box,status,color);
            }
            MarchRoster(box,nation,seat.Nation!=Me.Nation,e.Phase==1);
        }

        static int MarchColumns(int types)=>types is 5 or 6?3:Mathf.Min(types,4);
        const float MarchRowHeight=78;
        Rect MarchPlate(int nation,Color accent,string title,string task,Color color,string destination)
        {
            int types=0;
            foreach(int n in expeditionCounts)if(n>0)types++;
            int rows=Mathf.Max(1,(types+3)/4);
            var box=ExpeditionTipBounds(Mathf.Max(408,108+MarchColumns(types)*96),196+(rows-1)*MarchRowHeight);
            float x=box.x,y=box.y,w=box.width;
            Plate(box,4);
            float inset=marchPin==MarchPin.None?0:45;
            bool tracking=marchPin!=MarchPin.None&&(followingColumn||followingNpc);
            if(marchPin!=MarchPin.None)
            {
                pinnedBox=box;
                ui.Hit(box,()=>{});
                if(tracking)
                {
                    var pause=R(box.xMax-130,y+7,76,36);
                    Btn(pause,"",StopFollowingMarch,1);
                    if(pause.Contains(ui.pointer))pause.y+=down?2:-2;
                    Text(R(pause.x+6,pause.y,44,34),"추적",17,Mint);
                    ui.Fill(R(pause.x+53,pause.y+11,4,14),Mint);
                    ui.Fill(R(pause.x+60,pause.y+11,4,14),Mint);
                }
                Btn(R(box.xMax-50,y+7,38,36),"×",DismissMarch,1,23);
            }
            ui.Panel(R(x+14,y+11,32,32),nation==0?Skin.Crest:nation==1?Skin.Shield:Skin.Wings,accent);
            float statusX=box.xMax-178-inset-(tracking?16:0);
            Text(R(x+51,y+7,statusX-x-54,39),title,21,accent,true);
            Text(R(statusX,y+9,tracking?100:164,34),task,17,color);
            ui.Fill(R(x+16,y+48,w-32,1),Hex(0x35516D));
            Icon(Glyph.Flag,R(x+16,y+58,26,26));
            Text(R(x+49,y+51,w-232,41),destination,20,White,true);
            return box;
        }

        void MarchTimer(Rect box,(long left,float progress) timing,bool paused,Color color)
        {
            Icon(Glyph.Time,R(box.xMax-173,box.y+59,24,24));
            Text(R(box.xMax-148,box.y+52,64,39),paused?"남은 이동":"도착까지",15,Steel);
            Text(R(box.xMax-80,box.y+51,64,41),Clock(timing.left),22,color);
            Bar(box.x+18,box.y+94,box.width-36,timing.progress,color,4);
        }

        void MarchArrived(Rect box,string status,Color color)
        {
            Text(R(box.xMax-128,box.y+51,111,41),status,18,color);
            Bar(box.x+18,box.y+94,box.width-36,1,color,4);
        }

        void MarchRoster(Rect box,Color accent,bool enemy,bool deployed,string empty=null)
        {
            int total=0,types=0;
            foreach(int n in expeditionCounts)if(n>0){total+=n;types++;}
            float x=box.x,y=box.y,w=box.width,center=y+(box.height-196)*.5f;
            Text(R(x+12,center+112,78,27),deployed?"출진 편성":"부대 구성",16,Steel);
            Text(R(x+12,center+140,78,38),total+"기",24,accent);
            ui.Fill(R(x+91,y+114,1,box.height-134),Hex(0x35516D));
            if(types==0){Text(R(x+94,y+112,w-108,66),empty,19,Steel);return;}
            int columns=MarchColumns(types);
            float slot=Mathf.Min(100,(w-108)/columns);
            int drawn=0;
            float left=0;
            for(int kind=0;kind<expeditionCounts.Length;kind++)
            {
                int count=expeditionCounts[kind];
                if(count==0)continue;
                if(drawn%columns==0)
                {
                    left=x+94+(w-108-slot*Mathf.Min(types-drawn,columns))*.5f;
                    y=box.y+drawn/columns*MarchRowHeight;
                }
                var portrait=view.Portrait(kind,enemy);
                if(types==1)
                {
                    ui.Photo(R(left-44,y+108,104,69),portrait);
                    Text(R(left+69,y+116,115,54),Units[kind]+" ×"+count,21,White,true);
                    break;
                }
                ui.Photo(R(left+slot*.5f-34,y+107,68,45),portrait);
                Text(R(left,y+153,slot,30),Units[kind]+" ×"+count,17);
                left+=slot;drawn++;
            }
        }

        void FrameDefense(int site,int target)
        {
            StopFollowingMarch();
            if(site>=0)view.Frame(W.Sites[site].X,W.Sites[site].Y,18);
            else if(target>=0)view.Frame(W.Seats[target].X,W.Seats[target].Y,18);
        }

        Rect NpcRosterHeader
        {
            get
            {
                // Keep the column selector on the left and the watch controls above clear.
                var header=R(223,95,284,43);
                if(HomeAlert||header.xMax+8>AutoSpectateRect.x)header.y=AutoSpectateRect.yMax+7;
                return header;
            }
        }

        void NpcAttackRoster(WarExpedition leader,bool defense)
        {
            int allies=defense?WarRules.NpcDefenseAllies(W,leader):WarRules.NpcAttackAllies(W,leader);
            if(!defense&&allies==0)return;
            var header=NpcRosterHeader;
            float left=header.x,y=header.yMax+2;
            aidLabels.Add(R(left,header.y,header.width,header.height+2+55*(allies+1)));
            Plate(header,4);
            Text(header,defense?$"방어 요청  ·  지원 {allies}곳":$"합동 공격  ·  용병단 {allies+1}곳",20,defense?Amber:Mint);
            void Row(WarExpedition member)
            {
                bool lead=member==leader;
                string stage=member.ContactWith>0?"조우전":member.Phase==0?Clock(member.End-game.ExpeditionTime):
                    member.AssaultWaiting?"대기":"교전 중";
                Btn(R(left,y,284,52),"",()=>Observe(member),member==observed?1:4);
                Text(R(left+8,y,48,52),lead?"요청":"수락",16,lead?Amber:Mint);
                Text(R(left+65,y,124,52),WarText.Company(W.Seats[member.Seat]),18,White,true);
                Text(R(left+187,y,88,52),stage,17,member.Phase==0?Aqua:Amber);
                y+=55;
            }
            if(defense)
            {
                // This row is the friendly garrison, never a link to the
                // attacker's column hidden in the fog of war.
                int site=leader.Site,target=leader.Target;
                Btn(R(left,y,284,52),"",()=>FrameDefense(site,target),4);
                Text(R(left+8,y,48,52),"수비",16,Amber);
                Text(R(left+65,y,207,52),DefensePlace(leader),18,White,true);
                y+=55;
            }
            else Row(leader);
            foreach(var ally in view.Sight.Forces)
                if(ally.ReliefDefender==defense&&WarRules.NpcAllyOf(ally,leader))Row(ally);
        }

        void ObservationPanel()
        {
            var e=observed;
            var seat=W.Seats[e.Seat];
            var color=Flag(seat.Nation);
            var phase=PhaseColor(e);
            var all=view.Sight.Forces;
            float x=X+10;
            bool relief=e.ReliefStart>0||e.AssistStart>0,joined=relief&&e.Phase==1;
            var leader=WarRules.NpcAttackLeader(W,e);
            bool defending=leader!=null&&WarRules.DefendingCall(W,C,leader);
            if(!defending&&seat.Nation!=Me.Nation)leader=null;
            bool joint=e.JointAttack||WarRules.NpcAttackAllies(W,leader)>0;
            string title=defending&&seat.Nation!=Me.Nation?"적 합동 공격":e.NpcJoint&&e.ReliefDefender?"NPC 방어 지원":
                joint?"NPC 합동 공격":relief?"NPC 지원군":"NPC 작전 관전";
            Head(title,Countries[seat.Nation]+"   ·   "+WarText.Company(seat));
            Plate(R(x,128,395,170),4);
            ui.Photo(R(x+4,133,145,101),view.Portrait(e.Kind,seat.Nation!=Me.Nation));
            Text(R(x+145,137,238,37),TaskName(e)+"   ·   "+e.Count+"기",21,color);
            Text(R(x+145,176,238,46),ObjectiveName(e),25);
            Text(R(x+18,226,235,39),PhaseName(e),20,phase,true);
            Text(R(x+266,226,113,39),e.AssaultWaiting?"도착":joined?"교전 중":Clock(e.End-view.ExpeditionTime),22,White);
            Bar(x+21,272,353,joined?1:e.Progress(view.ExpeditionTime),phase,11);
            Btn(R(x,305,194,52),"부대 추적",()=>{
                followingNpc=true;
                var p=e.Sample(view.ExpeditionTime);
                view.Frame(p.X,p.Y,28);
            },followingNpc?1:0,21);
            if(seat.Nation==Me.Nation)
                Btn(R(x+200,305,195,52),"전체 경로",()=>{StopFollowingMarch();view.FitPath(e.Path);},0,21);
            else Text(R(x+200,305,195,52),"시야 내 추적",18,Steel);
            string defender=e.Target>=0?CountryTags[W.Seats[e.Target].Nation]+" 수비대":
                e.Site>=0&&W.Sites[e.Site].Nation>=0?CountryTags[W.Sites[e.Site].Nation]+" 거점":"중립 거점";
            string detail=e.Phase==2?"손실 "+e.Losses+"기   ·   적 손실 "+e.EnemyLosses+"기   ·   보상 "+e.Reward+" G":
                "선두 "+Units[e.Kind]+"   ·   "+(e.Target>=0||e.Site>=0?defender:"일반 의뢰");
            if(e.AssistStart>0)
                detail=e.Phase==2?"전장 이탈   ·   생존 "+e.Count+"기":joined?"조우전 합류 완료":"인근 아군을 지원하러 이동 중";
            else if(relief)
                detail=e.Phase==2?"생존 "+e.Count+"기   ·   손실 "+e.Losses+"기":
                    Units[e.Kind]+(e.Count>1?"   +   "+Units[e.ReliefSecond]:"")+"   ·   "+(e.AssaultWaiting?"전투 시작 시 합류":joined?"합류 완료":"증원 이동 중");
            if(e.ContactWith>0)detail="행군 중단   ·   "+WarText.Company(W.Seats[e.ContactWith-1])+" 상대";
            if(PublicBattle(e)!=null)Btn(R(x,363,395,40),"실시간 전투 관전  ›",()=>Observe(e),2,20);
            else if(leader!=null&&WarRules.HasJointCall(W,C,leader))
            {
                int id=leader.Seat;
                long order=leader.CallId;
                Btn(R(x,363,395,40),defending?"방어전 참여  ›":"합동 공격 참여  ›",game.Busy?null:()=>JoinNpcAttack(id,order),2,20);
            }
            else Text(R(x,363,395,37),detail,17,Steel);
            int pages=(all.Count+3)/4;
            npcPage=Mathf.Min(npcPage,pages-1);
            Btn(R(x,408,60,42),"‹",()=>npcPage=(npcPage+pages-1)%pages,0,25);
            Text(R(x+60,407,275,44),"출진 부대   "+(npcPage+1)+" / "+pages,19);
            Btn(R(x+335,408,60,42),"›",()=>npcPage=(npcPage+1)%pages,0,25);
            for(int i=0;i<4&&npcPage*4+i<all.Count;i++)
            {
                var other=all[npcPage*4+i];
                var army=W.Seats[other.Seat];
                float y=458+i*74;
                var row=R(x,y,395,68);
                Plate(row,other==e?1:0);
                ui.Hit(row,()=>Observe(other,true));
                Text(R(x+16,y+3,226,33),WarText.Company(army)+"   "+other.Count+"기",18,Flag(army.Nation),true);
                Text(R(x+16,y+34,242,30),TaskName(other)+"  ›  "+ObjectiveName(other),16,Steel,true);
                Text(R(x+239,y+6,147,56),PhaseName(other),other.Phase==2?15:18,PhaseColor(other));
            }
            Main(Run==null?"관전 종료":"내 원정대",()=>StopObserving(),1);
            ZoomControls();
            Btn(R(164,RadarTop+91,128,50),"전체 지도",ShowOverview);
        }
    }
}
