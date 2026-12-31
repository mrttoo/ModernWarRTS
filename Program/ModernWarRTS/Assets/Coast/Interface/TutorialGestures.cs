using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class Hud
    {
        public void GuideHand(Vector2 tip,float angle,float contact,float size,float alpha)
        {
            // Rotate about the fingertip. A separate pooled node keeps normal panels upright.
            var rotation=Quaternion.Euler(0,0,-angle);
            var lift=rotation*new Vector3(4,-9,0)*(1-contact);
            var hand=Use(R(tip.x+lift.x,tip.y-lift.y,size,size),4);
            hand.rt.localRotation=rotation;
            if(!sprites.TryGetValue(Skin.Finger,out var sprite))sprites[Skin.Finger]=sprite=Make(Skin.Finger);
            hand.img.sprite=sprite;
            hand.img.color=new Color(1,1,1,alpha);
        }

        public void DimOutside(Rect focus)
        {
            var shade=Hex(0x030A1C,.54f);
            if(focus.width<=0||focus.height<=0){Fill(R(0,0,W,H),shade);return;}
            const float pad=PlateBorder+7;
            var rim=R(focus.x-pad,focus.y-pad,focus.width+2*pad,focus.height+2*pad);
            Fill(R(0,0,W,rim.yMin),shade);
            Fill(R(0,rim.yMax,W,H-rim.yMax),shade);
            Fill(R(0,rim.yMin,rim.xMin,rim.height),shade);
            Fill(R(rim.xMax,rim.yMin,W-rim.xMax,rim.height),shade);
            Panel(rim,Skin.Spotlight,shade);
        }

        // Rasterized once in the same sprite cache as the rest of the HUD.
        static Color Glove(float x,float y)
        {
            float dx=50*x+24,dy=36-50*y;
            float u=.914f*dx-.406f*dy,v=.406f*dx+.914f*dy;
            float RoundBox(float cx,float cy,float w,float h,float r)
            {
                float a=Max(0,Abs(u-cx)-w),b=Max(0,Abs(v-cy)-h);
                return Sqrt(a*a+b*b)-r;
            }
            float palm=RoundBox(17,51,11,4,14);
            float fingers=RoundBox(0,23,0,23,7);
            for(int i=1;i<=3;i++)
                fingers=Min(fingers,RoundBox(12*i,35+2*i,0,11-2*i,6.4f));
            float t=Clamp01(((u+18)*19+(v-35)*26)/1037);
            float a=u+18-19*t,b=v-35-26*t;
            float d=Min(Min(fingers,palm),Sqrt(a*a+b*b)-7);
            float cuff=RoundBox(16,72,14,2,4);
            if(Min(d,cuff)>3.5f)return Color.clear;
            if(cuff<3)return cuff>0?Navy:v<71?Hex(0xFFEB7B):Hex(0xFFA921);
            if(d>0)return Navy;
            if(v>24&&v<43&&Abs(u-18)<13&&Abs(Repeat(u,12)-6)<1.1f)return Navy;
            return d> -3&&v>31||v>60?Hex(0xB4D5FA):White;
        }
    }

    public sealed partial class CoastGame
    {
        enum LessonInput { None,Tap,Right,ShiftRight,ShiftTap,Drag }
        LessonInput lessonInput;
        Vector2 lessonFrom,lessonTo;
        Rect lessonTarget;
        float lessonStarted,lessonRetryUntil;
        struct LessonPose
        {
            public Rect focus;
            public Vector2 tip;
            public float angle,contact,alpha;
        }
        struct LessonMotion
        {
            public LessonPose origin,shown;
            public Vector2 destination;
            public LessonInput input;
            public int step;
            public float lastUpdate,elapsed,duration,progress;
        }
        LessonMotion lessonMotion;
        bool GuidedPlay=>tutorialActive&&CanCommand&&!audioOpen;

        void RepeatLessonHint()
        {
            // A failed release must not disarm a pending attack-move or patrol.
            if(pressed)
            {
                var point=CurrentPoint;
                CancelGesture();
                armedPoint=point;
            }
            ui.down=false;
            lessonStarted=Time.unscaledTime;
            lessonRetryUntil=lessonStarted+1.2f;
        }

        bool LessonExitAt(Vector2 p)=>LessonAction!=Drill.Finish&&SkipLessonKey.Contains(p);

        // The outline, the hand and input validation all use the same HUD coordinates.
        bool LessonPress(ref Vector2 p,BoxMode box,bool control)
        {
            if(LessonExitAt(p))return true;
            if(control||(box==BoxMode.Add)!=(lessonInput==LessonInput.ShiftTap))return false;
            if(lessonInput==LessonInput.Drag)
            {
                if(LessonAction==Drill.AutoMove)return StrategyShopKey(0).Contains(p);
                if((p-lessonFrom).sqrMagnitude>18*18)return false;
                // A finger near the edge of a small unit must not grab its neighbor.
                p=lessonFrom;
                return true;
            }
            return (lessonInput is LessonInput.Tap or LessonInput.ShiftTap)&&lessonTarget.Contains(p);
        }

        bool LessonRelease(ref Vector2 p)
        {
            if(LessonExitAt(press))return LessonExitAt(p);
            if(lessonInput==LessonInput.Drag)
            {
                if(!lessonTarget.Contains(p))return false;
                p=lessonTo;
                lessonMotion.shown.tip=p;
                lessonMotion.shown.angle=HandAngle(p);
                return true;
            }
            if(!lessonTarget.Contains(p)||(p-press).sqrMagnitude>=900)return false;
            // Small map markers can straddle two tiles. Resolve the highlighted one.
            if(button==null)p=lessonTarget.center;
            return true;
        }

        bool LessonRightClick(Vector2 p,bool append)
        {
            if(pressed||!lessonTarget.Contains(p))return false;
            if(append)return lessonInput==LessonInput.ShiftRight;
            return lessonInput==LessonInput.Right||
                lessonInput==LessonInput.Drag&&LessonAction is Drill.Move or Drill.Sail;
        }

        void GuideGroup()
        {
            // Start on empty ground so the real press starts a box instead of a move.
            Vector2? first=null;
            float nearest=float.PositiveInfinity;
            foreach(var unit in strategy.Units)
            {
                if(unit.team!=LocalSide||unit.hp<=0||!unit.Ground)continue;
                var p=view.StrategyPoint(ui,unit);
                if(!OnBoard(p))continue;
                if(!first.HasValue){first=p;continue;}
                float distance=(p-first.Value).sqrMagnitude;
                if(distance>=nearest)continue;
                var low=Vector2.Min(first.Value,p);
                var high=Vector2.Max(first.Value,p);
                for(int pad=32;pad<=80;pad+=16)
                {
                    var start=low-Vector2.one*pad;
                    var end=high+Vector2.one*26;
                    if(!OnBoard(start)||!OnBoard(end)||ui.At(start)!=null)continue;
                    var tile=TargetAt(start,out var hit);
                    if(hit!=null||tile?.site!=null)continue;
                    lessonInput=LessonInput.Drag;
                    lessonFrom=start;
                    lessonTo=end;
                    lessonTarget=Mid(end.x,end.y,38,38);
                    nearest=distance;
                    break;
                }
            }
            if(float.IsPositiveInfinity(nearest))PointAt(OverviewKey);
        }

        void PointAt(Rect rect,LessonInput input=LessonInput.Tap)
        {
            lessonInput=input;
            lessonTarget=rect;
            lessonFrom=lessonTo=rect.center;
            if(rect.width>95)lessonFrom.x=rect.xMax-24;
            if(rect.height>40)lessonFrom.y+=rect.height*.2f;
        }

        void DimLessonBackground()
        {
            var focus=lessonTarget;
            if(lessonInput==LessonInput.Drag)
            {
                // Keep the starting unit and the entire selection box or route visible.
                var start=LessonAction==Drill.AutoMove?StrategyShopKey(0):Mid(lessonFrom.x,lessonFrom.y,44,44);
                focus.min=Vector2.Min(focus.min,start.min);
                focus.max=Vector2.Max(focus.max,start.max);
            }
            // Only the presentation travels. Input always tests the current lesson target.
            ref var motion=ref lessonMotion;
            float now=Time.unscaledTime;
            if(focus.width<=0){motion=default;ui.DimOutside(focus);return;}
            if(motion.shown.focus.width<=0)
            {
                motion.duration=0;
                lessonStarted=now;
            }
            else if(motion.step!=lessonStep||motion.input!=lessonInput||
                (motion.destination-lessonFrom).sqrMagnitude>48*48)
            {
                // A fast second command can redirect the guide midway through a move.
                motion.origin=motion.shown;
                float distance=Max(Vector2.Distance(motion.origin.tip,lessonFrom),
                    Vector2.Distance(motion.origin.focus.center,focus.center));
                motion.elapsed=0;
                motion.duration=distance<1?0:Clamp(.225f+distance*.000325f,.25f,.65f);
                lessonStarted=now;
            }
            // A slow frame opening the shop must not skip the start of the sweep.
            else if(motion.progress<1)motion.elapsed+=Clamp(now-motion.lastUpdate,0,.04f);
            motion.lastUpdate=now;
            motion.step=lessonStep;
            motion.input=lessonInput;
            motion.destination=lessonFrom;
            float t=motion.duration>0?SmoothStep(0,1,motion.elapsed/motion.duration):1;
            if(t>=1&&motion.progress<1)
            {
                lessonStarted=now;
                if(lessonRetryUntil>now)lessonRetryUntil=now+1.2f;
            }
            motion.progress=t;
            var from=motion.origin;
            motion.shown.focus=new Rect(Vector2.Lerp(from.focus.position,focus.position,t),
                Vector2.Lerp(from.focus.size,focus.size,t));
            motion.shown.tip=Vector2.Lerp(from.tip,lessonFrom,t);
            motion.shown.angle=Lerp(from.angle,HandAngle(lessonFrom),t);
            motion.shown.contact=Lerp(from.contact,0,t);
            motion.shown.alpha=Lerp(from.alpha,lessonInput==LessonInput.None?0:1,t);
            ui.DimOutside(motion.shown.focus);
        }

        float HandAngle(Vector2 tip)=>tip.y>ui.H-83||tip.x>ui.W-65&&tip.y>85?180:0;

        void Finger(Vector2 tip,float contact,float alpha,float? angle=null)
        {
            float turn=angle??HandAngle(tip);
            if(tutorialActive)
            {
                ref var shown=ref lessonMotion.shown;
                shown.tip=tip;
                shown.angle=turn;
                shown.contact=contact;
                shown.alpha=alpha;
            }
            float size=Lerp(81,68,contact);
            if(tutorialActive&&Time.unscaledTime<lessonRetryUntil)
                size*=1+.28f*Clamp01((lessonRetryUntil-Time.unscaledTime)*1.5f)*lessonMotion.progress;
            ui.GuideHand(tip,turn,contact,size,alpha);
        }

        void TouchMark(Vector2 point,float size,float alpha)
        {
            var r=Mid(point.x,point.y,size,size);
            ui.Panel(Mid(point.x,point.y,size+3,size+3),Skin.Halo,Hex(0x07172F,alpha));
            ui.Panel(r,Skin.Halo,Hex(0xFFDC39,alpha));
        }

        void TapHint(Vector2 point,float time,LessonInput input=LessonInput.Tap)
        {
            if(pressed||audioOpen||quitPrompt)return;
            float phase=Repeat(time,1.35f);
            float contact=SmoothStep(0,1,Clamp01((phase-.14f)/.19f))*(1-SmoothStep(0,1,(phase-.48f)/.24f));
            float wave=Clamp01((phase-.32f)/.68f);
            TouchMark(point,29-5*contact,1);
            if(wave>0&&wave<1)TouchMark(point,30+42*wave,1-wave);
            if(input!=LessonInput.Tap)
            {
                bool shift=input==LessonInput.ShiftTap||input==LessonInput.ShiftRight;
                float x=point.x+(point.x<110?44:-44);
                ui.Panel(Mid(x,point.y,31,40),input==LessonInput.ShiftTap?Skin.LeftMouse:Skin.RightMouse);
                if(shift)
                {
                    var key=Mid(x,point.y+34,63,26);
                    ui.Panel(key,Skin.Dark);
                    ui.Label(key,"Shift",16,Amber);
                }
            }
            Finger(point,contact,1);
        }

        void DrawLessonGesture()
        {
            if(audioOpen||DrawingBox)return;
            if(lessonMotion.progress<1&&!pressed)
            {
                var pose=lessonMotion.shown;
                Finger(pose.tip,pose.contact,pose.alpha,pose.angle);
                return;
            }
            float time=Max(0,Time.unscaledTime-lessonStarted);
            if(!pressed&&Time.unscaledTime<lessonRetryUntil)
            {
                // During timed waits point at the instructions, never at a cancelable order.
                var point=lessonInput==LessonInput.None?TutorialRect.position+new Vector2(118,56):lessonFrom;
                float pulse=Repeat(time,.6f)/.6f;
                TouchMark(point,46+52*pulse,1-pulse);
                if(lessonInput==LessonInput.None)TapHint(point,time);
            }
            if(lessonInput==LessonInput.None)return;
            if(lessonInput!=LessonInput.Drag){TapHint(lessonFrom,time,lessonInput);return;}

            // Press, hold through the sweep, release at the destination, then fade.
            float phase=Repeat(time,2.8f);
            float progress=SmoothStep(0,1,(phase-.52f)/1.48f);
            float contact=SmoothStep(0,1,phase/.28f)*(1-SmoothStep(0,1,(phase-2.04f)/.25f));
            float alpha=1-SmoothStep(0,1,(phase-2.34f)/.4f);
            var tip=Vector2.Lerp(lessonFrom,lessonTo,progress);
            if(LessonAction==Drill.SelectGroup&&!pressed&&progress>.04f)
                SelectionFrame(Rect.MinMaxRect(lessonFrom.x,lessonFrom.y,tip.x,tip.y),Aqua);
            int count=Clamp(RoundToInt(Vector2.Distance(lessonFrom,lessonTo)/17),4,44);
            for(int i=1;i<count;i++)
            {
                float f=(float)i/count;
                var p=Vector2.Lerp(lessonFrom,lessonTo,f);
                Disc(p.x,p.y,9,Navy);
                Disc(p.x,p.y,6,f<=progress?Aqua:Amber);
            }
            TouchMark(lessonFrom,33,1);
            TouchMark(lessonTo,38+7*Sin(time*5),1);
            if(!pressed)Finger(tip,contact,alpha);
        }
    }
}
