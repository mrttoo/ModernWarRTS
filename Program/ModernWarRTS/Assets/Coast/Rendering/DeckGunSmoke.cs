using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        internal float DeckTravel()
        {
            if(Vector3.Cross(gun.localPosition,DeckAxis).magnitude>.0001f)
                throw new InvalidOperationException("Barrel moved off axis");
            return -Vector3.Dot(gun.localPosition,DeckAxis);
        }
    }

    sealed partial class StageView
    {
        internal Vector3 VerifyDeckGun(StrategyMatch match,StrategyUnit unit,bool firing)
        {
            var a=actors[unit.id];
            var d=a.discharge;
            float travel=a.model.DeckTravel();
            if(d.dust||d.scale<=0||!OpenSea(d.ground,match)||Mathf.Abs(d.ground.y+.14f)>.001f||
                (firing?travel<.086f:travel>.001f)||(a.kind==Kind.Escort)==(d.muzzle==d.secondMuzzle))
                throw new InvalidOperationException($"Deck gun {unit.kind} travel={travel} water={d.ground} scale={d.scale}");
            Debug.Log($"DECK_GUN {unit.kind} slide={travel} origin={d.ground}");
            return d.ground;
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckDeckGuns()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=3;x<=15;x++)for(int y=0;y<=2;y++)m.Tile(x,y).SetTerrain(GroundType.Water);
            var ship=m.TestVehicle(Kind.Frigate,1,m.Tile(5,1));
            var patrol=m.TestVehicle(Kind.Boat,2,m.Tile(8,1));
            var escort=m.TestVehicle(Kind.Escort,1,m.Tile(11,1));
            var enemy=m.TestVehicle(Kind.Frigate,2,m.Tile(14,1));
            ship.target=patrol;
            escort.target=enemy;
            patrol.target=ship;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0;
            Vector3 origin=default;
            void Render(int i)
            {
                var unit=i<100?ship:i<190?escort:i<260?patrol:ship;
                int frame=i-(i<100?0:i<190?100:i<260?190:260);
                if(i>=260)
                {
                    ship.next=m.Tile(6,1);
                    ship.elapsed=Mathf.Min(ship.Duration-1,Mathf.RoundToInt(frame*ship.Duration/100f));
                }
                if(frame==12||i==324)
                {
                    unit.lastVictim=unit.target;
                    unit.lastShotTick=m.Ticks;
                    unit.shots++;
                }
                var center=i<260?unit.Position+new Vector3(unit==patrol?-.22f:.39f,.23f,0):
                    (ship.Position+patrol.Position)*.5f+Vector3.up*.22f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                view.FrameDestruction(center,i<100?.82f:i<190?.94f:i<260?.93f:2.04f);
                view.StrategyFrame(m,i<190?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==(i<190?16:14))origin=view.VerifyDeckGun(m,unit,true);
                if(frame==50&&origin!=view.VerifyDeckGun(m,unit,false))
                    throw new InvalidOperationException("Spray followed the hull");
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"naval.f32")));
                yield return FilmSequence("naval",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(peak<.005f||peak>=1)throw new InvalidOperationException("Deck gun audio");
                Debug.Log($"BUNKOON_NAVAL_PASS peak={peak}");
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
