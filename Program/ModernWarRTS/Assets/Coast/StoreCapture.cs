#if BUNKOON_STEAM_QA
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        IEnumerator RecordPackPages(int locale)
        {
            var language=GameText.Languages[locale];
            captures=Path.Combine(captures,"PackPages",language);
            Directory.CreateDirectory(captures);
            var profile=Path.Combine(captures,System.Guid.NewGuid().ToString("N"));
            openedAt-=3;
            ui.pointer=new Vector2(-100,-100);
            sound.Muted=true;
            void Zoom(Vector3 center,float z=3.2f)
            {
                view.ZoomMap(z/view.CampaignZoom,CampaignArea.center,ui);
                view.CenterMap(center);
                view.StrategyCamera(ui,CampaignArea);
            }
            void Art(int id,int kit,int tier,string name)
            {
                if(locale!=1)return;
                var tex=view.InspectActor(id,1+8*kit,tier,out _);
                var rt=RenderTexture.active;
                RenderTexture.active=tex;
                var pic=new Texture2D(tex.width,tex.height,TextureFormat.RGB24,false);
                pic.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);pic.Apply();
                File.WriteAllBytes(Path.Combine(captures,name+".png"),pic.EncodeToPNG());
                RenderTexture.active=rt;
                Destroy(pic);tex.Release();Destroy(tex);
            }
            for(int i=0;i<5;i++)
            {
                BunkoonSteam.Fixture(profile,(ulong)(784+i),1<<i,language);
                BunkoonSteam.ChooseLanguage(locale,false);
                if(i==2)
                {
                    foreach(int n in new[]{5,54,181,300})
                    {
                        BunkoonSteam.Progress.storyCleared=n-1;
                        OpenStories(true);
                        OpenChapter(n);
                        if(!briefing||chapter!=n)throw new System.Exception("Mission "+n);
                        if(n==5||n==300)yield return Capture("2-brief"+n);
                        AcceptMission();
                        ordersOnly=false;
                        for(int step=0;step<20;step++)AdvanceStrategy(1f/30);
                        Zoom(strategy.Bases[0].tile.center,1.55f);
                        yield return Capture("2-"+n);
                        LeaveStrategy();
                    }
                    continue;
                }
                if(!BunkoonSteam.Toggle((Pack)i))throw new System.Exception("Pack "+i);
                StartStrategy(i==1?13:i==4?19:0);
                ordersOnly=false;
                if(i<2)
                {
                    var tank=strategy.TestVehicle(Kind.Tank,1,strategy.Tile(7,9));
                    var squad=strategy.TestVehicle(Kind.Infantry,1,strategy.Tile(7,10));
                    strategy.TestVehicle(Kind.Medic,1,strategy.Tile(6,10));
                    strategy.TestVehicle(Kind.Artillery,1,strategy.Tile(6,9));
                    strategy.TestVehicle(Kind.AA,1,strategy.Tile(7,8));
                    strategy.TestVehicle(Kind.Tank,2,strategy.Tile(10,9));
                    strategy.TestVehicle(Kind.Infantry,2,strategy.Tile(10,10));
                    var ship=strategy.TestVehicle(Kind.Frigate,1,strategy.Tile(6,1));
                    strategy.TestVehicle(Kind.Escort,1,strategy.Tile(5,2));
                    strategy.TestVehicle(Kind.Frigate,2,strategy.Tile(10,1));
                    PickUnit(tank);Zoom(tank.tile.center);
                    yield return Capture(i+"-1");
                    Art(tank.id,i+1,0,i+"-tank");
                    Art(squad.id,i+1,0,i+"-troop");
                    strategy.Order(tank,strategy.Tile(10,9),attackMove:true);
                    strategy.Order(squad,strategy.Tile(10,10),attackMove:true);
                    strategy.Order(ship,strategy.Tile(13,1),attackMove:true);
                    for(int step=0;step<55;step++)AdvanceStrategy(1f/30);
                    PickUnit(squad);Zoom((tank.tile.center+squad.tile.center)/2+Vector3.right);
                    yield return Capture(i+"-2");
                    PickUnit(ship);Zoom(ship.tile.center);
                    TrackFleet();
                    yield return Capture(i+"-3");
                }
                else
                {
                    var hq=strategy.Bases[1];SelectBase(hq);
                    for(int j=1;j<=5;j++)
                    {
                        hq.tier=Mathf.Min(4,j);
                        hq.HP=j==4?hq.MaxHP/2:hq.MaxHP;
                        Zoom(hq.tile.center);
                        yield return Capture(i+"-"+j);
                        if(j==5)Art(-1-hq.tile.id,i,4,i+"-hq");
                    }
                }
                LeaveStrategy();
            }
        }

        // Start from campaign maps, stage armies and use normal simulation ticks,
        // effects, visibility, orders and the game HUD for the entire recording.
        IEnumerator RecordStoreFootage()
        {
            var args=System.Environment.GetCommandLineArgs();
            int arg=System.Array.IndexOf(args,"-storeLanguage");
            int locale=arg<0?1:System.Array.IndexOf(GameText.Languages,args[arg+1]);
            if(System.Array.IndexOf(args,"-packFilm")>=0){yield return PackTrailers(locale,arg<0);yield break;}
            if(System.Array.IndexOf(args,"-packPages")>=0){yield return RecordPackPages(locale);yield break;}
            string language=GameText.Languages[locale];
            captures=Path.Combine(captures,"StoreFootage");
            if(arg>=0)captures=Path.Combine(captures,language);
            Directory.CreateDirectory(captures);
            BunkoonSteam.Fixture(Path.Combine(captures,"profile"),378,0,language);
            BunkoonSteam.ChooseLanguage(locale,false);
            openedAt-=3;
            Time.captureFramerate=30;
            ui.pointer=new Vector2(-100,-100);
            sound.Muted=false;
            sound.MusicMuted=true;
            sound.RadioMuted=false;
            yield return null;
            yield return null;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-storeTitle")>=0)
            {
                var canvas=FindAnyObjectByType<Canvas>();
                canvas.enabled=false;
                for(int i=0;i<160;i++)
                {
                    yield return null;
                    if(i%30==0)yield return Capture("panorama"+i);
                }
                canvas.enabled=true;
                yield break;
            }
            if(!AudioRenderer.Start())throw new System.Exception("Recording unavailable");
            try
            {
                Debug.Log("STORE_RATE "+AudioSettings.outputSampleRate);
                IEnumerator Shot(string name,int count,System.Action<int> move)
                {
                    using var output=new BinaryWriter(File.Create(Path.Combine(captures,name+".f32")));
                    yield return FilmSequence(name,count,move,()=>RecordBlock(output));
                    Debug.Log("STORE_SHOT "+name);
                }
                void Begin(int index)
                {
                    if(strategy!=null)LeaveStrategy();
                    briefing=false;
                    StartStrategy(index);
                    ordersOnly=false;
                    sound.Launch();
                    ui.pointer=new Vector2(-100,-100);
                }
                void Frame(float x,float y,float zoom)
                {
                    view.ZoomMap(zoom/view.CampaignZoom,CampaignArea.center,ui);
                    view.CenterMap(new Vector3((x+.25f)*1.73205f,0,-y*1.5f));
                    view.StrategyCamera(ui,CampaignArea);
                }
                StrategyUnit Add(Kind k,int team,int x,int y)
                {
                    var t=strategy.Tile(x,y);
                    if(!StrategyMatch.Traversable(k,t))throw new System.Exception("Terrain "+k+" "+x+","+y);
                    return strategy.TestVehicle(k,team,t);
                }
                void Go(StrategyUnit u,int x,int y)=>strategy.Order(u,strategy.Tile(x,y),attackMove:true);
                void Step(int i)=>AdvanceStrategy(1f/30);

                if(arg>=0||System.Array.IndexOf(args,"-storeOrders")>=0)
                {
                    Begin(19);
                    Frame(4,4,3.2f);
                    yield return Shot("upgrades",124,i=>{
                        if(i==12||i==45||i==78)Tap(UpgradeKey.center);
                        Step(i);
                    });
                    PickGroup(false);
                    Frame(6,7,2.6f);
                    yield return null;
                    StrategyRightClick(view.OnScreen(ui,strategy.Tile(10,8).center));
                    yield return Shot("column",84,i=>{
                        Frame(5.3f+i*.014f,7,2.65f);
                        Step(i);
                    });
                    for(int i=0;i<130;i++)AdvanceStrategy(.1f);
                    AdvanceStrategy(1f/30);
                    PickGroup(false);
                    Frame(10,8,3.1f);
                    yield return null;
                    StrategyRightClick(view.OnScreen(ui,strategy.Tile(13,8).center));
                    yield return Shot("push",136,i=>{
                        Frame(10+i*.013f,8,3.2f);
                        Step(i);
                    });
                    if(arg<0)yield break;
                }
                Begin(19);
                Frame(4,6,1.48f);
                yield return Shot("front",105,i=>{
                    if(i==12)PickGroup(false);
                    if(i==48)StrategyRightClick(view.OnScreen(ui,strategy.Tile(9,8).center));
                    Frame(4.5f+i*.017f,6.5f,1.48f+i*.004f);
                    Step(i);
                });

                foreach(int mission in new[]{6,13,18})
                {
                    Begin(mission);
                    var ally=Add(Kind.Tank,1,7,9);
                    var lead=Add(Kind.Infantry,1,7,10);
                    Add(Kind.Infantry,1,6,9);
                    Add(Kind.Medic,1,6,10);
                    Add(Kind.Repair,1,6,8);
                    Add(Kind.AA,1,7,8);
                    Add(Kind.Artillery,1,5,9);
                    Add(Kind.Rocket,1,5,10);
                    Add(Kind.Fighter,1,6,7);
                    Add(Kind.Heli,1,8,8);
                    Add(Kind.Tank,2,10,9);
                    Add(Kind.Infantry,2,10,10);
                    Add(Kind.AA,2,11,8);
                    Add(Kind.Heavy,2,11,10);
                    Add(Kind.Tank,2,11,9);
                    Add(Kind.Heli,2,10,7);
                    Add(Kind.Artillery,2,12,9);
                    Add(Kind.Infantry,2,12,10);
                    PickUnit(ally);
                    Go(ally,11,9);Go(lead,10,11);
                    yield return Shot("battle"+mission,mission==13?138:124,i=>{
                        Frame(7.55f+i*.008f,8.9f,mission==0?3.2f:2.4f+i*.0034f);
                        if(i==93)PickUnit(lead);
                        Step(i);
                    });
                }
                Begin(15);
                var ship=Add(Kind.Frigate,1,6,1);
                var escort=Add(Kind.Escort,1,5,2);
                Add(Kind.Frigate,1,5,0);
                Add(Kind.Fighter,1,6,3);
                Add(Kind.Heli,1,6,2);
                Add(Kind.Frigate,2,10,1);
                Add(Kind.Escort,2,11,2);
                Add(Kind.Heli,2,11,3);
                Add(Kind.Frigate,2,12,1);
                PickUnit(ship);
                Go(ship,13,1);Go(escort,12,2);
                yield return Shot("fleet",230,i=>{
                    if(i==108)TrackFleet();
                    if(!view.ShipView)Frame(7.5f+i*.012f,2,3.2f);
                    Step(i);
                });
                Begin(2);
                var flagship=strategy.Units.Find(u=>u.kind==Kind.Frigate&&u.team==1);
                PickUnit(flagship);
                Go(flagship,17,1);
                TrackFleet();
                yield return Shot("sail",114,Step);
                Begin(3);
                Frame(5,7,1.85f);
                yield return Shot("command",92,i=>{
                    if(i==10)Tap(StrategyShopKey(0).center);
                    if(i==27)Tap(StrategyShopKey(1).center);
                    if(i==53)Tap(StrategyShopKey(0).center);
                    Step(i);
                });
            }
            finally{AudioRenderer.Stop();sound.Muted=true;Time.captureFramerate=0;}
        }
    }
}
#endif
