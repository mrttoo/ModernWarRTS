using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Coast
{
    public sealed partial class StageAudio : IDisposable
    {
        enum Lane { Controls, Stinger, Warning, Cash, Movement, Award, Timer, Count }
        enum Cue { Click, Select, Purchase, Place, Combine, Merge, Launch, Win, Loss, BossAlert, BossArrival, Chart, Beacon, Sealed, Secured, Brief, PersonalBest, FastestClear, RecordTick, Count }
        readonly AudioSource[] voices = new AudioSource[(int)Lane.Count];
        readonly AudioClip[] clips = new AudioClip[(int)Cue.Count];
        readonly double[] next = new double[(int)Lane.Count];
        readonly GameObject root;
        int tick=-1;
        bool muted,paused,boss,arrived,warning,surge,disposed;

        // Keep fades and spatial attenuation independent of the player's slider.
        // Changing a bus also updates long-running or paused sounds immediately.
        internal sealed class VolumeBus
        {
            internal readonly string key;
            readonly Dictionary<AudioSource,float> levels=new();
            float masterGain=1;
            float Gain=>masterGain*(Percent*.01f);
            internal int Percent {get;private set;}=100;
            internal int Restore {get;private set;}=100;
            internal VolumeBus(string key)=>this.key=key;
            internal void Set(int percent)
            {
                Percent=Mathf.Clamp(percent,0,100);
                if(Percent>0)Restore=Percent;
                Refresh();
            }
            internal void SetMasterGain(float gain)
            {
                masterGain=gain;
                Refresh();
            }
            void Refresh()
            {
                float gain=Gain;
                foreach(var pair in levels)pair.Key.volume=pair.Value*gain;
            }
            internal float Level(AudioSource source)=>levels.TryGetValue(source,out float value)?value:0;
            internal void Apply(AudioSource source,float level)
            {
                levels[source]=level;
                source.volume=level*Gain;
            }
        }
        internal readonly VolumeBus combatVolume=new("CoastVolume.Combat");
        internal readonly VolumeBus musicVolume=new("CoastVolume.Music");
        internal readonly VolumeBus radioVolume=new("CoastVolume.Radio");
        internal readonly VolumeBus uiVolume=new("CoastVolume.UI");
        internal readonly VolumeBus previewVolume=new("CoastVolume.Preview");
        internal readonly VolumeBus[] volumeBuses;
        internal int MasterPercent {get;private set;}=100;
        internal bool MasterMuted {get;private set;}

        // Mute only the output. Keep the sliders, fades and playback positions intact.
        internal void SetMaster(int percent,bool mute)
        {
            MasterPercent=Mathf.Clamp(percent,0,100);
            MasterMuted=mute;
            float gain=mute?0:MasterPercent*.01f;
            foreach(var bus in volumeBuses)bus.SetMasterGain(gain);
            if(gain==0)StopPreview();
        }

        AudioSource combatPreview,radioPreview,videoSample;

        internal void PreviewVolume(VolumeBus bus)
        {
            StopPreview();
            if(monitoringPreview||bus.Percent==0||MasterMuted||MasterPercent==0)return;
            if(bus==uiVolume)SelectCard();
            else if((bus==combatVolume||bus==previewVolume)&&!muted)
            {
                // Each sample belongs to just one bus, even after switching sliders.
                ref var sample=ref (bus==previewVolume?ref videoSample:ref combatPreview);
                if(!sample)sample=Source(24);
                sample.clip=effects[(int)Fx.Rifle];
                bus.Apply(sample,.25f);
                sample.Play();
            }
            else if(bus==radioVolume&&!radioMuted)
            {
                if(!radioPreview)radioPreview=Source(24);
                if(!radioPreview.clip)radioPreview.clip=Load("Radio/Check");
                bus.Apply(radioPreview,.69f);
                radioPreview.Play();
            }
        }
        internal void StopPreview()
        {
            if(combatPreview)combatPreview.Stop();
            if(videoSample)videoSample.Stop();
            if(radioPreview)radioPreview.Stop();
        }

        AudioSource Source(int priority,bool loop=false)
        {
            var source=root.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=0;
            source.dopplerLevel=0;
            source.loop=loop;
            source.priority=priority;
            return source;
        }

        public StageAudio(GameObject host)
        {
            volumeBuses=new[]{combatVolume,musicVolume,radioVolume,uiVolume,previewVolume};
            root = new GameObject("Stage audio");
            root.transform.SetParent(host.transform, false);
            radio=Source(8);
            for(int i=0;i<voices.Length;i++)voices[i]=Source(24);
            for(int i=0;i<clips.Length;i++)clips[i]=Load("Menu/"+(Cue)i);
            CreateBattleSources();
            for(int i=0;i<2;i++)music[i]=Source(40,true);
        }

        public bool Muted
        {
            get=>muted;
            set
            {
                muted=value;
                if(!value)return;
                SetModePreviewPlaying(false);
                foreach(var voice in voices)voice.Stop();
                Array.Clear(next,0,next.Length);
                StopCombat();
            }
        }

        public void SetPaused(bool value)
        {
            if(paused==value)return;
            paused=value;
            if(nuclearSiren)
            {
                if(value)nuclearSiren.Pause();
                else nuclearSiren.UnPause();
            }
            foreach(var voice in strikeVoices.Values)
            {
                if(value)voice.Pause();
                else voice.UnPause();
            }
            if(value)battlePass.Pause();
            else battlePass.UnPause();
            foreach(var v in pool)
            {
                if(value)v.source.Pause();
                else v.source.UnPause();
            }
            for(int i=1;i<voices.Length;i++)
            {
                if(value)voices[i].Pause();
                else voices[i].UnPause();
            }
            foreach(var loop in beds)
            {
                if(value)loop.source.Pause();
                else loop.source.UnPause();
            }
        }

        public void Click()=>Play(Lane.Controls,Cue.Click,.19f,.048);
        public void SelectCard()=>Play(Lane.Controls,Cue.Select,.104f,.06,force:true);
        public void Purchase()=>Play(Lane.Cash,Cue.Purchase,.28f,.05,force:true);
        public void Place(float pan)=>Play(Lane.Movement,Cue.Place,.32f,.05,pan,force:true);
        public void Combine()=>Play(Lane.Controls,Cue.Combine,.075f,.07,force:true);
        public void Merge()=>Play(Lane.Stinger,Cue.Merge,.45f,.25,force:true);
        public void Chart(bool cleared)
        {
            Play(Lane.Stinger,cleared?Cue.Secured:Cue.Chart,.27f,.1,force:true);
        }
        public void Beacon(bool locked)=>Play(Lane.Controls,locked?Cue.Sealed:Cue.Beacon,.19f,.04,force:true);
        public void Brief()=>Play(Lane.Stinger,Cue.Brief,.24f,.08,force:true);
        public void PersonalBest()=>Play(Lane.Award,Cue.PersonalBest,.36f,0,force:true);
        public void FastestClear()=>Play(Lane.Award,Cue.FastestClear,.32f,0,force:true);
        public void RecordTick(int seconds)
        {
            if(paused)return;
            float pitch=seconds<=3?1.12f+(3-seconds)*.12f:1;
            Play(Lane.Timer,Cue.RecordTick,seconds<=3?.37f:.28f,0,pitch:pitch,force:true);
        }
        public void Launch()
        {
            StopCombat();
            tick=-1;
            if(boss)ChangeScore(StageScore);
            paused=boss=arrived=warning=surge=false;
            fighting=true;
            voices[(int)Lane.Movement].Stop();
            Play(Lane.Stinger,Cue.Launch,.35f,.3,force:true);
        }

        public void Result(bool win)
        {
            ResetRadio();
            Transmit(win?"Win":"Loss",Priority.Result,2,delay:.32f);
            fighting=false;
            ResetMovement();
            voices[(int)Lane.Warning].Stop();
            voices[(int)Lane.Timer].Stop();
            pending.Clear();
            duck=.53f;
            Play(Lane.Stinger,win?Cue.Win:Cue.Loss,.34f,.5,force:true);
        }

        void Play(Lane lane, Cue cue, float gain, double interval, float pan = 0, float pitch = 1, bool force = false)
        {
            if (disposed || muted) return;
            int index = (int)lane;
            double now = AudioSettings.dspTime;
            if (!force && now < next[index]) return;
            var voice = voices[index];
            voice.clip = clips[(int)cue];
            (lane==Lane.Warning?combatVolume:uiVolume).Apply(voice,gain);
            voice.pitch = pitch;
            voice.panStereo = pan;
            voice.Play();
            next[index] = now + interval;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            StopCombat();
            if (root) Object.Destroy(root);
        }
    }
}
