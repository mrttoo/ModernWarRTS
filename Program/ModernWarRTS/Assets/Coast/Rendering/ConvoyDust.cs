using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        static Vector3 ConvoyPoint(float x,float lane,out Vector3 forward)
        {
            float bend=x*.42f+lane*.32f;
            forward=new Vector3(-1,0,-.29f*.42f*Cos(bend)).normalized;
            return new Vector3(x,0,lane+.29f*Sin(bend));
        }

        // Reconstruct each contact at its original distance along the bend.
        // No frame history is needed, even on entry or when a column wraps.
        void TreadMarks(float x,float lane,float scale,float distance)
        {
            const float pitch=UnitModel.TrackPitch;
            float phase=(distance-UnitModel.TrackRun)/pitch;
            int last=FloorToInt(phase);
            float spacing=pitch*scale;
            for(int pad=last;(phase-pad)*spacing<2.95f;pad--)
            {
                float behind=(phase-pad)*spacing;
                var p=ConvoyPoint(x+behind,lane,out var forward);
                p.y=.011f;
                TreadStamp(p,forward,scale,pad,behind,false,false);
            }
        }

        void BootPrints(UnitModel squad,float x,float lane,float scale,float distance)
        {
            float spacing=UnitModel.Stride*scale*.5f;
            for(int member=0;member<squad.Marchers;member++)
            {
                float phase=2*(distance/UnitModel.Stride+member*UnitModel.MarchOffset);
                int last=FloorToInt(phase);
                for(int step=last;(phase-step)*spacing<2.41f;step--)
                {
                    float behind=(phase-step)*spacing;
                    var p=ConvoyPoint(x+behind,lane,out var forward);
                    var across=Vector3.Cross(forward,Vector3.up);
                    var sole=squad.MarchLanding(member,step);
                    p+=scale*(forward*sole.x+across*sole.z);
                    p.y=.012f;
                    BootStamp(p,forward,scale,step,member,behind,false,false);
                }
            }
        }

        // The menu and battle renderer share the shape, contrast and decay of
        // each contact. At overview scale a sole or link projects to a few pixels.
        void TreadStamp(Vector3 p,Vector3 forward,float scale,int pad,float behind,bool snow,bool distant)
        {
            float spacing=UnitModel.TrackPitch*scale;
            p-=forward*(UnitModel.TrackRun*.5f*scale);
            var across=Vector3.Cross(forward,Vector3.up);
            float fade=1-SmoothStep(0,1,(behind-1.12f)/1.83f);
            var half=forward*(spacing*.5f);
            for(int side=-1;side<=1;side+=2)
            {
                var mark=p+across*(UnitModel.TrackOffset*scale*side);
                float seed=pad*2.39f+side;
                float width=scale*(.161f+.008f*Sin(seed));
                if(distant)
                    pen.Line(mark-half,mark+half,width,Hex(snow?0x39769D:0x542D16,.39f*fade));
                else
                {
                    pen.Line(mark-half,mark+half,width,Hex(snow?0x5889AA:0x703E20,.23f*fade));
                    pen.Line(mark-half*.65f,mark+half*.62f,width*.92f,Hex(snow?0x295478:0x542D16,(.47f+.06f*Cos(seed))*fade));
                    pen.Line(mark+half*.62f,mark+half,width*.83f,Hex(snow?0xEBFEFF:0xFFDB8F,.51f*fade));
                }
                if((pad&(distant?3:1))==0&&behind<1.2f)
                    RoadDust(mark,forward,behind/1.2f,scale*.134f,seed,side,snow,distant);
            }
        }

        void BootStamp(Vector3 p,Vector3 forward,float scale,int step,int member,float behind,bool snow,bool distant)
        {
            float fade=1-SmoothStep(0,1,(behind-.87f)/1.54f);
            var toe=forward*(.05f*scale);
            if(distant)
                pen.Line(p-toe,p+toe,.077f*scale,Hex(snow?0x315779:0x522D19,.62f*fade));
            else
            {
                pen.Line(p-toe,p+toe,.077f*scale,Hex(snow?0xEBFEFF:0xFFDD91,.46f*fade));
                pen.Line(p-toe,p-toe*.34f,.065f*scale,Hex(snow?0x294963:0x442414,.71f*fade));
                pen.Line(p-toe*.12f,p+toe*.94f,.072f*scale,Hex(snow?0x315779:0x522D19,.72f*fade));
            }
            if(behind<.79f)
                RoadDust(p,forward,behind/.79f,.106f*scale,step*2.31f+member*5,(step&1)==0?-1:1,snow,distant);
        }

        void RoadDust(Vector3 p,Vector3 forward,float age,float size,float seed,int side,bool snow,bool distant)
        {
            float wind=Sin(seed),rise=Cos(seed*1.71f);
            var drift=-forward*(1.45f+wind*.58f)+Vector3.up*(1.36f+rise*.58f)
                +Vector3.Cross(forward,Vector3.up)*(side*.56f-wind*.38f);
            float fade=Sin(PI*age);
            var center=p+size*(age*drift+Vector3.up*.17f);
            float radius=size*(.26f+.89f*age);
            int tint=snow?(wind>0?0xECFCFF:0x9AD8FF):(wind>0?0xFFE2A6:0xDBA162);
            if(!distant)pen.Glow(center,radius*1.65f,Hex(snow?0xDCFAFF:0xF9C882,.36f*fade));
            pen.Puff(center,radius,seed+age*.8f,Hex(tint,.48f*fade));
            if(!distant&&age<.48f)
            {
                float f=age/.48f;
                var chip=p+size*f*(-forward*1.74f+Vector3.up*(3.6f*(1-f))+Vector3.Cross(forward,Vector3.up)*wind);
                pen.Chip(chip,size*.093f*(1-f),seed+f*5,Hex(snow?0xBAE5FA:0x91501E,1-f));
            }
        }
    }
}
