using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class StageAudio
    {
        internal bool MotionEnabled=>!muted&&!paused&&!disposed;
        struct StepSound
        {
            public float gain,pan,pitch;
        }
        readonly StepSound[] footfalls=new StepSound[2];

        internal void MarchContact(float gain,float pan,int step,int member)
        {
            // Let the closest boot and gravel contacts win a crowded frame.
            bool gravel=member==1||member==0&&(step&1)!=0;
            int index=gravel?1:0;
            float level=gain*(gravel?.087f:.17f)*(member==0?1:.74f);
            if(level<.007f||level<=footfalls[index].gain)return;
            footfalls[index]=new StepSound{gain=level,pan=pan,pitch=1+.05f*Sin(step*2.41f+member)};
        }

        AudioSource battlePass;
        int passingJet=-1;
        double nextPass;
        struct Pass
        {
            public int id;
            public float gain,pan,pitch,eta;
        }
        Pass candidate;

        internal void FighterPass(int id,float gain,float pan,float approach,float eta,float missSquared)
        {
            // Follow the current aircraft through closest approach. A new pass
            // starts early enough for the recording's crest to line up with it.
            if(passingJet!=id&&(passingJet>=0||gain<.09f||eta<.15f||eta>1.25f||
                missSquared>16||gain<=candidate.gain))return;
            candidate=new Pass{id=id,gain=gain,pan=pan,pitch=.99f+.13f*approach,eta=eta};
        }

        void ResetMovement()
        {
            battlePass.Stop();
            nextPass=0;
            passingJet=-1;
            candidate=default;
            footfalls[0]=footfalls[1]=default;
        }

        void MixMovement()
        {
            if(!MotionEnabled)return;
            for(int i=0;i<footfalls.Length;i++)
            {
                var step=footfalls[i];
                if(step.gain==0)continue;
                // Travel orders can change at any time. Skip the quiet lead-in
                // instead of playing a predicted step that may be cancelled.
                Emit(i==0?Fx.Boot:Fx.Gravel,step.gain*MovementBoost,step.pan,step.pitch,1,.065f,i==0?.16f:.105f);
                footfalls[i]=default;
            }
            if(passingJet>=0&&(!battlePass.isPlaying||candidate.gain==0))
            {
                battlePass.Stop();
                passingJet=-1;
            }
            if(candidate.gain>0)
            {
                combatVolume.Apply(battlePass,.116f*candidate.gain*MovementBoost);
                battlePass.panStereo=candidate.pan;
                battlePass.pitch=candidate.pitch;
                double now=AudioSettings.dspTime;
                if(passingJet<0&&now>=nextPass&&candidate.eta>0)
                {
                    passingJet=candidate.id;
                    nextPass=now+2.2;
                    battlePass.time=Max(0,1.25f-candidate.eta);
                    battlePass.Play();
                }
            }
            candidate=default;
        }
    }
}
