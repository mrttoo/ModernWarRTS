using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        IEnumerator CheckForestDamage()
        {
            var m=new StrategyMatch();
            m.Units.Clear();
            for(int y=6;y<=12;y++)for(int x=5;x<=13;x++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var target=m.Tile(10,9);
            var adjacent=m.Tile(9,9);
            target.SetTerrain(GroundType.Forest);
            adjacent.SetTerrain(GroundType.Forest);
            var infantry=m.TestVehicle(Kind.Infantry,1,adjacent);
            var vehicle=m.TestVehicle(Kind.Tank,1,adjacent);
            var enemy=m.TestVehicle(Kind.Tank,2,target);
            var gun=m.TestVehicle(Kind.Artillery,1,m.Tile(6,9));
            gun.ready=16;
            foreach(var u in m.Units)
            {
                u.HoldingPosition=true;
                if(u!=gun){u.fireMode=FireMode.Hold;u.ready=int.MaxValue;}
            }
            m.RefreshVision();
            var center=(target.center+adjacent.center)*.5f+Vector3.up*.39f;
            view.StartStrategy(m);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            view.CenterMap(center);
            view.StrategyCamera(ui,area);
            bool escaped=false,scorched=false,squadSafe=false,tankSafe=false;
            var detour=new StrategyMatch(false);
            detour.Units.Clear();
            for(int y=6;y<=13;y++)for(int x=5;x<=13;x++)detour.Tile(x,y).SetTerrain(GroundType.Plain);
            var north=detour.Tile(9,9);
            var south=detour.Tile(9,11);
            north.SetTerrain(GroundType.Forest);
            south.SetTerrain(GroundType.Forest);
            var blue=detour.TestVehicle(Kind.Tank,1,detour.Tile(8,9));
            var red=detour.TestVehicle(Kind.Tank,2,detour.Tile(10,11));
            detour.TestVehicle(Kind.Heli,1,detour.Tile(11,10));
            foreach(var u in detour.Units){u.fireMode=FireMode.Hold;u.ready=int.MaxValue;}
            var east=detour.Tile(10,9);
            var west=detour.Tile(8,11);
            detour.IgniteForest(north,2,1);
            detour.IgniteForest(south,1,1);
            if(!detour.Order(blue,east)||!detour.Order(red,west))throw new InvalidOperationException("Forest orders");
            var midpoint=(north.center+south.center)*.5f+Vector3.up*.32f;
            var telemetry=new System.Collections.Generic.List<string>();
            void Render(int frame)
            {
                if(frame>=420)
                {
                    if(frame==420)
                    {
                        view.EndStrategy();
                        view.StartStrategy(detour);
                        view.StrategyCamera(ui,area);
                        view.ZoomMap(3.2f,area.center,ui);
                        view.CenterMap(midpoint);
                        view.StrategyCamera(ui,area);
                    }
                    while(!detour.Finished&&detour.Ticks<1+(frame-420)*2*Battle.Hz/30)
                    {
                        detour.Tick();
                        if(detour.Woods.Hot(blue.Location.id,detour.Ticks)||detour.Woods.Hot(red.Location.id,detour.Ticks))
                            throw new InvalidOperationException("Crossed fire");
                    }
                    view.FrameDestruction(midpoint,3.38f);
                    view.StrategyFrame(detour,2f/30,null,null,null,null,null,false);
                    sound.UpdateMix(1f/30,detour.Time);
                    if(frame%30==0)Debug.Log($"FOREST_ROUTE blue={blue.Location.id} red={red.Location.id}");
                    return;
                }
                while(!m.Finished&&m.Ticks<frame*Battle.Hz/30)
                {
                    m.Tick();
                    if(gun.shots>0)gun.ready=int.MaxValue;
                    if(m.Woods.Hot(target.id,m.Ticks)&&enemy.Location!=target)escaped=true;
                    if(m.Woods.Hot(adjacent.id,m.Ticks))
                    {
                        squadSafe|=!m.Woods.Hot(infantry.Location.id,m.Ticks);
                        tankSafe|=!m.Woods.Hot(vehicle.Location.id,m.Ticks);
                    }
                    if(adjacent.Scorched&&!m.Woods.Hot(adjacent.id,m.Ticks)&&adjacent.HitChance==100)scorched=true;
                }
                view.FrameDestruction(center+new Vector3(.16f,0,.58f),2.13f);
                view.StrategyFrame(m,1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                telemetry.Add($"{frame},{infantry.hp},{vehicle.hp},{enemy.hp},{adjacent.HitChance},{enemy.Location.id},{target.id}");
                if(frame%60==0)Debug.Log("FOREST_HP "+telemetry[telemetry.Count-1]);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                float peak=0;
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"damage.f32")));
                yield return FilmSequence("damage",600,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                File.WriteAllLines(Path.Combine(captures,"damage.csv"),telemetry);
                if(!escaped||!scorched||!squadSafe||!tankSafe||infantry.hp<=infantry.Spec.hp-70||vehicle.hp<=vehicle.Spec.hp-42)
                    throw new InvalidOperationException($"Forest damage {infantry.hp} {vehicle.hp}, escaped={escaped}, burnt={scorched}");
                if(blue.tile!=east||red.tile!=west||red.hp!=red.Spec.hp||blue.hp!=blue.Spec.hp)
                    throw new InvalidOperationException("Forest detour failed");
                for(int i=0;i<130;i++)m.Tick();
                if(adjacent.HitChance!=60||target.HitChance!=60)throw new InvalidOperationException("Missing forest recovery");
                view.EndStrategy();
                Debug.Log($"BUNKOON_FOREST_ESCAPE_PASS infantry={infantry.hp} vehicle={vehicle.hp} escaped={escaped} detour=both peak={peak}");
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
