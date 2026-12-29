using System;
using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        const int FriendRows=5;
        int friendTabIndex,friendPageIndex;
        Rect FriendsKey=>R(Left+902,PanelY+360,513,55);
        Rect FriendAddKey=>R(Left+597,PanelY+232,159,58);
        Rect FriendStartKey=>R(Left+930,PanelY+702,485,75);
        Rect FriendTabKey(int index)=>R(Left+184+176*index,PanelY+307,167,55);
        Rect FriendRowAction(int row,int index=0)=>R(Left+505+121*index,PanelY+385+63*row,113,44);

        void FriendsLobby()
        {
            float x=Left+184,y=PanelY;
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x030C24,.68f));
            ui.Panel(R(x-40,y+84,1312,732),Skin.Panel);
            ui.Panel(Mid(x+26,y+150,72,78),Skin.Crest);
            ui.Label(R(x+86,y+113,310,62),GameText.T("친구 대기실"),38,White,TextAnchor.MiddleLeft);
            ui.Button(R(x+1058,y+118,173,59),GameText.T("‹   돌아가기"),LobbyBack,Skin.Card,21);
            ui.Fill(R(x,y+212,1231,2),Hex(0x46709A));
            if(string.IsNullOrEmpty(lan.MyCode))
            {
                ui.Label(Mid(ui.W*.5f,y+473,950,80),GameText.T("친구 서버에 연결하고 있습니다."),27,Aqua);
                return;
            }
            ui.Label(R(x+382,y+119,141,58),GameText.T("내 친구 코드"),19,Grey);
            ui.Label(R(x+528,y+116,185,62),lan.MyCode,30,Amber);
            ui.Button(R(x+726,y+118,123,59),GameText.T("복사"),()=>
            {
                GUIUtility.systemCopyBuffer=lan.MyCode;
                friendMessage=GameText.T("내 친구 코드를 복사했습니다.");
            },Skin.Cobalt,20);
            ui.Button(R(x+883,y+118,161,59),GameText.T("새로고침"),()=>SocialAction(11),Skin.Card,20);
            ui.Fill(R(x+720,y+235,2,542),Hex(0x324E77));
            ui.Panel(R(x,y+232,268,58),Skin.Dark);
            string code=friendCodeInput??"";
            bool complete=code.Length==8;
            string entry=code.Length==0?GameText.T("친구 코드 8자리"):code+(Time.unscaledTime%1<.6f?"|":"");
            ui.Label(R(x+17,y+232,235,58),entry,22,code.Length==0?Grey:White,TextAnchor.MiddleLeft);
            ui.Button(R(x+278,y+232,125,58),GameText.T("붙여넣기"),PasteFriendCode,Skin.Card,18);
            ui.Button(FriendAddKey,GameText.T("친구 신청"),complete?()=>SocialAction(1,code):null,complete?Skin.Cobalt:Skin.Dark,20,complete?White:Grey);
            ui.Button(R(x+582,y+232,113,58),GameText.T("차단"),complete?()=>SocialAction(4,code):null,complete?Skin.Red:Skin.Dark,18,complete?White:Grey);

            void Tab(int i,string title,int n,bool notify=false)
            {
                ui.Button(FriendTabKey(i),title+"  "+n,()=>{friendTabIndex=i;friendPageIndex=0;},
                    friendTabIndex==i?Skin.Active:Skin.Card,18,notify?Amber:White);
            }
            Tab(0,GameText.T("친구"),lan.Friends.Length);
            Tab(1,GameText.T("신청"),lan.Pending.Length+lan.Sent.Length,lan.Pending.Length>0);
            Tab(2,GameText.T("대전 초대"),lan.Invites.Length,lan.Invites.Length>0);
            Tab(3,GameText.T("차단"),lan.Blocked.Length);
            FriendList(x,y);
            FriendParty(x+746,y);
        }

        void FriendList(float x,float y)
        {
            var list=friendTabIndex switch {1=>lan.Pending,2=>lan.Invites,3=>lan.Blocked,_=>lan.Friends};
            int n=list.Length+(friendTabIndex==1?lan.Sent.Length:0);
            int pages=Mathf.Max(1,(n+FriendRows-1)/FriendRows);
            friendPageIndex=Mathf.Clamp(friendPageIndex,0,pages-1);
            if(n==0)
            {
                string empty=friendTabIndex switch
                {
                    1=>GameText.T("받거나 보낸 친구 신청이 없습니다."),
                    2=>GameText.T("받은 대전 초대가 없습니다."),
                    3=>GameText.T("차단한 플레이어가 없습니다."),
                    _=>GameText.T("친구의 코드를 입력하고 친구 신청을 보내세요.\n신청을 수락하면 서로 대전에 초대할 수 있습니다.")
                };
                ui.Label(R(x,y+440,695,135),empty,21,Grey,wrap:true);
            }
            for(int row=0;row<FriendRows;row++)
            {
                int i=friendPageIndex*FriendRows+row;
                if(i>=n)break;
                bool sent=i>=list.Length;
                string id=sent?lan.Sent[i-list.Length]:list[i];
                bool online=Array.IndexOf(lan.Online,id)>=0,member=Array.IndexOf(lan.Party,id)>=0;
                string status=friendTabIndex switch
                {
                    1=>sent?GameText.T("보낸 신청"):GameText.T("받은 신청"),2=>GameText.T("대전 초대"),3=>GameText.T("차단 중"),
                    _=>member?GameText.T("참가 중"):online?GameText.T("접속 중"):GameText.T("오프라인")
                };
                float top=y+378+63*row;
                ui.Panel(R(x,top,695,57),Skin.Dark);
                ui.Label(R(x+19,top,162,56),id,22,White,TextAnchor.MiddleLeft);
                ui.Label(R(x+171,top,131,56),status,17,member?Amber:online||friendTabIndex==2?Aqua:Grey);
                int r=row;
                void ActionKey(int index,string label,int op,bool enabled=true)
                {
                    ui.Button(FriendRowAction(r,index),label,enabled?()=>SocialAction(op,id):null,
                        !enabled?Skin.Dark:index==0?Skin.Cobalt:Skin.Card,17,enabled?White:Grey);
                }
                switch(friendTabIndex)
                {
                    case 0:
                        bool canInvite=online&&!member&&lan.Party.Length<4&&(lan.Party.Length==0||lan.Party[0]==lan.MyCode);
                        ActionKey(0,GameText.T("대전 초대"),6,canInvite);
                        ActionKey(1,GameText.T("삭제"),3);
                        ActionKey(2,GameText.T("차단"),4);
                        break;
                    case 1:
                        if(!sent)ActionKey(0,GameText.T("수락"),2);
                        ActionKey(1,sent?GameText.T("신청 취소"):GameText.T("거절"),3);
                        ActionKey(2,GameText.T("차단"),4);
                        break;
                    case 2:
                        ActionKey(0,GameText.T("참가"),7,lan.Party.Length==0);
                        ActionKey(1,GameText.T("거절"),8);
                        ActionKey(2,GameText.T("차단"),4);
                        break;
                    case 3:ActionKey(0,GameText.T("차단 해제"),5);break;
                }
            }
            ui.Button(R(x,y+711,56,51),"‹",friendPageIndex>0?()=>friendPageIndex--:null,Skin.Card,23);
            ui.Label(R(x+56,y+711,96,51),$"{friendPageIndex+1} / {pages}",17,Grey);
            ui.Button(R(x+152,y+711,56,51),"›",friendPageIndex+1<pages?()=>friendPageIndex++:null,Skin.Card,23);
            ui.Label(R(x+222,y+700,473,75),string.IsNullOrEmpty(friendMessage)?GameText.T("친구도 같은 서버의 친구 대기실에 접속해야 합니다."):friendMessage,17,Aqua,wrap:true);
        }

        void FriendParty(float x,float y)
        {
            int n=lan.Party.Length;
            bool host=n>0&&lan.Party[0]==lan.MyCode;
            ui.Label(R(x,y+222,319,54),GameText.T("친구 대전"),29,Amber,TextAnchor.MiddleLeft);
            ui.Label(R(x+319,y+222,166,54),$"{n} / 4",26,White,TextAnchor.MiddleRight);
            ui.Label(R(x,y+272,485,37),GameText.T("해풍 군도   ·   2~4인 개인전   ·   ELO 변동 없음"),18,Grey,TextAnchor.MiddleLeft);
            for(int i=0;i<4;i++)
            {
                float top=y+323+i*68;
                bool present=i<n,mine=present&&lan.Party[i]==lan.MyCode;
                ui.Panel(R(x,top,485,57),mine?Skin.Cobalt:present?Skin.Card:Skin.Dark);
                ui.Label(R(x+10,top,74,56),$"P{i+1}",21,StageView.SideLight(i+1));
                ui.Label(R(x+96,top,248,56),present?lan.Party[i]+(mine?GameText.T("  (나)"):""):GameText.T("참가 대기"),21,present?White:Grey,TextAnchor.MiddleLeft);
                if(present)ui.Label(R(x+345,top,124,56),i==0?GameText.T("방장"):GameText.T("참가자"),18,i==0?Amber:Aqua);
            }
            if(n>0)ui.Button(R(x,y+615,485,56),host?GameText.T("파티 해산"):GameText.T("파티 나가기"),()=>SocialAction(9),Skin.Card,20);
            else ui.Label(R(x,y+597,485,84),GameText.T("접속 중인 친구를 초대하면 파티가 생성됩니다.\n받은 초대는 대전 초대 탭에서 확인하세요."),18,Aqua,wrap:true);
            bool ready=host&&n>=2;
            string button=ready?GameText.T("전투 시작"):n==0?GameText.T("파티 대기 중"):host?GameText.T("친구 참가 대기 중"):GameText.T("방장 시작 대기 중");
            ui.Button(FriendStartKey,button,ready?()=>SocialAction(10):null,ready?Skin.Gold:Skin.Dark,25,ready?Navy:Grey);
        }
    }
}
