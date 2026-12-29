using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        internal StrategyUnit TestVehicle(Kind kind,int team,StrategyTile tile)
        {
            var target=Spawn(tile,team,kind);
            RefreshVision();
            return target;
        }
        internal void ResetTestEffects()
        {
            crashes.Clear();
            wreckFires.Clear();
        }
        internal void TestLethalHit(StrategyUnit target)
        {
            Hit(target,target.hp,target.team==1?2:1);
            ResolveVolley(false);
        }
    }

    sealed partial class StageView
    {
        internal int FragmentCount=>flying;
        internal bool Falling=>crashes.Exists(c=>c.impact<0);
        internal bool ImpactAtSurface(StrategyMatch m,bool water)
        {
            return blasts.Exists(b=>b.kill&&!b.air&&b.sea==water&&
                Mathf.Abs(GroundBelow(b.p,m)-b.groundY)<.05f);
        }
        internal int WreckCount
        {
            get
            {
                int total=0;
                for(int i=0;i<flying;i++)
                    if(debris[i].resting&&!debris[i].wet&&debris[i].weight>0)total++;
                return total;
            }
        }
        internal bool WaterContact=>debris.Exists(f=>f.pivot.gameObject.activeSelf&&f.wet);
        internal bool GroundContact=>debris.Exists(f=>f.pivot.gameObject.activeSelf&&!f.wet&&f.contact>=0);
        internal void FrameDestruction(Vector3 point,float size=2.08f)
        {
            var rotation=Quaternion.Euler(37,-23,0);
            cam.orthographicSize=size;
            cam.transform.SetPositionAndRotation(point-rotation*Vector3.forward*30,rotation);
            PrepareLod();
            pen.Orient(cam.transform);
        }
    }

    public sealed partial class CoastGame
    {
        // -batchmode -coastTest -debrisTest. Freeze each sample before capture.
        IEnumerator CheckDebris()
        {
            void Check(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException("Debris: "+message);
            }
            var m=new StrategyMatch(false);
            m.Units.Clear();
            view.StartStrategy(m);
            var land=m.Tile(6,9);
            var water=m.Tile(6,1);
            Check(!land.sea&&water.sea,"fixture");
            view.StrategyCamera(ui,new Rect(0,0,ui.W,ui.H));
            void Frame(float dt)=>view.StrategyFrame(m,dt,null,null,null,null,null,false);
            int impacts=0;
            view.CrashSound=(pan,wet)=>impacts++;
            for(var k=Kind.Infantry;k<Kind.Count;k++)
            {
                if(k==Kind.HQ)continue;
                bool sea=Rules.Sea(k),air=Rules.Air(k);
                int before=impacts;
                var unit=m.TestVehicle(k,1,sea?water:land);
                Frame(.016f);
                var p=view.StrategyPosition(unit);
                view.FrameDestruction(p+Vector3.up*.61f);
                Frame(0);
                bool ship=k is Kind.Frigate or Kind.Escort or Kind.Boat;
                var hull=ship||air?view.TestHull(unit):null;
                var trim=hull?hull.rotation:Quaternion.identity;
                if(k==Kind.Tank)yield return Capture("tank-intact");
                if(k==Kind.Frigate)yield return Capture("Frigate-intact");
                m.TestLethalHit(unit);
                Frame(.016f);
                int count=view.FragmentCount;
                bool machine=k!=Kind.Infantry&&k!=Kind.Medic;
                Check(air?count==0:ship?count==12:machine?count>=14:count==0,k+" pieces "+count);
                if(air)
                {
                    Check(view.Falling&&view.ImpactCount==0&&impacts==before&&hull.gameObject.activeInHierarchy,
                        "no midair explosion "+k);
                    Check(!view.HasStrategyActor(unit)&&view.StackSize(land,true)==0,"release aircraft "+k);
                }
                if(ship)
                {
                    Check(view.SinkingCount==1&&hull.gameObject.activeInHierarchy&&
                        Quaternion.Angle(hull.rotation,trim)<.1f,"preserve ship "+k);
                    Check(!view.HasStrategyActor(unit)&&view.StackSize(water)==0,"vacate tile "+k);
                }
                Frame(.31f);
                if(k==Kind.Tank||k==Kind.Frigate)yield return Capture(k+"-burst");
                var position=hull?hull.position:Vector3.zero;
                Frame(0);
                Check(view.FragmentCount==count&&(!hull||hull.position==position),"pause "+k);
                Frame(.51f);
                if(k==Kind.Tank||k==Kind.Frigate)yield return Capture(k+"-landing");
                if(k==Kind.Tank)Check(view.GroundContact,"bounce");
                if(k==Kind.Frigate)Check(view.WaterContact,"splash");
                if(air)
                {
                    Frame(.38f);
                    Check(view.Falling&&hull.position.y<position.y&&Quaternion.Angle(trim,hull.rotation)>15&&
                        view.ImpactCount==0&&view.FragmentCount==0&&impacts==before,"spiral "+k);
                    view.FrameDestruction(hull.position+Vector3.up*.21f);
                    Frame(0);
                    yield return Capture(k+"-fall");
                    for(int j=0;j<72&&view.Falling;j++)Frame(1f/30);
                    Check(!view.Falling&&view.FragmentCount>=14&&impacts==before+1&&
                        view.ImpactAtSurface(m,false),"land impact "+k);
                    view.FrameDestruction(hull.position+Vector3.up*.32f);
                    Frame(.21f);
                    yield return Capture(k+"-burst");
                    Frame(2.5f);
                    Check(!view.CrashInProgress&&impacts==before+1,"single impact "+k);
                    Debug.Log("CRASH_PASS "+k);
                }
                else Frame(2);
                int grounded=view.WreckCount;
                if(UnitModel.IsCannon(k))view.VerifyArmorWreck(p,true);
                Check(grounded==view.FragmentCount&&grounded<=3,"only landed wrecks "+k);
                if(k==Kind.Tank||k==Kind.Repair||k==Kind.Heli)
                    Check(grounded>0,"lasting wreck "+k);
                if(ship)
                {
                    Check(grounded==0&&view.SinkingCount==1,"burning hull "+k);
                    if(k==Kind.Frigate)yield return Capture("Frigate-burning");
                    // The last pulse must still have a visible, listing ship.
                    Frame(Rules.BlastFor(k).FireSeconds-3.32f);
                    Check(Quaternion.Angle(hull.rotation,trim)>15&&hull.position.y<p.y-.08f,"listing "+k);
                    view.VerifySinking(k);
                    if(k==Kind.Frigate)yield return Capture("Frigate-listing");
                    Frame(1.25f);
                    if(k==Kind.Frigate)yield return Capture("Frigate-submerging");
                    Frame(1.95f);
                    Check(hull.position.y<p.y-.65f,"submerged "+k);
                    if(k==Kind.Frigate)yield return Capture("Frigate-ripples");
                    Frame(1);
                    Check(view.SinkingCount==0&&!hull.gameObject.activeInHierarchy,"sunk "+k);
                    Check(view.FloatingFields==1,"floating debris "+k);
                    Debug.Log("SINK_PASS "+k);
                }
                if(!machine)Check(grounded==0,"personnel");
                if(k==Kind.Infantry)view.VerifyFall(false,3,true);
                if(k==Kind.Tank)
                {
                    yield return Capture("Tank-burning");
                    Frame(0);
                    Check(view.WreckCount==grounded,"paused wreckage");
                    Frame(7.25f);
                    yield return Capture("Tank-smoke");
                    Frame(3.33f);
                    Check(view.WreckCount==grounded,"cooling wreck");
                    yield return Capture("Tank-cooled");
                }
                if(k==Kind.Heli)
                {
                    view.FrameDestruction(land.center+Vector3.up*.65f);
                    Frame(0);
                    yield return Capture("Heli-burning");
                }
                Frame(13);
                if(k==Kind.Infantry)Check(view.FallenCount==0,"infantry cleanup");
                Check(view.FloatingFields==0,"floating debris expired "+k);
                Check(view.FragmentCount==0,"expired "+k);
                Debug.Log("DEBRIS "+k+" pieces="+count+" grounded="+grounded);
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-filmSinking")>=0)
            {
                var ship=m.TestVehicle(Kind.Frigate,1,water);
                view.FrameDestruction(water.center+Vector3.up*.65f);
                yield return FilmSequence("sinking",36+Mathf.CeilToInt((Rules.BlastFor(Kind.Frigate).FireSeconds+4)*30),frame=>
                {
                    if(frame==36)m.TestLethalHit(ship);
                    Frame(1f/30);
                });
                Check(view.SinkingCount==0,"film complete");
            }
            var offshore=m.TestVehicle(Kind.Heli,1,water);
            view.FrameDestruction(water.center+Vector3.up*.95f);
            Frame(.02f);
            m.TestLethalHit(offshore);
            Frame(.02f);
            Frame(1.2f);
            Check(view.Falling&&view.ImpactCount==0,"offshore descent");
            for(int j=0;j<72&&view.Falling;j++)Frame(1f/30);
            Check(view.ImpactAtSurface(m,true),"sea impact");
            Frame(.25f);
            yield return Capture("Heli-splash");
            Frame(16);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-filmCrash")>=0)
            {
                foreach(var type in new[]{Kind.Fighter,Kind.Heli})
                {
                    var plane=m.TestVehicle(type,1,type==Kind.Fighter?land:water);
                    Frame(0);
                    var body=view.TestHull(plane);
                    var center=body.position;
                    yield return FilmSequence(type+"-crash",180,frame=>
                    {
                        if(frame==24)m.TestLethalHit(plane);
                        if(body)center=Vector3.Lerp(center,body.position,.15f);
                        view.FrameDestruction(center+Vector3.up*.27f,type==Kind.Fighter?2.58f:2.07f);
                        Frame(1f/30);
                    });
                    Frame(16);
                }
            }
            var removed=m.TestVehicle(Kind.Frigate,1,water);
            Frame(.01f);
            removed.hp=0;
            m.Units.Remove(removed);
            Frame(.01f);
            Check(view.FragmentCount==0&&view.SinkingCount==0,"disband");
            // Sustained losses must not crowd new explosions out of the shared pool.
            int peak=0;
            for(int wave=0;wave<12;wave++)
            {
                var vehicles=new StrategyUnit[6];
                for(int i=0;i<vehicles.Length;i++)
                    vehicles[i]=m.TestVehicle(Kind.Tank,1,m.Tile(5+i,9));
                Frame(.02f);
                foreach(var vehicle in vehicles)m.TestLethalHit(vehicle);
                Frame(.02f);
                peak=Math.Max(peak,view.FragmentCount);
                Check(view.FragmentCount<=160&&view.FragmentCount>view.WreckCount,"fresh burst "+wave);
                Frame(1.35f);
            }
            Frame(16);
            Check(view.FragmentCount==0,"pool cleanup");
            Debug.Log("DEBRIS 72 tank losses, peak="+peak);
            // Run a live campaign clock across a helicopter impact, including
            // a frame spanning the last two ticks and a pause just before it.
            m.ResetTestEffects(); // Earlier captures advanced only the presentation clock.
            m.TurretsEnabled=false;
            var friendly=m.TestVehicle(Kind.Tank,1,land);
            var hostile=m.TestVehicle(Kind.Tank,2,m.Tile(7,9));
            friendly.fireMode=hostile.fireMode=FireMode.Hold;
            var aircraft=m.TestVehicle(Kind.Heli,2,land);
            int sounds=impacts;
            view.FrameDestruction(land.center+Vector3.up*.52f,2.54f);
            Frame(.01f);
            m.TestLethalHit(aircraft);
            Frame(0);
            for(int i=0;i<Rules.CrashTicks(Kind.Heli)-2;i++){m.Tick();Frame(1f/Battle.Hz);}
            Frame(0);
            Check(view.Falling&&impacts==sounds&&friendly.hp==300&&hostile.hp==300,"pre-impact HP");
            m.Tick();m.Tick();Frame(2f/Battle.Hz);
            Check(!view.Falling&&impacts==sounds+1&&friendly.hp==274&&hostile.hp==287,"same frame explosion and HP");
            Frame(.18f);
            yield return Capture("Crash-damage");
            Debug.Log("CAMPAIGN_CRASH_PASS ally=274 enemy=287");
            // Use the same map for a lethal chain across
            // three hexes. Both sides can cause secondary damage.
            Frame(16);
            m.Units.Clear();
            foreach(bool naval in new[]{false,true})
            {
                m.ResetTestEffects();
                var tile=naval?water:land;
                var kind=naval?Kind.Frigate:Kind.Tank;
                var source=m.TestVehicle(kind,1,tile);
                var ally=m.TestVehicle(kind,1,tile);
                var next=m.TestVehicle(kind,2,m.Tile(tile.col+1,tile.row));
                var last=m.TestVehicle(kind,1,m.Tile(tile.col+2,tile.row));
                var edge=m.TestVehicle(kind,2,m.Tile(tile.col+3,tile.row));
                var far=m.TestVehicle(kind,1,m.Tile(tile.col+6,tile.row));
                var air=m.TestVehicle(Kind.Heli,2,tile);
                int hp=ally.hp;
                int centerLoss=naval?40+20+8:24+12+3;
                int edgeLoss=naval?3+8+20:3+12;
                next.hp=last.hp=12;
                view.FrameDestruction(next.tile.center+Vector3.up*.42f,3.05f);
                Frame(.02f);
                m.TestLethalHit(source);
                Check(next.hp==0&&last.hp==0&&ally.hp==hp-centerLoss&&edge.hp==hp-edgeLoss&&
                    far.hp==hp&&air.hp==air.Spec.hp,"surface chain "+kind);
                Frame(.01f);
                Frame(.24f);
                yield return Capture(kind+"-chain");
                Frame(16);
                Check(ally.hp==hp-centerLoss&&edge.hp==hp-edgeLoss,"no fire while simulation paused");
                // Explicitly reissue hold after the blast to measure every pulse in place.
                Check(ally.fireOrigin!=null&&edge.fireOrigin!=null&&far.fireOrigin==null&&air.fireOrigin==null,
                    "only stationary surface survivors in range evacuate");
                foreach(var unit in m.Units){m.HoldPosition(unit);unit.fireMode=FireMode.Hold;}
                int pulses=naval?13:8;
                int centerBurn=naval?8+4+2:5+2+1;
                int edgeBurn=naval?1+2+4:1+2;
                for(int t=1;t<=(pulses+2)*Battle.Hz;t++)
                {
                    m.Tick();
                    int count=Math.Min(pulses,t/Battle.Hz);
                    Check(ally.hp==hp-centerLoss-centerBurn*count&&edge.hp==hp-edgeLoss-edgeBurn*count&&
                        far.hp==hp&&air.hp==air.Spec.hp,"wreck fire duration "+kind+" tick "+t);
                }
                Debug.Log("WRECK_FIRE_PASS "+kind+" pulses="+pulses);
                Debug.Log("MACHINE_BLAST_PASS "+kind+" ally="+ally.hp+" enemy="+edge.hp);
                m.Units.Clear();
            }
            var host=StrategyMatch.CreateSurvival(4,1,0);
            m=StrategyMatch.CreateSurvival(4,1,0);
            view.StartStrategy(m);
            void Snapshot()
            {
                using var stream=new MemoryStream();
                host.WriteWorld(new BinaryWriter(stream),1);
                stream.Position=0;
                m.ReadWorld(new BinaryReader(stream));
                Frame(.1f);
            }
            var enemy=host.TestVehicle(Kind.Tank,3,host.Tile(6,4));
            Snapshot();
            Check(view.VisibleArmy==1,"remote sight");
            enemy.tile=host.Tile(38,20);
            host.RefreshVision();
            Snapshot();
            Check(view.VisibleArmy==0&&view.FragmentCount==0,"lost contact");
            enemy.tile=host.Tile(6,4);
            host.RefreshVision();
            Snapshot();
            host.TestLethalHit(enemy);
            Snapshot();
            Check(view.FragmentCount>0,"remote destruction");
            Frame(3);
            Check(view.WreckCount>0,"remote wreck");
            var vessel=host.TestVehicle(Kind.Escort,2,host.Tile(5,2));
            Snapshot();
            Check(view.VisibleArmy==1,"remote ship");
            host.TestLethalHit(vessel);
            Snapshot();
            Frame(3);
            Check(view.SinkingCount==1&&view.VisibleArmy==0,"remote shipwreck");
            var remote=host.TestVehicle(Kind.Heli,3,host.Tile(6,4));
            Snapshot();
            host.TestLethalHit(remote);
            Snapshot();
            Frame(.7f);
            Check(view.Falling&&view.VisibleArmy==0,"remote crash");
            view.EndStrategy();
            Check(view.FragmentCount==0&&view.SinkingCount==0&&view.FloatingFields==0&&!view.CrashInProgress,"reset");
            Debug.Log("DEBRIS remote visibility, destruction and cleanup passed");

            view.Enter(1);
            view.CameraStep(.016f,ui,true,false,true);
            var battle=new Battle(1,new[]{new Troop{id=77,x=6,y=3,kind=Kind.Tank}});
            view.Fight(battle,null,sound,0,0,0);
            var tank=battle.Units.Find(u=>u.id==77);
            battle.Impacts.Add(new Impact{target=tank,pos=tank.pos,damage=1});
            view.AfterTick(battle);
            Check(view.FragmentCount==0,"nonlethal hit");
            battle.Impacts.Clear();
            battle.Impacts.Add(new Impact{target=tank,pos=tank.pos,damage=tank.hp,kill=true});
            tank.hp=0;
            view.AfterTick(battle);
            view.Fight(battle,null,sound,0,0,.31f);
            Check(view.FragmentCount>0,"stage loss");
            view.Fight(battle,null,sound,0,0,3);
            Check(view.WreckCount>0,"stage wreck");
            view.Fight(battle,null,sound,0,0,16);
            Check(view.FragmentCount==0,"stage cleanup");
            view.Enter(6);
            view.CameraStep(.016f,ui,true,false,true);
            var seaBattle=new Battle(6,new[]{new Troop{id=78,x=4,y=0,kind=Kind.Frigate}});
            view.Fight(seaBattle,null,sound,0,0,0);
            var frigate=seaBattle.Units.Find(u=>u.id==78);
            seaBattle.Impacts.Add(new Impact{target=frigate,pos=frigate.pos,damage=frigate.hp,kill=true});
            frigate.hp=0;
            view.AfterTick(seaBattle);
            view.Fight(seaBattle,null,sound,0,0,4);
            Check(view.SinkingCount==1,"stage shipwreck");
            view.Fight(seaBattle,null,sound,0,0,13);
            Check(view.SinkingCount==1,"stage hull present on final pulse");
            view.Fight(seaBattle,null,sound,0,0,18);
            Check(view.SinkingCount==0,"stage ship cleanup");
            var jetBattle=new Battle(6,new[]{new Troop{id=79,x=5,y=3,kind=Kind.Fighter}});
            view.Fight(jetBattle,null,sound,0,0,0);
            var jet=jetBattle.Units.Find(u=>u.id==79);
            jetBattle.Impacts.Add(new Impact{target=jet,pos=jet.pos,damage=jet.hp,kill=true});
            jet.hp=0;
            view.AfterTick(jetBattle);
            view.Fight(jetBattle,null,sound,0,0,.71f);
            Check(view.Falling&&view.FragmentCount==0,"stage descent");
            view.Fight(jetBattle,null,sound,0,0,2.7f);
            Check(!view.Falling&&view.FragmentCount>0,"stage crash");
            view.Fight(jetBattle,null,sound,0,0,19);
            Check(!view.CrashInProgress&&view.FragmentCount==0,"stage cleanup");
            Debug.Log("DEBRIS stage hits passed");
            foreach(var type in new[]{Kind.Tank,Kind.Frigate,Kind.Infantry,Kind.Medic})
            {
                var b=new Battle(6,new Troop[0]);
                b.Units.Clear();
                int row=Rules.Sea(type)?0:4;
                FighterUnit Add(int id,Kind kind,int col)
                {
                    var u=new FighterUnit(id,kind,1,StageHex.Center(col,row),true,6){readyTick=1000};
                    b.Units.Add(u);
                    return u;
                }
                var vehicle=row==0?Kind.Frigate:Kind.Tank;
                var main=Add(500,type,6);
                var ally=Add(501,vehicle,6);
                var shooter=Add(-501,vehicle,7);
                var distantVehicle=Add(502,vehicle,8);
                var air=Add(503,Kind.Heli,6);
                main.hp=1;
                // Two lethal shells arriving together must only detonate the victim once.
                for(int i=0;i<2;i++)
                    b.Shots.Add(new Shot{source=shooter,target=main,pos=main.pos,origin=shooter.pos});
                b.Tick();
                var (center,adjacent,second)=type switch
                {
                    Kind.Tank=>(24,12,3),Kind.Frigate=>(40,20,8),_=>(0,0,0)
                };
                Check(!main.alive&&ally.hp==ally.maxHp-center&&shooter.hp==shooter.maxHp-adjacent
                    &&distantVehicle.hp==distantVehicle.maxHp-second&&air.hp==air.maxHp,"stage machine blast "+type);
                Check(main.damageDealt==adjacent,"no friendly credit "+type);
                for(int n=0;n<Battle.Hz;n++)b.Tick();
                int Pulse(FighterUnit target)
                {
                    int d=(int)StageHex.Distance(StageHex.Center(target.Location),main.pos);
                    return type switch
                    {
                        Kind.Tank=>d switch {0=>5,1=>2,2=>1,_=>0},
                        Kind.Frigate=>d switch {0=>8,1=>4,2=>2,3=>1,_=>0},
                        _=>0
                    };
                }
                int burn=Pulse(ally),nearBurn=Pulse(shooter),outerBurn=Pulse(distantVehicle);
                Check((ally.pos!=ally.start)==(center>0)&&(shooter.pos!=shooter.start)==(center>0)&&
                    air.pos==air.start,"stage evacuation "+type);
                Check(ally.hp==ally.maxHp-center-burn&&shooter.hp==shooter.maxHp-adjacent-nearBurn&&
                    distantVehicle.hp==distantVehicle.maxHp-second-outerBurn&&air.hp==air.maxHp,"stage fire "+type);
                Check(main.damageDealt==adjacent+nearBurn,"stage fire credit "+type);
                Debug.Log("STAGE_BLAST_PASS "+type);
            }
            foreach(var type in new[]{Kind.Heli,Kind.Fighter,Kind.Drone})
            {
                var b=new Battle(6,new Troop[0]);
                b.Units.Clear();
                int row=type==Kind.Heli?0:4;
                var vehicle=row==0?Kind.Frigate:Kind.Tank;
                FighterUnit Add(int id,Kind kind,int col)
                {
                    var u=new FighterUnit(id,kind,1,StageHex.Center(col,row),true,6){readyTick=1000};
                    b.Units.Add(u);
                    return u;
                }
                var plane=Add(type==Kind.Drone?-500:500,type,type==Kind.Fighter?5:6);
                var a=Add(501,vehicle,6);
                var e=Add(-501,vehicle,7);
                var far=Add(502,vehicle,8);
                var high=Add(503,Kind.Heli,6);
                plane.pending=plane.hp;
                b.Tick();
                for(int n=1;n<Rules.CrashTicks(type);n++)b.Tick();
                Check(a.hp==a.maxHp&&e.hp==e.maxHp,"stage descent without damage");
                b.Tick();
                var (center,adjacent,second)=type switch
                {
                    Kind.Heli=>(26,13,4),Kind.Fighter=>(34,17,7),_=>(10,5,0)
                };
                Check(a.hp==a.maxHp-center&&e.hp==e.maxHp-adjacent&&far.hp==far.maxHp-second&&high.hp==high.maxHp,
                    "stage impact radius "+type);
                Check(plane.damageDealt==(plane.enemy?center+second:adjacent),"stage enemy damage credit");
                b.Tick();
                Check(a.hp==a.maxHp-center&&e.hp==e.maxHp-adjacent,"stage single impact");
                for(int n=1;n<Battle.Hz;n++)b.Tick();
                int Pulse(FighterUnit target)
                {
                    int d=(int)StageHex.Distance(StageHex.Center(target.Location),a.start);
                    return type switch
                    {
                        Kind.Fighter=>d switch {0=>7,1=>3,2=>1,_=>0},
                        Kind.Drone=>d switch {0=>2,1=>1,_=>0},
                        _=>0
                    };
                }
                int burn=Pulse(a),nearBurn=Pulse(e),outerBurn=Pulse(far);
                Check((a.pos!=a.start)==(row!=0)&&(e.pos!=e.start)==(row!=0),"land crash evacuation only "+type);
                Check(a.hp==a.maxHp-center-burn&&e.hp==e.maxHp-adjacent-nearBurn&&
                    far.hp==far.maxHp-second-outerBurn&&high.hp==high.maxHp,"stage crash fire "+type);
                Debug.Log("CRASH_DAMAGE_PASS "+type);
            }
        }
    }
}
