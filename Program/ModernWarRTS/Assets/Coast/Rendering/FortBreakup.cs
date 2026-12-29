using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        const float FortRubbleLife=9;
        readonly List<(StrategyTile tile,Transform rubble,float birth,bool bunker)> fortBreaks=new();
        readonly Mesh[] rubbleMeshes=new Mesh[2];
        Mesh splinter;
        bool pendingFortBlast;
        internal bool FortBreaking=>pendingFortBlast||fortBreaks.Count>0;

        static bool FortRubbleVisible(StrategyMatch match,StrategyTile tile)=>
            tile.fort==Fortification.Crater&&match!=null&&match.Visible(tile);

        void ClearFortBreaks()
        {
            foreach(var b in fortBreaks)if(b.rubble)Object.Destroy(b.rubble.gameObject);
            fortBreaks.Clear();
            pendingFortBlast=false;
        }

        // Leave the centre open for the squad taking cover in the crater.
        Mesh FortRubble(bool bunker)
        {
            int index=bunker?1:0;
            if(rubbleMeshes[index])return rubbleMeshes[index];
            var m=new ModelGeometry();
            for(int i=0;i<17;i++)
            {
                float a=i*2.4f;
                var dir=Radial(a);
                var p=dir*(.54f+.093f*Sin(a*3));
                float h=(bunker?.18f:.115f)*(.82f+.39f*Cos(a*5));
                bool bag=!bunker&&i%3!=0;
                int color=bag?(i%2==0?0xBA894E:0xD7B06B):(i%2==0?0x747774:0xA49F90);
                m.Armor(p.x,.041f+h*.39f,p.z,.226f+.059f*Sin(a),h,.16f,color,.036f,.019f,.009f,.055f*Cos(a));
            }
            for(int i=0;i<5;i++)
            {
                float a=i*1.25664f+.17f;
                var dir=Radial(a);
                var tangent=Radial(a+PI*.5f);
                var p=dir*.54f-tangent*.21f+Vector3.up*.069f;
                var q=p+tangent*(.33f+.132f*Cos(a))+Vector3.up*(.105f+.098f*Sin(a*2));
                if(bunker)
                {
                    m.Rod(p,q,.125f,i%2==0?0x8A948A:0x5A5B59,5,.087f);
                    m.Rod(q,q+tangent*.123f+Vector3.up*.091f,.014f,0x363339,5);
                }
                else m.Rod(p,q,.051f,i%2==0?0x69432C:0x92623C,4,.035f);
            }
            return rubbleMeshes[index]=m.Build(bunker?"Broken bunker":"Collapsed trench");
        }

        void BreakFort(StrategyTile tile,Transform pivot,bool bunker)
        {
            var ruin=new GameObject("Field rubble");
            ruin.transform.SetParent(pivot,false);
            ruin.AddComponent<MeshFilter>().sharedMesh=FortRubble(bunker);
            ruin.AddComponent<MeshRenderer>().sharedMaterial=paint;
            fortBreaks.Add((tile,ruin.transform,clock,bunker));

            var center=tile.center+Vector3.up*(bunker?.24f:.145f);
            CombatAudio?.SecondaryExplosion(center,bunker?2:1);
            AddShock(center,bunker?53:36);
            bool far=projection.Level(center,1.12f,1)==2||flying>DebrisLimit/2;
            var concrete=MasonryMesh();
            int count=far?5:bunker?17:13;
            for(int i=0;i<count&&flying<DebrisLimit;i++)
            {
                bool wood=!bunker&&i%2!=0;
                ThrowPiece(pivot,wood?SplinterMesh():concrete,clock,tile.id,i,far);
                var f=debris[flying-1];
                f.fortSource=tile;
                float a=i*2.4f+tile.id;
                float size=(bunker?1:.78f)*(.71f+.34f*Sin(a*3.7f));
                f.scale*=size;
                f.radius*=size;
                var outward=new Vector3(f.vel.x,0,f.vel.z).normalized;
                f.center=center+outward*.34f;
                f.vel*=.79f+.26f*Sin(a);
                if(i>=count/2)continue;
                f.weight=.28f;
                f.vel.x*=.62f;
                f.vel.z*=.62f;
                f.life=FortRubbleLife-1.45f+.86f*Cos(a);
            }
        }

        Mesh SplinterMesh()
        {
            if(splinter)return splinter;
            var m=new ModelGeometry();
            m.Plan(0,.062f,0x925B37,(-.18f,-.046f),(.2f,-.04f),(.12f,.005f),(.165f,.041f),(-.172f,.034f));
            m.Box(-.054f,.031f,0,.025f,.021f,.086f,0x3D3B35);
            return splinter=m.Build("Broken timber");
        }

        void DrawFortBreaks(StrategyMatch match)
        {
            for(int i=fortBreaks.Count-1;i>=0;i--)
            {
                var b=fortBreaks[i];
                float age=clock-b.birth;
                if(age>=FortRubbleLife||!FortRubbleVisible(match,b.tile))
                {
                    b.rubble.gameObject.SetActive(false);
                    Object.Destroy(b.rubble.gameObject);
                    fortBreaks.RemoveAt(i);
                    continue;
                }
                float settle=SmoothStep(0,1,(age-.06f)/.32f)*SmoothStep(0,1,(FortRubbleLife-age)/1.45f);
                b.rubble.localPosition=Vector3.down*(.12f*(1-settle));
                b.rubble.localScale=new Vector3(1,settle,1);
                if(age>6.3f)continue;
                float seed=b.tile.id*1.37f;
                float size=b.bunker?1.04f:.84f;
                var floor=b.tile.center+Vector3.up*.065f;
                var core=floor+Vector3.up*.131f;
                bool far=projection.Level(core,1.12f,1)==2;
                if(age<.69f)Fireball(core,size,seed,age,far);
                if(age<.82f)HeavyImpact(floor,core,size,age,seed,match.Region==2,far);
                if(age<1.59f)
                {
                    ImpactSmoke(core,size,seed,age,1.59f,far);
                    var dust=new Discharge{ground=floor,scale=size*1.39f,seed=seed};
                    BlastDust(dust,age/1.59f,match.Region==2,far);
                }
                float fire=SmoothStep(1,0,(age-2.54f)/1.36f);
                float smoke=SmoothStep(1,0,(age-3.78f)/2.52f);
                DrawFireAndSmoke(floor+Radial(seed)*.26f,age,size,seed,true,far,fire,smoke);
                if(!far)DrawFireAndSmoke(floor-Radial(seed)*.39f,age,.72f*size,seed+2.4f,false,false,fire,smoke);
            }
        }
    }
}
