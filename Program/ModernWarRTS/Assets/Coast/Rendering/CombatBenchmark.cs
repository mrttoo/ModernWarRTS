using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        // Six fronts. Use normal unit stats and legal terrain, with staggered
        // opening cooldowns. After setup only the four standard bots give orders.
        internal static StrategyMatch MassCombat()
        {
            var match=CreateSurvival(4,1,0b11110);
            match.Units.Clear();
            Kind[] roster={Kind.Tank,Kind.Hybrid,Kind.Infantry,Kind.Destroyer,Kind.Heli,
                Kind.Heavy,Kind.Raider,Kind.Tank,Kind.Artillery,Kind.AA,Kind.Fighter,Kind.Tank,
                Kind.Hybrid,Kind.Heavy,Kind.Rocket,Kind.Destroyer};
            void Deploy(int x,int y,int team,int index,bool reserve)
            {
                var tile=match.Tile(x,y);
                Kind kind=tile.sea?(index%2==0?Kind.Frigate:Kind.Escort):
                    reserve?Kind.Tank:roster[index%roster.Length];
                var u=match.Spawn(tile,team,kind);
                u.ready=(u.id*13+index)%Battle.Hz;
                if(reserve)
                {
                    var dest=match.Tile(x+(team==1?1:-1),y);
                    if(Traversable(kind,dest))u.goal=dest;
                }
            }
            for(int lane=0;lane<6;lane++)
            for(int y=0;y<match.Rows;y++)
            {
                int x=3+lane*7,team=2+lane%3,index=lane*9+y*7;
                Deploy(x,y,1,index,false);
                Deploy(x+2,y,team,index+5,false);
                if(y%4==0)Deploy(x-1,y,1,index+3,true);
                if(y%4==2)Deploy(x+3,y,team,index+4,true);
            }
            match.RefreshVision();
            return match;
        }
    }

    sealed partial class StageView
    {
        internal int ActiveProjectiles=>strategyShots.Count;
        internal int ImpactCount=>blasts.Count;
        internal int VisibleArmy
        {
            get
            {
                int count=0;
                foreach(var actor in actors.Values)if(actor.kind!=Kind.HQ)count++;
                return count;
            }
        }
    }

    public sealed partial class CoastGame
    {
        IEnumerator CheckMassCombat(Camera camera)
        {
            const int frames=240;
            Time.captureFramerate=60;
            var match=StrategyMatch.MassCombat();
            BeginSurvival(match);
            OverviewMap();
            int shots=0,renders=0;
            var shooters=new HashSet<int>();
            match.Fired+=u=>{shots++;shooters.Add(u.id);};
            void Rendered(Camera c){if(c==camera)renders++;}
            Camera.onPostRender+=Rendered;
            var phases=new[]{"sight","bots","movement","fire","settle","actors","effects","fog","submit","hud","engine"};
            var timings=new double[frames,phases.Length];
            int frame=0;
            double last=0;
            void Mark(string name)
            {
                double now=Time.realtimeSinceStartupAsDouble;
                timings[frame,Array.IndexOf(phases,name)]+=(now-last)*1000;
                last=now;
            }
            var counts=new (int tick,int alive,int shown,int shots,int projectiles,int blasts)[frames];
            var elapsed=new double[frames];
            // Let the camera and UI warm up without advancing the simulation.
            // A batch player has no swap chain and may skip automatic camera
            // rendering. Explicitly render the same 4x MSAA target every frame.
            camera.enabled=false;
            for(int i=0;i<24;i++){StrategyHud();Canvas.ForceUpdateCanvases();camera.Render();yield return null;}
            Debug.Log($"COMBAT_DEVICE {SystemInfo.processorType} {SystemInfo.graphicsDeviceName} start={match.Units.Count}");
            view.PhaseEnded=match.PhaseEnded=Mark;
            renders=0;
            int minVisible=int.MaxValue;
            for(frame=0;frame<frames;frame++)
            {
                double start=last=Time.realtimeSinceStartupAsDouble;
                AdvanceStrategy(1f/60);
                Mark("settle");
                StrategyHud();
                Mark("hud");
                Canvas.ForceUpdateCanvases();
                camera.Render();
                yield return null;
                Mark("engine");
                elapsed[frame]=(last-start)*1000;
                int shown=view.VisibleArmy;
                minVisible=Math.Min(shown,minVisible);
                counts[frame]=(match.Ticks,match.Units.Count,shown,shots,view.ActiveProjectiles,view.ImpactCount);
            }
            view.PhaseEnded=match.PhaseEnded=null;
            Camera.onPostRender-=Rendered;
            camera.enabled=true;
            int hp=0,losses=0;
            foreach(var u in match.Units)hp+=u.hp;
            for(int i=1;i<=4;i++)losses+=match.TeamLosses(i);
            Debug.Log($"COMBAT_END frames={frames} renders={renders} ticks={match.Ticks} alive={match.Units.Count} minShown={minVisible} shooters={shooters.Count} shots={shots} losses={losses} hp={hp}");
            using(var log=new StreamWriter(Path.Combine(captures,"combat.csv")))
            {
                log.WriteLine("frame,tick,alive,shown,shots,projectiles,blasts,ms,"+string.Join(",",phases));
                for(int i=0;i<frames;i++)
                {
                    var c=counts[i];
                    log.Write($"{i},{c.tick},{c.alive},{c.shown},{c.shots},{c.projectiles},{c.blasts},"+elapsed[i].ToString("F4",CultureInfo.InvariantCulture));
                    for(int j=0;j<phases.Length;j++)log.Write(","+timings[i,j].ToString("F4",CultureInfo.InvariantCulture));
                    log.WriteLine();
                }
            }
            Array.Sort(elapsed);
            Debug.Log($"COMBAT_TIMES median={elapsed[frames/2]:F3} p95={elapsed[frames*95/100-1]:F3} max={elapsed[frames-1]:F3}");
            yield return Capture("combat-overview");
            if(renders!=frames||shots<200||match.Ticks!=80||losses==0||minVisible<200)
                throw new InvalidOperationException("Incomplete mass combat playback");
        }
    }
}
