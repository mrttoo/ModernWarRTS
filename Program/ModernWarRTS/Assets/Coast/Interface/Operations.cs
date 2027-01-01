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
        // The input loop visits the buses, reduction and master in that order.
        int PreviewReductionRow=>sound.volumeBuses.Length;
        int MasterRow=>PreviewReductionRow+1;
        Rect VolumeTrack(int i)
        {
            bool video=i==PreviewReductionRow||i!=MasterRow&&sound.volumeBuses[i]==sound.previewVolume;
            float y=video?(i==PreviewReductionRow?296:232):(i==MasterRow?-213:-104+i*89);
            return Mid(ui.W*.5f+(video?349:-376),ui.H*.5f+y,226,56);
        }
        Rect MuteKey(int i)
        {
            var p=VolumeTrack(i).center;
            return Mid(p.x+266,p.y,122,51);
        }
        Rect AudioResetKey=>Mid(ui.W*.5f-538,ui.H*.5f+303,290,70);
        Rect AudioCloseKey=>Mid(ui.W*.5f-194,ui.H*.5f+303,290,70);
        void OpenAudio()
        {
            CancelGesture();
            StopModePreview();
            LoadFilmRange();
            toast=null;
            audioOpen=true;
        }
        void CloseAudio()
        {
            if(volumeDrag>=0)FinishVolume(false);
            StopModePreview();
            sound.StopPreview();
            audioOpen=false;
        }
        void DragVolume(float x)
        {
            var track=VolumeTrack(volumeDrag);
            int percent=RoundToInt(100*InverseLerp(track.x,track.xMax,x));
            if(volumeDrag==PreviewReductionRow)
            {
                sound.SetPreviewMusicReduction(percent);
                return;
            }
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
            int row=volumeDrag;
            volumeDrag=-1;
            pressed=dragging=false;
            button=null;
            SaveAudio();
            if(preview&&row!=PreviewReductionRow)
                sound.PreviewVolume(row==MasterRow?sound.uiVolume:sound.volumeBuses[row]);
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
        void ResetPreviewReduction()
        {
            sound.SetPreviewMusicReduction(StageAudio.DefaultPreviewMusicReduction);
            SaveAudio();
        }
        void ResetVolumes()
        {
            sound.StopPreview();
            sound.SetMaster(100,false);
            foreach(var bus in sound.volumeBuses)bus.Set(100);
            sound.SetPreviewMusicReduction(StageAudio.DefaultPreviewMusicReduction);
            SaveAudio();
            sound.SelectCard();
        }
        void AudioPanel()
        {
            ui.Block();
            float cx=ui.W*.5f,cy=ui.H*.5f;
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x000914,.78f));
            ui.Panel(Mid(cx,cy,1480,814),Skin.Panel);
            ui.Panel(Mid(cx-651,cy-324,64,69),Skin.Crest);
            ui.Label(Mid(cx-361,cy-341,468,60),GameText.T("소리 설정"),36,White,TextAnchor.MiddleLeft);
            ui.Label(Mid(cx-326,cy-297,538,36),GameText.T("변경 사항은 자동 저장됩니다."),18,Grey,TextAnchor.MiddleLeft);
            ui.Panel(Mid(cx-366,cy-213,680,104),Skin.Dark);
            ui.Fill(R(cx-682,cy+230,634,2),Hex(0x497096));

            ui.Panel(Mid(cx+357,cy,698,754),Skin.Dark);
            SettingsFilm();
            ui.Fill(R(cx+37,cy+197,640,2),Hex(0x3D6384));
            string hint=sound.previewVolume.Percent==0?GameText.T("영상 음소거 중에는 배경음악 유지"):
                GameText.F($"재생 중 배경음악은 평소의 {100-sound.PreviewMusicReduction}%");
            ui.Label(Mid(cx+357,cy+344,640,36),hint,18,Grey);
            void Row(int i,string name,int percent,bool muted,System.Action toggle)
            {
                bool master=i==MasterRow;
                var track=VolumeTrack(i);
                float y=track.center.y,fill=track.width*percent*.01f;
                bool held=volumeDrag==i;
                var ink=muted?Grey:master||held?Amber:Aqua;
                ui.Label(Mid(track.x-112,y,164,42),name,22,muted?Grey:master?Amber:White,TextAnchor.MiddleLeft);
                ui.Fill(R(track.x,y-6,track.width,12),Hex(0x071731));
                if(fill>0)ui.Fill(R(track.x,y-5,fill,10),ink);
                for(int j=0;j<=10;j++)
                    ui.Fill(Mid(track.x+j*track.width/10,y+16,2,j%5==0?9:5),Hex(0x7191AF));
                float knob=track.x+fill;
                if(held||track.Contains(ui.pointer))ui.Panel(Mid(knob,y,44,44),Skin.Halo,ink);
                Disc(knob,y,35,Navy);
                Disc(knob,y,29,ink);
                Disc(knob,y,13,Navy);
                ui.Label(Mid(track.xMax+55,y,72,48),percent+"%",21,ink);
                string action=i==PreviewReductionRow?GameText.T("기본값"):
                    master?(muted?GameText.T("음소거 해제"):GameText.T("전체 음소거")):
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
                    2=>GameText.T("음성 안내"),3=>GameText.T("UI 효과음"),
                    _=>GameText.T("영상 효과음")
                };
                Row(i,name,bus.Percent,bus.Percent==0,()=>ToggleVolume(bus));
            }
            Row(PreviewReductionRow,GameText.T("배경음악 감소량"),sound.PreviewMusicReduction,false,ResetPreviewReduction);
            ui.Button(AudioResetKey,GameText.T("기본값 복원"),ResetVolumes,Skin.Card,23);
            ui.Button(AudioCloseKey,GameText.T("닫기"),CloseAudio,Skin.Gold,25,Navy);
        }
        void QuitGame()
        {
            if(!Application.isEditor)Application.Quit();
            else {quitPrompt=false;Notice(GameText.T("에디터의 재생을 종료하세요."));}
        }

        // Keep the five play actions in the same places with or without the Steam store.
        float TitleCenter=>Left+365;
        Rect StrategyKey=>Mid(TitleCenter,PanelY+609,620,98);
        Rect ModeKey(int col,int row)
        {
            const float gap=16,height=93;
            var play=StrategyKey;
            float width=(play.width-gap)*.5f;
            return R(play.x+col*(width+gap),play.yMax+gap+row*(height+gap),width,height);
        }
        Rect StoryKey=>ModeKey(0,0);
        Rect WarKey=>ModeKey(1,0);
        Rect TrainingKey=>ModeKey(0,1);
        Rect SurvivalKey=>ModeKey(1,1);

        void TitleOption(Rect r,string label,System.Action open,Color ink,Skin skin=Skin.Panel)
        {
            r=ui.ButtonFace(r,open,skin);
            ui.Label(Mid(r.center.x,r.center.y-1,r.width-20,38),label,20,ink);
        }

        void TitleMode(Rect r,string label,string hint,Skin skin,Skin icon,System.Action open)
        {
            r=ui.ButtonFace(r,open,skin);
            Facets(r,.12f);
            float x=r.x+46,y=r.center.y;
            if(icon==Skin.Aim)
            {
                Disc(x,y,50,Navy);
                Disc(x,y,37,Hex(0xDE4337));
                Disc(x,y,27,Navy);
                ui.Panel(Mid(x,y,57,57),icon);
            }
            else if(icon==Skin.Skull)
            {
                ui.Panel(Mid(x,y,66,44),Skin.Wings);
                Disc(x,y,48,Hex(0x43162C));
                ui.Panel(Mid(x,y,40,40),icon);
            }
            else ui.Panel(Mid(x,y,58,58),icon);
            ui.Label(R(r.x+84,r.y+11,r.width-101,39),label,28,White,TextAnchor.MiddleLeft);
            ui.Label(R(r.x+84,r.y+51,r.width-101,28),hint,17,skin==Skin.Red?Hex(0xFFE2BA):Aqua,TextAnchor.MiddleLeft);
        }

        void Title()
        {
            float y=PanelY,cx=TitleCenter,t=Age;
            ui.Panel(R(0,0,Left+924,ui.H),Skin.Fade,Hex(0x031638,.86f));
            if(BunkoonSteam.ShowStore)TitleOption(StoreKey,BunkoonSteam.Text("store"),()=>OpenFront(Front.Store),Amber);
            TitleOption(TitleAudioKey,GameText.T("소리 설정"),OpenAudio,Aqua);
            TitleOption(R(ui.W-155,22,132,53),GameText.T("종료"),()=>quitPrompt=true,White,Skin.Dark);
            titleLogo??=Resources.Load<Texture2D>("Bunkoon");
            float width=657*(1+.045f*Bounce(t));
            float center=y+290-46*(1-Ease(t/.54f));
            float height=width*titleLogo.height/titleLogo.width;
            ui.Photo(Mid(cx,center,width,height),titleLogo);
            Shine(cx-.271f*width,center-.21f*height,52*Pow(Max(0,Sin(2.8f*t)),4));
            Shine(cx+.32f*width,center-.25f*height,59*Pow(Max(0,Sin(2.8f*t+2.1f)),4));
            var play=ui.ButtonFace(StrategyKey,OpenCampaign,Skin.Gold);
            Facets(play,.24f);
            ui.Panel(Mid(play.x+68,play.center.y+1,102,68),Skin.Wings,Navy);
            ui.Panel(Mid(play.x+68,play.center.y,98,62),Skin.Wings);
            ui.Panel(Mid(play.x+68,play.center.y,64,64),Skin.Medal);
            ui.Label(Mid(cx,play.center.y-3,play.width-250,77),ModeTitle(ModeFilm.Campaign),46,Navy);
            ui.Panel(Mid(play.xMax-68+Sin(t*5)*5,play.center.y,61,48),Skin.Arrow,Navy);
            float sweep=Repeat(t*.44f,1);
            if(sweep<.53f)Shine(play.x+23+(play.width-46)*sweep/.53f,play.y+8,98*Sin(sweep*5.92f));
            TitleMode(StoryKey,ModeTitle(ModeFilm.Story),GameText.T("세계대전"),Skin.Card,Skin.Book,()=>OpenStories(false));
            TitleMode(WarKey,ModeTitle(ModeFilm.War),GameText.T("국가전쟁  ·  용병단"),Skin.Cobalt,Skin.Crest,OpenWar);
            TitleMode(TrainingKey,ModeTitle(ModeFilm.Training),GameText.T("나  +  봇 3명"),Skin.Card,Skin.Aim,()=>OpenSurvivalLobby(true));
            TitleMode(SurvivalKey,ModeTitle(ModeFilm.Survival),GameText.T("멀티플레이  ·  2~4인"),Skin.Red,Skin.Skull,()=>OpenSurvivalLobby(false));
            TitlePreview();
            if(suggestCampaign&&!audioOpen&&!languageOpen&&hoveredMode==ModeFilm.None&&t>.55f)
                TapHint(new Vector2(play.xMax-68,play.center.y-7),t);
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
