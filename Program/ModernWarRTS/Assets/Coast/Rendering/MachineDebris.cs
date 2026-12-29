using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        // Pure presentation. Reuse renderers across volleys without a physics
        // object per shard, and advance only on the same clock as the blast.
        const int DebrisLimit=160;
        sealed class Fragment
        {
            internal Mesh snapshot;
            internal StrategyTile fortSource;
            internal ForestTree treeSource;
            internal bool hull,tower;
            internal Quaternion landing;
            internal Vector3 seat;
            internal MeshFilter filter;
            internal Transform pivot;
            internal Vector3 center,vel,axis,scale,offset;
            internal Quaternion rotation;
            internal float spin,radius,birth,age,life,contact,weight,ground,fireScale,fireSeconds;
            internal bool wet,resting,hot;
        }
        readonly List<Fragment> debris=new(DebrisLimit);
        int flying;
        Mesh scrap;
        readonly int[] seenLosses=new int[5];

        void ClearDebris()
        {
            ClearSinkingShips();
            ClearAirCrashes();
            ClearInfantryFalls();
            ClearFortBreaks();
            ClearForestFires();
            PostCollapsing=false;
            while(flying>0)debris[--flying].pivot.gameObject.SetActive(false);
            System.Array.Clear(seenLosses,0,seenLosses.Length);
        }

        void BreakMachine(Actor actor,float birth,int seed,bool splash=false)
        {
            if(actor.kind is Kind.Infantry or Kind.Medic or Kind.HQ)return;
            bool ship=actor.kind is Kind.Frigate or Kind.Escort or Kind.Boat;
            if(ship)
            {
                if(actor.effectOwned)return;
                StartSinking(actor,birth,seed);
            }
            var p=actor.T.position;
            // Retire the oldest landed pieces first, leaving room for a fresh burst.
            while(flying>DebrisLimit-32)
            {
                int oldest=-1;
                for(int i=0;i<flying;i++)
                    if(debris[i].resting&&(oldest<0||debris[i].birth<debris[oldest].birth))oldest=i;
                if(oldest<0)break;
                ReleaseFragment(oldest);
            }
            bool armored=UnitModel.IsCannon(actor.kind);
            if(flying>=DebrisLimit-(armored?1:0))return;
            bool distant=flying>=DebrisLimit/2||projection.Level(p,1.12f,1)==2;
            if(armored)BreakArmor(actor,birth,seed);
            else if(!ship)
            {
                int start=flying;
                actor.model.BreakApart(this,birth,seed,distant);
                if(!splash)KeepWreckage(start,actor.kind);
                // Preserve some momentum, especially on a fast flyby.
                var drift=actor.T.right*(actor.move*(actor.kind==Kind.Fighter?1.6f:.55f));
                for(int i=start;i<flying;i++)
                {
                    var piece=debris[i];
                    piece.vel+=drift;
                    if(!splash)continue;
                    // A water strike buries the wreck under the spray, even
                    // when a wing can reach a neighbouring beach.
                    piece.hot=false;
                    piece.life=.72f;
                    piece.vel*=.42f;
                    piece.vel.y=Min(.85f,piece.vel.y);
                }
            }
            if(splash||distant&&!armored)return;
            if(!scrap)
            {
                var m=new ModelGeometry();
                m.Plan(0,.033f,0x34394D,(-.094f,-.053f),(.052f,-.04f),(.099f,.051f),(-.036f,.023f));
                m.Plan(.018f,.009f,0xA6AABC,(-.094f,-.053f),(.052f,-.04f),(.062f,-.026f),(-.088f,-.038f));
                scrap=m.Build("Torn metal");
            }
            for(int i=0;i<(distant?4:12);i++)ThrowPiece(actor.T,scrap,birth,seed,31+i,distant);
        }

        Fragment AcquireFragment()
        {
            if(flying==debris.Count)
            {
                var go=new GameObject("Wreckage");
                go.transform.SetParent(root,false);
                var filter=go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial=paint;
                debris.Add(new Fragment{filter=filter,pivot=go.transform});
            }
            var f=debris[flying++];
            f.pivot.gameObject.SetActive(true);
            f.hull=f.tower=f.wet=f.resting=f.hot=false;
            f.fortSource=null;
            f.treeSource=null;
            f.age=f.weight=0;
            f.contact=-1;
            return f;
        }

        internal void ThrowPiece(Transform pivot,Mesh mesh,float birth,int seed,int index,bool distant)
        {
            if(flying>=DebrisLimit)return;
            var f=AcquireFragment();
            bool chip=mesh==scrap;
            float a=seed*1.37f+index*2.399963f;
            float speed=.5f+.5f*Sin(3.73f*a);
            var dir=Radial(a);
            f.filter.sharedMesh=mesh;
            f.offset=mesh.bounds.center;
            f.center=pivot.TransformPoint(f.offset);
            if(chip)f.center+=Vector3.up*.19f+dir*.15f;
            f.rotation=pivot.rotation;
            f.scale=pivot.lossyScale;
            if(chip)f.scale*=.45f+.56f*speed;
            f.radius=Clamp(mesh.bounds.extents.magnitude*Abs(f.scale.x)*.41f,.021f,.155f);
            f.vel=dir*((chip?3.1f:1.35f)+1.72f*speed)+Vector3.up*(3.75f+1.08f*Cos(a*5.63f));
            f.axis=(Radial(a+1.57f)+Vector3.up*Sin(a*2.8f)).normalized;
            f.spin=(chip?1050:530)*(1+.44f*Cos(a*7.2f));
            f.birth=birth;
            f.life=(chip?1.06f:1.94f)+.5f*speed;
            f.hot=!distant&&(chip||index%3==0);
        }

        // Both boards use staggered hexes. Test the actual landing tile, including
        // hilltops, riverbanks and bridges, even for a jet shot down over the sea.
        static StrategyTile TileBelow(Vector3 p,StrategyMatch match)
        {
            int row=RoundToInt(-p.z/1.5f);
            int col=RoundToInt(p.x/1.7320508f-.5f*(row&1));
            float x=p.x-1.7320508f*(col+.5f*(row&1)),z=p.z+1.5f*row;
            if(Abs(z)+.5773503f*Abs(x)>1)
            {
                col+=(row&1)-(x<0?1:0);
                row+=z>0?-1:1;
            }
            return match.Tile(col,row);
        }
        float GroundBelow(Vector3 p,StrategyMatch match)
        {
            if(match!=null)return TileBelow(p,match)?.center.y??-.14f;
            var (c,r)=Field.Pick(p,true);
            if(c==0)return Field.Sea?Landscape.StageWater:0;
            int id=StageHex.Index(c,r);
            var board=Stages.Get(stage).board;
            return board[id]==GroundType.Water?Landscape.StageWater:board.Height(id);
        }

        void ReleaseFragment(int i)
        {
            var f=debris[i];
            f.treeSource=null;
            f.pivot.gameObject.SetActive(false);
            debris[i]=debris[--flying];
            debris[flying]=f;
        }

        void DrawDebris(float now,StrategyMatch match=null)
        {
            DrawSinkingShips(now);
            DrawFlotsam(now,match);
            DrawInfantryFalls(now,match);
            for(int i=flying-1;i>=0;i--)
            {
                var f=debris[i];
                float age=now-f.birth;
                if(age>=f.life||f.fortSource!=null&&!FortRubbleVisible(match,f.fortSource))
                {
                    ReleaseFragment(i);
                    continue;
                }
                while(!f.resting&&f.age<age)
                {
                    float dt=Min(1f/45,age-f.age);
                    f.age+=dt;
                    f.rotation=Quaternion.AngleAxis(f.spin*dt,f.axis)*f.rotation;
                    if(f.tower&&f.contact>=0)
                        f.rotation=Quaternion.RotateTowards(f.rotation,f.landing,dt*580);
                    f.center+=f.vel*dt-Vector3.up*(5.9f*dt*dt);
                    f.vel.y-=11.8f*dt;
                    if(f.vel.y>=0)continue;
                    float y=GroundBelow(f.center,match);
                    if(f.center.y>y+f.radius)continue;
                    f.wet=y<0;
                    f.center.y=y+(f.wet?0:f.radius);
                    f.contact=f.age;
                    if(f.wet||f.vel.y> -1.6f||f.tower&&f.vel.y> -2.5f)
                    {
                        f.resting=true;
                        if(f.wet)f.life=Min(f.life,f.age+.4f);
                        else if(f.weight>0)SettleWreck(f,y);
                        break;
                    }
                    f.vel=new Vector3(f.vel.x*.48f,-f.vel.y*.30f,f.vel.z*.48f);
                    f.spin*=f.tower?.09f:.43f;
                }
                // A long frame can cross both the splash and its expiry.
                if(age>=f.life){ReleaseFragment(i);continue;}
                var p=f.center;
                float impact=age-f.contact;
                if(f.wet)
                {
                    float t=Clamp01(impact/.4f);
                    pen.Ring(p+Vector3.up*.045f,(.16f+f.radius*2)*Sqrt(t),.028f,Hex(0xAAEFFF,.83f*(1-t)),0,12);
                    pen.Puff(p+Vector3.up*(.06f+.82f*t),(.046f+f.radius)*(1-t),f.spin,Hex(0xE1FFFF,1-t));
                    p.y-=impact*.86f;
                }
                else if(!f.hull&&impact<.24f)
                    pen.Puff(p,.06f+impact*.5f,f.spin,Hex(0xB49A82,.53f*(1-impact/.24f)));
                if(f.hot&&age<.43f)
                {
                    float heat=1-age/.43f;
                    pen.Wisp(p-f.vel*(.14f*heat),p,.038f,Hex(0xFF731B,.94f*heat));
                    pen.Wisp(p-f.vel*(.085f*heat),p,.017f,Hex(0xFFDC65,heat));
                    pen.Glow(p,.13f,Hex(0xFFB11F,.86f*heat));
                }
                bool wreck=f.resting&&!f.wet&&f.weight>0;
                float remaining=SmoothStep(0,1,(f.life-age)/(wreck?1.3f:.33f));
                if(wreck)
                {
                    p.y=Lerp(f.ground,f.center.y,remaining);
                    DrawWreck(f,p,impact,remaining);
                }
                if(f.tower&&!f.wet)DrawThrownTurret(f,p,age,impact);
                var scale=f.scale*remaining;
                f.pivot.localScale=scale;
                f.pivot.SetPositionAndRotation(p-f.rotation*Vector3.Scale(f.offset,scale),f.rotation);
            }
        }
    }
}
