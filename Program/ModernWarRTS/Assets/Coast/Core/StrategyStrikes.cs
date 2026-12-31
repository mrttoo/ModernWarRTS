using System;
using System.Collections.Generic;
using System.IO;

namespace Coast
{
    // One shared launch slot per side, independent of ownership changes after launch.
    internal sealed class MissileStrike
    {
        internal readonly StrategyTile origin,target;
        internal readonly int team,start;
        internal readonly bool tactical;
        internal MissileStrike(int team,StrategyTile origin,StrategyTile target,bool tactical,int start)
        {
            this.team=team;this.origin=origin;this.target=target;this.tactical=tactical;this.start=start;
        }
        internal static int Cost(bool tactical)=>tactical?600:300;
        internal static int Tier(bool tactical)=>tactical?4:3;
        internal static int Radius(bool tactical)=>tactical?2:1;
        internal static int Flight(bool tactical)=>tactical?8:5;
        internal static int Cooldown(bool tactical)=>tactical?150:60;
        internal int Impact=>start+Flight(tactical)*Battle.Hz;
        internal int Ready=>start+Cooldown(tactical)*Battle.Hz;
        // All aftermath fits inside the existing saved strike record. The
        // battle clock is authoritative even across a pause, load or reconnect.
        internal const int FalloutSeconds=30,RadiationPerSecond=6,ScarSeconds=45;
        internal int FireSeconds=>tactical?22:13;
        internal int FalloutEnd=>Impact+(tactical?FalloutSeconds*Battle.Hz:0);
        internal bool Radioactive(int tick)=>tactical&&tick>=Impact&&tick<FalloutEnd;
        internal bool DoseDue(int tick)=>Radioactive(tick)&&(tick-Impact+1)%(Battle.Hz/2)==0;
        internal static int DoseRate(int level)=>(RadiationPerSecond*level+99)/100;
        internal int PublicUntil=>Impact+ScarSeconds*Battle.Hz;
        internal int DamageAt(StrategyTile tile)=>Damage(tactical,target.Distance(tile));
        internal static int Damage(bool tactical,int distance)=>tactical
            ?distance switch {0=>480,1=>280,2=>120,_=>0}
            :distance switch {0=>240,1=>90,_=>0};
    }

    internal sealed partial class StrategyMatch
    {
        internal bool StrikesEnabled=true;
        internal readonly List<MissileStrike> strikes=new();

        internal int StrikeWait(int team)
        {
            foreach(var s in strikes)if(s.team==team)return Math.Max(0,(s.Ready-Ticks+Battle.Hz-1)/Battle.Hz);
            return 0;
        }

        internal string StrikeCheck(StrategyBase site,int team,bool tactical)
        {
            if(!StrikesEnabled||!TiersEnabled||!BaseHealthEnabled||Finished||team<1||team>PlayerCount||
                site==null||site.team!=team||!Bases.Contains(site)||site.HP==0||site.held>0||
                site.tier<MissileStrike.Tier(tactical))return "발사 가능한 아군 기지를 선택하세요.";
            if(StrikeWait(team)>0)return "미사일 재장전 중";
            if(site.Budget<MissileStrike.Cost(tactical))return "기지 자금 부족";
            return null;
        }

        internal bool LaunchStrike(StrategyBase site,StrategyTile target,int team,bool tactical)
        {
            Error=StrikeCheck(site,team,tactical);
            if(Error!=null)return false;
            if(target==null||(uint)target.id>=Tiles.Length||Tiles[target.id]!=target||!Visible(target,team))
            {
                Error="시야 안의 목표를 선택하세요.";
                return false;
            }
            if(!site.UnlimitedFunds)site.gold-=MissileStrike.Cost(tactical);
            strikes.Add(new MissileStrike(team,site.tile,target,tactical,Ticks));
            return true;
        }

        bool HasFallout()
        {
            foreach(var s in strikes)if(s.Radioactive(Ticks))return true;
            return false;
        }

        // The wind track is independent of the aim point. Reuse relative
        // hex samples as the mouse or AI tries other targets under the same wind.
        internal sealed class FalloutForecast
        {
            const int Seconds=MissileStrike.FalloutSeconds;
            readonly (int q,int r)[] drift=new (int,int)[Seconds];
            readonly Dictionary<(int,int),int> doses=new();
            int reach;
            WeatherMode forecast;
            bool weather;
            internal int Impact {get;private set;}=-1;

