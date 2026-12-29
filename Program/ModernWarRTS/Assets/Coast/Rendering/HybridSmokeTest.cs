using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal float CheckHybridBurst(StrategyUnit shooter)
        {
            bool air=shooter.target.Air;
            var vehicle=actors[shooter.id].model;
            float angle=Mathf.Asin(vehicle.Bore(0).y)*Mathf.Rad2Deg;
            int fired=0;
            float last=-1;
            Vector3 previous=default;
            // Expired rounds swap with the last live entry in the render list.
            var volley=airRounds.FindAll(r=>r.hybrid&&r.shooter==shooter.id&&r.contact==shooter.target.id);
            volley.Sort((a,b)=>a.time.CompareTo(b.time));
            foreach(var r in volley)
            {
                if(!r.flak||r.index!=fired||!r.arrived||r.flight<=0||r.time<=last||
                   r.water||Rules.Air(r.victim)!=air||Vector3.Distance(previous,r.start)<.15f||
                   (air?r.goal.y<=r.start.y:r.goal.y>=r.start.y))
                    throw new InvalidOperationException($"Hybrid shot {r.index} {r.start}->{r.goal}");
                previous=r.start;
                last=r.time;
                fired++;
            }
            if(fired!=UnitModel.FlakRounds||strategyShots.Count!=0||blasts.Count!=0)
                throw new InvalidOperationException("Hybrid volley count "+fired);
            Debug.Log($"HYBRID_VOLLEY target={shooter.target.kind} angle={angle:F2} rounds={fired}");
            return angle;
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckHybrid()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=10;x++)
                for(int y=8;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var gun=m.TestVehicle(Kind.Hybrid,1,m.Tile(6,9));
            var tank=m.TestVehicle(Kind.Tank,2,m.Tile(8,9));
            var heli=m.TestVehicle(Kind.Heli,2,m.Tile(8,9));
            gun.target=tank;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0,low=0,high=0;
            void Render(int i)
            {
                if(i==50||i==163||i==245||i==299)gun.target=heli;
                if(i==110||i==212||i==272)gun.target=tank;
                if(i==12||i==70||i==123||i==178||i==225||i==251||i==278||i==305)
                {
                    gun.lastVictim=gun.target;
                    gun.lastShotTick=m.Ticks;
                    gun.shots++;
                }
                var center=i<110?gun.Position+new Vector3(.34f,.55f,0):
                    i<163?tank.Position+Vector3.up*.31f:
                    i<212?view.StrategyPosition(heli)+Vector3.up*.11f:
                    (gun.Position+tank.Position)*.5f+Vector3.up*.77f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                view.FrameDestruction(center,i<110?.95f:i<212?1.02f:1.78f);
                view.StrategyFrame(m,i<212?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(i==14||i==20||i==72||i==78)view.VerifyFlakSlides(gun.id,0);
                if(i==17||i==23||i==75||i==81)view.VerifyFlakSlides(gun.id,1);
                if(i==45||i==103)
                {
                    view.VerifyFlakSlides(gun.id,-1);
                    if(i==45)low=view.CheckHybridBurst(gun);
                    else high=view.CheckHybridBurst(gun);
                }
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"hybrid.f32")));
                yield return FilmSequence("hybrid",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(!view.AirGunsCleared||low>1||high-low<15||peak<.005f||peak>=1)
                    throw new InvalidOperationException($"Hybrid cleanup, elevation or audio {low}->{high} peak={peak}");
                Debug.Log($"BUNKOON_HYBRID_PASS cleared=true peak={peak}");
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
