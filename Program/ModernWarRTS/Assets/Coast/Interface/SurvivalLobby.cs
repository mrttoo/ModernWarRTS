using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        Rect RoomBackKey=>R(Left+180,PanelY+710,222,65);
        Rect RoomHostKey=>R(Left+902,PanelY+265,513,76);
        Rect RoomActionKey=>R(Left+902,PanelY+702,513,75);
        Rect RoomAddress=>R(Left+902,PanelY+479,426,69);
        static string StartingCorner(int id)=>id switch{1=>GameText.T("북서"),2=>GameText.T("남동"),3=>GameText.T("북동"),_=>GameText.T("남서")};

        void SurvivalLobby()
        {
            if(accountOpen){AccountPanel();return;}
            if(front==Front.Survival&&lan?.Friendly==true){FriendsLobby();return;}
            bool training=front==Front.Training;
            bool online=!training&&onlineTab;
            bool room=lan!=null;
            float x=Left+144,y=PanelY+84;
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x030C24,.68f));
            ui.Panel(R(x,y,1312,732),Skin.Panel);
            ui.Panel(Mid(x+66,y+66,72,78),Skin.Crest);
            ui.Label(R(x+126,y+12,485,63),training?GameText.T("서바이벌 훈련"):GameText.T("서바이벌"),42,White,TextAnchor.MiddleLeft);
            string type=training?GameText.T("플레이어 1명  +  봇 3명"):online?GameText.T("인터넷 자동 매칭   /   2~4인"):GameText.T("LAN 멀티플레이   /   2~4인");
            ui.Label(R(x+127,y+74,590,35),GameText.T("개인전   /   ")+type,20,Aqua,TextAnchor.MiddleLeft);
            ui.Fill(R(x+38,y+128,1236,2),Hex(0x46709A));
            ui.Fill(R(x+719,y+150,2,539),Hex(0x324E77));
            ui.Label(R(x+39,y+139,306,53),GameText.T(StrategyMatch.SurvivalName),29,Amber,TextAnchor.MiddleLeft);
            int players=training||online||!room?4:Mathf.Clamp(lan.Count,2,4);
            string legend=online?GameText.T("4인 기준"):GameText.F($"중립 {preview.Bases.Count-players}곳");
            ui.Label(R(x+252,y+148,428,39),GameText.F($"{preview.Columns} × {preview.Rows}    ·    기지 {preview.Bases.Count}곳    ·    {legend}"),19,Grey,TextAnchor.MiddleRight);
            var chart=R(x+40,y+203,640,339);
            ui.Fill(R(chart.x-3,chart.y-3,646,345),Hex(0x537DA8));
            ui.Photo(chart,radar);
            MapBases(chart,preview,players,true);
            ui.Label(R(x+40,y+554,640,50),GameText.T("중립 기지와 상대 기지를 모두 점령하면 승리합니다."),22,White,TextAnchor.MiddleLeft);
            if(online&&room)ui.Label(RoomBackKey,lan.Connected?GameText.T("전장 입장 중"):GameText.T("Esc   매칭 취소"),19,Grey);
            else ui.Button(RoomBackKey,room?GameText.T("방 나가기"):GameText.T("‹   시작 화면"),LobbyBack,Skin.Card,22);
            ui.Label(R(x+273,y+614,409,37),GameText.F($"시작 조건   ·   항구 1곳   ·   {StrategyMatch.SurvivalStartingGold} G"),18,Aqua);
            ui.Label(R(x+273,y+654,409,36),GameText.T("마지막 기지를 잃으면 즉시 탈락합니다."),18,Grey);

            if(!training&&(!room||online))SurvivalTabs();
            if(online)RankedLobbyPanel();
            else if(!training&&!room)ConnectPanel();
            else RosterPanel(training);
        }

        void ConnectPanel()
        {
            float x=RoomHostKey.x,y=PanelY;
            ui.Label(R(x,y+217,513,38),GameText.T("방을 만들고 표시된 IP 주소를 친구에게 알려 주세요."),19);
            ui.Button(RoomHostKey,GameText.T("방 만들기"),()=>EnterRoom(true),Skin.Cobalt,28);
            ui.Fill(R(x,y+383,204,2),Grey);
            ui.Fill(R(x+309,y+383,204,2),Grey);
            ui.Label(R(x+204,y+358,105,52),GameText.T("또는"),19,Grey);
            ui.Label(R(x,y+418,513,47),GameText.T("호스트 IPv4 주소"),20,Aqua,TextAnchor.MiddleLeft);
            var field=RoomAddress;
            ui.Panel(field,Skin.Dark);
            string ip=serverIp;
            if(ip.Length==0)ip=GameText.T("예시   192.168.0.10");
            else if(Time.unscaledTime%1<.6f)ip+="|";
            ui.Label(R(field.x+19,field.y,field.width-35,field.height),ip,27,serverIp.Length==0?Grey:White,TextAnchor.MiddleLeft);
            ui.Button(R(x+436,field.y,77,field.height),GameText.T("지우기"),()=>{serverIp="";lobbyMessage=null;},Skin.Card,16);
            ui.Label(R(x,y+557,513,38),GameText.T("숫자와 점을 입력하거나 Ctrl + V로 붙여넣으세요."),17,Grey);
            ui.Label(R(x,y+609,513,66),lobbyMessage??GameText.F($"같은 네트워크에서 접속하세요.   TCP {SurvivalLan.Port}"),18,lobbyMessage==null?Aqua:Salmon,wrap:true);
            ui.Button(RoomActionKey,GameText.T("방 참가"),LobbyAction,Skin.Gold,26);
        }

        Rect TrainingLevelButton(int level)=>R(RoomActionKey.x+(level-1)%5*104,PanelY+526+(level-1)/5*62,97,59);

        static string DifficultyName(int level)=>level switch
        {
            <=2=>GameText.T("입문"),<=4=>GameText.T("쉬움"),5=>GameText.T("보통"),<=7=>GameText.T("어려움"),<=9=>GameText.T("매우 어려움"),_=>GameText.T("최정예")
        };

        void TrainingOptions(float x,float y)
        {
            ui.Label(R(x,y+481,307,44),GameText.T("훈련 난이도")+"  ·  "+GameText.T("난이도별 최단 시간"),20,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+310,y+481,203,44),GameText.F($"{trainingLevel}단계  ·  {DifficultyName(trainingLevel)}"),21,Amber,TextAnchor.MiddleRight);
            for(int i=1;i<=StrategyMatch.MaxDifficulty;i++)
            {
                int level=i;
                TimeLevelButton(TrainingLevelButton(level),level,trainingLevel,()=>trainingLevel=level);
            }
            int delay=StrategyMatch.BotDelaySeconds(trainingLevel);
            string opening=delay>0?GameText.F($"봇 출발 대기 {delay}초"):GameText.T("봇 즉시 출발");
            float interval=(float)StrategyMatch.BotInterval(trainingLevel)/Battle.Hz;
            ui.Label(R(x,y+650,513,delay>0?23:46),GameText.F($"{opening}    ·    지휘 주기 {interval:0.#}초"),18,Aqua);
            if(delay>0)
                ui.Label(R(x,y+673,513,23),DifficultySummary(trainingLevel),17,Amber);
        }

        void RosterPanel(bool training)
        {
            float x=RoomActionKey.x,y=PanelY;
            int count=training?4:lan.Count,local=training?1:lan.Team;
            ui.Label(R(x,y+117,514,52),training?GameText.T("훈련 참가자"):GameText.F($"대기실   {count} / 4"),28,Amber);
            if(training)
                ui.Label(R(x,y+167,513,41),HighestClear(bestTrainingLevel)+"  ·  "+GameText.F($"추천 {SuggestedTrainingLevel}단계"),21,Aqua);
            for(int i=1;i<=4;i++)
            {
                float top=training?y+231+(i-1)*65:y+242+(i-1)*78;
                float height=training?55:66;
                bool present=i<=count;
                var color=StageView.SideLight(i);
                ui.Panel(R(x,top,513,height),i==local?Skin.Cobalt:present?Skin.Card:Skin.Dark);
                ui.Fill(R(x+7,top+10,6,height-21),color);
                ui.Label(R(x+17,top,72,height-1),$"P{i}",23,color);
                string role=!present?GameText.T("참가 대기"):training&&i>1?GameText.F($"훈련 봇 {i-1}"):i==1&&!training?GameText.T("호스트"):GameText.T("플레이어");
                ui.Label(R(x+97,top,206,height-1),role+(i==local?GameText.T("   (나)"):""),21,present?White:Grey,TextAnchor.MiddleLeft);
                ui.Label(R(x+308,top,66,height-1),StartingCorner(i),18,Grey);
                bool ready=training||lan.SeatReady(i);
                ui.Label(R(x+377,top,129,height-1),!present?"–":ready?GameText.T("준비 완료"):GameText.T("준비 중"),18,ready?Aqua:Grey);
            }
            string hint;
            if(training)
            {
                TrainingOptions(x,y);
                ui.Button(RoomActionKey,GameText.F($"{trainingLevel}단계 훈련 시작"),LobbyAction,Skin.Gold,26,Navy);
                return;
            }
            else if(lan.IsHost)
            {
                var ip=addresses[addressIndex];
                ui.Label(R(x,y+557,346,51),GameText.T("내 IP   ")+ip,22,Aqua,TextAnchor.MiddleLeft);
                ui.Button(R(x+356,y+558,76,47),GameText.T("복사"),()=>GUIUtility.systemCopyBuffer=ip,Skin.Card,17);
                if(addresses.Length>1)ui.Button(R(x+437,y+558,76,47),GameText.T("다음"),()=>addressIndex=(addressIndex+1)%addresses.Length,Skin.Card,17);
                hint=count<2?GameText.T("다른 플레이어가 참가하면 시작할 수 있습니다."):lan.CanStart?GameText.T("전원이 준비했습니다. 빈자리는 중립 기지로 시작합니다."):GameText.T("참가자 전원이 준비하면 시작할 수 있습니다.");
            }
            else
            {
                ui.Label(R(x,y+557,514,48),GameText.T("호스트   ")+serverIp,21,Aqua);
                hint=lan.Connected?GameText.T("멀티플레이 중에는 시간이 멈추지 않습니다."):GameText.T("호스트와 연결하고 있습니다.");
            }
            ui.Label(R(x,y+616,513,61),lobbyMessage??hint,18,Grey,wrap:true);
            bool active=lan.Connected&&(!lan.IsHost||lan.CanStart);
            string action=lan.IsHost?GameText.T("전투 시작"):lan.Ready?GameText.T("준비 취소"):GameText.T("준비 완료");
            ui.Button(RoomActionKey,action,active?LobbyAction:null,active?Skin.Gold:Skin.Dark,26,active?Navy:Grey);
        }
    }
}
