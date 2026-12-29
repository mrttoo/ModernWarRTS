using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        string testAudioPrefix;
        const string MasterVolumeKey="CoastVolume.Master";
        const string MasterMuteKey="CoastVolume.MasterMuted";
        void LoadAudio()
        {
            if(testing&&testAudioPrefix==null)
            {
                sound.Muted=sound.RadioMuted=sound.MusicMuted=true;
                return;
            }
            sound.SetMaster(PlayerPrefs.GetInt(testAudioPrefix+MasterVolumeKey,100),
                PlayerPrefs.GetInt(testAudioPrefix+MasterMuteKey,0)==1);
            // Previous releases used one effects switch for both battle and interface sounds.
            int muted=PlayerPrefs.GetInt(testAudioPrefix+"CoastMuted");
            foreach(var bus in sound.volumeBuses)
            {
                int off=bus==sound.musicVolume?PlayerPrefs.GetInt(testAudioPrefix+"CoastMusicMuted",muted):
                    bus==sound.radioVolume?PlayerPrefs.GetInt(testAudioPrefix+"CoastRadioMuted",muted):muted;
                bus.Set(PlayerPrefs.GetInt(testAudioPrefix+bus.key,off==1?0:100));
            }
        }
        void SaveAudio()
        {
            if(testing&&testAudioPrefix==null)return;
            PlayerPrefs.SetInt(testAudioPrefix+MasterVolumeKey,sound.MasterPercent);
            PlayerPrefs.SetInt(testAudioPrefix+MasterMuteKey,sound.MasterMuted?1:0);
            foreach(var bus in sound.volumeBuses)PlayerPrefs.SetInt(testAudioPrefix+bus.key,bus.Percent);
            PlayerPrefs.Save();
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
        static extern int RegGetValue(IntPtr root,string path,string name,uint flags,
            IntPtr type,out int value,ref uint size);
#endif
        // Unity keys Windows preferences by product name. Read only gameplay
        // and audio integers from the previous release, leaving its data intact.
        static void ImportCampaignSettings()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            const string done="Bunkoon.SettingsImported";
            if(PlayerPrefs.HasKey(done))return;
            const string path=@"Software\DefaultCompany\ModernWarRTS";
            var currentUser=new IntPtr(unchecked((int)0x80000001));
            foreach(string key in new[]{MissionKey,ClearKey,CampaignLevelKey,LessonKey,
                "CoastMuted","CoastMusicMuted","CoastRadioMuted"})
            {
                if(PlayerPrefs.HasKey(key))continue;
                uint hash=5381;
                foreach(char c in key)hash=unchecked(hash*33^c);
                foreach(string name in new[]{key,key+"_h"+hash})
                {
                    uint size=4;
                    const uint dword=0x10;
                    if(RegGetValue(currentUser,path,name,dword,IntPtr.Zero,out int value,ref size)!=0)continue;
                    PlayerPrefs.SetInt(key,value);
                    break;
                }
            }
            PlayerPrefs.SetInt(done,1);
            PlayerPrefs.Save();
#endif
        }
    }
}
