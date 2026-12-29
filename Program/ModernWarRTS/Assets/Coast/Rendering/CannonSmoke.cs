using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        internal float TestSetback(StrategyUnit unit)
        {
            var a=actors[unit.id];
            return Vector3.Dot(a.discharge.muzzle-a.model.Muzzle,a.discharge.bore)/a.T.localScale.x;
        }
    }

    public sealed partial class CoastGame
    {
        // -coastTest -cannonTest. Two close-ups, then the regular play camera.
        IEnumerator CheckCannons()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=9;x++)
                for(int y=8;y<=9;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var tank=m.TestVehicle(Kind.Tank,1,m.Tile(6,9));
            var gun=m.TestVehicle(Kind.Artillery,1,m.Tile(6,8));
            var enemy=m.TestVehicle(Kind.Tank,2,m.Tile(9,9));
            tank.target=gun.target=enemy;
            enemy.target=tank;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            void Fire(StrategyUnit unit)
            {
                unit.lastVictim=unit.target;
                unit.lastShotTick=m.Ticks;
                unit.shots++;
            }
            float armor=0,siege=0,returned=0,peak=0;
            void Render(int i)
            {
                if(i==15||i==70||i==226||i==305)Fire(tank);
                if(i==117||i==194||i==289)Fire(gun);
                if(i==251||i==325)Fire(enemy);
                view.CenterMap((tank.Position+enemy.Position)*.5f+Vector3.forward*.56f);
                view.StrategyCamera(ui,area);
                if(i<101)view.FrameDestruction(tank.Position+new Vector3(.43f,.49f,0),1.13f);
                else if(i<222)view.FrameDestruction(gun.Position+new Vector3(.46f,.77f,0),1.39f);
                view.StrategyFrame(m,1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(i==17)armor=view.TestSetback(tank);
                if(i==119)siege=view.TestSetback(gun);
                if(i==44||i==151)returned=Max(returned,Abs(view.TestSetback(i==44?tank:gun)));
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"cannon.f32")));
                yield return FilmSequence("cannon",360,Render,()=>peak=Max(peak,RecordBlock(file)));
                Debug.Log($"CANNON recoil={armor} howitzer={siege} residual={returned} peak={peak}");
                if(armor<.15f||siege<.21f||returned>.002f||peak<.01f||peak>=1)
                    throw new InvalidOperationException("Barrel travel, return or sound");
                Debug.Log("BUNKOON_CANNON_PASS");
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
