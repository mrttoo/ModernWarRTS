#if BUNKOON_STEAM_QA
using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        IEnumerator PackTrailers(int locale, bool close)
        {
            string language=GameText.Languages[locale];
            captures=Path.Combine(captures,"DlcFilm",close?"detail":language);
            Directory.CreateDirectory(captures);
            string profile=Path.Combine(captures,Guid.NewGuid().ToString("N"));
            openedAt-=3;
            Time.captureFramerate=30;
            sound.Muted=false;
            sound.MusicMuted=true;
            sound.RadioMuted=true;
            ui.pointer=new Vector2(-100,-100);
            var canvas=FindAnyObjectByType<Canvas>();
            yield return null;
            yield return null;
            if(!AudioRenderer.Start())throw new Exception("Capture audio unavailable");
            try
            {
                IEnumerator Record(string name,int count,Action<int> sim,Action<int> lens=null)
                {
                    yield return null;
                    yield return null;
                    using var output=new BinaryWriter(File.Create(Path.Combine(captures,name+".f32")));
                    yield return FilmSequence(name,count,sim,()=>RecordBlock(output),lens);
                    Debug.Log("DLC_MOVIE "+name);
                }
                void Detail(Vector3 at,float yaw,float pitch,float height)
                {
                    var c=Camera.main;
                    c.ResetProjectionMatrix();
                    c.orthographic=true;
                    c.orthographicSize=height;
                    var q=Quaternion.Euler(pitch,yaw,0);
                    c.transform.SetPositionAndRotation(at-q*Vector3.forward*8,q);
                }
                void Center(Vector3 point,float zoom=3.2f)
                {
                    view.ZoomMap(zoom/view.CampaignZoom,CampaignArea.center,ui);
                    view.CenterMap(point);
                    view.StrategyCamera(ui,CampaignArea);
                }
                StrategyUnit Add(Kind k,int team,int x,int y)=>strategy.TestVehicle(k,team,strategy.Tile(x,y));
                void Tick(int t)=>AdvanceStrategy(1f/30);
                foreach(int i in new[]{0,1,3,4,2})
                {
                    if(close&&i==2)continue;
                    BunkoonSteam.Fixture(profile,(ulong)(991+i),1<<i,language);
                    BunkoonSteam.ChooseLanguage(locale,false);
                    canvas.enabled=!close;
                    if(i==2)
                    {
                        foreach(int n in new[]{5,6,300})
                        {
                            BunkoonSteam.Progress.storyCleared=n-1;
                            OpenStories(true);
                            OpenChapter(n);
                            if(n==5)yield return Record("orders",96,t=>{});
                            AcceptMission();
                            ordersOnly=false;
                            if(n==6)
                            {
                                var convoy=strategy.Story.passenger;
                                var escort=Add(Kind.Escort,1,4,1);
                                Add(Kind.Frigate,2,9,1);
                                PickUnit(convoy);
                                strategy.Order(convoy,strategy.Story.Active);
                                strategy.Order(escort,strategy.Tile(12,1),attackMove:true);
                                yield return Record("convoy",140,t=>{Tick(t);Center(view.StrategyPosition(convoy)+Vector3.right*2.1f,2.9f);});
                            }
                            else
                            {
                                var b=strategy.Bases[1].tile;
                                SelectBase(strategy.Bases[1]);
                                int x=b.col,y=b.row;
                                Add(Kind.Tank,1,x+1,y);
                                Add(Kind.Artillery,1,x,y+1);
                                var hostile=Add(Kind.Tank,2,x+4,y);
                                Add(Kind.Infantry,2,x+4,y-1);
                                Add(Kind.Heavy,2,x+4,y+1);
                                strategy.Order(hostile,b,attackMove:true);
                                if(n==300){PickGroup(false);StrategyRightClick(view.OnScreen(ui,strategy.Bases[5].tile.center));}
                                yield return Record("story"+n,142,t=>{Tick(t);Center(b.center+Vector3.right*(2.2f+t*.015f),2.42f+.0045f*t);});
                            }
                            LeaveStrategy();
                        }
                        continue;
                    }
                    if(!BunkoonSteam.Toggle((Pack)i))throw new Exception("Skin unavailable");
                    StartStrategy(i==1?13:i==4?19:0);
                    ordersOnly=false;
                    if(i<2)
                    {
                        var tank=Add(Kind.Tank,1,7,9);
                        var men=Add(Kind.Infantry,1,7,10);
                        Add(Kind.Medic,1,6,10);
                        Add(Kind.Artillery,1,6,9);
                        Add(Kind.AA,1,7,8);
                        PickUnit(tank);
                        Center(tank.tile.center);
                        if(!close)
                        {
                            Add(Kind.Tank,2,10,9);Add(Kind.Infantry,2,10,10);
                            Add(Kind.Artillery,2,11,10);
                        }
                        strategy.Order(tank,strategy.Tile(12,9),attackMove:true);
                        strategy.Order(men,strategy.Tile(12,10),attackMove:true);
                        if(close)
                        {
                            yield return Record(i+"troops",115,Tick,t=>Detail(view.StrategyPosition(men)+Vector3.up*.29f,10+t*.48f,21,.68f));
                            yield return Record(i+"tank",115,Tick,t=>Detail(view.StrategyPosition(tank)+Vector3.up*.31f,-44+t*.46f,28,.835f));
                            var ship=Add(Kind.Frigate,1,6,1);
                            Add(Kind.Escort,1,5,2);Add(Kind.Frigate,2,11,1);
                            PickUnit(ship);Center(ship.tile.center);
                            strategy.Order(ship,strategy.Tile(14,1),attackMove:true);
                            yield return Record(i+"sea",132,Tick,t=>Detail(view.StrategyPosition(ship)+Vector3.up*.21f,-22+t*.47f,22,.87f));
                        }
                        else yield return Record(i+"play",156,t=>{Tick(t);Center(tank.tile.center+Vector3.right*.65f,2.65f+t*.0035f);});
                    }
                    else
                    {
                        var hq=strategy.Bases[1];
                        SelectBase(hq);Center(hq.tile.center);
                        if(close)
                        {
                            yield return Record(i+"fort",274,t=>{
                                hq.tier=Mathf.Min(4,1+t/53);
                                hq.HP=t>=159&&t<207?hq.MaxHP/2:hq.MaxHP;
                                if(t%53==0)sound.Launch();
                                Tick(t);
                            },t=>Detail(hq.tile.center+Vector3.up*(.29f+t*.00063f),-51+t*.34f,32,1.04f+t*.0012f));
                            Add(Kind.Tank,2,hq.tile.col+3,hq.tile.row);
                            Add(Kind.Infantry,2,hq.tile.col+3,hq.tile.row+1);
                            yield return Record(i+"guard",113,Tick,t=>Detail(hq.tile.center+Vector3.up*.42f+Vector3.right*(.012f*t),36-t*.23f,31,1.24f+.006f*t));
                        }
                        else
                        {
                            Add(Kind.Tank,2,hq.tile.col+4,hq.tile.row);
                            yield return Record(i+"play",161,t=>{
                                if(t==12||t==56||t==100)Tap(UpgradeKey.center);
                                Tick(t);
                            });
                        }
                    }
                    LeaveStrategy();
                }
            }
            finally{canvas.enabled=true;Time.captureFramerate=0;AudioRenderer.Stop();}
        }
    }
}
#endif