            internal void Prepare(StrategyMatch match,int impact)
            {
                if(Impact==impact&&forecast==match.Forecast&&weather==match.WeatherEnabled)return;
                Impact=impact;forecast=match.Forecast;weather=match.WeatherEnabled;
                int q=0,r=0,travel=0;
                bool changed=false;
                for(int age=1;age<Seconds;age++)
                {
                    var wind=match.WindAt(impact+(age-1)*Battle.Hz);
                    q+=wind.q*wind.speed;
                    r+=wind.r*wind.speed;
                    travel+=wind.speed;
                    if(drift[age]!=(q,r))changed=true;
                    drift[age]=(q,r);
                }
                // One hex is 40 wind units. The front extends at most three
                // additional axial steps from the track.
                reach=3+(travel+39)/40;
                if(changed)doses.Clear();
            }

            internal int Dose(StrategyTile center,StrategyTile tile)
            {
                if(tile==null||center.Distance(tile)>reach)return 0;
                var offset=(tile.col-tile.row/2-(center.col-center.row/2),tile.row-center.row);
                if(!doses.TryGetValue(offset,out int dose))
                {
                    dose=Trace(center,tile,null,out _);
                    doses.Add(offset,dose);
                }
                return dose;
            }

            // Full exposure at a stationary hex. The live field records the
            // same curve for individual damage pulses and pathfinding.
            internal int Trace(StrategyTile center,StrategyTile tile,byte[] levels,out uint mask)
            {
                mask=0;
                int distance=center.Distance(tile);
                if(distance>reach)return 0;
                int dq=40*(tile.col-tile.row/2-(center.col-center.row/2));
                int dr=40*(tile.row-center.row);
                int deposit=distance switch {0=>100,1=>94,2=>76,_=>0};
                int dose=0;
                for(int age=0;age<Seconds;age++)
                {
                    int x=dq-drift[age].q,y=dr-drift[age].r;
                    int square=x*x+x*y+y*y;
                    if(age>0&&square<=10000)deposit=Math.Max(deposit,94-square/160);
                    int level=deposit-age*100/Seconds;
                    if(level<=0)continue;
                    if(levels!=null)levels[tile.id*Seconds+age]=(byte)level;
                    mask|=1u<<age;
                    dose+=MissileStrike.DoseRate(level);
                }
                return dose;
            }
        }
        readonly FalloutForecast plannedFallout=new();
        internal FalloutForecast PredictFallout()
        {
            plannedFallout.Prepare(this,Ticks+MissileStrike.Flight(true)*Battle.Hz);
            return plannedFallout;
        }

        // Keep the live field across LAN snapshots, which replace strike objects.
        sealed class FalloutField
        {
            internal readonly List<StrategyTile> footprint=new();
            readonly byte[] levels;
            internal readonly int[] dose;
            readonly uint[] exposure; // One bit per second for the 30-second route forecast.
            readonly int impact,target;
            readonly WeatherMode forecast;
            readonly bool weather;
            internal bool Matches(StrategyMatch m,MissileStrike s)=>impact==s.Impact&&target==s.target.id&&
                forecast==m.Forecast&&weather==m.WeatherEnabled;
            internal FalloutField(StrategyMatch m,MissileStrike s)
            {
                impact=s.Impact;target=s.target.id;forecast=m.Forecast;weather=m.WeatherEnabled;
                const int seconds=MissileStrike.FalloutSeconds;
                levels=new byte[m.Tiles.Length*seconds];
                dose=new int[m.Tiles.Length];
                exposure=new uint[m.Tiles.Length];
                var track=new FalloutForecast();
                track.Prepare(m,impact);
                foreach(var tile in m.Tiles)
                {
                    dose[tile.id]=track.Trace(s.target,tile,levels,out exposure[tile.id]);
                    if(exposure[tile.id]!=0)footprint.Add(tile);
                }
            }
            internal int Level(int id,int tick)=>levels[id*MissileStrike.FalloutSeconds+(tick-impact)/Battle.Hz];
            internal bool Unsafe(int id,int tick,int through)
            {
                int start=(tick-impact)/Battle.Hz;
                int end=Math.Min(MissileStrike.FalloutSeconds-1,(through-impact)/Battle.Hz);
                return (exposure[id]&(uint.MaxValue<<start)&((1u<<(end+1))-1))!=0;
            }
        }
        readonly FalloutField[] falloutFields=new FalloutField[5];
        FalloutField Field(MissileStrike strike)
        {
            ref var field=ref falloutFields[strike.team];
            if(field==null||!field.Matches(this,strike))field=new FalloutField(this,strike);
            return field;
        }
        internal List<StrategyTile> FalloutFootprint(MissileStrike s)=>Field(s).footprint;
        // An incoming missile has a fixed impact tick. PredictFallout() instead
        // describes a new launch and would move the window on every frame.
        internal int IncomingDose(MissileStrike s,StrategyTile tile)=>
            tile==null||!s.tactical?0:Field(s).dose[tile.id];
        internal MissileStrike FalloutAt(StrategyTile tile)=>FalloutAt(tile,out _);
        internal MissileStrike FalloutAt(StrategyTile tile,out int level)
        {
            MissileStrike strongest=null;
            level=0;
            foreach(var s in strikes)
            {
                if(!s.Radioactive(Ticks))continue;
                int strength=Field(s).Level(tile.id,Ticks);
                if(strength==0||strength<level||strength==level&&s.team>=strongest.team)continue;
                strongest=s;
                level=strength;
            }
            return strongest;
        }
        MissileStrike FalloutThreat(StrategyTile tile,int through)
        {
            foreach(var s in strikes)
                if(s.Radioactive(Ticks)&&Field(s).Unsafe(tile.id,Ticks,through))return s;
            return null;
        }
        internal int ClearanceSeconds(StrategyTile tile)
        {
            for(int seconds=1;seconds<MissileStrike.FalloutSeconds;seconds++)
            {
                int at=Ticks+seconds*Battle.Hz;
                bool hot=false;
                foreach(var s in strikes)
                    if(s.Radioactive(Ticks)&&s.Radioactive(at)&&Field(s).Level(tile.id,at)>0){hot=true;break;}
                if(!hot)return seconds;
            }
            return MissileStrike.FalloutSeconds;
        }

