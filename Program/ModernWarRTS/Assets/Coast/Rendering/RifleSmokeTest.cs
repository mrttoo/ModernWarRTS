using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal void CheckVolley(StrategyUnit unit,Kind surface,int count)
        {
            int shots=0,hits=0;
            Vector3 previous=default;
            foreach(var r in rounds)
            {
                if(r.shooter!=unit.id)continue;
                if(r.scale<=0||r.port==r.muzzle||r.muzzle==previous||!r.aimed)
                    throw new InvalidOperationException("Invalid rifle launch");
                previous=r.muzzle;
                shots++;
            }
            foreach(var b in blasts)
            {
                if(!b.bullet||b.target!=surface||b.birth>clock)continue;
                if(surface==Kind.Tank)
                {
                    var plate=actors[unit.lastVictim.id].T.InverseTransformPoint(b.p);
                    if(Mathf.Abs(plate.x)<.41f&&Mathf.Abs(plate.z)<.30f)
                        throw new InvalidOperationException("Spark inside hull");
                }
                if(b.explosive||b.surface||!b.triggered||b.sea||b.p.y<b.groundY||
                    (surface==Kind.Infantry&&b.p.y-b.groundY>.06f))
                    throw new InvalidOperationException("Invalid bullet hit");
                hits++;
            }
            if(shots!=count||hits!=count)
                throw new InvalidOperationException($"Volley {surface} shots={shots} hits={hits}");
            Debug.Log($"RIFLE_VOLLEY target={surface} shots={shots} hits={hits}");
        }

        internal bool RifleEffectsDone=>rounds.Count==0&&blasts.Count==0;
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckRifles()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=9;x++)
                for(int y=8;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var squad=m.TestVehicle(Kind.Infantry,1,m.Tile(6,9));
            var tank=m.TestVehicle(Kind.Tank,2,m.Tile(8,9));
            var guard=m.TestVehicle(Kind.Infantry,2,m.Tile(7,10));
            squad.target=tank;
            guard.target=squad;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            void Shoot(StrategyUnit shooter,StrategyUnit target,bool miss=false)
            {
                shooter.lastVictim=shooter.target=target;
                shooter.missed=miss;
                shooter.lastShotTick=m.Ticks;
                shooter.shots++;
            }
            float peak=0;
            void Render(int i)
            {
                if(i==12||i==58||i==106||i==148||i==278||i==322)Shoot(squad,tank);
                if(i==189||i==232)Shoot(squad,guard,true);
                if(i==299)Shoot(guard,squad);
                view.CenterMap((squad.Position+tank.Position)*.5f-Vector3.forward*.55f);
                view.StrategyCamera(ui,area);
                if(i<96)view.FrameDestruction(squad.Position+new Vector3(.28f,.38f,0),.91f);
                else if(i<179)view.FrameDestruction(tank.Position+new Vector3(-.35f,.43f,0),1.02f);
                else if(i<267)view.FrameDestruction(guard.Position+Vector3.up*.24f,1.14f);
                view.StrategyFrame(m,i<267?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(i==31||i==125)view.CheckVolley(squad,Kind.Tank,3);
                if(i==208)view.CheckVolley(squad,Kind.Infantry,3);
                if(i==306)view.CheckVolley(guard,Kind.Infantry,1);
                if(view.ShakeOffset!=Vector2.zero)throw new InvalidOperationException("Rifle shake");
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"rifle.f32")));
                yield return FilmSequence("rifle",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(!view.RifleEffectsDone||peak<.005f||peak>=1)
                    throw new InvalidOperationException("Rifle cleanup or audio");
                Debug.Log($"BUNKOON_RIFLE_PASS cleared=true peak={peak}");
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
