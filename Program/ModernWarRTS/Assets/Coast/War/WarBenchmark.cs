#if UNITY_EDITOR || WAR_BENCHMARK
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Coast
{
    sealed partial class Hud
    {
        internal void AttachCheck(Camera camera)
        {
            canvas.GetComponent<UnityEngine.UI.CanvasScaler>().enabled=false;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=camera;
            canvas.planeDistance=2;
            canvas.scaleFactor=Scale=camera.targetTexture.width/1600f;
            W=1600;H=900;pointer=new Vector2(-30,-30);
            Canvas.ForceUpdateCanvases();
        }
    }

#if WAR_BENCHMARK
    // Only the explicit test build includes this fixture. Normal sortie limits
    // and the production combat, weapon and damage tables remain unchanged.
    public sealed partial class WarCombat
    {
        internal static WarCombat MassEncounter()
        {
            var b=new WarCombat{Mission=14,Limit=120,Deployed=144,Duel=true};
            int[] land={0,1,2,1,11,9,0,10,1,8},navy={3,12,13},aircraft={5,15,14};
            for(int team=0;team<2;team++)
            for(int i=0;i<144;i++)
            {
                bool air=i>=132,sea=i>=120&&!air;
                int kind=air?aircraft[i%3]:sea?navy[i%3]:land[(i+team*3)%10];
                float x=air||sea?1+(i%6)*1.8f:.7f+(i%10)*1.08f;
                float y=air?5+(i%12)*1.04f:sea?.7f+((i-120)/6)*1.51f:4.2f+(i/10)*1.15f;
                var a=b.Add(kind,team!=0,team==0?x:23-x,y);
                a.UnitId=a.Id;
                a.Ready=5+(a.Id*37)%24;
            }
            return b;
        }
    }

    sealed partial class Signals
    {
        internal int UploadedVertices=>mesh.vertexCount;
    }

    sealed partial class WarView
    {
        internal int EffectVertices=>pen.UploadedVertices;
        internal bool OnScreen(WarActor actor)
        {
            if(!pieces.TryGetValue(3000+actor.Id,out var piece)||piece.Frame!=iteration)return false;
            Vector3 p=cam.WorldToViewportPoint(piece.T.position);
            return p.z>0&&p.x>=0&&p.x<=1&&p.y>=0&&p.y<=1;
        }
        internal long UnitTriangles()
        {
            long sum=0;
            foreach(var entry in pieces)
            {
                if(entry.Key<3001||entry.Key>3288)continue;
                foreach(var f in entry.Value.T.GetComponentsInChildren<MeshFilter>())
                    if(f.sharedMesh&&f.TryGetComponent<MeshRenderer>(out var renderer)&&renderer.enabled)
                        for(int i=0;i<f.sharedMesh.subMeshCount;i++)sum+=f.sharedMesh.GetIndexCount(i)/3;
            }
            return sum;
        }
    }

    sealed partial class WarScreen
    {
        double viewFinished,hudFinished;
        struct FrameCost
        {
            public int ticks,alive,visible,shots,projectiles,fx;
            public long allocated;
            public double ms,ai,models,hud,upload,canvas,submit,engine;
        }

        static double ClockSeconds=>Time.realtimeSinceStartupAsDouble;
        internal IEnumerator Benchmark(Camera camera,string folder)
        {
            StartSession(WarOnline.Local(testing:true));
            if(!Send("join",0,text:title)||C==null)throw new InvalidOperationException(note);
            int renders=0;
            void Rendered(Camera c){if(c==camera)renders++;}
            Camera.onPostRender+=Rendered;
            var sync=new Texture2D(1,1,TextureFormat.RGB24,false);
            void ReadTarget(Texture2D to)
            {
                var prior=RenderTexture.active;
                RenderTexture.active=camera.targetTexture;
                to.ReadPixels(new Rect(0,0,to.width,to.height),0,0,false);
                RenderTexture.active=prior;
            }
            // Batch mode has no visible swap chain. Render the game and UI to
            // the real MSAA target, and drain queued GPU work at both boundaries.
            var frames=new FrameCost[5000];
            for(int pass=0;pass<=4;pass++)
            {
                bool realtime=pass==4;
                var b=WarCombat.MassEncounter();
                C.Run=new WarRun{Mission=14,Phase=2,Battle=b,Original=144,Deployed=144};
                lastTick=0;
                Draw();view.Frame(11.5f,8.3f,.865f);
                for(int n=0;n<8;n++){Draw();Canvas.ForceUpdateCanvases();camera.Render();yield return null;}
                long tris=view.UnitTriangles();
                GC.Collect();
                ReadTarget(sync);
                renders=0;
                int count=0,minShown=288,maxFx=0,peakFlying=0;
                double start=ClockSeconds,last=start;
                while(b.Ticks<120&&count<frames.Length)
                {
                    double frameStart=last;
                    long bytes=GC.GetAllocatedBytesForCurrentThread();
                    int target=realtime?Math.Min(120,(int)((frameStart-start)*WarCombat.Hz)):(count+1)/3;
                    while(b.Ticks<target&&!b.Done)b.Step();
                    if(b.Done)throw new InvalidOperationException("Early end");
                    double simulated=ClockSeconds;
                    Draw();
                    double drawn=ClockSeconds;
                    Canvas.ForceUpdateCanvases();
                    double canvasDone=ClockSeconds;
                    camera.Render();
                    double submitted=ClockSeconds;
                    var f=new FrameCost{ticks=b.Ticks,projectiles=b.Shots.Count,fx=view.EffectVertices,
                        allocated=GC.GetAllocatedBytesForCurrentThread()-bytes};
                    foreach(var a in b.Actors)
                    {
                        f.shots+=a.Shots;
                        if(!a.Alive||a.Kind<0)continue;
                        f.alive++;
                        if(view.OnScreen(a))f.visible++;
                    }
                    minShown=Math.Min(minShown,f.visible);maxFx=Math.Max(maxFx,f.fx);
                    peakFlying=Math.Max(peakFlying,f.projectiles);
                    yield return null;
                    if(b.Ticks==120)ReadTarget(sync);
                    last=ClockSeconds;
                    f.ms=(last-frameStart)*1000;f.ai=(simulated-frameStart)*1000;
                    f.models=(viewFinished-simulated)*1000;f.hud=(hudFinished-viewFinished)*1000;
                    f.upload=(drawn-hudFinished)*1000;f.canvas=(canvasDone-drawn)*1000;
                    f.submit=(submitted-canvasDone)*1000;f.engine=(last-submitted)*1000;
                    frames[count++]=f;
                }
                double seconds=last-start;
                var final=frames[count-1];
                Debug.Log(FormattableString.Invariant($"WAR_RESULT pass={pass} realtime={realtime} frames={count} renders={renders} seconds={seconds:F4} fps={count/seconds:F2} tick={b.Ticks} alive={final.alive} minShown={minShown} shots={final.shots} peakFlying={peakFlying} peakFx={maxFx} initialTriangles={tris}"));
                if(pass==0)
                {
                    var image=new Texture2D(camera.pixelWidth,camera.pixelHeight,TextureFormat.RGB24,false);
                    ReadTarget(image);
                    File.WriteAllBytes(Path.Combine(folder,"battle.png"),image.EncodeToPNG());
                    UnityEngine.Object.Destroy(image);
                }
                else
                {
                    string name=realtime?"live":"run"+pass;
                    File.WriteAllText(Path.Combine(folder,name+".json"),JsonUtility.ToJson(b));
                    using var log=new StreamWriter(Path.Combine(folder,name+".csv"));
                    log.WriteLine("frame,tick,alive,shown,shots,inflight,fxVertices,mainBytes,ms,ai,modelsFx,hud,upload,canvas,submit,engine");
                    for(int i=0;i<count;i++)
                    {
                        var s=frames[i];
                        log.WriteLine(FormattableString.Invariant($"{i},{s.ticks},{s.alive},{s.visible},{s.shots},{s.projectiles},{s.fx},{s.allocated},{s.ms:F5},{s.ai:F5},{s.models:F5},{s.hud:F5},{s.upload:F5},{s.canvas:F5},{s.submit:F5},{s.engine:F5}"));
                    }
                }
                if(count!=renders||minShown<200||b.Ticks!=120||final.shots<500||final.alive>=288||maxFx<5000||peakFlying<10)
                    throw new InvalidOperationException("Incomplete mass battle");
            }
            Camera.onPostRender-=Rendered;
            UnityEngine.Object.Destroy(sync);
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator RunWarBenchmark()
        {
            AudioListener.pause=true;
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-warOutput")+1;
            if(index==0||index>=args.Length||!args.Contains("-disableAudio")){Application.Quit(2);yield break;}
            var folder=Directory.CreateDirectory(args[index]).FullName;
            GameText.Load(0);
            var camera=new StageView().WarCamera(true);
            camera.enabled=false;
            camera.targetTexture=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            camera.aspect=16f/9;
            var hud=new Hud();
            hud.AttachCheck(camera);
            var screen=new WarScreen(hud,camera,null,()=>null,()=>{});
            Debug.Log($"WAR_DEVICE {Application.unityVersion} {SystemInfo.processorType} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {camera.pixelWidth}x{camera.pixelHeight} MSAA={camera.targetTexture.antiAliasing}");
            var test=screen.Benchmark(camera,folder);
            while(true)
            {
                try{if(!test.MoveNext())break;}
                catch(Exception ex){Debug.LogException(ex);Application.Quit(1);yield break;}
                yield return test.Current;
            }
            Debug.Log("WAR_BENCH_OK");
            Application.Quit(0);
        }
    }
#endif
}
#endif
