using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class StageAudio
    {
        readonly AudioSource[] music=new AudioSource[2];
        bool musicMuted,fighting;
        int active=-1,stage;
        float duck;
        internal const int DefaultPreviewMusicReduction=58;
        internal int PreviewMusicReduction {get;private set;}=DefaultPreviewMusicReduction;
        internal void SetPreviewMusicReduction(int percent)=>PreviewMusicReduction=Clamp(percent,0,100);

        public bool MusicMuted
        {
            get=>musicMuted;
            set
            {
                musicMuted=value;
                foreach(var v in music)v.mute=value;
            }
        }

        string StageScore=>stage.ToString("00");
        public void Plan(int number)
        {
            ResetRadio();
            SetPaused(false);
            StopCombat();
            stage=number;
            voices[(int)Lane.Stinger].Stop();
            voices[(int)Lane.Award].Stop();
            boss=arrived=warning=surge=fighting=false;
            ChangeScore(StageScore);
        }

        static AudioClip Load(string path)
        {
            var clip=Resources.Load<AudioClip>("Audio/"+path);
            if(!clip||clip.loadState==AudioDataLoadState.Failed)
                throw new System.InvalidOperationException("Audio clip unavailable: "+path);
            return clip;
        }

        void ChangeScore(string title)
        {
            if(active>=0&&GameText.T(music[active].clip.name)==title)return;
            active=active==0?1:0;
            var voice=music[active];
            voice.Stop();
            musicVolume.Apply(voice,0);
            voice.clip=Load("Score/"+title);
            voice.Play();
            if(Application.isBatchMode)Debug.Log("COAST_SCORE "+title);
        }

        const float MovementBoost=1.65f;
        // Motion beds share one source per sound family. More units increase
        // presence slightly, while their weighted centre follows the camera.
        enum Bed { Tank, Howitzer, AntiAir, Traverse, Frigate, Boat, Heli, Jet, Beach, PodDrive, HybridDrive, HeavyDrive, MortarDrive,
                   HunterDrive, EscortDrive, RaiderDrive, DroneDrive, TankEngine, ShipSurf, Count }
        sealed class MotionBed
        {
            public AudioSource source;
            public float volume,pan,speed,peak;
            public void Add(float gain,float position,float pitch,bool spatial=false)
            {
                // In battles, weight the pan by sound energy. A large group
                // of distant vehicles must not drown out a nearby vehicle.
                if(spatial)
                {
                    peak=Max(peak,gain);
                    gain*=gain;
                }
                volume+=gain;
                pan+=gain*position;
                speed+=gain*pitch;
            }
            public void Mix(float dt,bool pause,VolumeBus bus)
            {
                if(!pause)
                {
                    float target=peak>0?Min(Sqrt(volume),1.65f*peak):volume;
                    const float knee=.089f;
                    if(target>knee)target=knee+.041f*(1-Exp((knee-target)*6));
                    if(peak>0)target*=MovementBoost; // Spatial units only, excluding title and ambient loops.
                    float current=bus.Level(source);
                    float lerp=1-Exp(-dt*(target>current?12:6));
                    bus.Apply(source,Lerp(current,target,lerp));
                    if(volume>0)
                    {
                        source.panStereo=Lerp(source.panStereo,pan/volume,lerp);
                        source.pitch=Lerp(source.pitch,speed/volume,lerp);
                    }
                    if(source.volume>.001f)
                    {
                        if(!source.isPlaying)source.Play();
                    }
                    else if(source.isPlaying)source.Stop();
                }
                volume=pan=speed=peak=0;
            }
        }
        readonly MotionBed[] beds=new MotionBed[(int)Bed.Count];

        void BedSource(Bed bed,Fx fx)
        {
            var v=Source(170,true);
            v.volume=0;
            v.clip=effects[(int)fx];
            beds[(int)bed]=new MotionBed{source=v};
        }

        internal void Motion(Kind kind,float pan,float gain,float speed,float angularSpeed,float bank,float approach)
        {
            switch(kind)
            {
                case Kind.Repair:
                case Kind.Artillery:
                case Kind.Rocket:
                case Kind.Mortar:
                case Kind.Heavy:
                case Kind.Hybrid:
                case Kind.Destroyer:
                case Kind.Raider:
                case Kind.Tank:
                case Kind.AA:
                    var (road,pitch)=kind switch
                    {
                        Kind.Raider=>(Bed.RaiderDrive,.91f),
                        Kind.Destroyer=>(Bed.HunterDrive,.81f),
                        Kind.Rocket=>(Bed.PodDrive,.88f),
                        Kind.Hybrid=>(Bed.HybridDrive,.88f),
                        Kind.Heavy=>(Bed.HeavyDrive,.88f),
                        Kind.Mortar=>(Bed.MortarDrive,.88f),
                        Kind.Artillery=>(Bed.Howitzer,.61f),
                        Kind.AA=>(Bed.AntiAir,1.02f),
                        _=>(Bed.Tank,.79f)
                    };
                    if(road==Bed.Tank)TankLoops(pan,.074f*speed*gain,.84f*Max(.6f,speed),true);
                    else beds[(int)road].Add(.083f*speed*gain,pan,pitch+speed*.165f,true);
                    float traverse=Clamp01(Abs(angularSpeed)/90);
                    if(traverse>.07f)beds[(int)Bed.Traverse].Add(.051f*traverse*gain,pan,.55f+.52f*traverse,true);
                    break;
                case Kind.Escort:
                    beds[(int)Bed.EscortDrive].Add(.034f*speed*gain,pan,.84f+.21f*speed,true);
                    goto case Kind.Frigate;
                case Kind.Frigate:
                case Kind.Boat:
                    ShipLoops(pan,speed,gain*speed,true);
                    break;
                case Kind.Drone:
                    beds[(int)Bed.DroneDrive].Add((.042f+.022f*speed)*gain,pan,.91f+.15f*speed+.06f*Abs(bank),true);
                    break;
                case Kind.Heli:
                    beds[(int)Bed.Heli].Add((.066f+.025f*speed)*gain,pan,1+.044f*approach-.055f*bank,true);
                    break;
                case Kind.Fighter:
                    beds[(int)Bed.Jet].Add((.023f+.023f*speed)*gain,pan,.88f+.12f*speed+.11f*approach,true);
                    break;
            }
        }

        public void UpdateMix(float realDelta,float battleTime)
        {
            if(disposed)return;
            MixMovement();
            MixRadio(realDelta);
            if(!muted&&!paused&&fighting)Flush(battleTime);
            MixCombatVoices();
            if(stage>=6&&!muted)beds[(int)Bed.Beach].Add(fighting?.036f:.064f,0,1);
            foreach(var bed in beds)bed.Mix(realDelta,paused,combatVolume);
            duck=MoveTowards(duck,0,realDelta*1.7f);
            float level=paused?.079f:fighting?.241f:.153f;
            if(warning&&fighting&&!muted)level*=.76f;
            bool speakingNow=radioVolume.Percent>0&&radio.isPlaying;
            if(speakingNow)level*=.48f;
            // Lower only the current mix, never the saved music slider or its restore value.
            bool reduceForPreview=previewPlaying&&previewVolume.Percent>0&&PreviewMusicReduction>0&&!MasterMuted&&MasterPercent>0;
            if(reduceForPreview)level*=(100-PreviewMusicReduction)*.01f;
            // Follow the settings sliders in both directions, including the zero endpoint.
            float rate=monitoringPreview ? 3.2f : (duck>0||speakingNow||reduceForPreview ? .98f : .235f);
            for(int i=0;i<2;i++)
            {
                var voice=music[i];
                if(!voice.clip)continue;
                float target=i==active?level*(1-duck):0;
                float current=MoveTowards(musicVolume.Level(voice),target,realDelta*rate);
                musicVolume.Apply(voice,current);
                if(i!=active&&current<=0)
                {
                    voice.Stop();
                    voice.clip=null;
                }
            }
        }
    }
}
