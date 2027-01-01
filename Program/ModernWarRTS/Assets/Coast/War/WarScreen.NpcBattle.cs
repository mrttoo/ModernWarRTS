using System;
using UnityEngine;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{
    sealed partial class WarScreen
    {
        WarRun npcBattle;
        WarRecord watchedContact;
        int battleSeat;
        bool watchingDefense;
        long battleStart;
        string attackingCompany,defendingCompany,battleName;
        (Vector2 Focus,float Zoom) returnMap;
        string npcResult;
        string npcLosses;
        float returnAt;

        static bool CanSpectate(WarExpedition e)=>e?.Phase==1&&e.AssistStart==0&&e.Record?.Start>0&&e.Record.Start==e.Start;

        // Home defense and our own sorties are private. Only use the local
        // company's live view when the followed force is actually in it.
        WarRun followPlayback;
        int followSortie=-1;

        void WatchFollowedBattle()
        {
            if(!FollowingMarch||npcBattle!=null||playback!=null||confirm!=null||aidOpen||
                callsOpen||homeRaidOpen||guidePage>=0||game.Lost)return;
            var e=FollowingExpedition?observed:null;
            if(e!=null&&(e.Phase!=1||e.AssaultWaiting))return;
            var arena=e==null?null:PublicBattle(e);
            bool home=HomeUnderFire&&(e==null?Run?.HomeFighting==true&&RecalledHome(Run):
                e.HomeRaid&&e.Target==C.Seat&&e.ContactWith==0&&e.Start==C.Defense.Start||
                e.ReliefHome&&e.ReliefFor==C.Seat&&e.ReliefStart==C.Defense.Start||
                homeRaid!=null&&arena==homeRaid);
            if(home)
            {
                if(followedFight==(C.Seat,C.Defense.Start))return;
                followedFight=(C.Seat,C.Defense.Start);
                Watch(C.Defense);
                followSortie=-1;
                followPlayback=playback;
                AdvancePlayback();
            }
            else if(arena!=null)
            {
                // Exiting early skips only this battle. A later encounter or
                // the assault at the destination has a different start time.
                if(followedFight==(arena.Seat,arena.Start))return;
                EnterNpcBattle(arena);
            }
            else if(e!=null)
            {
                for(int i=0;i<Slots;i++)
                {
                    if(C.RunAt(i) is not {Phase:2,Battle:not null} r||C.SortieAt(i) is not {Start:>0} record)continue;
                    bool opponent=e.ContactWith==C.Seat+1&&r.ContactWith==e.Seat+1&&e.Start==record.Start;
                    bool responder=e.AssistFor==C.Seat&&e.AssistColumn==i&&e.AssistStart==record.Start;
                    bool ally=!e.ReliefHome&&e.ReliefFor==C.Seat&&e.ReliefColumn==i&&e.ReliefStart==record.Start;
                    if(!opponent&&!responder&&!ally)continue;
                    if(followedFight==(C.Seat,record.Start))return;
                    followedFight=(C.Seat,record.Start);
                    followSortie=i;
                    recording=record;
                    live=false;
                    lastTick=r.Battle.Ticks;
                    followPlayback=playback=r;
                    break;
                }
            }
            if(playback!=null||npcBattle!=null){pressed=false;button=null;pressedMarch=null;}
        }

        void EnterNpcBattle(WarExpedition e)
        {
            if(!CanSpectate(e)||C==null||game.Lost)return;
            if(homeRaid!=null&&HomeUnderFire&&e.Seat==homeRaid.Seat&&e.CallId==homeRaid.CallId)
            {
                ViewHomeDefense();
                return;
            }
            CloseAid();
            returnMap=(view.MapFocus,view.MapZoom);
            if(FollowingExpedition&&PublicBattle(observed)==e)followedFight=(e.Seat,e.Start);
            battleSeat=e.Seat;
            watchedContact=e.ContactWith>0?e.Record:null;
            watchingDefense=watchedContact!=null?W.Seats[e.ContactWith-1].Nation==Me.Nation:WarRules.AidSide(W,C,e)==1;
            battleStart=e.Record.Start;
            battleName=watchedContact!=null?"이동 중 조우전":ObjectiveName(e);
            attackingCompany=WarText.Company(W.Seats[e.Seat]);
            defendingCompany=watchedContact!=null?WarText.Company(W.Seats[e.ContactWith-1]):e.Target>=0?WarText.Company(W.Seats[e.Target]):
                e.Site>=0&&W.Sites[e.Site].Nation>=0?CountryTags[W.Sites[e.Site].Nation]+" 수비대":
                e.Site>=0?"중립 수비대":"적 부대";
            var record=e.Record;
            // Offline play shares the live arena read-only. A remote viewer
            // reconstructs only the selected battlefield from its deployment.
            npcBattle=e.Battle!=null?new WarRun{
                Mission=record.Mission,Site=record.Site,Target=e.Target,Squad=record.Squad,Guards=record.Guards,
                Defenses=record.Defenses,Battle=e.Battle,Phase=2}:record.Replay();
            npcBattle.ContactWith=e.ContactWith;
            npcResult=null;
            note=null;
            SyncNpcBattle();
            lastTick=npcBattle?.Battle.Ticks??0;
        }

        void LeaveNpcBattle(bool restore=true)
        {
            CloseAid();
            if(restore)view.ResumeChart=returnMap;
            npcBattle=null;
            watchedContact=null;
            npcResult=null;
            lastTick=0;
            button=null;pressed=false;
        }

        void SyncNpcBattle()
        {
            if(C==null||game.Lost){LeaveNpcBattle(false);return;}
            if(npcResult!=null)
            {
                if(Time.unscaledTime>=returnAt)LeaveNpcBattle();
                return;
            }
            var e=ActiveForce(battleSeat);
            if(e==null&&W.Seats[battleSeat].Nation!=Me.Nation)
            {
                LeaveNpcBattle();
                Tell("시야를 벗어나 관전을 종료합니다.");
                return;
            }
            if(watchedContact!=null&&(e?.ContactWith!=npcBattle.ContactWith||e.Record?.Start!=battleStart))
            {
                // Both expeditions release their deployment when they resume
                // marching. Finish a local replay if the last snapshot was missed.
                var arena=npcBattle.Battle;
                if(e?.LastContact?.Start==battleStart)watchedContact=e.LastContact;
                if(!arena.Done||arena.AidCount<(watchedContact.Aid?.Count??0))
                {
                    npcBattle.Battle=arena=watchedContact.Replay().Battle;
                    watchedContact.AdvanceTo(arena,WarCombat.Hz*arena.Limit+1);
                }
                int lost=0,opposing=0;
                foreach(var a in arena.Actors)
                    if(a.Kind>=0&&!a.Cover&&a.Hp<=0){if(a.Enemy)opposing++;else lost++;}
                npcResult=(arena.Win?attackingCompany:defendingCompany)+"   ·   조우전 승리";
                npcLosses=$"공격 측 손실 {lost}기    방어 측 손실 {opposing}기";
                returnAt=Time.unscaledTime+4;
                lastTick=arena.Ticks;
                return;
            }
            if(e?.Record==null||e.Record.Start!=battleStart)
            {
                LeaveNpcBattle();
                Tell("교전이 종료되었거나 방어 작전으로 전환되었습니다.");
                return;
            }
            var b=npcBattle.Battle;
            // A new snapshot may contain arrivals absent from the opening
            // deployment. Keep the latest record for the spectator finale.
            if(watchedContact!=null)watchedContact=e.Record;
            // A support dispatch can change a tick already animated between
            // network snapshots. Rebuild only this viewer's prediction.
            var waves=e.Record.Aid;
            if(!game.Offline&&waves!=null&&b.AidCount<waves.Count&&waves[b.AidCount].Tick<b.Ticks)
                npcBattle.Battle=b=e.Record.Replay().Battle;
            if(e.Battle!=null)npcBattle.Battle=b=e.Battle;
            else if(!b.Done)
            {
                // Never step the offline simulation from the HUD. Network
                // snapshots carry the confirmed tick and the exact start time.
                if(!game.Offline)
                {
                    SyncRemoteArena(b,e,game.ExpeditionTime);
                }
                else if(e.Phase==2)
                {
                    // A save reload can replace the arena object at the end.
                    npcBattle.Battle=b=e.Record.Replay().Battle;
                    e.Record.Watch(b,e.Record.Ticks);
                }
            }
            if(b.Ticks-lastTick>8)lastTick=b.Ticks;
            if(e.Phase!=2)return;
            npcResult=watchingDefense?defendingCompany+(e.Won?"  ·  방어 실패":"  ·  방어 성공"):
                attackingCompany+(e.Won?"  ·  작전 성공":"  ·  작전 실패");
            int attackLost=0,defenseLost=0;
            foreach(var actor in b.Actors)
            {
                if(actor.Kind<0||actor.Hp>0||actor.Objective||actor.Cover)continue;
                if(actor.Enemy)defenseLost++;else attackLost++;
            }
            npcLosses=$"공격 측 손실 {attackLost}기    방어 측 손실 {defenseLost}기";
            returnAt=Time.unscaledTime+4;
        }

        static void SyncRemoteArena(WarCombat b,WarExpedition e,long now)
        {
            e.Record.Watch(b,e.Record.Ticks);
            if(!CanSpectate(e))return;
            // Animate between updates, holding the final tick for confirmation.
            long estimate=Math.Min(e.End-1,now)-e.Record.Start;
            int tick=(int)(estimate*WarCombat.Hz/1000);
            e.Record.AdvanceTo(b,tick);
        }

        void NpcBattleHud(WarCombat b)
        {
            Btn(R(12,12,66,60),"‹",Back,0,36);
            Plate(R(83,9,301,67),4);
            Text(R(90,12,287,27),npcResult==null?"NPC 실시간 관전":"NPC 전투 종료",16,npcResult==null?Mint:Amber);
            Text(R(90,38,287,32),battleName,23,White);

            int front=0,guard=0;
            foreach(var a in b.Actors)
            {
                if(a.Kind<0||a.Hp<=0||a.Cover)continue;
                if(a.Enemy)guard++;else front++;
            }
            float x=ui.W-675;
            Plate(R(x,9,498,67),4);
            Text(R(x+4,12,246,27),attackingCompany,19,watchingDefense?Salmon:Aqua);
            Text(R(x+5,40,245,30),"공격 측   "+front+"기",17,Steel);
            Text(R(x+222,11,52,61),"VS",17,Amber);
            Text(R(x+253,12,240,27),defendingCompany,19,watchingDefense?Aqua:Salmon);
            Text(R(x+253,40,240,30),"방어 측   "+guard+"기",17,Steel);
            Plate(R(ui.W-166,9,154,67));
            Icon(Glyph.Time,R(ui.W-157,20,43,43));
            long clock=b.FieldClash?(b.Limit*WarCombat.Hz-b.Ticks)*1000L/WarCombat.Hz:b.Ticks/WarCombat.Hz*1000L;
            Text(R(ui.W-113,10,99,63),Clock(clock),23);
            TacticalMap(b,watchingDefense);
            FocusCombatButton(b);
            Btn(R(350,ui.H-92,151,69),"전체 전장",()=>view.Frame(11.5f,b.Raid?11:8.4f));
            if(npcResult==null)AidHud(b);
            else if(aidOpen)CloseAid();
            if(!aidOpen)Btn(R(ui.W-258,ui.H-104,234,81),"관전 종료",()=>LeaveNpcBattle(),1,28);
            if(npcResult==null)return;
            Plate(R((ui.W-560)*.5f,93,560,126),4);
            Text(R((ui.W-536)*.5f,97,536,46),npcResult,27,b.Win!=watchingDefense?Mint:Salmon);
            Text(R((ui.W-536)*.5f,140,536,34),npcLosses,20,White);
            Text(R((ui.W-536)*.5f,174,536,35),b.Reason+"   ·   잠시 후 전략 지도로 복귀",17,Steel);
        }
    }
}
