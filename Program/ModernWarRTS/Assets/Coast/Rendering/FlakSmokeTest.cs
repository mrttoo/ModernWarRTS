using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        internal void VerifyFlakSlides(int active)
        {
            for(int i=0;i<2;i++)
            {
                float setback=slides[i].localPosition.magnitude;
                if(i==active?setback<.09f:setback>.03f)
                    throw new InvalidOperationException($"Flak slide {i} setback={setback} active={active}");
            }
        }
    }

    sealed partial class StageView
    {
        internal void VerifyFlakSlides(int id,int active)=>actors[id].model.VerifyFlakSlides(active);

        internal void VerifyFlakRound(StrategyUnit unit)
        {
            int count=0;
            float last=-1;
            foreach(var r in airRounds)
            {
                if(!r.flak||r.shooter!=unit.id||r.index!=count||!r.arrived||r.flight<=0||
                   r.goal.y<1||r.start.y>=r.goal.y||r.time<=last||r.water||r.plate)
                    throw new InvalidOperationException("Flak round "+r.index);
                if(count>0&&Vector3.Distance(r.start,airRounds[count-1].start)<.15f)
                    throw new InvalidOperationException("Did not alternate barrels");
                last=r.time;
                count++;
            }
            if(count!=UnitModel.FlakRounds||strategyShots.Count!=0||blasts.Count!=0)
                throw new InvalidOperationException("Unexpected projectile count "+count);
            Debug.Log($"FLAK_VOLLEY rounds={count} target={unit.target.kind} arrived=true");
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckFlak()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=10;x++)
                for(int y=8;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var gun=m.TestVehicle(Kind.AA,1,m.Tile(6,9));
            var heli=m.TestVehicle(Kind.Heli,2,m.Tile(9,9));
            gun.target=heli;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0;
            void Render(int i)
            {
                if(i==259)
                {
                    m.Units.Remove(heli);
                    gun.target=m.TestVehicle(Kind.Fighter,2,m.Tile(8,9));
                }
                if(i==12||i==55||i==96||i==142||i==183||i==201||i==219||i==267||i==284||i==301)
                {
                    gun.lastVictim=gun.target;
                    gun.lastShotTick=m.Ticks;
                    gun.shots++;
                }
                var target=view.StrategyPosition(gun.target);
                var center=i<90?gun.Position+new Vector3(.39f,.60f,0):
                    i<175?target+Vector3.up*.15f:(target+gun.Position)*.5f+Vector3.up*.24f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                float distance=Vector3.Distance(gun.Position,target);
                view.FrameDestruction(center,i<90?.87f:i<175?1.05f:Mathf.Max(2.08f,.34f*distance+.46f));
                view.StrategyFrame(m,i<175?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(i==14||i==20)view.VerifyFlakSlides(gun.id,0);
                if(i==17||i==23)view.VerifyFlakSlides(gun.id,1);
                if(i==45)
                {
                    view.VerifyFlakSlides(gun.id,-1);
                    view.VerifyFlakRound(gun);
                }
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"flak.f32")));
                yield return FilmSequence("flak",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(!view.AirGunsCleared||peak<.005f||peak>=1)
                    throw new InvalidOperationException("Flak cleanup or audio");
                Debug.Log($"BUNKOON_FLAK_PASS cleared=true peak={peak}");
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
