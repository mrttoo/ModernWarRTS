using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        static readonly Quaternion DaySun=Quaternion.LookRotation(new Vector3(-.53f,-.85f,-.33f));
        // RGB multipliers in linear space. W blends between east, midday and west.
        static readonly Vector4[] sunlight={
            new(1.12f,.72f,.57f,52),new(1,1,1,0),
            new(1.08f,.48f,.29f,-76),new(.17f,.27f,.51f,-20)
        };
        float airTime,stormAge,nextBolt,thunderAt;
        int boltIndex;
        readonly Color defaultSky;
        void BeginAtmosphere(StrategyMatch match)
        {
            airTime=match.Time;
            boltIndex=0;
            ResetStorm();
        }
        void ResetStorm()
        {
            stormAge=0;
            nextBolt=1.2f;
            thunderAt=float.PositiveInfinity;
        }
        static void ClearSkyGlobals()
        {
            Shader.SetGlobalVector("_CoastSky",Vector4.zero);
            Shader.SetGlobalVector("_CoastMist",Vector4.zero);
            Shader.SetGlobalFloat("_CoastRain",0);
        }
        void ResetAtmosphere()
        {
            ClearSkyGlobals();
            sun.transform.rotation=DaySun;
            sun.shadowStrength=.88f;
            cam.backgroundColor=defaultSky;
        }

        // Rain density, snowfall, haze and thunderstorm strength.
        static Vector4 Air(WeatherMode sky)=>sky switch {
            WeatherMode.Snow=>new(0,1,.24f,0),
            WeatherMode.Rain=>new(.36f,0,.13f,0),
            WeatherMode.Downpour=>new(1,0,.31f,0),
            WeatherMode.Thunderstorm=>new(1,0,.34f,1),
            WeatherMode.Fog=>new(0,0,.82f,0),
            _=>Vector4.zero
        };
        static Vector4 WeatherAt(StrategyMatch match)
        {
            if(!match.WeatherEnabled||match.Forecast!=WeatherMode.Auto)return Air(match.Conditions.Weather);
            int i=match.Ticks/FieldConditions.FrontTicks;
            int remaining=FieldConditions.FrontTicks-match.Ticks%FieldConditions.FrontTicks;
            float mix=SmoothStep(1,0,remaining/(float)FieldConditions.FrontFade);
            return Vector4.Lerp(Air(FieldConditions.Front(match,i)),Air(FieldConditions.Front(match,i+1)),mix);
        }
        static Vector4 SunAt(StrategyMatch match)
        {
            if(!match.WeatherEnabled||match.Lighting!=Daylight.Auto)return sunlight[(int)match.Conditions.TimeOfDay-1];
            int index=match.Ticks/FieldConditions.LightTicks;
            int remaining=FieldConditions.LightTicks-match.Ticks%FieldConditions.LightTicks;
            float mix=SmoothStep(1,0,remaining/(float)FieldConditions.LightFade);
            int i=(int)FieldConditions.Light(match.mission,index)-1;
            return Vector4.Lerp(sunlight[i],sunlight[(i+1)%4],mix);
        }
        void DrawAtmosphere(StrategyMatch match,float dt)
        {
            airTime+=dt;
            var air=WeatherAt(match);
            var light=SunAt(match);
            float flash=Lightning(air.w,dt);
            float cloud=Clamp01(air.x*.68f+air.y*.33f+air.z*.78f);
            var tint=new Vector3(light.x,light.y,light.z);
            tint=Vector3.Scale(tint,Vector3.Lerp(Vector3.one,new Vector3(.49f,.65f,.83f),cloud));
            tint+=new Vector3(.48f,.59f,.77f)*flash;
            var haze=Vector3.Scale(tint,new Vector3(.72f,.84f,.95f));
            float density=air.z+.045f*Abs(light.w)/76;
            Shader.SetGlobalVector("_CoastSky",new Vector4(tint.x-1,tint.y-1,tint.z-1,density));
            Shader.SetGlobalVector("_CoastMist",new Vector4(haze.x,haze.y,haze.z,airTime));
            Shader.SetGlobalFloat("_CoastRain",air.x);
            cam.backgroundColor=new Color(haze.x,haze.y,haze.z).gamma;
            var lowSun=Quaternion.LookRotation(new Vector3(Sign(light.w),-.46f,-.29f));
            sun.transform.rotation=Quaternion.Slerp(DaySun,lowSun,Abs(light.w)/76);
            sun.shadowStrength=.88f-.52f*cloud;
            if(air.x>0||air.y>0)Precipitation(air.x,air.y);
        }

        // Camera-facing layers keep drops legible from fleet close-ups to the full map.
        void Precipitation(float rain,float snow)
        {
            var lens=cam.transform;
            float depth=cam.orthographic?2:.45f;
            float height=cam.orthographic?2*cam.orthographicSize:2*depth*Tan(cam.fieldOfView*Deg2Rad*.5f);
            var center=lens.position+lens.forward*depth;
            var right=lens.right*height;
            var up=lens.up*height;
            float t=airTime;
            float drift=.047f*t-.017f*Cos(t*.83f);
            int flakes=RoundToInt(540*snow*cam.aspect/1.78f);
            int drops=RoundToInt(1180*rain*cam.aspect/1.78f);
            for(int i=0;i<flakes+drops;i++)
            {
                bool ice=i<flakes;
                int n=ice?i:i-flakes;
                // Decorrelate depth and screen position so gusts don't form rows.
                uint seed=unchecked((uint)(n+1)*2654435761u);
                seed=unchecked((seed^(seed>>16))*2246822519u);
                float layer=(seed&1023)/1024f;
                float speed=.6f+layer*.72f;
                float x=Repeat(((seed>>10)&2047)/2048f-drift*speed*(ice?1:5),1);
                float y=Repeat((seed>>21)/2048f-t*speed*(ice?.126f:1.48f),1);
                float fade=Clamp01(26*Min(Min(x,1-x),Min(y,1-y)));
                if(ice)x+=.009f*Sin(n*2.4f+t*1.8f);
                var p=center+right*((x-.5f)*cam.aspect)+up*(y-.5f);
                float size=height*(.0006f+.00135f*layer*layer);
                if(ice)
                {
                    pen.Glow(p,size*2.5f,Hex(0xD6F4FF,fade*.37f));
                    pen.Burst(p,size*1.35f,Hex(0xFCFFFF,fade*.9f),4,n+t,.62f);
                }
                else
                {
                    var trail=(up+right*(.27f+.08f*Sin(t*.83f)))*(.011f+.021f*rain)*speed;
                    pen.Wisp(p+trail,p,size*.58f,Hex(0xD2EAFF,fade*(.33f+.27f*layer)));
                }
            }
        }

        float Lightning(float intensity,float dt)
        {
            if(intensity<.5f){ResetStorm();return 0;}
            stormAge+=dt;
            if(stormAge>=nextBolt)
            {
                boltIndex++;
                stormAge=0;
                nextBolt=5+Repeat(boltIndex*3.81f,5);
                thunderAt=.42f+Repeat(boltIndex*.37f,.75f);
            }
            float x=.19f+.62f*Repeat(boltIndex*.618034f,1);
            if(stormAge>=thunderAt)
            {
                CombatAudio?.Thunder(x-.5f);
                thunderAt=float.PositiveInfinity;
            }
            if(stormAge>=.36f||float.IsInfinity(thunderAt))return 0;
            float energy=intensity*(1-SmoothStep(0,1,stormAge/.36f));
            float depth=cam.orthographic?3:.65f;
            var p=cam.ViewportToWorldPoint(new Vector3(audioViewport.x+x*audioViewport.width,
                audioViewport.y+.44f*audioViewport.height,depth));
            float height=cam.orthographic?2*cam.orthographicSize:2*depth*Tan(cam.fieldOfView*Deg2Rad*.5f);
            var up=cam.transform.up*height;
            var right=cam.transform.right*height;
            pen.Glow(p,.095f*height,Hex(0xBDDFFF,.67f*energy));
            pen.Glow(p,.026f*height,Hex(0xF1FBFF,energy));
            var previous=p;
            for(int i=1;i<=48;i++)
            {
                float seed=i*7.13f+boltIndex*9.79f;
                float offset=.002f*i+.019f*Sin(i*.53f+boltIndex)+.038f*Sin(i*.21f)+.009f*Sin(seed*seed);
                var q=p+up*(i*.012f)+right*offset;
                pen.Line(previous,q,height*.008f,Hex(0x81BAFF,.32f*energy),true);
                pen.Line(previous,q,height*.0022f,Hex(0xF6FDFF,energy),true);
                if(i%10==0)
                {
                    var fork=q;
                    for(int j=1;j<=9;j++)
                    {
                        var end=fork+right*((i%20==0?-.009f:.009f)+.017f*Sin(seed+j*2.7f))-up*.013f;
                        pen.Line(fork,end,height*.0014f,Hex(0xD0E9FF,energy*(1-j*.1f)),true);
                        fork=end;
                    }
                }
                previous=q;
            }
            return energy;
        }
    }
}
