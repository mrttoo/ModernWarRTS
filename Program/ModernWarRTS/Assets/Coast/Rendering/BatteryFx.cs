using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        void HeavyDischarge(Actor a,in Discharge shot,float age,bool snow,bool far)
        {
            bool hunter=a.kind==Kind.Destroyer;
            float size=shot.scale;
            var axis=a.model.Bore(0);
            var side=Vector3.Cross(axis,Vector3.up).normalized;
            // The brake travels with the recoiling barrel. Detached gas and
            // displaced soil stay at the firing position.
            if(age<.155f&&!far)
            {
                float heat=1-age/.155f;
                var vent=a.model.Muzzle-axis*(hunter?.09f:.15f)*a.T.localScale.x;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var exhaust=(side*sign-axis*.27f)*((hunter?.68f:.48f)*size*heat);
                    pen.Ray(vent+exhaust,vent,.12f*size*heat,Hex(0xFF5711,heat));
                    pen.Ray(vent+exhaust*.72f,vent,.066f*size*heat,Hex(0xFFD248,heat));
                    pen.Glow(vent+exhaust*.47f,.24f*size*heat,Hex(0xFF8716,.76f*heat));
                }
            }
            if(age<.42f&&shot.dust)
            {
                float f=age/.42f;
                pen.Ring(shot.ground,size*(.25f+1.12f*(1-Pow(1-f,3))),size*.06f*(1-f),
                    Hex(snow?0xD5F5FF:0xFFD79E,.54f*(1-f)),0,far?14:32);
            }
            if(far)return;
            side=Vector3.Cross(shot.bore,Vector3.up).normalized;
            for(int i=0;i<12;i++)
            {
                float t=(age-.011f*i)/.91f;
                if(t<=0||t>=1)continue;
                float phase=shot.seed+2.4f*i;
                float drift=1-Pow(1-t,5);
                float spread=(hunter?.72f:.55f)+.22f*Cos(phase);
                var jet=side*((i%2==0?1:-1)*spread)-shot.bore*(.07f+.12f*Sin(phase));
                var p=shot.muzzle+size*(jet*drift+Vector3.up*(.43f*t+.17f*t*t));
                float radius=size*(.06f+.115f*drift+.087f*t)*(1+.23f*Sin(phase));
                pen.Puff(p,radius,phase+t,Hex(i%3==0?0x83828A:0xD0CDC6,.65f*(1-t)*SmoothStep(0,1,t*13)));
            }
        }

        void HeavyShell(in Trail shot,float t,float fade,bool far)
        {
            if(t<=0||fade<=0)return;
            var tip=shot.At(t);
            var delta=tip-shot.start;
            float length=delta.magnitude;
            if(length<.001f)return;
            var axis=delta/length;
            bool hunter=shot.weapon==Kind.Destroyer;
            int color=hunter?0xFFB329:0xFF6711;
            float heat=fade*fade;
            pen.Line(shot.start,tip,far?.081f:.044f,Hex(color,.65f*heat),true);
            pen.Line(shot.start,tip,far?.039f:.019f,Hex(0xFFEBA4,.82f*heat),true);
            if(!far)
            {
                // Keep each wisp on a fixed point of the travelled segment.
                int count=Clamp(CeilToInt(Vector3.Distance(shot.start,shot.goal)*4),5,36);
                for(int j=1;j<count;j++)
                {
                    float u=j/(float)count;
                    if(u>=t)break;
                    float phase=shot.start.x+j*2.4f;
                    float age=(t-u)*.33f+1-fade;
                    var p=shot.At(u)+age*(Vector3.up*.19f+Radial(phase)*.072f);
                    pen.Puff(p,(.025f+.096f*age)*(1+.26f*Sin(phase)),phase+age,Hex(0xECE5D4,.59f*fade));
                }
            }
            if(t>=1||fade<1)return;
            var tail=tip-axis*Min(length,hunter?1.67f:1.29f);
            pen.Wisp(tail,tip,.14f,Hex(color,.81f));
            pen.Ray(tail,tip,.083f,Hex(color));
            if(far){pen.MapFlash(tip,.136f);return;}
            var rear=tip-axis*Min(.21f,length);
            pen.Glow(rear,.31f,Hex(color,.89f));
            pen.Line(rear,tip,.095f,Hex(0x303448),true);
            pen.Line(rear,Vector3.Lerp(rear,tip,.43f),.084f,Hex(0xFFF6BE),true);
            pen.Ray(tip,Vector3.Lerp(rear,tip,.64f),.049f,Hex(0xFFAB24));
        }

        void HeavyImpact(Vector3 floor,Vector3 core,float size,float age,float seed,bool snow,bool far)
        {
            float f=age/.83f;
            float front=1-Pow(1-f,4);
            float fade=(1-f)*(1-f);
            pen.Ring(floor,size*(.19f+1.77f*front),size*.115f*fade,
                Hex(snow?0xD9F4FF:0xFFE2A3,.72f*fade),.055f*fade,far?16:42);
            if(age<.26f)
            {
                float heat=1-age/.26f;
                pen.Glow(core,size*1.56f*heat,Hex(0xFF7411,.84f*heat));
                pen.Burst(core,size*.89f*heat,Hex(0xFFAA24,heat),10,seed,.28f);
                pen.Burst(core,size*.54f*heat,Hex(0xFFFBD7,heat),7,-seed,.51f);
            }
            // Ejecta arc above the fireball, losing speed and light as they fall.
            for(int j=0;j<(far?7:24);j++)
            {
                float phase=seed+j*2.4f;
                float t=age/(.61f+.21f*Sin(phase*4));
                if(t>=1)continue;
                var outwards=Radial(phase)*(.86f+.67f*Sin(phase*3));
                var up=Vector3.up*(2.78f+1.87f*Cos(phase*5));
                var point=core+size*t*(outwards+up*(1-t));
                var tail=point-size*Min(t,.115f)*(outwards+up*(1-2*t));
                pen.Ray(tail,point,size*(far?.041f:.024f)*(1-t),Hex(0xFF6B12,1-t*t));
                if(far)continue;
                pen.Glow(point,size*.101f*(1-t),Hex(0xFFA52A,.85f*(1-t)));
                pen.Chip(point,size*.025f*(1-t),phase+t*15,Hex(0xFFF5AC,1-t*t));
            }
        }
    }
}
