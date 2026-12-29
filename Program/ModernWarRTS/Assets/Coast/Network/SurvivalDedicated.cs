#if SURVIVAL_SERVER
using System;
using System.IO;

namespace Coast
{
    // Each match runs on one server loop. Its transport binds a connection to
    // one seat before handing a command to this instance.
    internal sealed partial class SurvivalLan
    {
        bool dedicatedStarted;

        public static SurvivalLan Dedicated(int players,Action<int,byte[]> send,bool repairs=true,bool medics=true,bool tiers=true,bool economy=true,bool turrets=true,bool tierSight=true,bool baseHealth=true,int crashSeats=0,int fireRouteSeats=0,bool cover=false,int fortHPSeats=0,int forestSeats=0,bool weather=false,bool strikes=false,int upgradeSeats=0,int autoUpgradeSeats=0)
        {
            ArgumentNullException.ThrowIfNull(send);
            var room=new SurvivalLan
            {
                IsHost=true,
                Count=players,
                Match=StrategyMatch.CreateSurvival(players,1,0),
                readyMask=(2<<players)-2
            };
            room.Match.RepairsEnabled=repairs;
            room.Match.FortificationsEnabled=cover&&repairs&&tiers&&economy&&turrets&&tierSight&&baseHealth;
            room.Match.ConfigureWeather(weather&&room.Match.FortificationsEnabled);
            room.Match.StrikesEnabled=strikes&&room.Match.WeatherEnabled;
            room.Match.MedicsEnabled=medics;
            room.tierEconomy=tiers&&economy;
            room.Match.TurretsEnabled=room.tierEconomy&&turrets;
            room.Match.ConfigureTiers(tiers,room.tierEconomy,room.Match.TurretsEnabled&&tierSight,
                room.Match.TurretsEnabled&&tierSight&&baseHealth);
            for(int i=1;i<=players;i++)
            {
                int team=i;
                room.links.Add(new Link(frame=>send(team,frame)){seat=team,ready=true,supportsCrashes=(crashSeats&(1<<team))!=0,
                    supportsFireRoutes=(fireRouteSeats&(1<<team))!=0,supportsFortHP=(fortHPSeats&(1<<team))!=0,
                    supportsForest=(forestSeats&(1<<team))!=0,supportsUpgradeTimers=(upgradeSeats&(1<<team))!=0,
                    supportsAutoUpgrades=(autoUpgradeSeats&(1<<team))!=0});
            }
            return room;
        }

        public void DedicatedStart()
        {
            if(Closed||dedicatedStarted)throw new InvalidOperationException();
            dedicatedStarted=true;
            foreach(var player in links)
                player.Enqueue(Frame(Packet.Seats,w=>
                {
                    w.Write(Protocol);
                    w.Write((byte)player.seat);
                    w.Write((byte)Count);
                    w.Write((byte)(readyMask|(Match.RepairsEnabled?RepairFlag:0)|(Match.MedicsEnabled?MedicFlag:0)|(Match.TiersEnabled?TierFlag:0)));
                    if(tierEconomy)w.Write(true);
                    if(Match.TurretsEnabled)w.Write(true);
                    if(Match.TierSightEnabled)w.Write(true);
                    if(Match.BaseHealthEnabled)w.Write(Match.StrikesEnabled?AutoUpgradeTransferOrders:Match.WeatherEnabled?WeatherRules:Match.FortificationsEnabled?FortificationOrders:Match.BaseDispatchEnabled?CancelWaypointOrders:TieredRecovery);
                }));
            DedicatedWorld();
        }

        public void DedicatedInput(int team,byte[] framed)
        {
            Require(dedicatedStarted&&!Closed);
            var player=links.Find(p=>p.seat==team);
            Require(player!=null&&framed!=null&&framed.Length>=5&&framed.Length<=8192);
            using var stream=new MemoryStream(framed,false);
            using var reader=new BinaryReader(stream);
            Require(reader.ReadInt32()==framed.Length-4);
            var type=(Packet)reader.ReadByte();
            if(type==Packet.Ping){Require(framed.Length==5);return;}
            // The smallest order is 14 bytes, followed by the counted unit IDs.
            // HandleCommand validates that count before committing any changes.
            Require(type==Packet.Command&&framed.Length>=19&&(framed[5]<=(byte)Order.GroupProduction||
                framed[5]==(byte)Order.ReorderProduction||framed[5]==(byte)Order.Strike||framed[5]==(byte)Order.AutoEvacuation||
                framed[5]==(byte)Order.Emergency||framed[5]==(byte)Order.AutoEmergency));
            HandleCommand(player,reader);
        }

        public void DedicatedStep()
        {
            if(!dedicatedStarted||Closed||Match.Finished)return;
            Match.Tick();
            if(Match.Finished||Match.Ticks-previousTick>=2)DedicatedWorld();
        }

        public void DedicatedLeave(int team)
        {
            if(Closed)return;
            var player=links.Find(p=>p.seat==team);
            if(player==null)return;
            // Removing a link must never renumber the surviving players.
            links.Remove(player);
            player.Dispose();
            if(Match.Finished||Match.Eliminated(team))return;
            Match.Forfeit(team);
            if(dedicatedStarted)DedicatedWorld();
        }

        void DedicatedWorld()
        {
            previousTick=Match.Ticks;
            changed=false;
            foreach(var player in links)
                player.Enqueue(Frame(Packet.World,w=>Match.WriteWorld(w,player.seat,player.supportsCrashes,player.supportsFireRoutes,player.supportsFortHP,player.supportsForest,player.supportsUpgradeTimers,player.supportsAutoUpgrades)));
        }
    }
}
#endif
