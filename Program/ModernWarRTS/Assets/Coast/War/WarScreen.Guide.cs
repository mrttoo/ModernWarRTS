using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    sealed partial class WarScreen
    {
        internal const string GuideKey="CoastWarWalkthroughV1";
        int guidePage=-1;
        static readonly (string title,Glyph icon,string first,string second,string third)[] GuideTopics={
            ("전선 선택",Glyph.Flag,
                "세 나라 중 하나와 계약한 용병단을 지휘합니다. 기지를 키우고 동료들과 거점을 점령해 국가를 승리로 이끄세요.",
                "처음에는 왼쪽의 14일 연습 전선을 추천합니다. 오른쪽의 28일 연습과 별도로 이 PC에 자동 저장됩니다. 연습 속도는 상단에서 조절하세요.",
                "가운데 공용 전선에서는 다른 플레이어와 함께 싸웁니다. 용병단 이름과 문장을 정하고 국가를 선택하세요. 시즌 중에는 국가를 바꿀 수 없습니다."),
            ("첫 기지 건설",Glyph.Fort,
                "기지 오른쪽 아래에서 병영 건설을 누르고 추천 위치에 배치하세요. 첫 병영은 15초 후에 완성됩니다.",
                "병영을 열어 보병 6개 분대를 모집하세요. 처음 6개 분대는 한 분대당 5초가 걸립니다.",
                "화면을 드래그해 이동하고 휠로 확대하세요. 직접 건설할 때는 R로 건물을 회전하고 빈 땅을 클릭해 배치합니다."),
            ("첫 출진",Glyph.Helmet,
                "부대 편성을 누르고 보병 4개 분대를 확인하세요. 나머지 2개 분대는 기지에 남겨 두세요.",
                "작전 지도에서 첫 호위 임무를 확인하고 출발하세요. 전투에서는 보급차 앞쪽에 보병을 배치해 적을 막으세요.",
                "다음 임무는 풍차 초소 점령입니다. 깃발을 확보하려면 일반 보병이 필요합니다. 두 임무를 마치면 군수공장을 지어 전차를 생산하세요."),
            ("배치와 전투",Glyph.Army,
                "도착하면 부대 카드를 배치 칸에 끌어 놓고 명령을 정하세요. 배치한 부대를 우클릭하면 예비대로 돌아갑니다. Ctrl+Z로 배치를 되돌릴 수 있습니다.",
                "전투 시작을 누르면 부대가 자동으로 싸웁니다. 철수를 명령해도 5초 동안은 피해를 입으니 늦기 전에 결정하세요.",
                "실전에서 파괴된 부대는 영구 소실됩니다. 생존자는 귀환 후 무료로 정비됩니다. 보병과 자금이 부족하면 기지에서 후방 지원을 요청하세요."),
            ("행군 경로",Glyph.Route,
                "첫 두 임무를 마치면 작전 지도에서 임무 게시판을 열어 의뢰를 고르거나 국가 작전에서 공격할 거점을 선택하세요.",
                "경유지 추가를 누르고 순서대로 최대 3곳을 지정하세요. 최단 경로와 안전 우선 경로의 소요 시간을 비교한 뒤 출발하세요.",
                "행군 중 순찰대를 만나면 교전하거나 우회하거나 회군할 수 있습니다. 안개 속에서도 지형과 거점은 보이지만 적의 위치는 알 수 없습니다."),
            ("시야와 사격",Glyph.Jet,
                "전략 지도와 미니맵에서 아군 기지, 거점, 부대가 주변을 밝힙니다. 항공기를 편성하거나 레이더 기지를 점령해 시야를 넓히세요.",
                "지상 부대가 언덕에 오르면 시야가 80에서 120으로 늘어납니다. 언덕 너머는 보이지 않으니 항공기나 측면의 아군으로 정찰하세요.",
                "언덕이 사선을 막으면 직사 공격을 할 수 없습니다. 같은 전투의 아군이나 레이더가 적을 보고 있으면 자주포와 박격포는 언덕 너머로 쏠 수 있습니다."),
            ("숲속 매복",Glyph.Eagle,
                "양측 지상 부대는 숲에 숨으면 자동으로 매복합니다. 초록색 고리를 확인하세요. 고수 명령을 내리면 자리를 지킵니다.",
                "적이 거리 40 이내로 접근하고 무기 사거리 안에 들어오면 첫 공격이 2배의 피해를 줍니다. 적의 매복도 같은 규칙을 따릅니다.",
                "사격하면 마지막 발사 후 5초 동안 숲의 은폐 효과가 사라집니다. 기습 뒤에는 5초간 사격을 멈추고 적이 여전히 가까우면 일반 사격을 합니다."),
            ("국가와 시즌",Glyph.Time,
                "같은 국가의 동료와 최대 8명까지 길드를 만들 수 있습니다. 병력 메뉴에서 수비대를 지정하세요. 수비대는 원정에 참여할 수 없습니다.",
                "기지전에 참여하면 접속하지 않은 동안에도 습격으로 수비대를 잃을 수 있습니다. 방어 모의전으로 손실 없이 배치를 시험하세요.",
                "마지막 구간에는 거점 보유 시간으로 국가 순위가 결정됩니다. 새 시즌에는 기지와 자금, 병력이 초기화되지만 기록, 설계도, 저장한 진형은 유지됩니다.")
        };

        internal void ShowFirstGuide()
        {
            walking=PlayerPrefs.GetInt(BunkoonSteam.Key(GuideKey),0)==0;
        }

        void OpenGuide()
        {
            int topic=C==null?0:current>=2?3:tab==Tab.Dispatch?2:current==1?4:
                tab is Tab.Guild or Tab.Players or Tab.Ranks or Tab.Board?7:1;
            GoToGuidePage(topic);
        }

        void GoToGuidePage(int index)
        {
            // A pointer press must never carry a placement or order across the overlay.
            button=null;
            pressed=dragging=false;
            dragUnit=-1;
            editing=0;
            guidePage=index;
        }

        void CloseGuide()=>GoToGuidePage(-1);

        void DrawGuide()
        {
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x010817,.82f));
            float x=(ui.W-1312)*.5f,y=(ui.H-778)*.5f;
            Plate(R(x,y,1312,778),4);
            ui.Panel(R(x+39,y+23,64,63),Skin.Book);
            Text(R(x+120,y+17,610,70),"전쟁 모드 가이드",36,White,true);
            Btn(R(x+750,y+25,290,57),walking?"실습 계속":"실습 시작",StartWalk,1,21);
            Btn(R(x+1055,y+25,220,57),"닫기",CloseGuide,0,21);
            int count=GuideTopics.Length;
            float step=1240f/count;
            for(int i=0;i<count;i++)
            {
                int index=i;
                ui.Fill(R(x+36+i*step,y+101,step-5,5),i==guidePage?Amber:i<guidePage?Aqua:Hex(0x294568));
                Btn(R(x+36,y+126+i*77,316,68),GuideTopics[i].title,()=>GoToGuidePage(index),
                    i==guidePage?1:0,22,i==guidePage?Aqua:Steel);
            }

            var topic=GuideTopics[guidePage];
            Icon(topic.icon,R(x+389,y+121,70,64));
            Text(R(x+476,y+118,663,70),topic.title,34,Amber,true);
            Text(R(x+1146,y+118,126,70),$"{guidePage+1} / {count}",23,Mint);
            void Step(int n,string line)
            {
                float top=y+198+(n-1)*139;
                ui.Fill(R(x+391,top,879,2),Hex(0x294568));
                Text(R(x+390,top+14,65,109),n.ToString("00"),27,Aqua);
                Text(R(x+475,top+7,790,124),line,22,White,true,true);
            }
            Step(1,topic.first);
            Step(2,topic.second);
            Step(3,topic.third);
            Text(R(x+388,y+615,888,44),game==null?"가이드 버튼이나 F1로 다시 열 수 있습니다.":
                "가이드를 읽는 동안에도 전선의 시간은 흐릅니다.",20,game==null?Steel:Amber,true);
            bool last=guidePage==count-1;
            Btn(R(x+389,y+668,312,65),"이전 단계",guidePage>0?()=>GoToGuidePage(guidePage-1):null);
            Btn(R(x+720,y+668,551,65),last?"닫기":"다음",
                last?CloseGuide:()=>GoToGuidePage(guidePage+1),2,25);
        }
    }
}
