using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal StrategyTile AheadOf(StrategyMatch match,StrategyUnit u)
        {
            var a=actors[u.id];
            return TileBelow(a.T.position+a.T.right*6.1f,match);
        }

        internal void VerifyBurst(StrategyUnit shooter,bool sea)
        {
            int count=0,spray=0;
            foreach(var r in airRounds)
            {
                if(r.shooter!=shooter.id)continue;
                if(r.flight<=0||!r.arrived||r.start==r.goal||r.water!=(!r.plate&&sea))
                    throw new InvalidOperationException($"Air shot {r.index} flight={r.flight} hit={r.arrived} water={r.water}");
                foreach(var prev in airRounds)
                    if(prev.shooter==r.shooter&&prev.index==r.index-1&&
                       (prev.time>=r.time||prev.goal==r.goal))
                        throw new InvalidOperationException("Overlapping burst");
                if(r.water)spray++;
                count++;
            }
            Debug.Log($"BURST {shooter.kind} count={count} water={spray}");
            if(count!=7)throw new InvalidOperationException("Incomplete burst");
        }

        internal bool AirGunsCleared=>airRounds.Count==0;
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckAirGuns()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=10;x++)
            {
                m.Tile(x,9).SetTerrain(GroundType.Plain);
                m.Tile(x,1).SetTerrain(GroundType.Water);
            }
            var heli=m.TestVehicle(Kind.Heli,1,m.Tile(6,9));
            var foe=m.TestVehicle(Kind.Infantry,2,m.Tile(8,9));
            var hunter=m.TestVehicle(Kind.Heli,1,m.Tile(5,1));
            var boat=m.TestVehicle(Kind.Frigate,2,m.Tile(8,1));
            heli.target=foe;
            hunter.target=boat;
            StrategyUnit jet=null,bogey=null;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0;
            void Render(int i)
            {
                if(i==268)jet=m.TestVehicle(Kind.Fighter,1,m.Tile(5,5));
                if(i==269)jet.target=bogey=m.TestVehicle(Kind.Heli,2,view.AheadOf(m,jet));
                var firing=i==12||i==98||i==141?heli:i==188||i==230?hunter:i==271?jet:null;
                if(firing!=null)
                {
                    firing.lastVictim=firing.target;
                    firing.lastShotTick=m.Ticks;
                    firing.shots++;
                }
                var center=i<90?view.StrategyPosition(heli)+new Vector3(.45f,0,0):
                    i<180?(view.StrategyPosition(heli)+foe.Position)*.5f:
                    i<270?Vector3.Lerp(view.StrategyPosition(hunter),boat.Position,.59f):
                    (view.StrategyPosition(jet)+view.StrategyPosition(bogey))*.5f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                if(i>=135&&i<180)view.FrameDestruction(foe.Position+Vector3.up*.39f,1.06f);
                else if(i>=225&&i<270)view.FrameDestruction(boat.Position+Vector3.up*.23f,1.28f);
                else view.FrameDestruction(center,i<90?.97f:i<180?1.78f:i<270?2.39f:2.2f);
                view.StrategyFrame(m,i<90||i>=270?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(i==115)view.VerifyBurst(heli,false);
                if(i==205)view.VerifyBurst(hunter,true);
                if(i==310)view.VerifyBurst(jet,false);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"airgun.f32")));
                yield return FilmSequence("airgun",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(!view.AirGunsCleared||peak<.005f||peak>=1)
                    throw new InvalidOperationException("Air cannon cleanup or audio");
                Debug.Log($"BUNKOON_AIRGUN_PASS cleared=true peak={peak}");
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
