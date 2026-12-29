using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        // -coastTest -spatialTest. Sweep the real map camera, then follow a frigate.
        IEnumerator CheckSpatialAudio()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            var tank=m.TestVehicle(Kind.Tank,1,m.Tile(4,8));
            var squad=m.TestVehicle(Kind.Infantry,1,m.Tile(4,9));
            var heli=m.TestVehicle(Kind.Heli,1,m.Tile(11,6));
            var jet=m.TestVehicle(Kind.Fighter,1,m.Tile(14,6));
            var ship=m.TestVehicle(Kind.Frigate,1,m.Tile(4,1));
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            if(!m.Order(tank,m.Tile(8,8))||!m.Order(squad,m.Tile(8,9))||
                !m.Order(ship,m.Tile(12,1))||!m.Order(heli,m.Tile(18,6)))
                throw new InvalidOperationException("Sound movement orders "+m.Error);

            var sources=GetComponentsInChildren<AudioSource>();
            var missing=new HashSet<string>{"Treads","Boot","Gravel","Rotor","Turbine","Flyby","Wake","Surf"};
            int frame=0;
            float left=1,right=-1,far=0,near=0,peak=0,jetL=1,jetR=-1,shipFar=0,shipNear=0;
            bool tankEngine=false,shipEngine=false;
            void Render(int i)
            {
                frame=i;
                while(m.Ticks<(i+1)*Battle.Hz/30&&!m.Finished)m.Tick();
                if(i<180)
                {
                    float zoom=1+2.2f*SmoothStep(0,1,(i-26)/38f);
                    view.ZoomMap(zoom/view.CameraZoom,area.center,ui);
                    float sweep=Sin((i-68)*PI/59);
                    view.CenterMap((tank.Position+squad.Position)*.5f+Vector3.right*(3.8f*sweep));
                }
                else if(i<360)view.CenterMap(jet.Position+Vector3.forward*1.2f);
                else if(i<420)view.CenterMap(ship.Position);
                else
                {
                    if(i==420)view.FollowShip(ship);
                    float zoom=.56f+.97f*SmoothStep(0,1,(i-444)/65f);
                    view.ZoomMap(zoom/view.CameraZoom,area.center,ui);
                }
                view.StrategyCamera(ui,area);
                view.StrategyFrame(m,1f/30,null,null,null,null,null,false);
                view.ArmyAudio(sound,1);
                sound.UpdateMix(1f/30,m.Time);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var output=new BinaryWriter(File.Create(Path.Combine(captures,"spatial.f32")));
                yield return FilmSequence("spatial",540,Render,()=>
                {
                    peak=Max(peak,RecordBlock(output));
                    foreach(var source in sources)
                    {
                        if(!source.isPlaying||source.mute||source.volume<.001f||!source.clip)continue;
                        var clip=source.clip.name;
                        missing.Remove(clip);
                        if(clip=="Diesel"&&frame>65&&frame<170)tankEngine=true;
                        if(clip=="Diesel"&&frame>430)shipEngine=true;
                        if(clip=="Treads"&&frame<180)
                        {
                            if(frame<=25)far=Max(far,source.volume);
                            if(frame>65)
                            {
                                near=Max(near,source.volume);
                                left=Min(left,source.panStereo);
                                right=Max(right,source.panStereo);
                            }
                        }
                        if(clip=="Flyby"&&frame>=180&&frame<360)
                        {
                            jetL=Min(jetL,source.panStereo);
                            jetR=Max(jetR,source.panStereo);
                        }
                        if(clip=="Wake"&&frame>=438&&frame<445)shipFar=Max(shipFar,source.volume);
                        if(clip=="Wake"&&frame>514)shipNear=Max(shipNear,source.volume);
                    }
                });
                Debug.Log($"SPATIAL_AUDIO rate={AudioSettings.outputSampleRate} peak={peak} treads={far}->{near} pan={left}..{right} jet={jetL}..{jetR} wake={shipFar}->{shipNear} engines={tankEngine}/{shipEngine} missing={string.Join(",",missing)}");
                if(missing.Count!=0||!tankEngine||!shipEngine||left>-.2f||right<.2f||near<=far||shipNear<=shipFar||
                    jetR-jetL<.2f||peak<.01f||peak>=1)throw new InvalidOperationException("Spatial movement audio");
                for(int mode=0;mode<3;mode++)
                {
                    sound.SetPaused(mode==0);
                    sound.Muted=mode==2;
                    float level=0;
                    for(int i=0;i<12;i++)
                    {
                        if(mode==1)view.ArmyAudio(sound,1);
                        sound.UpdateMix(1f/30,m.Time);
                        yield return null;
                        float block=RecordBlock();
                        if(i>=6)level=Max(level,block);
                    }
                    if(mode==1?level<.005f:level>.0001f)
                        throw new InvalidOperationException("Pause/resume/mute "+mode+" peak "+level);
                }
                Debug.Log("BUNKOON_SPATIAL_PASS");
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
