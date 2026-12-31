using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        enum Front { None, Title, Survival, Training, Store, Chapters }
        Front front;
        Texture2D titleLogo;
        float openedAt;
        bool suggestCampaign;
        float Left=>(ui.W-1600)*.5f;
        float Age=>view.Clock-openedAt;

        void OpenFront(Front screen)
        {
            CancelGesture();
            if(audioOpen)CloseAudio();
            languageOpen=false;
            front=screen;
            suggestCampaign=screen==Front.Title&&(testing||(PlayerPrefs.GetInt(BunkoonSteam.Key(LessonKey),0)&1)==0);
            if(screen==Front.Chapters)ScanChapters();
            quitPrompt=false;
            toast=null;
            accumulator=0;
            openedAt=view.Clock;
            view.ShowFront(true,1);
            sound.Plan(6);
        }
        bool audioOpen;
        int volumeDrag=-1;
        Rect TitleAudioKey=>R(ui.W-371,22,206,53);
        Rect PauseAudioKey=>strategy.Survival?Mid(ui.W*.5f-329,ui.H*.5f-242,162,49):
            Mid(ui.W*.5f-495,ui.H*.5f-378,242,48);
        int MasterRow=>sound.volumeBuses.Length;
        Rect VolumeTrack(int i)=>Mid(ui.W*.5f-3,ui.H*.5f+(i==MasterRow?-194:-95+i*89),362,54);
        Rect MuteKey(int i)=>Mid(ui.W*.5f+332,VolumeTrack(i).center.y,126,51);
        Rect AudioResetKey=>Mid(ui.W*.5f-236,ui.H*.5f+282,288,66);
        Rect AudioCloseKey=>Mid(ui.W*.5f+236,ui.H*.5f+282,288,66);
        void OpenAudio()
        {
            CancelGesture();
            toast=null;
            audioOpen=true;
        }
        void CloseAudio()
        {
            if(volumeDrag>=0)FinishVolume(false);
            sound.StopPreview();
            audioOpen=false;
        }
        void DragVolume(float x)
        {
            var track=VolumeTrack(volumeDrag);
            int percent=RoundToInt(100*InverseLerp(track.x,track.xMax,x));
            if(volumeDrag==MasterRow)
            {
                if(percent!=sound.MasterPercent)sound.SetMaster(percent,sound.MasterMuted);
                return;
            }
            var bus=sound.volumeBuses[volumeDrag];
            if(percent!=bus.Percent)bus.Set(percent);
        }
        void FinishVolume(bool preview)
        {
            var bus=volumeDrag==MasterRow?sound.uiVolume:sound.volumeBuses[volumeDrag];
            volumeDrag=-1;
            pressed=dragging=false;
            button=null;
            SaveAudio();
            if(preview)sound.PreviewVolume(bus);
        }
        void ToggleVolume(StageAudio.VolumeBus bus)
        {
            bus.Set(bus.Percent>0?0:bus.Restore);
            SaveAudio();
            sound.PreviewVolume(bus);
        }
        void ToggleMasterMute()
        {
            sound.SetMaster(sound.MasterPercent,!sound.MasterMuted);
            SaveAudio();
            if(!sound.MasterMuted)sound.PreviewVolume(sound.uiVolume);
        }
        void ResetVolumes()
        {
            sound.StopPreview();
            sound.SetMaster(100,false);
            foreach(var bus in sound.volumeBuses)bus.Set(100);
            SaveAudio();
            sound.SelectCard();
        }
        void AudioPanel()
        {
            ui.Block();
            float cx=ui.W*.5f,cy=ui.H*.5f;
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x000914,.78f));
            ui.Panel(Mid(cx,cy,876,708),Skin.Panel);
            ui.Panel(Mid(cx-357,cy-289,57,61),Skin.Crest);
            ui.Label(Mid(cx-159,cy-290,308,65),GameText.T("소리 설정"),36,White,TextAnchor.MiddleLeft);
            ui.Label(Mid(cx+190,cy-288,383,42),GameText.T("변경 사항은 자동 저장됩니다."),18,Grey,TextAnchor.MiddleRight);
            ui.Panel(Mid(cx,cy-194,822,94),Skin.Dark);
            void Row(int i,string name,int percent,bool muted,System.Action toggle)
            {
                bool master=i==MasterRow;
                var track=VolumeTrack(i);
                float y=track.center.y,fill=track.width*percent*.01f;
                bool held=volumeDrag==i;
                var ink=muted?Grey:master||held?Amber:Aqua;
                ui.Label(Mid(cx-295,y,190,56),name,24,muted?Grey:master?Amber:White,TextAnchor.MiddleLeft);
                ui.Fill(R(track.x,y-6,track.width,12),Hex(0x071731));
                if(fill>0)ui.Fill(R(track.x,y-5,fill,10),ink);
                for(int j=0;j<=10;j++)
                    ui.Fill(Mid(track.x+j*track.width/10,y+16,2,j%5==0?9:5),Hex(0x7191AF));
                float knob=track.x+fill;
                if(held||track.Contains(ui.pointer))ui.Panel(Mid(knob,y,44,44),Skin.Halo,ink);
                Disc(knob,y,35,Navy);
                Disc(knob,y,29,ink);
                Disc(knob,y,13,Navy);
                ui.Label(Mid(cx+230,y,76,53),percent+"%",22,ink);
                string action=master?(muted?GameText.T("음소거 해제"):GameText.T("전체 음소거")):
                    muted?GameText.T("소리 켜기"):GameText.T("음소거");
                ui.Button(MuteKey(i),action,toggle,muted?Skin.Active:Skin.Card,18);
            }
            Row(MasterRow,GameText.T("전체 볼륨"),sound.MasterPercent,sound.MasterMuted,ToggleMasterMute);
            for(int i=0;i<sound.volumeBuses.Length;i++)
            {
                var bus=sound.volumeBuses[i];
                string name=i switch
                {
                    0=>GameText.T("전투 효과음"),1=>GameText.T("배경음악"),
                    2=>GameText.T("음성 안내"),_=>GameText.T("UI 효과음")
                };
                Row(i,name,bus.Percent,bus.Percent==0,()=>ToggleVolume(bus));
            }
            ui.Fill(R(cx-390,cy+223,780,2),Hex(0x467097));
            ui.Button(AudioResetKey,GameText.T("기본값 복원"),ResetVolumes,Skin.Card,23);
            ui.Button(AudioCloseKey,GameText.T("닫기"),CloseAudio,Skin.Gold,25,Navy);
        }
        void QuitGame()
        {
            if(!Application.isEditor)Application.Quit();
            else {quitPrompt=false;Notice(GameText.T("에디터의 재생을 종료하세요."));}
        }

        Rect StrategyKey=>R(Left+103,PanelY+578,523,101);
        Rect SurvivalKey=>R(StrategyKey.x,PanelY+696,256,95);
        Rect TrainingKey=>R(StrategyKey.x+267,PanelY+696,256,95);
        void Title()
        {
            float y=PanelY,cx=Left+365,t=Age;
            ui.Panel(R(0,0,Left+924,ui.H),Skin.Fade,Hex(0x031638,.86f));
            ui.Button(TitleAudioKey,GameText.T("소리 설정"),OpenAudio,Skin.Panel,20,Aqua);
            ui.Button(R(ui.W-155,22,132,53),GameText.T("종료"),()=>quitPrompt=true,Skin.Dark,20);
            titleLogo??=Resources.Load<Texture2D>("Bunkoon");
            float width=657*(1+.045f*Bounce(t));
            float center=y+290-46*(1-Ease(t/.54f));
            float height=width*titleLogo.height/titleLogo.width;
            ui.Photo(Mid(cx,center,width,height),titleLogo);
            Shine(cx-.271f*width,center-.21f*height,52*Pow(Max(0,Sin(2.8f*t)),4));
            Shine(cx+.32f*width,center-.25f*height,59*Pow(Max(0,Sin(2.8f*t+2.1f)),4));
            var play=StrategyKey;
            ui.Button(play,"",OpenCampaign,Skin.Gold);
            Facets(play,.24f);
            ui.Label(Mid(cx-20,play.center.y-3,395,78),GameText.T("캠페인"),48,Navy);
            ui.Panel(Mid(cx+170+Sin(t*5)*6,play.center.y,63,49),Skin.Arrow,Navy);
            float sweep=Repeat(t*.44f,1);
            if(sweep<.53f)Shine(play.x+23+895*sweep,play.y+8,98*Sin(sweep*5.92f));
            void Mode(Rect r,string label,string hint,Skin skin,bool training)
            {
                ui.Button(r,"",()=>OpenSurvivalLobby(training),skin);
                Facets(r,.15f);
                ui.Label(R(r.x,r.y+12,r.width,39),label,30);
                ui.Label(R(r.x,r.y+55,r.width,25),hint,16,White);
            }
            Mode(SurvivalKey,GameText.T("서바이벌"),GameText.T("멀티플레이  ·  2~4인"),Skin.Red,false);
            ui.Button(StoryKey,BunkoonSteam.Text("story_play"),()=>OpenStories(false),Skin.Cobalt,24,White);
            if(BunkoonSteam.ShowStore)ui.Button(StoreKey,BunkoonSteam.Text("store"),()=>OpenFront(Front.Store),Skin.Panel,25,Aqua);
            Mode(TrainingKey,GameText.T("훈련"),GameText.T("나  +  봇 3명"),Skin.Cobalt,true);
            if(suggestCampaign&&!languageOpen&&t>.55f)
                TapHint(new Vector2(play.xMax-67,play.center.y+16),t);
            LanguageMenu();
        }
        void Disc(float x,float y,float d,Color color)=>ui.Panel(Mid(x,y,d,d),Skin.Disc,color);

        void QuitDialog()
        {
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x000914,.55f));
            var r=Mid(ui.W*.5f,ui.H*.5f,690,310);
            ui.Panel(r);
            ui.Label(R(r.x+40,r.y+30,610,130),GameText.T("게임을 종료할까요?"),35);
            ui.Button(R(r.x+35,r.y+185,300,84),GameText.T("취소"),Back);
            ui.Button(R(r.x+355,r.y+185,300,84),GameText.T("종료"),QuitGame,Skin.Gold,28);
        }
    }
}
