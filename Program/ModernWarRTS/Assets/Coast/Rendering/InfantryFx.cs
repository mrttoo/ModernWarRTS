using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        // A volley remains one simulation event. Each rifle samples its own
        // animated muzzle and ejection port when its turn to fire arrives.
        struct RifleRound
        {
            public int shooter,member,contact;
            public bool aimed,missed,enemy;
            public Kind target;
            public Vector3 goal,muzzle,port,axis;
            public float time,seed,scale,floor;
        }
        readonly List<RifleRound> rounds=new(64);
        const float BulletFlight=.16f;

        void RifleVolley(Actor a,int id,float now,bool aimed=false,Vector3 goal=default,
                         StrategyUnit target=null,bool missed=false)
        {
            for(int i=0;i<a.model.Marchers;i++)
                rounds.Add(new RifleRound{shooter=id,member=i,time=now+i*UnitModel.VolleyDelay,
                    seed=id*2.47f+a.shot*1.79f+i*2.4f,aimed=aimed,goal=goal,missed=missed,
                    contact=target?.id??0,target=target?.kind??Kind.HQ,enemy=a.campaignUnit?.team==2});
        }

        void DrawRifleRounds(float now,StrategyMatch match)
        {
            for(int i=rounds.Count-1;i>=0;i--)
            {
                var r=rounds[i];
                float t=now-r.time;
                if(t<0)continue;
                if(t>=.68f||!present.Contains(r.shooter))
                {
                    rounds[i]=rounds[rounds.Count-1];
                    rounds.RemoveAt(rounds.Count-1);
                    continue;
                }
                var a=actors[r.shooter];
                if(r.scale==0)
                {
                    r.scale=a.T.localScale.x;
                    r.muzzle=a.model.RifleTip(r.member);
                    r.port=a.model.EjectionPort(r.member);
                    r.axis=a.model.Bore(r.member);
                    r.floor=GroundBelow(a.T.position,match)+.035f;
                    if(r.aimed)AimBullet(ref r,match);
                    rounds[i]=r;
                }
                bool far=a.model.DetailTier==2;
                if(match==null||ShipView||mapFootprint.Contains(new Vector2(r.muzzle.x,r.muzzle.z)))
                {
                    if(t<.093f)RifleFlash(a.model,r,t/.093f,far);
                    if(!far&&t>.012f)
                    {
                        RifleSmoke(r,t);
                        EjectBrass(r,t-.012f);
                    }
                }
                if(r.aimed&&t<BulletFlight+.024f)
                    BulletStreak(r.muzzle,Vector3.Lerp(r.muzzle,r.goal,t/BulletFlight),r.enemy,far);
            }
        }

        void AimBullet(ref RifleRound shot,StrategyMatch match)
        {
            var point=shot.goal;
            bool dirt=shot.missed||shot.target is Kind.Infantry or Kind.Medic;
            float scale=1;
            Transform hull=null;
            if(!shot.missed&&shot.contact!=0&&present.Contains(shot.contact))
            {
                var victim=actors[shot.contact];
                scale=victim.T.localScale.x;
                point=victim.T.position+Vector3.up*(Height(shot.target)*.36f);
                if(Rules.Armor(shot.target)||shot.target==Kind.Destroyer)hull=victim.T;
            }
            var direction=point-shot.muzzle;
            direction.y=0;
            direction.Normalize();
            var across=Vector3.Cross(direction,Vector3.up);
            if(hull&&direction.sqrMagnitude>.5f)
            {
                // Clip the incoming ray against the rotated hull. Vary the
                // contact along the face without pushing it inside the mesh.
                var local=hull.InverseTransformDirection(direction);
                float extent=1/Max(Abs(local.x)/.425f,Abs(local.z)/.311f);
                var plate=-local*extent;
                float offset=.14f*Sin(shot.seed);
                if(Abs(local.x)*.311f>Abs(local.z)*.425f)
                    plate.z=Clamp(plate.z+offset,-.26f,.26f);
                else plate.x=Clamp(plate.x+offset,-.37f,.37f);
                plate.y=.316f+.068f*Cos(shot.seed*3);
                point=hull.TransformPoint(plate);
            }
            else if(!dirt)
            {
                point+=across*(Sin(shot.seed)*.09f*scale);
                if(!Rules.Air(shot.target))point-=direction*(.31f*scale);
                point.y+=.062f*Cos(shot.seed*3);
            }
            else
            {
                point+=across*(Sin(shot.seed)*.135f*scale);
                if(!shot.missed)point-=direction*.12f;
            }
            var tile=TileBelow(point,match);
            bool wet=dirt?tile?.terrain==GroundType.Water:Rules.Sea(shot.target);
            float ground=tile?.center.y??0;
            if(dirt)point.y=ground+.044f;
            shot.goal=point;
            // The first round owns the original hit sound. Secondary flashes
            // do not add damage, camera shake or duplicate impact sounds.
            blasts.Add(new Blast{p=point,birth=shot.time+BulletFlight,seed=shot.seed,bullet=true,
                triggered=shot.member!=0,target=dirt?Kind.Infantry:shot.target,
                groundY=ground,snow=match.Region==2,sea=wet,air=Rules.Air(shot.target),
                incoming=Atan2(direction.z,direction.x)});
        }

        void RifleFlash(UnitModel model,in RifleRound r,float t,bool far)
        {
            var tip=model.RifleTip(r.member);
            var axis=model.Bore(r.member);
            float heat=1-t*t;
            float size=r.scale*heat;
            var core=tip+axis*(size*.071f);
            if(far){pen.MapFlash(core,size*.115f);return;}
            Illuminate(core,.165f*size);
            pen.Glow(core,size*.218f,Hex(0xFF8311,.71f*heat));
            pen.Ray(tip+axis*(size*.293f),tip,.057f*size,Hex(0xFF8912,heat));
            pen.Burst(core,.104f*size,Hex(0xFFB31C,heat),6,r.seed+t*.5f,.43f);
            pen.Burst(core,.064f*size,Hex(0xFFFFCE,heat),5,-r.seed,.58f);
        }

        void RifleSmoke(in RifleRound r,float age)
        {
            var side=Vector3.Cross(r.axis,Vector3.up);
            for(int j=0;j<4;j++)
            {
                float t=(age-.025f*j-.018f)/.54f;
                if(t<=0||t>=1)continue;
                float phase=r.seed+j*2.4f;
                float drift=1-Pow(1-t,4);
                var p=r.muzzle+r.scale*(r.axis*(.041f+drift*(.31f-.069f*j))+
                    side*(.066f*Sin(phase+t*2)*drift)+Vector3.up*t*(.31f+.11f*Cos(phase)));
                float radius=r.scale*(.023f+.055f*drift+.035f*t);
                float fade=SmoothStep(0,1,t*10)*(1-t);
                pen.Puff(p,radius,phase+t*1.7f,Hex(j%2==0?0xCFD7DD:0xF3F2E8,.49f*fade));
            }
        }

        void EjectBrass(in RifleRound r,float t)
        {
            var side=Vector3.Cross(Vector3.up,r.axis).normalized;
            var drift=side*(.87f+.19f*Sin(r.seed))-r.axis*.36f;
            drift.y=0;
            float h=Max(0,r.port.y-r.floor);
            float speed=1.6f+.27f*Cos(r.seed);
            const float gravity=12;
            float first=(speed+Sqrt(speed*speed+2*gravity*h))/gravity;
            float after=Max(0,t-first);
            float y=after>0?Max(0,after*(.91f-.5f*gravity*after)):h+t*(speed-.5f*gravity*t);
            var p=r.port+drift*(r.scale*(Min(t,first)+.4f*Min(after,.16f)));
            p.y=r.floor+y;
            float spin=r.seed+34*Min(t,first+.15f);
            float fade=SmoothStep(1,0,(t-.48f)/.18f);
            pen.Brass(p,spin,.031f*r.scale,fade);
        }

        void BulletStreak(Vector3 origin,Vector3 tip,bool enemy,bool far,float size=1)
        {
            var travel=tip-origin;
            if(travel.sqrMagnitude<.00001f)return;
            var tail=tip-Vector3.ClampMagnitude(travel,(far?.92f:.73f)*size);
            var ink=Hex(enemy?0xFF631C:0xFFB32C);
            pen.Wisp(tail,tip,(far?.031f:.019f)*size,ink);
            pen.Line(Vector3.Lerp(tail,tip,.44f),tip,(far?.023f:.012f)*size,Hex(0xFFFCD1),true);
            if(far)return;
            ink.a=.28f;
            pen.Wisp(origin,tip,.012f,ink);
            pen.Glow(tip,.077f*size,Hex(0xFFD149,.83f));
        }

        void RifleImpact(in Blast hit,float t,bool far)
        {
            if(t<0)return;
            var p=hit.p;
            bool ground=hit.target is Kind.Infantry or Kind.Medic;
            if(ground||hit.sea)
            {
                p.y=hit.groundY+.04f;
                float f=t/.47f;
                float fade=1-f*f;
                bool pale=hit.snow||hit.sea;
                for(int j=0;j<(far?3:6);j++)
                {
                    float a=hit.seed+j*2.4f;
                    var d=Radial(a);
                    var q=p+d*(f*.21f)+Vector3.up*((.32f+.18f*Sin(a*3))*(1-Pow(1-f,4)));
                    var tint=Hex(pale?0xD5F5FF:j%2==0?0xD79950:0xF7D395,.66f*fade);
                    float radius=.041f+.099f*f;
                    if(far)pen.MapSmoke(q,radius,tint);
                    else pen.Puff(q,radius,a+f,tint);
                    if(f<.7f)
                    {
                        var chip=p+f*(d*.53f+Vector3.up*((.7f-f)*(2.6f+1.3f*Sin(a))));
                        pen.Wisp(Vector3.Lerp(p,chip,.46f),chip,.013f,tint);
                        if(!far)pen.Chip(chip,.022f*(1-f),a+9*f,Hex(pale?0xF1FCFF:0x935323,fade));
                    }
                }
                return;
            }
            if(t>=.28f)return;
            float flash=Clamp01(1-t/.15f);
            if(flash>0)
            {
                Illuminate(p,.26f*flash);
                pen.Glow(p,.34f*flash,Hex(0xFF9813,.92f));
                pen.Burst(p,.212f*flash,Hex(0xFF9E18),7,hit.seed+t,.28f);
                pen.Burst(p,.137f*flash,Hex(0xFFFEE3),6,-hit.seed,.44f);
            }
            var back=-Radial(hit.incoming);
            for(int j=0;j<(far?5:11);j++)
            {
                float a=hit.seed+j*2.4f;
                float f=t/(.204f+.073f*Sin(a*5));
                if(f>=1)continue;
                var v=back*.54f+Radial(a)*.59f+Vector3.up*(.58f+.61f*Cos(a*3));
                var q=p+f*(v-Vector3.up*(.64f*f));
                if(q.y<hit.groundY)continue;
                var tail=q-(v-Vector3.up*(1.28f*f))*Min(f,.38f*(1-f));
                pen.Ray(tail,q,(far?.036f:.024f)*(1-f),Hex(0xFF770C,1-f*f));
                if(!far)
                {
                    pen.Glow(q,.082f*(1-f),Hex(0xFFBE27,.92f*(1-f)));
                    pen.Chip(q,.02f*(1-f),a+t*19,Hex(0xFFEA72,1-f*f));
                }
            }
        }
    }

    sealed partial class Signals
    {
        internal void Brass(Vector3 p,float spin,float size,float fade)
        {
            var axis=Disc(spin)*size;
            var rim=Disc(spin+PI*.5f)*(size*.42f);
            Quad(p-axis-rim,p-axis+rim,p+axis+rim,p+axis-rim,Hex(0xBE6914,fade));
            Quad(p-axis,p-axis+rim,p+axis+rim,p+axis,Hex(0xFFE072,fade));
            var lip=axis*.66f;
            rim*=1.16f;
            Quad(p-lip-rim,p-lip+rim,p-axis+rim,p-axis-rim,Hex(0xFFF3B2,fade));
        }
    }
}
