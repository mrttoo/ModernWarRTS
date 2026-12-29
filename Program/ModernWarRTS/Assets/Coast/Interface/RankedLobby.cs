using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        Rect OnlineTabKey=>R(Left+902,PanelY+114,254,64);
        Rect LanTabKey=>R(Left+1168,PanelY+114,247,64);
        Rect RankedSearchKey=>RoomActionKey;
        Rect AccountLoginKey=>R(Left+1071,PanelY+433,163,58);
        Rect AccountRegisterKey=>R(Left+1246,PanelY+433,169,58);
        Rect AccountLogoutKey=>AccountRegisterKey;
        Rect ServerEditKey=>R(Left+1246,PanelY+528,169,53);

        void SurvivalTabs()
        {
            ui.Button(OnlineTabKey,GameText.T("인터넷 랭크전"),onlineTab?null:()=>SelectOnlineTab(true),
                onlineTab?Skin.Active:Skin.Card,23);
            bool canSwitch=lan==null&&!accountBusy;
            ui.Button(LanTabKey,GameText.T("LAN 친선전"),onlineTab&&canSwitch?()=>SelectOnlineTab(false):null,
                !onlineTab?Skin.Active:canSwitch?Skin.Card:Skin.Dark,23,canSwitch?White:Grey);
        }

        void RankedLobbyPanel()
        {
            float x=RankedSearchKey.x,y=PanelY;
            bool searching=lan?.Ranked==true;
            bool queued=searching&&lan.Queued;
            int rating=queued?lan.Elo:myRating,games=queued?lan.Games:myGames;
            ui.Panel(R(x,y+235,513,114),Skin.Dark);
            ui.Panel(Mid(x+60,y+292,72,72),Skin.Medal);
            ui.Label(R(x+117,y+249,164,31),GameText.T("내 ELO"),18,Grey,TextAnchor.MiddleLeft);
            ui.Label(R(x+116,y+274,164,55),rating>0?rating.ToString():"–",36,Amber,TextAnchor.MiddleLeft);
            ui.Fill(R(x+280,y+257,2,70),Hex(0x39516E));
            ui.Label(R(x+290,y+249,205,31),GameText.T("랭크 전적"),18,Grey);
            ui.Label(R(x+290,y+276,205,52),GameText.F($"{games} 경기"),27,White);
            if(!searching)
            {
                if(serverEditing){ServerSettings(x,y);return;}
                bool guest=string.IsNullOrEmpty(accountName);
                ui.Button(FriendsKey,GameText.T("친구   /   대전 초대"),accountBusy?null:OpenFriends,accountBusy?Skin.Dark:Skin.Cobalt,23);
                if(guest)
                {
                    ui.Label(R(x+2,y+433,160,58),GameText.T("게스트"),22,Grey,TextAnchor.MiddleLeft);
                    ui.Button(AccountLoginKey,GameText.T("로그인"),accountBusy?null:()=>OpenAccount(false),accountBusy?Skin.Dark:Skin.Active,21);
                    ui.Button(AccountRegisterKey,GameText.T("회원가입"),accountBusy?null:()=>OpenAccount(true),accountBusy?Skin.Dark:Skin.Card,21);
                }
                else
                {
                    ui.Label(R(x+2,y+422,321,30),GameText.T("로그인 계정"),16,Aqua,TextAnchor.MiddleLeft);
                    ui.Label(R(x+2,y+451,321,43),accountName,23,White,TextAnchor.MiddleLeft);
                    ui.Button(AccountLogoutKey,GameText.T("로그아웃"),accountBusy?null:LogoutAccount,accountBusy?Skin.Dark:Skin.Card,20);
                }
                ui.Fill(R(x,y+509,513,2),Hex(0x39516E));
                ui.Label(R(x+2,y+527,321,54),rankedAddress==PublicService?GameText.T("미국 동부   ·   기본 서버"):AccountServerName(),19,Aqua,TextAnchor.MiddleLeft);
                if(guest)ui.Button(ServerEditKey,GameText.T("서버 변경"),accountBusy?null:BeginServerEdit,accountBusy?Skin.Dark:Skin.Card,18);
                else ui.Label(ServerEditKey,GameText.T("로그아웃 후 변경"),16,Grey);
                bool message=!string.IsNullOrEmpty(rankedMessage);
                string help=accountBusy?GameText.T("계정을 확인하고 있습니다."):guest?GameText.T("회원가입하면 다른 PC에서도\n내 ELO와 친구 목록을 사용할 수 있습니다."):GameText.T("ELO가 비슷한 2~4명이 모이면 전투가 시작됩니다.");
                ui.Label(R(x,y+599,513,84),message?rankedMessage:help,19,message&&!accountBusy?Salmon:Grey,wrap:true);
                ui.Button(RankedSearchKey,GameText.T("자동 매칭"),accountBusy?null:ToggleRankedSearch,accountBusy?Skin.Dark:Skin.Gold,28);
                return;
            }

            bool starting=lan.Connected;
            int seconds=lan.WaitSeconds;
            string state=starting?GameText.T("매칭 완료"):queued?GameText.T("상대 찾는 중"):GameText.T("서버 연결 중");
            ui.Label(R(x,y+369,340,61),state,28,Aqua,TextAnchor.MiddleLeft);
            ui.Label(R(x+340,y+369,173,61),$"{seconds/60:00}:{seconds%60:00}",30,White,TextAnchor.MiddleRight);
            ui.Panel(R(x,y+451,513,126),Skin.Dark);
            ui.Fill(R(x+255,y+473,2,82),Hex(0x39516E));
            ui.Label(R(x,y+468,256,35),GameText.T("매칭 후보 (나 포함)"),18,Grey);
            ui.Label(R(x,y+504,256,55),queued?GameText.F($"{lan.Candidates}명"):"–",30,White);
            ui.Label(R(x+256,y+468,257,35),GameText.T("ELO 검색 범위"),18,Grey);
            ui.Label(R(x+256,y+504,257,55),queued?GameText.F($"±{lan.Range}점"):"–",30,Amber);
            string hint=starting?GameText.T("전장에 입장하고 있습니다."):queued?
                GameText.T("기다릴수록 검색 범위가 넓어집니다.\n2~4명이 매칭되면 바로 전투가 시작됩니다."):GameText.T("서버에서 내 점수를 확인하고 있습니다.");
            ui.Label(R(x,y+602,513,81),hint,19,Grey,wrap:true);
            ui.Button(RankedSearchKey,starting?GameText.T("입장 중"):GameText.T("매칭 취소"),starting?null:ToggleRankedSearch,starting?Skin.Dark:Skin.Red,26);
        }

        string AccountServerName()=>Endpoint(rankedAddress??"",out var endpoint)?endpoint.Authority:GameText.T("서버 주소 확인 필요");
        void ServerSettings(float x,float y)
        {
            ui.Label(R(x,y+370,265,46),GameText.T("서버 주소"),22,Aqua,TextAnchor.MiddleLeft);
            ui.Label(R(x+265,y+370,248,46),GameText.T("입력 또는 Ctrl + V"),17,Grey,TextAnchor.MiddleRight);
            ui.Panel(R(x,y+426,513,68),Skin.Dark);
            string address=rankedAddress??"";
            bool empty=address.Length==0;
            if(empty)address=GameText.T("예시   game.example.com");
            else
            {
                if(address.Length>42)address=address.Substring(0,24)+"…"+address.Substring(address.Length-16);
                if(Time.unscaledTime%1<.6f)address+="|";
            }
            ui.Label(R(x+19,y+426,475,68),address,address.Length>33?17:22,empty?Grey:White,TextAnchor.MiddleLeft);
            ui.Button(R(x,y+512,258,54),GameText.T("주소 붙여넣기"),PasteRankedAddress,Skin.Card,19);
            ui.Button(R(x+270,y+512,243,54),GameText.T("기본 서버"),ClearRankedAddress,Skin.Card,19);
            bool valid=Endpoint(rankedAddress??"",out _);
            bool message=!string.IsNullOrEmpty(rankedMessage);
            ui.Label(R(x,y+585,513,94),message?rankedMessage:valid?
                GameText.T("계정과 전적은 서버별로 관리됩니다.\n신뢰할 수 있는 서버에만 로그인하세요."):GameText.T("올바른 서버 주소를 입력하세요."),
                19,message||!valid?Salmon:Grey,wrap:true);
            ui.Button(RankedSearchKey,GameText.T("완료"),valid?FinishServerEdit:null,valid?Skin.Gold:Skin.Dark,25);
        }
    }
}
