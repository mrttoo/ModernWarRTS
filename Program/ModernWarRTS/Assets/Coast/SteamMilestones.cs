using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Coast
{
    // Append only. Each bit persists across launches, each name maps to a Steam INT.
    internal enum Milestone
    {
        TITLE_READY=0,
        CAMPAIGN_OPEN=1,
        M1_BRIEF=2,
        M1_START=3,
        GUIDE_START=4,
        GUIDE_SELECT=5,
        GUIDE_MOVE=6,
        GUIDE_CAPTURE=7,
        GUIDE_90S=8,
        GUIDE_SKIP=9,
        M1_CAPTURE=10,
        M1_WIN=11,
        M1_LOSS=12,
        M1_EXIT=13,
        M1_RETRY=14,
        M2_START=15,
        TRAINING_START=16,
        STORY_START=17,
        MULTI_START=18,
    }

    internal static partial class BunkoonSteam
    {
#if BUNKOON_STEAM && !BUNKOON_STEAM_QA && !UNITY_EDITOR
        const string ReachedKey="BunkoonMilestonesV1";
        static int reached,pending;
        static bool storeDue;
        static float nextStore;
        static readonly Milestone[] milestones=(Milestone[])Enum.GetValues(typeof(Milestone));

        static void LoadMilestones()
        {
            // Reconcile local progress with Steam again after every restart. A successful
            // StoreStats submission alone doesn't guarantee server acknowledgement.
            pending=reached=PlayerPrefs.GetInt(Key(ReachedKey),0);
            storeDue=false;
            nextStore=Time.unscaledTime+30;
        }

        static bool ValidUser()=>initialized&&Connected&&!ChangedAccount&&owner!=0&&
            SteamAPI_ISteamUser_GetSteamID(user)==owner&&SteamAPI_ISteamUtils_GetAppID(utils)==AppId;

        internal static bool Reached(Milestone step)
        {
            if((reached&(1<<(int)step))!=0)return true;
            try
            {
                if(!ValidUser())return false;
                IntPtr api=SteamAPI_SteamUserStats_v013();
                return api!=IntPtr.Zero&&SteamAPI_ISteamUserStats_GetStatInt32(api,"BK_"+step,out int current)&&current>0;
            }
            catch(Exception){return false;}
        }

        internal static void Mark(Milestone step)
        {
            int bit=1<<(int)step;
            if(!Connected||(reached&bit)!=0)return;
            try
            {
                if(!ValidUser())return;
                reached|=bit;
                pending|=bit;
                PlayerPrefs.SetInt(Key(ReachedKey),reached);
                PlayerPrefs.Save();
            }
            catch(Exception e){Debug.LogWarning("Steam milestone: "+e.GetType().Name);}
        }

        static void FlushMilestones(bool closing=false)
        {
            if((pending==0&&!storeDue)||(!closing&&Time.unscaledTime<nextStore))return;
            nextStore=Time.unscaledTime+120;
            try
            {
                if(!ValidUser())return;
                IntPtr api=SteamAPI_SteamUserStats_v013();
                if(api==IntPtr.Zero)return;
                foreach(var step in milestones)
                {
                    int bit=1<<(int)step;
                    if((pending&bit)==0)continue;
                    string name="BK_"+step;
                    if(!SteamAPI_ISteamUserStats_GetStatInt32(api,name,out int value))continue;
                    if(value==0)
                    {
                        if(!SteamAPI_ISteamUserStats_SetStatInt32(api,name,1))continue;
                        storeDue=true;
                    }
                    pending&=~bit;
                }
                if(storeDue&&SteamAPI_ISteamUserStats_StoreStats(api))storeDue=false;
            }
            catch(Exception e){Debug.LogWarning("Steam stats: "+e.GetType().Name);}
        }

        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]
        static extern IntPtr SteamAPI_SteamUserStats_v013();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]
        [return:MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUserStats_GetStatInt32(IntPtr api,string name,out int value);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]
        [return:MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUserStats_SetStatInt32(IntPtr api,string name,int value);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)]
        [return:MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUserStats_StoreStats(IntPtr api);
#else
        static void LoadMilestones(){}
        internal static bool Reached(Milestone step)=>false;
        internal static void Mark(Milestone step){}
        static void FlushMilestones(bool closing=false){}
#endif
    }

    public sealed partial class CoastGame
    {
        bool firstMissionRunning,pierGuide;
        double missionAcceptedAt;

        void TrackMissionStart()
        {
            if(InStory){BunkoonSteam.Mark(Milestone.STORY_START);return;}
            if(strategy.Survival)return;
            if(strategy.mission==1)BunkoonSteam.Mark(Milestone.M2_START);
            if(strategy.mission!=0)return;
            missionAcceptedAt=Time.realtimeSinceStartupAsDouble;
            firstMissionRunning=true;
            if(BunkoonSteam.Reached(Milestone.M1_START))BunkoonSteam.Mark(Milestone.M1_RETRY);
            BunkoonSteam.Mark(Milestone.M1_START);
            // Mid-battle F1 practice does not start a new timed attempt.
            pierGuide=tutorialEnabled;
            if(pierGuide)BunkoonSteam.Mark(Milestone.GUIDE_START);
        }

        void EndPierGuide(bool interrupted)
        {
            if(pierGuide&&!interrupted)BunkoonSteam.Mark(Milestone.GUIDE_SKIP);
            pierGuide=false;
        }

        void TrackCapture(StrategyBase site)
        {
            if(!firstMissionRunning||site.team!=LocalSide)return;
            double elapsed=Time.realtimeSinceStartupAsDouble-missionAcceptedAt;
            BunkoonSteam.Mark(Milestone.M1_CAPTURE);
            if(!pierGuide||!tutorialActive||LessonAction!=Drill.Capture||site!=lessonGoal)return;
            BunkoonSteam.Mark(Milestone.GUIDE_CAPTURE);
            if(elapsed<=90)BunkoonSteam.Mark(Milestone.GUIDE_90S);
            pierGuide=false;
        }

        void TrackMissionEnd()
        {
            if(!firstMissionRunning)return;
            firstMissionRunning=pierGuide=false;
            BunkoonSteam.Mark(!strategy.Finished?Milestone.M1_EXIT:
                strategy.Won?Milestone.M1_WIN:Milestone.M1_LOSS);
        }
    }
}

