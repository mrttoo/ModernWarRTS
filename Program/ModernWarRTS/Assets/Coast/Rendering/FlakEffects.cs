using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        const float FlakLife=.92f;
        static float FlakFlight(Vector3 from,Vector3 to)=>Clamp(Vector3.Distance(from,to)/24,.12f,.33f);

        void DrawFlak(ref AirRound r,Actor vehicle,float age,bool visible,bool far,StrategyMatch match)
        {
            if(visible&&vehicle!=null&&age<.076f)
            {
                var model=vehicle.model;
                MuzzleFlame(model.FlakTip(r.index),model.Bore(0),(r.hybrid?.63f:.54f)*vehicle.T.localScale.x,age/.076f,far);
            }
            if(r.hybrid&&visible&&!far&&age<.42f)
            {
                float f=age/.42f;
                var side=Vector3.Cross(r.axis,Vector3.up).normalized*((r.index&1)==0?-1:1);
                var casing=r.start-r.axis*.61f+side*(.08f+1.25f*age)+Vector3.up*(age*(1.72f-6*age));
                pen.Brass(casing,r.seed+age*18,.033f,1-f*f);
            }
            // The gas leaves each moving barrel in world space.
            if(visible&&age>.012f&&age<.52f)
            {
                float f=age/.52f;
                var p=r.start+r.axis*(.08f+.37f*(1-Exp(-7*f)))+
                    (Vector3.up*.45f+Radial(r.seed)*.18f)*f;
                float radius=.055f+.14f*f;
                var tint=Hex(0xC8C8BE,.57f*(1-f*f));
                if(far)pen.MapSmoke(p,radius,tint);
                else
                {
                    pen.Puff(p,radius,r.seed+f,tint);
                    pen.Puff(p-r.axis*.12f+Vector3.up*(f*.19f),radius*.74f,-r.seed-f,Hex(0x747881,.45f*(1-f)));
                }
            }
            float t=age-r.flight;
            if(t<0)
            {
                var tip=Vector3.Lerp(r.start,r.goal,age/r.flight);
                BulletStreak(r.start,tip,r.enemy,far,far?1.35f:1.85f);
                return;
            }
            bool ground=r.hybrid&&!Rules.Air(r.victim);
            if(!r.arrived&&match!=null&&r.index==3&&t<.25f)
                CombatAudio?.Hit(r.victim,r.goal,false,ground,(int)r.seed,r.water);
            r.arrived=true;
            if(match!=null&&!ShipView&&!mapFootprint.Contains(new Vector2(r.goal.x,r.goal.z)))return;
            bool distant=projection.Level(r.goal,1.1f,1)==2;
            if(!ground)FlakBurst(r,t,distant);
            else if(r.water)
            {
                if(t<.47f)StrafeSplash(r,t,distant);
            }
            else HybridGroundBurst(r,t,distant,match==null?Snow:match.Region==2);
        }

        void HybridGroundBurst(in AirRound r,float age,bool far,bool snow)
        {
            // The middle round carries the main flash. Smaller bursts straddle
            // it without hiding the target behind six full-size explosions.
            bool main=r.index==3;
            float f=age/(main?.78f:.49f);
            if(f>=1)return;
            float size=main?.63f:.34f;
            var floor=r.goal;
            floor.y=r.groundY+.04f;
            if(r.plate)RifleImpact(new Blast{p=r.goal,target=r.victim,groundY=r.groundY,
                seed=r.seed,incoming=Atan2(r.axis.z,r.axis.x)},age,far);
            if(f<.79f)Fireball(r.goal,size,r.seed,f*.86f,far);
            if(main)
            {
                BlastDust(new Discharge{ground=floor,scale=.84f,seed=r.seed},f,snow,far);
                Stones(floor,.58f,r.seed,age,far);
            }
            else
            {
                float fade=1-f*f;
                for(int i=0;i<(far?2:4);i++)
                {
                    float a=r.seed+2.4f*i;
                    var p=floor+Radial(a)*(.46f*f)+Vector3.up*(.12f+.14f*Sin(a))*(1-Exp(-7*f));
                    var color=Hex(snow?0xE0F6FF:i%2==0?0xDA9957:0xF0C582,.64f*fade);
                    if(far)pen.MapSmoke(p,.15f,color);
                    else pen.Puff(p,.067f+.13f*f,a+f,color);
                }
            }
        }

        void FlakBurst(in AirRound r,float t,bool far)
        {
            // Alternate compact and full bursts to leave gaps around the aircraft.
            bool full=(r.index&1)!=0;
            float size=full?1:.59f;
            var p=r.goal;
            float f=t/(full?FlakLife:.51f);
            if(f>=1)return;
            float spread=1-Pow(1-f,5);
            float fade=SmoothStep(0,1,t*20)*(1-f*f);
            var center=p+new Vector3(-.13f,.42f,.083f)*f;
            for(int i=0;i<(far?2:full?6:3);i++)
            {
                float phase=r.seed+i*2.4f;
                var dir=Radial(phase)+Vector3.up*(.67f*Sin(phase*3));
                var q=center+dir*(size*spread*(i==0?0:.19f));
                float radius=size*(.039f+.14f*spread+.064f*f)*(1+.18f*Cos(phase*2));
                var color=Hex(i%3==0?0x12131A:i%3==1?0x26262B:0x39373B,fade*(far?.86f:.7f));
                if(far)pen.MapSmoke(q,radius*1.28f,color);
                else pen.Puff(q,radius,phase+f*1.8f,color);
            }
            float heat=Clamp01(1-t/.153f);
            if(heat>0)
            {
                float hot=size*heat;
                if(far)pen.MapFlash(p,hot*.29f);
                else
                {
                    Illuminate(p,.38f*hot);
                    pen.Glow(p,.59f*hot,Hex(0xFF630D,.93f));
                    pen.Burst(p,.35f*hot,Hex(0xFF7D0D),8,r.seed+t,.27f);
                    pen.Burst(p,.20f*hot,Hex(0xFFE056),6,-r.seed,.48f);
                    pen.Burst(p,.092f*hot,Hex(0xFFFFE6),5,r.seed,.66f);
                }
            }
            if(t>=.41f)return;
            for(int i=0;i<(far?4:full?13:7);i++)
            {
                float phase=r.seed+i*2.4f;
                float u=t/(.31f+.096f*Cos(phase*4));
                if(u>=1)continue;
                var v=Radial(phase)*(.54f+.25f*Sin(phase*3))+Vector3.up*(.25f+.72f*Cos(phase*5));
                var spark=p+size*u*(v*(2-u)-Vector3.up*(.67f*u));
                var tail=spark-size*Min(.18f,u)*(v*(2-2*u)-Vector3.up*(1.34f*u));
                pen.Ray(tail,spark,(far?.044f:.026f)*size*(1-u),Hex(0xFF780C,1-u*u));
                if(far)continue;
                pen.Glow(spark,.089f*size*(1-u),Hex(0xFF9C10,.83f*(1-u)));
                pen.Chip(spark,.019f*size*(1-u),phase+u*9,Hex(0xFFFF9B,1-u*u));
            }
        }
    }
}
