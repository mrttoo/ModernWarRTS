using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        internal void CheckLaunch(StrategyUnit unit,bool ground)
        {
            var source=actors[unit.id].discharge;
            if(ground)
            {
                int queued=0,started=0;
                foreach(var r in podRounds)
                {
                    if(r.shooter!=unit.id)continue;
                    queued++;
                    if(r.ignition.scale>0&&r.ignition.dust&&r.trail.rocket&&r.trail.start==source.muzzle)started++;
                }
                if(queued!=PodCount||started!=1||strategyShots.Count!=0)
                    throw new InvalidOperationException($"Salvo launch queued={queued} started={started}");
                return;
            }
            if(source.scale<=0||source.dust!=ground||strategyShots.Count!=1||
                !strategyShots[0].trail.rocket||strategyShots[0].trail.start!=source.muzzle)
                throw new InvalidOperationException("Missile launch "+unit.kind);
        }

        internal Vector3 SmokeSample()=>strategyShots[0].trail.path[4];
        internal bool SmokeCleared=>strategyShots.Count==0&&podRounds.Count==0&&freePaths.Count>0;
    }

    public sealed partial class CoastGame
    {
        // A half-speed close-up followed by real-time ground, sea and air shots.
        IEnumerator CheckMissiles()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=10;x++)m.Tile(x,9).SetTerrain(GroundType.Plain);
            var pod=m.TestVehicle(Kind.Rocket,1,m.Tile(6,9));
            var foe=m.TestVehicle(Kind.Rocket,2,m.Tile(10,9));
            m.TestVehicle(Kind.Infantry,1,m.Tile(8,10));
            var ship=m.TestVehicle(Kind.Frigate,1,m.Tile(5,1));
            var boat=m.TestVehicle(Kind.Frigate,2,m.Tile(8,1));
            var jet=m.TestVehicle(Kind.Fighter,1,m.Tile(13,6));
            var bogey=m.TestVehicle(Kind.Fighter,2,m.Tile(16,6));
            pod.target=foe;foe.target=pod;
            ship.target=boat;boat.target=ship;
            jet.target=bogey;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            Vector3 sample=default;
            float peak=0;
            void Render(int i)
            {
                StrategyUnit firing=i==14||i==104?pod:i==147?foe:i==212?ship:i==302?jet:null;
                if(firing!=null)
                {
                    firing.lastVictim=firing.target;
                    firing.lastShotTick=m.Ticks;
                    firing.shots++;
                }
                var center=i<190?(pod.Position+foe.Position)*.5f:
                    i<266?(ship.Position+boat.Position)*.5f:
                    (view.StrategyPosition(jet)+view.StrategyPosition(bogey))*.5f;
                if(i==266)view.ZoomMap(.7f,area.center,ui);
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                if(i<90)view.FrameDestruction(pod.Position+new Vector3(.60f,.69f,0),1.46f);
                view.StrategyFrame(m,i<90?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(firing!=null)view.CheckLaunch(firing,firing.kind==Kind.Rocket);
                if(i==306)sample=view.SmokeSample();
                if(i==318&&(sample==default||sample!=view.SmokeSample()))
                    throw new InvalidOperationException("Exhaust moved with target");
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"missile.f32")));
                yield return FilmSequence("missile",360,Render,()=>peak=Max(peak,RecordBlock(file)));
                if(!view.SmokeCleared||peak<.01f||peak>=1)
                    throw new InvalidOperationException("Smoke cleanup or launch sound");
                Debug.Log($"BUNKOON_MISSILE_PASS ground=3 sea=1 air=1 smoke={sample} cleared=true peak={peak}");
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
