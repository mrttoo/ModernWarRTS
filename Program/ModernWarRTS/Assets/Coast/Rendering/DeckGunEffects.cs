using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        void DrawDeckGun(Actor a,float age,bool fresh,StrategyMatch match)
        {
            bool twin=a.kind==Kind.Escort;
            ref var shot=ref a.discharge;
            if(fresh)
            {
                CaptureDischarge(a,match,a.kind==Kind.Frigate?1.06f:twin?.78f:.63f,false);
                shot.secondMuzzle=twin?a.model.OtherDeckMuzzle:shot.muzzle;
                // The expanding pressure front stays at the firing location
                // even when the vessel turns or moves away.
                shot.ground=(shot.muzzle+shot.secondMuzzle)*.5f;
                shot.ground.y=match==null?Landscape.StageWater:-.14f;
            }
            if(shot.scale<=0||age<0||age>=Discharge.Lifetime)return;
            if(match!=null&&!ShipView&&!mapFootprint.Contains(new Vector2(shot.ground.x,shot.ground.z)))return;
            bool far=a.model.DetailTier==2;
            if(age<.145f)
            {
                var axis=a.model.Bore(0);
                MuzzleFlame(a.model.Muzzle,axis,shot.scale,age/.145f,far);
                if(twin&&!far)MuzzleFlame(a.model.OtherDeckMuzzle,axis,shot.scale,age/.145f,false);
            }
            if(age>.022f)
            {
                GunSmoke(shot,age,far);
                if(twin&&!far)
                {
                    var other=shot;
                    other.muzzle=shot.secondMuzzle;
                    other.seed+=1.57f;
                    GunSmoke(other,age,false);
                }
            }
            if(age>.018f&&age<.84f)DeckSpray(shot,age-.018f,far,match);
        }

        bool OpenSea(Vector3 p,StrategyMatch match)
        {
            if(match!=null)return TileBelow(p,match)?.terrain==GroundType.Water;
            var (c,r)=Field.Pick(p,true);
            return c==0?Field.Sea:Stages.Get(stage).board[StageHex.Index(c,r)]==GroundType.Water;
        }

        void DeckSpray(in Discharge shot,float age,bool far,StrategyMatch match)
        {
            var axis=new Vector3(shot.bore.x,0,shot.bore.z).normalized;
            var side=Vector3.Cross(axis,Vector3.up);
            float size=shot.scale;
            // Two outward-curving sheets of foam, with a gap for the bow.
            int count=far?4:9;
            for(int s=-1;s<=1;s+=2)
            for(int i=0;i<count;i++)
            {
                float k=i/(float)(count-1);
                float seed=shot.seed+i*2.4f+s;
                float t=(age-.048f*k-.011f*(1+Sin(seed*4)))/(.66f+.075f*Cos(seed));
                if(t<=0||t>=1)continue;
                float spread=1-Pow(1-t,3);
                float fade=SmoothStep(0,1,t*14)*(1-t*t);
                float angle=.34f+1.63f*k+.068f*Sin(seed);
                var outward=axis*Cos(angle)+side*(s*Sin(angle));
                float radius=.18f+(.60f+.105f*Sin(seed*3))*spread;
                var p=shot.ground+size*(axis*.11f+side*(s*.23f)+outward*radius);
                if(!OpenSea(p,match))continue;
                p.y+=.033f+.39f*SeaWaves.Height(p,clock);
                var tangent=Vector3.Cross(outward,Vector3.up)*size*(.063f+.052f*spread);
                pen.Line(p-tangent,p+tangent,size*.044f*fade,Hex(0xCBFCFF,.65f*fade));
                float flight=t/(.42f+.12f*Sin(seed*3));
                if(flight<1)
                {
                    float lift=(1-Exp(-11*flight))*(1-flight*flight);
                    var fan=outward*(size*lift*(.14f+.24f*flight))+tangent*(lift*.83f*Sin(seed*2));
                    var crest=p+fan+Vector3.up*(size*lift*(.31f+.16f*Cos(seed)));
                    pen.WaterJet(p,crest,fan,size*(far?.127f:.092f)*(1-.67f*flight),1-flight*flight);
                }
                if(far)continue;
                pen.Wisp(p-outward*size*.21f,p,.091f*size,Hex(0x7CEAFF,.63f*fade));
                pen.Puff(p+tangent*Sin(seed*5),size*(.046f+.021f*Cos(seed))*fade,seed+t,Hex(0xE7FFFF,.81f*fade));
                for(int j=0;j<3;j++)
                {
                    float phase=seed+2.4f*j;
                    float f=t/(.56f+.12f*Cos(phase));
                    if(f>=1)continue;
                    var v=outward*.36f+Radial(phase)*.28f+Vector3.up*((1-f)*(1.50f+.78f*Sin(phase)));
                    var drop=p+size*f*v;
                    pen.Wisp(drop-(v-Vector3.up*(f*2))*size*Min(.068f,f),drop,
                        size*.018f,Hex(0xC8F8FF,1-f*f));
                    pen.Puff(drop,size*(.016f+.009f*Sin(phase*4)),phase,Hex(0xFFFFFF,1-f*f));
                }
            }
        }
    }
}
