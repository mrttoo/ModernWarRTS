using System;

namespace Coast
{
    internal enum WeatherMode { Auto, Clear, Snow, Rain, Downpour, Thunderstorm, Fog }
    internal enum Daylight { Auto, Dawn, Day, Sunset, Night }

    // The renderer fades between these same keyframes. Switch rules at the midpoint
    // using only simulation ticks, including on dedicated servers and late snapshots.
    internal readonly struct FieldConditions
    {
        static readonly WeatherMode[][] fronts={
            new[]{WeatherMode.Clear,WeatherMode.Rain,WeatherMode.Downpour,WeatherMode.Thunderstorm,WeatherMode.Fog},
            new[]{WeatherMode.Clear,WeatherMode.Clear,WeatherMode.Fog,WeatherMode.Clear,WeatherMode.Rain},
            new[]{WeatherMode.Snow,WeatherMode.Fog,WeatherMode.Snow,WeatherMode.Clear,WeatherMode.Snow},
            new[]{WeatherMode.Rain,WeatherMode.Downpour,WeatherMode.Thunderstorm,WeatherMode.Clear,WeatherMode.Fog}
        };
        internal const int FrontTicks=75*Battle.Hz, LightTicks=90*Battle.Hz;
        internal const int FrontFade=9*Battle.Hz, LightFade=51*Battle.Hz;
        internal static WeatherMode Front(StrategyMatch m,int index)
        {
            var pattern=fronts[m.Survival?3:m.Region];
            return pattern[(index+m.mission)%pattern.Length];
        }
        internal static Daylight Light(int mission,int index)
        {
            int start=mission switch {1 or 10 or 19=>0,4 or 9 or 16=>2,7 or 14 or 17=>3,_=>1};
            return (Daylight)(1+(start+index)%4);
        }
        internal readonly WeatherMode Weather;
        internal readonly Daylight TimeOfDay;
        internal readonly int SightLoss,Speed,Accuracy;
        internal FieldConditions(WeatherMode weather,Daylight light)
        {
            Weather=weather;
            TimeOfDay=light;
            var (sight,slow,miss)=weather switch {
                WeatherMode.Snow=>(1,18,8), WeatherMode.Rain=>(0,8,5),
                WeatherMode.Downpour=>(1,16,12), WeatherMode.Thunderstorm=>(1,20,16),
                WeatherMode.Fog=>(2,5,15), _=>(0,0,0)
            };
            var (shade,caution,dark)=light switch {
                Daylight.Night=>(1,8,12), Daylight.Dawn or Daylight.Sunset=>(0,3,5), _=>(0,0,0)
            };
            SightLoss=sight+shade;
            Speed=100-slow-caution;
            Accuracy=100-miss-dark;
        }
        internal int Sight(int normal)=>Math.Max(1,normal-SightLoss);
        internal int Travel(int normal)=>(normal*100+Speed/2)/Speed;
    }

    internal sealed partial class StrategyMatch
    {
        internal WeatherMode Forecast {get;private set;}
        internal Daylight Lighting {get;private set;}
        internal FieldConditions Conditions {get;private set;}
        internal bool WeatherEnabled {get;private set;}=true;

        internal void SetConditions(WeatherMode weather,Daylight light)
        {
            Forecast=weather;
            Lighting=light;
            UpdateConditions();
            RefreshVision();
        }

        // Mixed-version rooms retain the original travel times and sight rules.
        internal void ConfigureWeather(bool enabled)
        {
            WeatherEnabled=enabled;
            SetConditions(WeatherMode.Auto,Daylight.Auto);
        }

        WeatherMode WeatherAtTick(int tick)=>!WeatherEnabled?WeatherMode.Clear:Forecast!=WeatherMode.Auto?Forecast:
            FieldConditions.Front(this,(tick+FieldConditions.FrontFade/2)/FieldConditions.FrontTicks);

        // Downwind axial hex vector and speed in m/s. The same forecast is
        // available to the simulation, route planner and late-joining clients.
        internal (int q,int r,int speed) WindAt(int tick)
        {
            int phase=tick/(15*Battle.Hz);
            int direction=(mission+1+phase)%6;
            var (q,r)=direction switch {
                0=>(1,0),1=>(1,-1),2=>(0,-1),3=>(-1,0),4=>(-1,1),_=>(0,1)
            };
            int speed=WeatherAtTick(tick) switch {
                WeatherMode.Fog=>1,WeatherMode.Clear=>3,WeatherMode.Rain=>5,
                WeatherMode.Snow=>6,WeatherMode.Downpour=>8,_=>10
            };
            return (q,r,speed+((phase+mission)&1));
        }

        void UpdateConditions()
        {
            var weather=WeatherAtTick(Ticks);
            var light=!WeatherEnabled?Daylight.Day:Lighting!=Daylight.Auto?Lighting:
                FieldConditions.Light(mission,(Ticks+FieldConditions.LightFade/2)/FieldConditions.LightTicks);
            if(Conditions.Weather==weather&&Conditions.TimeOfDay==light)return;
            Conditions=new FieldConditions(weather,light);
            foreach(var u in Units)
            {
                int duration=u.next==null?0:u.Duration;
                u.conditions=Conditions;
                if(duration==0||duration==u.Duration)continue;
                // Keep the same occupied hex even when rounding a half-completed hop.
                int elapsed=Rules.Round((double)u.elapsed*u.Duration/duration);
                int halfway=(u.Duration+1)/2;
                u.elapsed=2*u.elapsed<duration?Math.Min(halfway-1,elapsed):
                    Math.Min(u.Duration-1,Math.Max(halfway,elapsed));
            }
        }

        // One accuracy roll for the whole shot. A shell lost in the weather cannot
        // ignite a forest or damage adjacent squads. Cover still rolls per victim.
        internal bool WeatherMiss(int source,int shot,int target)=>Conditions.Accuracy<100&&
            TerrainSample(source,shot,target+mission*101+7907)%100>=Conditions.Accuracy;
    }
}
