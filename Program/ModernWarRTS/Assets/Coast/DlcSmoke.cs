#if BUNKOON_STEAM_QA
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using static Coast.Hud;
using static Coast.BunkoonSteam;

namespace Coast
{
    sealed partial class StageView
    {
        // Photograph the live battlefield actors, including their current meshes and surroundings.
        // The inspection camera changes neither their palette nor the gameplay camera.
        internal RenderTexture InspectActor(int id,int expected,int tier,out int signature)
        {
            var a=actors[id];
            if(a.kind is Kind.Infantry or Kind.Medic)a.model.CheckCapes();
            if(a.model.Palette!=expected||a.model.Kit!=expected/8||tier>0&&a.level!=tier)
                throw new Exception($"Unexpected livery {id} = {a.model.Palette}, tier {a.level}");
            signature=17;
            Bounds bounds=new Bounds(a.T.position,Vector3.zero);
            foreach(var f in a.model.Root.GetComponentsInChildren<MeshFilter>())
            {
                if(!f.sharedMesh||!f.GetComponent<MeshRenderer>().enabled)continue;
                bounds.Encapsulate(f.GetComponent<MeshRenderer>().bounds);
                // Compare actual geometry independently of vertex paint.
                foreach(var v in f.sharedMesh.vertices)
                    signature=unchecked(signature*31+v.GetHashCode());
            }
            var photo=NewCam("DLC inspection",cam.cullingMask);
            photo.enabled=false;
            var tex=new RenderTexture(1056,528,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            photo.targetTexture=tex;
            photo.aspect=2;
            var q=Quaternion.Euler(a.kind==Kind.HQ?34:27,a.kind==Kind.Infantry?0:-12,0);
            photo.transform.SetPositionAndRotation(bounds.center-q*Vector3.forward*8,q);
            photo.orthographicSize=a.kind switch
            {
                Kind.Infantry=>.57f,Kind.Tank=>.68f,Kind.Frigate=>.62f,
                Kind.Fighter=>.74f,Kind.Heli=>.72f,Kind.Medic=>.655f,
                _=>.82f+.14f*(tier-1)
            };
            photo.Render();
            photo.targetTexture=null;
            UnityEngine.Object.Destroy(photo.gameObject);
            return tex;
        }
    }

