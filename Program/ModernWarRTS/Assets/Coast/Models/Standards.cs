using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        readonly struct FlagMount
        {
            public readonly Vector3 foot;
            public readonly float height,width;
            public FlagMount(float x,float y,float z,float height,float width)
            {
                foot=new Vector3(x,y,z);
                this.height=height;
                this.width=width;
            }
        }

        static readonly FlagMount SquadFlag=new(-.126f,.04f,.065f,.415f,.217f);
        static readonly FlagMount HullFlag=new(-.332f,.264f,.169f,.475f,.331f);
        static readonly FlagMount SternFlag=new(-.69f,.127f,0,.68f,.434f);
        static readonly FlagMount TowerFlag=new(0,.911f,0,.472f,.414f);
        static FlagMount GateFlag(float eaves)=>new(.462f,.14f,.51f,eaves+.5f,.428f);

        void Mast(ModelGeometry m,FlagMount mount)
        {
            var p=mount.foot;
            float h=mount.height,w=mount.width;
            m.Drum(p.x,p.y+h*.5f,p.z,w*.032f,h,Ink,7,w*.021f);
            m.Drum(p.x,p.y+h,p.z,w*.058f,w*.12f,Winter?Snow:Brass,6,.001f);
        }

        static Material clothMaterial;
        static readonly int Flutter=Shader.PropertyToID("_Flutter");
        static MaterialPropertyBlock flagProperties;
        MeshRenderer standard,towerStandard;
        float windYaw,drive,phase;
        bool windReady;

        void Hoist(Transform parent,FlagMount mount)
        {
            if(!clothMaterial)
            {
                clothMaterial=new Material(material){name="Bunkoon standards"};
                clothMaterial.EnableKeyword("COAST_CLOTH");
                flagProperties=new MaterialPropertyBlock();
            }
            var p=mount.foot+Vector3.up*(mount.height-.065f*mount.width);
            var t=Part(parent,"Standard "+Kit,p,Weave);
            t.localScale=Vector3.one*mount.width;
            var cloth=t.GetComponent<MeshRenderer>();
            cloth.sharedMaterial=clothMaterial;
            // The CPU mesh is flat. Include slack, lift and waves in frustum culling.
            cloth.localBounds=new Bounds(new Vector3(-.5f,-.37f,0),new Vector3(1.04f,1.13f,.64f));
            if(!standard)standard=cloth;
            else towerStandard=cloth;
        }

        internal void FlyStandards(float clock,float dt,int id,StrategyUnit unit=null)
        {
            if(!standard)return;
            float seed=id*2.39996f;
            float breeze=Sin(clock*.72f)+.47f*Sin(1.43f*clock+seed);
            var downwind=new Vector3(-1,0,.24f+.21f*breeze);
            float demand=0;
            if(unit?.next!=null)
            {
                // Use the travel leg, not turret aim, wave motion or formation offsets.
                Vector3 travel=unit.next.center-unit.tile.center;
                travel.y=0;
                float speed=travel.magnitude*Battle.Hz/unit.Duration;
                demand=Clamp01(.47f+.76f*speed);
                downwind=downwind*.095f-travel.normalized;
            }
            float target=Atan2(downwind.z,-downwind.x)*Rad2Deg;
            if(!windReady)
            {
                windReady=true;
                windYaw=target;
                phase=Repeat(seed,2*PI);
                drive=demand;
            }
            // The fabric catches air promptly, then loses tension more gradually.
            drive=Lerp(drive,demand,1-Exp(-dt*(demand>drive?9:3.6f)));
            windYaw=MoveTowardsAngle(windYaw,target,dt*(demand>0?570:165));
            phase=Repeat(phase+dt*(6.2f+drive*7.8f+breeze*.7f),4*PI);
            var direction=Quaternion.Euler(0,windYaw,0)*Vector3.left;
            Blow(standard,direction,phase,drive,breeze);
            if(capes!=null)BillowCapes(direction,breeze);
            if(towerStandard&&towerStandard.gameObject.activeInHierarchy)
                Blow(towerStandard,direction,phase+1.65f,drive,breeze);
        }

        static void Blow(MeshRenderer cloth,Vector3 direction,float wave,float speed,float gust)
        {
            var t=cloth.transform;
            var local=t.parent.InverseTransformDirection(direction);
            t.localRotation=Quaternion.Euler(0,Atan2(local.z,-local.x)*Rad2Deg,0);
            flagProperties.SetVector(Flutter,new Vector4(wave,speed,gust,0));
            cloth.SetPropertyBlock(flagProperties);
        }

        void Weave(ModelGeometry m)
        {
            int fabric=Kit switch{1=>Crimson,2=>0x47B6ED,3=>0x00877F,_=>0x1655C9};
            int edge=Winter?Snow:Brass;
            // Normalized coordinates, with the hoist at x=0 and the free end at x=-1.
            void Patch(int color,params (float,float)[] pts)=>m.ClothPatch(color,0,pts);
            Patch(fabric,(0,0),(-.76f,0),(-.76f,-.64f),(0,-.64f));
            foreach(int s in Signs)
            {
                float y=s<0?-.64f:0;
                Patch(fabric,(-.76f,y),(-1,y),(Winter?-.82f:-.928f,-.32f),(-.76f,-.32f));
                m.ClothPatch(edge,.006f,(0,y),(-1,y),(Winter?-.972f:-.989f,y-.049f*s),(0,y-.049f*s));
            }
            if(m.Far)return;
            void Badge(int color,params (float x,float y)[] pts)
            {
                for(int i=0;i<pts.Length;i++)pts[i]=(pts[i].x-.455f,pts[i].y-.32f);
                m.ClothPatch(color,.008f,pts);
            }
            if(Kit is 3 or 4)
            {
                (float,float) Star(int i)
                {
                    float a=i*PI/5,r=i%2==0?.225f:.095f;
                    return (Sin(a)*r,Cos(a)*r);
                }
                for(int i=0;i<10;i++)Badge(Gilt,(0,0),Star(i),Star(i+1));
            }
            else foreach(int s in Signs)
            {
                float flip=Winter?-1:1;
                Badge(Winter?SlateBlue:Brass,(0,-.21f*flip),(.26f*s,.073f*flip),(.16f*s,.073f*flip),(0,-.072f*flip));
                Badge(Snow,(0,-.045f*flip),(.246f*s,.18f*flip),(.089f*s,.14f*flip),(0,.052f*flip));
            }
        }
    }

    internal sealed partial class ModelGeometry
    {
        // Slice the cloth and embroidered motifs at matching intervals, so a crest
        // follows the waves instead of bridging two folds with one large triangle.
        internal void ClothPatch(int color,float relief,params (float x,float y)[] points)
        {
            int count=Full?24:Far?6:14;
            var cuts=new System.Collections.Generic.List<float>(count+points.Length);
            foreach(var p in points)cuts.Add(p.x);
            for(int i=1;i<count;i++)cuts.Add(-i/(float)count);
            cuts.Sort();
            for(int k=1;k<cuts.Count;k++)
            {
                float x=cuts[k-1],end=cuts[k];
                if(end-x<.00001f)continue;
                float middle=(x+end)*.5f;
                float lo=1,hi=-1,loEnd=1,hiEnd=-1;
                for(int i=0;i<points.Length;i++)
                {
                    var a=points[i];var b=points[(i+1)%points.Length];
                    if((a.x<middle)==(b.x<middle))continue;
                    float slope=(b.y-a.y)/(b.x-a.x);
                    float y=a.y+slope*(x-a.x),yEnd=a.y+slope*(end-a.x);
                    lo=Min(lo,y);hi=Max(hi,y);
                    loEnd=Min(loEnd,yEnd);hiEnd=Max(hiEnd,yEnd);
                }
                if(lo>hi)continue;
                for(int s=-1;s<=1;s+=2)
                {
                    float z=s*relief;
                    Vector3 a=new(x,lo,z),b=new(end,loEnd,z),c=new(end,hiEnd,z),d=new(x,hi,z);
                    Vector3 inside=new(0,0,-s);
                    Face(a,b,c,inside,color);
                    Face(a,c,d,inside,color);
                }
            }
        }
    }
}
