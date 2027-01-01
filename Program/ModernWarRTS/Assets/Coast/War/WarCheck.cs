#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Coast
{
    public static class WarCheck
    {
        public static void BuildBenchmark()
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-warOutput")+1;
            if(!Application.isBatchMode||i==0||i>=args.Length||!Path.IsPathRooted(args[i]))
                throw new ArgumentException("Use -warOutput with an absolute test directory");
            var result=UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions{
                scenes=new[]{"Assets/Coast/Stage.unity"},
                locationPathName=Path.Combine(args[i],"WarBench.exe"),
                target=UnityEditor.BuildTarget.StandaloneWindows64,
                extraScriptingDefines=new[]{"WAR_BENCHMARK"}
            });
            if(result.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("WarBench build failed");
            Debug.Log("WarBench built");
        }

        // Editor only. Run in a new batch process, without loading a player profile.
        public static void Run()
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-warOutput")+1;
            if(!Application.isBatchMode||i==0||i>=args.Length||!Path.IsPathRooted(args[i]))
                throw new ArgumentException("-batchmode -disableAudio -warOutput <directory> required");
            var output=Directory.CreateDirectory(args[i]).FullName;
            AudioListener.pause=true;
            int legacy=Array.IndexOf(args,"-warLegacy")+1;
            if(legacy>0)WarOnline.CheckLegacyMap(args[legacy]);
            int fight=Array.IndexOf(args,"-warLegacyBattle")+1;
            if(fight>0)WarOnline.CheckLegacyMap(args[fight]);
            GameText.Load(0);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            int aa=QualitySettings.antiAliasing,lights=QualitySettings.pixelLightCount,cascades=QualitySettings.shadowCascades;
            var shadows=QualitySettings.shadows;
            var resolution=QualitySettings.shadowResolution;
            var projection=QualitySettings.shadowProjection;
            float distance=QualitySettings.shadowDistance;
            var camera=new StageView().WarCamera(true);
            var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
            var prior=RenderTexture.active;
            string spectateKey="WarCheck.AutoSpectate."+Guid.NewGuid().ToString("N");
            try
            {
                camera.enabled=false;
                camera.targetTexture=rt;
                camera.aspect=1600f/900;
                var hud=new Hud();
                hud.AttachCheck(camera);
                var panel=new WarScreen(hud,camera,null,()=>null,()=>{},spectateKey);
                Action<int> render=n=>{
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,1600,900),0,0);
                    image.Apply();
                    RenderTexture.active=prior;
                    string file=Path.Combine(output,n.ToString("00")+".png");
                    File.WriteAllBytes(file,image.EncodeToPNG());
                    Debug.Log("WarCheck "+file);
                };
                if(Array.IndexOf(args,"-warExpeditionsOnly")>=0)
                {
                    panel.CheckExpeditions(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warHomeRaidOnly")>=0)
                {
                    panel.CheckHomeRaid(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warDefenseCallOnly")>=0)
                {
                    panel.CheckDefenseCall(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warCoalitionOnly")>=0)
                {
                    panel.CheckCoalition(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warAttackCallOnly")>=0)
                {
                    panel.CheckAttackCall(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warNpcAssaultOnly")>=0)
                {
                    panel.CheckNpcAssault(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warAssaultOnly")>=0)
                {
                    panel.CheckAssault(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warColumnsOnly")>=0)
                {
                    panel.CheckColumns(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                if(Array.IndexOf(args,"-warContactsOnly")>=0)
                {
                    panel.CheckContacts(render,output);
                    Debug.Log("WarCheck OK");
                    return;
                }
                panel.CheckScenes(render);
                panel.CheckFirstRun(render,output);
                panel.CheckExpeditions(render,output);
                panel.CheckAid(render,output);
                panel.CheckRelief(render,output);
                panel.CheckNavigation(render);
                panel.CheckContacts(render,output);
                panel.CheckColumns(render,output);
                panel.CheckAssault(render,output);
                panel.CheckNpcAssault(render,output);
                panel.CheckAttackCall(render,output);
                panel.CheckCoalition(render,output);
                panel.CheckDefenseCall(render,output);
                panel.CheckHomeRaid(render,output);
                int loopback=Array.IndexOf(args,"-warLoopback")+1;
                if(loopback>0)CheckNetwork(int.Parse(args[loopback]));
                Debug.Log("WarCheck OK");
            }
            finally
            {
                PlayerPrefs.DeleteKey(spectateKey);
                PlayerPrefs.DeleteKey(spectateKey+".Player");
                PlayerPrefs.DeleteKey(spectateKey+".NPC");
                WarScreen.ClearWatchSettings(spectateKey);
                PlayerPrefs.Save();
                camera.targetTexture=null;RenderTexture.active=prior;
                rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
                QualitySettings.antiAliasing=aa;QualitySettings.pixelLightCount=lights;
                QualitySettings.shadowCascades=cascades;QualitySettings.shadows=shadows;
                QualitySettings.shadowResolution=resolution;QualitySettings.shadowProjection=projection;
                QualitySettings.shadowDistance=distance;
            }
        }

        static void CheckNetwork(int port)
        {
            var endpoint=new Uri("ws://127.0.0.1:"+port+"/play");
            byte[] Guest()=>Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).ToArray();
            using var a=WarOnline.Connect(endpoint,false,Guest());
            using var b=WarOnline.Connect(endpoint,false,Guest());
            void Until(string step,Func<bool> condition)
            {
                var timer=System.Diagnostics.Stopwatch.StartNew();
                do
                {
                    a.Tick();b.Tick();
                    if(a.Lost||b.Lost||a.Error!=""||b.Error!="")
                        throw new InvalidOperationException(step+" "+a.Error+" "+b.Error);
                    if(!a.Busy&&!b.Busy&&condition())return;
                    System.Threading.Thread.Sleep(12);
                }while(timer.ElapsedMilliseconds<12000);
                throw new TimeoutException(step);
            }
            Until("handshake",()=>a.Front!=null&&b.Front!=null);
            a.Send(new WarCommand{Op="join",Text="Alpha"});
            b.Send(new WarCommand{Op="join",Text="Bravo"});
            Until("join",()=>a.Company!=null&&b.Company!=null);
            a.Send(new WarCommand{Op="guild",Text="Test Company"});
            Until("create",()=>b.Front.Guild(a.Company.Seat)!=null);
            b.Send(new WarCommand{Op="guildjoin",A=b.Front.Guild(a.Company.Seat).Id});
            Until("members",()=>a.Front.Guild(a.Company.Seat)?.Members.Count==2&&
                b.Front.Guild(b.Company.Seat)?.Members.Count==2);
            a.Send(new WarCommand{Op="build",A=1,B=5,C=5});
            Until("balances",()=>a.Company.Gold==1000&&a.Company.Jobs.Count==1&&b.Company.Gold==1200);
            Debug.Log("WarCheck multiplayer OK - 2 Unity guests, shared guild, independent construction and balances");
        }
    }

    sealed partial class WarScreen
    {
        // Exercise actual registered HUD targets. Do not synthesize OS mouse/keyboard input.
        internal void CheckFirstRun(Action<int> capture,string output)
        {
            StartSession(null);Draw();capture(10);
            StartSession(WarOnline.Local(testing:true));Draw();capture(11);
            void Tap(float x,float y)
            {
                var hit=ui.At(new Vector2(x,y))??throw new InvalidOperationException($"No HUD action at {x} {y} ({tab})");
                hit();Draw();
            }
            void Primary()=>Tap(X+188,ui.H-70);
            void Wait(long ms){W.Advance(Now+ms);Draw();}
            void Require(bool pass,string name)
            {
                if(!pass)throw new InvalidOperationException($"War check {name}, {tab}, {note}, {game?.Error}");
            }
            Tap(1050,725);
            Require(C!=null&&C.Gold==1200,"founding");
            long time=Now;
            Primary();Primary();
            Require(C.Gold==1000&&C.Jobs.Count==1,"build");
            Wait(15000);Primary();Tap(X+125,405);
            Require(C.Gold==520&&C.Jobs.Count==6,"recruitment");
            Wait(30000);
            Require(C.Units.Count==6,"queue");
            for(int n=0;n<2;n++)
            {
                Primary();
                Require(tab==Tab.Dispatch&&squad.Count==4,"squad");
                Primary();Primary();
                Require(Run?.Phase==0&&Run.Mission==n,"launch");
                Wait(Run.End-Now);
                Require(Run.Phase==1,"deployment");
                Primary();
                Require(Run.Phase==2,"battle");
                Wait(4000);
                game.CheckSave(output);
                var replay=JsonUtility.FromJson<WarCombat>(JsonUtility.ToJson(Run.Battle));
                while(!replay.Done&&replay.Ticks<3200)replay.Step();
                Wait((replay.Ticks-Run.Battle.Ticks)*(1000/WarCombat.Hz));
                Require(Run.Won&&Run.Battle.Ticks==replay.Ticks&&Run.Battle.Win==replay.Win,"offline battle");
                Wait(Math.Max(0,Run.End-Now));
                Require(C.Stage==n+1&&Run.Phase==4,"return");
                if(n==0){Require(Now-time==45000+2*Run.Duration+Run.Battle.Ticks*(1000/WarCombat.Hz),"first round trip");capture(12);}
                int balance=C.Gold;
                Tap(110,839);
                Require(playback!=null,"replay button");
                replayTime=4000;Draw();
                Require(playback.Battle.Ticks==Run.Battle.Ticks&&playback.Battle.Win==Run.Battle.Win&&C.Gold==balance,"replay ledger");
                Tap(ui.W-144,ui.H-60);
                Primary();
                Require(C.Run==null,"report");
            }
            Require(C.Gold==1300&&C.Units.Count==6,"opening ledger");
            Tap(X+160,274);Primary();Wait(120000);
            Require(C.Level(2)==1&&C.Gold==700,"factory");
            Tap(X+142,272);Tap(X+112,400);Wait(120000);
            Require(C.Units.Exists(u=>u.Kind==1)&&C.Gold==460,"first tank");
            game.CheckSave(output);
            Send("saveplan");
            W.Advance(W.End);
            game.FinishCheckIntermission();
            Draw();
            Require(C==null&&W.Season==2&&W.Duration==28&&W.Honors.Count==1,"season transition");
            Tap(1050,725);
            Require(C.Gold==1200&&C.Units.Count==0&&C.Blueprint.Count==3&&C.Formation.Count==4,"season carryover");
            Debug.Log("WarCheck season OK - reset to 1200 G, template and formation preserved");
            Debug.Log("WarCheck UI OK - founding, first two contracts, return, replay, factory, tank");
        }

        internal static byte[] NavigationMask(WarGeography map)
        {
            const int side=WarFront.MapSize/WarGeography.Step+1;
            var cells=new byte[(side*side+7)/8];
            for(int y=0;y<side;y++)
            for(int x=0;x<side;x++)
            {
                int id=y*side+x;
                if(map.Shore(x*WarGeography.Step,y*WarGeography.Step)<=-5)
                    cells[id>>3]|=(byte)(1<<(id&7));
            }
            return cells;
        }

        internal static byte[] CoverMask(WarGeography map)
        {
            const int step=WarGeography.Step,side=WarFront.MapSize/step+1;
            var cells=new byte[(side*side+3)/4];
            for(int j=0;j<side;j++)
            for(int i=0;i<side;i++)
            {
                int x=i*step,y=j*step,id=j*side+i;
                // Roads inherit the surrounding terrain. Keep building lots and docks open.
                if(map.Shore(x,y)<6||map.Clearance(x,y)<-4)continue;
                float ridge=map.Ridge(x,y);
                int cover=ridge>8?1:ridge<=0&&WarGeography.Wood(x,y)>.52f?2:0;
                cells[id>>2]|=(byte)(cover<<((id&3)*2));
            }
            return cells;
        }

        static void CheckSeaways(WarGeography map)
        {
            if(WarWater.Step!=WarGeography.Step||!WarWater.Cells.SequenceEqual(NavigationMask(map)))
                throw new InvalidOperationException("Regenerate WarFront.Water from the new strategic terrain");
            if(!WarCover.Cells.SequenceEqual(CoverMask(map)))
                throw new InvalidOperationException("Regenerate WarFront.Cover from the new strategic terrain");
            // A water-filled pocket entirely surrounded by land cannot serve
            // a convoy. Flood from the exterior and check the actual land grid.
            const int step=WarGeography.Step,limit=WarGeography.Cells,margin=WarGeography.Margin;
            var sea=new bool[limit+1,limit+1];
            var queue=new System.Collections.Generic.Queue<(int,int)>();
            void Visit(int i,int j)
            {
                if(i<0||j<0||i>limit||j>limit||sea[i,j]||map.Shore(i*step-margin,j*step-margin)>-4)return;
                sea[i,j]=true;
                queue.Enqueue((i,j));
            }
            Visit(0,0);
            while(queue.Count>0)
            {
                var (i,j)=queue.Dequeue();
                Visit(i-1,j);Visit(i+1,j);Visit(i,j-1);Visit(i,j+1);
            }
            var errors=new System.Collections.Generic.List<string>();
            void Check(Vector2 p,string name)
            {
                if(map.Shore(p.x,p.y)>-3||!sea[Mathf.RoundToInt((p.x+margin)/step),Mathf.RoundToInt((p.y+margin)/step)])
                    errors.Add(name+" "+p);
            }
            for(int n=0;n<3;n++)
            {
                Check(WarGeography.Contract(n,4),"convoy");
                Check(map.Ports[n]+Vector2.up*26,"naval base");
                Check(map.Harbours[n]+Vector2.up*29,"port");
            }
            for(int i=0;i<WarGeography.Patrols;i++)
            for(int k=0;k<128;k++)
            {
                int before=errors.Count;
                Check(WarGeography.Patrol(i,2*Mathf.PI*k/128,out _),"patrol "+i);
                if(errors.Count!=before)break;
            }
            if(errors.Count>0)throw new InvalidOperationException("Closed waters - "+string.Join(", ",errors));
            Debug.Log("WarCheck seaways OK - 3 convoy destinations, 6 docks and 6 patrol loops");
        }

        void CheckChart(Action<int> snap)
        {
            void Tap(float x,float y)
            {
                ui.pointer=new Vector2(x,y);
                var hit=ui.At(ui.pointer)??throw new InvalidOperationException($"Missing chart control {ui.pointer}");
                hit();ui.pointer=Vector2.one*-30;Draw();
            }
            void Verify(float x,float y)
            {
                var pixel=Screen(x,y);
                if(pixel.x<0||pixel.x>X||pixel.y<78||pixel.y>ui.H-89||
                   Vector2.Distance(view.Pick(ui.Pixel(pixel)),new Vector2(x,y))>.05f)
                    throw new InvalidOperationException($"Chart projection {x},{y} at {pixel}");
            }
            Tap(220,RadarTop+54);
            snap(20);
            if(view.MapZoom!=1)throw new InvalidOperationException("Chart overview");
            var geography=view.Geography(W);
            void CheckLand(float x,float y)
            {
                Verify(x,y);
                if(geography.Shore(x,y)<9)throw new InvalidOperationException($"Missing foundation at {x},{y}");
            }
            foreach(var b in W.Seats)CheckLand(b.X,b.Y);
            foreach(var s in W.Sites)CheckLand(s.X,s.Y);
            for(int n=0;n<3;n++)
            for(int m=2;m<=8;m++)
            {
                var q=WarFront.ContractPoint(n,m);
                if(m!=4)CheckLand(q.X,q.Y);
                else
                {
                    Verify(q.X,q.Y);
                    if(geography.Shore(q.X,q.Y)>-10)throw new InvalidOperationException("Dry convoy route");
                }
            }
            Tap(23+Me.X*RadarScale,RadarTop+7+Me.Y*RadarScale);
            if(Vector2.Distance(view.MapFocus,new Vector2(Me.X,Me.Y))>.05f)
                throw new InvalidOperationException("Chart radar");
            snap(21);
            Tap(216,RadarTop+109);
            Verify(Me.X,Me.Y);
            if(view.MapZoom!=WarFront.MapScale)throw new InvalidOperationException("Home region");
            var anchor=ui.Pixel(new Vector2(422,339));
            var targetPoint=view.Pick(anchor);
            view.ZoomMap(1,anchor);Draw();
            if(Vector2.Distance(targetPoint,view.Pick(anchor))>.05f)throw new InvalidOperationException("Chart zoom anchor");
            view.Pan(80,-60,0);Draw();
            if(Vector2.Distance(targetPoint,view.Pick(anchor))<1)throw new InvalidOperationException("Chart drag");
            Tap(X-79,RadarTop+108);
            var end=Preview().Path.Last();
            Verify(end.X,end.Y);
            snap(22);
            view.ZoomMap(30);
            Verify(end.X,end.Y);
            snap(24);
            Tap(X-79,RadarTop+54);
            foreach(var p in Preview().Path)Verify(p.X,p.Y);
            var foe=W.Seats[64];
            view.Frame(205,251,2.47f);snap(25);
            view.Frame(795,436,2.52f);snap(26);
            view.Frame(395,749,2.96f);snap(27);
            view.Frame(470,480,3.65f);snap(28);
            CheckSeaways(geography);
            view.Region(foe.X,foe.Y);Draw();
            PickMap(Screen(foe.X,foe.Y));Draw();
            if(tab!=Tab.Scout||person!=foe.Id)throw new InvalidOperationException("Remote base selection");
            var port=W.Sites[2];
            view.Region(port.X,port.Y);Draw();PickMap(Screen(port.X,port.Y));Draw();
            if(tab!=Tab.Map||site!=port.Id)throw new InvalidOperationException("Remote site selection");
            snap(23);
            for(int m=2;m<=8;m++)
            {
                var q=WarFront.ContractPoint(Me.Nation,m);
                view.Region(q.X,q.Y);Draw();
                PickMap(Screen(q.X,q.Y));Draw();
                if(tab!=Tab.Map||mission!=m||site!=-1)throw new InvalidOperationException("NPC contract selection");
            }
            Choose(6);Draw();
            Debug.Log($"WarCheck map OK - {W.Seats.Count} bases, {W.Sites.Count} sites and 21 contract destinations, radar, zoom, pan, route and selections");
        }

        internal void CheckExpeditions(Action<int> capture,string output)
        {
            void Check(bool condition,string reason)
            {
                if(!condition)throw new InvalidOperationException("NPC map: "+reason);
            }
            void Tap(float x,float y)
            {
                var at=new Vector2(x,y);
                var hit=ui.At(at)??throw new InvalidOperationException("Missing NPC control "+at);
                hit();Draw();
            }
            void Snap(int i){Draw();Draw();capture(i);}
            void Hover(WarExpedition force,int frame,string destination)
            {
                Draw();
                ui.pointer=ui.ScreenPoint(view.ExpeditionPixel(force));
                Array.Clear(expeditionCounts,0,expeditionCounts.Length);
                Snap(frame);
                Check(FormationAt(ui.pointer)==force&&ui.At(ui.pointer)==null,"tooltip preserves map click");
                Check(ExpeditionDestination(force)==destination,"tooltip destination "+destination);
                var units=WarNpcTactics.Column(W,force);
                Check(expeditionCounts.Sum()==force.Count&&units.GroupBy(u=>u.Kind).All(g=>expeditionCounts[g.Key]==g.Count()),
                    "tooltip formation "+frame);
                var route=view.HoverRoute;
                if(force.Phase==1)Check(route.Count==0,"hide completed route");
                else
                {
                    var here=force.Sample(view.ExpeditionTime);
                    var goal=force.Phase==2?force.Path[0]:force.Path.Last();
                    Check(route.Count>=2&&route[0]==new Vector2(here.X,here.Y)&&route.Last()==new Vector2(goal.X,goal.Y),
                        "remaining route endpoints "+frame);
                    float length=0;
                    for(int j=1;j<route.Count;j++)length+=Vector2.Distance(route[j-1],route[j]);
                    Check(Mathf.Abs(length-force.Distance()*(1-force.Progress(view.ExpeditionTime)))<.01f,
                        "follow remaining legs without retracing completed road "+frame);
                }
                ui.pointer=Vector2.zero;
                Draw();
                Check(view.HoverRoute.Count==0,"clear route on pointer exit");
            }
            void BeginMarch()
            {
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"join");
                Draw();Choose(2);Draw();
                W.Advance(W.Start+22000);
                W.NextOrders=W.End;
                view.Overview();Draw();
            }
            for(int pass=0;pass<2;pass++)
            {
                BeginMarch();
                if(pass==0)Snap(30);
                Tap(pass==0?249:368,116);
                var e=observed;
                Check(e!=null&&followingNpc&&e.Phase==0&&(pass==0?e.Site>=0:e.Target>=0),"select column");
                int startCount=e.Count;
                var old=view.MapFocus;
                W.Advance(Now+12000);Draw();
                Check(Vector2.Distance(view.MapFocus,old)>1,"tracking movement");
                var pixel=ui.ScreenPoint(view.ExpeditionPixel(e));
                Check(FormationAt(pixel)==e,"pick moving column");
                string destination=e.Site>=0?W.Sites[e.Site].Name:W.Seats[e.Target].Name+" 기지";
                Hover(e,210+pass,destination);
                Tap(X+290,329);Check(!followingNpc,"path view");
                if(pass==1)Snap(34);
                Tap(X+103,329);Check(followingNpc,"resume tracking");
                if(pass==0)Snap(31);
                W.Advance(e.End+3700);
                Check(CanSpectate(e)&&e.Battle!=null&&e.Record.Ticks==74,"tactical arrival");
                Draw();
                Check(current==3&&npcBattle?.Battle==e.Battle,"tracked NPC automatically opens the live battle");
                Tap(ui.W-130,ui.H-70);
                Snap(pass==0?32:35);
                Check(current==1&&npcBattle==null&&observed==e,"manual spectator exit stays on the chart");
                Hover(e,212+pass,destination);
                var battle=e.Battle;
                var wire=JsonUtility.FromJson<WarExpedition>(JsonUtility.ToJson(e));
                Check(wire.Battle==null&&CanSpectate(wire),"deployment without arena on wire");
                var remote=wire.Record.Replay().Battle;
                SyncRemoteArena(remote,wire,Now);
                Check(JsonUtility.ToJson(remote)==JsonUtility.ToJson(battle),"watch a late Unity snapshot");
                var saved=view.MapFocus;
                float zoom=view.MapZoom;
                var foot=ui.ScreenPoint(view.ExpeditionPixel(e));
                WorldClick(foot);Draw();
                Check(current==3&&npcBattle?.Battle==battle&&battle.Ticks==74&&battle.Raid==(pass==1),"live battlefield click");
                W.Advance(Now+2000);Draw();
                Check(battle.Ticks==114&&e.Record.Ticks==114,"twenty live ticks per second");
                SyncRemoteArena(remote,wire,Now);
                Check(JsonUtility.ToJson(remote)==JsonUtility.ToJson(battle),"remote ticks between packets");
                Tap(256,ui.H-58);
                Snap(40+pass*5);
                Tap(ui.W-130,ui.H-70);
                Check(npcBattle==null&&current==1&&view.MapZoom==zoom&&view.MapFocus==saved,"restore observation camera");
                W.Advance(e.Start+(e.End-e.Start)/2);Draw();
                Tap(X+165,381);
                Check(npcBattle?.Battle==battle&&battle.Ticks>114&&e.Record.Ticks==battle.Ticks,"mid-battle re-entry");
                var rebuilt=e.Record.Replay().Battle;
                e.Record.Watch(rebuilt,e.Record.Ticks);
                Check(JsonUtility.ToJson(battle)==JsonUtility.ToJson(rebuilt),"live arena and remote reconstruction");
                Snap(41+pass*5);
                W.Advance(e.End-1500);Draw();Snap(42+pass*5);
                W.Advance(e.End);Draw();Snap(43+pass*5);
                Check(npcResult!=null&&battle.Done&&e.Won==battle.Win&&e.Record.Ticks==battle.Ticks,"real battle result");
                Debug.Log($"WarCheck live arena OK - mission {e.Mission}, {battle.Ticks} ticks, {battle.Actors.Count} actors, {battle.Reason}");
                if(pass==0)Back();else returnAt=Time.unscaledTime-1;
                Draw();Check(current==1&&npcBattle==null&&observed==e,"return from end card");
                W.Advance(Now+6500);
                Check(e.Phase==2&&e.Count==startCount-e.Losses&&e.Losses==WarNpcTactics.Losses(battle).Attackers,"return strength");
                if(pass==0)Check(e.Won&&W.Sites[e.Site].Nation==W.Seats[e.Seat].Nation,"capture");
                else Check(e.EnemyLosses>0&&W.Seats[e.Target].Defending<0,"raid outcome");
                Snap(pass==0?33:36);
                if(e.Count>0)Hover(e,214+pass,W.Seats[e.Seat].Name+" 기지");
                Tap(X+172,ui.H-72);
                Check(observed==null&&view.MapZoom==1&&mission==2,"restore map");
                Observe(e);Draw();
                W.Advance(e.End);Draw();
                Check(observed==null&&Run==null&&C.Gold==1200,"observation ended");
                Debug.Log($"WarCheck NPC OK - mission {e.Mission}, seat {e.Seat}, losses {e.Losses}, survivors {e.Count}");
            }
            // Follow the same capture mission through a practice reload. A
            // pinned card alone should never take the commander off the map.
            foreach(bool follow in new[]{false,true})
            {
                BeginMarch();
                Tap(249,116);
                W.Advance(Now+12000);Draw();
                var e=observed;
                int seat=e.Seat;
                var point=ui.ScreenPoint(view.ExpeditionPixel(e));
                WorldClick(point);Draw();
                Check(observed==e&&!followingNpc&&marchPin==MarchPin.Npc,"single click pins the marching NPC");
                if(follow){WorldClick(point);Draw();Check(followingNpc,"double-click starts NPC tracking");}
                float zoom=view.MapZoom;
                game.CheckSave(output);
                if(follow)
                {
                    W.Advance(e.End+120000,C.Seat,W.Expeditions.Single(n=>n.Seat==seat));
                    Check(Now==e.End,"fast-forward stops on the followed arrival");
                }
                W.Advance(e.End+3700);Draw();
                var fresh=ActiveForce(seat);
                Check(fresh!=e&&CanSpectate(fresh),"same NPC in a new battlefield snapshot");
                if(!follow)
                {
                    Check(current==1&&npcBattle==null&&observed==fresh&&marchPin==MarchPin.Npc,"pin alone keeps the chart open");
                    continue;
                }
                Check(current==3&&npcBattle?.Battle==fresh.Battle&&battleSeat==seat,"automatic spectator follows the refreshed NPC");
                W.Advance((Now+fresh.End)/2);Snap(260);
                W.Advance(fresh.End);Draw();
                Check(npcResult!=null&&fresh.Phase==2&&fresh.Count>0,"tracked survivors start moving home");
                returnAt=Time.unscaledTime-1;
                W.Advance(Now+1000);Draw();
                Check(current==1&&npcBattle==null&&observed==fresh&&followingNpc&&marchPin==MarchPin.Npc,
                    "automatic return restores the original NPC and pin");
                var old=view.MapFocus;
                W.Advance(Now+4500);Snap(261);
                var pos=fresh.Sample(game.ExpeditionTime);
                Check(view.MapZoom==zoom&&view.MapFocus!=old&&view.MapFocus==new Vector2(pos.X,pos.Y)&&view.HoverRoute.Count>1,
                    "resume moving camera, zoom and remaining route");
            }
            Debug.Log("WarCheck NPC auto-spectate OK - pin, manual exit, snapshot, returning survivors and camera");
            BeginMarch();
            var first=SpectateSwitchRect(WatchGroup.Column1).center;
            var second=SpectateSwitchRect(WatchGroup.Column2).center;
            var third=SpectateSwitchRect(WatchGroup.Column3).center;
            var allied=SpectateSwitchRect(WatchGroup.AlliedNpc).center;
            var enemy=SpectateSwitchRect(WatchGroup.EnemyNpc).center;
            Check(WatchSettings(true,true,true),"all auto-watch settings default to on");
            PlayerPrefs.SetInt(autoSpectateKey,0);
            LoadAutoSpectate();Draw();
            Check(WatchSettings(false,false,false),"inherit the old disabled preference");
            PlayerPrefs.SetInt(autoSpectateKey+".Player",1);
            LoadAutoSpectate();Draw();
            Check(WatchSettings(true,false,false),"all three columns inherit enabled player preference");
            PlayerPrefs.SetInt(autoSpectateKey,1);
            PlayerPrefs.SetInt(autoSpectateKey+".Player",0);
            LoadAutoSpectate();Draw();
            Check(WatchSettings(false,true,true),"previously disabled player setting takes priority");
            Tap(second.x,second.y);
            LoadAutoSpectate();Draw();
            Check(WatchColumns(false,true,false)&&!PlayerPrefs.HasKey(autoSpectateKey+".Column1")&&
                !PlayerPrefs.HasKey(autoSpectateKey+".Column3"),"save only the second column");
            Snap(278);
            Tap(first.x,first.y);
            Tap(third.x,third.y);
            PlayerPrefs.SetInt(autoSpectateKey,0);
            PlayerPrefs.SetInt(autoSpectateKey+".NPC",1);
            LoadAutoSpectate();Draw();
            Check(WatchSettings(true,true,true)&&PlayerPrefs.GetInt(autoSpectateKey+".Player",-1)==0,
                "all three overrides restored independently of the earlier player and NPC switches");
            PlayerPrefs.SetInt(autoSpectateKey,1);
            PlayerPrefs.SetInt(autoSpectateKey+".NPC",0);
            LoadAutoSpectate();Draw();
            Check(WatchSettings(true,false,false),"a disabled NPC setting takes priority over the shared setting");
            Tap(allied.x,allied.y);
            LoadAutoSpectate();
            Check(WatchSettings(true,true,false)&&!PlayerPrefs.HasKey(autoSpectateKey+".EnemyNpc"),
                "allied switch leaves the enemy preference inherited");
            Snap(274);
            Tap(enemy.x,enemy.y);
            Tap(allied.x,allied.y);
            LoadAutoSpectate();
            Check(WatchSettings(true,false,true),"persist independent switches");
            BeginMarch();
            Tap(249,116);
            var patrol=observed;
            Check(W.Seats[patrol.Seat].Nation==Me.Nation&&WatchedApproach==null,"disabled allied patrol skips fast-forward stop");
            var allOff=SpectateActionRect(WatchScope.All,false).center;
            var allOn=SpectateActionRect(WatchScope.All,true).center;
            float watchZoom=view.MapZoom;
            void ApplyScope(WatchScope scope,bool enable)
            {
                var p=SpectateActionRect(scope,enable).center;
                Tap(p.x,p.y);
                LoadAutoSpectate();
                Check(FollowingExpedition&&observed==patrol&&view.MapZoom==watchZoom,
                    "group controls preserve the tracked NPC and zoom");
            }
            Tap(second.x,second.y);
            ApplyScope(WatchScope.Columns,false);
            Check(WatchSettings(false,false,true)&&WatchedApproach==null,"disable my columns, keep mixed NPC switches");
            ApplyScope(WatchScope.Columns,true);
            Check(WatchSettings(true,false,true)&&WatchedApproach==null,"enable my columns, keep mixed NPC switches");
            Tap(second.x,second.y);
            ApplyScope(WatchScope.Npcs,false);
            Check(WatchColumns(true,false,true)&&!AutoSpectate(WatchGroup.AlliedNpc)&&!AutoSpectate(WatchGroup.EnemyNpc),
                "disable NPCs, keep mixed column switches");
            ApplyScope(WatchScope.Npcs,true);
            Check(WatchColumns(true,false,true)&&AutoSpectate(WatchGroup.AlliedNpc)&&AutoSpectate(WatchGroup.EnemyNpc)&&
                WatchedApproach==patrol,"enable NPCs and resume the tracked approach without changing my columns");
            Tap(allied.x,allied.y);
            Check(WatchColumns(true,false,true)&&WatchedApproach==null&&AutoSpectate(WatchGroup.EnemyNpc),
                "individual override after NPC group action");
            Debug.Log("WarCheck watch scopes OK - independent group buttons, mixed states, reload and NPC follow");
            Tap(allOff.x,allOff.y);
            LoadAutoSpectate();
            Check(WatchSettings(false,false,false)&&FollowingExpedition&&observed==patrol&&view.MapZoom==watchZoom,
                "disable and persist all five switches without losing the camera target");
            Snap(281);
            Tap(second.x,second.y);
            LoadAutoSpectate();
            Check(WatchColumns(false,true,false)&&!AutoSpectate(WatchGroup.AlliedNpc)&&!AutoSpectate(WatchGroup.EnemyNpc),
                "single switch still works after disabling all");
            Tap(allOn.x,allOn.y);
            LoadAutoSpectate();
            Check(WatchSettings(true,true,true)&&WatchedApproach==patrol&&view.MapZoom==watchZoom,
                "enable all from mixed settings and resume watching the tracked patrol");
            Check(PlayerPrefs.GetInt(autoSpectateKey+".Player",-1)==0&&PlayerPrefs.GetInt(autoSpectateKey+".NPC",-1)==0,
                "bulk actions leave both legacy preferences alone");
            Snap(282);
            Tap(allied.x,allied.y);
            Check(WatchSettings(true,false,true),"individual NPC override after enabling all");
            Debug.Log("WarCheck bulk auto-watch OK - all off, individually enabled, all on, NPC override and reload");
            W.Advance(patrol.End+3700);Snap(273);
            Check(!AutoWatchTrackedNpc&&current==1&&FollowingExpedition&&observed==patrol&&CanSpectate(patrol)&&npcBattle==null,
                "tracked NPC stays on the chart with auto-watch off");
            Tap(X+165,381);
            Check(current==3&&npcBattle?.Battle==patrol.Battle&&!AutoWatchTrackedNpc,"manual NPC spectating while disabled");
            Back();Draw();
            W.Advance(patrol.End+1200);Draw();
            Check(current==1&&FollowingExpedition&&observed==patrol&&patrol.Phase==2,"follow the survivors with auto-watch off");
            Tap(allied.x,allied.y);
            LoadAutoSpectate();
            Check(WatchSettings(true,true,true)&&PlayerPrefs.GetInt(autoSpectateKey+".NPC",-1)==0,"keep legacy NPC key untouched");
            Debug.Log("WarCheck spectator preferences OK - migration, independent overrides, manual NPC battle and return");
            // A visible mixed raid must have the same lineup even when the
            // raider's own base and its progression are outside our sight.
            StartSession(WarOnline.Local(testing:true));
            Check(Send("join",0,text:title),"found viewer");
            Draw();Choose(2);Draw();
            var sender=W.Seats.First(s=>s.Nation!=Me.Nation&&!view.Sight.Sees(s.X,s.Y));
            sender.Orders=5;
            var raid=new WarExpedition{Seat=sender.Id,Mission=13,Target=Me.Id,Kind=2,Count=6,
                Path=WarRules.ExpeditionRoute(W,sender,13,-1,Me.Id),Start=Now-990000,End=Now+10000};
            W.Expeditions.Add(raid);
            var location=raid.Sample(Now);
            view.Frame(location.X,location.Y,14);
            Hover(raid,216,"내 기지");
            Check(expeditionCounts[0]==2&&expeditionCounts[6]==1&&expeditionCounts[11]==1,"combined arms");
            string viewer=W.Profile(Me.Id).Owner;
            var visible=W.View(viewer).Front;
            Check(visible.Seats[sender.Id].Orders==0&&raid.Survivors.Count==0&&
                WarNpcTactics.Column(visible,visible.Expeditions.Single()).Any(u=>u.Kind==6),"visible lineup without private orders");
            var marker=ui.ScreenPoint(view.ExpeditionPixel(raid));
            WorldClick(marker);Draw();
            Check(observed==raid&&view.HoverRoute.Count>1,"pin a visible raider");
            lastMarchClick-=1;
            WorldClick(marker);Draw();
            Check(!followingNpc&&observed==raid,"slow clicks do not start tracking");
            // The column has moved out of the pick radius before the next press.
            WorldClick(marker+Vector2.right*4,(-1,false,null));Draw();
            Check(followingNpc&&observed==raid,"double click just behind a moving unit");
            raid.Start=Now;
            Draw();
            Check(!followingNpc&&observed==null&&marchPin==MarchPin.None&&view.HoverRoute.Count==0,"lose tracking and pin with sight");
            Check(!view.Sight.Forces.Contains(raid)&&!view.FormationMarkers.Exists(m=>m.Force==raid)&&
                W.View(viewer).Front.Expeditions.Count==0,"no markers or lineup outside sight");
            Debug.Log("WarCheck NPC tooltip OK - destinations, survivors, combined arms, sight and map clicks");
            game.Dispose();
        }

        internal void CheckAid(Action<int> capture,string output)
        {
            void Check(bool ok,string why)
            {
                if(!ok)throw new InvalidOperationException("NPC aid: "+why);
            }
            void Tap(float x,float y)
            {
                var at=new Vector2(x,y);
                var hit=ui.At(at)??throw new InvalidOperationException("Missing aid control "+at);
                hit();Draw();
            }
            for(int pass=0;pass<2;pass++)
            {
                int frame=50+pass*10;
                void Snap(){Draw();Draw();capture(frame++);}
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"join");
                Draw();Choose(2);Draw();
                foreach(int k in new[]{0,0,1,2,9,11,5,15})
                    C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
                // The first coalition can finish a raid before a normal
                // 36-second relief march. Protect distant targets in this
                // fixture so the AI chooses a base within 28 seconds of us.
                if(pass==0)
                foreach(var home in W.Seats)
                {
                    if(home.Nation!=(Me.Nation+1)%3)continue;
                    var offset=new Vector2(home.X-Me.X,home.Y-Me.Y);
                    if(offset.magnitude>=50*WarFront.MapScale)home.Shield=W.Start+60000;
                }
                W.Advance(W.Start+22000);
                W.NextOrders=W.End;
                foreach(var army in W.Expeditions)army.ClearUntil=W.End;
                var e=W.Expeditions.First(x=>x.Target>=0&&!x.NpcJoint&&W.Seats[pass==0?x.Seat:x.Target].Nation==Me.Nation);
                int seat=e.Seat;
                W.Advance(e.End+1500);
                view.Overview();Draw();
                Check(WarRules.AidSide(W,C,e)==pass,"correct ally");
                int allies=WarRules.NpcAttackAllies(W,e)+WarRules.NpcDefenseAllies(W,e);
                if(pass==0)
                {
                    Snap();
                    Tap(99,173);
                    Check(npcBattle!=null&&WarRules.AidSide(W,C,ActiveForce(battleSeat))>=0,"map shortcut");
                    Back();Draw();
                }
                else frame++;
                Observe(e);Snap();
                Check(npcBattle?.Battle==e.Battle&&current==3&&view.Defending==(pass==1),"watch raid from allied perspective");
                Tap(ui.W-390,ui.H-64);
                Check(aidOpen&&aidSelection.Count==4,"suggest four");
                Tap(ui.W-218,ui.H-586);
                Check(aidSelection.Count==3,"remove infantry");
                Tap(ui.W-75,ui.H-586);
                Check(aidSelection.Count==4,"add infantry");
                Snap();
                Back();Draw();
                Check(!aidOpen&&npcBattle!=null&&Run==null,"cancel draft");
                Tap(ui.W-390,ui.H-64);
                Tap(ui.W-168,ui.H-64);
                Check(!aidOpen&&npcBattle==null&&current==1&&Run?.Phase==0&&Run.AidStart==e.Start,"send aid "+note);
                var original=e.Battle;
                W.Advance((Run.Start+Run.End)/2);
                Snap();
                Check(e.Battle==original&&e.Battle.AidCount==allies&&e.Record.Aid.All(a=>a.Npc),"no early arrival");
                W.Advance(Run.End);
                Snap();
                Check(Run.Phase==2&&current==3&&Run.Battle==original&&view.Defending==(pass==1)&&
                    original.Actors.Count(a=>a.Support==C.Seat+1&&a.Enemy==view.Defending)==4,"join battle");
                if(pass==1)
                {
                    game.CheckSave(output);
                    W.Advance(Now);
                    Draw(); // Refresh the visible expedition references after loading a new front.
                    e=ActiveForce(seat);
                    Check(Run.Battle==e.Battle&&Run.Battle.AidCount==allies+1,"reload and rebind");
                }
                Tap(ui.W-155,ui.H-60);
                W.Advance(Math.Min(e.End-1,Now+2600));Snap();
                W.Advance(e.End);Draw();
                Check(current==1&&Run.Phase==3&&e.Phase==2,"return");
                W.Advance(Run.End);Snap();
                Check(Run.Phase==4&&current==4&&Run.Won==(e.Won!=(pass==1))&&C.Units.Count+Run.Dead.Count==8&&
                    C.Gold==1200+(Run.Won?WarRules.AidPay:0),"report");
                Tap(135,ui.H-65);
                Check(playback!=null&&playback.Battle.AidCount==allies,"pre-insertion replay");
                recording.Watch(playback.Battle,recording.Ticks);
                Check(playback.Battle.AidCount==allies+1&&playback.Battle.Win==e.Won&&playback.Battle.Done,"replay");
                var player=recording.Aid.Single(w=>!w.Npc);
                Debug.Log($"WarCheck aid OK - defender {pass==1} joined tick {player.Tick}, finish {recording.Ticks}, loss {Run.Dead.Count}, gold {C.Gold}");
                Back();Draw();
                Tap(ui.W-250,ui.H-82);
                Check(Run==null,"close report");
            }
            game.Dispose();
        }

        internal void CheckRelief(Action<int> capture,string output)
        {
            void Check(bool ok,string why)
            {
                if(!ok)throw new InvalidOperationException("Relief: "+why+" "+note);
            }
            void Tap(float x,float y)
            {
                var at=new Vector2(x,y);
                var hit=ui.At(at)??throw new InvalidOperationException("Missing relief control "+at);
                hit();Draw();
            }
            void Snap(int n){Draw();Draw();capture(n);}
            StartSession(WarOnline.Local(testing:true));
            Check(Send("join",0,text:title),"found");
            Draw();
            C.Stage=1;
            for(int i=0;i<4;i++)C.Units.Add(new WarUnit{Id=C.Next(),Kind=0});
            Check(Send("march",1,-1,-1,ids:C.Units.Select(u=>u.Id).ToArray()),"depart");
            Draw();W.Advance(Run.End);Draw();
            Tap(X+188,ui.H-70);
            Check(Run.Phase==2&&current==3,"start battle");
            W.Advance(Now+3421);Snap(70);
            var arena=Run.Battle;
            int original=arena.Actors.Count;
            Tap(ui.W-207,128);
            var inbound=W.Expeditions.Where(e=>WarRules.OurRelief(C,false,e)).ToArray();
            Check(inbound.Length==2&&inbound.All(e=>e.Phase==0&&W.Seats[e.Seat].Nation==Me.Nation&&W.Seats[e.Seat].AI),"two responders");
            long first=inbound.Min(e=>e.End),both=inbound.Max(e=>e.End);
            W.Advance((first+Now)/2);Snap(71);
            Check(arena.Actors.Count==original&&arena.Ticks>68,"still moving");
            var focus=view.MapFocus;
            Tap(ui.W-77,171);
            Check(current==1&&trackingRelief==inbound[0].Seat,"track support");
            Snap(76);
            Tap(X+300,666);Draw();Check(!followingNpc,"relief path");
            Back();Draw();Check(current==3&&view.MapFocus==focus&&trackingRelief<0,"restore battle");
            Tap(ui.W-77,171);
            W.Advance(both);Snap(72);
            Check(current==3&&view.MapFocus==focus&&Run.Battle==arena&&arena.AidCount==2&&
                arena.Actors.Count(a=>a.NpcRelief)==4,"insertion");
            Tap(ui.W-77,171);
            Check(view.MapZoom>1,"focus");
            W.Advance(Now+2150);Snap(73);
            game.CheckSave(output);
            W.Advance(Now+50);Draw();
            Check(Run.Battle.AidCount==2&&C.Sortie.Aid.Count==2,"saved reinforcements");
            var final=C.Sortie.Replay().Battle;
            C.Sortie.AdvanceTo(final,int.MaxValue);
            long finish=C.Sortie.Start+final.Ticks*50L;
            W.Advance(finish);Draw();
            Check(Run.Phase==3&&Run.Battle.Win==final.Win&&Run.Battle.Ticks==final.Ticks,"finish");
            var home=W.Expeditions.First(e=>e.ReliefStart>0&&e.ReliefFor==C.Seat);
            Check(home.Phase==2&&home.Count>0,"survivors");
            Observe(home);W.Advance(Now+1000);Snap(74);
            Check(observed==home&&npcBattle==null,"track returning volunteers");
            StopObserving();
            W.Advance(Run.End);Snap(75);
            Check(Run.Phase==4&&!W.Expeditions.Any(e=>e.ReliefStart>0&&e.ReliefFor==C.Seat),"home");
            Tap(132,ui.H-64);
            replayTime=4000;Draw();
            Check(playback!=null&&playback.Battle.Done&&playback.Battle.AidCount==2&&
                JsonUtility.ToJson(playback.Battle)==JsonUtility.ToJson(Run.Battle),"replay matches saved result");
            Debug.Log($"WarCheck relief OK - arrival ticks {C.Sortie.Aid[0].Tick}/{C.Sortie.Aid[1].Tick}, victory {Run.Won}, {final.Ticks} ticks, {C.Gold} G");
            game.Dispose();
        }

        internal void CheckNavigation(Action<int> capture)
        {
            void Check(bool ok,string why)
            {
                if(!ok)throw new InvalidOperationException("Navigation: "+why+" "+note);
            }
            void Depart(int m,int[] kinds,int stop=-1)
            {
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"found");
                Draw();W.NextOrders=W.End;W.Advance(W.Start+8*WarFront.DayMs);
                C.Stage=2;C.Rep=40;C.Gold=2840;
                C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=2,Level=1,X=7,Y=4});
                C.Buildings.Add(new WarBuilding{Id=C.Next(),Kind=3,Level=1,X=11,Y=0});
                C.Units.Clear();
                foreach(int k in kinds)C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
                Choose(m);squad.Clear();squad.AddRange(C.Units.Select(u=>u.Id));
                if(stop>=0)via.Add(stop);
                preview=null;safe=false;Draw();
                var planned=Preview();
                Check(Send("march",m,-1,-1,ids:squad.ToArray()),"depart "+m);
                Draw();
                bool Same(System.Collections.Generic.List<WarPoint> a,System.Collections.Generic.List<WarPoint> b)
                    =>a.Select(p=>(p.X,p.Y,p.Mode)).SequenceEqual(b.Select(p=>(p.X,p.Y,p.Mode)));
                Check(Run.Duration==planned.Duration&&Same(Run.Path,planned.Path)&&Same(Run.Fleet,planned.Fleet),"preview "+m);
            }
            void Snap(int shot,int percent,WarLeg mode,float zoom)
            {
                W.Advance(Run.Start+(Run.End-Run.Start)*percent/100);
                Draw();view.Frame(Run.X,Run.Y,zoom);Draw();Draw();
                Check(view.CurrentLeg(Run)==mode,"leg "+shot+" "+view.CurrentLeg(Run));
                capture(shot);
            }
            Depart(2,new[]{1,0,2,0});
            Snap(80,13,WarLeg.Road,20);
            Snap(81,93,WarLeg.Bridge,18);
            game.Dispose();
            Depart(2,new[]{1,0,2,0},5);
            var sample=Run.MarchView();
            int at=0;
            float depth=0;
            for(int t=1;t<100;t++)
            {
                WarRules.Position(sample,Run.Start+(Run.End-Run.Start)*t/100);
                float shore=view.Geography(W).Shore(sample.X,sample.Y);
                if(view.CurrentLeg(sample)!=WarLeg.Bridge||shore>=depth)continue;
                depth=shore;at=t;
            }
            Check(at>0,"bridge over water");
            Snap(85,at,WarLeg.Bridge,14);
            game.Dispose();
            Depart(6,new[]{1,0,2,0,3,12});
            Snap(82,62,WarLeg.Transport,16);
            Check(WarView.TravelKind(Run,view.CurrentLeg(Run))==4&&Run.Fleet.Count>1,"embark");
            void HoverEscort(bool fleet,int shot)
            {
                var r=view.MapColumn(column);
                var path=fleet?r.Fleet:r.Path;
                var start=fleet?new Vector2(r.FleetX,r.FleetY):new Vector2(r.X,r.Y);
                view.Frame(start.x,start.y,9);Draw();
                ui.pointer=Screen(start.x,start.y);Draw();Draw();capture(shot);
                var goal=path[r.Phase==3?0:path.Count-1];
                Check(view.HoverRoute.Count>1&&view.HoverRoute[0]==start&&
                    view.HoverRoute.Last()==new Vector2(goal.X,goal.Y),"escort branch "+shot);
                Check(expeditionCounts.Sum()==6&&expeditionCounts[0]==2&&expeditionCounts[3]==1&&
                    expeditionCounts[4]==0&&expeditionCounts[12]==1,"mixed roster without hired ferry");
                ui.pointer=Vector2.zero;Draw();
            }
            HoverEscort(false,234);
            HoverEscort(true,235);
            // The two branches belong to one slot. Hovering the other branch
            // cannot steal the pin, but clicking it must transfer the pin.
            WorldClick(Screen(Run.FleetX,Run.FleetY));Draw();
            var dock=pinnedBox;
            ui.pointer=Screen(Run.X,Run.Y);Draw();
            Check(view.HoverRoute.First()==new Vector2(Run.FleetX,Run.FleetY)&&pinnedBox==dock,
                "fleet pin and card stay put when hovering the main force");
            Check(!followingColumn,"single fleet click only pins");
            WorldClick(Screen(Run.FleetX,Run.FleetY));Draw();
            Check(followingColumn&&view.MapFocus==view.HoverRoute[0],"follow escort, not main force");
            view.ZoomMap(1);
            var escortZoom=view.MapZoom;
            W.Advance(Now+600);Draw();Draw();capture(252);
            Check(view.MapZoom==escortZoom&&view.MapFocus==new Vector2(Run.FleetX,Run.FleetY)&&
                view.MapFocus!=new Vector2(Run.X,Run.Y),"zoom follows moving escort");
            var pause=ui.At(new Vector2(pinnedBox.xMax-92,pinnedBox.y+25));
            Check(pause!=null,"tracking control on pinned card");
            pause();Draw();
            Check(!followingColumn&&marchPin==MarchPin.Fleet&&view.HoverRoute.Count>1,"pause keeps fleet pin");
            ui.pointer=Screen(Run.X,Run.Y);
            WorldClick(ui.pointer);ui.pointer=Vector2.zero;Draw();
            Check(!followingColumn&&view.HoverRoute.First()==new Vector2(Run.X,Run.Y),"switch to main force");
            var close=ui.At(new Vector2(pinnedBox.xMax-31,pinnedBox.y+25));
            Check(close!=null,"pinned card has a close action");
            close();Draw();
            Check(marchPin==MarchPin.None&&view.HoverRoute.Count==0,"close only the pinned card");
            Check(Send("recall"),"recall");
            Snap(84,75,WarLeg.Road,18);
            HoverEscort(true,236);
            game.Dispose();
            Depart(4,new[]{3,12});
            Snap(83,45,WarLeg.Fleet,12);
            void Water(System.Collections.Generic.List<WarPoint> path)
            {
                for(int i=1;i<path.Count;i++)
                {
                    var a=path[i-1];var b=path[i];
                    if(b.Mode!=WarLeg.Fleet&&b.Mode!=WarLeg.Transport)continue;
                    int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(new Vector2(a.X,a.Y),new Vector2(b.X,b.Y))));
                    for(int j=0;j<=steps;j++)
                    {
                        float t=(float)j/steps;
                        Check(view.Geography(W).Shore(Mathf.Lerp(a.X,b.X,t),Mathf.Lerp(a.Y,b.Y,t))<0,"ship ashore");
                    }
                }
            }
            for(int n=0;n<3;n++)
            foreach(int m in new[]{4,5,6})
            {
                var c=new WarCompany{Seat=n*32};
                var r=new WarRun{Mission=m,Squad={new WarUnit{Kind=1},new WarUnit{Kind=3}}};
                WarRules.Plan(W,c,r);Water(r.Path);Water(r.Fleet);
                if(m!=5)continue;
                foreach(var s in W.Sites.Where(s=>s.Kind==2))
                {
                    r.Site=s.Id;WarRules.Plan(W,c,r);Water(r.Path);Water(r.Fleet);
                }
            }
            Debug.Log("WarCheck navigation OK - roads, bridges, amphibious recall and all national sea lanes");
            game.Dispose();
        }

        internal static void ClearWatchSettings(string key)
        {
            foreach(WatchGroup group in Enum.GetValues(typeof(WatchGroup)))PlayerPrefs.DeleteKey(key+"."+group);
        }

        bool WatchColumns(bool first,bool second,bool third)=>AutoSpectate(WatchGroup.Column1)==first&&
            AutoSpectate(WatchGroup.Column2)==second&&AutoSpectate(WatchGroup.Column3)==third;

        bool WatchSettings(bool player,bool allied,bool enemy)=>WatchColumns(player,player,player)&&
            AutoSpectate(WatchGroup.AlliedNpc)==allied&&AutoSpectate(WatchGroup.EnemyNpc)==enemy;

        internal void CheckContacts(Action<int> capture,string output)
        {
            const int travel=45000;
            void Check(bool ok,string why)
            {
                if(!ok)throw new InvalidOperationException("Moving contacts: "+why+" "+note);
            }
            void Snap(int shot){Draw();Draw();capture(shot);}
            void Setup()
            {
                StartSession(WarOnline.Local(testing:true));
                Check(Send("join",0,text:title),"found");
                Draw();W.NextOrders=W.End;W.Advance(W.Start+4*WarFront.DayMs);
                C.Stage=2;C.Rep=40;
                C.Units.Clear();
                foreach(int k in new[]{1,0,2,0,1,2})C.Units.Add(new WarUnit{Id=C.Next(),Kind=k});
                Choose(3);preview=null;safe=false;Draw();
            }
            // Start each patrol at one end of the same real two-way bridge.
            System.Collections.Generic.List<WarPoint> Bridge(bool reverse)
            {
                var a=W.Sites[reverse?2:0];var b=W.Sites[reverse?0:2];
                return new(){new(a.X,a.Y),new(b.X,b.Y,WarLeg.Bridge)};
            }
            WarExpedition Patrol(int seat,bool reverse)
            {
                var e=new WarExpedition{Seat=seat,Mission=3,Count=reverse?4:6,Kind=reverse?2:1,
                    Start=Now,End=Now+travel,Travel=travel,Path=Bridge(reverse)};
                W.Seats[seat].Arrival=e.End;W.Seats[seat].Mission=e.Mission;
                W.NextArrival=Math.Min(W.NextArrival,e.End);
                W.Expeditions.Add(e);
                return e;
            }
            void Center()
            {
                Draw();
                var a=W.Sites[0];var b=W.Sites[2];
                view.Frame((a.X+b.X)*.5f,(a.Y+b.Y)*.5f,17);
            }
            Setup();
            Check(Send("march",3,-1,-1,ids:C.Units.Select(u=>u.Id).ToArray()),"march");
            Run.Path=Bridge(false);Run.Duration=travel;Run.End=Run.Start+travel;
            WarRules.Position(Run,Now);
            var enemy=Patrol(32,true);
            long begin=Now;
            W.Advance(begin+travel/3);Center();Snap(90);
            Observe(enemy);Draw();
            Check(FollowingExpedition,"track the approaching patrol");
            void SwitchWatch(WatchGroup group)
            {
                var hit=ui.At(SpectateSwitchRect(group).center);
                Check(hit!=null,"missing auto-watch control");
                hit();Draw();
            }
            SwitchWatch(WatchGroup.EnemyNpc);
            Check(WatchedApproach==null&&WatchSettings(true,true,false),"opponent excluded from auto-watch");
            W.Advance(begin+travel,C.Seat);
            Check(Run.ContactWith!=0&&Run.Battle.Ticks==0&&Now<begin+travel/2,"fast travel stops at first contact");
            W.Advance(begin+travel/2);Draw();
            Check(current==1&&FollowingExpedition&&WatchSettings(true,true,false)&&playback==null,
                "tracking an opponent ignores my auto-watch even in my own battle");
            SwitchWatch(WatchGroup.Column1);
            SwitchWatch(WatchGroup.AlliedNpc);
            SwitchWatch(WatchGroup.EnemyNpc);
            Check(WatchColumns(false,true,true)&&!AutoSpectate(WatchGroup.AlliedNpc)&&AutoSpectate(WatchGroup.EnemyNpc),
                "enemy auto-watch enabled independently of the involved first column");
            Check(current==3&&Run.ContactWith==enemy.Seat+1&&Run.Battle.FieldClash&&PublicBattle(enemy)==null,"private battle");
            Check(playback==Run&&observed==enemy&&npcBattle==null,"follow opponent through the private player arena");
            long finish=Run.ContactEnd;
            int ticks=Run.Battle.Ticks;
            game.CheckSave(output);
            W.Advance(Now+(finish-Now)/3);Snap(91);
            Check(current==3&&Run.Battle.Ticks>ticks&&Run.ContactEnd==finish,"resume player battle");
            W.Advance(finish+1);Draw();
            Check(Run.ContactWith==0&&Run.Phase!=2,"player battle resolved");
            Check(playback==null&&current==1,"leave the private arena at settlement");
            SwitchWatch(WatchGroup.Column1);
            Debug.Log("WarCheck shared battle OK - auto-watch uses the tracked side");
            game.Dispose();

            Setup();
            var first=Patrol(1,false);var second=Patrol(32,true);
            W.Advance(Now+travel/3);Draw();
            Observe(second);Draw();
            Check(W.Seats[first.Seat].Nation==Me.Nation&&W.Seats[second.Seat].Nation!=Me.Nation&&
                WatchedApproach==second&&WatchSettings(true,false,true),"track enemy defender while allied host is disabled");
            W.Advance(Now+120000,C.Seat,WatchedApproach);Draw();
            Check(current==3&&observed==second&&npcBattle?.Battle==first.Battle&&battleSeat==first.Seat&&
                first.ContactWith==second.Seat+1&&first.Battle.Ticks==0,"stop at the shared encounter, keep the defender");
            Back();Draw();Draw();
            Check(current==1&&npcBattle==null&&observed==second&&followingNpc,"manual exit keeps the original patrol");
            SwitchWatch(WatchGroup.AlliedNpc);
            game.Dispose();

            Setup();
            first=Patrol(1,false);second=Patrol(32,true);
            W.Advance(Now+travel/2);Center();Snap(92);
            Check(first.ContactWith==second.Seat+1&&PublicBattle(second)==first,"both sides select one battle");
            var cursor=ui.ScreenPoint(view.ExpeditionPixel(second));
            Check(FormationAt(cursor)==second,"pick defending patrol");
            ui.pointer=ui.ScreenPoint(view.FormationMarkers.First(m=>m.Force==second).Pixel);
            Snap(217);
            Check(ExpeditionDestination(second)==WarData.Missions[second.Mission]&&expeditionCounts.Sum()==second.Count&&
                second.MarchEnd>second.Start,"paused patrol keeps its route and formation");
            var paused=second.Sample(Now);
            Check(view.HoverRoute.Count==2&&view.HoverRoute[0]==new Vector2(paused.X,paused.Y)&&
                view.HoverRoute[1]==new Vector2(second.Path.Last().X,second.Path.Last().Y),"route paused on bridge");
            ui.pointer=Vector2.zero;
            WorldClick(cursor);Draw();
            Check(current==3&&npcBattle?.Battle==first.Battle&&npcBattle.Battle.FieldClash,"live tactical viewer");
            var wire=JsonUtility.FromJson<WarExpedition>(JsonUtility.ToJson(first));
            var remote=wire.Record.Replay().Battle;
            SyncRemoteArena(remote,wire,Now);
            Check(JsonUtility.ToJson(remote)==JsonUtility.ToJson(first.Battle),"remote viewer");
            finish=first.End;
            game.CheckSave(output);
            W.Advance(Now+(finish-Now)/3);Snap(93);
            Check(npcBattle?.Battle==ActiveForce(1).Battle&&npcResult==null,"resume spectator");
            W.Advance(finish+1);Snap(94);
            Check(npcResult!=null&&npcBattle.Battle.Done,"spectator result");
            var winner=ActiveForce(npcBattle.Battle.Win?1:32);
            Check(winner!=null&&winner.Phase==0&&winner.ContactWith==0,"winner continuing");
            var point=winner.Sample(Now);
            Back();W.Advance(Now+1000);Draw();
            Check(current==1&&winner.Sample(Now)!=point,"back to marching column");
            Debug.Log("WarCheck contacts OK - player and NPC battles, both spectator clicks, save, wire replay and resume");
            game.Dispose();

            void TapAssist(int right)
            {
                var hit=ui.At(new Vector2(ui.W-right,ui.H-64));
                Check(hit!=null,"missing assist control "+right);
                hit();Draw();
            }
            WarExpedition Rear(int seat,bool reverse)
            {
                var e=Patrol(seat,reverse);
                e.Count=3;e.Kind=reverse?1:2;
                e.Travel=82000;e.End=Now+e.Travel;
                W.Seats[seat].Arrival=e.End;
                return e;
            }
            Setup();
            // Stage the volunteer company by the bridge so it can arrive before combat ends.
            Me.X=W.Sites[0].X;Me.Y=W.Sites[0].Y;
            first=Patrol(1,false);second=Patrol(32,true);second.Count=6;
            var left=Rear(2,false);var right=Rear(33,true);
            W.Advance(Now+travel,1);W.Advance(Now+250);
            Center();view.Frame(view.MapFocus.x,view.MapFocus.y,12);Snap(95);
            Check(left.AssistStart==first.Start&&right.AssistStart==first.Start,"incoming NPCs");
            Observe(second);Snap(96);
            TapAssist(390);Snap(97);
            Check(aidOpen&&aidSelection.Count==4,"public contact roster");
            TapAssist(170);
            Check(Run?.AidContact==true&&Run.Phase==0,"depart from base");
            W.Advance(Math.Max(left.End,right.End)+1);Draw();
            Check(first.Battle.AidCount==2&&PublicBattle(right)==first,"both sides receive reinforcements");
            game.CheckSave(output);
            W.Advance(Run.End+300);Draw();
            Check(current==3&&Run.Phase==2&&Run.Battle.AidCount==3,"player joins an ongoing battle");
            Snap(98);
            W.Advance(Run.End+Run.Duration+1);Draw();
            Check(Run.Phase==4&&C.Sortie.Aid.Count==3,"player aid settlement");
            game.Dispose();

            Setup();
            Check(Send("march",3,-1,-1,ids:C.Units.Select(u=>u.Id).ToArray()),"divert march");
            Run.Path=Bridge(false);Run.Duration=82000;Run.End=Run.Start+Run.Duration;
            WarRules.Position(Run,Now);
            first=Patrol(1,false);second=Patrol(32,true);second.Count=6;
            W.Advance(Now+travel,1);Center();Observe(first);Snap(99);
            TapAssist(390);
            Check(Run.AidDetour&&Run.Phase==0&&npcBattle==null,"diversion accepted");
            game.CheckSave(output);
            W.Advance(Run.End+500);Snap(100);
            Check(current==3&&Run.Battle.AidCount==1&&Run.Battle.Actors.Count(a=>a.Support==C.Seat+1)==6,"diverted march joins");
            W.Advance(Run.End+Run.Duration+1);Draw();
            Check(!Run.AidDetour&&Run.Mission==3,"return to original march");
            game.Dispose();

            Setup();
            Check(Send("march",3,-1,-1,ids:C.Units.Select(u=>u.Id).ToArray()),"player principal");
            Run.Path=Bridge(false);Run.Duration=travel;Run.End=Run.Start+travel;
            WarRules.Position(Run,Now);
            second=Patrol(32,true);second.Count=6;
            left=Rear(2,false);right=Rear(33,true);
            W.Advance(Now+travel,C.Seat);W.Advance(Now+300);Snap(101);
            Check(Run.ContactWith==33&&left.AssistStart>0&&right.AssistStart>0,"private NPC assist");
            W.Advance(Math.Max(left.End,right.End)+1600);Snap(102);
            Check(Run.Battle.AidCount==2&&C.Sortie.Aid.Count==2,"private support landed");
            Debug.Log("WarCheck contact support OK - base dispatch, march diversion, private and both public sides");
            game.Dispose();
        }

        internal void CheckScenes(Action<int> capture)
        {
            if(keyboard!=null)keyboard.onTextInput-=Type;
            StartSession(WarOnline.Local(testing:true));
            if(!Send("join",0,text:title)||C==null)throw new InvalidOperationException(note);
            var c=C;
            W.Advance(W.Start+W.Duration*WarFront.DayMs/2);
            c.Stage=2;c.Trained=14;c.Gold=2840;c.Bonuses=3;c.Rep=425;c.Retaken=c.SeaWin=true;
            c.Buildings.Clear();c.Units.Clear();
            WarBuilding Add(int k,int x,int y,int lv=1)
            {
                var b=new WarBuilding{Id=c.Next(),Kind=k,Level=lv,X=x,Y=y};
                c.Buildings.Add(b);
                return b;
            }
            Add(0,11,7,3);var barracks=Add(1,6,8,2);
            var factory=Add(2,7,4,2);
            Add(3,11,0);Add(4,19,5);Add(5,2,12,2);Add(6,3,5);
            Add(7,19,13);Add(8,14,13);Add(9,15,8);Add(10,21,2);
            Add(13,8,13);Add(14,13,4);Add(15,15,11);
            for(int x=5;x<=18;x++)
            {
                Add(11,x,3);
                if(x!=11&&x!=12)Add(11,x,15);
            }
            for(int y=4;y<15;y++)if(y<=7||y>=12){Add(11,5,y);Add(11,18,y);}
            Add(12,11,15);
            foreach(int k in new[]{0,0,1,2,3,5,0,1,4,7,8,0,2,1})
                c.Units.Add(new WarUnit{Kind=k,Id=c.Next()});
            c.Jobs.Add(new WarJob{Id=c.Next(),Building=barracks.Id,Start=Now-22000,End=Now+8000,Price=80});
            void Snap(int n){Draw();Draw();capture(n);}
            void InspectMap()
            {
                ui.pointer=new Vector2(96,ui.H-96);
                var hit=ui.At(ui.pointer)??throw new InvalidOperationException("No tactical map action");
                hit();Draw();
                var point=Screen(11.5f,Run.Battle.Raid?11.5f:9.5f);
                if(Vector2.Distance(point,new Vector2(ui.W/2,ui.H/2))>35)
                    throw new InvalidOperationException("Tactical map focus "+point);
                ui.pointer=new Vector2(-30,-30);
            }
            Snap(1);
            Choose(6);
            Snap(2);
            bool prior=safe;
            ui.At(new Vector2(X+52,520))?.Invoke();Draw();
            if(safe==prior)throw new InvalidOperationException("Route toggle");
            ui.At(new Vector2(X+52,520))?.Invoke();Draw();
            CheckChart(Snap);
            WarRun Army(int m)
            {
                var r=new WarRun{Mission=m,Phase=1,Squad=c.Units.Take(8).Select(u=>u.Copy()).ToList(),
                    Original=8,Start=Now,Last=Now,End=Now+90000,Practice=m==9};
                WarCombat.Recommend(r);
                r.Deployed=r.Squad.Count(u=>u.Slot>=0);
                return r;
            }
            void Fight(WarRun r)
            {
                r.Phase=2;
                var b=r.Battle=WarCombat.Start(r,r.Defenses,r.Guards);
                while(!b.Done&&b.Ticks<390&&(b.Ticks<218||b.Shots.Count<2))b.Step();
            }
            var run=c.Run=Army(6);
            Draw();picked=3;Snap(3);
            for(int i=0;i<24;i++)
            {
                var p=ui.ScreenPoint(view.SlotPoint(i,false));
                if(Slot(p)!=i)throw new InvalidOperationException("Formation slot selection "+i);
                if(p.x<23||p.x>X-26||p.y<94||p.y>ui.H-90)Debug.Log("WarCheck slot edge "+i+" "+p);
            }
            Fight(run);Snap(4);InspectMap();
            var battle=run.Battle;
            while(!battle.Done&&battle.Ticks<10000)battle.Step();
            run.Won=battle.Win;run.Message=battle.Reason;run.Phase=4;
            run.Pay=run.Won?900:0;
            run.Dead=run.Squad.Where(u=>u.Slot>=0&&battle.Health(u.Id)<=0).ToList();
            run.Loss=run.Dead.Sum(u=>WarData.Prices[u.Kind]);
            run.Squad.RemoveAll(u=>run.Dead.Contains(u));
            c.Units.RemoveAll(u=>run.Dead.Exists(d=>d.Id==u.Id));c.Gold+=run.Pay;
            Snap(5);
            c.Run=null;Draw();Focus(factory);Snap(6);
            Prepare(13);Draw();ui.pointer=Screen(10,12);Snap(7);
            if(ghost.X!=10||ghost.Y!=12)throw new InvalidOperationException("Defense cursor projection");
            int wallet=C.Gold,roster=C.Units.Count;
            ui.At(new Vector2(ui.W-584,42))?.Invoke();Draw();
            if(attackRoutes==null||attackRoutes.Any(path=>path.Count<2)||C.Gold!=wallet||C.Units.Count!=roster||C.Run!=null)
                throw new InvalidOperationException("Assault route preview");
            ui.At(new Vector2(ui.W-584,42))?.Invoke();Draw();
            if(attackRoutes!=null)throw new InvalidOperationException("Close assault routes");
            ui.pointer=new Vector2(-30,-30);
            var raid=c.Run=Army(9);
            raid.Defenses=c.Buildings.Select(b=>b.Copy()).ToList();
            Fight(raid);Snap(8);InspectMap();
            Debug.Log("WarCheck scenes OK - 24 slots, route toggle, defense cursor, simulated attack paths and both tactical maps");
            game.Dispose();
        }
    }
}
#endif
