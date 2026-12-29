using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal Vector3 VerifyMortar(StrategyUnit unit,bool launched)
        {
            var a=actors[unit.id];
            var d=a.discharge;
            if(strategyShots.Count!=1||!d.dust||d.scale<=0||d.ground.y<unit.tile.center.y)
                throw new InvalidOperationException("Mortar discharge");
            var shot=strategyShots[0];
            var path=shot.trail;
            var slope=(path.At(.002f)-path.start).normalized;
            float rise=path.At(.5f).y-Mathf.Max(path.start.y,path.goal.y);
            float alignment=Vector3.Dot(slope,d.bore);
            if(!path.mortar||path.rocket||path.start!=d.muzzle||launched&&a.model.Muzzle!=path.start||
                rise<1||alignment<.98f||path.At(1)!=shot.hit.p||!shot.hit.surface||
                Mathf.Abs(shot.hit.birth-path.last-shot.duration)>.001f)
                throw new InvalidOperationException($"Mortar trajectory rise={rise} alignment={alignment}");
            if(launched)Debug.Log($"MORTAR_ARC alignment={alignment} rise={rise} duration={shot.duration} dust={d.dust}");
            return path.At(.5f);
        }

        internal bool MortarCleared=>strategyShots.Count==0&&blasts.Count==0;
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckMortars()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=10;x++)for(int y=8;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var gun=m.TestVehicle(Kind.Mortar,2,m.Tile(9,9));
            var target=m.TestVehicle(Kind.Tank,1,m.Tile(6,9));
            m.TestVehicle(Kind.Infantry,1,m.Tile(7,10));
            gun.target=target;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0;
            Vector3 apex=default;
            void Render(int i)
            {
                bool shot=i==14||i==89||i==167||i==233||i==281;
                if(shot)
                {
                    gun.lastVictim=target;
                    gun.lastShotTick=m.Ticks;
                    gun.shots++;
                }
                var center=(gun.Position+target.Position)*.5f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                if(i<80)view.FrameDestruction(gun.Position+new Vector3(-.26f,.85f,0),1.16f);
                else if(i>=158&&i<222)view.FrameDestruction(target.Position+new Vector3(.46f,.95f,0),1.48f);
                else view.FrameDestruction(center+Vector3.up*1.24f,2.27f);
                view.StrategyFrame(m,i<222?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(shot)apex=view.VerifyMortar(gun,true);
                if((i==29||i==104||i==182||i==241||i==289)&&view.VerifyMortar(gun,false)!=apex)
                    throw new InvalidOperationException("Mortar trajectory moved during recoil");
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"mortar.f32")));
                yield return FilmSequence("mortar",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(!view.MortarCleared||peak<.005f||peak>=1)
                    throw new InvalidOperationException("Mortar cleanup or audio");
                Debug.Log($"BUNKOON_MORTAR_PASS cleared=true peak={peak}");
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
