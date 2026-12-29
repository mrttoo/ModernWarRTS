using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class CoastGame
    {
        // Measure audio and the rendered camera kick from the same volleys.
        IEnumerator CheckWeaponAudio()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            var tank=m.TestVehicle(Kind.Tank,1,m.Tile(6,9));
            var squad=m.TestVehicle(Kind.Infantry,1,m.Tile(7,10));
            var gun=m.TestVehicle(Kind.Artillery,1,m.Tile(5,8));
            var rocket=m.TestVehicle(Kind.Rocket,1,m.Tile(5,10));
            var enemy=m.TestVehicle(Kind.Tank,2,m.Tile(10,9));
            var guard=m.TestVehicle(Kind.Infantry,2,m.Tile(9,10));
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            var center=(tank.Position+enemy.Position)*.5f;
            void Shoot(StrategyUnit from,StrategyUnit to)
            {
                from.target=from.lastVictim=to;
                from.lastShotTick=m.Ticks;
                from.shots++;
            }
            var sources=GetComponentsInChildren<AudioSource>();
            int frame=0,impact=-1;
            var camera=Camera.main;
            Vector3 original=default;
            var shake=new float[360];
            void Measure(Camera current)
            {
                if(current!=camera)return;
                Vector2 shift=current.WorldToScreenPoint(center)-original;
                shake[frame]=shift.magnitude;
            }
            float far=0,near=0,launch=0,blast=0,peak=0,left=1,right=-1;
            bool rifle=false,missile=false;
            void Render(int i)
            {
                frame=i;
                if(i==5||i==75||i==295||i==322)Shoot(tank,enemy);
                if(i==33||i==43||i==100||i==262||i==274)Shoot(squad,guard);
                if(i==108||i==268)Shoot(guard,squad);
                if(i==125||i==205||i==311)Shoot(gun,enemy);
                if(i==159||i==311)Shoot(rocket,enemy);
                if(i==182||i==281)Shoot(enemy,tank);
                float zoom=1+2.2f*SmoothStep(0,1,(i-39)/32f);
                view.ZoomMap(zoom/view.CameraZoom,area.center,ui);
                float sweep=SmoothStep(0,1,(i-205)/16f)-SmoothStep(0,1,(i-226)/31f);
                view.CenterMap(Vector3.Lerp(center-Vector3.right*.58f,gun.Position-Vector3.right*2.5f,sweep));
                view.StrategyCamera(ui,area);
                original=camera.WorldToScreenPoint(center);
                view.StrategyFrame(m,1f/30,null,null,null,null,null,false);
                sound.UpdateMix(1f/30,m.Time);
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            Camera.onPreRender+=Measure;
            try
            {
                using var output=new BinaryWriter(File.Create(Path.Combine(captures,"weapons.f32")));
                yield return FilmSequence("weapons",360,Render,()=>
                {
                    peak=Max(peak,RecordBlock(output));
                    if((camera.WorldToScreenPoint(center)-original).magnitude>.01f)
                        throw new InvalidOperationException("Shake changed targeting coordinates");
                    foreach(var source in sources)
                    {
                        if(!source.isPlaying||source.mute||source.volume<.001f||!source.clip)continue;
                        switch(source.clip.name)
                        {
                            case "Rifle":case "RifleAlt":rifle=true;break;
                            case "Salvo":missile=true;break;
                            case "Tank" when frame<30:far=Max(far,source.volume);break;
                            case "Tank" when frame>=75&&frame<95:
                                near=Max(near,source.volume);
                                launch=Min(launch,source.panStereo);
                                break;
                            case "Blast" when frame>=75&&frame<95:
                                if(impact<0)impact=frame;
                                blast=Max(blast,source.panStereo);
                                break;
                            case "Howitzer" when frame>=205:
                                left=Min(left,source.panStereo);
                                right=Max(right,source.panStereo);
                                break;
                        }
                    }
                });
                Debug.Log($"WEAPON_AUDIO rate={AudioSettings.outputSampleRate} peak={peak} tank={far}->{near} launch={launch} hit={blast} frame={impact} howitzer={left}..{right} rifle={rifle} missile={missile}");
                if(far<=0||near<=far||launch>=0||blast<=0||impact<=75||left>=0||right<=0||
                    !rifle||!missile||peak<.01f||peak>=1)
                    throw new InvalidOperationException("Weapon audio projection");
                Debug.Log("BUNKOON_WEAPONS_PASS");
                float cap=StageView.ShakeLimit*camera.pixelHeight;
                Debug.Log($"CAMERA_SHAKE px recoil={shake[5]}->{shake[75]} tank={shake[80]} artillery={shake[141]} missile={shake[175]} volley={shake[327]} cap={cap}");
                if(shake[5]<=0||shake[75]<=shake[5]||shake[80]<=0||shake[141]<=shake[80]||
                    shake[175]<=shake[141]||shake[327]<cap-.02f||Max(shake)>cap+.02f||
                    shake[359]>.01f||Array.Exists(shake[30..55],x=>x>.01f))
                    throw new InvalidOperationException("Camera recoil, impact or recovery");
                Debug.Log("BUNKOON_SHAKE_PASS");
            }
            finally
            {
                Camera.onPreRender-=Measure;
                sound.Muted=true;
                AudioRenderer.Stop();
                Time.captureFramerate=0;
            }
        }
    }
}
