using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal int FloatingFields=>flotsam.Count;
        internal void VerifySinking(Kind kind)
        {
            if(sinkingShips.Count!=1||sinkingShips[0].nextBurst!=deckSites.Length||
               sinkingShips[0].actor.kind!=kind||flotsam.Count!=1)
                throw new InvalidOperationException("Incomplete deck explosions "+kind);
            Debug.Log($"SHIP_BREAKUP {kind} bursts={sinkingShips[0].nextBurst} fire={sinkingShips[0].fireSeconds}");
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckShipwreck()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            var tile=m.Tile(6,1);
            var ship=m.TestVehicle(Kind.Frigate,1,tile);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            view.CenterMap(tile.center);
            view.StrategyCamera(ui,area);
            void Draw(float dt)=>view.StrategyFrame(m,dt,null,null,null,null,null,false);
            Draw(0);
            var hull=view.TestHull(ship);
            var trim=hull.rotation;
            void Render(int frame)
            {
                if(frame==24)m.TestLethalHit(ship);
                float t=Mathf.SmoothStep(0,1,(frame-386)/102f);
                view.FrameDestruction(tile.center+Vector3.up*(.47f-.39f*t),1.13f-.23f*t);
                Draw(1f/30);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==380)
                {
                    view.VerifySinking(ship.kind);
                    if(Quaternion.Angle(trim,hull.rotation)<15)throw new InvalidOperationException("Hull not listing");
                    var p=hull.position;
                    Draw(0);
                    if(hull.position!=p)throw new InvalidOperationException("Sink while paused");
                }
                if(frame==546||frame==719)
                {
                    if(view.SinkingCount!=0||view.FloatingFields!=1||view.FragmentCount!=0)
                        throw new InvalidOperationException("Missing floating debris");
                }
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                float peak=0;
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"shipwreck.f32")));
                yield return FilmSequence("shipwreck",720,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                Draw(4);
                if(view.FloatingFields!=0||peak<.01f||peak>=1)throw new InvalidOperationException("Cleanup or audio");
                Debug.Log($"BUNKOON_SHIPWRECK_PASS expired=true peak={peak}");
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
