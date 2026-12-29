using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal void TestForestShell(StrategyTile tile)
        {
            var end=tile.center+new Vector3(.06f,.11f,.24f);
            Tracer(end+new Vector3(-4,.53f,-1.8f),end,1,null,false,3.7f,.053f,
                PodFlight,false,true,false,default,Rules.Get(Kind.Artillery).damage,Kind.Artillery);
        }
        internal int CheckTrees(int min,bool fallen=false)
        {
            int count=0,down=0;
            foreach(var b in burningTrees)
            {
                if(!b.stump)continue;
                count++;
                if(b.trunk.up.y<.4f)down++;
            }
            Debug.Log($"FOREST active={count} scheduled={burningTrees.Count} down={down} debris={flying}");
            if(count<min||min==0&&ForestBurning||fallen&&down==0)
                throw new InvalidOperationException("Unexpected forest state");
            return count;
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckForestFire()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=12;x++)for(int y=7;y<=11;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var woods=m.Tile(9,9);
            woods.SetTerrain(GroundType.Forest);
            m.Tile(10,9).SetTerrain(GroundType.Forest);
            var pod=m.TestVehicle(Kind.Rocket,1,m.Tile(5,9));
            m.TestVehicle(Kind.Infantry,1,m.Tile(9,11));
            m.RefreshVision();
            var center=woods.center+new Vector3(.55f,.39f,.24f);
            view.StartStrategy(m);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            view.CenterMap(center);
            view.StrategyCamera(ui,area);
            void Draw(float dt)=>view.StrategyFrame(m,dt,null,null,null,null,null,false);
            void Render(int f)
            {
                if(f==14)view.TestForestShell(woods);
                float pan=Mathf.SmoothStep(0,1,(f-58)/93f);
                view.FrameDestruction(center+Vector3.right*(.37f*pan-.39f),1.19f+.16f*pan);
                Draw(1f/30);
                sound.UpdateMix(1f/30,m.Time);
                if(f==24)view.CheckTrees(0);
                if(f==34)
                {
                    int n=view.CheckTrees(1);
                    int shards=view.FragmentCount;
                    Draw(0);
                    if(shards==0||view.FragmentCount!=shards||view.CheckTrees(1)!=n)
                        throw new InvalidOperationException("Paused forest debris");
                }
                if(f==69)view.CheckTrees(2,true);
                if(f==207||f==380)view.CheckTrees(5,true);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                float peak=0;
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"forest.f32")));
                yield return FilmSequence("forest",450,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                Draw(9);
                view.CheckTrees(0);
                if(view.FragmentCount!=0||woods.HitChance!=60)throw new InvalidOperationException("Forest cleanup");
                var target=m.TestVehicle(Kind.Tank,2,woods);
                m.RefreshVision();
                Draw(.03f);
                pod.lastVictim=target;
                pod.lastShotTick=m.Ticks;
                pod.shots++;
                Draw(.03f);
                for(int i=0;i<41;i++)Draw(1f/30);
                view.CheckTrees(1,true);
                m.Units.Clear();
                m.RefreshVision();
                Draw(.03f);
                view.CheckTrees(0);
                if(view.FragmentCount!=0)throw new InvalidOperationException("Forest visible through fog");
                view.EndStrategy();
                view.CheckTrees(0);
                // The battle board has its own pitch, picking and impact clock.
                view.Enter(1);
                view.CameraStep(.016f,ui,true,false,true);
                var board=Stages.Get(1).board;
                int cell=-1;
                for(int id=0;id<StageHex.Size;id++)
                    if(board[id]==GroundType.Forest&&id%StageHex.Width<StageHex.Deploy){cell=id;break;}
                if(cell<0)throw new InvalidOperationException("No forest in stage");
                var battle=new Battle(1,new[]{new Troop{id=77,x=cell%StageHex.Width+1,y=StageHex.Row(cell),kind=Kind.Artillery}});
                var unit=battle.Units.Find(u=>u.id==77);
                view.Fight(battle,null,sound,0,0,0);
                // No enemy in the blast radius. The landing must still light the forest.
                battle.Shots.Add(new Shot{id=501,source=unit,target=unit,arc=true,fired=-16,
                    origin=unit.pos,dest=StageHex.Center(cell)});
                battle.Tick();
                if(battle.Landings.Count!=1||battle.Impacts.Count!=0)
                    throw new InvalidOperationException("Expected an empty terrain strike");
                view.AfterTick(battle);
                view.Fight(battle,null,sound,0,0,.82f);
                view.CheckTrees(1,true);
                view.ClearActors();
                view.CheckTrees(0);
                Debug.Log($"BUNKOON_FOREST_PASS peak={peak}");
            }
            finally
            {
                sound.Muted=true;
                AudioRenderer.Stop();
                Time.captureFramerate=0;
            }
        }
    }
}
