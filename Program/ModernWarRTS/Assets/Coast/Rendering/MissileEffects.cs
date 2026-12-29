using System.Collections.Generic;
using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        static bool IsMissile(Kind kind)=>kind is Kind.Rocket or Kind.Frigate or Kind.Fighter;

        void DrawMissileLaunch(Actor a,float age,bool fresh,StrategyMatch match)
        {
            if(fresh)CaptureDischarge(a,match,1,false);
            MissileFlash(a.discharge,age,a.kind,match,a.model.DetailTier==2);
        }

        void MissileFlash(in Discharge s,float age,Kind kind,StrategyMatch match,bool far)
        {
            bool ground=kind==Kind.Rocket;
            if(s.scale<=0||age<0)return;
            if(match!=null&&!ShipView&&!mapFootprint.Contains(new Vector2(s.muzzle.x,s.muzzle.z)))return;
            if(s.dust&&age<.61f)BlastDust(s,age/.61f,match!=null?match.Region==2:Snow,far);

            float size=s.scale*(ground?1:kind==Kind.Frigate?.86f:.56f);
            var rear=s.muzzle-s.bore*(ground?.556f*size:0);
            if(age<.19f)
            {
                float heat=1-age/.19f;
                var flame=s.muzzle+s.bore*(.14f*size);
                Illuminate(flame,.68f*size*heat);
                if(far)pen.MapFlash(flame,.24f*size*heat);
                else
                {
                    pen.Glow(flame,.65f*size*heat,Hex(0xFF8013,.84f*heat));
                    pen.Burst(flame,.25f*size*heat,Hex(0xFF9C16,heat),7,age*8);
                    pen.Burst(flame,.15f*size*heat,Hex(0xFFFBC1,heat),6,-age*10);
                }
                if(ground)
                {
                    var jet=rear-s.bore*(size*(.84f+.10f*Sin(age*94))*heat);
                    jet.y=Max(s.ground.y+.04f,jet.y);
                    pen.Ray(jet,rear,.16f*size*heat,Hex(0xFF610B,heat));
                    pen.Glow(Vector3.Lerp(jet,rear,.6f),.45f*size*heat,Hex(0xFFAB25,.8f*heat));
                    if(!far)pen.Ray(Vector3.Lerp(jet,rear,.28f),rear,.081f*size*heat,Hex(0xFFE661,heat));
                }
            }

            // The backblast strikes the ground and curls out on both sides.
            // An airborne launch leaves a smaller, freely drifting cloud.
            var side=Vector3.Cross(s.bore,Vector3.up).normalized;
            int count=far?5:ground?14:6;
            for(int i=0;i<count;i++)
            {
                float t=(age-.014f*(i%6))/(ground?1.04f:.59f);
                if(t<=0||t>=1)continue;
                float phase=s.seed+i*2.4f;
                float spread=1-Pow(1-t,5);
                bool front=!ground||i%4==0;
                var p=front?s.muzzle:rear;
                p+=size*(s.bore*(spread*(front?.26f:-.84f)*(.84f+.29f*Cos(phase)))
                    +side*(Sin(phase)*(.05f+spread*(front?.38f:.74f))));
                if(ground)p.y=Max(p.y,s.ground.y+.082f*size);
                p.y+=size*t*(.75f+.31f*Sin(phase*1.72f));
                float radius=size*(.075f+.205f*spread+.08f*t)*(.95f+.23f*Cos(phase));
                float alpha=.63f*SmoothStep(0,1,t*12)*(1-t);
                var tint=Hex(i%3==0?0x888D96:i%3==1?0xDEE1E7:0xBABBB5,alpha);
                if(far)pen.MapSmoke(p,radius,tint);
                else pen.Puff(p,radius,phase+t*1.53f,tint);
            }
        }

        const int PathSteps=32;
        const float SmokeLife=.68f;
        // Only homing shots need stored positions. Changing the target position
        // must never drag the smoke already emitted across the map.
        readonly Stack<Vector3[]> freePaths=new();
        void StartPath(ref Trail trail)
        {
            trail.path=freePaths.Count>0?freePaths.Pop():new Vector3[PathSteps+1];
            trail.path[0]=trail.start;
        }
        void ReleasePath(Trail trail)
        {
            if(trail.path!=null)freePaths.Push(trail.path);
        }
        static void RecordPath(ref Trail trail,float progress)
        {
            int end=FloorToInt(progress*PathSteps);
            for(int i=FloorToInt(trail.progress*PathSteps)+1;i<=end;i++)
                trail.path[i]=trail.At(i/(float)PathSteps);
            trail.progress=progress;
        }

        void MissileSmoke(in Trail flight,float progress,float visibility,bool far)
        {
            if(progress<=0||visibility<=0)return;
            float scale=flight.deck&&!far?.57f:1;
            int stride=far?4:1;
            int last=CeilToInt(progress*PathSteps/stride)*stride;
            Vector3 previous=default;
            for(int i=0;i<=last;i+=stride)
            {
                float t=Min(progress,i/(float)PathSteps);
                var p=flight.path!=null&&i<=progress*PathSteps?flight.path[i]:flight.At(t);
                float age=(progress-t)*.57f+1-visibility;
                float phase=i*2.40f+flight.start.x;
                float alpha=visibility*Clamp01(1-.83f*age);
                p+=age*new Vector3(.08f+.044f*Cos(phase),.21f+.07f*Sin(phase),.06f*Sin(phase));
                if(i>0)pen.Line(previous,p,scale*((far?.075f:.046f)+age*.038f),Hex(0xEDF5FF,alpha*.8f),true);
                previous=p;
                if(i==last)continue;
                float radius=scale*(.046f+.124f*age)*(1+.19f*Cos(phase));
                var color=Hex(i%3==0?0xBDCAD7:0xF5F7FA,alpha*.89f);
                if(far)pen.MapSmoke(p,radius*1.4f,color);
                else pen.Puff(p,radius,phase+age*1.7f,color);
            }
        }

        void MissileMotor(in Trail flight,float t,float age,bool far)
        {
            if(t<=0||t>=1)return;
            var tip=flight.At(t);
            var previous=flight.path==null?flight.At(Max(0,t-.014f)):
                flight.path[Max(0,FloorToInt(t*PathSteps)-1)];
            var axis=(tip-previous).normalized;
            float size=Min(1,Vector3.Distance(flight.start,tip)*3.5f);
            if(flight.deck&&!far)size*=.48f;
            var nozzle=tip-axis*(.29f*size);
            float pulse=.92f+.12f*Sin(age*101+flight.start.z);
            var plume=axis*(size*pulse);
            pen.Ray(nozzle-plume*.82f,nozzle,.089f*size,Hex(0xFF5407));
            if(far)
            {
                pen.MapFlash(nozzle,.13f*size);
                pen.Line(nozzle,tip,.085f,White,true);
                return;
            }
            pen.Glow(nozzle-plume*.16f,.28f*size,Hex(0xFF9316,.76f));
            pen.Ray(nozzle-plume*.59f,nozzle,.059f*size,Hex(0xFFBF24));
            pen.Ray(nozzle-plume*.32f,nozzle,.036f*size,Hex(0xFFFBD0));
            pen.MissileBody(nozzle,tip,size);
        }
    }

    sealed partial class Signals
    {
        internal void MissileBody(Vector3 rear,Vector3 tip,float size)
        {
            var axis=tip-rear;
            var side=Vector3.Cross(Vector3.Cross(up,right),axis).normalized*size;
            if(Vector3.Dot(side,up)<0)side=-side;
            var shoulder=rear+axis*.72f;
            var engine=rear+axis*.15f;
            var edge=side*.039f;
            var finRoot=rear+axis*.39f;
            Tri(rear,finRoot,rear+side*.105f,Hex(0x344C74));
            Tri(rear,finRoot,rear-side*.105f,Hex(0x162844));
            Quad(rear-edge,rear+edge,shoulder+edge,shoulder-edge,Hex(0x1C2D49));
            Quad(engine-edge*.82f,engine,shoulder,shoulder-edge*.82f,Hex(0x98AFC6));
            Quad(engine,engine+edge*.88f,shoulder+edge*.88f,shoulder,Hex(0xFFFDF1));
            Tri(shoulder-edge,shoulder,tip,Hex(0xBB2E19));
            Tri(shoulder,shoulder+edge,tip,Hex(0xFF6026));
        }
    }
}