    public sealed partial class CoastGame
    {
        void SkinSheet(RenderTexture[,] tiles,string[] headings,string[] rows,string file)
        {
            // Read the same HUD and render target as normal smoke screenshots.
            ui.Begin();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x08152A));
            if(file=="tiers")
            {
                for(int col=0;col<5;col++)
                {
                    float x=10+col*318;
                    ui.Label(R(x,3,308,56),headings[col],26,White);
                    for(int row=0;row<2;row++)
                    {
                        float y=58+row*414;
                        ui.Label(R(x,y,308,54),rows[row],24,Amber);
                        ui.Photo(R(x,y+56,308,350),tiles[col,row],1,new Rect(.28f,0,.44f,1));
                    }
                }
            }
            else for(int col=0;col<3;col++)
            {
                float x=10+col*530;
                ui.Label(R(x,7,520,60),headings[col],30,col==0?White:Amber);
                for(int row=0;row<3;row++)
                {
                    float y=73+row*274;
                    ui.Photo(R(x,y,520,260),tiles[col,row]);
                    if(col==0)
                    {
                        ui.Fill(R(x,y,146,37),Hex(0x07182B,.88f));
                        ui.Label(R(x,y,146,37),rows[row],20,White);
                    }
                }
            }
            ui.End();
            Canvas.ForceUpdateCanvases();
            var camera=Camera.main;
            camera.Render();
            var old=RenderTexture.active;
            RenderTexture.active=camera.targetTexture;
            var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(captures,file+".png"),tex.EncodeToPNG());
            RenderTexture.active=old;Destroy(tex);
            foreach(var tile in tiles){tile.Release();Destroy(tile);}
        }

        IEnumerator CheckDlc()
        {
            void Check(bool ok,string step){if(!ok)throw new Exception("DLC test "+step);}
            string dir=Path.Combine(captures,"dlc-"+Guid.NewGuid().ToString("N"));
            Fixture(dir,400,0);
            Stop();
            openedAt-=3;
            foreach(Pack p in Enum.GetValues(typeof(Pack)))
            {
                Check(!Equipped(p)&&!Toggle(p),"offline "+p);
                // Each product alone must unlock only its own content.
                Fixture(dir,(ulong)(100+(int)p),1<<(int)p);
                foreach(Pack other in Enum.GetValues(typeof(Pack)))
                {
                    Check(Owns(other)==(p==other),"product "+p+"/"+other);
                    if(p!=other)Check(!Toggle(other),"unowned "+other);
                }
                Check(Toggle(p)==(p!=Pack.Story),"apply "+p);
                Fixture(dir,(ulong)(100+(int)p),1<<(int)p);
                Check(Equipped(p)==(p!=Pack.Story),"reload "+p);
                Check(StoryBook.Entitled(5)==(p==Pack.Story),"story access "+p);
                Stop();
            }
            Debug.Log("DLC_SINGLE_PRODUCT_PASS");
            var units=new RenderTexture[3,3];
            var sites=new RenderTexture[3,3];
            var tiers=new RenderTexture[5,2];
            var shapes=new int[5];
            int[] ironShapes=null;
            var support=new RenderTexture[3,3];
            var signatures=new int[3,9];
            Fixture(dir,500,31);
            for(int col=0;col<3;col++)
            {
                OpenFront(Front.Store);
                // Rebuild the store hit targets in LateUpdate before simulating a click.
                yield return null;
                yield return new WaitForEndOfFrame();
                if(col>0)
                {
                    Tap(PackKey(col-1).center);yield return null;
                    if(col==2){Tap(PackKey(3).center);yield return null;}
                    Tap(PackKey(col+2).center);yield return null;
                }
                var name=new[]{"default","commander-citadel","arctic-vanguard"}[col];
                yield return Capture("store-"+name);
                Fixture(dir,500,31);
                int baseSkin=col==0?0:col+2;
                Check(Army==col&&Post(true)==baseSkin&&Post(false)==(col==2?4:0),"stored "+name);
                OpenCampaign();AcceptMission();
                var hq=strategy.Bases[1];
                var port=strategy.Bases[0];
                view.ZoomMap(3.2f,CampaignArea.center,ui);
                var tank=strategy.Units.First(u=>u.kind==Kind.Tank&&u.team==1);
                PickUnit(tank);
                view.CenterMap(tank.tile.center);
                yield return Capture("army-"+name);
                int n=0;
                foreach(var kind in new[]{Kind.Tank,Kind.Infantry,Kind.Frigate})
                {
                    var u=strategy.Units.First(v=>v.team==1&&v.kind==kind);
                    view.CenterMap(u.tile.center);
                    yield return null;yield return new WaitForEndOfFrame();
                    units[col,n]=view.InspectActor(u.id,1+8*col,0,out signatures[col,n]);
                    n++;
                }
                foreach(var kind in new[]{Kind.Fighter,Kind.Heli,Kind.Medic})
                {
                    var u=strategy.Units.FirstOrDefault(v=>v.team==1&&v.kind==kind)
                        ??strategy.TestSpawn(strategy.Tile(6,kind==Kind.Medic?9:4),1,kind);
                    view.CenterMap(u.tile.center);
                    yield return null;yield return new WaitForEndOfFrame();
                    support[col,n-3]=view.InspectActor(u.id,1+8*col,0,out signatures[col,n+3]);
                    n++;
                }
                SelectBase(hq);view.CenterMap(hq.tile.center);
                for(int tier=1;tier<=4;tier++)
                {
                    hq.tier=tier;hq.HP=hq.MaxHP;
                    yield return null;yield return new WaitForEndOfFrame();
                    Check(PostArt(hq)==(tier==4?4:tier-1),"badge "+tier);
                    if(col>0)
                    {
                        int index=tier==4?4:tier-1;
                        tiers[index,col-1]=view.InspectActor(-1-hq.tile.id,1+8*baseSkin,tier,out shapes[index]);
                    }
                    if(tier==1||tier==4)
                    {
                        int row=tier==1?0:1;
                        sites[col,row]=view.InspectActor(-1-hq.tile.id,1+8*baseSkin,tier,out signatures[col,row+3]);
                    }
                }
                yield return Capture("hq-"+name);
                hq.HP=hq.MaxHP/2;
                yield return null;yield return new WaitForEndOfFrame();
                if(col>0)
                {
                    tiers[3,col-1]=view.InspectActor(-1-hq.tile.id,1+8*baseSkin,4,out shapes[3]);
                    Check(shapes.Distinct().Count()==5,"geometry "+name);
                    if(col==1)ironShapes=shapes.ToArray();
                    else Check(!shapes.Intersect(ironShapes).Any(),"shared base geometry");
                    Debug.Log("DLC_POST_MESH_PASS "+name+" "+string.Join(" ",shapes));
                }
                Check(PostArt(hq)==3,"damaged T4");
                SelectBase(port);view.CenterMap(port.tile.center);
                yield return null;yield return new WaitForEndOfFrame();
                sites[col,2]=view.InspectActor(-1-port.tile.id,col==2?33:1,1,out signatures[col,5]);
                Check(strategy.Bases.Where(b=>b.team!=1).All(b=>PostStyle(strategy,b)==0),"opponent");
                if(col>0&&Environment.GetCommandLineArgs().Contains("-flagTest"))
                    view.RecordFlags(strategy,hq,captures,col);
                if(col==1&&Environment.GetCommandLineArgs().Contains("-capeTest"))
                {
                    // Keep the marching squad clear of trees and nearby garrisons.
                    var field=new StrategyMatch(false);
                    field.Units.Clear();
                    for(int x=6;x<=9;x++)for(int y=7;y<=9;y++)
                        field.Tile(x,y).SetTerrain(GroundType.Plain);
                    view.StartStrategy(field);
                    view.ZoomMap(3.2f,CampaignArea.center,ui);
                    view.StrategyCamera(ui,CampaignArea);
                    view.RecordFlags(field,field.Bases[1],captures,col,true);
                }
                Debug.Log("DLC_ACTORS "+name+" "+string.Join(" ",Enumerable.Range(0,9).Select(i=>signatures[col,i])));
                LeaveStrategy();
            }
            yield return new WaitForEndOfFrame();
            SkinSheet(units,new[]{"기본 부대",Name(Pack.Commander),Name(Pack.Arctic)},new[]{"전차","보병","호위함"},"units");
            yield return new WaitForEndOfFrame();
            SkinSheet(support,new[]{"기본 부대",Name(Pack.Commander),Name(Pack.Arctic)},new[]{"전투기","공격헬기","의무병"},"support");
            yield return new WaitForEndOfFrame();
            SkinSheet(sites,new[]{"기본 기지",Name(Pack.Citadel),Name(Pack.Vanguard)},new[]{"본부 T1","본부 T4","아군 항구 T1"},"bases");
            yield return new WaitForEndOfFrame();
            SkinSheet(tiers,new[]{"T1","T2","T3","T4 · 손상","T4 · 완전 수리"},new[]{Name(Pack.Citadel),Name(Pack.Vanguard)},"tiers");
            for(int i=0;i<9;i++)if(i!=5)Check(Enumerable.Range(0,3).Select(c=>signatures[c,i]).Distinct().Count()==3,"unchanged actor "+i);
            Check(signatures[0,5]==signatures[1,5]&&signatures[2,5]!=signatures[0,5],"secondary base");
            Fixture(dir,500,0);
            Check(Army==0&&Post(true)==0&&Post(false)==0,"revoked");
            Fixture(dir,500,31);
            Check(Army==2&&Post(true)==4&&Post(false)==4,"restored");
            Check(Toggle(Pack.Citadel),"combine");
            for(int side=1;side<=4;side++)
            {
                var m=StrategyMatch.CreateSurvival(4,side,0);
                var home=m.Bases.Single(b=>b.team==side);
                Check(PostStyle(m,home)==3&&m.Bases.Where(b=>b!=home).All(b=>PostStyle(m,b)==0),"survival "+side);
                m.Bases[1].team=side;
                Check(PostStyle(m,m.Bases[1])==4,"secondary "+side);
            }
            Check(Toggle(Pack.Arctic)&&Toggle(Pack.Citadel)&&Toggle(Pack.Vanguard),"remove");
            Fixture(dir,500,31);
            Check(Army==0&&Post(true)==0&&Post(false)==0,"default");
            Debug.Log("DLC_SKINS_PASS");

            // Keep progress identical across the license change. The other four DLCs
            // must not grant access to any paid story mission.
            Fixture(dir,600,27);
            OpenStories(true);
            for(int i=1;i<=4;i++)
            {
                Check(CanPlay(i)&&!CanPlay(i+1),"free gate "+i);
                OpenChapter(i);
                AcceptMission();
                PrepareGoal(strategy);ToggleOrders();AdvanceStrategy(.12f);
                Check(strategy.Won&&Progress.storyCleared==i,"trial clear "+i);
                LeaveStrategy();
            }
            yield return Capture("story-free");
            Tap(ChapterKey(4).center);
            Check(!InStory&&front==Front.Chapters,"trial bypass");
            for(int n=5;n<=300;n++)Check(!StoryBook.Entitled(n),"paid gate "+n);
            Fixture(dir,600,4);OpenStories(true);
            yield return Capture("story-owned");
            Check(Progress.storyCleared==4&&CanPlay(5)&&!CanPlay(6),"unlock 5");
            Tap(ChapterKey(4).center);
            Check(briefing&&chapter==5,"launch");
            yield return Capture("story-005");
            AcceptMission();
            for(int i=0;i<Battle.Hz*3;i++)strategy.Tick();
            int elapsed=strategy.Story.elapsed;
            LeaveStrategy();
            Fixture(dir,600,0);OpenStories(true);OpenChapter(5);
            Check(!InStory&&HasBattle(5),"locked save");
            Fixture(dir,600,4);OpenStories(true);OpenChapter(5);
            Check(!briefing&&chapter==5&&elapsed==Battle.Hz*3&&strategy.Story.elapsed==elapsed,"resume 5");
            yield return Capture("story-resumed");
            PrepareGoal(strategy);ToggleOrders();AdvanceStrategy(.12f);
            Check(strategy.Won&&Progress.storyCleared==5&&CanPlay(6),"unlock 6");
            LeaveStrategy();
            yield return Capture("story-next");
            for(int n=6;n<=300;n++)
            {
                Progress.storyCleared=n-1;
                Check(CanPlay(n)&&!CanPlay(n+1),"progression "+n);
            }
            OpenStories(true);
            yield return Capture("story-last-page");
            Tap(ChapterKey(11).center);
            Check(briefing&&chapter==300,"launch 300");
            yield return Capture("story-300");
            AcceptMission();
            PrepareGoal(strategy);ToggleOrders();AdvanceStrategy(.12f);
            Check(strategy.Won&&Progress.storyCleared==300&&!CanPlay(301),"campaign complete");
            Debug.Log("DLC_STORY_PASS free=1-4 owned=5-300 resume=5 next=6 final=300");
        }
    }
}
#endif
