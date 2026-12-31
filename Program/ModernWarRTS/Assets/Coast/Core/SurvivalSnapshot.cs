using System;
using System.Collections.Generic;
using System.IO;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        // The map is deterministic and constructed once. Only the public ownership
        // board, the recipient's fog and visible contacts cross the network.
        const int CoverRecord=int.MinValue+1,DurableCoverRecord=int.MinValue+3;
        const int ForestRecord=int.MinValue+4,StrikeRecord=int.MinValue+5;
        const int UpgradeRecord=int.MinValue+6,EmergencyRecord=int.MinValue+7;
        internal void WriteWorld(BinaryWriter w,int team,bool showCrashes=true,bool showFires=false,bool showFortHP=true,bool showForest=true,bool showUpgrades=true,bool showAutoUpgrades=true)
        {
            w.Write(Ticks);
            w.Write(Finished);
            w.Write((byte)Winner);
            for(int i=1;i<=PlayerCount;i++)
            {
                w.Write(deaths[i]);
                w.Write(frags[i]);
                w.Write(knockedOutAt[i]);
            }
            foreach(var b in Bases)
            {
                bool known=Visible(b.tile,team);
                w.Write((byte)b.team);
                // Preserve the single-kind layout for older peers. Only the owner
                // can request a rotation and receive the extended list.
                int repeat=b.autoProduction.Next is Kind kind?
                    b.autoProduction.Paused||b.autoProduction.Count>1||b.autoProduction.Quantity(kind)>1?31:(int)kind+1:0;
                w.Write((byte)(team==b.team?b.production.Count|(repeat<<3):0));
                if(team==b.team&&repeat==31)b.autoProduction.Write(w);
                if(team==b.team)foreach(var job in b.production)
                {
                    w.Write(job.id);
                    w.Write((byte)job.kind);
                    w.Write((ushort)job.elapsed);
                    w.Write((byte)(job.payer==null?0:Bases.IndexOf(job.payer)+1));
                }
                w.Write((ushort)(known?b.gold:b.team==0?0:1));
                w.Write((byte)(known?b.held:0));
                w.Write((byte)(known?b.captor:0));
                w.Write(known?b.hitUntil:0);
                if(TiersEnabled)w.Write((byte)(known?b.tier:1));
                if(BaseHealthEnabled)w.Write((ushort)(known?b.HP:b.team==0?0:1));
                if(TurretsEnabled)
                {
                    // Reveal a tracer only while both ends are in this team's vision.
                    var victim=b.turretVictim;
                    bool fired=known&&victim!=null&&b.turretTick>=Ticks-2&&LocationVisible(victim,team);
                    w.Write(fired?victim.id:0);
                    if(fired){w.Write(b.turretTick);w.Write(b.turretMissed);}
                }
            }
            int visible=0;
            foreach(var u in Units)if(Spotted(u,team))visible++;
            w.Write(visible);
            int Contact(StrategyUnit u)=>Spotted(u,team)?u.id:0;
            short Site(StrategyBase b)=>b!=null&&Visible(b.tile,team)?(short)b.tile.id:(short)-1;
            foreach(var u in Units)
            {
                if(!Spotted(u,team))continue;
                bool own=u.team==team;
                w.Write(u.id);
                w.Write((byte)u.team);
                w.Write((byte)u.kind);
                w.Write((ushort)u.hp);
                w.Write((short)u.tile.id);
                w.Write((short)(u.next?.id??-1));
                // Earlier clients reject hop times above the old duration. In mixed rooms
                // encode the same fractional progress in the original tick units.
                int elapsed=u.elapsed;
                if(!MedicsEnabled&&u.next!=null)elapsed=u.elapsed*u.BaseTravelTicks(u.next)/u.Duration;
                w.Write((ushort)elapsed);
                w.Write((short)(own?u.goal?.id??-1:-1));
                w.Write(own?Contact(u.focus):0);
                w.Write(own?Contact(u.merge):0);
                w.Write(Contact(u.target));
                w.Write(Contact(u.lastVictim));
                w.Write(Site(u.targetBase));
                w.Write(Site(u.lastBase));
                // The owner can independently toggle ceasefire while holding position.
                w.Write((byte)(own?(int)u.fireMode|(u.HoldingPosition?128:0)|(u.HoldOnArrival?64:0):(int)FireMode.Auto));
                w.Write(u.shots);
                w.Write(u.lastShotTick);
                w.Write(u.ambushTick);
                w.Write(u.coveredUntil);
                w.Write(u.exposedUntil);
                w.Write(u.missed);
                // Detection of a friendly unit matters when arming ambushes.
                // Flag only which layers are observed, without observer identity.
                var sight=vision[u.Location.id];
                int mask=~(1<<team);
                int flags=((sight.units&mask)!=0?1:0)|((sight.surface&mask)!=0?2:0)|((sight.sky&mask)!=0?4:0);
                if(u.repairedUntil>Ticks)flags|=8;
                if(u.SupportSite is StrategyBase site&&site.team==team)
                {
                    // Bit 6 already identifies assigned units. Clear bit 4 on the return leg.
                    if(!u.returningToBase)flags|=16;
                    if(u.baseDuty)flags|=64;
                    if(u.baseDuty&&u.servicingUnitUntil>Ticks)flags|=128;
                    if(u.kind==Kind.Repair&&site.repairedUntil>Ticks)flags|=32;
                }
                w.Write((byte)(own?flags:0));
            }
            // Optional tail of the world frame. Only the issuing player sees planned routes.
            if(FortificationsEnabled)
            {
                foreach(var tile in Tiles)
                {
                    if(tile.fort==Fortification.None||!Visible(tile,team))continue;
                    bool health=showFortHP&&tile.FortHP>0;
                    w.Write(health?DurableCoverRecord:CoverRecord);
                    w.Write((short)tile.id);
                    w.Write((byte)tile.fort);
                    if(health)w.Write((byte)tile.FortHP);
                }
                foreach(var u in Units)
                {
                    if(u.team!=team||u.building==Fortification.None)continue;
                    w.Write(int.MinValue+2);
                    w.Write(u.id);
                    w.Write((byte)u.building);
                    w.Write(u.finishBuild);
                }
            }
            // The warning and explosion are public. Remaining cooldown is private.
            if(StrikesEnabled)foreach(var strike in strikes)
                if(strike.team==team||Ticks<strike.PublicUntil)
                {
                    w.Write(StrikeRecord);
                    WriteStrike(w,strike);
                }
            // Key zero carries the final hex and impact tick for a witnessed loss.
            // A previous contact can be a hop behind the authoritative position.
            if(showCrashes)
                foreach(var c in crashes)
                    if((c.observers&(1<<team))!=0)
                    {
                        w.Write(0);
                        w.Write(c.id);
                        w.Write((short)c.tile.id);
                        w.Write(c.tick);
                    }
            foreach(var u in Units)
            {
                if(u.team!=team||u.hp<=0||u.QueuedCount==0&&!u.Patrolling)continue;
                w.Write(u.id);
                // The high bit adds a patrol circuit before the ordinary order queue.
                w.Write((byte)(u.QueuedCount|(u.Patrolling?128:0)));
                if(u.Patrolling)
                {
                    w.Write((byte)u.patrolRoute.Count);
                    w.Write((byte)u.patrolIndex);
                    for(int i=0;i<u.patrolRoute.Count;i++)w.Write((short)u.PatrolMarker(i).id);
                }
                if(u.QueuedCount==0)continue;
                foreach(var order in u.pending)
                {
                    // The owner displays the clicked waypoint. The host retains each formation slot.
                    w.Write((short)order.waypoint.id);
                    int focus=Contact(order.focus);
                    w.Write((byte)(order.rally==RallyStep.Hold?4:order.patrol?3:focus!=0?2:order.attackMove?1:0));
                    if(focus!=0)w.Write(focus);
                }
            }
            // Only known hazards are needed to preview the host's route. Do not
            // send the owner's identity, or any hidden enemy loss.
            if(showFires)
                foreach(var fire in wreckFires.fires)
                    if(KnowsFire(team,fire.source,fire.cell))
                    {
                        w.Write(int.MinValue);
                        w.Write((short)fire.cell.id);
                        w.Write((byte)fire.kind);
                        w.Write(fire.start);
                    }
            if(showForest)
                foreach(int id in Woods.cells)
                    if(Woods.Charred(id,Ticks)&&Visible(Tiles[id],team))
                    {
                        w.Write(ForestRecord);
                        w.Write((short)id);
                        w.Write(Woods.Start(id));
                    }
            // Older clients still receive the finished tier in the ordinary base state.
            if(showUpgrades)
                foreach(var b in Bases)
                    if(b.team==team&&b.Upgrading)
                    {
                        w.Write(UpgradeRecord);
                        w.Write((short)b.tile.id);
                        // Keep the old timer layout for peers without automatic refund previews.
                        // Bits 0..10 are ticks (max 240), 11..13 automatic steps, 14..15 queue length.
                        int flags=showAutoUpgrades?b.autoUpgradeMask<<10:0;
                        w.Write((ushort)(b.upgradeRemaining|flags|(b.queuedUpgrades<<14)));
                    }
            // Negative keys in the owner's optional order stream identify base tiles.
            foreach(var b in Bases)
                if(b.team==team&&b.rallyPoint!=null&&(b.rallyUnit==null||Spotted(b.rallyUnit,team)))
                {
                    w.Write(~b.tile.id);
                    // Only the owner can queue a route. Single targets keep their old encoding.
                    if(b.rallyWaypoints.Count>0)
                    {
                        w.Write((short)-3);
                        w.Write((byte)b.rallyWaypoints.Count);
                        // Attack moves use negative IDs. Patrol IDs occupy the next map-sized range.
                        foreach(var stop in b.rallyWaypoints)w.Write((short)(stop.patrol?Tiles.Length+stop.tile.id:stop.attackMove?~stop.tile.id:stop.tile.id));
                    }
                    // Ordinary tile, visible unit (-1), hostile base (-2), attack move (-4), patrol (-5) or hold (-6).
                    if(b.rallyUnit!=null)
                    {
                        w.Write((short)-1);
                        w.Write(b.rallyUnit.id);
                    }
                    else
                    {
                        if(b.attackRally)w.Write((short)-2);
                        else if(b.rallyAttackMove)w.Write((short)-4);
                        else if(b.rallyPatrol)w.Write((short)-5);
                        else if(b.rallyHold)w.Write((short)-6);
                        w.Write((short)b.rallyPoint.id);
                    }
                }
        }

        readonly Dictionary<int,StrategyUnit> identity=new();
        readonly List<(StrategyUnit unit,int focus,int merge,int target,int victim,byte observed)> references=new();
        readonly List<StrategyBase> changedSites=new();
        readonly List<StrategyBase> upgradedSites=new();
        readonly List<StrategyUnit> gunfire=new();
        readonly List<(StrategyBase site,int target)> turretShots=new();
        static void CheckPacket(bool ok)
        {
            if(!ok)throw new InvalidDataException();
        }
        StrategyTile ReadCell(BinaryReader r,bool optional=true)
        {
            int id=r.ReadInt16();
            if(optional&&id==-1)return null;
            CheckPacket((uint)id<Tiles.Length);
            return Tiles[id];
        }

        internal void ReadWorld(BinaryReader r)
        {
            int ticks=r.ReadInt32();
            CheckPacket(ticks>=Ticks);
            bool advanced=ticks>Ticks;
            Ticks=ticks;
            UpdateConditions();
            Finished=r.ReadBoolean();
            Winner=r.ReadByte();
            CheckPacket(Winner<=PlayerCount);
            Won=Winner==LocalTeam;
            for(int i=1;i<=PlayerCount;i++)
            {
                deaths[i]=r.ReadInt32();
                frags[i]=r.ReadInt32();
                knockedOutAt[i]=r.ReadInt32();
            }
            Kills=frags[LocalTeam];
            int newLosses=deaths[LocalTeam]-Losses;
            Losses=deaths[LocalTeam];
            changedSites.Clear();
            upgradedSites.Clear();
            turretShots.Clear();
            foreach(var b in Bases)b.deposits.Clear();
            foreach(var b in Bases)
            {
                int old=b.team,oldHit=b.hitUntil;
                b.team=r.ReadByte();
                b.production.Clear();
                int packed=r.ReadByte(),orders=packed&7;
                CheckPacket(orders<=ProductionOrder.Limit&&(packed==0||b.team==LocalTeam));
                b.autoProduction.Clear();
                if((packed>>3)==31)b.autoProduction.Read(r,b.port);
                else if(packed>=8)
                {
                    var repeat=(Kind)((packed>>3)-1);
                    CheckPacket(Rules.Deployable(repeat)&&(!Rules.Sea(repeat)||b.port));
                    b.autoProduction.Set(repeat,true);
                }
                for(int j=0;j<orders;j++)
                {
                    var job=new ProductionOrder(r.ReadInt32(),(Kind)r.ReadByte()){elapsed=r.ReadUInt16()};
                    CheckPacket(job.id>0&&Rules.Deployable(job.kind)&&job.elapsed<=job.Duration);
                    int payer=r.ReadByte();
                    CheckPacket(payer<=Bases.Count);
                    if(payer>0)job.SetPayer(Bases[payer-1]);
                    b.production.Add(job);
                }
                b.SetRally(null);
                b.gold=r.ReadUInt16();
                b.held=r.ReadByte();
                b.captor=r.ReadByte();
                b.hitUntil=r.ReadInt32();
                int oldTier=b.tier;
                b.tier=TiersEnabled?r.ReadByte():1;
                b.upgradeRemaining=b.queuedUpgrades=b.autoUpgradeMask=0;
                if(old==LocalTeam&&b.team==LocalTeam&&b.tier>oldTier)upgradedSites.Add(b);
                if(BaseHealthEnabled)
                {
                    b.HP=r.ReadUInt16();
                    CheckPacket(b.HP<=b.MaxHP&&(b.team!=0||b.HP==0));
                }
                b.turretVictim=null;
                b.turretTick=-1;
                if(TurretsEnabled)
                {
                    int victim=r.ReadInt32();
                    if(victim!=0)
                    {
                        b.turretTick=r.ReadInt32();
                        b.turretMissed=r.ReadBoolean();
                        CheckPacket(victim>0&&b.turretTick>0&&b.turretTick<=Ticks&&b.turretTick>=Ticks-2);
                        turretShots.Add((b,victim));
                    }
                }
                CheckPacket(b.tier>=1&&b.tier<=StrategyBase.MaxTier);
                CheckPacket(b.team<=PlayerCount&&b.captor<=PlayerCount&&b.gold<=Bases.Count*b.CapacityAt(StrategyBase.MaxTier)&&b.held<=StrategyBase.Hold);
                if(old!=b.team){b.repairedUntil=0;changedSites.Add(b);}
                else if(b.team==LocalTeam&&b.hitUntil>oldHit)LocalUnderAttack?.Invoke(b.tile);
            }
            foreach(var b in Bases)CheckPacket(b.deposits.Count==0||b.team==LocalTeam);
            int count=r.ReadInt32();
            CheckPacket(count>=0&&count<=5000);
            references.Clear();
            gunfire.Clear();
            identity.Clear();
            foreach(var u in Units)identity.Add(u.id,u);
            Units.Clear();
            int previousId=0;
            for(int i=0;i<count;i++)
            {
                int id=r.ReadInt32(),team=r.ReadByte();
                var kind=(Kind)r.ReadByte();
                CheckPacket(id>previousId&&team>=1&&team<=PlayerCount&&Rules.Deployable(kind));
                previousId=id;
                if(!identity.TryGetValue(id,out var u))u=new StrategyUnit{id=id,kind=kind,team=team};
                else
                {
                    CheckPacket(team==u.team&&kind==u.kind);
                    identity.Remove(id);
                }
                u.conditions=Conditions;
                int oldHp=u.hp,oldCover=u.coveredUntil;
                u.hp=r.ReadUInt16();
                CheckPacket(u.hp>0&&u.hp<=u.Spec.hp);
                u.tile=ReadCell(r,false);
                u.next=ReadCell(r);
                u.elapsed=r.ReadUInt16();
                if(!MedicsEnabled&&u.next!=null)
                    u.elapsed=Rules.Round((double)u.elapsed*u.Duration/u.BaseTravelTicks(u.next));
                CheckPacket(u.next==null||u.elapsed<=u.Duration&&u.tile.Distance(u.next)==1);
                u.goal=ReadCell(r);
                u.pending?.Clear();
                u.patrolRoute?.Clear();
                u.ResetPatrolMarkers();
                int focus=r.ReadInt32(),merge=r.ReadInt32(),target=r.ReadInt32(),victim=r.ReadInt32();
                u.targetBase=ReadCell(r)?.site;
                u.lastBase=ReadCell(r)?.site;
                int fire=r.ReadByte();
                u.fireMode=(FireMode)(fire&63);
                u.HoldOnArrival=(fire&64)!=0;
                u.HoldingPosition=(fire&128)!=0;
                int before=u.shots;
                u.shots=r.ReadInt32();
                u.lastShotTick=r.ReadInt32();
                u.ambushTick=r.ReadInt32();
                u.coveredUntil=r.ReadInt32();
                u.exposedUntil=r.ReadInt32();
                u.missed=r.ReadBoolean();
                byte observed=r.ReadByte();
                references.Add((u,focus,merge,target,victim,observed));
                // A hidden shooter need not be in the snapshot. A completed friendly
                // merge also reduces the donor's HP, without incoming fire.
                if(team==LocalTeam&&advanced&&(u.coveredUntil>oldCover||
                    u.hp<oldHp&&(u.merge==null||merge!=0)))
                    LocalUnderAttack?.Invoke(u.Location);
                if(before!=u.shots&&u.lastShotTick>=Ticks-2)gunfire.Add(u);
                Units.Add(u);
            }
            // Keep references held by the selection and the renderer valid between
            // frames. Lost contacts cease to be selectable immediately.
            foreach(var gone in identity.Values)
            {
                // Disbanding, returning to base and merging do not count as combat losses.
                if(newLosses>0&&gone.team==LocalTeam&&gone.merge==null)
                {
                    LocalUnderAttack?.Invoke(gone.Location);
                    newLosses--;
                }
                gone.hp=0;
            }
            // A lethal hit may refer to a contact from the previous snapshot.
            foreach(var shot in turretShots)
                if(identity.TryGetValue(shot.target,out var lost))shot.site.turretVictim=lost;
            identity.Clear();
            foreach(var u in Units)identity.Add(u.id,u);
            foreach(var shot in turretShots)shot.site.turretVictim??=Contact(shot.target);
            StrategyUnit Contact(int id)=>identity.TryGetValue(id,out var unit)?unit:null;
            crashes.Clear();
            strikes.Clear();
            wreckFires.Clear();
            foreach(var tile in Tiles){tile.SetFort(Fortification.None);tile.Scorched=false;}
            foreach(var u in Units)u.building=Fortification.None;
            while(r.BaseStream.Position<r.BaseStream.Length)
            {
                int key=r.ReadInt32();
                if(key==StrikeRecord){ReadStrike(r);continue;}
                if(key==EmergencyRecord)
                {
                    var runner=Contact(r.ReadInt32());
                    int ready=r.ReadInt32();
                    // Older hosts include a private sprint timer. Consume it without affecting movement.
                    CheckPacket(StrikesEnabled&&runner?.team==LocalTeam&&ready>Ticks&&ready-Ticks<=30*Battle.Hz);
                    continue;
                }
                if(key==UpgradeRecord)
                {
                    var site=ReadCell(r,false).site;
                    int timer=r.ReadUInt16(),left=timer&0x7ff,queued=timer>>14;
                    CheckPacket(TiersEnabled&&site!=null&&site.team==LocalTeam&&!site.Upgrading&&
                        left>0&&left<=site.UpgradeTicks&&site.tier+1+queued<=StrategyBase.MaxTier);
                    site.upgradeRemaining=left;
                    site.queuedUpgrades=queued;
                    site.autoUpgradeMask=(timer>>10)&14;
                    CheckPacket((site.autoUpgradeMask&~site.PendingUpgradeMask)==0);
                    continue;
                }
                if(key==CoverRecord||key==DurableCoverRecord)
                {
                    var tile=ReadCell(r,false);
                    var type=(Fortification)r.ReadByte();
                    CheckPacket(FortificationsEnabled&&tile.Buildable&&tile.fort==Fortification.None&&
                        type is Fortification.Crater or Fortification.Trench or Fortification.Bunker);
                    // Older hosts only send the cover type. Hide the meter in that case.
                    int hp=key==DurableCoverRecord?r.ReadByte():0;
                    tile.SetFort(type,hp);
                    CheckPacket(key==CoverRecord||hp>0&&hp<=tile.FortMaxHP);
                    continue;
                }
                if(key==int.MinValue+2)
                {
                    var builder=Contact(r.ReadInt32());
                    var type=(Fortification)r.ReadByte();
                    int finish=r.ReadInt32();
                    CheckPacket(FortificationsEnabled&&builder?.team==LocalTeam&&builder.kind==Kind.Infantry&&
                        builder.building==Fortification.None&&builder.tile.Buildable&&builder.next==null&&
                        (type is Fortification.Trench or Fortification.Bunker)&&finish>Ticks&&finish-Ticks<=BuildTicks(type));
                    builder.building=type;
                    builder.finishBuild=finish;
                    continue;
                }
                if(key==ForestRecord)
                {
                    var tile=ReadCell(r,false);
                    int start=r.ReadInt32();
                    CheckPacket(tile.terrain==GroundType.Forest&&!tile.Scorched&&start>=0&&
                        start<=Ticks&&Ticks-start<ForestFires<int>.Recovery);
                    Woods.Ignite(tile.id,start,0);
                    tile.Scorched=true;
                    continue;
                }
                if(key==int.MinValue)
                {
                    var tile=ReadCell(r,false);
                    var kind=(Kind)r.ReadByte();
                    int start=r.ReadInt32();
                    var profile=Rules.BlastFor(kind);
                    CheckPacket(start>=0&&start<=Ticks&&Ticks-start<profile.FireSeconds*Battle.Hz);
                    wreckFires.Ignite(LocalTeam,tile,kind,tile.terrain==GroundType.Water,start);
                    continue;
                }
                if(key==0)
                {
                    int id=r.ReadInt32();
                    var tile=ReadCell(r,false);
                    int tick=r.ReadInt32();
                    CheckPacket(id>0&&tick>Ticks&&tick-Ticks<=Rules.CrashTicks(Kind.Fighter));
                    // Clients only draw the descent. HP always comes from the host.
                    crashes.Add((id,0,tile,tick,0,Kind.Count));
                    continue;
                }
                if(key<0)
                {
                    CheckPacket((uint)~key<Tiles.Length);
                    var site=Tiles[~key].site;
                    CheckPacket(site?.team==LocalTeam&&site.rallyPoint==null);
                    int code=r.ReadInt16();
                    if(code==-3)
                    {
                        int stops=r.ReadByte();
                        CheckPacket(stops>0&&stops<StrategyUnit.QueueLimit);
                        for(int i=0;i<stops;i++)
                        {
                            int waypoint=r.ReadInt16();
                            bool patrol=waypoint>=Tiles.Length;
                            int tileId=patrol?waypoint-Tiles.Length:waypoint<0?~waypoint:waypoint;
                            CheckPacket((uint)tileId<Tiles.Length);
                            // Only the host undoes orders. A past hold is displayed as a move until restored.
                            site.rallyWaypoints.Add((Tiles[tileId],waypoint<0,patrol,false));
                        }
                        code=r.ReadInt16();
                    }
                    if(code==-1)
                    {
                        var target=Contact(r.ReadInt32());
                        CheckPacket(target!=null&&target.hp>0);
                        site.SetRally(null,target,target.team!=LocalTeam,append:true);
                    }
                    else if(code==-6)site.SetRally(ReadCell(r,false),append:true,hold:true);
                    else if(code==-5)site.SetRally(ReadCell(r,false),append:true,patrol:true);
                    else if(code==-4)site.SetRally(ReadCell(r,false),append:true,attackMove:true);
                    else if(code==-2)
                    {
                        var point=ReadCell(r,false);
                        CheckPacket(point.site?.team>0&&point.site.team!=LocalTeam);
                        site.SetRally(point,attack:true,append:true);
                    }
                    else
                    {
                        CheckPacket((uint)code<Tiles.Length);
                        site.SetRally(Tiles[code],append:true);
                    }
                    continue;
                }
                var unit=Contact(key);
                int flags=r.ReadByte(),length=flags&127;
                CheckPacket(unit?.team==LocalTeam&&unit.QueuedCount==0&&!unit.Patrolling&&flags>0&&length<=StrategyUnit.QueueLimit);
                if((flags&128)!=0)
                {
                    int points=r.ReadByte();
                    unit.patrolIndex=r.ReadByte();
                    CheckPacket(points>=2&&points<=StrategyUnit.QueueLimit+1&&unit.patrolIndex<points);
                    unit.patrolRoute??=new();
                    for(int i=0;i<points;i++)unit.patrolRoute.Add(ReadCell(r,false));
                    CheckPacket(unit.patrolRoute[unit.patrolIndex]==unit.goal);
                }
                for(int i=0;i<length;i++)
                {
                    var dest=ReadCell(r,false);
                    int mode=r.ReadByte();
                    var focus=mode==2?Contact(r.ReadInt32()):null;
                    CheckPacket(mode<2||mode==2&&focus!=null||mode==3||mode==4);
                    unit.Enqueue(dest,focus,true,mode==1,mode==3,mode==4?RallyStep.Hold:RallyStep.None);
                }
            }
            Array.Clear(vision,0,vision.Length);
            foreach(var b in Bases)if(b.team==LocalTeam)Reveal(b.tile,LocalTeam,BaseSight(b.tier));
            foreach(var u in Units)if(u.team==LocalTeam)Reveal(u.Location,LocalTeam,Sight(u),u.Air);
            foreach(var item in references)
            {
                var u=item.unit;
                u.focus=Contact(item.focus);
                u.merge=Contact(item.merge);
                u.target=Contact(item.target);
                u.lastVictim=Contact(item.victim);
                ref var sight=ref vision[u.Location.id];
                u.repairedUntil=(item.observed&8)!=0?Ticks+1:0;
                u.baseDuty=(item.observed&64)!=0;
                u.returningToBase=u.baseDuty&&(item.observed&16)==0;
                u.servicingUnitUntil=(item.observed&128)!=0?Ticks+1:0;
                u.autoSupport=(item.observed&16)!=0&&!u.baseDuty;
                if((item.observed&32)!=0&&u.RepairSite is StrategyBase site)
                    site.repairedUntil=Ticks+1;
                if((item.observed&1)!=0)sight.units|=1;
                if((item.observed&2)!=0)sight.surface|=1;
                if((item.observed&4)!=0)sight.sky|=1;
            }
            foreach(var b in changedSites)Captured?.Invoke(b);
            foreach(var b in upgradedSites)Upgraded?.Invoke(b);
            foreach(var u in gunfire)Fired?.Invoke(u);
        }
    }
}
