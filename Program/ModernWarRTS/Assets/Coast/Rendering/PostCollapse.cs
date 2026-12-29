using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        sealed class PostFailure
        {
            internal float birth;
            internal int fired;
        }
        internal bool PostCollapsing {get;private set;}
        Mesh masonry;

        void UpdatePost(StrategyMatch match,StrategyBase site,Actor a,float dt,int id)
        {
            bool seen=site.team!=0&&match.Visible(site.tile);
            // Older rooms can spend their last gold without taking a hit.
            bool breached=seen&&site.HP==0&&(match.BaseHealthEnabled||
                site.hitUntil>match.Ticks||a.model.IsRuin);
            if(!breached)
            {
                a.failure=null;
                a.model.RestorePost();
            }
            else if(a.failure==null&&!a.model.IsRuin)
            {
                if(a.observedPostTeam==site.team)
                {
                    float delay=0;
                    foreach(var u in match.Units)
                    {
                        if(u.lastBase!=site||!match.Spotted(u)||match.Ticks-u.lastShotTick>2)continue;
                        delay=Max(delay,StrategyFlightTime(u.kind)-(match.Ticks-u.lastShotTick)/(float)Battle.Hz);
                    }
                    a.failure=new PostFailure{birth=clock+delay};
                }
                else
                {
                    // Joining a match or revealing a damaged site must not replay its destruction.
                    a.model.BreakPost(false);
                    a.model.CollapsePost(3);
                }
            }
            a.observedPostTeam=seen&&site.HP>0?site.team:0;
            if(!a.model.IsRuin)
            {
                a.model.SetPostCondition(site.HP>=site.MaxHP);
                a.model.FlyStandards(clock,dt,id);
            }
        }

        // Local roof and wall positions, followed by the ignition time.
        static readonly Vector4[] postBursts={
            new(-.61f,.44f,.27f,0),new(.49f,.52f,.38f,.37f),
            new(-.13f,.92f,-.09f,.81f),new(-.46f,.28f,-.46f,1.17f),
            new(.48f,.35f,-.16f,1.53f),new(.07f,.23f,.24f,2.03f)
        };

        void DrawPostFailures(StrategyMatch match)
        {
            PostCollapsing=false;
            foreach(var site in match.Bases)
            {
                var a=actors[-1-site.tile.id];
                var state=a.failure;
                if(state==null)continue;
                float age=clock-state.birth;
                if(age<0){PostCollapsing=true;continue;}
                if(!a.model.IsRuin)a.model.BreakPost(age<2.65f);
                a.model.CollapsePost(age);
                if(age>=14){a.failure=null;continue;}
                PostCollapsing=true;
                if(age>8.5f)continue;
                var root=a.T;
                var floor=root.position;
                var scale=root.localScale.x;
                bool far=a.model.DetailTier==2;
                for(int j=0;j<postBursts.Length;j++)
                {
                    var b=postBursts[j];
                    float t=age-b.w;
                    if(t<0)break;
                    var p=root.TransformPoint(b.x,b.y,b.z);
                    bool major=j==2||j==5;
                    float seed=site.tile.id*.79f+j*2.4f;
                    if(state.fired<=j)
                    {
                        state.fired=j+1;
                        if(t<.25f)
                        {
                            CombatAudio?.SecondaryExplosion(p,major?2:j);
                            AddShock(p,major?74:43);
                        }
                        if(t<1.4f)ScatterMasonry(a,p,state.birth+b.w,site.tile.id+j*31,major,far);
                    }
                    if(t>=1.67f)continue;
                    float size=scale*(major?1.09f:.74f);
                    ImpactSmoke(p,size,seed,t,1.67f,far);
                    if(t<.69f)Fireball(p,size,seed,t,far);
                    if(t<.82f&&major)HeavyImpact(floor+Vector3.up*.036f,p,size,t,seed,match.Region==2,far);
                }
                float descent=SmoothStep(0,1,(age-1.2f)/1.21f);
                for(int j=0;j<(far?1:3);j++)
                {
                    var b=postBursts[j];
                    float t=age-b.w;
                    if(t<=0)continue;
                    var p=root.TransformPoint(b.x*.83f,Lerp(b.y,.18f,descent),b.z);
                    float flame=SmoothStep(0,1,t/.27f)*SmoothStep(1,0,(age-4.1f-j*.31f)/1.15f);
                    float soot=SmoothStep(1,0,(age-5.1f)/3.4f);
                    DrawFireAndSmoke(p,t,scale*(j==2?1.58f:1.23f),site.tile.id+j*2.4f,j==0,far,flame,soot);
                }
                for(int j=0;j<3;j++)
                {
                    float t=(age-1.13f-.47f*j)/1.49f;
                    if(t<0||t>=1)continue;
                    var dust=new Discharge{ground=root.TransformPoint((j-1)*.38f,.041f,0),
                        scale=scale*(1.41f+.19f*j),seed=site.tile.id+2.4f*j};
                    BlastDust(dust,t,match.Region==2,far);
                }
            }
        }

        Mesh MasonryMesh()
        {
            if(!masonry)
            {
                var m=new ModelGeometry();
                m.Plan(0,.107f,0x77716B,(-.14f,-.064f),(.127f,-.08f),(.092f,.092f),(-.083f,.071f));
                m.Plan(.056f,.021f,0xC4B095,(-.14f,-.064f),(.127f,-.08f),(.092f,.092f),(-.083f,.071f));
                m.Rod(new(-.08f,.02f,0),new(-.18f,.064f,.036f),.012f,0x363741,5);
                masonry=m.Build("Broken masonry");
            }
            return masonry;
        }

        void ScatterMasonry(Actor a,Vector3 p,float when,int seed,bool major,bool far)
        {
            var chunk=MasonryMesh();
            for(int j=0;j<(far?2:major?8:5)&&flying<DebrisLimit;j++)
            {
                ThrowPiece(a.T,chunk,when,seed,j,far);
                var f=debris[flying-1];
                float size=a.T.localScale.x;
                f.center=p;
                f.scale*=.77f+.44f*Sin(seed+j);
                f.vel*=.62f+.28f*size;
                if(j>1)continue;
                f.weight=.28f;
                f.vel.x*=.54f;
                f.vel.z*=.54f;
                f.life=10.3f+.8f*Cos(seed+j);
                f.fireSeconds=f.fireScale=0;
            }
        }
    }
}
