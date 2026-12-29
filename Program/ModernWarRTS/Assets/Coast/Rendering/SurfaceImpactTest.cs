using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal void AssertImpact(StrategyMatch match,bool water,bool active,int count=1)
        {
            if(!active)
            {
                if(blasts.Count!=0)throw new InvalidOperationException("Lingering blast");
                return;
            }
            if(blasts.Count!=count)throw new InvalidOperationException($"Expected {count} impacts, got {blasts.Count}");
            foreach(var b in blasts)
            {
                float height=GroundBelow(b.p,match);
                if(!b.surface||!b.triggered||b.sea!=water||b.air||Mathf.Abs(b.groundY-height)>.001f)
                    throw new InvalidOperationException("Impact surface "+b.groundY+" / "+height);
            }
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckSurfaceImpacts()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=10;x++)m.Tile(x,9).SetTerrain(GroundType.Plain);
            m.Tile(9,9).SetTerrain(GroundType.Hill);
            var gun=m.TestVehicle(Kind.Artillery,1,m.Tile(6,9));
            var pod=m.TestVehicle(Kind.Rocket,1,m.Tile(6,8));
            var tank=m.TestVehicle(Kind.Tank,2,m.Tile(9,9));
            m.TestVehicle(Kind.Infantry,1,m.Tile(8,10));
            var ship=m.TestVehicle(Kind.Frigate,1,m.Tile(5,1));
            var boat=m.TestVehicle(Kind.Frigate,2,m.Tile(8,1));
            gun.target=pod.target=tank;tank.target=gun;
            ship.target=boat;boat.target=ship;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0;
            void Render(int i)
            {
                StrategyUnit shooter=i==6?gun:i==103||i==283?ship:i==188?pod:null;
                if(shooter!=null)
                {
                    shooter.lastVictim=shooter.target;
                    shooter.missed=i<180;
                    shooter.lastShotTick=m.Ticks;
                    shooter.shots++;
                }
                bool water=i/90%2==1;
                var target=water?boat:tank;
                var center=water?(ship.Position+boat.Position)*.5f:(gun.Position+tank.Position)*.5f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                if(i<180)view.FrameDestruction(target.Position+new Vector3(-.57f,.66f,.2f),water?1.94f:1.73f);
                view.StrategyFrame(m,1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(i>=180&&i<280)
                {
                    if(i==218||i==277)view.AssertImpact(m,false,i==218,3);
                }
                else if(i%90==32||i%90==89)view.AssertImpact(m,water,i%90==32);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"impact.f32")));
                yield return FilmSequence("impact",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(peak<.01f||peak>=1)throw new InvalidOperationException("Impact audio");
                Debug.Log($"BUNKOON_IMPACT_PASS land=2 sea=2 cleared=true peak={peak}");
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
