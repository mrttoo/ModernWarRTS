using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        // Only the flame follows the sliding barrel. Smoke and dust keep the
        // original firing pose even if the turret slews or the hull drives on.
        struct Discharge
        {
            public const float Lifetime=1.12f;
            public Vector3 muzzle,bore,ground,secondMuzzle;
            public float scale,seed;
            public bool dust;
        }

        void CaptureDischarge(Actor a,StrategyMatch match,float size,bool ground)
        {
            ref var shot=ref a.discharge;
            shot.muzzle=a.model.Muzzle;
            shot.bore=a.kind==Kind.Fighter?a.T.right:a.model.Bore(0);
            shot.scale=a.T.localScale.x*size;
            shot.seed=a.shot*1.71f+shot.muzzle.x*3;
            shot.ground=a.T.position;
            shot.dust=false;
            if(ground)
            {
                var tile=match==null?null:TileBelow(shot.ground,match);
                shot.ground.y=(tile?.center.y??GroundBelow(shot.ground,match))+.035f;
                shot.dust=shot.ground.y>=0&&tile?.terrain!=GroundType.Bridge;
            }
        }

        void DrawDischarge(Actor a,float age,bool fresh,StrategyMatch match)
        {
            if(fresh)CaptureDischarge(a,match,a.kind switch
            {
                Kind.Artillery=>1.23f,Kind.Heavy=>1.43f,Kind.Destroyer=>1.58f,Kind.Mortar=>.93f,_=>1
            },true);
            ref var shot=ref a.discharge;
            if(shot.scale<=0||age<0)return;
            if(match!=null&&!ShipView&&!mapFootprint.Contains(new Vector2(shot.ground.x,shot.ground.z)))return;
            bool far=a.model.DetailTier==2;
            bool heavy=UnitModel.IsHeavyCannon(a.kind);
            bool snow=match!=null?match.Region==2:Snow;
            float dustTime=heavy?.96f:.76f,flashTime=heavy?.19f:.135f;
            if(shot.dust&&age<dustTime)BlastDust(shot,age/dustTime,snow,far);
            if(age>.02f)GunSmoke(shot,heavy?age*.88f:age,far);
            if(age<flashTime)MuzzleFlame(a.model.Muzzle,a.model.Bore(0),shot.scale,age/flashTime,far);
            if(heavy)HeavyDischarge(a,shot,age,snow,far);
        }

        void MuzzleFlame(Vector3 tip,Vector3 axis,float size,float f,bool far)
        {
            var side=Vector3.Cross(axis,Vector3.up).normalized;
            float hot=1-f*f;
            float length=size*(.72f+.24f*Sin(f*PI*2))*hot;
            var core=tip+axis*(length*.24f);
            Illuminate(core,size*.61f*hot);
            if(far)
            {
                pen.MapFlash(core,.24f*size*hot);
                pen.Ray(tip+axis*length,tip,.095f*size*hot,Hex(0xFF9B1D,hot));
                return;
            }
            pen.Glow(core,size*.62f*hot,Hex(0xFF7411,.74f*hot));
            // Short lateral jets from the muzzle brake flank the forward plume.
            for(int sign=-1;sign<=1;sign+=2)
            {
                var jet=tip+length*(side*(sign*.45f)-axis*.08f);
                pen.Ray(jet,tip,.095f*size*hot,Hex(0xFF7613,hot));
                pen.Ray(tip+length*(axis*.72f+side*(sign*.21f)),tip,.087f*size*hot,Hex(0xFFAD13,hot));
            }
            pen.Ray(tip+axis*length,tip,.15f*size*hot,Hex(0xFF690C,hot));
            pen.Burst(core,.265f*size*hot,Hex(0xFFB114,hot),7,f*1.3f,.55f);
            pen.Ray(tip+axis*(length*.78f),tip,.087f*size*hot,Hex(0xFFE44F,hot));
            pen.Burst(core,.17f*size*hot,Hex(0xFFFCE0,hot),6,-f,.68f);
        }

        void GunSmoke(in Discharge shot,float age,bool far)
        {
            var side=Vector3.Cross(shot.bore,Vector3.up).normalized;
            int count=far?4:10;
            for(int i=0;i<count;i++)
            {
                float k=i/(float)(count-1);
                float t=(age-.022f-.16f*k)/(.93f-.13f*k);
                if(t<=0||t>=1)continue;
                float angle=shot.seed+i*2.4f;
                float drift=1-Pow(1-t,4);
                var v=shot.bore*(.075f+drift*(1.08f-.92f*k))+
                    side*(Sin(angle)*(.07f+.23f*drift))+
                    Vector3.up*(t*(.51f+.24f*Cos(angle))+.25f*t*t);
                var p=shot.muzzle+shot.scale*v;
                float radius=shot.scale*(.049f+.16f*drift+.079f*t)*(1+.16f*Cos(angle));
                float alpha=.62f*SmoothStep(0,1,t*11)*(1-t);
                var color=Hex(i%3==0?0x929498:i%3==1?0xE3E3DC:0xC2C3C1,alpha);
                if(far)pen.MapSmoke(p,radius,color);
                else pen.Puff(p,radius,angle+t*1.7f,color);
            }
        }

        void BlastDust(in Discharge shot,float t,bool snow,bool far)
        {
            int count=far?7:16;
            float expansion=1-Pow(1-t,3);
            float fade=SmoothStep(0,1,t*8)*(1-t*t);
            for(int i=0;i<count;i++)
            {
                float phase=shot.seed+i*2.4f;
                var dir=Radial(shot.seed+i*(2*PI/count)+.12f*Sin(phase));
                float strength=.74f+.24f*Vector3.Dot(dir,shot.bore);
                float radius=shot.scale*(.06f+.17f*expansion)*(.93f+.21f*Cos(phase));
                var p=shot.ground+shot.scale*(dir*(.33f+expansion*strength*(.85f+.22f*Sin(phase)))+
                    Vector3.up*(.025f+t*(.25f+.12f*Cos(phase))));
                var tint=Hex(snow?(i%2==0?0xE3F8FF:0xAAD1E8):(i%2==0?0xE3B16E:0xFBD796),.56f*fade);
                if(far)pen.MapSmoke(p,radius,tint);
                else
                {
                    pen.Puff(p,radius,phase-t,tint);
                    if(i%2==0&&t<.47f)
                    {
                        float flight=t/.47f;
                        var chip=p+shot.scale*flight*(dir*.24f+Vector3.up*((1-flight)*1.1f));
                        pen.Chip(chip,.029f*shot.scale*(1-flight),phase+flight*7,Hex(snow?0xD8F7FF:0x996130,1-flight));
                    }
                }
            }
        }
    }
}
