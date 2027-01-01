using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class StageAudio
    {
        // VideoPlayer owns the playback clock. The preview bus controls only its output.
        AudioSource modePreview;
        bool previewPlaying,monitoringPreview;
        internal AudioSource ModePreviewSource
        {
            get
            {
                if(!modePreview)
                {
                    modePreview=Source(32);
                    previewVolume.Apply(modePreview,0);
                }
                return modePreview;
            }
        }

        internal void SetModePreviewPlaying(bool playing,bool monitor=false)
        {
            playing&=!muted;
            monitoringPreview=playing&&monitor;
            if(previewPlaying==playing||disposed||!modePreview)return;
            previewPlaying=playing;
            previewVolume.Apply(modePreview,playing?.5f:0);
        }

        // The camera frames the action to the right of the title. Let sounds
        // recede behind the logo and fade before the column wraps off screen.
        static float Presence(float x)
        {
            float distance=Abs(x-.27f);
            return SmoothStep(0,1,1-distance/.74f);
        }

        internal void TitleTank(float x,float speed,bool foreground)
        {
            float gain=Presence(x)*(foreground?.074f:.029f);
            TankLoops(x,gain,speed,false);
        }

        void TankLoops(float x,float gain,float speed,bool spatial)
        {
            if(gain<=0)return;
            float pitch=.89f+.83f*(speed-.84f);
            beds[(int)Bed.Tank].Add(gain,x,pitch,spatial);
            beds[(int)Bed.TankEngine].Add(gain*.44f,x,.87f+.52f*(speed-.84f),spatial);
        }

        internal void TitleStep(float x,int step,bool trailing)
        {
            float gain=Presence(x)*(trailing?.087f:.17f);
            if(gain<.012f)return;
            float pitch=1+.05f*Sin(step*2.41f);
            Emit(trailing?Fx.Gravel:Fx.Boot,gain,x,pitch,1,.045f);
        }

        internal void TitleShip(float x,float throttle,bool near)
        {
            float gain=Presence(x)*(near?1:.65f)*throttle;
            ShipLoops(x,throttle,gain,false);
        }

        void ShipLoops(float x,float throttle,float gain,bool spatial)
        {
            if(gain<=0)return;
            // Separate the low marine diesel from the faster tank engines.
            beds[(int)Bed.Frigate].Add(.064f*gain,x,.48f+.28f*throttle,spatial);
            beds[(int)Bed.Boat].Add(.079f*gain,x,.76f+.32f*throttle,spatial);
            beds[(int)(spatial?Bed.ShipSurf:Bed.Beach)].Add(.021f*gain,x,1+.09f*throttle,spatial);
        }

        internal void TitleRotor(float x,float size,float approach,float turn)
        {
            float gain=(.024f+.05f*Presence(x))*size*size*.47f;
            float pitch=1+.044f*approach-.055f*turn;
            beds[(int)Bed.Heli].Add(gain,x,pitch);
        }

        AudioSource titlePass;
        int passingFlight=-1;

        // Follow one formation per pass. Keep the short flyby transient
        // separate from the underlying turbine so it can pan across the mix.
        internal void TitleFlight(int flight,float x,float speed,bool incoming)
        {
            float focus=Clamp((x-.20f)*1.9f,-.8f,.8f);
            float pitch=.99f+.13f*focus+.032f*(speed-3.83f);
            beds[(int)Bed.Jet].Add(.039f*Presence(x),focus,pitch);
            if(incoming)
            {
                passingFlight=flight;
                titlePass.clip=effects[(int)Fx.Flyby];
                combatVolume.Apply(titlePass,.116f);
                titlePass.Play();
            }
            if(passingFlight!=flight)return;
            titlePass.panStereo=focus;
            titlePass.pitch=pitch;
        }
    }
}
