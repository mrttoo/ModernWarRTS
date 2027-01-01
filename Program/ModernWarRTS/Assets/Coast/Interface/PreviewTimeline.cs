using UnityEngine;
using UnityEngine.Video;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        enum FilmDrag { None, Time, Start, End }
        FilmDrag filmDrag;
        // All positions are fractions of the current clip. Only the settings panel edits them.
        float filmA,filmB=1;
        bool filmLoop,filmHeld;
        float filmRequest=-1,filmSent=-1,filmSeekAt;
        bool filmSeekDone;
        bool FilmSeeking=>filmSent>=0;
        bool FilmReady=>previewActive&&!previewFailed&&previewPlayer.isPrepared&&previewPlayer.length>0;
        // The packaged previews are eight seconds. Prefer decoder metadata once available.
        float FilmSeconds=>FilmReady?(float)previewPlayer.length:8;
        float FilmMinimumGap=>Min(1,.25f/FilmSeconds);
        float FilmStep=>1/(FilmSeconds*(FilmReady&&previewPlayer.frameRate>0?previewPlayer.frameRate:18));
        float FilmPosition=>FilmReady?Clamp01((float)(previewPlayer.time/previewPlayer.length)):0;
        float FilmCursor=>filmRequest>=0?filmRequest:FilmSeeking?filmSent:!previewActive&&filmLoop?filmA:FilmPosition;

        Rect FilmTrack=>Mid(ui.W*.5f+286,ui.H*.5f+109,470,10);
        Rect FilmMarkKey(bool end)=>Mid(ui.W*.5f+(end?456:340),ui.H*.5f+158,106,48);
        Rect FilmLoopKey=>Mid(ui.W*.5f+598,ui.H*.5f+158,158,48);

        void ResetFilmPlayback()
        {
            EndFilmDrag();
            filmHeld=filmSeekDone=false;
            filmRequest=filmSent=-1;
        }

        void ToggleFilmLoop()
        {
            filmLoop=!filmLoop;
            SaveFilmRange();
        }

        void EndFilmDrag()
        {
            // Commit once on release or interruption, never for every pointer sample.
            if(filmDrag==FilmDrag.Start||filmDrag==FilmDrag.End)SaveFilmRange();
            filmDrag=FilmDrag.None;
        }

        bool BeginFilmDrag(Vector2 point)
        {
            var track=FilmTrack;
            if(previewSuspended||previewFailed||point.x<track.x-14||point.x>track.xMax+14||
                point.y<track.center.y-35||point.y>track.center.y+17)return false;

            // Flags sit above the playhead so the first and last frame remain clickable.
            float a=Abs(point.x-Lerp(track.x,track.xMax,filmA));
            float b=Abs(point.x-Lerp(track.x,track.xMax,filmB));
            filmDrag=point.y<track.center.y-8&&Min(a,b)<=15?
                (a<=b?FilmDrag.Start:FilmDrag.End):FilmDrag.Time;
            button=null;
            sound.StopPreview();
            if(!previewActive)
            {
                previewPaused=true;
                StartModePreview(settingsFilm);
            }
            sound.SetModePreviewPlaying(false);
            filmHeld=true;
            DragFilm(point.x);
            return true;
        }

        void SetFilmMark(bool end,float position)
        {
            float gap=FilmMinimumGap;
            if(end)filmB=Clamp(position,filmA+gap,1);
            else filmA=Clamp(position,0,filmB-gap);
            filmLoop=true;
            if(filmDrag==FilmDrag.None)SaveFilmRange();
        }

        void DragFilm(float x)
        {
            var track=FilmTrack;
            float t=InverseLerp(track.x,track.xMax,x);
            if(filmDrag==FilmDrag.Time)filmRequest=t;
            else if(filmDrag!=FilmDrag.None)
            {
                bool end=filmDrag==FilmDrag.End;
                SetFilmMark(end,t);
                filmRequest=end?Max(filmA,filmB-FilmStep):filmA;
            }
        }

        void FinishFilmDrag(float x)
        {
            DragFilm(x);
            if(filmDrag==FilmDrag.Time&&filmLoop&&(filmRequest<filmA||filmRequest>=filmB))ToggleFilmLoop();
            if(filmDrag==FilmDrag.End&&!previewPaused)filmRequest=filmA;
            EndFilmDrag();
        }

        void FilmSeekCompleted(VideoPlayer player)
        {
            if(FilmSeeking)filmSeekDone=true;
        }

        void SeekFilm(float position)
        {
            // WebM reports the start of the displayed frame. Holding the mouse still
            // anywhere inside that frame must not send another seek every update.
            float step=FilmStep,target=Clamp(position,0,1-step*.5f);
            float delta=target-FilmPosition;
            if(previewPlayer.frame>=0&&delta>=-.001f*step&&delta<.999f*step)return;
            filmSent=target;
            filmSeekDone=false;
            filmSeekAt=Time.realtimeSinceStartup;
            previewPlayer.time=target*FilmSeconds;
        }

        void TickFilmTimeline()
        {
            if(!FilmReady)return;
            // A freshly prepared WebM needs its first decoded frame before a paused seek.
            if(filmHeld&&previewPlayer.frame<0)return;
            if(filmHeld&&previewPlayer.isPlaying)previewPlayer.Pause();
            if(!previewPlayer.canSetTime)
            {
                if(filmHeld||filmLoop)PreviewError(previewPlayer,"This decoder cannot seek");
                return;
            }

            // Seeking is asynchronous. Never build a queue of obsolete mouse positions.
            if(FilmSeeking)
            {
                float elapsed=Time.realtimeSinceStartup-filmSeekAt;
                if(!filmSeekDone&&elapsed<1)return;
                // The completion event can precede the presentation of the new frame.
                if(Abs(FilmPosition-filmSent)>FilmStep*1.5f&&elapsed<.25f)return;
                filmSent=-1;
            }
            if(filmRequest>=0)
            {
                SeekFilm(filmRequest);
                filmRequest=-1;
                if(FilmSeeking)return;
            }
            if(filmDrag!=FilmDrag.None)return;
            if(filmHeld)
            {
                filmHeld=false;
                if(!previewPaused)previewPlayer.Play();
            }
            if(!filmLoop||!FilmRunning||previewPlayer.frame<0)return;
            // The native full-clip loop can wrap before the last frame is drawn.
            float time=FilmPosition,step=FilmStep;
            float boundary=filmB==1&&filmA>0?1-step*1.01f:filmB-step*.5f;
            if(time<filmA-step||time>=boundary)SeekFilm(filmA);
        }

        static string FilmClock(float seconds)
        {
            int tenths=RoundToInt(seconds*10);
            return $"{tenths/600}:{tenths/10%60:00}.{tenths%10}";
        }

        void DrawFilmTimeline()
        {
            var track=FilmTrack;
            float y=track.center.y,length=FilmSeconds,t=FilmCursor;
            float X(float time)=>Lerp(track.x,track.xMax,time);
            float left=X(filmA),right=X(filmB),head=X(t);
            ui.Fill(track,Hex(0x37547B));
            if(filmLoop)ui.Fill(R(left,track.y,right-left,track.height),Hex(0xB77C1B));
            float start=filmLoop?left:track.x;
            if(head>start)ui.Fill(R(start,track.y,head-start,track.height),Aqua);
            void Flag(bool end,float x)
            {
                bool held=filmDrag==(end?FilmDrag.End:FilmDrag.Start);
                var r=Mid(x,y-22,Min(26,right-left-1),22);
                Color color=held||r.Contains(ui.pointer)?White:filmLoop?Amber:Grey;
                ui.Fill(Mid(x,y-2,3,24),color);
                ui.Fill(r,color);
                ui.Label(r,end?"B":"A",16,Navy);
                var key=FilmMarkKey(end);
                string label=end?GameText.T("끝점"):GameText.T("시작점");
                if(filmLoop||filmA>0||filmB<1)label=FilmClock((end?filmB:filmA)*length);
                ui.Button(key,(end?"B  ":"A  ")+label,()=>SetFilmMark(end,FilmCursor),Skin.Card,17,filmLoop?Amber:White);
            }
            Flag(false,left);
            Flag(true,right);
            Disc(head,y,24,Navy);
            Disc(head,y,18,filmDrag==FilmDrag.Time?White:Aqua);
            if(filmDrag!=FilmDrag.None||Mid(track.center.x,y,track.width,24).Contains(ui.pointer))
            {
                float point=filmDrag==FilmDrag.None?InverseLerp(track.x,track.xMax,ui.pointer.x):t;
                if(filmDrag==FilmDrag.End)point=filmB;
                var readout=Mid(Clamp(X(point),track.x+31,track.xMax-31),y-65,88,36);
                ui.Panel(readout,Skin.Dark);
                ui.Label(readout,FilmClock(point*length),18,White);
            }
            ui.Label(Mid(ui.W*.5f+604,y,146,36),FilmClock(t*length)+" / "+FilmClock(length),17,White,TextAnchor.MiddleRight);
            ui.Button(FilmLoopKey,filmLoop?GameText.T("반복 해제"):GameText.T("구간 반복"),
                ToggleFilmLoop,filmLoop?Skin.Active:Skin.Card,18);
        }
    }
}
