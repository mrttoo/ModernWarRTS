using UnityEngine;
using static Coast.Hud;
using static Coast.BunkoonSteam;

namespace Coast
{
    public sealed partial class CoastGame
    {
        bool storyFromStore;
        void OpenStories(bool fromStore)
        {
            storyFromStore=fromStore;
            Refresh();
            OpenFront(Front.Chapters);
        }
        Rect StoryKey=>R(StrategyKey.x,PanelY+810,ShowStore?288:523,65);
        Rect StoreKey=>R(StrategyKey.x+299,PanelY+810,224,65);
        Rect StoryNextPage=>R(Left+929,PanelY+791,94,68);
        Rect StoryPrevPage=>R(Left+579,PanelY+791,94,68);
        Rect PackKey(int index)=>R(Left+1160,PanelY+178+index*124,335,68);
        Rect ChapterKey(int index)=>R(Left+51,PanelY+184+index*49,1498,46);

        void ChapterRecords()
        {
            var first=ChapterKey(0);
            float x=first.x,y=first.y-56;
            const float timesLeft=724,step=76;
            ui.Fill(R(x,y,first.width,52),Hex(0x081832,.96f));
            ui.Label(R(x+20,y,303,52),GameText.T("작전 선택"),20,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+326,y,142,52),GameText.T("임무 목표"),18,Grey);
            ui.Label(R(x+470,y,126,52),GameText.T("상태"),18,Grey);
            ui.Label(R(x+597,y,126,52),GameText.T("최고 클리어 난이도"),18,Amber,TextAnchor.MiddleCenter,true);
            ui.Label(R(x+timesLeft,y,step*StrategyMatch.MaxDifficulty,25),GameText.T("난이도별 최단 시간"),17,Aqua);
            for(int level=1;level<=StrategyMatch.MaxDifficulty;level++)
                ui.Label(R(x+timesLeft+(level-1)*step,y+23,step,27),level.ToString(),18,White);

            for(int i=0;i<StoryBook.PerPage;i++)
            {
                int n=storyPage*StoryBook.PerPage+i+1;
                Rect r=ChapterKey(i);
                bool open=CanPlay(n),cleared=n<=Progress.storyCleared;
                bool resume=open&&HasBattle(n);
                bool recent=open&&n==Progress.storyActiveMission;
                int best=Progress.BestStoryLevel(n);
                ui.Button(r,"",open?()=>OpenChapter(n):null,open?resume||recent?Skin.Active:Skin.Card:Skin.Dark);
                ui.Panel(R(x+12,r.y+6,31,34),cleared?Skin.Crest:Skin.Shield,open?White:Grey);
                ui.Label(R(x+46,r.y,40,r.height),n.ToString("000"),18,open?Amber:Grey);
                ui.Label(R(x+93,r.y,230,r.height),StoryBook.Title(n),21,open?White:Grey,TextAnchor.MiddleLeft);
                ui.Label(R(x+326,r.y,142,r.height),Text("goal_"+GoalKey(missions[n-1])),17,open?White:Grey);
                string status=resume?GameText.T("전투 이어하기"):
                    cleared&&open?GameText.F($"추천 {Progress.SuggestedStoryLevel(n)}단계"):
                    cleared?GameText.T("완료"):open?Text("deploy"):!StoryBook.Entitled(n)?"DLC":"—";
                ui.Label(R(x+470,r.y,126,r.height),status,17,resume?Amber:open?Aqua:Grey);
                ui.Label(R(x+597,r.y,126,r.height),best>0?best.ToString():"—",21,best>0?Amber:Grey);
                ui.Fill(R(x+timesLeft-2,r.y+6,1,r.height-12),Hex(0x5682A2));
                for(int level=1;level<=StrategyMatch.MaxDifficulty;level++)
                {
                    int ticks=Progress.StoryTime(n,level);
                    float left=x+timesLeft+(level-1)*step;
                    if(ticks>0)ui.Fill(R(left+2,r.y+6,step-4,r.height-12),Hex(0x06263B,.86f));
                    ui.Label(R(left+2,r.y,step-4,r.height),BestClock(ticks),17,ticks>0?Aqua:Hex(0x7893AE));
                }
            }
        }
        static readonly string[] sheets={"CommanderGear","ArcticGear","HanDoyun","IronCitadel","VanguardHeadquarters"};
        readonly Texture2D[] artwork=new Texture2D[5];
        void Badge(Pack pack,int index,Rect r)
        {
            int id=(int)pack;
            var image=artwork[id]??=Resources.Load<Texture2D>((pack==Pack.Story?"":"Steam/")+sheets[id]);
            int cols=id<2?2:3;
            ui.Photo(r,image,1,pack==Pack.Story?null:new Rect((index%cols)/(float)cols,.5f-.5f*(index/cols),1f/cols,.5f));
        }
        void SteamMenu()
        {
            bool story=front==Front.Chapters;
            float x=Left,y=PanelY;
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x041329,.94f));
            ui.Panel(Mid(x+114,y+76,80,80),Skin.Crest);
            ui.Label(R(x+175,y+28,975,58),story?Text("story")+"   /   "+StoryBook.Sector(storyPage):Text("store"),40,White,TextAnchor.MiddleLeft);
            string storeStatus=Text(Connected?"steam_connected":"steam_required");
