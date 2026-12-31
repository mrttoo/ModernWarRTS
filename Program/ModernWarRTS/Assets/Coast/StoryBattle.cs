using System;
using System.Collections.Generic;
using System.IO;

namespace Coast
{
    // Offline-only snapshot. Network snapshots deliberately omit hidden units and orders.
    internal sealed partial class StrategyMatch
    {
        const int LegacyBattleFormat=0x42554E01,TransferBattleFormat=0x42554E02,GoalBattleFormat=0x42554E03,
            WeatherBattleFormat=0x42554E04,TimedUpgradeFormat=0x42554E05,QueuedUpgradeFormat=0x42554E06,
            StrikeBattleFormat=0x42554E07,AutoUpgradeFormat=0x42554E08,SprintFormat=0x42554E09,
            SingleAutoFormat=0x42554E0A,BattleFormat=0x42554E0B;
        internal byte[] SaveBattle(int chapter)
        {
            using var stream=new MemoryStream();
            using var w=new BinaryWriter(stream);
            int TileId(StrategyTile tile)=>tile?.id??-1;
            int UnitId(StrategyUnit unit)=>unit?.hp>0?unit.id:0;
            // Keep the previous layout for checkpoints with no work in progress.
            int format=Bases.Exists(b=>b.autoProduction.Count>0)?BattleFormat:
                Bases.Exists(b=>b.autoUpgradeMask!=0)?AutoUpgradeFormat:
                Units.Exists(u=>u.strikeUntil>0)?StrikeBattleFormat:
                Bases.Exists(b=>b.queuedUpgrades>0)?QueuedUpgradeFormat:
                Bases.Exists(b=>b.Upgrading)?TimedUpgradeFormat:WeatherBattleFormat;
            w.Write(format);w.Write(chapter);w.Write(mission);w.Write(CampaignLevel);
            w.Write(Ticks);w.Write(serial);w.Write(productionId);w.Write(Kills);w.Write(Losses);
            w.Write((byte)Forecast);w.Write((byte)Lighting);
            for(int i=1;i<=2;i++){w.Write(nextSupport[i]);w.Write(deaths[i]);w.Write(frags[i]);}
            foreach(var t in Tiles){w.Write((int)t.fort);w.Write(t.FortHP);}
            w.Write(Units.Count);
            foreach(var u in Units)w.Write(u.id);
            void Route(List<StrategyTile> route)
            {
                w.Write(route?.Count??0);
                if(route!=null)foreach(var tile in route)w.Write(tile.id);
            }
            foreach(var u in Units)
            {
                w.Write(u.id);w.Write(u.team);w.Write(u.hp);w.Write(u.shots);w.Write((int)u.kind);
                w.Write(TileId(u.tile));w.Write(TileId(u.next));w.Write(TileId(u.goal));w.Write(TileId(u.fireOrigin));
                w.Write(u.retryReturn);w.Write(UnitId(u.focus));w.Write(UnitId(u.target));w.Write(UnitId(u.lastVictim));
                w.Write(UnitId(u.merge));w.Write(u.patrolIndex);w.Write(u.finishPatrolLegOnce);
                w.Write(TileId(u.targetBase?.tile));w.Write(TileId(u.lastBase?.tile));w.Write(u.elapsed);
                w.Write(u.ready);w.Write(u.damageTaken);w.Write(u.lethalTeam);w.Write(u.coveredUntil);
                w.Write(u.repairedUntil);w.Write(u.servicingUnitUntil);w.Write(u.autoSupport);
                w.Write(u.stabilizingPatient);w.Write(u.nextSupportSwitchTick);w.Write(u.baseDuty);
                w.Write(u.returningToBase);w.Write(u.lastShotTick);w.Write(u.ambushTick);w.Write(u.exposedUntil);
                w.Write(TileId(u.ambushPost));w.Write(u.postDeadline);w.Write(u.nextPatrol);w.Write(TileId(u.coverPost));
                w.Write(TileId(u.defendedBase?.tile));w.Write(u.coverUntil);w.Write(u.nextCover);w.Write(u.nextDefense);
                w.Write((int)u.fireMode);w.Write(u.HoldingPosition);w.Write(u.HoldOnArrival);w.Write(u.nextEscortSearch);
                w.Write((int)u.building);w.Write(u.finishBuild);w.Write(u.missed);
                w.Write(u.ambushAfterFire.HasValue?(int)u.ambushAfterFire.Value:-1);
                if(format>=StrikeBattleFormat){w.Write(u.strikeUntil);w.Write((byte)u.pausedBuild);}
                Route(u.patrolRoute);Route(u.patrolMarkers);
                w.Write(u.pending?.Count??0);
                if(u.pending!=null)foreach(var o in u.pending)
                {
                    w.Write(TileId(o.dest));w.Write(UnitId(o.focus));w.Write(o.direct);w.Write(o.attackMove);
                    w.Write(o.patrol);w.Write((int)o.rally);w.Write(TileId(o.waypoint));
                }
            }
            foreach(var b in Bases)
            {
                w.Write(b.team);w.Write(b.gold);w.Write(b.held);w.Write(b.captor);w.Write(b.hitUntil);w.Write(b.built);
                w.Write(b.tier);w.Write(b.HP);w.Write(b.turretTick);w.Write(b.repairedUntil);
                if(format>=TimedUpgradeFormat)w.Write(b.upgradeRemaining);
                if(format>=QueuedUpgradeFormat)w.Write(b.queuedUpgrades);
                if(format>=AutoUpgradeFormat)w.Write((byte)b.autoUpgradeMask);
                if(format>=BattleFormat)b.autoProduction.Write(w,checkpoint:true);
                w.Write(UnitId(b.turretVictim));w.Write(b.turretMissed);
                w.Write(b.rallyWaypoints.Count);
                foreach(var pt in b.rallyWaypoints)
                {
                    w.Write(pt.tile.id);w.Write(pt.attackMove);w.Write(pt.patrol);w.Write(pt.hold);
                }
                w.Write(TileId(b.rallyPoint));w.Write(UnitId(b.rallyUnit));w.Write(b.attackRally);
                w.Write(b.rallyAttackMove);w.Write(b.rallyPatrol);w.Write(b.rallyHold);
                w.Write(b.production.Count);
                foreach(var j in b.production)
                {
                    w.Write(j.id);w.Write((int)j.kind);w.Write(TileId(j.destination));w.Write(UnitId(j.target));w.Write(j.elapsed);
                    w.Write(TileId(j.payer?.tile));
                }
            }
            w.Write(crashes.Count);
            foreach(var c in crashes)
            {
                w.Write(c.id);w.Write(c.team);w.Write(c.tile.id);w.Write(c.tick);w.Write(c.observers);w.Write((int)c.kind);
            }
            w.Write(wreckFires.fires.Count);
            foreach(var f in wreckFires.fires){w.Write(f.source);w.Write(f.cell.id);w.Write((int)f.kind);w.Write(f.start);}
            w.Write((int)Story.Task);w.Write(Story.elapsed);w.Write(UnitId(Story.passenger));
            if(Woods.cells.Count>0||strikes.Count>0)
            {
                w.Write(Woods.cells.Count);
                foreach(int id in Woods.cells){w.Write(id);w.Write(Woods.Start(id));w.Write(Woods.Source(id));}
            }
            if(strikes.Count>0)
            {
                w.Write(strikes.Count);
                foreach(var strike in strikes)WriteStrike(w,strike);
            }
            return stream.ToArray();
        }

