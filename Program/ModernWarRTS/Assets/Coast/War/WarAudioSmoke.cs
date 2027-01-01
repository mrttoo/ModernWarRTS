using System;
using UnityEngine;

namespace Coast
{
    public sealed partial class StageAudio
    {
        // -batchmode -coastTest -warAudioTest. Check the pre-master mix with
        // output muted. The disabled audio driver need not advance its DSP clock.
        internal void CheckWarAudio(Camera camera)
        {
            SetMaster(0,true);
            Muted=false;
            using var scene=new WarView(camera);
            var b=new WarCombat{Limit=90};
            var run=new WarRun{Battle=b};
            var tank=new WarActor{Id=1,Kind=1,X=6,Y=7,Hp=500,MaxHp=540,Target=2};
            var soldier=new WarActor{Id=2,Kind=0,X=17,Y=7,Hp=120,MaxHp=155,Enemy=true,Target=1};
            b.Actors.Add(tank);
            b.Actors.Add(soldier);
            int previous=0;
            void Render(int tick,bool reset=true)
            {
                if(reset)StopCombat();
                b.Ticks=tick;
                scene.Show(3,null,null,run,this,previous);
                scene.End();
                previous=tick;
            }
            void Expect(Fx fx,int side)
            {
                int start=(int)fx*3;
                int slot=start+1+side;
                if(gates[slot]<=0||gateLevel[slot]<.01f||effects[(int)fx].samples<=0)
                    throw new InvalidOperationException($"War audio {fx} at tick {b.Ticks}, expected side {side}, gains {gateLevel[start]}/{gateLevel[start+1]}/{gateLevel[start+2]}");
                Debug.Log($"WAR_AUDIO {fx} side={side} gain={gateLevel[slot]}");
            }
            tank.LastShot=1;
            soldier.LastHit=1;
            Render(1);
            Expect(Fx.Tank,-1);
            Expect(Fx.Dirt,1);
            float distant=gateLevel[(int)Fx.Dirt*3+2];
            Render(1);
            if(Array.Exists(gates,t=>t>0))throw new InvalidOperationException("Repeated war sound");
            tank.LastHit=2;
            soldier.LastShot=2;
            Render(3);
            Expect(Fx.Armor,-1);
            Expect(Fx.Rifle,1);
            tank.Hp=0;
            tank.DiedTick=tank.LastHit=4;
            Render(4);
            Expect(Fx.Detonate,-1);
            Expect(Fx.Blast,-1);
            if(gates[(int)Fx.Armor*3]>0)throw new InvalidOperationException("Duplicate lethal hit");
            b.Actors.Add(new WarActor{Id=3,Kind=5,X=11.5f,Y=7,DiedTick=5});
            Render(5);
            Expect(Fx.Detonate,0);
            Expect(Fx.Blast,0);
            soldier.LastHit=6;
            SetPaused(true);
            Render(6);
            if(Array.Exists(gates,t=>t>0))throw new InvalidOperationException("War audio during pause");
            SetPaused(false);
            scene.Frame(soldier.X,soldier.Y,2);
            soldier.LastHit=7;
            Render(7);
            Expect(Fx.Dirt,0);
            if(gateLevel[(int)Fx.Dirt*3+1]<=distant)
                throw new InvalidOperationException("War audio did not follow the camera");
            b.Actors.Add(new WarActor{Id=4,Kind=12,X=17,Y=8,Hp=280,MaxHp=320,LastHit=8});
            Render(8);
            Expect(Fx.Splash,0);

            scene.Frame(11.5f,7);
            b.Actors.Clear();
            Render(9);
            WarActor March(int kind,float x,float y)
            {
                var actor=new WarActor{Id=b.Actors.Count+1,Kind=kind,X=x,Y=y,Hp=100,MaxHp=100,Moving=true};
                b.Actors.Add(actor);
                return actor;
            }
            void Loop(Bed bed,Fx clip)
            {
                var loop=beds[(int)bed];
                if(loop.peak<=0||loop.source.clip!=effects[(int)clip]||loop.source.clip.samples<=0)
                    throw new InvalidOperationException($"Missing war movement {bed} at tick {b.Ticks}");
            }
            tank=March(1,9,7);
            soldier=March(0,11,9);
            March(5,9,7).Speed=3.7f;
            March(15,14,7);
            March(14,12,6);
            March(2,10,8);
            March(3,11,6);
            March(10,11,7);
            March(11,12,7);
            March(13,13,6);
            Render(10);
            if(Array.Exists(footfalls,s=>s.gain>0))throw new InvalidOperationException("Footstep on spawn");
            Loop(Bed.Tank,Fx.Treads);
            Loop(Bed.TankEngine,Fx.Diesel);
            Loop(Bed.Howitzer,Fx.Treads);
            Loop(Bed.RaiderDrive,Fx.RaiderDrive);
            Loop(Bed.HeavyDrive,Fx.HeavyDrive);
            Loop(Bed.Heli,Fx.Rotor);
            Loop(Bed.Jet,Fx.Turbine);
            Loop(Bed.DroneDrive,Fx.DroneDrive);
            Loop(Bed.EscortDrive,Fx.EscortDrive);
            Loop(Bed.Boat,Fx.Wake);
            if(candidate.gain<=0)throw new InvalidOperationException("Missing jet flyby");
            UpdateMix(.05f,.5f);
            var engine=beds[(int)Bed.TankEngine].source;
            if(combatVolume.Level(engine)<=0||engine.volume>0)throw new InvalidOperationException("War engine mix");
            Render(10);
            Loop(Bed.TankEngine,Fx.Diesel);
            soldier.X+=1.25f;
            tank.Target=soldier.Id;
            Render(11);
            Loop(Bed.Traverse,Fx.Servo);
            UpdateMix(.05f,.55f);
            Expect(Fx.Gravel,0);
            soldier.X+=1.25f;
            Render(12);
            UpdateMix(.05f,.6f);
            Expect(Fx.Boot,0);
            float running=combatVolume.Level(engine);
            tank.Moving=false;
            soldier.Moving=false;
            Render(13,false);
            if(beds[(int)Bed.Tank].peak>0||beds[(int)Bed.TankEngine].peak>0||Array.Exists(footfalls,s=>s.gain>0))
                throw new InvalidOperationException("Stationary ground movement");
            UpdateMix(1,.65f);
            if(combatVolume.Level(engine)>=running*.01f)throw new InvalidOperationException("War engine did not fade");
            SetPaused(true);
            Render(14);
            if(Array.Exists(beds,bed=>bed.peak>0))throw new InvalidOperationException("Paused war movement");
            SetPaused(false);
            Debug.Log("WAR_AUDIO_MOVEMENT_PASS");
            var world=WarFront.Create(1000);
            var company=WarRules.Create(world,0,"Audio");
            var march=new WarRun{X=WarFront.MapCenter,Y=WarFront.MapCenter,End=10000,Leg=1};
            march.Path.Add(new WarPoint(march.X-20,march.Y));
            march.Path.Add(new WarPoint(march.X+20,march.Y));
            march.Squad.Add(new WarUnit{Kind=1});
            void Chart()
            {
                StopCombat();
                scene.Show(1,company,world,march,this,0);
                scene.End();
            }
            Chart();
            scene.Frame(march.X,march.Y,48);
            Chart();
            Loop(Bed.Tank,Fx.Treads);
            Loop(Bed.TankEngine,Fx.Diesel);
            if(beds[(int)Bed.Tank].peak<.02f)throw new InvalidOperationException("Distant map engine");
            march.Squad[0].Kind=0;
            Chart();
            scene.Frame(march.X,march.Y,32);
            Chart();
            if(Array.Exists(footfalls,s=>s.gain>0))throw new InvalidOperationException("Footsteps from zoom");
            march.X+=1;
            Chart();
            if(!Array.Exists(footfalls,s=>s.gain>0))throw new InvalidOperationException("Missing map footsteps");
            march.Squad[0].Kind=1;
            march.End=0;
            Chart();
            if(Array.Exists(beds,bed=>bed.peak>0))throw new InvalidOperationException("Map preview or scenery audio");
            Debug.Log("WAR_AUDIO_MAP_PASS");
            RadioMuted=false;
            using(var screen=new WarScreen(null,camera,this,null,null,"WarRadioTest"))
                screen.CheckWarReplies(ExpectReply);
            RadioMuted=true;
            Muted=true;
            Debug.Log("WAR_AUDIO_PASS");
        }

