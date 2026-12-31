using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using UnityEngine;

#if BUNKOON_STEAM && !BUNKOON_STEAM_QA
[assembly:System.Reflection.AssemblyMetadata("BunkoonDepot","Release-5672880-5672881-2.0.0")]
#endif

namespace Coast
{
    internal enum Pack { Commander, Arctic, Story, Citadel, Vanguard }

    // The v1 fields are kept by name for a read-only import. No purchase flag is persisted.
    [Serializable] internal sealed class SteamProgress
    {
        public int version,storyCleared,storyActiveMission,skin;
        public int[] storyBestLevels=new int[StoryBook.Total];
        // A chapter occupies ten consecutive slots. Zero means no timed victory yet.
        public int[] storyClearTicks=new int[StoryBook.Total*StrategyMatch.MaxDifficulty];
        public bool ironCitadel,vanguardHeadquarters;
        public int BestStoryLevel(int chapter)=>storyBestLevels[chapter-1];
        static int StoryTimeSlot(int chapter,int level)=>(chapter-1)*StrategyMatch.MaxDifficulty+level-1;
        public int StoryTime(int chapter,int level)=>storyClearTicks[StoryTimeSlot(chapter,level)];
        public void SetStoryTime(int chapter,int level,int ticks)=>storyClearTicks[StoryTimeSlot(chapter,level)]=ticks;
        public int SuggestedStoryLevel(int chapter)=>Math.Min(BestStoryLevel(chapter)+1,StrategyMatch.MaxDifficulty);
        public void RecordStoryClear(int chapter,int level)
        {
            storyCleared=Math.Max(storyCleared,chapter);
            storyBestLevels[chapter-1]=Math.Max(BestStoryLevel(chapter),level);
        }

        public void Validate()
        {
            storyCleared=Math.Clamp(storyCleared,0,StoryBook.Total);
            storyActiveMission=Math.Clamp(storyActiveMission,0,Math.Min(StoryBook.Total,storyCleared+1));
            // Older saves only tracked the last cleared chapter. Credit those clears at level one.
            Array.Resize(ref storyBestLevels,StoryBook.Total);
            Array.Resize(ref storyClearTicks,StoryBook.Total*StrategyMatch.MaxDifficulty);
            for(int i=0;i<storyBestLevels.Length;i++)
                storyBestLevels[i]=i<storyCleared?Math.Clamp(storyBestLevels[i],1,StrategyMatch.MaxDifficulty):0;
            if(skin<0||skin>2)skin=0;
        }
    }

    internal static partial class BunkoonSteam
    {
        public const uint AppId=5672880;
        static readonly uint[] Products={5672910,5672920,5672930,5675510,5675520};
        static readonly string[] Keys={"supporter","arctic","story","iron_citadel","vanguard"};
        static readonly Dictionary<string,string> words=new();
        public static string Control(string label)=>GameText.Display(label);
        public static string Text(string key)=>words.TryGetValue(key,out string s)?s:key;
        public static string Name(Pack p,bool body=false)=>Text(Keys[(int)p]+(body?"_body":""));
        public static bool Korean=>GameText.Index==0;
        internal static string DefaultLanguage {get;private set;}
        const string LocalePreference="Bunkoon.Language";
        static void UseDefault(string language)
        {
            DefaultLanguage=language;
            Translate(PlayerPrefs.GetString(Key(LocalePreference),language));
        }
        public static void ChooseLanguage(int index,bool save)
        {
            string code=index<0?DefaultLanguage:GameText.Languages[index];
            Translate(code);
            if(!save)return;
            if(index<0)PlayerPrefs.DeleteKey(Key(LocalePreference));
            else PlayerPrefs.SetString(Key(LocalePreference),code);
            PlayerPrefs.Save();
        }
        static void Translate(string language)
        {
            int col=Array.IndexOf(GameText.Languages,language)+1;
            if(col==0)col=2;
            GameText.Load(col-1);
            words.Clear();
            foreach(string line in Resources.Load<TextAsset>("Steam/Catalog").text.Split('\n'))
            {
                var row=line.TrimEnd('\r').Split('\t');
                if(row.Length>col&&row[0].StartsWith("steam_",StringComparison.Ordinal))
                    words[row[0].Substring(6)]=row[col].Replace("\\n","\n");
            }
        }

