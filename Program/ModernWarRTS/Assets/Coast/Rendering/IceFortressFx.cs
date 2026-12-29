using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        internal const float SinkTime=1.52f;
        float surgeAt,iceImpact;
        bool targeting;
        Vector3 strike;
        readonly Vector3[] ports=new Vector3[2];

        void ResetIce()
        {
            surgeAt=iceImpact=-100;
            targeting=false;
        }
        // Read the edges from simulation ticks. A long frame must neither
        // duplicate the strike per victim nor lose it if the target moves.
        void TickIce(Battle b)
        {
            if(b.Boss==null)return;
            if(surgeAt<0&&b.Boss.alive&&b.Boss.hp<=b.Boss.maxHp/2)surgeAt=b.Time;
            if(targeting&&b.WarningTime<=0)
            {
                iceImpact=b.Time;
                strike=warningAt;
            }
            if(!targeting&&b.WarningTime>0)warningAt=Field.At(b.WarningPos);
            targeting=b.WarningTime>0;
        }
        void IceBattery(Actor a,Battle b,float arrival)
        {
            float age=playTime-arrival;
            bool surge=surgeAt>=0;
            float charge=b.WarningTime>0?SmoothStep(0,1,(1.5f-b.WarningTime+playTime-b.Time)*3):0;
            if(iceImpact>0&&playTime-iceImpact<.32f)charge=SmoothStep(1,0,(playTime-iceImpact)/.32f);
            var m=a.model;
            m.IceMounts(playTime,charge,surge);
            Vector3 p=a.T.position;
            Vector3 water=new(p.x,.063f,p.z);
            if(age<1.38f)
            {
                IceWave(water,age/1.38f,2.52f,34);
                Splash(water,1.37f,1,age);
            }
            float heat=playTime-surgeAt;
            if(heat<1.16f)IceWave(water,heat/1.16f,2.36f,24);
            var dome=m.Body.TransformPoint(0,1.33f,0);
            float pulse=.5f+.5f*Sin(playTime*(surge?11:5));
            pen.Glow(dome,.94f,Hex(surge?0xFF4516:0x2DBDFF,.23f+.21f*pulse));
            for(int i=0;i<2;i++)
            {
                var port=m.Battery(i+2,0);
                if(charge>0)pen.Glow(port,.49f*charge,Hex(0xFF8D19,.85f));
                if(b.WarningTime>1.06f)ports[i]=port;
            }
            if(!surge)return;
            for(int j=0;j<4;j++)
            {
                var vent=m.Body.TransformPoint((j<2?1:-1)*.42f,1.42f,(j%2==0?1:-1)*.41f);
                pen.Glow(vent,.36f,Hex(0xFF5010,.84f));
                var plume=vent+Vector3.up*(.19f+.19f*pulse)+Vector3.left*.098f;
                pen.Ray(plume,vent,.056f,Hex(0xFF6B00));
                for(int i=0;i<3;i++)
                {
                    float f=Repeat(.38f*i+playTime*1.21f+j*.17f,1);
                    pen.Puff(vent+new Vector3(-f*f*.51f,.76f*f,.07f*Sin(j+i)),.071f+.131f*f,
                        j+f,Hex(0x623846,.69f*(1-f)));
                }
            }
            // Fractured ice and hot vents mark the second phase between volleys.
            for(int i=0;i<16;i++)
            {
                var d=Radial(i*PI/8);
                var pt=water+d*(2.02f+.08f*Sin(i*4+playTime));
                var spike=(Vector3.up+d*.53f)*(.24f+.17f*Sin(i*5+playTime))*SmoothStep(0,1,heat*3);
                pen.Crystal(pt,spike,.106f,.09f*Sin(i),.91f);
            }
        }

        void IceSalute(UnitModel m,float age)
        {
            for(int i=0;i<2;i++)
            for(int j=0;j<2;j++)
            {
                float f=(age-i*.074f-j*.041f)/.263f;
                if(f<0||f>=1)continue;
                var d=m.BatteryAxis(i);
                var p=m.Battery(i,j==0?1:-1);
                float k=1-f;
                pen.Glow(p,.79f*k,Hex(0x16C8FF,.93f*k));
                pen.Ray(p+d*(.97f*k),p,.151f*k,Hex(0x16D2FF));
                pen.Burst(p+d*.12f,.317f*k,Hex(0x8FFAFF,k),7,f*1.1f,.42f);
                pen.Burst(p+d*.12f,.215f*k,White,6,f*2);
                Illuminate(p,.87f*k);
            }
        }

        void IceWave(Vector3 p,float f,float radius,int shards)
        {
            if(f<0||f>=1)return;
            float wave=1-Pow(1-f,3);
            pen.Ring(p,.27f+radius*wave,.13f*(1-f),Hex(0x60FBFF,1-f),.18f*(1-f),24);
            pen.Ring(p,.23f+radius*wave*.94f,.041f,Hex(0xE9FFFF,1-f),0,24);
            for(int i=0;i<shards;i++)
            {
                float a=i*2.4f;
                float t=Clamp01(f*(1.15f+.26f*Cos(i*7)));
                var d=Radial(a);
                var q=p+d*radius*(.22f+t*(.78f+.19f*Sin(i*11)));
                q.y+=radius*(.97f+.84f*Cos(a*4))*t*(1-t);
                var axis=(d*(.29f+t)+Vector3.up*(1.1f-t*1.62f))*(radius*.24f*(1-t));
                pen.Crystal(q,axis,radius*.063f*(1-t),t*4+a,.98f*(1-t*t));
                if(i%3==0)pen.Burst(q,.098f*(1-t),White,4,t*.95f,.23f);
            }
        }

        void FortressFx(Battle b,float aftermath)
        {
            if(b.Boss==null)return;
            if(b.WarningTime>0&&b.Boss.alive)
            {
                float seconds=Max(0,b.WarningTime-(playTime-b.Time));
                float blink=.56f+.44f*Sin(23*playTime);
                for(int i=0;i<8;i++)
                {
                    var d=Radial(i*PI/4);
                    var pt=warningAt+d*(1.25f+.15f*blink);
                    pen.Ray(pt+d*.22f,pt,.068f,Hex(0xFF4111));
                }
                for(int i=0;i<3;i++)
                {
                    float f=1-seconds/(1.07f-.15f*i);
                    if(f<=0)continue;
                    var start=ports[i%2];
                    var goal=warningAt+Radial(i*2.4f)*.28f;
                    var arc=new Trail{start=start,goal=goal,loft=1.16f+i*.23f,bend=(i-1)*.86f};
                    var tip=arc.At(f);
                    var prev=tip;
                    for(int n=1;n<=16;n++)
                    {
                        float k=n/16f;
                        var q=arc.At(Max(0,f-.34f*k));
                        pen.Line(prev,q,.084f*(1-k),Hex(0x107AFF,1-k),true);
                        pen.Line(prev,q,.037f*(1-k),Hex(0xB4FFFF,1-k),true);
                        if(n%2==0)pen.Puff(q,.056f+k*.064f,n+k,Hex(0xBCEBFF,.47f*(1-k)));
                        prev=q;
                    }
                    pen.Glow(tip,.27f,Hex(0x3CFFFF,.93f));
                    pen.Ray(arc.At(Max(0,f-.068f)),tip,.078f,Hex(0x36EBFF));
                }
            }
            float hit=playTime+aftermath-iceImpact;
            if(hit<1.02f)
            {
                IceWave(strike,hit/1.02f,1.45f,27);
                float crown=Sin(PI*Clamp01(hit/.8f));
                for(int i=0;i<13&&crown>0;i++)
                {
                    var dir=Radial(i*2.4f);
                    var q=strike+dir*(.77f+.36f*Sin(i*4));
                    var spike=(Vector3.up*(.86f+.43f*Sin(i*3))+dir*.42f)*crown;
                    pen.Crystal(q,spike,.139f*crown,.16f*Cos(i*7),.85f*crown);
                }
                if(hit<.32f)
                {
                    float k=1-hit/.32f;
                    pen.Glow(strike+Vector3.up*.22f,1.54f*k,Hex(0x14BCFF,.83f*k));
                    pen.Burst(strike+Vector3.up*.27f,.91f*k,Hex(0xC2FAFF,k),10,hit,.34f);
                    Illuminate(strike,1.44f*k);
                }
            }
            if(b.Boss.alive||!b.Won)return;
            var origin=Anchor(b,b.Boss);
            float t=aftermath/SinkTime;
            if(t<.93f&&actors.TryGetValue(b.Boss.id,out var fort))
            {
                present.Add(b.Boss.id);
                fort.T.position=origin-Vector3.up*(3.1f*t*t);
                fort.T.rotation=Quaternion.Euler(14*t,176+9*t,28*t*t);
            }
            for(int i=0;i<6;i++)
            {
                float age=aftermath-i*.119f;
                if(age<0||age>1.36f)continue;
                var pos=origin+Radial(i*2.4f)*1.09f+Vector3.up*(.45f+.36f*Cos(i*5));
                ImpactFx(new Blast{p=pos,size=.68f,kill=true,sea=true,seed=i*5},age);
            }
            origin.y=.077f;
            IceWave(origin,t,2.98f,51);
            if(aftermath>.36f)Splash(origin,1.49f,3,aftermath-.36f);
        }
    }
}