        // Verify the actual voice and its route before the silent master.
        void ExpectReply(string key)
        {
            if(queued.key!=key)throw new InvalidOperationException($"Expected war radio '{key}', got '{queued.key}'");
            if(key==null)return;
            float pitch=queued.pitch;
            MixRadio(.15f);
            if(queued.key!=null||!radio.clip||!radio.clip.name.StartsWith(key,StringComparison.Ordinal)||
               radio.clip.samples==0||Mathf.Abs(radio.pitch-pitch)>.001f||radioVolume.Level(radio)<=0||radio.volume!=0)
                throw new InvalidOperationException("War radio playback "+key);
            ResetRadio();
        }
    }

    sealed partial class WarScreen
    {
        internal void CheckWarReplies(Action<string> expect)
        {
            if(Crew.Length!=WarData.Units.Length)throw new InvalidOperationException("Missing war crew");
            for(int k=0;k<Crew.Length;k++)
            {
                var call=Crew[k].call;
                foreach(var action in new[]{"Select","Move","Attack","Hold","Join"})
                {
                    Reply(k,action);
                    expect(call+action);
                }
            }
            sound.RadioMuted=true;
            Reply(1,"Attack");
            expect(null);
            sound.RadioMuted=false;
            sound.radioVolume.Set(0);
            Reply(1,"Select");
            expect(null);
            sound.radioVolume.Set(100);
            Reply(1,"Select");
            Reply(1,"Move");
            expect("ArmorMove");
            StartSession(WarOnline.Local(testing:true));
            if(!Send("join",0,text:"Radio"))throw new InvalidOperationException(note);
            var soldier=new WarUnit{Id=C.Next(),Kind=0};
            var tank=new WarUnit{Id=C.Next(),Kind=1};
            C.Units.Add(soldier);
            C.Units.Add(tank);
            if(Send("march",0,-1,-1,ids:new[]{tank.Id,tank.Id}))throw new InvalidOperationException("Duplicate march");
            expect(null);
            if(!Send("march",0,-1,-1,ids:new[]{soldier.Id,tank.Id}))throw new InvalidOperationException(note);
            expect("RiflesMove");
            SelectParty(Run);
            expect("RiflesSelect");
            W.Advance(Run.End);
            RestoreDraft(Run);
            int index=formation.Squad.FindIndex(u=>u.Kind==1);
            PickUnit(index);
            expect("ArmorSelect");
            Place(index,17);
            expect(null);
            var unit=formation.Squad[index];
            Place(index,unit.Slot==1?2:1);
            expect("ArmorMove");
            GiveOrder(unit,1);
            expect("ArmorHold");
            GiveOrder(unit,2);
            expect("ArmorJoin");
            GiveOrder(unit,4);
            expect("ArmorAttack");
            GiveOrder(unit,0);
            expect("ArmorMove");
            var orders=new System.Collections.Generic.List<int>();
            foreach(var u in formation.Squad){orders.Add(u.Slot);orders.Add(u.Order);}
            if(!Send("fight",ids:orders.ToArray()))throw new InvalidOperationException(note);
            expect("ArmorAttack");
            view.Show(3,C,W,Run,sound,0);
            view.End();
            expect(null);
            var friendly=Run.Battle.Actors.Find(a=>a.UnitId==tank.Id&&!a.Enemy);
            var enemy=Run.Battle.Actors.Find(a=>a.Enemy&&a.Alive&&a.Kind>=0);
            Reply(view.SelectCombatUnit(Run,C.Seat,view.Point(friendly.X,friendly.Y)),"Select");
            expect("ArmorSelect");
            Reply(view.SelectCombatUnit(Run,C.Seat,view.Point(enemy.X,enemy.Y)),"Select");
            expect(null);
            Debug.Log("WAR_AUDIO_RADIO_PASS");
        }
    }
}
