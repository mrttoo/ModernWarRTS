using System.Collections.Generic;
using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class Signals
    {
        // A recessed dark center with a faceted, irregular rim. Leave the
        // center open where a permanent fortification mesh already forms it.
        internal void ImpactScar(Vector3 center,float size,float opacity,bool water,bool dugIn)
        {
            const int sides=24;
            Vector3 Rim(int i,float radius,float height)
            {
                i%=sides;
                float noise=1+.081f*Sin(31*i)+.052f*Cos(17*i);
                return center+Rad(i*2*PI/sides)*(size*radius*noise)+Vector3.up*(water?0:height*noise);
            }
            for(int i=0;i<sides;i++)
            {
                var a=Rim(i,.42f,.012f);
                var b=Rim(i+1,.42f,.012f);
                var c=Rim(i,.78f,.115f);
                var d=Rim(i+1,.78f,.115f);
                var e=Rim(i,.92f,.093f);
                var f=Rim(i+1,.92f,.093f);
                if(!dugIn)Tri(center,a,b,Hex(water?0x142834:0x181419,opacity*.92f));
                Quad(a,b,d,c,Hex(water?0x263A3C:i%3==0?0x422B23:0x291C1D,opacity*.95f));
                Quad(c,d,f,e,Hex(water?0x52483E:i%2==0?0x70412D:0x583425,opacity*.92f));
                Quad(e,f,Rim(i+1,1.13f,0),Rim(i,1.13f,0),Hex(0x2D211F,opacity*.61f));
            }
        }
    }

    sealed partial class StageView
    {
        readonly Mesh[] strikeMeshes=new Mesh[2];
        readonly List<MeshFilter> missiles=new();
        int visibleMissiles;
        void HideUnusedMissiles(int used)
        {
            for(int i=used;i<missiles.Count;i++)
                if(missiles[i].gameObject.activeSelf)missiles[i].gameObject.SetActive(false);
        }
        void StrikeZone(StrategyMatch match,StrategyTile center,bool tactical,Color ink)
        {
            int radius=MissileStrike.Radius(tactical);
            foreach(var tile in match.Tiles)
            {
                int distance=tile.Distance(center);
                if(distance>radius)continue;
                var fill=ink;
                fill.a=distance==0?.32f:.12f;
                pen.HexTile(tile.center+Vector3.up*.1f,fill,ink,.042f,.94f);
            }
            pen.Ring(center.center+Vector3.up*.14f,.65f,.073f,ink,0,40);
        }

        // Impact marks, fire and the tactical hazard share the simulation clock.
        // The public strike record is enough to reconstruct the site after
        // loading a save or receiving a new snapshot. No per-frame particles.
        void DrawStrikeSite(StrategyMatch match,MissileStrike s,float age)
        {
            if(age<.35f||age>=MissileStrike.ScarSeconds)return;
            var tile=s.target;
            bool water=tile.terrain==GroundType.Water;
            float size=s.tactical?1.69f:1.06f;
            if(tile.site!=null)size=Max(size,s.tactical?1.93f:1.37f);
            var center=tile.center+Vector3.up*(water?.07f:.055f);
            float fade=1-StrikeEase(MissileStrike.ScarSeconds-4,MissileStrike.ScarSeconds,age);
            // Ordinary plain-hex craters retain the underlying excavated cover.
            // The wide blackened rim also reads around a surviving building.
            bool dugIn=tile.Buildable&&tile.fort==Fortification.Crater&&match.Visible(tile);
            pen.ImpactScar(center,size,fade,water,dugIn);
            if(s.Radioactive(match.Ticks)&&(!FollowingStrike||age>=3.3f))
                DrawFallout(match,s,age);
            float fire=StrikeEase(.35f,1.4f,age)*(1-StrikeEase(s.FireSeconds*.55f,s.FireSeconds,age));
            float smoke=StrikeEase(.45f,1.65f,age)*(1-StrikeEase(s.FireSeconds*.7f,s.FireSeconds+3,age));
            if(smoke<=0)return;
            var wind=FalloutDrift(match);
            int count=s.tactical?9:6;
            for(int i=0;i<count;i++)
            {
                float a=i*2*PI/count+.31f*Sin(i*34+tile.id);
                float distance=tile.site!=null?.61f+.14f*Sin(i*8):.39f+.27f*Cos(13*i);
                var p=center+new Vector3(Cos(a),0,Sin(a))*(size*distance)+Vector3.up*.14f;
                float scale=(s.tactical?1.18f:.93f)*(.86f+.19f*Sin(i*29));
                // Staggered smoke columns drift away from the flame, then thin out.
                for(int j=0;j<6;j++)
                {
                    float life=Repeat(j/6f+age*(.37f+.043f*(i%3))+i*.53f,1);
                    if(age<life*2.5f)continue;
                    float alpha=smoke*StrikeEase(0,.22f,life)*(1-StrikeEase(.41f,1,life));
                    var drift=wind*(life*life*size*1.4f)+Vector3.right*(.14f*Sin(a+life*8+age));
                    var pos=p+Vector3.up*(.38f+life*2.75f)*scale+drift;
                    var color=Color.Lerp(Hex(0x151319),Hex(0x4C484B),life);
                    color.a=alpha*.74f;
                    pen.Puff(pos,(.21f+.49f*life)*scale,a+j+life*2.4f,color);
                }
                if(fire<=0)continue;
                float pulse=.87f+.15f*Sin(14*age+a*7)+.11f*Sin(24*age+i);
                float h=scale*fire*pulse;
                pen.Glow(p+Vector3.up*.24f,.86f*h,Hex(0xFF6508,.77f*fire));
                pen.Flame(p,.245f*h,1.16f*h,.16f*Sin(age*9+i)*h,fire);
                pen.Flame(p+Vector3.forward*.15f,.15f*h,.74f*h,.22f*Cos(age*13+a)*h,fire);
                float spark=Repeat(age*1.12f+i*.37f,1);
                pen.Chip(p+(Vector3.up*1.74f+wind*spark)*spark*scale,.03f,age*6+i,Hex(0xFFBA30,fire*(1-spark)));
            }
        }

        static Vector3 FalloutDrift(StrategyMatch match)
        {
            var (q,r,speed)=match.WindAt(match.Ticks);
            return new Vector3(q+.5f*r,0,-.8660254f*r)*(.18f+.09f*speed);
        }

        void DrawFallout(StrategyMatch match,MissileStrike s,float age)
        {
            var wind=FalloutDrift(match);
            float pulse=.5f+.5f*Sin(age*3.6f);
            var border=Hex(0xD4FF38,.78f+.21f*pulse);
            foreach(var tile in match.FalloutFootprint(s))
            {
                if(match.FalloutAt(tile,out int level)!=s)continue;
                float density=level*.01f;
                var p=tile.center+Vector3.up*.135f;
                if(tile.terrain==GroundType.Water)p.y=.045f;
                var tint=Color.Lerp(Hex(0x91F631),Hex(0xFFBF21),density);
                tint.a=.11f+.29f*density+.045f*pulse;
                pen.HexTile(p,tint,Color.clear,0);
                for(int i=0;i<6;i++)
                {
                    var across=Across(match,tile,i);
                    if(across!=null&&match.FalloutAt(across)!=null)continue;
                    var a=p+Corner(i);
                    var b=p+Corner(i+1);
                    pen.Line(a,b,.155f,Hex(0x293412,.92f));
                    pen.Line(a,b,.085f,border);
                }
                float life=Repeat(.49f*age+.617f*tile.id,1);
                var dust=p+new Vector3(.34f*Cos(tile.id*3),life*.82f,.34f*Sin(tile.id*7))+wind*(life-.5f)*1.4f;
                pen.Glow(dust,.18f+.19f*density,Hex(0xC5FF46,(.33f+.55f*density)*Sin(PI*life)));
            }
        }

        // A dashed perimeter is a forecast. Active fallout keeps its solid rim.
        void DrawFalloutPreview(StrategyMatch match,StrategyTile center,MissileStrike incoming=null)
        {
            var forecast=incoming==null?match.PredictFallout():null;
            int Dose(StrategyTile tile)=>incoming==null?forecast.Dose(center,tile):match.IncomingDose(incoming,tile);
            var lime=Hex(0xDCFF42);
            foreach(var tile in match.Tiles)
            {
                int dose=Dose(tile);
                if(dose==0)continue;
                var p=tile.center+Vector3.up*.155f;
                if(tile.terrain==GroundType.Water)p.y=.06f;
                if(tile.Distance(center)>MissileStrike.Radius(true))
                {
                    float density=Clamp01(dose/70f);
                    pen.HexTile(p,Hex(0xB9FF28,.22f+.35f*density),lime,.024f,.96f);
                }
                for(int i=0;i<6;i++)
                {
                    if(Dose(Across(match,tile,i))>0)continue;
                    var a=p+Corner(i);
                    var b=p+Corner(i+1);
                    pen.Line(a,b,.16f,Hex(0x172B1D,.95f));
                    pen.Line(Vector3.Lerp(a,b,.08f),Vector3.Lerp(a,b,.92f),.092f,lime);
                }
            }
            var (q,r,speed)=match.WindAt(incoming?.Impact??forecast.Impact);
            var direction=new Vector3(q+.5f*r,0,-.8660254f*r);
            var side=Vector3.Cross(direction,Vector3.up)*.33f;
            var root=center.center+Vector3.up*.44f;
            var tip=root+direction*(1.86f+speed*.09f);
            for(int pass=0;pass<2;pass++)
            {
                float width=pass==0?.19f:.095f;
                var ink=Hex(pass==0?0x102535:0x66FAFF);
                pen.Line(root+direction*.86f,tip,width,ink);
                pen.Line(tip,tip-direction*.51f+side,width,ink);
                pen.Line(tip,tip-direction*.51f-side,width,ink);
            }
        }

        void DrawStrikes(StrategyMatch match,bool? preview,StrategyTile hover)
        {
            visibleMissiles=0;
            if(preview.HasValue&&hover!=null)
            {
                StrikeZone(match,hover,preview.Value,match.Visible(hover)?Gold:Red);
                if(preview.Value)DrawFalloutPreview(match,hover);
            }
            foreach(var s in match.strikes)
            {
                // A match that ended before this hit will never resolve it.
                if(strikeBattleOver&&match.Ticks<s.Impact)
                {
                    CombatAudio?.StopStrike(s.team);
                    continue;
                }
                float time=StrikeTime(match,s),age=time-MissileStrike.Flight(s.tactical);
                DrawStrikeSite(match,s,age);
                // Nuclear reverberation outlasts both the cloud and the camera.
                if(age>=(s.tactical?StageAudio.NuclearTail:Aftermath(false)))continue;
                var path=new StrikePath(s);
                bool chase=FollowingStrike&&s.team==match.LocalTeam;
                float rate=strikeRate;
                if(age>=0)
                {
                    CombatAudio?.StrikeSound(s,time,rate,path.end,chase);
                    if(age>=Aftermath(s.tactical))continue;
                    if(s.tactical)NuclearCloud(path.end,age);
                    else BallisticBlast(path.end,age);
                    continue;
                }
                float t=Clamp01(time/MissileStrike.Flight(s.tactical));
                var tip=path.At(t);
                // The shorter audio clip matches the player's optional 2x speed.
                bool shortFlight=chase&&rate==2;
                CombatAudio?.StrikeSound(s,time,shortFlight?1:rate,tip,chase,shortFlight);
                if(!FollowingStrike)
                {
                    var ink=s.tactical?Hex(0xFF5537):Hex(0xFFB33E);
                    StrikeZone(match,s.target,s.tactical,ink);
                    if(s.tactical&&s.team!=match.LocalTeam&&match.Ticks<s.Impact)
                        DrawFalloutPreview(match,s.target,s);
                    pen.Ring(path.end,(.75f+MissileStrike.Radius(s.tactical)*1.74f)*(1-.26f*Mathf.Repeat(age,1)),.075f,ink,0,56);
                }
                var axis=path.Axis(t);
                var nozzle=tip-axis*1.15f;
                for(int i=1;i<=28;i++)
                {
                    float f=t-i*.009f;
                    if(f<0)break;
                    float alpha=1-i/29f;
                    var plume=path.At(f);
                    if(Vector3.Dot(tip-plume,axis)<1.28f)continue;
                    pen.Puff(plume,.067f+.011f*i,f*27,Hex(0xE5DBCB,.53f*alpha));
                }
                StrikeBody(s.origin.center,nozzle,axis,time,s.tactical);
                pen.Ray(nozzle-axis*(.83f+.057f*Sin(time*59)),nozzle,.135f,Hex(0xFF791D));
                pen.Glow(nozzle,.4f,Hex(0xFFCB56,.88f));
            }
            HideUnusedMissiles(visibleMissiles);
        }

        static Mesh BuildStrikeMesh(bool tactical)
        {
            var verts=new List<Vector3>();var colors=new List<Color32>();var ids=new List<int>();
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int col)
            {
                int k=verts.Count;verts.AddRange(new[]{a,b,c,d});for(int j=0;j<4;j++)colors.Add(Hex(col));
                ids.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            Vector3 V(float f,float x,float r)=>new Vector3(Cos(f)*r,Sin(f)*r,x);
            void Tube(float start,float r,float end,float R,int color)
            {
                for(int i=0;i<16;i++)
                {
                    float f=i*PI/8,g=(i+1)*PI/8;
                    Face(V(f,start,r),V(g,start,r),V(g,end,R),V(f,end,R),color);
                }
            }
            int dark=0x233752,red=tactical?0xFFAE13:0xFD441D,light=tactical?0x425873:0xF7F8EF;
            Tube(0,.075f,.12f,.058f,dark);Tube(.07f,.055f,.1f,.092f,0x7D91A4);
            Tube(.1f,.092f,.23f,.092f,dark);Tube(.23f,.092f,.29f,.092f,red);
            Tube(.29f,.092f,.72f,.092f,light);Tube(.72f,.092f,.75f,.092f,dark);
            Tube(.75f,.092f,.84f,.092f,light);Tube(.84f,.092f,.89f,.09f,red);
            Tube(.89f,.09f,1.01f,.064f,tactical?0xF6EEE3:0xDE4419);Tube(1.01f,.064f,1.15f,0,tactical?0xDF4623:red);
            Tube(.32f,.093f,.342f,.093f,tactical?0xFFB82F:0xBFCCD4);Tube(.655f,.093f,.67f,.093f,tactical?0xFFEFC3:0x606D82);
            for(int i=0;i<4;i++)
            {
                float f=i*PI/2;
                var a=V(f,.07f,.08f);var b=V(f,.045f,.195f);var c=V(f,.148f,.192f);var d=V(f,.36f,.08f);
                Face(a,b,c,d,dark);Face(d,c,b,a,0x405878);
                Face(V(f,.35f,.093f),V(f+.19f,.35f,.093f),V(f+.19f,.63f,.093f),V(f,.63f,.093f),tactical?0xFCF8DF:0x2E455D);
            }
            var mesh=new Mesh();mesh.SetVertices(verts);mesh.SetColors(colors);mesh.SetTriangles(ids,0);mesh.RecalculateNormals();
            mesh.name=tactical?"Tactical missile":"Ballistic missile";
            return mesh;
        }

        void StrikeBody(Vector3 origin,Vector3 rear,Vector3 axis,float time,bool tactical)
        {
            int index=tactical?1:0;
            if(!strikeMeshes[index])strikeMeshes[index]=BuildStrikeMesh(tactical);
            var scale=tactical?new Vector3(1.21f,1.21f,1):Vector3.one;
            var up=Abs(axis.y)>.9999f?Vector3.forward:Vector3.up;
            var rotation=Quaternion.LookRotation(axis,up)*Quaternion.Euler(0,0,time*80);
            if(visibleMissiles==missiles.Count)
            {
                var body=new GameObject("Strike missile");
                body.transform.SetParent(root,false);
                body.AddComponent<MeshRenderer>().sharedMaterial=paint;
                missiles.Add(body.AddComponent<MeshFilter>());
            }
            var missile=missiles[visibleMissiles++];
            if(missile.sharedMesh!=strikeMeshes[index])missile.sharedMesh=strikeMeshes[index];
            missile.transform.localScale=scale;
            missile.transform.SetPositionAndRotation(rear,rotation);
            if(!missile.gameObject.activeSelf)missile.gameObject.SetActive(true);
            if(time<.55f)pen.Glow(origin+Vector3.up*1.25f,1.65f,Hex(0xFFBA34,1-time/.55f));
            pen.Glow(rear-axis*.16f,.25f,Hex(0xFFF798,.88f));
            if(time<1.45f)
            {
                float u=time;
                for(int j=0;j<18;j++)
                {
                    float angle=j*2.4f;
                    var dust=origin+new Vector3(Cos(angle),0,Sin(angle))*(.12f+u*(.7f+.2f*(j%4)))+Vector3.up*(.25f+.28f*(j%3)*u);
                    pen.Puff(dust,.08f+u*.47f,angle+u,Hex(0xD6C4AD,.6f*(1-u/1.45f)));
                }
            }
        }

        // Height of the rising cloud's crown. The lens tracks this same curve.
        static float NuclearHeight(float t)
        {
            float rise=1-Exp(-.65f*t);
            return .85f+3.2f*(1-Exp(-4*t))+8.9f*rise*Sqrt(rise);
        }

        void NuclearShock(Vector3 center,float t,float opacity)
        {
            float wave=1-Exp(-1.55f*t);
            float radius=9.8f*wave;
            float strength=opacity*(1-StrikeEase(.86f,2.6f,t));
            if(strength>0)
            {
                pen.PressureWave(center,radius,1.65f*wave,.42f*wave,Hex(0xFFF5C9,.92f*strength));
                pen.Ring(center+Vector3.up*(.42f*wave),radius,.11f*wave,Hex(0xFFFFEC,strength),.09f*strength);
                if(t>.16f)
                    pen.PressureWave(center,8.1f*(1-Exp(-1.44f*(t-.16f))),1.1f,.19f,Hex(0xFFB761,.72f*strength));
            }
            // A skirt of rolling dust trails the front and lingers at the base.
            for(int i=0;i<64;i++)
            {
                float angle=i*2.4f;
                var radial=new Vector3(Cos(angle),0,Sin(angle));
                bool outer=i%3!=0;
                float fade=outer?strength:opacity*(1-StrikeEase(2.3f,4,t));
                if(fade<=0)continue;
                float r=outer?radius*.88f:wave*(3.1f+.45f*t);
                float size=wave*(.52f+.19f*Sin(i*13)+.22f*t);
                var dust=center+radial*(r+size*Sin(i*5)*.65f)+Vector3.up*size*.48f;
                var tint=Color.Lerp(Hex(0xFFCC79),Hex(outer?0xD7C5A6:0x69514C),Clamp01(t*.82f));
                tint.a=fade*(outer?.55f:.78f);
                pen.Puff(dust,size,angle+t*.5f,tint);
            }
        }

        void NuclearCloud(Vector3 center,float t)
        {
            float opacity=1-StrikeEase(3.52f,4,t);
            float bloom=1-Exp(-4.2f*t);
            float top=NuclearHeight(t);
            float spread=bloom*(2.3f+3.32f*(1-Exp(-.9f*t)));
            float heat=1-StrikeEase(.7f,3.7f,t);
            var crown=center+Vector3.up*top;
            NuclearShock(center,t,opacity);
            if(t<1.6f)
            {
                float flash=1-StrikeEase(.1f,1.6f,t);
                var fire=center+Vector3.up*(.7f+bloom*1.2f);
                pen.Glow(fire,10.5f,Hex(0xFF9226,.92f*flash));
                if(t<.52f)
                {
                    float streak=1-StrikeEase(.06f,.52f,t);
                    for(int i=0;i<28;i++)
                    {
                        float angle=i*2.4f;
                        var dir=new Vector3(Cos(angle),.34f+Sin(i*13)*.76f,Sin(angle));
                        pen.Wisp(fire,fire+dir*((5.2f+2.1f*Cos(i*7))*bloom),.15f*streak,Hex(0xFFEC98,streak));
                    }
                }
                pen.Glow(fire,4.9f,Hex(0xFFFCC1,flash));
            }

            // Convection pulls incandescent pockets up a narrow, flared stem.
            float lift=t*.52f;
            for(int i=0;i<48;i++)
            {
                float f=Repeat(i/48f+lift,1);
                float angle=i*2.4f+t*1.12f;
                float width=(1.05f+3.9f*(f-.45f)*(f-.45f))*bloom;
                var radial=new Vector3(Cos(angle),0,Sin(angle));
                var pos=center+Vector3.up*(top*f)+radial*(width*(.69f+.21f*Cos(i*13)));
                float hot=Clamp01(heat*(.62f+.36f*Sin(i*7+f*5))+.14f);
                var tint=Color.Lerp(Hex(0x3A303A),Hex(0xFF5314),hot);
                tint=Color.Lerp(tint,Hex(0xFFF292),hot*hot*hot);
                tint.a=opacity*.94f*Clamp01(Min(f,1-f)*12);
                pen.Puff(pos,width*(.88f+.19f*Cos(i*13)),angle*.5f,tint);
                if(heat>0)
                {
                    var ember=pos+radial*(width*.95f);
                    pen.Wisp(ember-Vector3.up*(.32f+.55f*f),ember,.055f,Hex(0xFFCA57,tint.a*heat));
                }
            }

            // The underside spreads out first. The outer lobes roll up and
            // cool to ash while their lower edges still reflect the fire.
            pen.Glow(crown-Vector3.up*bloom,spread*2.05f,Hex(0xFF6722,heat*.78f));
            for(int layer=0;layer<3;layer++)
            {
                int count=layer==0?24:layer==1?19:27;
                for(int i=0;i<count;i++)
                {
                    float angle=2*PI*i/count+layer*.68f+t*.063f;
                    float roll=t*1.83f+i*2.4f;
                    var radial=new Vector3(Cos(angle),0,Sin(angle));
                    float rim=layer==0?.8f:layer==1?.42f:1;
                    float level=layer==0?-1.02f:layer==1?1.16f:.1f;
                    float r=spread*rim+bloom*(.43f*Cos(roll)+.34f*Sin(i*18));
                    float y=bloom*(level+.38f*Sin(roll)+.25f*Cos(i*13));
                    float size=bloom*((layer==1?2.32f:1.42f)+.31f*Sin(i*17)+.12f*t);
                    var pos=crown+radial*r+Vector3.up*y;
                    float fire=Clamp01(heat*(.73f+.21f*Sin(i*12+roll*.54f))+(layer==0?.38f:0)-.11f*y);
                    var ash=Color.Lerp(Hex(0x392E3B),Hex(0xBDA491),Clamp01(.42f+y*.31f+.22f*Sin(i*37)));
                    var ink=Color.Lerp(ash,Hex(0xFF4C0A),fire);
                    ink=Color.Lerp(ink,Hex(0xFFEA82),fire*fire*fire);
                    ink.a=.97f*opacity;
                    if(layer==2&&heat>0)
                        pen.Puff(pos-Vector3.up*size*.52f,size*.91f,angle,Hex(0xFF9218,heat*.94f));
                    pen.Puff(pos,size,angle+roll*.29f,ink);
                    if(layer==2)
                    {
                        // Smaller curls rise past the glowing lip and turn to cinders.
                        var edge=pos+radial*(size*.58f)+Vector3.up*(size*.56f*Sin(roll));
                        var curl=Color.Lerp(ash,ink,.69f);
                        curl.a=opacity*.89f;
                        pen.Puff(edge,size*(.52f+.14f*Cos(i*19)),roll*.42f,curl);
                        if(heat>0)
                            pen.Glow(pos-Vector3.up*size*.94f,size*.73f,Hex(0xFF7F17,heat*.63f));
                    }
                }
            }
            if(t<1.14f)
            {
                float light=1-StrikeEase(.3f,1.14f,t);
                pen.Glow(crown,spread*1.94f,Hex(0xFFCB38,light*.94f));
                pen.Glow(crown,spread*1.32f,Hex(0xFFFAD1,light));
            }
            // A thin condensation collar forms briefly below the crown.
            float mist=StrikeEase(.46f,1.05f,t)*(1-StrikeEase(1.3f,2.65f,t));
            if(mist>0)
                pen.PressureWave(center+Vector3.up*top*.55f,spread*(.56f+.29f*t),1.42f,.14f,Hex(0xFFEDD2,.32f*mist));
            StrikeSparks(center,t,2.6f);
        }

        // A low, fast blast: the pressure front outruns the jets of flame,
        // followed by separate ballistic arcs of steel and smaller embers.
        void BallisticBlast(Vector3 center,float t)
        {
            float push=1-Exp(-3.9f*t);
            float wave=1-StrikeEase(.43f,1.32f,t);
            if(wave>0)
            {
                float radius=5.95f*push;
                pen.PressureWave(center,radius,1.03f*push,.29f*push,Hex(0xFFE2A1,.86f*wave));
                pen.Ring(center+Vector3.up*(.3f*push),radius,.09f*push,Hex(0xFFFFD9,wave),.07f*wave);
            }
            float dust=StrikeEase(0,.21f,t)*(1-StrikeEase(.75f,2.15f,t));
            if(dust>0)
            {
                for(int i=0;i<36;i++)
                {
                    float angle=i*2.4f;
                    var dir=new Vector3(Cos(angle),0,Sin(angle));
                    float d=push*(4.23f+.56f*Cos(i*7)+.43f*t);
                    var pos=center+dir*d+Vector3.up*(.11f+.17f*t);
                    pen.Puff(pos,push*(.24f+.12f*Sin(i*3)+.39f*t),angle+t,Hex(0xB69678,.61f*dust));
                }
            }

            BallisticFireball(center,t);
            // Jets fan out at different elevations. The glowing ends cool
            // before the smoke, leaving streaks rather than a vertical column.
            for(int i=0;i<15;i++)
            {
                float u=t-.036f*(i%4);
                if(u<=0||u>=1.85f)continue;
                float angle=i*2*PI/15+.12f*Sin(i*23);
                var dir=new Vector3(Cos(angle),0,Sin(angle));
                float reach=(2.65f+.42f*(i%5))*(1-Exp(-6.4f*u));
                float lift=(.46f+.51f*(i*5%6))*(1-Exp(-5*u));
                float hot=1-StrikeEase(.34f,.93f+.113f*(i%4),u);
                float smoke=1-StrikeEase(.57f,1.79f,u);
                for(int j=0;j<5;j++)
                {
                    float f=(j+1)*.2f;
                    float width=(.78f-.53f*f+.23f*u)*(1-Exp(-12*u));
                    var p=center+dir*reach*f+Vector3.up*(.34f+lift*f+.34f*u+.12f*Sin(9*i+j));
                    var shade=Color.Lerp(Hex(0x332D33),Hex(0xFF5412),hot*(.68f+.28f*Sin(11*i+j+u*7)));
                    shade.a=.79f*smoke;
                    pen.Puff(p,width,angle+u+j,shade);
                    if(hot<=0)continue;
                    var edge=p+dir*width*.69f;
                    pen.Wisp(p-dir*width*2,edge,width*.56f,Hex(0xFF8112,hot));
                    pen.Puff(p-Vector3.up*width*.32f,width*.63f,angle-u*4,Hex(j%2==0?0xFFB222:0xFFF295,hot*.93f));
                    if(j==4)
                    {
                        var end=edge+dir*hot*.61f+Vector3.up*lift*.17f;
                        pen.Ray(Vector3.Lerp(center,p,.48f),end,width*.58f,Hex(0xFF650A,hot*.91f));
                        pen.Glow(edge,width*2.2f,Hex(0xFF7B12,hot*.81f));
                    }
                }
            }
            BallisticFragments(center,t);
        }

        void BallisticFireball(Vector3 center,float t)
        {
            float flash=1-StrikeEase(.04f,.41f,t);
            float expand=1-Exp(-10*t);
            float burn=1-StrikeEase(.31f,1.37f,t);
            float opacity=1-StrikeEase(1.15f,2.97f,t);
            var core=center+Vector3.up*(.68f+.81f*expand);
            for(int i=0;i<32;i++)
            {
                float angle=i*2.4f+.24f*t;
                var dir=new Vector3(Cos(angle),0,Sin(angle));
                float h=.44f+(i%6)*.22f+t*(.33f+.21f*Sin(7*i));
                float f=i/32f;
                var pos=center+(dir*(1.56f-.99f*f)+Vector3.up*h)*expand;
                float heat=Clamp01(burn*(.71f+.31f*Sin(37*i+6*t))+.34f*flash);
                var smoke=Color.Lerp(Hex(0x332C35),Hex(0x766963),Clamp01(h*.38f));
                var color=Color.Lerp(smoke,Hex(0xFF4809),heat);
                color=Color.Lerp(color,Hex(0xFFEE8B),heat*heat*heat);
                color.a=.83f*opacity;
                pen.Puff(pos,expand*(.63f+.18f*Sin(i*9)+t*.15f),angle+t*1.1f,color);
            }
            if(burn>0)pen.Glow(core,3.35f,Hex(0xFF7B0D,.71f*burn));
            if(flash>0)
            {
                pen.Glow(core,5.6f,Hex(0xFFB820,.96f*flash));
                for(int i=0;i<17;i++)
                {
                    float a=i*2.4f;
                    var ray=new Vector3(Cos(a),.65f*Sin(17*i),Sin(a));
                    pen.Wisp(core,core+ray*(2.6f+.96f*Sin(i*21)),.22f*flash,Hex(0xFFEF9F,flash));
                }
                pen.Glow(core,2.45f,Hex(0xFFFEDE,flash));
            }
        }

        void BallisticFragments(Vector3 center,float t)
        {
            if(t>2.45f)return;
            for(int i=0;i<86;i++)
            {
                float u=t-.014f*(i%9);
                if(u<=0)continue;
                bool heavy=i%4==0;
                float flight=.46f+.07f*(i*9%14)+.16f*Sin(i*23);
                float phase=u/flight;
                if(phase>1.39f)continue;
                float angle=i*2.4f+.15f*Cos(i*17);
                var dir=new Vector3(Cos(angle),0,Sin(angle));
                float reach=(heavy?3.7f:4.35f)+1.58f*Sin(i*5);
                float size=heavy?.104f+.026f*Cos(i*9):.037f;
                // Flight time determines the apex under constant gravity.
                // A single short hop follows the first ground contact.
                Vector3 Point(float s)
                {
                    float bounce=Max(0,s-1);
                    float h=s<1?s*(1-s):bounce*(.32f-bounce);
                    float d=1-(1-Min(s,1))*(1-Min(s,1))+.45f*bounce;
                    return center+dir*(reach*d)+Vector3.up*(.14f+Max(0,h)*flight*flight*8.35f);
                }
                var p=Point(phase);
                float glow=1-StrikeEase(.18f,1.18f,u);
                float fade=1-StrikeEase(1.22f,1.39f,phase);
                if(glow>0&&phase<1)
                {
                    var from=Point(Max(0,phase-.098f/flight));
                    pen.Ray(from,p,heavy?.066f:.033f,Hex(0xFF7311,glow));
                    if(heavy)pen.Glow(p,.33f,Hex(0xFF8F12,.89f*glow));
                }
                if(phase>=1&&phase<1.12f&&heavy)
                    pen.Puff(Point(1),.15f+(phase-1)*.95f,angle,Hex(0xD5B894,.67f));
                var tint=heavy?Hex(0x352C2C):Color.Lerp(Hex(0xC54212),Hex(0xFFF793),glow);
                tint.a=fade;
                pen.Chip(p,size,angle+u*(7+i%9),tint);
            }
        }

        void StrikeSparks(Vector3 center,float age,float scale)
        {
            if(age<.52f)pen.Glow(center+Vector3.up*.52f,4*scale,Hex(0xFFDF87,.9f*(1-age/.52f)));
            if(age>1.8f)return;
            for(int i=0;i<58;i++)
            {
                float angle=i*2.4f, speed=2.4f+(i%8)*.46f;
                var dir=new Vector3(Cos(angle),0,Sin(angle));
                Vector3 Point(float s)=>center+Vector3.up*(.35f+s*(3+(i*7%11)*.63f)-6.4f*s*s)+dir*(speed*(1-Exp(-s*1.4f))*.63f*scale);
                var spark=Point(age);
                if(spark.y<center.y)continue;
                pen.Ray(Point(Max(0,age-.065f)),spark,.026f*scale,Hex(0xFFB13B));
                pen.Chip(spark,.033f*scale,angle+age*6,Hex(i%3==0?0x4A332C:0xF95019));
            }
        }
    }
}
