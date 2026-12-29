using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal void VerifyCrashTrail()
        {
            if(crashes.Count!=1||!Falling||blasts.Count!=0||flying!=0)
                throw new InvalidOperationException("Early explosion");
            var c=crashes[0];
            if(c.smoke.Count<20||c.actor.T.position.y>=c.start.y||
               Quaternion.Angle(c.heading,c.actor.T.rotation)<15)
                throw new InvalidOperationException("Missing spin or engine trail");
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckCrashSequence()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=4;x<=9;x++)for(int y=6;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            view.StartStrategy(m);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            StrategyUnit plane=null;
            Transform body=null;
            Vector3 center=default;
            var impact=view.CrashSound;
            int hits=0;
            bool wet=false;
            view.CrashSound=(point,water)=>{hits++;wet=water;impact?.Invoke(point,water);};
            void Draw(float dt)=>view.StrategyFrame(m,dt,null,null,null,null,null,false);
            void Render(int i)
            {
                int shot=i/180,frame=i%180;
                bool water=shot>=2,jet=shot%2==1;
                var tile=m.Tile(6,water?1:8);
                if(frame==0)
                {
                    if(shot>0)Draw(16);
                    if(view.CrashInProgress||view.FragmentCount!=0)throw new InvalidOperationException("Crash cleanup");
                    m.ResetTestEffects();
                    plane=m.TestVehicle(jet?Kind.Fighter:Kind.Heli,1,tile);
                    view.CenterMap(tile.center);
                    view.StrategyCamera(ui,area);
                    Draw(0);
                    body=view.TestHull(plane);
                    center=body.position;
                }
                const int down=13;
                int contact=down+Rules.CrashTicks(plane.kind)*30/Battle.Hz;
                if(frame==down)m.TestLethalHit(plane);
                float approach=Mathf.SmoothStep(0,1,(frame-contact+27)/27f);
                Vector3 end=tile.center+Vector3.up*(water?1.17f:.87f);
                var focus=body?Vector3.Lerp(body.position+Vector3.up*.13f,end,approach):end;
                center=Vector3.Lerp(center,focus,.24f);
                view.FrameDestruction(center,Mathf.Lerp(jet?1.79f:1.45f,water?2.56f:2.19f,approach));
                Draw(1f/30);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==down+37)view.VerifyCrashTrail();
                if(frame<contact&&(hits!=shot||view.ImpactCount!=0||view.FragmentCount!=0))
                    throw new InvalidOperationException("Midair impact");
                if(frame==contact+1)
                {
                    view.AssertImpact(m,water,true);
                    if(hits!=shot+1||wet!=water||view.Falling)throw new InvalidOperationException("Surface timing");
                }
                if(frame==179)
                {
                    view.AssertImpact(m,water,false);
                    if(hits!=shot+1||view.CrashInProgress||(water?view.FragmentCount>0:view.WreckCount==0))
                        throw new InvalidOperationException("Unexpected wreckage "+plane.kind);
                    Debug.Log($"CRASH_SEQUENCE {plane.kind} sea={water} seconds={(contact-down)/30f} wrecks={view.WreckCount}");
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
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"crash.f32")));
                yield return FilmSequence("crash",720,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                Debug.Log($"BUNKOON_CRASH_PASS hits={hits} peak={peak}");
            }
            finally
            {
                view.CrashSound=impact;
                sound.Muted=true;
                AudioRenderer.Stop();
                Time.captureFramerate=0;
            }
        }
    }
}
