using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        const float FinalPlungeSeconds=2.5f;
        sealed class SinkingShip
        {
            internal Actor actor;
            internal Vector3 origin,drift;
            internal Quaternion heading,trim;
            internal float birth,water,side,lift,fireScale,fireSeconds;
            internal int seed,nextBurst;
            internal bool swamped;
        }
        readonly List<SinkingShip> sinkingShips=new();
        internal int SinkingCount=>sinkingShips.Count;

        void StartSinking(Actor a,float birth,int seed)
        {
            a.effectOwned=true;
            var body=a.model.Body;
            var profile=Rules.BlastFor(a.kind);
            var ship=new SinkingShip
            {
                actor=a,birth=birth,origin=a.T.position,heading=a.T.rotation,seed=seed,
                fireScale=WreckFireScale(profile),fireSeconds=profile.FireSeconds,
                water=stage==StrategyScene?a.campaignUnit.Position.y:Landscape.StageWater,
                drift=a.T.right*(.31f*a.move*a.T.localScale.x),
                side=(seed&1)==0?1:-1,trim=body.localRotation,lift=body.localPosition.y
            };
            sinkingShips.Add(ship);
            StartFlotsam(ship);
            a.move=0;
        }

        void RemoveShipwreck(int i)
        {
            var hull=sinkingShips[i].actor.model.Root;
            hull.SetActive(false);
            Object.Destroy(hull);
            sinkingShips.RemoveAt(i);
        }

        void ClearSinkingShips()
        {
            for(int i=sinkingShips.Count-1;i>=0;i--)RemoveShipwreck(i);
            flotsam.Clear();
        }

        void DrawSinkingShips(float now)
        {
            for(int i=sinkingShips.Count-1;i>=0;i--)
            {
                var s=sinkingShips[i];
                float age=Max(0,now-s.birth);
                float afterFire=age-s.fireSeconds;
                if(afterFire>=FinalPlungeSeconds+1){RemoveShipwreck(i);continue;}

                var a=s.actor;
                var body=a.model.Body;
                float scale=a.T.localScale.x;
                // Keep the stern exposed through the final damage pulse, then let it submerge.
                const float deckLimit=.62f;
                float t=afterFire<0?deckLimit*age/s.fireSeconds:Lerp(deckLimit,1,afterFire/FinalPlungeSeconds);
                float flood=t*t, plunge=flood*flood;
                var surface=s.origin+s.drift*(1-Exp(-age*1.4f));
                surface.y=s.water;
                // The ship is built along local +X. Lose headway, list to one side,
                // then take water over the bow and pull the stern down last.
                float settle=SmoothStep(0,1,age/1.3f);
                float wave=SeaWaves.Height(surface,clock);
                float roll=s.side*(7*settle+17*t+46*flood)+Sin(age*2.6f)*2.3f*settle*(1-t);
                float pitch=-22*flood+Sin(age*2)*1.5f*settle*(1-t);
                var keel=surface;
                keel.y+=Lerp(s.origin.y-s.water,0,settle)-scale*(.09f*t+.19f*flood+.94f*plunge);
                body.localPosition=Vector3.up*Lerp(s.lift,wave*(1-t)/scale,settle);
                body.localRotation=Quaternion.Slerp(s.trim,Quaternion.identity,settle);
                a.T.SetPositionAndRotation(keel,s.heading*Quaternion.AngleAxis(pitch,Vector3.forward)*
                    Quaternion.AngleAxis(roll,Vector3.right));
                SelectLod(a,keel,scale);
                if(t<.79f)ShipContact(a,.89f*scale*(1-.64f*flood),.24f*scale);
                var along=s.heading*Vector3.right;
                var across=s.heading*Vector3.forward;
                a.foam?.Draw(wash,surface-along*(.28f*scale),across,.235f*scale,now,0,
                    stage==StrategyScene?7.4f:3.6f);

                bool far=projection.Level(surface,1.35f*scale,1)==2;
                var stern=body.TransformPoint(-.36f,.42f,-s.side*.105f);
                var bow=body.TransformPoint(.43f,.29f,s.side*.073f);
                // Keep flames on exposed deck fittings. Residual smoke disperses
                // above the water after the corresponding fire has gone out.
                DeckFire(stern,s,scale,age,true,far);
                if(!far&&age>.52f)DeckFire(bow,s,scale,age,false,false,.52f);
                if(!far&&age>2.16f)
                    DeckFire(body.TransformPoint(.08f,.47f,-s.side*.09f),s,scale,age,false,false,2.16f);
                MagazineBursts(s,body,scale,age,far);
                ShipFoam(surface,along,across,scale,age,afterFire,far);
                FloodSpray(s,surface,along,across,scale,age,afterFire,far);
            }
        }

        void DeckFire(Vector3 deck,SinkingShip ship,float scale,float age,bool primary,bool far,float delay=0)
        {
            float clearance=deck.y-ship.water-.39f*SeaWaves.Height(deck,clock);
            float fire=SmoothStep(0,1,(ship.fireSeconds-age)/.5f)*
                SmoothStep(0,1,(age-delay)/.4f)*SmoothStep(0,1,clearance/(.13f*scale));
            float smoke=SmoothStep(0,1,(clearance/scale+.31f)/.39f);
            if(smoke<=0)return;
            deck.y=Max(deck.y,ship.water+.04f);
            DrawFireAndSmoke(deck,age-delay,scale*ship.fireScale*(primary?1.34f:.86f),ship.side*(primary?4.1f:1.7f)+delay,
                primary,far,fire,smoke);
        }

        void ShipFoam(Vector3 p,Vector3 along,Vector3 across,float scale,float age,float afterFire,bool far)
        {
            float washout=SmoothStep(0,1,(afterFire+.8f)/2.4f);
            float fade=SmoothStep(1,0,(afterFire-1.5f)/2);
            float ring=afterFire-1.05f;
            if(ring>=0&&ring<1&&seaHitCount<seaHits.Length)
                seaHits[seaHitCount++]=new Vector4(p.x,p.z,ring,.62f*scale);
            int count=far?8:26;
            for(int i=0;i<count;i++)
            {
                float a=i*2.4f;
                float t=Repeat(age*(.82f+.16f*Sin(a))+i*.618f,1);
                var dir=along*Cos(a)+across*Sin(a);
                var edge=along*(.78f*Cos(a))+across*(.235f*Sin(a));
                var q=p+scale*(edge*(1-washout)+dir*t*(.13f+.47f*washout)-along*(.2f*washout));
                q.y+=.028f+.39f*SeaWaves.Height(q,clock);
                float r=scale*(.048f+.073f*washout)*Sin(PI*t);
                var tint=Hex(0xC8F9FF,fade*(.53f+.27f*washout));
                if(far)pen.MapSmoke(q,r,tint);
                else
                {
                    pen.Puff(q,r,a+t,tint);
                    if(i%3==0)pen.Ring(q,scale*(.03f+.13f*t),.013f*scale,Hex(0xEDFFFF,fade*(1-t)),0,9);
                }
            }
        }
    }
}
