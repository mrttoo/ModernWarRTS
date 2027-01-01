using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        Transform[] torsos,shins,boots;
        const float Bone=.071f;
        internal const float VolleyDelay=.052f,Stride=.315f,MarchOffset=.37f;
        internal Transform Rotor=>rotor;
        Transform[] slides;
        internal const int FlakRounds=6;
        internal Vector3 FlakTip(int index)=>slides[index&1].TransformPoint(.555f,.384f,(index&1)==0?-.159f:.159f);
        float barrelPitch;
        internal void AimFlak(Vector3 target,float pitchStep=180)
        {
            var local=turret.parent.InverseTransformPoint(target)-turret.localPosition;
            turret.localRotation=Quaternion.Euler(0,Atan2(-local.z,local.x)*Rad2Deg,0);
            var hinge=new Vector3(.038f,.116f,0);
            var line=turret.InverseTransformPoint(target)-hinge;
            float elevation=Atan2(line.y,Max(.001f,line.x))-Atan(.535f);
            // The hybrid mount can depress below the horizontal for close ground targets.
            float desired=Clamp(elevation*Rad2Deg,kind==Kind.Hybrid?-37:-28,58);
            barrelPitch=MoveTowards(barrelPitch,desired,pitchStep);
            gun.localRotation=Quaternion.Euler(0,0,barrelPitch);
            gun.localPosition=hinge-gun.localRotation*hinge;
        }

        // Each breech has one full return stroke before the same side fires again.
        (float left,float right) FlakRecoil(Vector3 axis,float age)
        {
            const float cycle=2*VolleyDelay;
            static float Stroke(float t)
            {
                if(t<0||t>=FlakRounds*VolleyDelay)return 0;
                float phase=Repeat(t,cycle)/cycle;
                return phase<.29f?1-Pow(1-phase/.29f,2):SmoothStep(1,0,(phase-.29f)/.71f);
            }
            float left=Stroke(age),right=Stroke(age-VolleyDelay);
            slides[0].localPosition=-axis*(.102f*left);
            slides[1].localPosition=-axis*(.102f*right);
            return (left,right);
        }
        internal const float PodDelay=.18f;
        internal Vector3 Tube(int i)=>gun.TransformPoint(muzzlePoint+
            Vector3.forward*((i-1)*.176f)+new Vector3(-.89f,1,0).normalized*(i==1?.085f:0));
        internal Vector3 Battery(int i,float side)=>cannons[i].TransformPoint(i<2?
            new Vector3(.979f,.282f,.143f*side):new Vector3(.369f,.299f,side*.16f));
        internal Vector3 BatteryAxis(int i)=>cannons[i].right;
        internal void IceMounts(float time,float charge,bool surge)
        {
            radar.localRotation=Quaternion.Euler(0,time*(surge?94:28),0);
            for(int i=2;i<4;i++)
            {
                float angle=21+32*charge;
                var rot=Quaternion.Euler(0,0,angle);
                cannons[i].localRotation=rot;
                cannons[i].localPosition=Vector3.up*.22f-rot*(Vector3.up*.22f);
            }
        }
        internal Vector3 Bore(int member)
        {
            if(kind==Kind.Infantry)return rifles[member].right;
            if(kind==Kind.Boss)return cannons[0].right;
            if(!gun)return body.right;
            if(HasDeckGun(kind))return gun.TransformVector(DeckAxis).normalized;
            float elevation=kind switch{Kind.Artillery or Kind.Mortar or Kind.Rocket=>.89f, Kind.AA or Kind.Hybrid=>.535f,_=>0};
            return gun.TransformVector(1,elevation,0).normalized;
        }
        internal static bool IsHeavyCannon(Kind k)=>k is Kind.Heavy or Kind.Destroyer;
        internal static bool IsCannon(Kind k)=>k is Kind.Tank or Kind.Artillery||IsHeavyCannon(k);
        internal static bool HasDeckGun(Kind k)=>k is Kind.Frigate or Kind.Escort or Kind.Boat;
        Vector3 DeckAxis=>new Vector3(1,kind==Kind.Escort?.089f/.232f:.039f/.263f,0).normalized;
        internal Vector3 OtherDeckMuzzle=>gun.TransformPoint(muzzlePoint-Vector3.forward*.146f);
        internal void AimDeckGun(Vector3 target)
        {
            // Correct for the hull's unequal length and beam, including wave tilt.
            var local=body.InverseTransformPoint(target)-turret.localPosition;
            turret.localRotation=Quaternion.Euler(0,Atan2(-local.z,local.x)*Rad2Deg,0);
        }
        internal static float Kick(float age,float recovery,Kind weapon=Kind.Count)
        {
            if(IsCannon(weapon)||HasDeckGun(weapon))
            {
                // The hydraulic buffer arrests the slide before the recuperator
                // returns it to battery. Leave the first frame at full extension.
                float end=weapon switch{Kind.Artillery=>.64f,Kind.Tank=>.46f,Kind.Frigate=>.56f,
                    Kind.Escort=>.39f,Kind.Boat=>.34f,Kind.Heavy=>.68f,Kind.Destroyer=>.61f,_=>.54f};
                if(age<0||age>=end)return 0;
                if(age<.065f)return 1-Pow(1-age/.065f,2);
                return SmoothStep(1,0,(age-.10f)/(end-.10f));
            }
            if(age<0||age>=recovery)return 0;
            const float hit=.045f;
            if(age<hit)return 1-Pow(1-age/hit,3);
            return SmoothStep(1,0,(age-hit)/(recovery-hit));
        }
        const float FootOffset=.046f;
        internal int Marchers=>soldiers.Length;
        internal Vector3 MarchLanding(int member,int step)
        {
            var soldier=soldiers[member];
            var sole=new Vector3(.25f*Stride+.014f,0,(step&1)==0?-FootOffset:FootOffset);
            return soldier.localPosition+soldier.localRotation*sole;
        }

        void March(float time,float move,float aim,float distance,float ready,float age,float pitch)
        {
            const float stride=Stride;
            for(int i=0;i<soldiers.Length;i++)
            {
                float phase=Repeat(distance/stride+i*MarchOffset,1);
                float roll=Sin(phase*PI*2)*move;
                bool medic=kind==Kind.Medic;
                float kick=medic?0:Kick(age-i*VolleyDelay,.203f);
                float breath=Sin(time*3.8f+i*2.1f)*(1-move);
                // The pelvis follows the planted foot. Shoulders counter-rotate
                // while the stock stays pressed into the shoulder through recoil.
                float hip=.151f-.012f*ready-.008f*kick-.012f*move+.009f*roll*roll;
                soldiers[i].localRotation=Quaternion.Euler(0,aim*.54f,0);
                torsos[i].localPosition=new Vector3(-kick*.009f,hip+.002f*breath,.01f*roll);
                float lean=-9*move-5*ready+5*kick+breath;
                torsos[i].localRotation=Quaternion.Euler(3*roll,aim*.46f-6*roll,lean);
                if(medic)
                {
                    rifles[i].localPosition=new Vector3(0,.083f+.002f*roll,0);
                    rifles[i].localRotation=Quaternion.Euler(0,2*roll,-lean*.4f);
                }
                else
                {
                    rifles[i].localPosition=new Vector3(.003f*roll-.019f*kick,.083f+.005f*ready-.006f*move,0);
                    rifles[i].localRotation=Quaternion.Euler(0,4*roll,
                        -14*move+pitch*ready-lean*.85f+8*kick+1.6f*roll);
                }
                for(int j=0;j<2;j++)
                {
                    int index=i*2+j;
                    float side=j==0?-1:1;
                    float step=Repeat(phase+j*.5f,1);
                    float swing=Clamp01((step-.5f)*2);
                    float lift=Sin(swing*PI)*move;
                    float x=step<.5f?.25f-step:SmoothStep(-.25f,.25f,swing);
                    float reach=Lerp(side*(.037f+.015f*ready),x*stride,move);
                    if(detailTier==2)
                    {
                        // The map mesh has one rigid leg, no separate shin or boot.
                        legs[index].SetLocalPositionAndRotation(
                            new Vector3(0,hip+.024f*lift,side*(FootOffset+.01f*ready)),
                            Quaternion.Euler(0,0,Atan2(reach,hip)*Rad2Deg));
                        continue;
                    }
                    float drop=hip-.031f-.051f*lift;
                    float bend=Acos(Clamp01(Sqrt(reach*reach+drop*drop)/(2*Bone)))*Rad2Deg;
                    float thigh=Atan2(reach,drop)*Rad2Deg+bend;
                    legs[index].localPosition=new Vector3(0,hip,side*(FootOffset+.01f*ready));
                    legs[index].localRotation=Quaternion.Euler(0,0,thigh);
                    shins[index].localRotation=Quaternion.Euler(0,0,-2*bend);
                    boots[index].localRotation=Quaternion.Euler(0,0,2*bend-thigh+lift*(swing*43-30));
                }
            }
        }
        void BatteryMotion(float time,float speed,Quaternion yaw,float distance,float pitch,float bank,float age,float recoil)
        {
            bool heavy=kind==Kind.Heavy||kind==Kind.Destroyer, flak=kind==Kind.Hybrid, pod=kind==Kind.Rocket;
            float phase=distance*(heavy?16:25);
            float bump=(Sin(phase)+.44f*Sin(phase*2.47f))*speed;
            float rock=Sin(phase*.72f)*speed;
            float shock=age<.8f?Sin(age*19)*Exp(-age*5):0;
            float roll=0;
            float setback=0;
            Vector3 hinge,axis;
            if(flak)
            {
                hinge=new(.038f,.116f,0);
                axis=new Vector3(1,.535f,0).normalized;
                var (left,right)=FlakRecoil(axis,age);
                roll=(left-right)*3;
                recoil=(left+right)*.42f;
                pitch+=recoil*2-speed*11;
                radar.localRotation=Quaternion.Euler(0,time*213,0);
            }
            else if(heavy)
            {
                hinge=new(.21f,.094f,0);
                axis=Vector3.right;
                setback=(kind==Kind.Destroyer?.31f:.268f)*recoil;
                pitch+=1.8f*shock-.73f*bump;
            }
            else
            {
                hinge=new(0,.26f,0);
                axis=new Vector3(1,.89f,0).normalized;
                if(pod)
                {
                    float first=Kick(age,.163f),last=Kick(age-PodDelay*2,.163f);
                    recoil=first+Kick(age-PodDelay,.163f)+last;
                    roll=(last-first)*3.3f;
                    setback=.031f*recoil;
                    pitch+=recoil*2.6f-speed*24;
                }
                else
                {
                    setback=.108f*recoil;
                    pitch+=4*shock-speed*21;
                }
            }
            // Keep the track contact plane planted. Let the hull heave and
            // pitch around the firing direction, even with the turret abeam.
            suspension.localPosition=Vector3.up*(bump*.009f-recoil*.012f)-
                yaw*Vector3.right*(recoil*(heavy?.053f:.014f));
            suspension.localRotation=Quaternion.Euler(rock*1.38f+bank*(heavy?2:4),0,bump*1.7f)
                *yaw*Quaternion.Euler(roll,0,shock*(heavy?7.6f:2.8f))*Quaternion.Inverse(yaw);
            turret.localRotation=yaw;
            var elevation=Quaternion.Euler(0,0,pitch);
            gun.localRotation=elevation;
            gun.localPosition=hinge-elevation*(hinge+axis*setback);
        }
        void Traverse(float time,float move,Quaternion yaw,float distance,float turn,float pitch,
                      float bank,bool hold,float age,float recoil)
        {
            Roll(distance,turn);
            if(kind is Kind.Rocket or Kind.Mortar or Kind.Heavy or Kind.Destroyer or Kind.Hybrid)
            {
                BatteryMotion(time,move,yaw,distance,pitch,bank,age,recoil);
                return;
            }
            bool siege=Rules.Indirect(kind);
            float rough=Sin(distance*47)*move;
            float settle=age<.62f?Sin(age*24)*Exp(-age*7):0;
            Vector3 axis=kind switch
            {
                Kind.Artillery or Kind.Mortar or Kind.Rocket=>new Vector3(1,.89f,0).normalized,
                Kind.AA or Kind.Hybrid=>new Vector3(1,.535f,0).normalized,
                _=>Vector3.right
            };
            Vector3 hinge=kind switch
            {
                Kind.Artillery or Kind.Mortar or Kind.Rocket=>new Vector3(.079f,.11f,0),
                Kind.AA or Kind.Hybrid=>new Vector3(.038f,.116f,0),
                _=>new Vector3(.21f,.094f,0)
            };
            var kickDirection=yaw*axis;
            suspension.localPosition=-kickDirection*(recoil*(siege?.031f:.019f))+Vector3.up*(rough*.004f);
            suspension.localRotation=Quaternion.Euler(bank*2.2f+.39f*rough,0,.74f*rough)
                *yaw*Quaternion.Euler(0,0,settle*(siege?5.3f:3))*Quaternion.Inverse(yaw);
            turret.localRotation=yaw;
            Quaternion elevation=Quaternion.Euler(0,0,pitch+settle*(siege?3.5f:1.1f)-rough*.59f);
            gun.localRotation=elevation;
            if(kind==Kind.AA)
            {
                gun.localPosition=hinge-elevation*hinge;
                FlakRecoil(axis,age);
            }
            else gun.localPosition=hinge-elevation*(hinge+axis*recoil*(siege?.235f:kind==Kind.Tank?.17f:.035f));
            if(stabilizers&&stabilizers.gameObject.activeSelf!=hold)stabilizers.gameObject.SetActive(hold);
            if(radar)radar.localRotation=Quaternion.Euler(0,time*150,0);
        }
    }
}