        // Only called on a newly created chapter. Reject incomplete data before showing the map.
        internal void RestoreBattle(byte[] bytes,int chapter)
        {
            using var stream=new MemoryStream(bytes);
            using var r=new BinaryReader(stream);
            int Int()=>r.ReadInt32();
            bool Bool()=>r.ReadBoolean();
            void Require(bool ok){if(!ok)throw new InvalidDataException("Invalid story checkpoint");}
            int Count(int max){int count=Int();Require(count>=0&&count<=max);return count;}
            int format=Int();
            Require(!Survival&&Ticks==0&&format>=LegacyBattleFormat&&format<=BattleFormat&&Int()==chapter&&Int()==mission);
            SetCampaignLevel(Int());
            Ticks=Count(int.MaxValue/2);serial=Count(int.MaxValue/2);productionId=Count(int.MaxValue/2);
            Kills=Int();Losses=Int();
            if(format>=WeatherBattleFormat)
            {
                Forecast=(WeatherMode)r.ReadByte();Lighting=(Daylight)r.ReadByte();
                Require(Forecast<=WeatherMode.Fog&&Lighting<=Daylight.Night);
            }
            UpdateConditions();
            for(int i=1;i<=2;i++){nextSupport[i]=Int();deaths[i]=Int();frags[i]=Int();}
            foreach(var t in Tiles)
            {
                var type=(Fortification)Int();int hp=Int();
                Require(Enum.IsDefined(typeof(Fortification),type));
                t.SetFort(type,hp);
            }
            Units.Clear();
            var byId=new Dictionary<int,StrategyUnit>();
            for(int k=Count(1024);k>0;k--)
            {
                int id=Int();Require(id>0&&id<=serial);
                var u=new StrategyUnit{id=id,conditions=Conditions};byId.Add(id,u);Units.Add(u);
            }
            StrategyUnit UnitRef(){int id=Int();return id==0?null:byId[id];}
            StrategyTile TileRef(){int id=Int();return id==-1?null:Tiles[id];}
            List<StrategyTile> Route()
            {
                int n=Count(StrategyUnit.QueueLimit+2);
                if(n==0)return null;
                var route=new List<StrategyTile>();
                while(n-->0)route.Add(TileRef()??throw new InvalidDataException());
                return route;
            }
            foreach(var u in Units)
            {
                u.id=Int();u.team=Int();u.hp=Int();u.shots=Int();u.kind=(Kind)Int();u.tile=TileRef();u.next=TileRef();
                u.goal=TileRef();u.fireOrigin=TileRef();u.retryReturn=Int();u.focus=UnitRef();u.target=UnitRef();
                u.lastVictim=UnitRef();u.merge=UnitRef();u.patrolIndex=Int();u.finishPatrolLegOnce=Bool();
                u.targetBase=TileRef()?.site;u.lastBase=TileRef()?.site;u.elapsed=Int();u.ready=Int();
                if(u.next!=null&&format<WeatherBattleFormat)
                    u.elapsed=Rules.Round((double)u.elapsed*u.Duration/Rules.Round(u.BaseTravelTicks(u.next)/Rules.MovementScale));
                u.damageTaken=Int();u.lethalTeam=Int();u.coveredUntil=Int();u.repairedUntil=Int();
                u.servicingUnitUntil=Int();u.autoSupport=Bool();u.stabilizingPatient=Bool();
                u.nextSupportSwitchTick=Int();u.baseDuty=Bool();u.returningToBase=Bool();u.lastShotTick=Int();
                u.ambushTick=Int();u.exposedUntil=Int();u.ambushPost=TileRef();u.postDeadline=Int();u.nextPatrol=Int();
                u.coverPost=TileRef();u.defendedBase=TileRef()?.site;u.coverUntil=Int();u.nextCover=Int();
                u.nextDefense=Int();u.fireMode=(FireMode)Int();u.HoldingPosition=Bool();u.HoldOnArrival=Bool();
                u.nextEscortSearch=Int();u.building=(Fortification)Int();u.finishBuild=Int();u.missed=Bool();
                Require(u==byId[u.id]&&u.team is 1 or 2&&u.tile!=null&&u.hp>0&&Rules.Deployable(u.kind));
                int fire=Int();u.ambushAfterFire=fire<0?null:(FireMode)fire;
                if(format>=StrikeBattleFormat)
                {
                    u.strikeUntil=Count(Ticks+MissileStrike.Flight(true)*Battle.Hz);
                    u.pausedBuild=(Fortification)r.ReadByte();
                    // Aircraft can already be leaving a predicted plume before impact.
                    Require(u.strikeUntil==0||u.fireOrigin!=null);
                    Require(u.pausedBuild==Fortification.None||u.strikeUntil>0&&u.kind==Kind.Infantry&&
                        (u.pausedBuild is Fortification.Trench or Fortification.Bunker)&&
                        u.finishBuild>0&&u.finishBuild<=BuildTicks(u.pausedBuild));
                }
                if(format==SprintFormat)Count(Ticks+30*Battle.Hz); // Discard the old sprint timer.
                u.patrolRoute=Route();u.patrolMarkers=Route();
                if(u.patrolRoute!=null)Require(u.patrolIndex>=0&&u.patrolIndex<u.patrolRoute.Count);
                if(u.patrolMarkers!=null)Require(u.patrolRoute?.Count==u.patrolMarkers.Count);
                for(int k=Count(StrategyUnit.QueueLimit);k>0;k--)
                    u.Enqueue(TileRef(),UnitRef(),Bool(),Bool(),Bool(),(RallyStep)Int(),TileRef());
            }
            foreach(var b in Bases)
            {
                b.team=Int();b.gold=Int();b.held=Int();b.captor=Int();b.hitUntil=Int();b.built=Int();b.tier=Int();
                b.HP=Int();b.turretTick=Int();b.repairedUntil=Int();
                Require(b.team>=0&&b.team<=2&&b.tier>=1&&b.tier<=StrategyBase.MaxTier);
                b.upgradeRemaining=format>=TimedUpgradeFormat?Count(b.team==0?0:b.UpgradeTicks):0;
                b.queuedUpgrades=format>=QueuedUpgradeFormat?Count(b.Upgrading?StrategyBase.MaxTier-b.tier-1:0):0;
                // Checkpoints before v8 cannot distinguish player-ordered construction.
                b.autoUpgradeMask=format>=AutoUpgradeFormat?r.ReadByte():0;
                Require((b.autoUpgradeMask&~b.PendingUpgradeMask)==0);
                if(format>=BattleFormat)b.autoProduction.Read(r,b.port);
                else if(format==SingleAutoFormat)
                {
                    var repeat=(Kind)r.ReadByte();
                    Require(repeat==Kind.Count||Rules.Deployable(repeat)&&(!Rules.Sea(repeat)||b.port));
                    if(repeat!=Kind.Count)b.autoProduction.Set(repeat,true);
                }
                Require(b.team>0||b.autoProduction.Count==0);
                b.turretVictim=UnitRef();b.turretMissed=Bool();
                for(int k=Count(StrategyUnit.QueueLimit);k>0;k--)
                    b.rallyWaypoints.Add((TileRef()??throw new InvalidDataException(),Bool(),Bool(),Bool()));
                b.SetRally(TileRef(),UnitRef(),Bool(),true,Bool(),Bool(),Bool());
                for(int k=Count(ProductionOrder.Limit);k>0;k--)
                {
                    var order=new ProductionOrder(Int(),(Kind)Int(),TileRef(),UnitRef()){elapsed=Int()};
                    Require(Rules.Deployable(order.kind)&&order.elapsed>=0&&order.elapsed<=order.Duration);
                    order.SetPayer(format==LegacyBattleFormat?b:TileRef()?.site);
                    b.production.Add(order);
                }
            }
            for(int k=Count(1024);k>0;k--)
                crashes.Add((Int(),Int(),Tiles[Int()],Int(),Int(),(Kind)Int()));
            for(int k=Count(2048);k>0;k--)
            {
                int team=Int();var tile=Tiles[Int()];var kind=(Kind)Int();
                Require(wreckFires.Ignite(team,tile,kind,tile.terrain==GroundType.Water,Int()));
            }
            if(format>=GoalBattleFormat)
            {
                Require(Int()==(int)Story.Task);
                Story.elapsed=Count(Math.Max(0,Story.required-1));
                Story.passenger=UnitRef();
                var u=Story.passenger;
                if(Story.Escorting)Require(u!=null&&u.team==1&&u.kind==(Story.Naval?Kind.Frigate:Kind.Repair));
                else Require(u==null||Story.Rescuing&&Story.CanBoard(u));
                if(stream.Position<stream.Length)
                    for(int k=Count(Tiles.Length);k>0;k--)
                    {
                        int id=Int(),start=Int(),team=Int();
                        Require((uint)id<Tiles.Length&&Tiles[id].terrain==GroundType.Forest&&team is 1 or 2&&
                            start>=0&&start<=Ticks+ForestFires<int>.Spread+10&&Ticks-start<ForestFires<int>.Recovery&&
                            Woods.Start(id)<0);
                        Woods.Ignite(id,start,team);
                        Tiles[id].Scorched=Woods.Charred(id,Ticks);
                    }
                if(stream.Position<stream.Length)
                    for(int k=Count(PlayerCount);k>0;k--)ReadStrike(r);
            }
            else if(Story.Escorting)SpawnConvoy();
            Require(stream.Position==stream.Length);
            RefreshVision();
        }
    }
}