        void ResolveStrikes()
        {
            bool exposure=false;
            for(int i=strikes.Count-1;i>=0;i--)
            {
                var s=strikes[i];
                if(Ticks>=s.Ready){strikes.RemoveAt(i);continue;}
                if(s.DoseDue(Ticks))exposure=true;
                if(Ticks!=s.Impact)continue;
                // The warning identifies a fixed hex. Moving out of it works for either side.
                foreach(var u in Units)
                {
                    if(u.Air)continue;
                    int damage=s.DamageAt(u.Location);
                    if(damage>0)Hit(u,damage,s.team,detonation:true);
                }
                foreach(var tile in Tiles)
                {
                    int damage=s.DamageAt(tile);
                    if(damage==0)continue;
                    if(tile.site is StrategyBase b&&b.team!=0)
                    {
                        b.HP=Math.Max(0,b.HP-IncomingDamage(damage,s.team,b.team));
                        b.hitUntil=Ticks+4*Battle.Hz;
                        if(b.team==LocalTeam)LocalUnderAttack?.Invoke(tile);
                    }
                    DamageCover(tile,damage);
                    if(tile==s.target&&tile.Buildable&&tile.fort==Fortification.None)
                        tile.SetFort(Fortification.Crater);
                }
            }
            if(!exposure)return;
            // Use the current hex, not the destination. One dose per unit
            // even if several zones overlap. Air units can also cross fallout.
            foreach(var u in Units)
            {
                var source=FalloutAt(u.Location,out int level);
                if(source==null||!source.DoseDue(Ticks))continue;
                int rate=MissileStrike.DoseRate(level);
                // Split odd rates across the two pulses without rounding away the last point.
                int dose=(rate+((Ticks-source.Impact)%Battle.Hz<Battle.Hz/2?1:0))/2;
                if(dose>0)Hit(u,dose,source.team);
            }
        }

        internal static void WriteStrike(BinaryWriter w,MissileStrike s)
        {
            w.Write((byte)s.team);w.Write((short)s.origin.id);w.Write((short)s.target.id);
            w.Write(s.tactical);w.Write(s.start);
        }

        internal void ReadStrike(BinaryReader r)
        {
            int team=r.ReadByte();
            var origin=ReadCell(r,false);
            var target=ReadCell(r,false);
            var s=new MissileStrike(team,origin,target,r.ReadBoolean(),r.ReadInt32());
            CheckPacket(StrikesEnabled&&team>=1&&team<=PlayerCount&&origin.site!=null&&
                s.start>=0&&s.start<=Ticks&&s.Ready>Ticks&&StrikeWait(team)==0);
            strikes.Add(s);
        }
    }
}
