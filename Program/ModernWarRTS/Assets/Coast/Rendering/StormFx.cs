using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        float stormHit=-100;
        void StormFx(Battle b,float aftermath)
        {
            if(b.Boss==null)return;
            var origin=Anchor(b,b.Boss);
            var core=origin+Vector3.up*2.12f;
            bool rapid=b.Boss.hp<=b.Boss.maxHp/2;
            if(!b.Boss.alive)
            {
                if(!b.Won)return;
                float sink=aftermath/SinkTime;
                if(sink<.94f&&actors.TryGetValue(b.Boss.id,out var fort))
                {
                    present.Add(b.Boss.id);
                    fort.T.position=origin-Vector3.up*(3.3f*sink*sink);
                    fort.T.rotation=Quaternion.Euler(-18*sink,176-14*sink,-29*sink*sink);
                }
                for(int i=0;i<7;i++)
                {
                    float age=aftermath-i*.107f;
                    if(age>=0&&age<1.36f)ImpactFx(new Blast{p=origin+Radial(i*2.4f)+Vector3.up*.56f,
                        seed=i*2.4f,sea=true,kill=true,size=.77f},age);
                }
                Splash(origin,1.6f,4,aftermath);
                return;
            }
            float speed=rapid?8:4;
            int tint=b.FocusStrike?0xFF531C:0xFFBD21;
            float pulse=.52f+.43f*Sin(playTime*speed);
            pen.Glow(core,.62f+.25f*pulse,Hex(rapid?0xFF4608:0xFFD739,.67f));
            for(int i=0;i<6;i++)
            {
                var d=Radial(i*PI/3+playTime*speed*.13f);
                var p=core+d*.71f;
                pen.Ray(p,p+d*.28f,.043f,Hex(0xFFCD32,pulse));
                if(rapid)pen.Glow(origin+d*2+Vector3.up*.32f,.42f,Hex(0xFF3009,.61f));
            }
            if(b.WarningTime>0)
            {
                float f=Clamp01(1-(b.WarningTime-(playTime-b.Time))/1.5f);
                for(int i=0;i<8;i++)
                {
                    var dir=Radial(PI*i/4+playTime);
                    var p=warningAt+dir*(1.31f+.14f*pulse);
                    pen.Ray(p+dir*.27f,p,.092f,Hex(tint));
                }
                var contact=warningAt+Vector3.up*.22f;
                pen.Glow(contact,.63f,Hex(tint,.56f*f));
                pen.Line(core,contact,.017f+.013f*pulse,Hex(tint,.75f*f),true);
                for(int i=0;i<3;i++)
                {
                    float k=Repeat(f*2+i*.333f,1);
                    var p=Vector3.Lerp(core,contact,k);
                    pen.Ray(p+(core-contact)*.08f,p,.068f,Hex(tint,Sin(PI*k)));
                }
                if(f>.88f)Arc(core,contact,tint,(f-.88f)*8);
            }
            else if(lastWarning>0)stormHit=b.Time;
            float t=playTime-stormHit;
            if(t<.67f)
            {
                float power=1-t/.67f;
                if(t<.24f)Arc(core,warningAt,tint,1-t/.24f);
                var q=warningAt+Vector3.up*.13f;
                pen.Glow(q,1.47f*power,Hex(tint,power));
                pen.Ring(q,1.65f-.85f*power*power,.14f*power,Hex(tint,power),.18f*power,16);
                for(int j=0;j<8;j++)pen.Ray(q,q+Radial(j*PI/4)*(1.53f-.54f*power),.074f*power,Hex(tint,power));
            }
        }

        void Arc(Vector3 from,Vector3 to,int tint,float power)
        {
            var last=from;
            for(int i=1;i<=17;i++)
            {
                var p=Vector3.Lerp(from,to,i/17f);
                if(i<17)p+=Radial(5*i+playTime*48)*.19f+Vector3.up*(.19f*Sin(i*11+playTime*37));
                pen.Line(last,p,.14f,Hex(tint,power*.79f),true);
                pen.Line(last,p,.05f,Hex(0xFFFFDE,power),true);
                last=p;
            }
        }
    }
}