        public static SteamProgress Progress {get;private set;}=new();
        static IntPtr apps,user,utils,friends;
        static ulong owner;
        static int flags;
        static bool initialized;
        static float refreshAt;
        public static bool Connected {get;private set;}
        public static bool ChangedAccount {get;private set;}
        public static string DirectoryPath {get;private set;}
        public static string Key(string key)=>Enabled?key+"."+owner:key;
        public static bool Enabled {
            get {
#if BUNKOON_STEAM
                return true;
#else
                return false;
#endif
            }
        }
        public static bool Owns(Pack p)=>Connected&&(flags&(1<<(int)p))!=0;
#if UNITY_EDITOR
        static SteamProgress SkinSettings=>previewSkins??Progress;
#else
        internal static bool PreviewAllSkins=>false;
        static SteamProgress SkinSettings=>Progress;
#endif
        public static bool ShowStore=>Enabled||PreviewAllSkins;
        public static bool CanUsePack(Pack p)=>Owns(p)||
            (PreviewAllSkins&&p is Pack.Commander or Pack.Arctic or Pack.Citadel or Pack.Vanguard);
        public static bool Equipped(Pack p)=>CanUsePack(p)&&p switch {
            Pack.Commander=>SkinSettings.skin==1,Pack.Arctic=>SkinSettings.skin==2,
            Pack.Citadel=>SkinSettings.ironCitadel,Pack.Vanguard=>SkinSettings.vanguardHeadquarters,_=>false
        };
        public static int Army=>Equipped(Pack.Commander)?1:Equipped(Pack.Arctic)?2:0;
        public static int Post(bool home)=>home&&Equipped(Pack.Citadel)?3:Equipped(Pack.Vanguard)?4:0;
        public static int PostStyle(StrategyMatch match,StrategyBase site)
        {
            if(site.team!=match.LocalTeam||!ShowStore)return 0;
            int home=match.Survival?(match.LocalTeam-1)*2:1;
            return Post(site==match.Bases[home]);
        }
        public static bool Toggle(Pack p)
        {
            if(!CanUsePack(p)||p==Pack.Story)return false;
            bool apply=!Equipped(p);
            var settings=SkinSettings;
            if(p==Pack.Citadel)settings.ironCitadel=apply;
            else if(p==Pack.Vanguard)settings.vanguardHeadquarters=apply;
            else settings.skin=apply?(int)p+1:0;
#if UNITY_EDITOR
            if(PreviewAllSkins){SavePreviewSkins();return true;}
#endif
            return Save();
        }

