using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        // The lethal hit already resolved damage. These secondary flashes only
        // animate the exposed fittings as the hull rolls and loses headway.
        static readonly Vector3[] deckSites={
            new(.51f,.28f,.06f),new(-.59f,.25f,-.09f),new(.08f,.48f,-.11f),
            new(.29f,.25f,.16f),new(-.22f,.36f,.11f),new(-.47f,.29f,-.12f)
        };

        void MagazineBursts(SinkingShip s,Transform body,float scale,float age,bool far)
        {
            for(int j=0;j<deckSites.Length;j++)
            {
                float start=j switch{0=>.52f,1=>1.23f,2=>2.16f,3=>3.31f,4=>s.fireSeconds*.54f,_=>s.fireSeconds*.79f};
                float elapsed=age-start;
                if(elapsed<0)break;
                var site=deckSites[j];
                site.z*=s.side;
                var p=body.TransformPoint(site);
                bool exposed=p.y>s.water+.39f*SeaWaves.Height(p,clock);
                if(s.nextBurst<=j)
                {
                    s.nextBurst=j+1;
                    if(elapsed<.24f&&exposed)
                    {
                        CombatAudio?.SecondaryExplosion(p,j);
                        AddShock(p,j==2?49:36);
                    }
                }
                if(elapsed>=1.29f||!exposed)continue;
                float size=scale*(j==2?.87f:j==5?.72f:.59f);
                float phase=s.seed*.75f+j*2.4f;
                ImpactSmoke(p,size,phase,elapsed,1.29f,far);
                if(elapsed>=.69f)continue;
                Fireball(p,size,phase,elapsed,far);
                if(far)continue;
                float flare=Clamp01(1-elapsed/.22f);
                if(flare>0)pen.Burst(p,size*.74f*flare,Hex(0xFFB536,flare),9,phase,.38f);
                for(int n=0;n<10;n++)
                {
                    float a=phase+n*2.4f;
                    float t=elapsed/(.53f+.15f*Sin(4*a));
                    if(t>=1)continue;
                    var outwards=Radial(a)*(.66f+.58f*Sin(3*a));
                    var lift=Vector3.up*(2.43f+1.24f*Cos(7*a));
                    var tip=p+size*t*(outwards+lift*(1-t)-Vector3.up*.52f*t);
                    if(tip.y<s.water)continue;
                    var tail=tip-size*Min(t,.14f)*(outwards+lift*(1-2*t)-Vector3.up*1.04f*t);
                    pen.Wisp(tail,tip,.034f*size,Hex(0xFF7513,1-t));
                    pen.Chip(tip,.048f*size,a+13*t,Hex(n%3==0?0x333540:0xFFDC62,1-t*t));
                }
            }
        }

        void FloodSpray(SinkingShip s,Vector3 surface,Vector3 along,Vector3 across,float scale,
            float age,float afterFire,bool far)
        {
            if(afterFire>=1.22f&&!s.swamped)
            {
                s.swamped=true;
                if(afterFire<1.52f)CombatAudio?.HullSplash(surface);
            }
            // The low gunwale dips under first. A fan of water runs back
            // from the bow to the propellers as the remaining air vents.
            for(int i=0;i<10;i++)
            {
                int pair=i/2;
                float side=(i%2==0?1:-1)*s.side;
                float begin=pair==0?s.fireSeconds*.59f:pair==1?s.fireSeconds*.81f:
                    s.fireSeconds+(pair-2)*.72f-.08f;
                float t=(age-begin-(i%2)*.17f)/1.12f;
                if(t<=0||t>=1)continue;
                var dir=across*side+along*(.35f-.17f*pair);
                var foot=surface+scale*(along*(.57f-.277f*pair)+dir*(.18f+.23f*t));
                foot.y+=.029f+.39f*SeaWaves.Height(foot,clock);
                float arc=4*t*(1-t);
                float h=scale*(.42f+.14f*pair)*arc;
                var offset=dir*scale*(.19f+.55f*t)*arc;
                var crest=foot+offset+Vector3.up*h;
                pen.WaterJet(foot,crest,offset,scale*(.11f+.12f*arc),arc);
                if(far)continue;
                for(int j=0;j<9;j++)
                {
                    float a=j*2.4f+i;
                    var q=crest+scale*arc*(Radial(a)*(.22f+.19f*t)+Vector3.up*.24f*Sin(a*3));
                    pen.Wisp(q-dir*.12f*scale-Vector3.up*h*.3f,q,.027f*scale,Hex(0xCCFAFF,arc));
                    pen.Puff(q,scale*(.036f+.025f*Cos(a*5)),a+t,Hex(0xF7FFFF,arc));
                }
            }
            float f=(afterFire-.93f)/2.5f;
            if(f<0||f>=1)return;
            var center=surface-along*(.23f*scale);
            center.y+=.03f+.39f*SeaWaves.Height(center,clock);
            float radius=scale*(.27f+1.69f*Sqrt(f));
            pen.Ring(center,radius,.061f*scale*(1-f),Hex(0xC2F6FF,.9f*(1-f)),.06f*(1-f),far?12:42);
            pen.Ring(center,radius*.72f,.036f*scale*(1-f),Hex(0xECFFFF,.72f*(1-f)),0,far?10:32);
        }
    }
}
