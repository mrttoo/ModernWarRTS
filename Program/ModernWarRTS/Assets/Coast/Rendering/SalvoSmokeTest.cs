using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        internal Vector3 VerifySalvo(int fired,int impacts)
        {
            if(podRounds.Count!=PodCount||strategyShots.Count!=0||blasts.Count!=impacts)
                throw new InvalidOperationException($"Salvo rounds={podRounds.Count} impacts={blasts.Count}");
            for(int i=0;i<PodCount;i++)
            {
                var r=podRounds[i];
                if(r.tube!=i||r.landed!=(i<impacts)||(r.ignition.scale>0)!=(i<fired))
                    throw new InvalidOperationException("Salvo timing "+i);
                if(i>=fired)continue;
                if(!r.ignition.dust||!r.trail.rocket||r.trail.start!=r.ignition.muzzle)
                    throw new InvalidOperationException("Salvo ignition "+i);
                for(int j=0;j<i;j++)
                {
                    var prev=podRounds[j];
                    if(r.time<=prev.time||r.trail.start==prev.trail.start||
                       Vector3.Distance(r.trail.At(.5f),prev.trail.At(.5f))<.42f||
                       Vector3.Distance(r.trail.goal,prev.trail.goal)<.5f)
                        throw new InvalidOperationException("Overlapping missile paths");
                }
                if(i>=impacts)continue;
                var hit=blasts[i];
                if(!hit.surface||!hit.triggered||!hit.explosive||hit.p!=r.trail.At(1)||
                   Mathf.Abs(hit.birth-r.time-r.duration)>.001f||i>0&&blasts[i-1].birth>=hit.birth)
                    throw new InvalidOperationException("Salvo impact "+i);
            }
            Debug.Log($"SALVO fired={fired} explosions={impacts}");
            return podRounds[0].trail.At(.5f);
        }

        internal bool SalvoCleared=>podRounds.Count==0&&strategyShots.Count==0&&blasts.Count==0;
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckSalvos()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=5;x<=11;x++)for(int y=8;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var pod=m.TestVehicle(Kind.Rocket,1,m.Tile(6,9));
            var tank=m.TestVehicle(Kind.Tank,2,m.Tile(10,9));
            m.TestVehicle(Kind.Infantry,1,m.Tile(8,10));
            pod.target=tank;
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            float peak=0;
            Vector3 firstPath=default;
            void Render(int i)
            {
                if(i==9||i==93||i==176||i==265)
                {
                    pod.lastVictim=tank;
                    pod.lastShotTick=m.Ticks;
                    pod.shots++;
                }
                var center=(pod.Position+tank.Position)*.5f+Vector3.up*.93f;
                view.CenterMap(center);
                view.StrategyCamera(ui,area);
                if(i<85)view.FrameDestruction(pod.Position+new Vector3(.22f,.71f,0),1.23f);
                else if(i>=172&&i<258)view.FrameDestruction(tank.Position+new Vector3(-.32f,.69f,0),1.67f);
                else view.FrameDestruction(center,2.60f);
                view.StrategyFrame(m,i<258?1f/60:1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
                if(i==9)firstPath=view.VerifySalvo(1,0);
                if(i==22)view.VerifySalvo(2,0);
                if(i==34&&view.VerifySalvo(3,0)!=firstPath)throw new InvalidOperationException("Trail moved");
                if(i==43||i==56||i==69)view.VerifySalvo(3,i==43?1:i==56?2:3);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"salvo.f32")));
                yield return FilmSequence("salvo",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                if(!view.SalvoCleared||peak<.005f||peak>=1)
                    throw new InvalidOperationException("Salvo cleanup or audio");
                Debug.Log($"BUNKOON_SALVO_PASS cleared=true peak={peak}");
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