        static void Load(string root,ulong id)
        {
            owner=id;
            string account=id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            DirectoryPath=Path.Combine(root,"steam-v2",account);
            Progress=new SteamProgress{version=2};
            foreach(int v in new[]{2,1})
            foreach(string suffix in new[]{"",".bak"})
            {
                string file=Path.Combine(root,"steam-v"+v,account,"content.json"+suffix);
                if(!File.Exists(file))continue;
                try
                {
                    var value=JsonUtility.FromJson<SteamProgress>(File.ReadAllText(file));
                    if(value==null||value.version!=v)continue;
                    value.Validate();
                    Progress=value;
                    Progress.version=2;
                    if(v==1)Save();
                    return;
                }
                catch(Exception e){Debug.LogWarning("Steam content recovery "+e.GetType().Name);}
            }
        }
        public static bool Write(string name,byte[] bytes)
        {
            if(owner==0||ChangedAccount)return false;
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                string file=Path.Combine(DirectoryPath,name);
                File.WriteAllBytes(file+".tmp",bytes);
                if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");
                else File.Move(file+".tmp",file);
                return true;
            }
            catch(Exception e){Debug.LogWarning("Steam save "+e.GetType().Name);return false;}
        }
        public static bool Save()=>Write("content.json",System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(Progress)));

        public static void Start(bool testing)
        {
            if(testing){DefaultLanguage="koreana";Translate(DefaultLanguage);return;}
            Load(Application.persistentDataPath,0);
            UseDefault(GameText.SystemDefault());
            if(!Enabled)return;
            try
            {
                if(SteamAPI_InitFlat(new byte[1024])!=0){Debug.Log("BUNKOON_STEAM_OFFLINE");return;}
                initialized=true;
                utils=SteamAPI_SteamUtils_v011();
                user=SteamAPI_SteamUser_v023();
                apps=SteamAPI_SteamApps_v009();
                friends=SteamAPI_SteamFriends_v018();
                if(utils==IntPtr.Zero||user==IntPtr.Zero||apps==IntPtr.Zero||
                   SteamAPI_ISteamUtils_GetAppID(utils)!=AppId){Stop();return;}
                ulong id=SteamAPI_ISteamUser_GetSteamID(user);
                if(id==0){Stop();return;}
                Load(Application.persistentDataPath,id);
                LoadMilestones();
                UseDefault(Marshal.PtrToStringAnsi(SteamAPI_ISteamApps_GetCurrentGameLanguage(apps)));
                Refresh();
            }
            catch(Exception e){Fail(e);}
        }
        public static void Tick()
        {
            if(!initialized)return;
            try
            {
                SteamAPI_RunCallbacks();
                if(Time.unscaledTime>=refreshAt)Refresh();
                FlushMilestones();
            }
            catch(Exception e){Fail(e);}
        }
        public static void Refresh()
        {
            if(!initialized)return;
            refreshAt=Time.unscaledTime+2;
            try
            {
                if(SteamAPI_ISteamUser_GetSteamID(user)!=owner||SteamAPI_ISteamUtils_GetAppID(utils)!=AppId)
                {
                    ChangedAccount=true;
                    Stop();
                    return;
                }
                int mask=0;
                for(int i=0;i<Products.Length;i++)
                    if(SteamAPI_ISteamApps_BIsDlcInstalled(apps,Products[i]))mask|=1<<i;
                flags=mask;
                Connected=true;
            }
            catch(Exception e){Fail(e);}
        }
        public static void OpenStore(Pack p)
        {
            if(!Connected)return;
            uint id=Products[(int)p];
            if(friends!=IntPtr.Zero&&SteamAPI_ISteamUtils_IsOverlayEnabled(utils))
                SteamAPI_ISteamFriends_ActivateGameOverlayToStore(friends,id,0);
            else Application.OpenURL("https://store.steampowered.com/app/"+id+"/");
        }
        static void Fail(Exception e)
        {
            Debug.LogWarning("Steam unavailable "+e.GetType().Name);
            Stop();
        }
        public static void Stop()
        {
            FlushMilestones(true);
            Connected=false;
            flags=0;
            if(!initialized)return;
            initialized=false;
            SteamAPI_Shutdown();
        }
#if BUNKOON_STEAM_QA
        internal static void Fixture(string root,ulong id,int mask,string language="koreana")
        {
            Translate(language);
            Load(root,id);
            flags=mask;
            Connected=true;
        }
#endif
        const string Dll="steam_api64";
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int SteamAPI_InitFlat([Out] byte[] error);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void SteamAPI_Shutdown();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void SteamAPI_RunCallbacks();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamApps_v009();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamFriends_v018();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamUser_v023();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SteamAPI_SteamUtils_v011();
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern uint SteamAPI_ISteamUtils_GetAppID(IntPtr self);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern ulong SteamAPI_ISteamUser_GetSteamID(IntPtr self);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr SteamAPI_ISteamApps_GetCurrentGameLanguage(IntPtr self);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] [return:MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ISteamUtils_IsOverlayEnabled(IntPtr self);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] [return:MarshalAs(UnmanagedType.I1)] static extern bool SteamAPI_ISteamApps_BIsDlcInstalled(IntPtr self,uint id);
        [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void SteamAPI_ISteamFriends_ActivateGameOverlayToStore(IntPtr self,uint id,int flag);
    }
}
