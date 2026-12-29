using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    // The sea shader and hulls use the same wave fronts, world scale and clock.
    internal static class SeaWaves
    {
        static readonly Vector4 kx=new(.68f,1.3f,.65f,2.86f), kz=new(.42f,-.61f,1.75f,.8f);
        static readonly Vector4 frequency=new(1.09f,1.43f,1.68f,2.16f), height=new(.034f,.023f,.018f,.012f);
        static float density;
        public static void Configure(float radius)
        {
            density=1.37f/radius;
            Shader.SetGlobalFloat("_WaterScale",density);
            Shader.SetGlobalVector("_WaveX",kx);
            Shader.SetGlobalVector("_WaveZ",kz);
            Shader.SetGlobalVector("_WaveRate",frequency);
            Shader.SetGlobalVector("_WaveHeight",height);
        }

        public static float Height(Vector3 p,float time)
        {
            var phase=kx*(p.x*density)+kz*(p.z*density)-frequency*time;
            return (height.x*Sin(phase.x)+height.y*Sin(phase.y)+height.z*Sin(phase.z)+height.w*Sin(phase.w))/density;
        }
    }

    sealed partial class StageView
    {
        void Sail(Actor a,float length,float beam,float now,bool sailing)
        {
            Vector3 p=a.T.position,axis=a.T.right,side=a.T.forward;
            float scale=a.T.localScale.x;
            float fore=length*.71f,across=beam*.9f;
            float bow=SeaWaves.Height(p+axis*fore,clock);
            float stern=SeaWaves.Height(p-axis*fore,clock);
            float port=SeaWaves.Height(p+side*across,clock);
            float starboard=SeaWaves.Height(p-side*across,clock);
            // Model +X is the bow. Sample across the footprint so a long hull
            // bridges the short crests. Keep targeting and picking on the flat root.
            float response=a.kind==Kind.Boat?1.18f:1;
            float pitch=Atan2(bow-stern,2*fore)*Rad2Deg*.94f*response;
            float roll=Atan2(starboard-port,2*across)*Rad2Deg*1.58f*response;
            float lift=(bow+stern+port+starboard)*.25f;
            var body=a.model.Body;
            body.localPosition=Vector3.up*Clamp(lift/scale,-.058f,.05f);
            body.localRotation=Quaternion.Euler(Clamp(roll,-8,8),0,Clamp(pitch,-4.5f,4.5f))*body.localRotation;

            ShipContact(a,length,beam);
            if(!sailing)return;
            a.foam??=new ShipTrail();
            // Feed the ribbon under the aft deck so the hull hides the inside
            // of a tight turn and the wake emerges directly behind the transom.
            Vector3 prop=body.TransformPoint(-.28f,0,0);
            prop.y=stage==-1?p.y:stage==StrategyScene?a.campaignUnit.Position.y:Landscape.StageWater;
            a.foam.Draw(wash,prop,side,beam,now,a.move,stage==StrategyScene?7.4f:3.6f);
            if(a.move>.08f)BowWave(a,prop.y);
        }

        // The two crests spring from the prow, then widen and dissolve
        // alongside the longer propeller trail. Both use the sea's noise field.
        void BowWave(Actor ship,float seaLevel)
        {
            var hull=ship.T;
            float scale=hull.localScale.x;
            var axis=hull.right*scale;
            var bow=hull.position+axis*.81f;
            bow.y=seaLevel;
            for(int sign=-1;sign<=1;sign+=2)
            {
                var side=hull.forward*(scale*sign);
                for(int i=0;i<=24;i++)
                {
                    float age=i/24f;
                    float spread=.04f+.83f*age+.19f*(1-Exp(-age*12));
                    var crest=bow-axis*(age*(2.35f+.65f*ship.move))+side*spread;
                    float strength=ship.move*SmoothStep(0,1,age*12);
                    wash.Span(crest,side*(.067f+.21f*age),age,strength,i>0);
                }
            }
        }
    }
}
