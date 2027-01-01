using System;
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        // -coastTest -volumeTest uses isolated preferences, never the player's settings.
        IEnumerator CheckVolumePanel()
        {
            testAudioPrefix="Test.Volume."+Guid.NewGuid().ToString("N")+".";
            float listener=AudioListener.volume;
            void Check(bool condition,string message)
            {
                if(!condition)throw new InvalidOperationException("Audio settings "+message);
            }
            void CheckLevels(params int[] expected)
            {
                for(int i=0;i<expected.Length;i++)
                    Check(sound.volumeBuses[i].Percent==expected[i],"channel "+i+" expected "+expected[i]);
            }
            void CheckPreview(int effects,int reduction)
            {
                Check(sound.previewVolume.Percent==effects,"preview effects expected "+effects);
                Check(sound.PreviewMusicReduction==reduction,"preview music reduction expected "+reduction);
            }
            void CheckMaster(int percent,bool muted)
            {
                Check(sound.MasterPercent==percent&&sound.MasterMuted==muted,"master settings");
                foreach(var bus in sound.volumeBuses)
                foreach(var source in GetComponentsInChildren<AudioSource>())
                {
                    float dry=bus.Level(source);
                    if(dry<=0)continue;
                    float expected=muted?0:dry*(bus.Percent*.01f)*(percent*.01f);
                    Check(Mathf.Abs(source.volume-expected)<.0001f,"master output "+bus.key);
                }
            }
            void SetSlider(int row,int percent,Action whileHeld=null)
            {
                var r=VolumeTrack(row);
                var p=new Vector2(r.x+r.width*percent/100f,r.center.y);
                Press(r.center);
                DragVolume(p.x);
                whileHeld?.Invoke();
                Release(p);
            }
            float filmDeadline=0;
            void PlayFilm()
            {
                Tap(FilmPlayKey.center);
                filmDeadline=Time.realtimeSinceStartup+10f;
            }
            bool WaitingForFilm()
            {
                Check(previewActive&&!previewPaused&&!previewFailed,"preview started");
                Check(Time.realtimeSinceStartup<filmDeadline,"preview timeout");
                return !previewPlayer.isPrepared||!previewPlayer.isPlaying||previewPlayer.frame<0||
                    !previewPlayer.texture||sound.previewVolume.Level(sound.ModePreviewSource)==0;
            }
            try
            {
                AudioListener.volume=0;
                sound.Muted=sound.MusicMuted=sound.RadioMuted=false;
                PlayerPrefs.SetInt(testAudioPrefix+"CoastMuted",1);
                PlayerPrefs.SetInt(testAudioPrefix+"CoastMusicMuted",0);
                LoadAudio();
                CheckLevels(0,100,0,0);
                CheckPreview(0,58);
                PlayerPrefs.SetInt(testAudioPrefix+sound.combatVolume.key,65);
                LoadAudio();
                CheckPreview(65,58);
                CheckMaster(100,false);
                yield return Capture("volume-title");
                Tap(TitleAudioKey.center);
                yield return null;yield return null;
                Check(audioOpen&&!previewActive,"open from title without autoplay");
                Tap(AudioResetKey.center);
                CheckLevels(100,100,100,100);
                CheckPreview(100,58);
                SetSlider(0,85);
                SetSlider(1,35);
                SetSlider(2,70);
                SetSlider(3,55);
                SetSlider(4,40);
                SetSlider(PreviewReductionRow,-10);
                CheckPreview(40,0);
                SetSlider(PreviewReductionRow,110);
                CheckPreview(40,100);
                Tap(MuteKey(PreviewReductionRow).center);
                CheckPreview(40,58);
                SetSlider(PreviewReductionRow,75);
                CheckLevels(85,35,70,55);
                foreach(var bus in sound.volumeBuses)bus.Set(0);
                sound.SetPreviewMusicReduction(0);
                LoadAudio();
                CheckLevels(85,35,70,55);
                CheckPreview(40,75);
                yield return Capture("volume-settings");
                sound.StopPreview();
                sound.UpdateMix(1f,0);
                var music=Array.Find(GetComponentsInChildren<AudioSource>(),s=>sound.musicVolume.Level(s)>0);
                Check(music&&music.volume>0,"title music");
                float normal=music.volume;
                PlayFilm();
                while(WaitingForFilm())yield return null;
                var movie=previewPlayer.GetTargetAudioSource(0);
                Check(movie==sound.ModePreviewSource,"preview audio routing");
                Tap(MuteKey(0).center);
                CheckLevels(0,35,70,55);
                sound.UpdateMix(1f,0);
                Check(Mathf.Abs(movie.volume-.2f)<.0001f,"preview independent of combat mute");
                Check(Mathf.Abs(music.volume-normal*.25f)<.0001f,"preview music gain");
                SetSlider(4,60,()=>Check(Mathf.Abs(movie.volume-.3f)<.0001f,"preview effects during drag"));
                SetSlider(4,40);
                SetSlider(PreviewReductionRow,25,()=>
                {
                    sound.UpdateMix(.1f,0);
                    Check(Mathf.Abs(music.volume-normal*.75f)<.0001f,"music reduction during drag");
                });
                SetSlider(PreviewReductionRow,75);
                Tap(MuteKey(4).center);
                sound.UpdateMix(1f,0);
                CheckPreview(0,75);
                Check(movie.volume==0&&Mathf.Abs(music.volume-normal)<.0001f,"silent preview restores music");
                Tap(MuteKey(4).center);
                CheckPreview(40,75);
                sound.StopPreview();
                sound.UpdateMix(1f,0);
                Check(Mathf.Abs(music.volume-normal*.25f)<.0001f,"unmuted preview music gain");
                Tap(FilmPlayKey.center);
                yield return null;
                sound.UpdateMix(1f,0);
                Check(previewPaused&&!previewPlayer.isPlaying&&movie.volume==0&&
                    Mathf.Abs(music.volume-normal)<.0001f,"paused preview restores music");
                // Set A with a click and B with a drag. Wait for the decoder, not the UI thumb.
                double duration=previewPlayer.length;
                double a=duration*.31,b=duration*.47;
                foreach(bool end in new[]{false,true})
                {
                    double target=end?b:a;
                    var track=FilmTrack;
                    var point=new Vector2(track.x+track.width*(float)(target/duration),track.center.y);
                    if(end){Press(track.center);DragFilm(point.x);Release(point);}
                    else Tap(point);
                    filmDeadline=Time.realtimeSinceStartup+10f;
                    do
                    {
                        yield return null;
                        Check(Time.realtimeSinceStartup<filmDeadline,"timeline seek timeout");
                    }while(Math.Abs(previewPlayer.time-target)>.15);
                    Check(previewPaused&&!previewPlayer.isPlaying&&movie.volume==0,"seek preserves pause");
                    Tap(FilmMarkKey(end).center);
                }
                Check(filmLoop,"A/B loop enabled");
                if(previewPaused)PlayFilm();
                while(WaitingForFilm())yield return null;
                sound.UpdateMix(1f,0);
                Check(Mathf.Abs(music.volume-normal*.25f)<.0001f,"resumed preview music gain");
                filmDeadline=Time.realtimeSinceStartup+10f;
                bool reachedEnd=false;
                for(int wraps=0;wraps<2;)
                {
                    yield return null;
                    Check(Time.realtimeSinceStartup<filmDeadline&&filmLoop,"A/B repeat timeout");
                    double now=previewPlayer.time;
                    Check(now>=a-.2&&now<=b+.25,"playback outside A/B range");
                    if(now>b-.3)reachedEnd=true;
                    if(!reachedEnd||now>a+.3)continue;
                    reachedEnd=false;
                    wraps++;
                    if(wraps==1){SetSlider(4,60);SetSlider(PreviewReductionRow,25);}
                    sound.UpdateMix(.1f,0);
                    Check(Mathf.Abs(movie.volume-.3f)<.0001f&&Mathf.Abs(music.volume-normal*.75f)<.0001f,
                        "preview levels across loop");
                }
                Tap(FilmLoopKey.center);
                Check(!filmLoop,"A/B loop disabled");
                SetSlider(4,40);
                SetSlider(PreviewReductionRow,75);
                Debug.Log("COAST_SETTINGS_LOOP_PASS");
                Tap(FilmStopKey.center);
                yield return null;
                sound.UpdateMix(1f,0);
                Check(!previewActive&&movie.volume==0&&Mathf.Abs(music.volume-normal)<.0001f,"stopped preview restores music");
                Check(!filmLoop&&Math.Abs(filmA*duration-a)<.15&&Math.Abs(filmB*duration-b)<.15,
                    "stopping retains disabled markers");
                float savedA=filmA,savedB=filmB;
                Tap(FilmSwitchKey(1).center);
                yield return null;
                Check(!filmLoop&&filmA==0&&filmB==1,"unconfigured clip has its own defaults");
                void DragMarker(bool end,float position)
                {
                    var track=FilmTrack;
                    var handle=new Vector2(end?track.xMax:track.x,track.center.y-22);
                    Press(handle);
                    handle.x=track.x+track.width*position;
                    DragFilm(handle.x);
                    Release(handle);
                }
                DragMarker(false,.2f);
                DragMarker(true,.7f);
                Tap(FilmSwitchKey(-1).center);
                yield return null;
                Check(!filmLoop&&Mathf.Approximately(filmA,savedA)&&Mathf.Approximately(filmB,savedB),
                    "disabled range restored independently");
                Tap(FilmSwitchKey(1).center);
                yield return null;
                Check(filmLoop&&Mathf.Approximately(filmA,.2f)&&Mathf.Approximately(filmB,.7f),
                    "enabled range restored independently");
                Tap(FilmSwitchKey(-1).center);
                yield return null;
                Debug.Log("COAST_PREVIEW_RANGE_SETTINGS_PASS");
                Debug.Log("COAST_SETTINGS_PREVIEW_PASS");
                Tap(MuteKey(0).center);
                CheckLevels(85,35,70,55);
                SetSlider(2,-10);
                CheckLevels(85,35,0,55);
                SetSlider(2,110);
                CheckLevels(85,35,100,55);
                SetSlider(2,70);
                sound.StopPreview();
                PlayFilm();
                while(WaitingForFilm())yield return null;
                sound.Transmit("Check",cooldown:0);
                sound.UpdateMix(.1f,0);
                sound.Fire(Kind.Tank,1,sound.Listener.focus);
                sound.SelectCard();
                foreach(var bus in sound.volumeBuses)
                {
                    int original=bus.Percent;
                    bool found=false;
                    foreach(var source in GetComponentsInChildren<AudioSource>())
                    {
                        float dry=bus.Level(source);
                        if(dry<=0)continue;
                        found=true;
                        Check(Mathf.Abs(source.volume-dry*original*.01f)<.0001f,"scaled source "+bus.key);
                        bus.Set(0);
                        Check(source.volume==0,"silent source");
                        bus.Set(original);
                    }
                    Check(found,"no source for "+bus.key);
                }
                Debug.Log("COAST_VOLUME_CHANNELS_PASS");
                SetSlider(MasterRow,0);
                CheckMaster(0,false);
                CheckLevels(85,35,70,55);
                SetSlider(MasterRow,60);
                CheckMaster(60,false);
                CheckLevels(85,35,70,55);
                yield return Capture("master-volume");
                Tap(MuteKey(MasterRow).center);
                sound.SelectCard();
                sound.UpdateMix(.1f,0);
                CheckMaster(60,true);
                SetSlider(MasterRow,45);
                CheckMaster(45,true);
                sound.SetMaster(100,false);
                LoadAudio();
                CheckMaster(45,true);
                CheckLevels(85,35,70,55);
                yield return Capture("master-muted");
                Tap(MuteKey(MasterRow).center);
                CheckMaster(45,false);
                CheckLevels(85,35,70,55);
                CheckPreview(40,75);
                Debug.Log("COAST_MASTER_VOLUME_PASS");
                Tap(AudioCloseKey.center);
                Check(!audioOpen&&!previewActive&&movie.volume==0,"close stops preview");
                BriefMission(0);
                AcceptMission();
                ToggleStrategyPause();
                yield return null;yield return null;
                Tap(PauseAudioKey.center);
                yield return null;yield return null;
                Check(audioOpen&&strategyPaused,"campaign menu");
                SetSlider(1,44);
                PlayFilm();
                while(WaitingForFilm())yield return null;
                Check(strategyPaused&&movie.volume>0,"live preview during campaign pause");
                Back();
                Check(!audioOpen&&strategyPaused&&!previewActive&&movie.volume==0,"back to campaign pause stops preview");
                LeaveStrategy();
                OpenSurvivalLobby(true);
                LobbyAction();
                ToggleStrategyPause();
                yield return null;yield return null;
                Tap(PauseAudioKey.center);
                yield return null;yield return null;
                Check(audioOpen&&strategyPaused,"training menu");
                LoadAudio();
                CheckLevels(85,44,70,55);
                CheckPreview(40,75);
                CheckMaster(45,false);
                Tap(MuteKey(3).center);
                Tap(MuteKey(MasterRow).center);
                SetSlider(MasterRow,80);
                Tap(MuteKey(MasterRow).center);
                CheckMaster(80,false);
                yield return Capture("volume-training");
                CheckLevels(85,44,70,0);
                Tap(MuteKey(MasterRow).center);
                Tap(AudioResetKey.center);
                CheckMaster(100,false);
                CheckLevels(100,100,100,100);
                CheckPreview(100,58);
                sound.previewVolume.Set(0);
                sound.SetPreviewMusicReduction(0);
                LoadAudio();
                CheckPreview(100,58);
                Back();
                Check(!audioOpen&&strategyPaused,"back to training pause");
                Debug.Log("COAST_VOLUME_PANEL_PASS");
            }
            finally
            {
                StopModePreview();
                sound.Muted=sound.MusicMuted=sound.RadioMuted=true;
                sound.StopPreview();
                AudioListener.volume=listener;
                foreach(var bus in sound.volumeBuses)PlayerPrefs.DeleteKey(testAudioPrefix+bus.key);
                PlayerPrefs.DeleteKey(testAudioPrefix+"CoastMuted");
                PlayerPrefs.DeleteKey(testAudioPrefix+"CoastMusicMuted");
                PlayerPrefs.DeleteKey(testAudioPrefix+MasterVolumeKey);
                PlayerPrefs.DeleteKey(testAudioPrefix+MasterMuteKey);
                PlayerPrefs.DeleteKey(testAudioPrefix+PreviewMusicReductionKey);
                foreach(ModeFilm mode in Enum.GetValues(typeof(ModeFilm)))
                {
                    string key=FilmRangeKey(mode);
                    PlayerPrefs.DeleteKey(key+"A");
                    PlayerPrefs.DeleteKey(key+"B");
                    PlayerPrefs.DeleteKey(key+"Loop");
                }
                testAudioPrefix=null;
                PlayerPrefs.Save();
            }
        }

        // Run with -batchmode -coastTest -radioTest. Music and effects stay muted.
        IEnumerator CheckRadio()
        {
            var clips=Resources.LoadAll<AudioClip>("Audio/Radio");
            foreach(var clip in clips)
                if(clip.channels!=1||clip.length<.3f||clip.loadState!=AudioDataLoadState.Loaded)
                    throw new InvalidOperationException("Invalid radio clip "+clip.name);
            if(clips.Length!=149)throw new InvalidOperationException("Radio clips "+clips.Length);
            foreach(Drill drill in Enum.GetValues(typeof(Drill)))
                if(LessonVoice(drill) is string line&&!Resources.Load<AudioClip>("Audio/Radio/"+line))
                    throw new InvalidOperationException(drill.ToString());
            for(int i=1;i<=TheaterOperation.All.Length;i++)
                if(!Resources.Load<AudioClip>("Audio/Radio/Brief"+i.ToString("00")))throw new InvalidOperationException("Brief "+i);

            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var output=new BinaryWriter(File.Create(Path.Combine(captures,"radio.f32")));
                IEnumerator Render(int frames,bool audible=true)
                {
                    float peak=0;
                    for(int i=0;i<frames;i++)
                    {
                        sound.UpdateMix(1f/30,0);
                        // Allow Unity to commit Play/Stop before capturing the next audio block.
                        yield return null;
                        int size=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                        using var buffer=new NativeArray<float>(size,Allocator.Temp);
                        if(!AudioRenderer.Render(buffer))throw new InvalidOperationException("Audio capture failed");
                        for(int j=0;j<size;j++)
                        {
                            float v=buffer[j];
                            if(i>3)peak=Mathf.Max(peak,Mathf.Abs(v));
                            output.Write(v);
                        }
                    }
                    Debug.Log("COAST_RADIO_PEAK "+peak);
                    if((peak>.005f)!=audible||peak>=1)throw new InvalidOperationException("Radio peak "+peak);
                }
                Debug.Log("COAST_RADIO_FORMAT "+clips.Length+" clips "+AudioSettings.outputSampleRate+" Hz");
                BriefMission(0);
                yield return Render(155);
                AcceptMission();
                BeginTutorial();
                yield return Render(68);
                EndLesson();
                PickUnit(strategy.Units.Find(u=>u.team==LocalSide&&u.kind==Kind.Tank));
                yield return Render(49);
                HoldSquadPosition();
                yield return Render(50);
                ToggleOrders();
                yield return Render(65);
                sound.ReportAttack(true);
                yield return Render(68);
                sound.ReportAttack(true);
                yield return Render(25,false);
                sound.Result(true);
                yield return Render(68);
                sound.RadioMuted=true;
                sound.Transmit("Check");
                yield return Render(24,false);
            }
            finally
            {
                AudioRenderer.Stop();
                Time.captureFramerate=0;
            }
        }
    }
}
