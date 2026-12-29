using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        sealed class TreeBurn
        {
            public ForestTree tree;
            public float ignition,seed,angle;
            public bool struck,managed;
            public Vector3 direction;
            public Transform stump,trunk,crown;
            public Mesh foliage;
        }

        const float TreeLife=(float)ForestFires<int>.Recovery/Battle.Hz;
        readonly List<TreeBurn> burningTrees=new();
        readonly Dictionary<int,List<ForestTree>> groves=new();
        Mesh burntTrunk,brokenStump;
        internal bool ForestBurning=>burningTrees.Count>0;

        static bool CanSeeForest(int cell,StrategyMatch match,Battle.Visibility[] sight)=>
            match!=null?match.Visible(match.Tiles[cell]):sight[cell]!=Battle.Visibility.Hidden;

        void ForestLanding(Battle battle,Shot shot)
        {
            var kind=shot.source.kind;
            if(kind!=Kind.Artillery&&!IsMissile(kind)||!shot.arc&&Rules.Air(shot.target.kind))return;
            if(kind==Kind.Rocket&&SalvoVisible(shot.source.id))return;
            var p=Field.At(shot.dest);
            var (x,y)=Field.Pick(p,true);
            int cell=StageHex.Index(x,y);
            if(cell<0||Stages.Get(battle.Stage).board[cell]!=GroundType.Forest)return;
            var sight=battle.PlayerVision();
            if(sight[cell]==Battle.Visibility.Hidden)return;
            var blast=new Blast{surface=true,weapon=kind,p=p+Vector3.up*.14f,birth=battle.Time,
                size=.41f,power=shot.source.damage,seed=shot.id*2.4f,snow=Snow};
            StrikeTrees(blast,cell,null,sight);
            foreach(var hit in battle.Impacts)
                if(hit.source==shot.source&&hit.explosion&&!hit.detonation&&hit.target?.InSight==true&&
                   (hit.pos-shot.dest).sqrMagnitude<.16f)return;
            blasts.Add(blast);
            CombatAudio?.Hit(Kind.Infantry,p,false,true,shot.id,false);
        }

        void StrikeTrees(in Blast hit,int cell,StrategyMatch match,Battle.Visibility[] sight,bool spread=false)
        {
            if(!hit.surface||hit.sea||hit.air||!Rules.IgnitesForest(hit.weapon)||
               !CanSeeForest(cell,match,sight))return;
            if(groves.Count==0)
            {
                foreach(var sector in terrainParts)
                {
                    if(sector.Trees==null)continue;
                    foreach(var t in sector.Trees)
                    {
                        if(!groves.TryGetValue(t.cell,out var stand))groves.Add(t.cell,stand=new());
                        stand.Add(t);
                    }
                }
            }
            if(!groves.TryGetValue(cell,out var trees))return;
            var origin=hit.p;
            origin.y=hit.groundY;
            float time=hit.birth, radius=match==null?StageHex.Radius:1;
            ForestTree first=null;
            foreach(var t in trees)
            {
                bool lit=false;
                foreach(var burn in burningTrees)if(burn.tree==t&&burn.stump){lit=true;break;}
                if(!lit&&(first==null||(t.foot-origin).sqrMagnitude<(first.foot-origin).sqrMagnitude))first=t;
            }
            if(first==null)return;

            // The simulation determines which cells catch fire. Within a cell
            // the heat moves through the crowns from the nearest tree.
            float Delay(ForestTree t)=>t==first?0:.48f+1.67f*Vector3.Distance(t.foot,first.foot)/radius;
            foreach(var t in trees)Ignite(t,time+Delay(t),!spread&&t==first,origin);
        }

        void SyncForest<T>(ForestFires<T> fires,int ticks,float now,StrategyMatch match,Battle.Visibility[] sight)
        {
            foreach(int id in fires.cells)
            {
                if(!fires.Charred(id,ticks)||!CanSeeForest(id,match,sight))continue;
                var point=match==null?Field.At(StageHex.Center(id)):match.Tiles[id].center;
                bool started=false;
                foreach(var b in burningTrees)if(b.tree.cell==id){started=true;break;}
                float elapsed=(ticks-fires.Start(id))/(float)Battle.Hz;
                if(!started)
                {
                    // Spreading fire, a newly visible hex or a restored save.
                    var eventAt=new Blast{p=point,birth=now-elapsed,weapon=Kind.Artillery,surface=true};
                    StrikeTrees(eventAt,id,match,sight,true);
                }
                if(fires.Hot(id,ticks))
                {
                    float pulse=1-Repeat(elapsed*2,1);
                    float size=match==null?StageHex.Radius:1;
                    pen.Ring(point+Vector3.up*.032f,.79f*size,.039f*size,
                        Hex(0xFF6822,.50f+.4f*pulse),.073f+.05f*pulse,6);
                }
            }
        }

        void Ignite(ForestTree tree,float when,bool direct,Vector3 impact)
        {
            foreach(var previous in burningTrees)
            {
                if(previous.tree!=tree)continue;
                if(previous.stump||previous.ignition<=when)return;
                previous.ignition=when;
                previous.struck=direct;
                if(direct)
                {
                    previous.angle=86;
                    var away=tree.foot-impact;
                    away.y=0;
                    if(away.sqrMagnitude>.001f)previous.direction=away.normalized;
                }
                return;
            }
            var dir=tree.foot-impact;
            dir.y=0;
            float seed=tree.cell*1.17f+tree.foot.x*7+tree.foot.z*5;
            burningTrees.Add(new TreeBurn{tree=tree,ignition=when,struck=direct,seed=seed,
                direction=dir.sqrMagnitude>.001f?dir.normalized:Radial(seed),
                angle=direct?86:Sin(seed)>.48f?81:9+18*Abs(Cos(seed))});
        }

        void BreakTree(TreeBurn b,bool far,float age)
        {
            if(!burntTrunk)
            {
                var m=new ModelGeometry();
                m.Rod(Vector3.zero,new(.03f,.67f,0),.072f,0x392421,7,.034f);
                m.Rod(new(.03f,.66f,0),new(.01f,.81f,.02f),.035f,0x231D20,6,.008f);
                for(int i=0;i<5;i++)
                {
                    var fork=new Vector3(.02f,.18f+.084f*i,0);
                    var tip=fork+Radial(i*2.4f)*(.24f-.02f*i)+Vector3.up*.13f;
                    m.Rod(fork,tip,.031f,0x302422,5,.015f);
                    m.Rod(tip,tip+Vector3.up*.107f,.015f,0x1D191C,5,.007f);
                }
                burntTrunk=m.Build("Charred branches");
                m=new ModelGeometry();
                m.Rod(Vector3.zero,new(0,.165f,0),.116f,0x392824,7,.078f);
                for(int i=0;i<6;i++)
                {
                    var p=Radial(i*2.4f)*.062f+Vector3.up*.145f;
                    m.Rod(p,p+Vector3.up*(.03f+.066f*Abs(Sin(i))),.024f,0xA26A37,4,.006f);
                }
                brokenStump=m.Build("Split stump");
            }
            Transform Part(Mesh mesh,Transform parent)
            {
                var go=new GameObject(mesh.name);
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial=paint;
                return go.transform;
            }
            var t=b.tree;
            b.foliage=t.Detach();
            b.stump=Part(brokenStump,root);
            b.stump.position=t.foot;
            b.stump.localScale=Vector3.one*t.height;
            b.trunk=Part(burntTrunk,b.stump);
            b.trunk.localPosition=Vector3.up*.135f;
            b.crown=Part(b.foliage,b.trunk);
            if(age>.65f)return;
            int count=b.struck?(far?5:16):far?0:3;
            for(int i=0;i<count&&flying<DebrisLimit;i++)
            {
                ThrowPiece(b.stump,SplinterMesh(),b.ignition,t.cell,i,far);
                var chip=debris[flying-1];
                chip.treeSource=t;
                chip.center=t.foot+Vector3.up*(t.height*.39f);
                float scale=.51f+.45f*Abs(Sin(i*2.4f));
                chip.scale*=scale;
                chip.radius*=scale;
                chip.vel*=b.struck?.85f:.47f;
                if(i>=(b.struck?5:1))continue;
                chip.vel*=.65f;
                chip.life=10+2*Sin(i+b.seed);
                chip.weight=.24f;
            }
        }

        void RemoveTree(TreeBurn b)
        {
            if(!b.stump)return;
            for(int i=flying-1;i>=0;i--)if(debris[i].treeSource==b.tree)ReleaseFragment(i);
            b.tree.Restore();
            b.stump.gameObject.SetActive(false);
            Object.Destroy(b.stump.gameObject);
            Object.Destroy(b.foliage);
        }

        void ClearForestFires()
        {
            foreach(var b in burningTrees)RemoveTree(b);
            burningTrees.Clear();
            groves.Clear();
        }

        void DrawForestFires(float now,StrategyMatch match,Battle.Visibility[] sight,Battle battle=null)
        {
            int tick=match?.Ticks??battle.Ticks;
            if(match!=null)SyncForest(match.Woods,tick,now,match,null);
            else SyncForest(battle.Woods,tick,now,null,sight);
            for(int i=burningTrees.Count-1;i>=0;i--)
            {
                var b=burningTrees[i];
                float age=now-b.ignition;
                var tree=b.tree;
                int start=match!=null?match.Woods.Start(tree.cell):battle.Woods.Start(tree.cell);
                if(start>=0&&tick>=start)b.managed=true;
                float burnAge=b.managed?(tick-start)/(float)Battle.Hz:age;
                if(burnAge>=TreeLife||b.managed&&start<0||!CanSeeForest(tree.cell,match,sight))
                {
                    RemoveTree(b);
                    burningTrees.RemoveAt(i);
                    continue;
                }
                if(age<0)continue;
                var p=tree.foot;
                float h=tree.height;
                bool far=projection.Level(p,1.12f,1)==2;
                if(!b.stump)BreakTree(b,far,age);
                float t=Clamp01((age-(b.struck?.03f:1.13f))/(b.struck?.67f:1.24f));
                float angle=b.angle*t*t;
                if(t>=1&&b.angle>60)
                    angle-=8*Abs(Sin((age-(b.struck?.7f:2.37f))*13))*Exp(-6*(age-(b.struck?.7f:2.37f)));
                var turn=Quaternion.AngleAxis(angle,Vector3.Cross(Vector3.up,b.direction));
                float restore=SmoothStep(0,1,(burnAge-TreeLife+1.65f)/1.65f);
                b.stump.localPosition=p-Vector3.up*(restore*h);
                b.trunk.localRotation=turn;
                float green=1-SmoothStep(0,1,(age-.46f)/1.36f);
                if(restore>0)
                {
                    b.crown.rotation=Quaternion.identity;
                    b.crown.position=p;
                    green=restore;
                }
                else b.crown.localPosition=Vector3.down*(.135f*green);
                b.crown.localScale=Vector3.one*(green/h);
                if(b.crown.gameObject.activeSelf!=(green>0))b.crown.gameObject.SetActive(green>0);
                if(burnAge>9.5f)continue;
                if(b.struck&&age<1.18f)
                {
                    var dust=new Discharge{ground=p+Vector3.up*.032f,scale=h*1.27f,seed=b.seed};
                    BlastDust(dust,age/1.18f,match==null?Snow:match.Region==2,far);
                }
                var burn=p+Vector3.up*(h*.13f)+turn*Vector3.up*(.29f*h);
                float fire=SmoothStep(0,1,age/.25f)*SmoothStep(1,0,(burnAge-6.15f)/.85f);
                float smoke=SmoothStep(1,0,(burnAge-6.75f)/2.75f);
                DrawFireAndSmoke(burn,age,h*(b.struck?1.43f:1.06f),b.seed,b.struck,far,fire,smoke);
                if(!far&&fire>0)
                {
                    float f=Repeat(age*1.24f+b.seed,1);
                    var ember=burn+h*new Vector3(-.43f*f+.09f*Sin(f*7),f*1.19f,.14f*Cos(b.seed));
                    pen.Glow(ember,.043f*h,Hex(0xFF9127,fire*(1-f)));
                }
            }
        }
    }
}
