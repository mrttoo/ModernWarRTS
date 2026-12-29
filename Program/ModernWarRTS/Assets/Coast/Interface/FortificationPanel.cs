using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        static string CoverName(Fortification type)=>type switch
        {
            Fortification.Bunker=>GameText.T("벙커"),
            Fortification.Trench=>GameText.T("참호"),
            Fortification.Crater=>GameText.T("포탄 구덩이"),
            _=>GameText.T("평지")
        };

        void Fortify(Fortification type)
        {
            if(!CanCommand)return;
            int count=0;
            foreach(var u in pickedUnits)
            {
                if(!strategy.CanBuild(u,type))continue;
                if(RemotePlayer)lan.Fortify(u,type);
                else if(!strategy.BuildCover(u,type))continue;
                count++;
            }
            if(count==0){Notice(GameText.T("빈 평지에 보병을 정지시켜 주세요."));return;}
            CancelGesture();
            sound.Beacon(false);
            OrderRadio("Received");
            Notice(GameText.F($"{CoverName(type)} 건설   ·   {count}개 분대   ·   ")+(ordersOnly?GameText.T("전투를 시작하면 작업합니다."):GameText.T("이동 또는 정지 [S]로 취소")));
        }

        void FortificationPanel()
        {
            var u=squad;
            bool single=pickedUnits.Count==1;
            void Key(Rect rect,Fortification type)
            {
                bool allowed=pickedUnits.Exists(v=>strategy.CanBuild(v,type));
                int seconds=StrategyMatch.BuildTicks(type)/Battle.Hz;
                bool active=single&&u.building==type;
                bool built=single&&u.tile.fort==type;
                string info=active?GameText.T("공사 중"):built?GameText.T("완료"):seconds+GameText.T("초");
                ui.Button(rect,CoverName(type)+"  "+info,allowed?()=>Fortify(type):null,
                    active?Skin.Gold:allowed?Skin.Cobalt:Skin.Dark,18,active?Navy:allowed?White:built?Aqua:Grey);
            }
            Key(RefillKey,Fortification.Trench);
            Key(EnterBaseKey,Fortification.Bunker);
            float x=OrdersX+17;
            if(single&&u.building!=Fortification.None)
            {
                int left=Max(0,u.finishBuild-strategy.Ticks);
                ui.Label(R(x,325,343,31),GameText.F($"{CoverName(u.building)} 건설  ·  {left/(float)Battle.Hz:0.0}초 남음  ·  S 취소"),17,Amber);
                ui.Fill(R(x,356,343,6),Navy);
                ui.Fill(R(x,356,343*(1-left/(float)StrategyMatch.BuildTicks(u.building)),6),Amber);
                return;
            }
            if(single&&u.Sheltered&&u.tile.FortHP>0)
            {
                var t=u.tile;
                float fraction=t.FortHP/(float)t.FortMaxHP;
                var color=fraction<=.35f?Salmon:fraction<1?Amber:Aqua;
                ui.Label(R(x,325,343,31),GameText.F($"{CoverName(t.fort)}  ·  내구도 {t.FortHP}/{t.FortMaxHP}  ·  회피 {t.CoverPercent}%"),17,color);
                ui.Fill(R(x,356,343,6),Navy);
                ui.Fill(R(x,356,343*fraction,6),color);
                return;
            }
            string hint=single&&!u.tile.Buildable?GameText.T("기지와 도로를 제외한 평지에서 건설"):
                single&&u.next!=null?GameText.T("보병을 정지시킨 뒤 건설하세요."):
                single&&u.Sheltered?GameText.F($"{CoverName(u.tile.fort)} 엄폐   ·   피격 회피 {u.tile.CoverPercent}%"):
                GameText.T("보병 회피율   ·   참호 40%   벙커 60%");
            ui.Label(R(x,326,343,43),hint,17,single&&u.Sheltered?Aqua:Grey);
        }
    }
}