#if UNITY_EDITOR
            if(PreviewAllSkins)storeStatus="에디터 테스트 · 모든 DLC 스킨 해금";
#endif
            ui.Label(R(x+177,y+84,1050,41),story?string.Format(Text("story_progress"),Progress.storyCleared,StoryBook.Total)+(FullStoryAccess?"":"      ·      "+Text("story_free")):storeStatus,19,Connected?Aqua:Amber,TextAnchor.MiddleLeft,true);
            ui.Button(R(x+1300,y+43,217,69),story&&storyFromStore?"‹   DLC":"‹   Bunkoon",Back,Skin.Card,24);
            if(story)
            {
                ChapterRecords();
                ui.Button(R(x+84,y+791,323,68),Text("story_current"),ScanChapters,Skin.Cobalt,20);
                void Page(Rect r,string label,int delta)
                {
                    bool enabled=delta<0?storyPage>0:storyPage<StoryBook.Pages-1;
                    ui.Button(r,label,enabled?()=>ChangeStoryPage(delta):null,enabled?Skin.Card:Skin.Dark,32,enabled?White:Grey);
                }
                Page(R(x+469,y+791,94,68),"‹‹",-5);
                Page(StoryPrevPage,"‹",-1);
                ui.Label(R(x+682,y+791,238,68),(storyPage+1)+"  /  "+StoryBook.Pages,31,Amber);
                Page(StoryNextPage,"›",1);
                Page(R(x+1039,y+791,94,68),"››",5);
                if(!FullStoryAccess)
                {
                    if(Connected)ui.Button(R(x+1174,y+791,342,68),Text("buy"),()=>OpenStore(Pack.Story),Skin.Gold,19);
                    else ui.Label(R(x+1166,y+775,352,104),Text("story_locked"),17,Amber,TextAnchor.MiddleCenter,true);
                }
                return;
            }
            for(int i=0;i<5;i++)
            {
                Pack p=(Pack)i;
                float top=y+151+i*124;
                bool available=CanUsePack(p),active=Equipped(p);
                ui.Panel(R(x+78,top,1444,116),active?Skin.Active:Skin.Panel);
                if(i<2)
                {
                    Badge(p,0,R(x+97,top+13,90,90));
                    Badge(p,2,R(x+177,top+13,90,90));
                    Badge(p,1,R(x+255,top+13,90,90));
                }
                else if(i==2)
                {
                    Badge(p,0,R(x+100,top+7,102,102));
                    ui.Label(R(x+207,top+22,140,72),Progress.storyCleared+" / "+StoryBook.Total,29,Amber);
                }
                else for(int j=0;j<5;j++)Badge(p,j,R(x+87+j*54,top+35-j*3,45+j*4,45+j*4));
                ui.Label(R(x+369,top+9,738,44),Name(p),27,White,TextAnchor.MiddleLeft);
                ui.Label(R(x+371,top+52,746,55),Name(p,true),18,active?White:Grey,TextAnchor.MiddleLeft,true);
                bool usable=Connected||available||p==Pack.Story;
                string action=p==Pack.Story?Text("story_play"):!available?Text("buy"):active?Text("remove_skin"):Text("equip");
                ui.Button(PackKey(i),action,usable?()=>UsePack(p):null,!usable?Skin.Dark:!available&&p!=Pack.Story?Skin.Card:active?Skin.Panel:Skin.Gold,20,usable?null:Grey);
                if(active||Owns(p))ui.Label(R(x+1163,top+1,327,27),Text(active?"equipped":"owned"),15,active?Navy:Aqua);
            }
            ui.Button(R(x+1105,y+788,411,69),Text("restore"),Refresh,Skin.Cobalt,22);
            ui.Label(R(x+88,y+790,979,69),Text("cosmetic_only"),19,Grey,TextAnchor.MiddleLeft,true);
        }
        void UsePack(Pack p)
        {
            if(p==Pack.Story){OpenStories(true);return;}
            Refresh();
            if(!CanUsePack(p)){OpenStore(p);return;}
            if(!Toggle(p))Notice(GameText.T("스킨 설정을 저장할 수 없습니다."));
        }
        // Level 5 is an appearance for a fully restored T4 post, never a combat upgrade.
        static int PostArt(StrategyBase site)=>site.tier==4&&site.HP==site.MaxHP?4:site.tier-1;
        void PostBadge(StrategyBase site,Rect tag)
        {
            int style=PostStyle(strategy,site);
            if(style==0)return;
            int index=PostArt(site);
            float size=Mathf.Clamp(tag.height*1.15f,31,61);
            Badge((Pack)style,index,R(tag.x-size,tag.center.y-size*.5f,size,size));
        }
    }
}
