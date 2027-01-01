using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Coast
{
    public sealed partial class CoastGame
    {
        Hud ui;
        StageView view;
        StageAudio sound;
        bool testing,quitPrompt;
        float accumulator,toastUntil;
        string toast;
        Vector2 press;
        bool pressed,dragging;
        Action button;
        float PanelY=>(ui.H-900)*.5f;

        void Start()
        {
#if WAR_BENCHMARK
            if(Application.isBatchMode){enabled=false;StartCoroutine(RunWarBenchmark());return;}
#endif
            // An editor that already had the original HDRP template open can retain
            // its old pipeline until a reload. Use the same pipeline as Stage.unity.
            if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline)
            {
                QualitySettings.renderPipeline=null;
                UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline=null;
            }
            Application.targetFrameRate=60;
#if BUNKOON_STEAM && !BUNKOON_STEAM_QA
            testing=false;
#else
            testing=Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(),"-coastTest")>=0;
#endif
            BunkoonSteam.Start(testing);
            if(testing){Application.runInBackground=true; QualitySettings.vSyncCount=0;}
            else if(!BunkoonSteam.Enabled)ImportCampaignSettings();
            sound=new StageAudio(gameObject);
            LoadAudio();
            ui=new Hud();
            view=new StageView{CombatAudio=sound,CrashSound=sound.AircraftImpact};
            OpenFront(Front.Title);
            BunkoonSteam.Mark(Milestone.TITLE_READY);
            if(testing)StartCoroutine(CheckPlayer());
        }
        void OnDestroy()
        {
#if WAR_BENCHMARK
            if(Application.isBatchMode)return;
#endif
            war?.Dispose();
            if(volumeDrag>=0)SaveAudio();
            SaveStoryBattle();
            TrackMissionEnd();
            BunkoonSteam.Stop();
            ReleaseAccount();CloseLan();ReleaseRadar();
            sound?.Dispose();view?.Dispose();ui?.Dispose();
        }
        void Notice(string line){toast=line;toastUntil=Time.unscaledTime+3.25f;}
        void Back()
        {
            CancelGesture();
            if(audioOpen){CloseAudio();return;}
            if(strategy!=null){StrategyBack();return;}
            if(languageOpen){languageOpen=false;return;}
            if(front==Front.Chapters){OpenFront(storyFromStore?Front.Store:Front.Title);return;}
            if(front==Front.Store){OpenFront(Front.Title);return;}
            if(InSurvivalLobby){LobbyBack();return;}
            quitPrompt=!quitPrompt;
        }
        void Update()
        {
            ui.Resize();
            if(testing)return;
            BunkoonSteam.Tick();
            if(BunkoonSteam.ChangedAccount){Application.Quit();return;}
            if(InStory&&!CanPlay(chapter)){LeaveStrategy();return;}
            PumpSurvival();
            if(war!=null){war.Update();return;}
            ReadInput();
            if(strategy!=null)AdvanceStrategy(Time.unscaledDeltaTime);
        }
        void LateUpdate()
        {
            if(war!=null||!audioOpen&&(front!=Front.Title||strategy!=null))StopModePreview();
            if(lodBenchmark)return;
            if(war!=null){war.Draw();return;}
            if(strategy!=null){StrategyHud();return;}
            ui.Begin();
            float dt=testing&&Time.captureFramerate>0?Time.captureDeltaTime:Time.unscaledDeltaTime;
            view.AnimateFront(ui,dt,front==Front.Title&&!sound.Muted?sound:null);
            if(InSurvivalLobby)SurvivalLobby();
            else if(front==Front.Store||front==Front.Chapters)SteamMenu();
            else Title();
            if(quitPrompt)QuitDialog();
            if(audioOpen)AudioPanel();
            sound.UpdateMix(dt,accumulator);
            if(toast!=null&&Time.unscaledTime<toastUntil)
            {
                var r=Hud.R(ui.W*.5f-362,ui.H-159,724,60);
                ui.Panel(r,Hud.Skin.Dark);ui.Label(r,toast,22,Hud.Amber);
            }
            ui.End();
        }
        void ReadInput()
        {
            if(audioOpen)
            {
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true||Mouse.current?.rightButton.wasPressedThisFrame==true)
                {Back();return;}
                ReadMenuPointer();
                return;
            }
            if(strategy!=null){StrategyInput();return;}
            var kb=Keyboard.current;
            if(front==Front.Chapters)
            {
                float wheel=Mouse.current==null?0:Mouse.current.scroll.ReadValue().y;
                if(wheel!=0){ChangeStoryPage(wheel>0?-1:1);return;}
                if(kb!=null&&(kb.leftArrowKey.wasPressedThisFrame||kb.pageUpKey.wasPressedThisFrame)){ChangeStoryPage(-1);return;}
                if(kb!=null&&(kb.rightArrowKey.wasPressedThisFrame||kb.pageDownKey.wasPressedThisFrame)){ChangeStoryPage(1);return;}
            }
            if(kb!=null)
            {
                if(kb.escapeKey.wasPressedThisFrame){Back();return;}
                if(InSurvivalLobby){if(LobbyKeys(kb))return;}
                else if(front==Front.Title&&!languageOpen&&!quitPrompt&&(kb.enterKey.wasPressedThisFrame||kb.spaceKey.wasPressedThisFrame))
                {
                    OpenCampaign();
                    return;
                }
            }
            if(Mouse.current!=null&&Mouse.current.rightButton.wasPressedThisFrame){Back();return;}
            ReadMenuPointer();
        }
        void ReadMenuPointer()
        {
            var pointer=Pointer.current;
            if(pointer==null)return;
            ui.pointer=ui.ScreenPoint(pointer.position.ReadValue());
            ui.down=pointer.press.isPressed;
            if(pointer.press.wasPressedThisFrame)Press(ui.pointer);
            if(filmDrag!=FilmDrag.None&&ui.down)DragFilm(ui.pointer.x);
            if(volumeDrag>=0&&ui.down)DragVolume(ui.pointer.x);
            if(pressed&&pointer.press.wasReleasedThisFrame)Release(ui.pointer);
        }
        void OnApplicationFocus(bool focus)
        {
            previewSuspended=!focus;
            if(!focus)StopModePreview();
            if(!focus)war?.Save();
            if(!focus){CancelGesture();SaveStoryBattle();}
            else BunkoonSteam.Refresh();
        }
        void CancelGesture()
        {
            EndFilmDrag();
            if(volumeDrag>=0)FinishVolume(false);
            lastRecall=-1;
            armedPoint=pressedPoint=PointCommand.None;
            extendingRally=PointCommand.None;
            pressed=false;dragging=false;button=null;
            queueSite=null;queueMoving=false;
            cycleSite=null;cycleMoving=false;
            strategyDrag=null;dragBase=null;groupButton=boardPress=radarPress=false;
            modifiedPress=null;
            unitClick=UnitClick.Normal;
            boxMode=BoxMode.None;
            lastTap=null;
        }
        void Press(Vector2 p,BoxMode box=BoxMode.None,bool selectKind=false)
        {
            if(GuidedPlay&&!LessonPress(ref p,box,selectKind)){RepeatLessonHint();return;}
            unitClick=selectKind?UnitClick.SameKind:box==BoxMode.Add?UnitClick.Toggle:UnitClick.Normal;
            press=p;pressed=true;dragging=false;button=ui.At(p);
            if(audioOpen)
            {
                if(BeginFilmDrag(p))return;
                for(int i=0;i<=MasterRow;i++)
                {
                    var track=VolumeTrack(i);
                    if(!Hud.R(track.x-17,track.y,track.width+34,track.height).Contains(p))continue;
                    volumeDrag=i;
                    DragVolume(p.x);
                    break;
                }
                return;
            }
            if(strategy!=null){StrategyPress(p,box);PressQueueCard();}
        }
        void Release(Vector2 p)
        {
            if(GuidedPlay)
            {
                if(!pressed)return;
                if(!LessonRelease(ref p)){RepeatLessonHint();return;}
                lessonRetryUntil=0;
            }
            if(filmDrag!=FilmDrag.None)
            {
                FinishFilmDrag(p.x);
                pressed=dragging=false;
                button=null;
                return;
            }
            if(volumeDrag>=0)
            {
                DragVolume(p.x);
                FinishVolume(true);
                return;
            }
            if(cycleSite!=null)
            {
                MoveCycleCard(p);
                if(cycleMoving){DropCycleCard(p);return;}
                if(!ShowProduction||workshop!=cycleSite||!CanCommand){CancelGesture();return;}
                cycleSite=null;
            }
            if(queueSite!=null)
            {
                MoveQueueCard(p);
                if(queueMoving){DropQueueCard(p);return;}
                queueSite=null;
            }
            if(!audioOpen&&strategy!=null&&button==null)
            {
                StrategyMove(p);
                StrategyRelease(p);
                pressed=dragging=groupButton=boardPress=radarPress=false;
                modifiedPress=null;
                strategyDrag=null;dragBase=null;
                boxMode=BoxMode.None;
                return;
            }
            pressed=false;
            bool dragged=dragging;
            dragging=false;
            if(!dragged&&button!=null&&(press-p).sqrMagnitude<900)
            {
                sound.Click();
                button();
            }
        }
    }
}
