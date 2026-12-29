using System;
using System.Collections;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal (int pads,int boots) TestGroundMarks()
        {
            int pads=0,boots=0;
            foreach(var mark in tracks)
                if(mark.member<0)pads++;
                else if((playTime-mark.birth)*.84f<2.41f)boots++;
            return (pads,boots);
        }
    }

    public sealed partial class CoastGame
    {
        // Exercise real orders, movement ticks and rendering without affecting saves.
        IEnumerator CheckMovement()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            var tank=m.TestVehicle(Kind.Tank,1,m.Tile(4,8));
            var squad=m.TestVehicle(Kind.Infantry,1,m.Tile(4,9));
            var ship=m.TestVehicle(Kind.Frigate,1,m.Tile(4,1));
            view.StartStrategy(m);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            void Render(float dt,bool sea,bool close)
            {
                var center=sea?ship.Position:(tank.Position+squad.Position)*.5f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                if(close)view.FrameDestruction(center+Vector3.up*.12f,sea?1.28f:1.95f);
                view.StrategyFrame(m,dt,null,null,null,null,null,false);
            }
            Render(0,false,false);
            if(view.TestGroundMarks()!=(0,0)||view.TestWakeVertices>0)throw new InvalidOperationException("Idle effects");
            if(!m.Order(tank,m.Tile(8,8))||!m.Order(squad,m.Tile(8,9))||!m.Order(ship,m.Tile(8,1)))
                throw new InvalidOperationException("Movement orders "+m.Error);
            Time.captureFramerate=30;
            yield return FilmSequence("movement",300,frame=>
            {
                int ticks=(frame+1)*Battle.Hz/30;
                while(m.Ticks<ticks&&!m.Finished)m.Tick();
                Render(1f/30,frame>=150,true);
                if(frame==120)
                {
                    var (pads,boots)=view.TestGroundMarks();
                    Debug.Log($"MOVEMENT_CONTACTS pads={pads} boots={boots} wake={view.TestWakeVertices}");
                    if(pads<8||boots<3||view.TestWakeVertices<=100)throw new InvalidOperationException("Movement effects");
                    Render(0,false,true);
                    if(view.TestGroundMarks()!=(pads,boots))throw new InvalidOperationException("Pause changed marks");
                }
            });
            Time.captureFramerate=0;
            Render(0,false,false);
            yield return Capture("movement-map");
            for(int i=0;i<30*Battle.Hz;i++)
            {
                m.Tick();
                Render(1f/Battle.Hz,false,false);
                if(i%30==0)yield return null;
                if(tank.next==null&&squad.next==null&&ship.next==null&&view.TestGroundMarks()==(0,0)&&view.TestWakeVertices==0)break;
            }
            if(tank.next!=null||squad.next!=null||ship.next!=null||view.TestGroundMarks()!=(0,0)||view.TestWakeVertices!=0)
                throw new InvalidOperationException("Movement effects did not settle");
            yield return Capture("movement-rest");
            Debug.Log("BUNKOON_MOVEMENT_PASS");
        }
    }
}
