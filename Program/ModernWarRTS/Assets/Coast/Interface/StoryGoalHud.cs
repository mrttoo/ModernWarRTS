using UnityEngine;
using static Coast.Hud;
using static Coast.BunkoonSteam;

namespace Coast
{
    public sealed partial class CoastGame
    {
        static string GoalKey(StoryTask task)=>task switch
        {
            StoryTask.Headquarters or StoryTask.Port=>"capture",
            StoryTask.GuardPort or StoryTask.Defend=>"defend",
            StoryTask.Convoy=>"convoy",StoryTask.Escort=>"escort",
            StoryTask.Rescue=>"rescue",StoryTask.Lifeboat=>"lifeboat",
            StoryTask.Both=>"both",StoryTask.Hold=>"hold",
            StoryTask.Recon=>"recon",StoryTask.Search=>"search",
            StoryTask.Conquest=>"conquest",
            _=>throw new System.ArgumentOutOfRangeException(nameof(task))
        };
        string GoalName(StoryObjective s)=>Text("goal_"+(s.Rescuing&&s.passenger!=null?"evac":GoalKey(s.Task)));
        string GoalOrders(StoryObjective s)
        {
            if(s.Task==StoryTask.Conquest)return GameText.T("적 기지를 모두 점령하세요");
            string key=s.Escorting?"escort":s.Rescuing&&s.passenger!=null?"evac":GoalKey(s.Task);
            return string.Format(Text("goal_do_"+key),s.required/Battle.Hz);
        }
        string GoalProgress(StoryObjective s)
        {
            string name=GoalName(s);
            if(s.required>0)
            {
                int left=(s.required-s.elapsed+Battle.Hz-1)/Battle.Hz;
                return name+"   "+(left/60)+":"+(left%60).ToString("00");
            }
            if(s.Task==StoryTask.Both)
                return name+"   "+((s.target.site.team==1?1:0)+(s.second.site.team==1?1:0))+" / 2";
            if(s.Escorting&&!strategy.Finished&&!strategy.HasEscort())return Text("goal_wait");
            return name;
        }
        static string GoalSite(StrategyTile t)=>t.site!=null?GameText.T(t.site.name):
            Text("goal_sea")+"  ("+(t.col+1)+", "+(t.row+1)+")";
        string GoalSummary(StoryObjective s)
        {
            if(s.Active==null)return GoalName(s);
            return GoalName(s)+"  ·  "+GoalSite(s.Active)+(s.Task==StoryTask.Both?" + "+GoalSite(s.second):"");
        }
        string GoalResult(StoryObjective s)
        {
            if(strategy.Won)return GoalSummary(s);
            if(s.passenger?.hp<=0)return Text("goal_lost");
            if(s.Defending&&(s.target.site.team!=1||strategy.Owned(1)>0))return Text("goal_fell");
            return GameText.T("모든 아군 기지를 잃었습니다.");
        }

        void GoalHeader(StoryObjective s)
        {
            var r=R(270,4,329,32);
            ui.Label(r,GoalProgress(s),19,Amber);
            if(s.Active!=null)ui.Hit(r,()=>view.CenterMap((s.Task==StoryTask.Both&&s.target.site.team==1?s.second:s.Active).center));
            bool groups=false;
            for(int n=0;n<10;n++)
                if(controlGroups[n]?.Count>0||baseGroups[n]?.Count>0){groups=true;break;}
            var hint=R(14,groups?154:94,Mathf.Min(590,CameraKey.x-24),56);
            ui.Fill(hint,Hex(0x081C36,.86f));
            ui.Fill(R(hint.x,hint.y,4,hint.height),Amber);
            ui.Label(R(hint.x+14,hint.y+2,hint.width-24,52),GoalOrders(s),17,White,TextAnchor.MiddleLeft,true);
        }

        // The world and radar follow the same leg. Never reveal enemy troop positions.
        void DrawGoals(StoryObjective s,Rect? radar=null)
        {
            void Mark(StrategyTile tile,StrategyUnit unit=null)
            {
                Vector2 p=radar.HasValue?MapDot(radar.Value,tile,strategy):
                    unit==null?view.OnScreen(ui,tile.center):view.StrategyPoint(ui,unit);
                if(!radar.HasValue&&!CampaignArea.Contains(p))return;
                bool vip=unit!=null;
                float size=radar.HasValue?22:briefing?40:vip?50:tile.site!=null?46:66;
                var skin=vip?Skin.Halo:Skin.Aim;
                ui.Panel(Mid(p.x,p.y,size+4,size+4),skin,Navy);
                ui.Panel(Mid(p.x,p.y,size,size),skin,vip?Aqua:Amber);
            }
            if(s.Active!=null)Mark(s.Active);
            if(s.Task==StoryTask.Both)Mark(s.second);
            if(s.passenger?.hp>0)Mark(s.passenger.Location,s.passenger);
        }
    }
}
