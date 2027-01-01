using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    sealed partial class WarScreen
    {
        int trackingRelief=-1;
        (Vector2 Focus,float Zoom) beforeRelief;

        void EndReliefTracking(bool resume)
        {
            if(trackingRelief<0)return;
            trackingRelief=-1;
            view.TrackedSeat=-1;
            followingNpc=false;
            pressed=false;button=null;
            if(resume)
            {
                view.ResumeBattle=beforeRelief;
                lastTick=(playback??Run)?.Battle?.Ticks??0;
            }
        }

        WarExpedition TrackingRelief()
        {
            if(trackingRelief<0)return null;
            var e=ActiveForce(trackingRelief);
            bool ours;
            using(C.UseColumn(column))ours=e!=null&&WarRules.OurRelief(C,playback!=null,e);
            if(game.Lost||!ours||e.Phase!=0)
            {
                EndReliefTracking(true);
                return null;
            }
            view.TrackedSeat=e.Seat;
            if(followingNpc)
            {
                var p=e.Sample(game.ExpeditionTime);
                view.ResumeChart=(new Vector2(p.X,p.Y),current==1?view.MapZoom:20);
            }
            return e;
        }

        void ReliefRoute(WarExpedition e)
        {
            Head(e.JointAttack?"합동 공격 출동":"지원군 이동",WarText.Company(W.Seats[e.Seat])+"   ·   "+e.Count+"기");
            ui.Photo(R(X+42,143,320,211),view.Portrait(e.Kind));
            Text(R(X+15,362,378,57),WarData.Units[e.Kind]+(e.Count>1?"  +  "+WarData.Units[e.ReliefSecond]:""),24);
            Text(R(X+14,430,380,65),"합류까지   "+Clock(e.End-game.ExpeditionTime),32,Mint);
            Bar(X+35,505,338,e.Progress(game.ExpeditionTime),Mint,12);
            Text(R(X+20,531,368,78),(e.JointAttack?"공격 목표  ·  "+ObjectiveName(e):"전투가 계속 진행 중입니다.")+
                "\n지원군이 도착하면 전장으로 돌아갑니다.",19,Steel,false,true);
            Btn(R(X+12,633,192,68),"부대 추적",()=>{followingNpc=true;view.Frame(e.Path[0].X,e.Path[0].Y,20);},followingNpc?1:0,23);
            Btn(R(X+211,633,192,68),"전체 경로",()=>{followingNpc=false;view.FitPath(e.Path);},followingNpc?0:1,23);
            Main("전투로",()=>EndReliefTracking(true));
            Btn(R(12,12,66,60),"‹",Back,0,36);
            Plate(R(85,12,319,60),4);
            Text(R(85,12,319,60),"전투 진행 중   ·   "+Clock((playback??Run).Battle.Ticks*50L),21,Mint);
            ZoomControls();
        }

        // Input is released against a newer snapshot than the one that drew
        // the button. Resolve the engagement again before acting on a click.
        WarCombat ReliefBattle(bool home,long start)
        {
            if(current!=3||C==null||game.Lost||npcBattle!=null||home!=(playback!=null))return null;
            if(home?(!live||recording?.Defender!=true||recording.Start!=start):Run?.Phase!=2)return null;
            using(C.UseColumn(column))if(start<=0||WarRules.ReliefStart(C,home)!=start)return null;
            var b=(home?playback:Run).Battle;
            return b?.Done==false?b:null;
        }

        void RequestRelief(bool home,long start)
        {
            if(ReliefBattle(home,start)==null||game.Busy)return;
            string error;
            using(C.UseColumn(column))error=WarRules.ReliefError(W,C,home);
            if(error!=null){Tell(error);return;}
            Send("requestnpc",home?1:0,text:start.ToString());
        }

        int ReliefStrength(WarCombat b,int seat,bool focus=false)
        {
            int alive=0;
            bool present=false;
            float x=0,y=0;
            foreach(var a in b.Actors)
            {
                if(a.Support!=seat+1)continue;
                present=true;
                if(!a.Alive)continue;
                alive++;
                x+=a.X;
                y+=a.Y;
            }
            if(focus&&alive>0)view.Frame(x/alive,y/alive-1,1.4f);
            // An incoming column can appear one snapshot before its actors.
            return present?alive:-1;
        }

        void ReliefHud(WarCombat b)
        {
            using var context=C.UseColumn(column);
            bool home=playback!=null;
            if(home&&(!live||recording?.Defender!=true))return;
            long start=WarRules.ReliefStart(C,home);
            if(ReliefBattle(home,start)!=b)return;

            int slot=column;
            bool joint=!home&&!Run.Encounter&&WarRules.AssaultOrder(C,slot)==Run;
            float x=ui.W-390;
            int rows=0;
            foreach(var e in view.Sight.Forces)
            {
                if(e.Phase>=2||!WarRules.OurRelief(C,home,e))continue;
                ReliefRow(b,home,start,e,x,134+78*rows++);
            }
            if(rows>0)
            {
                var band=R(x,90,366,42);
                Plate(band,4);
                Icon(Glyph.Army,R(x+12,94,36,34));
                Text(R(x+51,90,300,42),(joint?"NPC 합동 공격":"자국 지원군")+"  ·  "+rows+"개 용병단",20,Mint);
                return;
            }
            var error=joint?WarRules.NpcAssaultError(W,C,slot):WarRules.ReliefError(W,C,home);
            bool ready=error==null&&!game.Busy;
            Plate(R(x,90,366,113),4);
            if(joint)
            {
                string key=WarRules.NpcAssaultKey(C,slot);
                Btn(R(x+9,98,348,60),"     NPC 합동 공격 요청",ready?()=>RequestNpcAssault(slot,key):null,ready?2:0,24);
            }
            else Btn(R(x+9,98,348,60),"지원 요청",ready?()=>RequestRelief(home,start):null,ready?2:0,27);
            Icon(Glyph.Eagle,R(x+26,103,51,51));
            Text(R(x+12,161,342,36),error??(game.Busy?"전선 응답 대기 중":"최대 2개 용병단 출동   ·   전투당 1회"),17,error==null?Steel:Salmon);
        }

        void ReliefRow(WarCombat b,bool home,long start,WarExpedition e,float x,float y)
        {
            int seat=e.Seat;
            bool moving=e.Phase==0;
            int alive=moving?-1:ReliefStrength(b,seat);
            long now=game.ExpeditionTime;
            Plate(R(x,y,366,74),4);
            ui.Photo(R(x+8,y+6,84,62),view.Portrait(e.Kind));
            Text(R(x+96,y+5,171,30),WarText.Company(W.Seats[seat]),20,White,true);
            if(moving)
            {
                Text(R(x+96,y+34,166,27),e.Count+"기   ·   "+Clock(e.End-now),17,Amber,true);
                Btn(R(x+262,y+7,91,50),"추적",()=>{
                    if(ReliefBattle(home,start)==null||ActiveForce(seat)?.Phase!=0)return;
                    beforeRelief=(view.MapFocus,view.MapZoom);
                    trackingRelief=seat;
                    followingNpc=true;
                },1,19);
                Bar(x+97,y+61,243,e.Progress(now),Aqua,5);
                return;
            }
            Text(R(x+96,y+35,170,32),alive<0?"합류 중":$"생존  {alive} / {e.Count}기",18,alive==0?Salmon:Mint,true);
            Btn(R(x+262,y+10,91,54),alive==0?"전멸":"보기",alive>0?()=>{
                var active=ReliefBattle(home,start);
                if(active!=null)ReliefStrength(active,seat,true);
            }:null,alive>0?1:0,20);
        }
    }
}
