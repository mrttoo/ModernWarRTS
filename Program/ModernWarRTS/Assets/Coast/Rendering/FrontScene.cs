using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Coast
{
    sealed partial class StageView
    {
        public void ShowFront(bool title,int operation=1)
        {
            int mode=title?-1:-1-operation;
            if(stage==mode)return;
            ResetAtmosphere();
            ClearActors();pen.End();
            stage=mode;
            terrainParts=System.Array.Empty<FieldResources>();
            if(map){map.SetActive(false);Object.Destroy(map);}
            Shader.SetGlobalFloat("_CoastLit",0);
            Shader.SetGlobalFloat("_Dusk",title?.19f:0);
            map=new Landscape(mode==-4?30:mode==-3?20:8).Front(paint,title);
            map.transform.SetParent(root);
            cam.orthographic=true;
            cam.ResetProjectionMatrix();
            viewAge=0;
        }

        float viewAge;
        static Vector3 FlybyPoint(float x,float z,float phase)=>
            new(x,2.45f+.18f*Sin(x*.61f+phase),z+.38f*Cos(x*.52f+phase));

        static float ConvoyTravel(float t)=>.84f*t+.16f*Sin(.64f*t);
        static float FlightLead(float t,int flight)=>16-Repeat(7.2f+3.83f*t+.63f*Sin(t*1.18f)+flight*9.6f,38.4f);

        public void AnimateFront(Hud ui,float dt,StageAudio audio)
        {
            viewAge+=dt;clock+=dt;
            Shader.SetGlobalFloat("_CoastTime",clock);
            float t=viewAge;
            bool title=stage==-1;
            cam.orthographicSize=ui.H*.005f*(title?1.22f+.045f*Exp(-1.8f*t):1);
            var rot=Quaternion.Euler(title?20.5f:Landscape.ChartAngle,0,0);
            cam.transform.SetPositionAndRotation((title?Vector3.right*(.078f*Sin(t*.41f)):Vector3.zero)-rot*Vector3.forward*26,rot);
            pen.Orient(cam.transform);
            Actor Unit(int id,Kind kind,int level,Vector3 p,float yaw,float size,float aim=0,float move=0,float bank=0,float distance=0)
            {
                bool enemy=kind==Kind.Boss||kind==Kind.Boat;
                var a=Draw(id,kind,enemy,level,p,false,false,yaw,aim+yaw,100,dt,size);
                if(Rules.Sea(kind)&&kind!=Kind.Boss)return a;
                a.T.position=p;
                a.model.Pose(t+id,move,aim,false,title?distance:t,0,bank,kind==Kind.Tank?9:0,0,100,0);
                return a;
            }
            if(title)
            {
                // The two lanes wrap beyond the camera. The march cycle and the
                // track links use the same travelled distance as the column.
                float ScreenX(float x)=>(x-cam.transform.position.x)/(cam.orthographicSize*cam.aspect);
                float travel=ConvoyTravel(t);
                float speed=.84f+.16f*.64f*Cos(.64f*t);
                for(int i=0;i<5;i++)
                {
                    const float spacing=6.8f;
                    float x=17-Repeat(11.6f+travel+i*spacing,5*spacing);
                    float rear=17-Repeat(15+travel+i*spacing,5*spacing);
                    Convoy(30+i,Kind.Tank,rear,-5.12f,2.02f,2);
                    Convoy(40+i,Kind.Tank,x,-8.87f,2.65f,3);
                    Convoy(50+i,Kind.Infantry,rear,-9.32f,1.75f,2);
                }
                void Convoy(int id,Kind kind,float x,float z,float scale,int tier)
                {
                    bool tank=kind==Kind.Tank;
                    var p=ConvoyPoint(x,z,out var forward);
                    float yaw=Heading(forward);
                    float aim=tank?-17+12*Sin(.77f*t+id*1.8f):-8;
                    float offset=id*.119f;
                    float distance=travel/scale+offset;
                    var unit=Unit(id,kind,tier,p,yaw,scale,aim,1,distance:distance);
                    if(ScreenX(x+4)>-1&&ScreenX(x-1)<1)
                    {
                        if(tank)TreadMarks(x,z,scale,distance);
                        else BootPrints(unit.model,x,z,scale,distance);
                    }
                    if(!tank)
                    {
                        if(audio!=null)
                        {
                            // Trigger before contact by the attack time of each clip.
                            // The second soldier is offset by the same phase as March.
                            Footfall(.187f,0);
                            Footfall(.132f,UnitModel.MarchOffset);
                        }
                        return;
                    }
                    audio?.TitleTank(ScreenX(x),speed,tier==3);
                    void Footfall(float attack,float phase)
                    {
                        int Step(float at)=>FloorToInt(2*((ConvoyTravel(at)/scale+offset)/UnitModel.Stride+phase));
                        int step=Step(t+attack);
                        if(step!=Step(t+attack-dt))audio.TitleStep(ScreenX(x),step,phase!=0);
                    }
                }
                // Stagger two columns along the coast. Keep their spacing even
                // through changes of speed, and turn each bow along its route.
                float seaTravel=.91f*t+.28f*Sin(.61f*t);
                float knots=.91f+.28f*.61f*Cos(.61f*t);
                for(int i=0;i<6;i++)
                {
                    bool near=i%2==0;
                    float x=18-Repeat(16.3f+seaTravel-i*6,36);
                    float bend=.48f*x+(near?0:1.2f);
                    float z=(near?1.02f:3.55f)+.52f*Sin(bend);
                    var tangent=new Vector3(-1,0,-.52f*.48f*Cos(bend));
                    float throttle=knots*tangent.magnitude/1.12f;
                    Draw(60+i,Kind.Frigate,false,near?2:1,new Vector3(x,-.36f,z),
                        true,false,Heading(tangent),null,100,dt,near?1.42f:1.06f,throttle:throttle);
                    audio?.TitleShip(ScreenX(x),throttle,near);
                }

                // Follow the lead helicopter with a slight delay. Bank into each
                // turn and change pitch during the pass towards the coast.
                void Rotor(int id,float x,float height,float depth,float yaw,float size)
                {
                    float phase=.87f*t-(id-8)*.73f;
                    float sweep=Sin(phase),turn=Cos(phase);
                    float approach=Sin(phase*1.31f);
                    var p=new Vector3(x+.84f*sweep+.18f*Sin(phase*2),
                        height+.145f*Sin(phase*1.74f)+.056f*Sin(t*3+id),depth-.46f*approach);
                    float scale=size*(1+.086f*approach);
                    audio?.TitleRotor(ScreenX(p.x),scale,approach,turn);
                    Unit(id,Kind.Heli,2,p,yaw-19*turn+6*approach,scale,
                        0,.5f-.33f*turn,.72f*sweep);
                }
                Rotor(8,.26f,1.96f,1.17f,147,1.36f);
                Rotor(9,3.65f,2.24f,.19f,154,1.6f);
                Rotor(10,6.72f,1.62f,2.39f,145,1.14f);

                // A four-ship diamond alternates between a climb and a banking
                // dive. Sample its path behind each engine for curved vapour trails.
                for(int flight=0;flight<4;flight++)
                {
                    float lead=FlightLead(t,flight);
                    // The flyby crests about 1.25 seconds into the clip, as the
                    // diamond's centre crosses the listener, just right of centre.
                    const float crest=1.25f;
                    bool incoming=FlightLead(t-dt+crest,flight)>0&&FlightLead(t+crest,flight)<=0;
                    audio?.TitleFlight(flight,ScreenX(lead+1.8f),3.83f+.63f*1.18f*Cos(t*1.18f),incoming);
                    for(int wing=0;wing<4;wing++)
                    {
                        float x=lead+(wing switch {0=>0,1=>1.55f,2=>2.08f,_=>3.67f});
                        float z=wing switch {1=>5.36f,2=>3.31f,_=>4.33f};
                        float phase=flight*1.57f;
                        var p=FlybyPoint(x,z,phase);
                        Vector3 forward=p-FlybyPoint(x+.08f,z,phase);
                        float bank=.31f+.54f*Sin(x*.54f+phase);
                        var jet=Unit(11+flight*4+wing,Kind.Fighter,1,p,Heading(forward),
                            wing==0?1.16f:.97f,0,1,bank);
                        jet.T.rotation*=Quaternion.Euler(0,0,Atan2(forward.y,.08f)*Rad2Deg);
                        for(int j=1;j<=9;j++)
                        {
                            var next=FlybyPoint(x+.31f*j,z,phase);
                            pen.Line(p,next,.018f+j*.002f,Hud.Hex(0xF6F6EF,.8f-.078f*j),true);
                            p=next;
                        }
                    }
                }
            }
            else
            {
                Unit(1,Kind.Infantry,2,new Vector3(-7,0,-3.05f),33,1.25f);
                Unit(2,Kind.Boss,-stage-1,new Vector3(3.03f,0,3.36f),175,.71f,-20);
                Unit(3,Kind.Frigate,2,new Vector3(-3.71f+.24f*Sin(t*.53f),-.154f,-3.93f),12,.84f);
                Unit(4,Kind.Boat,1,new Vector3(3.63f,-.16f,-2+.42f*Sin(t*.4f)),79,.67f);
                Unit(5,Kind.Heli,1,new Vector3(-1.1f+.39f*Cos(t*.68f),.77f+.066f*Sin(t*2),2.64f),32,.68f,0,.32f);
                Unit(6,stage==-4?Kind.Destroyer:stage==-3?Kind.Rocket:Kind.Tank,2,new Vector3(-4.17f,0,-1.99f),148,.61f,9*Cos(t));
            }
            Finish();
        }
    }
}
