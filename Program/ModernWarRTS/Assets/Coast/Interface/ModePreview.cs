using System.IO;
using UnityEngine;
using UnityEngine.Video;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        // Names also identify the packaged movie and its first-frame still.
        enum ModeFilm { None, Campaign, Story, War, Training, Survival }
        ModeFilm hoveredMode;
        ModeFilm settingsFilm=ModeFilm.Campaign;
        float hoverStarted;
        VideoPlayer previewPlayer;
        Texture2D previewStill;
        bool previewSuspended,previewActive,previewPaused,previewFailed;

        static string ModeTitle(ModeFilm mode)=>mode switch
        {
            ModeFilm.Campaign=>GameText.T("캠페인"),
            ModeFilm.Story=>BunkoonSteam.Text("story_play"),
            ModeFilm.War=>GameText.T("전쟁 모드"),
            ModeFilm.Training=>GameText.T("훈련"),
            ModeFilm.Survival=>GameText.T("서바이벌"),
            _=>null
        };

        static string ModeDescription(ModeFilm mode)=>mode switch
        {
            ModeFilm.Campaign=>GameText.T("육해공 부대를 지휘하고 보병으로 적 기지를 점령하세요."),
            ModeFilm.Story=>GameText.T("전우 구출과 거점 방어를 맡아 세계대전의 이야기를 이어가세요."),
            ModeFilm.War=>GameText.T("용병단을 키우고 같은 국가의 동료들과 함께 거점을 차지하세요."),
            ModeFilm.Training=>GameText.T("AI 지휘관 3명을 상대로 기지 점령과 부대 지휘를 연습하세요."),
            ModeFilm.Survival=>GameText.T("2~4인 대전에서 내 기지를 지키며 끝까지 살아남으세요."),
            _=>null
        };

        ModeFilm ModeUnderPointer()
        {
            if(quitPrompt||languageOpen||audioOpen||previewSuspended)return ModeFilm.None;
            var p=ui.pointer;
            if(StrategyKey.Contains(p))return ModeFilm.Campaign;
            if(StoryKey.Contains(p))return ModeFilm.Story;
            if(WarKey.Contains(p))return ModeFilm.War;
            if(TrainingKey.Contains(p))return ModeFilm.Training;
            if(SurvivalKey.Contains(p))return ModeFilm.Survival;
            return ModeFilm.None;
        }

        void StopModePreview()
        {
            ResetFilmPlayback();
            if(previewActive)
            {
                sound.SetModePreviewPlaying(false);
                if(previewPlayer)previewPlayer.Stop();
            }
            hoveredMode=ModeFilm.None;
            previewStill=null;
            previewActive=previewPaused=previewFailed=false;
        }

        void OnDisable()=>StopModePreview();

        void StartModePreview(ModeFilm mode)
        {
            if(!previewPlayer)
            {
                previewPlayer=gameObject.AddComponent<VideoPlayer>();
                previewPlayer.playOnAwake=false;
                previewPlayer.renderMode=VideoRenderMode.APIOnly;
                previewPlayer.source=VideoSource.Url;
                previewPlayer.audioOutputMode=VideoAudioOutputMode.AudioSource;
                previewPlayer.controlledAudioTrackCount=1;
                previewPlayer.EnableAudioTrack(0,true);
                previewPlayer.SetTargetAudioSource(0,sound.ModePreviewSource);
                previewPlayer.timeUpdateMode=VideoTimeUpdateMode.UnscaledGameTime;
                previewPlayer.isLooping=true;
                previewPlayer.waitForFirstFrame=true;
                previewPlayer.errorReceived+=PreviewError;
                previewPlayer.seekCompleted+=FilmSeekCompleted;
            }
            string clip="ModePreviews/"+mode;
            if(!previewStill)previewStill=Resources.Load<Texture2D>(clip);
            previewPlayer.url=Path.Combine(Application.streamingAssetsPath,clip+".webm").Replace('\\','/');
            previewActive=true;
            // Prime a restored range silently. Title hover always plays the full clip.
            if(audioOpen&&!previewPaused&&filmLoop&&filmA>0)
            {
                filmHeld=true;
                filmRequest=filmA;
            }
            previewPlayer.Play();
        }

        void PreviewError(VideoPlayer player,string message)
        {
            if(!previewActive)return;
            ResetFilmPlayback();
            previewFailed=true;
            sound.SetModePreviewPlaying(false);
            Debug.LogWarning("Gameplay preview: "+message);
        }

        // Both surfaces use one decoder and the same clip, audio bus and playback clock.
        Texture PreviewFrame(Rect screen)
        {
            var movie=previewActive&&!previewFailed&&previewPlayer.isPrepared&&previewPlayer.frame>=0?
                previewPlayer.texture:null;
            bool playing=FilmRunning&&!filmHeld&&(previewPlayer.isPlaying||FilmSeeking&&filmLoop);
            sound.SetModePreviewPlaying(movie&&playing,audioOpen);
            ui.Fill(R(screen.x-2,screen.y-2,screen.width+4,screen.height+4),Hex(0x5279A5));
            ui.Photo(screen,movie?movie:previewStill);
            return movie;
        }

        void PreviewProgress(Rect bar,Color accent)
        {
            ui.Fill(bar,Hex(0x294268));
            if(!previewActive||previewFailed||!previewPlayer.isPrepared||previewPlayer.length<=0)return;
            bar.width*=Mathf.Clamp01((float)(previewPlayer.time/previewPlayer.length));
            ui.Fill(bar,accent);
        }

        void TitlePreview()
        {
            if(audioOpen)return;
            var mode=ModeUnderPointer();
            if(hoveredMode!=mode)
            {
                StopModePreview();
                hoveredMode=mode;
                hoverStarted=Time.unscaledTime;
            }
            // A pointer crossing the menu shouldn't open a succession of decoders.
            float age=Time.unscaledTime-hoverStarted-.12f;
            if(mode==ModeFilm.None||age<0)return;
            if(!previewActive)StartModePreview(mode);

            float x=Left+745+24*(1-Ease(age/.17f)),y=PanelY+164;
            var accent=mode==ModeFilm.Campaign?Amber:mode==ModeFilm.Survival?Salmon:Aqua;
            ui.Panel(R(x,y,800,614),Skin.Dark);
            ui.Panel(R(x+25,y+20,36,31),Skin.Advance,accent);
            ui.Label(R(x+75,y+6,475,56),ModeTitle(mode),32,White,TextAnchor.MiddleLeft);
            ui.Label(R(x+552,y+9,220,52),GameText.T("플레이 미리보기"),20,accent,TextAnchor.MiddleRight);

            var screen=R(x+16,y+70,768,432);
            PreviewFrame(screen);
            PreviewProgress(R(screen.x,screen.yMax,screen.width,5),accent);
            ui.Label(R(x+30,y+516,740,82),ModeDescription(mode),22,White,TextAnchor.MiddleLeft,true);
        }

        bool FilmRunning=>previewActive&&!previewPaused&&!previewFailed;
        Rect FilmPlayKey=>Mid(ui.W*.5f+108,ui.H*.5f+158,142,48);
        Rect FilmStopKey=>Mid(ui.W*.5f+233,ui.H*.5f+158,88,48);
        Rect FilmSwitchKey(int step)=>Mid(ui.W*.5f+495+step*151,ui.H*.5f-333,60,49);

        void ToggleSettingsFilm()
        {
            if(!audioOpen||previewSuspended)return;
            if(FilmRunning)
            {
                if(!previewPlayer.isPrepared){StopModePreview();return;}
                previewPaused=true;
                previewPlayer.Pause();
                sound.SetModePreviewPlaying(false);
                return;
            }
            sound.StopPreview();
            if(previewPaused&&!previewFailed)
            {
                previewPaused=false;
                if(!filmHeld)previewPlayer.Play();
                return;
            }
            if(previewFailed)StopModePreview();
            StartModePreview(settingsFilm);
        }

        void SwitchSettingsFilm(int step)
        {
            bool resume=FilmRunning;
            StopModePreview();
            const int count=(int)ModeFilm.Survival;
            settingsFilm=(ModeFilm)(1+((int)settingsFilm-1+step+count)%count);
            LoadFilmRange();
            if(resume)ToggleSettingsFilm();
        }

        void SettingsFilm()
        {
            float cx=ui.W*.5f,cy=ui.H*.5f;
            ui.Label(Mid(cx+164,cy-333,254,46),GameText.T("플레이 미리보기"),25,Aqua,TextAnchor.MiddleLeft);
            var previous=ui.ButtonFace(FilmSwitchKey(-1),()=>SwitchSettingsFilm(-1),Skin.Card);
            ui.Panel(Mid(previous.center.x-1,previous.center.y,18,20),Skin.Previous);
            ui.Label(Mid(cx+495,cy-333,226,46),ModeTitle(settingsFilm),22,White);
            var next=ui.ButtonFace(FilmSwitchKey(1),()=>SwitchSettingsFilm(1),Skin.Card);
            ui.Panel(Mid(next.center.x+1,next.center.y,18,20),Skin.Play);

            var screen=R(cx+37,cy-290,640,360);
            if(!previewStill)previewStill=Resources.Load<Texture2D>("ModePreviews/"+settingsFilm);
            TickFilmTimeline();
            var movie=PreviewFrame(screen);
            ui.Hit(screen,ToggleSettingsFilm);
            if(!movie||!FilmRunning&&!previewPaused)
            {
                ui.Fill(screen,Hex(0x031329,.32f));
                var p=screen.center;
                if(previewFailed)
                    ui.Label(Mid(p.x,p.y,580,60),GameText.T("영상을 재생할 수 없습니다."),22,White);
                else
                {
                    Disc(p.x,p.y,86,Hex(0x00142B,.92f));
                    Disc(p.x,p.y,74,screen.Contains(ui.pointer)?Aqua:Amber);
                    if(FilmRunning)ui.Label(Mid(p.x,p.y-3,58,60),"…",38,Navy);
                    else ui.Panel(Mid(p.x+3,p.y,34,36),Skin.Play,Navy);
                }
            }

            string action=FilmRunning?GameText.T("일시 정지"):previewPaused?GameText.T("계속하기"):GameText.T("재생");
            var key=ui.ButtonFace(FilmPlayKey,ToggleSettingsFilm,FilmRunning?Skin.Active:Skin.Gold);
            if(FilmRunning)ui.Panel(Mid(key.x+25,key.center.y,26,28),Skin.Pause,White);
            else ui.Panel(Mid(key.x+25,key.center.y,17,19),Skin.Play,Navy);
            ui.Label(Mid(key.center.x+13,key.center.y-1,95,38),action,19,FilmRunning?White:Navy);
            ui.Button(FilmStopKey,GameText.T("정지"),previewActive?StopModePreview:null,
                previewActive?Skin.Card:Skin.Dark,20,previewActive?White:Grey);
            DrawFilmTimeline();
        }
    }
}
