using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        internal void TestFatalVolley(StrategyUnit shooter,StrategyUnit target)
        {
            shooter.lastShotTick=Ticks;
            shooter.shots++;
            shooter.lastVictim=shooter.target=target;
            Hit(target,target.hp,shooter.team,shooter.kind);
            ResolveVolley(false);
        }
    }

    sealed partial class StageView
    {
        internal int FallenCount=>casualties.Count;
        internal void VerifyFall(bool blast,int count,bool grounded)
        {
            if(casualties.Count!=1||casualties[0].blast!=blast||casualties[0].members?.Length!=count)
                throw new InvalidOperationException("Infantry casualty type");
            foreach(var c in casualties[0].members)
            {
                var hip=c.person.TransformPoint(Vector3.up*.15f);
                if(!c.person.gameObject.activeInHierarchy||!c.helmet.item.gameObject.activeInHierarchy||
                    !c.rifle.item.gameObject.activeInHierarchy)throw new InvalidOperationException("Equipment release");
                if(grounded)
                {
                    if(Vector3.Distance(hip,c.landing)>.008f||Mathf.Abs(c.person.up.y)>.02f||
                       Vector3.Distance(c.helmet.item.TransformPoint(c.helmet.pivot),c.helmet.finish)>.01f||
                       Vector3.Distance(c.rifle.item.TransformPoint(c.rifle.pivot),c.rifle.finish)>.01f)
                        throw new InvalidOperationException("Grounding or recovery");
                }
                else if(blast?hip.y<c.hip.y+.57f:hip.y>c.hip.y+.08f||Vector3.Dot(c.person.up,c.facing*Vector3.right)>-.35f)
                    throw new InvalidOperationException("Wrong fall trajectory");
            }
            Debug.Log($"INFANTRY_FALL blast={blast} members={count} landed={grounded}");
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckInfantryFalls()
        {
            var m=new StrategyMatch(false);
            m.Units.Clear();
            for(int x=4;x<=10;x++)for(int y=6;y<=10;y++)m.Tile(x,y).SetTerrain(GroundType.Plain);
            var area=new Rect(0,0,ui.W,ui.H);
            view.StartStrategy(m);
            view.StrategyCamera(ui,area);
            view.ZoomMap(3.2f,area.center,ui);
            StrategyUnit gun=null,target=null;
            void Draw(float dt)=>view.StrategyFrame(m,dt,null,null,null,null,null,false);
            void Render(int i)
            {
                bool blast=i>=180;
                int frame=i%180;
                if(frame==0)
                {
                    m.Units.Clear();
                    target=m.TestVehicle(Kind.Infantry,blast?1:2,m.Tile(6,8));
                    gun=m.TestVehicle(blast?Kind.Artillery:Kind.Infantry,blast?2:1,m.Tile(blast?9:5,8));
                    gun.target=target;
                    target.target=gun;
                    view.CenterMap(target.Position);
                    view.StrategyCamera(ui,area);
                }
                if(frame==15)m.TestFatalVolley(gun,target);
                var center=target.Position+new Vector3(blast?-.42f:.14f,blast?.65f:.23f,0);
                view.FrameDestruction(center,blast?1.51f:.79f);
                Draw(frame<135?1f/30:.24f);
                sound.UpdateMix(1f/30,m.Time);
                if(frame==15&&view.HasStrategyActor(target))throw new InvalidOperationException("Still targetable");
                if(frame==(blast?43:30))view.VerifyFall(blast,blast?3:1,false);
                if(frame==122)
                {
                    view.VerifyFall(blast,blast?3:1,true);
                    Draw(0);
                    view.VerifyFall(blast,blast?3:1,true);
                }
                if(frame==179&&view.FallenCount!=0)throw new InvalidOperationException("Bodies expired");
            }
            sound.Plan(8);
            sound.Launch();
            sound.Muted=false;
            Time.captureFramerate=30;
            if(!AudioRenderer.Start())throw new InvalidOperationException("Offline audio unavailable");
            try
            {
                float peak=0;
                using var file=new BinaryWriter(File.Create(Path.Combine(captures,"casualty.f32")));
                yield return FilmSequence("casualty",360,Render,()=>peak=Mathf.Max(peak,RecordBlock(file)));
                m.Units.Clear();
                m.ResetTestEffects();
                var tile=m.Tile(6,8);
                var nearby=m.TestVehicle(Kind.Infantry,1,tile);
                nearby.hp=1;
                var tank=m.TestVehicle(Kind.Tank,1,tile);
                Draw(.02f);
                m.TestLethalHit(tank);
                Draw(.02f);
                Draw(.4f);
                view.VerifyFall(true,3,false);
                Draw(2);
                view.VerifyFall(true,3,true);
                view.EndStrategy();
                if(view.FallenCount!=0)throw new InvalidOperationException("Match cleanup");
                view.Enter(1);
                view.CameraStep(.016f,ui,true,false,true);
                var battle=new Battle(1,new[]{new Troop{id=77,x=6,y=3,kind=Kind.Infantry}});
                view.Fight(battle,null,sound,0,0,0);
                var squad=battle.Units.Find(u=>u.id==77);
                squad.hp=0;
                battle.Impacts.Add(new Impact{target=squad,pos=squad.pos,damage=1,kill=true,explosion=true,detonation=true});
                view.AfterTick(battle);
                view.Fight(battle,null,sound,0,0,.4f);
                view.VerifyFall(true,3,false);
                view.Fight(battle,null,sound,0,0,2);
                view.VerifyFall(true,3,true);
                view.Fight(battle,null,sound,0,0,13);
                if(view.FallenCount!=0)throw new InvalidOperationException("Stage cleanup");
                Debug.Log($"BUNKOON_CASUALTY_PASS peak={peak}");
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
