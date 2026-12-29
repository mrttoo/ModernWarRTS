using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal void VerifyArmorWreck(Vector3 p,bool landed)
        {
            Fragment hull=null,top=null;
            for(int i=0;i<flying;i++)
            {
                if(debris[i].hull)hull=debris[i];
                if(debris[i].tower)top=debris[i];
            }
            if(hull==null||!hull.resting||Vector3.Distance(hull.center,p)>.08f||
                top==null||top.resting!=landed||top.filter.sharedMesh==hull.filter.sharedMesh||
                top.snapshot.bounds.size.x<.62f)
                throw new InvalidOperationException("Missing hull or gun assembly");
            var delta=top.center-hull.center;
            if(!landed&&(delta.y<1.35f||flying<14)||landed&&(delta.magnitude<.58f||flying!=2))
                throw new InvalidOperationException("Turret flight or landing "+delta+" parts="+flying);
            Debug.Log($"ARMOR_WRECK landed={landed} separation={delta} pieces={flying} burn={hull.fireSeconds}s");
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckArmorWrecks()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=4;x<=8;x++)for(int y=6;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            view.StartStrategy(m);
            view.StrategyCamera(ui,new Rect(0,0,ui.W,ui.H));
            StrategyUnit unit=null;
            Vector3 origin=default;
            void Render(int i)
            {
                int frame=i%180;
                if(frame==0)
                {
                    m.ResetTestEffects();
                    unit=m.TestVehicle(i==0?Kind.Tank:Kind.Artillery,1,m.Tile(6,8));
                    origin=unit.Position;
                    view.CenterMap(origin);
                    view.StrategyCamera(ui,new Rect(0,0,ui.W,ui.H));
                    view.FrameDestruction(origin+Vector3.up*.87f,1.79f);
                }
                if(frame==15)m.TestLethalHit(unit);
                view.StrategyFrame(m,frame<120?1f/30:.2f,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==30||frame==111||frame==164)view.VerifyArmorWreck(origin,frame>30);
                if(frame==179&&view.FragmentCount!=0)throw new InvalidOperationException("Wreck cleanup");
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                float peak=0;
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"wreck.f32")));
                yield return FilmSequence("wreck",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                Debug.Log($"BUNKOON_WRECK_PASS peak={peak}");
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
