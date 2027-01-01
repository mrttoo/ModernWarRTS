using System.Collections.Generic;
using UnityEngine;

namespace Coast
{
    public sealed partial class StageAudio
    {
        // One local channel. A newer order replaces an unplayed one, never a warning.
        internal enum Priority { Selection, Report, Order, Alert, Critical, Guide, Evacuation, Result }
        readonly Dictionary<string,int> variants=new();
        readonly Dictionary<string,float> repeatAt=new();
        AudioSource radio;
        AudioSource nuclearSiren;
        int lastNuclearWarning=-1;
        bool radioMuted,radioPaused;
        float radioTime,quietUntil;
        Priority speaking;
        (string key,int count,Priority priority,float due,float expiry,float cooldown,float pitch) queued;

        public bool RadioMuted
        {
            get=>radioMuted;
            set
            {
                radioMuted=value;
                if(value)SilenceRadio();
            }
        }

        internal void SilenceRadio()
        {
            queued=default;
            radio.Stop();
            quietUntil=0;
        }

        void ResetRadio()
        {
            lastNuclearWarning=-1;
            if(nuclearSiren)nuclearSiren.Stop();
            SilenceRadio();
            repeatAt.Clear();
            radioPaused=false;
        }

        // One global alarm for overlapping missiles. Match by launch tick
        // because network snapshots can replace the strike objects.
        internal void NuclearWarning(StrategyMatch match,bool running)
        {
            int launch=-1,remaining=0;
            if(!match.Finished)
                foreach(var strike in match.strikes)
                    if(match.IncomingNuke(strike))
                    {
                        launch=Mathf.Max(launch,strike.start);
                        remaining=Mathf.Max(remaining,strike.Impact-match.Ticks);
                    }
            if(launch<0)
            {
                if(lastNuclearWarning<0)return;
                lastNuclearWarning=-1;
                if(nuclearSiren)nuclearSiren.Stop();
                if(queued.priority==Priority.Evacuation)queued=default;
                return;
            }
            if(!running||paused||disposed)return;
            if(launch!=lastNuclearWarning)
            {
                lastNuclearWarning=launch;
                if(!radio.isPlaying||speaking!=Priority.Evacuation)
                    Transmit("NuclearAlert",Priority.Evacuation,cooldown:0,delay:.24f);
            }
            if(muted)return;
            if(!nuclearSiren)
            {
                nuclearSiren=Source(9,true);
                nuclearSiren.clip=Load("Combat/NuclearSiren");
            }
            combatVolume.Apply(nuclearSiren,(radioVolume.Percent>0&&radio.isPlaying&&speaking==Priority.Evacuation?.14f:.43f)*
                Mathf.Clamp01(remaining/(Battle.Hz*.3f)));
            if(nuclearSiren.isPlaying)return;
            nuclearSiren.Play();
            if(Application.isBatchMode)Debug.Log("COAST_SIREN "+launch);
        }

        // Command planning freezes combat, but the player can still give orders.
        internal void PauseRadio(bool pause)
        {
            if(radioPaused==pause)return;
            radioPaused=pause;
            if(pause)radio.Pause();
            else radio.UnPause();
        }

        internal void UnitReply(string call,string action,float pitch=1)
        {
            if(action=="Select")Transmit(call+action,Priority.Selection,3,1.5f,.12f,pitch);
            else Transmit(call+action,count:action is "Move" or "Attack"?2:1,pitch:pitch);
        }

        internal void Transmit(string key,Priority priority=Priority.Order,int count=1,float cooldown=.8f,float delay=0,float pitch=1)
        {
            if(radioMuted||radioVolume.Percent==0||disposed||radioPaused)return;
            if(repeatAt.TryGetValue(key,out var nextTime)&&radioTime<nextTime)return;
            if(queued.key!=null&&queued.priority>priority)return;
            if(priority==Priority.Selection&&(radio.isPlaying||quietUntil>radioTime))return;
            if(priority>=Priority.Critical&&radio.isPlaying&&priority>speaking)SilenceRadio();
            float due=radioTime+delay;
            // Let the latest command survive a long crew response and its trailing gap.
            float lifetime=priority>=Priority.Alert?3f:1.2f;
            if(priority==Priority.Order&&speaking is (Priority.Selection or Priority.Order)&&radio.isPlaying)
                lifetime=2.4f;
            queued=(key,count,priority,due,due+lifetime,cooldown,pitch);
        }

        void MixRadio(float dt)
        {
            if(radioMuted||radioPaused)return;
            radioTime+=dt;
            if(radio.isPlaying)
            {
                quietUntil=radioTime+.12f;
                return;
            }
            if(queued.key==null||radioTime<queued.due||radioTime<quietUntil)return;
            var line=queued;
            queued=default;
            if(radioTime>line.expiry)return;
            string name=line.key;
            if(line.count>1)
            {
                variants.TryGetValue(name,out int last);
                int number=last%line.count+1;
                variants[name]=number;
                name+=number;
            }
            radio.clip=Load("Radio/"+name);
            radio.pitch=line.pitch;
            radioVolume.Apply(radio,line.priority==Priority.Evacuation?.85f:.69f);
            radio.Play();
            speaking=line.priority;
            repeatAt[line.key]=radioTime+line.cooldown;
            if(Application.isBatchMode)Debug.Log("COAST_RADIO "+name);
        }

        internal void ReportAttack(bool atBase)
        {
            if(!fighting||radioMuted||radioPaused)return;
            if(atBase)Transmit("BaseHit",Priority.Critical,2,14);
            else Transmit("UnderFire",Priority.Alert,2,23);
        }
    }

    public sealed partial class CoastGame
    {
        readonly HashSet<StrategyBase> ownedSites=new();
        bool firstContact;

        void UnitRadio(string action)
        {
            var lead=squad;
            if(lead==null||lead.team!=LocalSide||tutorialActive)return;
            var k=lead.kind;
            string call=lead.Support?"Support":Rules.Air(k)?"Air":Rules.Sea(k)?"Fleet":
                Rules.Indirect(k)?"Battery":k==Kind.Infantry?"Rifles":"Armor";
            sound.UnitReply(call,action);
        }

        void SelectionRadio()
        {
            if(tutorialActive)return;
            if(RallySelected)sound.Transmit("Base",StageAudio.Priority.Selection,2,2,.12f);
            else UnitRadio("Select");
        }

        void OrderRadio(string key,int variations=1)
        {
            if(!tutorialActive)sound.Transmit(key,count:variations);
        }

        // These exercises use the visual guide without a recorded line.
        static string LessonVoice(Drill step)=>step==Drill.Infantry?"NeedInfantry":
            step is Drill.SelectGroup or Drill.AutoOn or Drill.AutoAdd or Drill.AutoQuantity or
            Drill.AutoWait or Drill.AutoMove or Drill.AutoOff or Drill.AutoEnd?null:"Drill"+step;
        void TrainingRadio()
        {
            sound.SilenceRadio();
            if(LessonVoice(LessonAction) is string line)
                sound.Transmit(line,StageAudio.Priority.Guide,cooldown:0,delay:.28f);
        }
    }
}
