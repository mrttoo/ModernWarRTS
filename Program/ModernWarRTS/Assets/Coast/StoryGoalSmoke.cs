#if BUNKOON_STEAM_QA
using System;
using System.Linq;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        static void RequireGoal(bool ok,string message)
        {
            if(!ok)throw new Exception("Story goal "+message);
        }

        static void PrepareGoal(StrategyMatch m)
        {
            var s=m.Story;
            if(s.Rescuing)
            {
                if(s.passenger==null)
                {
                    var rescuer=m.Units.First(s.CanBoard);
                    rescuer.tile=s.target;rescuer.next=rescuer.goal=null;
                    m.Tick();
                    RequireGoal(!m.Finished&&s.passenger!=null,"pickup");
                }
                s.passenger.tile=s.second;s.passenger.next=s.passenger.goal=null;
            }
            else if(s.Escorting)
            {
                s.passenger.tile=s.target;
                m.Units.First(u=>u.team==1&&u.Air).tile=s.target;
            }
            else if(s.Task is StoryTask.Recon or StoryTask.Search)
                m.Units.First(u=>u.team==1&&(s.Task==StoryTask.Recon?u.Air:u.Ground)).tile=s.target;
            else if(s.Task==StoryTask.Conquest)
            {
                foreach(var b in m.Bases)if(b.team==2)b.team=1;
            }
            else
            {
                s.target.site.team=1;
                if(s.second!=null)s.second.site.team=1;
            }
            if(s.required>0)s.elapsed=s.required-1;
        }

        static void CheckStoryGoal(int n)
        {
            var m=NewChapter(n);
            var s=m.Story;
            m.Tick();
            RequireGoal(!m.Finished,"premature "+n);
            if(s.Rescuing||s.Escorting||s.required>0||s.Task==StoryTask.Both)
            {
                foreach(var b in m.Bases)if(b.team==2)b.team=1;
                m.Tick();
                RequireGoal(!m.Finished,"bypass "+n);
            }
            PrepareGoal(m);
            var copy=NewChapter(n);
            copy.RestoreBattle(m.SaveBattle(n),n);
            copy.Tick();
            RequireGoal(copy.Finished&&copy.Won,"completion "+n);
            if(s.Task is StoryTask.Port or StoryTask.Headquarters)
                RequireGoal(copy.Owned(2)>0,"unrelated bases "+n);
            if(s.Rescuing||s.Escorting)
            {
                s.passenger.hp=0;
                m.Tick();
                RequireGoal(m.Finished&&!m.Won,"VIP loss "+n);
            }
            if(s.Defending)
            {
                s.target.site.HP=0;
                m.Tick();
                RequireGoal(m.Finished&&!m.Won,"base loss "+n);
            }
        }
        static void CheckGoalFailures()
        {
            var m=NewChapter(8);
            var bytes=m.SaveBattle(8);
            // Strip the two weather bytes after the nine header integers and the objective trailer.
            Array.Copy(bytes,38,bytes,36,bytes.Length-38);
            Array.Resize(ref bytes,bytes.Length-14);bytes[0]=2;
            m=NewChapter(8);m.RestoreBattle(bytes,8);
            var s=m.Story;
            RequireGoal(m.Units.Contains(s.passenger),"old save");
            m.Units.RemoveAll(u=>u.team==1&&u!=s.passenger);
            var start=s.passenger.tile;
            RequireGoal(m.Order(s.passenger,s.target),"convoy order");
            for(int i=0;i<Battle.Hz*3;i++)m.Tick();
            RequireGoal(s.passenger.tile==start&&s.passenger.next==null&&!m.Finished,"unescorted movement");
            m=NewChapter(3);
            var pilot=m.Units.First(u=>u.team==1&&u.Air);
            pilot.tile=m.Story.target;
            m.Tick();
            RequireGoal(m.Story.passenger==null,"aircraft cannot pick up ground survivors");
            m=NewChapter(13);
            PrepareGoal(m);
            m.Units.First(u=>u.team==1&&u.Air).tile=m.Bases[0].tile;
            m.Tick();
            RequireGoal(!m.Finished&&m.Story.elapsed==0,"recon interrupted");
            m=NewChapter(28);
            m.Story.target.site.team=1;
            m.Tick();
            RequireGoal(m.Story.elapsed==1,"hold start");
            m.Story.target.site.team=2;
            m.Tick();
            RequireGoal(m.Story.elapsed==0&&!m.Finished,"hold reset");
            m=NewChapter(5);
            m.Units.RemoveAll(u=>u.team==2);
            foreach(var b in m.Bases)if(b.team==2)b.team=1;
            for(int i=1;i<m.Story.required;i++)m.Tick();
            RequireGoal(!m.Finished,"defense ends early");
            m.Tick();
            RequireGoal(m.Won,"defense clock");
            var regular=new StrategyMatch();
            foreach(var b in regular.Bases)if(b.team==2)b.team=1;
            regular.Tick();
            RequireGoal(regular.Won&&regular.Story==null,"regular campaign");
        }
    }
}
#endif
