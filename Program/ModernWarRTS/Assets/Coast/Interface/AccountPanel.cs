using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        float AccountTop=>PanelY+(accountRegister?80:133);
        float AccountBottom=>AccountTop+(accountRegister?740:634);
        Rect AccountSubmitKey=>R(Left+698,AccountBottom-108,420,68);
        Rect AccountCancelKey=>R(Left+482,AccountBottom-108,201,68);
        Rect AccountRememberKey=>R(Left+482,AccountBottom-228,636,47);
        Rect AccountFieldKey(int i)=>R(Left+482,AccountTop+218+106*i,636,64);

        void AccountPanel()
        {
            ui.Block();
            float x=Left+482,y=AccountTop;
            bool standard=rankedAddress==PublicService;
            string title=accountRegister?GameText.T("회원가입"):GameText.T("로그인");
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x030C24,.72f));
            ui.Panel(R(x-42,y,720,AccountBottom-y),Skin.Panel);
            ui.Panel(Mid(x+28,y+63,62,69),Skin.Crest);
            ui.Label(R(x+77,y+25,212,74),title,38,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+282,y+23,354,34),standard?GameText.T("미국 동부   ·   기본 서버"):GameText.T("사용자 지정 서버"),17,standard?Aqua:Amber,TextAnchor.MiddleRight);
            ui.Label(R(x+258,y+55,378,50),AccountServerName(),18,Grey,TextAnchor.MiddleRight,wrap:true);
            ui.Fill(R(x,y+116,636,2),Hex(0x46709A));
            string info=accountRegister?GameText.T("이 PC의 게스트 전적과 친구 목록을 새 계정에 연결합니다."):
                GameText.T("다른 PC에서도 같은 계정의 ELO와 친구 목록을 불러옵니다.");
            ui.Label(R(x,y+123,636,53),info,20,Aqua,TextAnchor.MiddleLeft,wrap:true);

            AccountField(0,GameText.T("아이디"),GameText.T("영문, 숫자, 밑줄   ·   4~20자"));
            AccountField(1,GameText.T("비밀번호"),accountRegister?GameText.T("15~128자"):"");
            if(accountRegister)AccountField(2,GameText.T("비밀번호 확인"),GameText.T("같은 비밀번호를 다시 입력하세요"));
            Rect remember=AccountRememberKey;
            ui.Panel(Mid(x+17,remember.center.y,33,33),accountRemember?Skin.Active:Skin.Dark);
            if(accountRemember)ui.Panel(Mid(x+17,remember.center.y,22,22),Skin.Check);
            ui.Label(R(x+45,remember.y,290,47),GameText.T("이 PC에서 로그인 유지"),20,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+336,remember.y,300,47),GameText.T("공용 PC에서는 선택하지 마세요."),16,Grey,TextAnchor.MiddleRight);
            if(!accountBusy)ui.Hit(remember,()=>accountRemember=!accountRemember);

            bool hasMessage=!string.IsNullOrEmpty(accountMessage);
            string message=accountBusy?GameText.T("서버에서 계정을 확인하고 있습니다."):hasMessage?accountMessage:
                !standard?GameText.T("신뢰할 수 있는 서버인지 확인한 뒤 진행하세요."):GameText.T("Tab으로 입력칸을 옮기고 Enter로 제출할 수 있습니다.");
            ui.Label(R(x,AccountBottom-179,636,60),message,18,accountBusy?Aqua:hasMessage?Salmon:standard?Grey:Amber,wrap:true);
            ui.Button(AccountCancelKey,GameText.T("취소"),accountBusy?null:CloseAccount,accountBusy?Skin.Dark:Skin.Card,22);
            ui.Button(AccountSubmitKey,accountBusy?GameText.T("처리 중"):title,accountBusy?null:SubmitAccount,accountBusy?Skin.Dark:Skin.Gold,26);
        }

        void AccountField(int index,string label,string hint)
        {
            Rect field=AccountFieldKey(index);
            bool focused=!accountBusy&&accountFocus==index;
            ui.Label(R(field.x,field.y-38,207,36),label,20,focused?Aqua:White,TextAnchor.MiddleLeft);
            ui.Label(R(field.x+209,field.y-38,427,36),hint,17,Grey,TextAnchor.MiddleRight);
            ui.Panel(field,Skin.Dark);
            if(focused)ui.Fill(R(field.x+4,field.y+9,4,field.height-18),Aqua);
            string value=accountFields[index]??"";
            if(index>0)
            {
                // Only masking characters ever reach uGUI's retained text nodes.
                int length=0;
                foreach(char c in value)if(!char.IsLowSurrogate(c))length++;
                value=(length>27?"…":"")+new string('●',Mathf.Min(27,length));
            }
            if(focused&&Time.unscaledTime%1f<.6f)value+="|";
            ui.Label(R(field.x+21,field.y,field.width-42,field.height),value,index==0?24:20,White,TextAnchor.MiddleLeft);
            if(!accountBusy)ui.Hit(field,()=>FocusAccount(index));
        }
    }
}
