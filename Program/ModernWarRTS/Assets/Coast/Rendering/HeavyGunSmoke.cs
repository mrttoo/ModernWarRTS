using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        internal (float travel,float blast,float size) VerifyHeavyShot(StrategyUnit unit)
        {
            var a=actors[unit.id];
            var d=a.discharge;
            if(strategyShots.Count!=1||!d.dust||d.scale<=0)
                throw new InvalidOperationException("Missing cannon discharge "+unit.kind);
            var shot=strategyShots[0];
            if(shot.trail.weapon!=unit.kind||!shot.trail.cannon||shot.trail.rocket||
               shot.trail.start!=d.muzzle||shot.trail.At(1)!=shot.hit.p||!shot.hit.surface||
               shot.hit.weapon!=unit.kind||shot.hit.power!=unit.Spec.damage)
                throw new InvalidOperationException("Cannon launch or contact "+unit.kind);
            float travel=TestSetback(unit),size=ImpactSize(shot.hit);
            Debug.Log($"HEAVY_GUN type={unit.kind} travel={travel:F3} muzzle={d.scale:F3} impact={size:F3}");
            return (travel,d.scale,size);
        }

        internal void VerifyHeavyContact(StrategyUnit unit)
        {
            foreach(var b in blasts)
                if(b.weapon==unit.kind&&b.triggered&&b.surface&&!b.sea&&
                    Abs(b.groundY-unit.target.Position.y)<.01f)return;
            throw new InvalidOperationException("No ground impact "+unit.kind);
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckHeavyGuns()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=10;x++)for(int y=4;y<=10;y++)
                m.Tile(x,y).SetTerrain(GroundType.Plain);
            StrategyUnit Place(Kind type,int row)
            {
                var gun=m.TestVehicle(type,1,m.Tile(6,row));
                gun.target=m.TestVehicle(Kind.Tank,2,m.Tile(9,row));
                return gun;
            }
            var guns=new[]{Place(Kind.Tank,5),Place(Kind.Heavy,7),Place(Kind.Destroyer,9)};
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0,returned=0;
            (float travel,float blast,float size) standard=default;
            void Render(int i)
            {
                int frame=i%60;
                var gun=guns[i/60%3];
                bool close=i<180;
                if(frame==8)
                {
                    gun.lastVictim=gun.target;
                    gun.lastShotTick=m.Ticks;
                    gun.shots++;
                }
                var center=close?gun.Position+new Vector3(.65f,.55f,0):
                    (gun.Position+gun.target.Position)*.5f+Vector3.up*.57f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                view.FrameDestruction(center,close?1.19f:2.11f);
                view.StrategyFrame(m,close?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==(close?12:10))
                {
                    var profile=view.VerifyHeavyShot(gun);
                    if(gun.kind==Kind.Tank)standard=profile;
                    else if(profile.travel<standard.travel*1.35f||profile.blast<standard.blast*1.3f||profile.size<standard.size*1.3f)
                        throw new InvalidOperationException("Heavy shot too small "+gun.kind);
                }
                if(frame==21)view.VerifyHeavyContact(gun);
                if(frame==58)returned=Max(returned,Abs(view.TestSetback(gun)));
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"heavy.f32")));
                yield return FilmSequence("heavy",360,Render,()=>peak=Max(peak,RecordBlock(file)));
                if(returned>.002f||peak<.005f||peak>=1)
                    throw new InvalidOperationException($"Heavy gun recovery or audio {returned} / {peak}");
                Debug.Log($"BUNKOON_HEAVY_PASS residual={returned} peak={peak}");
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
