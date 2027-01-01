using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class Signals
    {
        // Two chevrons distinguish moving companies from fixed shield icons.
        internal void MarchFlag(Vector3 foot,float size,Color color,bool returning,bool selected,bool relief)
        {
            var mid=foot+up*(size*.69f);
            var x=right*size;var y=up*size;
            void Flag(float r,Color ink)
            {
                var w=x*(.62f*r);var h=y*(.42f*r);
                Quad(mid-w+h,mid+w+h,mid+w-h,mid-w-h,ink);
                Tri(mid-w-h,mid+w-h,mid-h*1.61f,ink);
            }
            Flag(1.24f,Hud.Hex(0x0a1932));
            Flag(1.12f,selected?Hud.Hex(0xffd63c):relief?WarView.ReliefTint:Color.white);
            Flag(1,color);
            if(relief)
            {
                var center=mid-y*.04f;
                var dark=Hud.Hex(0x11223f);
                Line(center-x*.32f,center+x*.32f,.26f*size,dark,true);
                Line(center-y*.32f,center+y*.32f,.26f*size,dark,true);
                Line(center-x*.28f,center+x*.28f,.14f*size,WarView.ReliefTint,true);
                Line(center-y*.28f,center+y*.28f,.14f*size,WarView.ReliefTint,true);
                return;
            }
            int sign=returning?-1:1;
            for(int j=-1;j<=1;j+=2)
            {
                var tip=mid+y*(sign*.224f+j*.146f-.042f);
                var end=tip-y*(sign*.229f);
                Line(end-x*.27f,tip,.123f*size,Hud.Hex(0x152342),true);
                Line(end+x*.27f,tip,.123f*size,Hud.Hex(0x152342),true);
                Line(end-x*.27f,tip,.072f*size,Color.white,true);
                Line(end+x*.27f,tip,.072f*size,Color.white,true);
            }
        }

        internal void SiegeMeter(Vector3 p,float radius,float width,Color tint,float portion)
        {
            Ring(p,radius+width*.24f,width*1.5f,Hud.Hex(0x10203a,.83f),0,40);
            var before=Vector3.forward;
            int segments=Mathf.CeilToInt(portion*40);
            for(int i=1;i<=segments;i++)
            {
                float angle=2*PI*Min(portion,i/40f);
                var after=new Vector3(Sin(angle),0,Cos(angle));
                Quad(p+before*radius,p+after*radius,p+after*(radius-width),p+before*(radius-width),tint);
                before=after;
            }
            Glow(p+before*(radius-.5f*width),width*2.8f,Color.white);
        }

        internal void IslandStandard(Vector3 origin,int kind,Color banner,float size,float wave)
        {
            var center=origin+up*(1.11f*size);
            var x=right*size;var y=up*size;
            Color rim=Hud.Hex(0xfef9dc);
            Line(origin,center,.052f*size,Hud.Hex(0x233043),true);
            void Face(float span,Color ink)
            {
                var low=center-y*(.15f*span);
                var wide=x*(span*.474f);
                Quad(center-wide+y*.412f*span,center+wide+y*.412f*span,low+wide,low-wide,ink);
                Tri(low-wide,low+wide,center-y*(.56f*span),ink);
            }
            Face(1.18f,Hud.Hex(0x11233d));Face(1.084f,rim);Face(.955f,banner);
            Face(.845f,Hud.Hex(0x0d213a,.63f));
            void Mark(float x1,float y1,float x2,float y2)=>
                Line(center+x1*x+y1*y,center+x2*x+y2*y,size*.083f,rim,true);
            switch(kind)
            {
                case 2: // Port anchor
                    Mark(0,-.199f,0,.232f);Mark(-.139f,.085f,.139f,.085f);
                    Mark(-.219f,-.054f,0,-.2f);Mark(0,-.2f,.219f,-.054f);
                    break;
                case 3:
                    Mark(0,.245f,0,-.241f);Mark(-.264f,-.112f,0,.073f);
                    Mark(.264f,-.112f,0,.073f);Mark(-.097f,-.23f,.097f,-.23f);
                    break;
                case 5:
                    Mark(-.227f,0,.227f,0);Mark(-.143f,-.232f,-.143f,.223f);Mark(.143f,-.232f,.143f,.223f);
                    break;
                case 1:
                    Mark(.104f,.24f,-.123f,-.022f);Mark(-.123f,-.022f,.117f,.014f);Mark(.117f,.014f,-.124f,-.25f);
                    break;
                default: Burst(center,.276f*size,rim,5,PI*.5f,.488f);break;
            }
            if(wave>0)Glow(center,.776f*size,Hud.Hex(0xffd953,.68f*wave));
        }

        // Painted bands meet the open sea behind the pier. Depth testing lets
        // the ships, palms and marching formation break the skyline.
        internal void Sunset(Vector3 horizon,Vector3 sun,float clock)
        {
            void Gradient(float lo,float hi,int bottom,int top)
            {
                var a=horizon+up*lo;var b=horizon+up*hi;
                int i=colors.Count;
                Quad(a-right*22,a+right*22,b+right*22,b-right*22,Hud.Hex(bottom));
                colors[i+2]=colors[i+3]=Hud.Hex(top);
            }
            Gradient(-.19f,.3f,0xffc14f,0xffac49);
            Gradient(.3f,1.26f,0xffac49,0xff7876);
            Gradient(1.26f,2.657f,0xff7876,0xb4649d);
            Gradient(2.657f,9,0xb4649d,0x3b408b);
            Gradient(9,24,0x3b408b,0x1f2556);
            Glow(sun,2.282f,Hud.Hex(0xffc23c,.75f));
            Glow(sun,1.11f,Hud.Hex(0xff985b,.74f));
            Glow(sun,.652f,Hud.Hex(0xfff299,.957f));
            Burst(sun,.324f,Hud.Hex(0xfffee2),16,0,1);
            for(int i=0;i<34;i++)
            {
                float height=.352f+Repeat(.764f*i,3.39f);
                float span=.172f+Repeat(3.278f*i,.986f);
                var origin=horizon+up*height+right*(Repeat(clock*.087f+i*6.928f,20)-16);
                for(int j=0;j<7;j++)
                {
                    float rise=.042f+span*(.061f+.053f*Sin(i+2*j));
                    var point=origin+right*span*(.263f*j-.751f);
                    var baseInk=Hud.Hex(0xffdb96,.692f);
                    Wisp(origin-right*span,point+up*rise,rise,baseInk);
                    Wisp(point+up*rise,origin+right*span,rise,Hud.Hex(0xffb988,.735f));
                    Wisp(point+up*(rise*1.45f),origin+right*.83f*span,.811f*rise,Hud.Hex(0xcd6299,.67f));
                }
            }
            // Distant peaks emerge from the water line, away from the solar disc.
            for(int side=0;side<2;side++)
            {
                float x=side==0?-16.6f:-9.184f;
                for(int j=0;j<19;j++)
                {
                    float width=.201f+.188f*Sin(2.387f*j)*Sin(2.387f*j);
                    float height=(.102f+.102f*Sin(3.217f*j)+.147f*Sin(.8f*j))*Sin(PI*(j+1)/20);
                    var basePoint=horizon+right*x;
                    var top=basePoint+up*(.143f+height);
                    Tri(basePoint-right*width-up*.119f,top,basePoint+right*width-up*.119f,Hud.Hex(0x855379));
                    Tri(basePoint-right*.011f-up*.041f,top,basePoint+right*width-up*.119f,Hud.Hex(0xbd6c73));
                    x+=.199f;
                }
            }
            for(int j=0;j<8;j++)
            {
                var p=horizon+right*(.361f*j-9.24f)+up*(.862f+.087f*Sin(.714f*j));
                float flap=.039f+.043f*Sin(clock*2.4f+j);
                Wisp(p,p+right*.082f+up*flap,.014f,Hud.Hex(0x654273));
                Wisp(p,p-right*.083f+up*flap,.014f,Hud.Hex(0x654273));
            }
        }
    }

    sealed partial class WarView
    {
        static readonly int[] Flags={0x379aff,0xff4b3a,0x34e680,0xcdaaff};
        static readonly int[] ChartSites={2,9,3,4,10,12,0,0};
        static readonly int[] ContractBuildings={12,10,-1,1,3,4,0};
        static Color Team(int team,float alpha=1)=>Hex(Flags[team],alpha);

        Piece Structure(int key,int kind,int level,int team,Vector3 p,float yaw=0,float scale=1)
        {
            var building=ObjectAt(key,kind,true,level,team);
            building.T.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));
            building.T.localScale=Vector3.one*scale;
            if(mode!=4&&kind!=17)
            {
                float w=(kind>=18?1.02f:kind is 0 or 2?3:kind==4?4:kind==11?1:2)*scale;
                float d=(kind>=18?1.04f:kind==0?3:kind is 11 or 12?1:2)*scale;
                if(Abs(Sin(yaw*Deg2Rad))>.7f)(w,d)=(d,w);
                var foot=p+Vector3.up*.067f;
                if(mode==1||kind>=18)
                    pen.Ring(foot+Vector3.right*w*.076f,w*.59f,0,Hex(0x160c16),.29f,9);
                else
                {
                    pen.Tile(foot,w+.117f,d+.117f,Hex(0x1d1527,.35f));
                    pen.Tile(foot+new Vector3(.137f,0,-.11f),w+.193f,d+.176f,Hex(0x161325,.24f));
                    pen.Tile(foot+new Vector3(.212f,0,-.151f),w+.232f,d+.235f,Hex(0x241e39,.127f));
                }
            }
            if(level>0&&kind is 2 or 9&&mode!=1)
            {
                Vector3 chimney=kind==2?new Vector3(-1.11f,1.623f,.45f):new Vector3(.32f,1.93f+.091f*level,.4f);
                for(int j=0;j<6;j++)
                {
                    float f=Repeat(elapsed*.394f+j/6f+key*.081f,1);
                    var cloud=building.T.TransformPoint(chimney)+new Vector3(f*f*.519f,.773f*f,.09f*f)*scale;
                    pen.Puff(cloud,scale*(.099f+.207f*f),elapsed*.49f+j,Hex(0xf5f1e6,.677f*(1-f)));
                }
            }
            return building;
        }

        void Base(WarCompany c)
        {
            int entry=0;
            foreach(var b in c.Buildings)
            {
                var mid=At(b.X+(WarData.Width(b)-1)*.5f,b.Y+(WarData.Height(b)-1)*.5f);
                var piece=Structure(1000+entry,b.Kind,b.Level,0,mid,b.Rotation*90);
                entry++;
                if(b.Level==0)
                {
                    float phase=Repeat(elapsed*1.27f,1);
                    var spark=mid+new Vector3(Cos(elapsed)*.41f,.2f,Sin(elapsed)*.42f);
                    pen.Pop(spark,.136f*(1-phase),phase);
                }
                else
                {
                    // Small, idle workshop vignettes sit within the building footprint.
                    var t=piece.T;
                    switch(b.Kind)
                    {
                        case 1:
                            Unit(-110,0,false,t.TransformPoint(0,.117f,-.696f),90+b.Rotation*90,.652f);
                            break;
                        case 2:
                            Unit(-111,1,false,t.TransformPoint(.418f,.112f,-.91f),54+b.Rotation*90,.962f);
                            break;
                        case 4:
                            Unit(-112,5,false,t.TransformPoint(1.218f,.204f,-.08f),90+b.Rotation*90,.848f);
                            break;
                    }
                }
            }
            // Shore installations outside the construction grid are not selectable.
            Structure(-20,10,1,0,At(1.38f,-.657f),29,.723f);
            Structure(-21,10,1,0,At(22,-.671f),-25,.834f);
            Unit(-31,4,false,At(9.572f,-3.28f,-.196f),0,1.985f);
            // A supply fleet is moored clear of the southern build lots.
            Unit(-34,3,false,At(5.798f,22.618f,-.186f),-4,2.397f);
            Unit(-35,12,false,At(10.441f,22.439f,-.178f),-6,1.441f);
            Unit(-36,12,false,At(12.976f,22.568f,-.178f),-6,1.341f);
            Structure(-37,1,1,0,At(8.741f,20.737f,.157f),0,.671f);
            if(c.Level(3)>0)
            {
                Unit(-32,3,false,At(14.562f,-3.328f,-.181f),0,1.711f);
                Unit(-33,12,false,At(17.74f,-3.294f,-.186f),170,1.089f);
            }
            int row=0,sea=0,air=0;
            foreach(var u in c.Units)
            {
                if(WarRules.Away(c,u.Id))continue;
                int domain=WarData.Domain(u.Kind);
                if(domain==1)
                {
                    if(sea<4)Unit(-60-sea,u.Kind,false,At(5+sea*4.37f,-4.8f,-.184f),6,1.253f);
                    sea++;
                }
                else if(domain==2)
                {
                    if(air<3)
                    {
                        float x=Repeat(elapsed*2.42f-air*1.82f,44)-10;
                        Unit(-70-air,u.Kind,false,At(x,4+air*1.385f,2.311f),0,1.08f,1);
                    }
                    air++;
                }
                else if(row<12)
                {
                    var p=At(7.47f+(row%6)*1.572f,12.679f+row/6*1.29f,.092f);
                    if(!Occupied(c,p))Unit(-80-row,u.Kind,false,p,67,u.Kind==0?.996f:.886f);
                    row++;
                }
            }
            for(int i=0;i<4;i++)
            {
                int sign=i%2==0?1:-1;
                var pos=At(12f+sign*(Repeat(i*7.521f+elapsed*1.218f,21.27f)-10.635f),16.49f+.214f*sign,.074f);
                if(!Occupied(c,pos))Unit(-11-i,-1,false,pos,sign==1?0:180,.713f,1);
            }
        }

        static bool Occupied(WarCompany c,Vector3 p)
        {
            foreach(var b in c.Buildings)
                if(p.x>b.X-.868f&&p.x<b.X+WarData.Width(b)-.132f&&-p.z>b.Y-.823f&&-p.z<b.Y+WarData.Height(b)-.177f)return true;
            return false;
        }

        // Plant only on unoccupied lots. Clusters share three meshes, and
        // disappear automatically as buildings or walls take over their sites.
        static readonly Vector2[] Gardens={
            new(1.87f,2.54f),new(2.47f,3.061f),new(4.76f,1.42f),new(6.122f,.73f),
            new(8.174f,1.64f),new(9.785f,1.56f),new(10.172f,3.722f),new(13.54f,1.513f),
            new(15.16f,.838f),new(16.3f,1.52f),new(18.711f,1.61f),new(20.687f,2.38f),
            new(1.71f,6.771f),new(2.475f,5.46f),new(.702f,7.65f),new(4.394f,8.43f),
            new(2.347f,9.843f),new(3.297f,9.792f),new(6.691f,4.025f),new(7.151f,5.685f),
            new(9.971f,5.694f),new(10.163f,7.582f),new(7.651f,6.482f),new(9.05f,9.835f),
            new(14.354f,9.756f),new(16.314f,6.868f),new(15.161f,5.635f),new(14.47f,6.2f),
            new(19.852f,4.245f),new(21.047f,4.05f),new(19.622f,7.856f),new(21.163f,9.5f),
            new(21.984f,9.891f),new(1.466f,12.312f),new(.462f,13.776f),new(3.956f,14.75f),
            new(4.123f,13.384f),new(6.899f,14.48f),new(16.467f,13.18f),new(17.046f,14.14f),
            new(19.785f,12.418f),new(21.15f,14.4f),new(22.64f,12.84f),new(21.967f,13.492f),
            new(2.533f,17.91f),new(3.45f,18.709f),new(4.934f,18.112f),new(6.15f,18.42f),
            new(8.075f,17.648f),new(8.892f,18.551f),new(14.442f,18.87f),new(15.26f,18.322f),
            new(17.787f,18.102f),new(18.82f,17.931f),new(20.732f,17.811f),new(22.19f,18.566f)
        };

        void Grove(List<WarBuilding> layout)
        {
            for(int j=0;j<Gardens.Length;j++)
            {
                var p=Gardens[j];
                if(raid&&p.y>15&&p.x>7&&p.x<17)continue;
                bool clear=true;
                foreach(var b in layout)
                    if(p.x>b.X-1&&p.x<b.X+WarData.Width(b)&&p.y>b.Y-1&&p.y<b.Y+WarData.Height(b))
                    {clear=false;break;}
                if(!clear)continue;
                int tree=(j%4) switch {0=>18,1=>19,_=>20};
                float s=tree==18?1.122f+.164f*Sin(j):.823f+.172f*Sin(j);
                Structure(6200+j,tree,1,0,At(p.x,p.y),j*82,s);
            }
        }

        // Keep routes and markers legible at world scale. At close range
        // stop enlarging the models so a building stays on its foundation.
        float ChartModelScale=>Clamp(1.9f*Pow(20/Max(pixels,1),.52f),1,5.8f);
        float ChartInk=>Clamp(18/pixels,.28f,9);
        public float MapIconPixels=>pixels*ChartModelScale;

        internal static Color RouteTint(WarLeg mode)=>mode switch
        {
            WarLeg.Bridge=>Hex(0xffcc54),
            WarLeg.Transport or WarLeg.Landing=>Hex(0x73ff9f),
            WarLeg.Fleet=>Hex(0xcaacff),
            WarLeg.Air=>Hex(0xff98ac),
            _=>Hex(0x0bf3ff)
        };

        void Plot(List<WarPoint> path,bool primary,bool returning=false,bool markGoal=true,int slot=-1)
        {
            if(path==null||path.Count<2)return;
            float ink=ChartInk;
            var lift=cam.transform.forward*(-5-ChartModelScale*3);
            float spacing=.685f*ink;
            float next=Repeat(elapsed*1.31f*ink,spacing);
            var eye=At(focus.x,focus.y);
            float reach=cam.orthographicSize*(cam.aspect+2)+5;
            for(int step=1;step<path.Count;step++)
            {
                // Mode belongs to the segment ending at i on the outbound
                // journey. Reverse traversal changes the arrows, not the mode.
                int i=returning?path.Count-step:step;
                var from=path[returning?i:i-1];var to=path[returning?i-1:i];
                var a=At(from.X,from.Y,.257f)+lift;
                var b=At(to.X,to.Y,.257f)+lift;
                var tint=primary?RouteTint(path[i].Mode):slot>=0?ColumnTint(slot):Hex(0xf6cb44,.872f);
                var dir=b-a;
                float len=dir.magnitude;
                if(len<.001f)continue;
                dir/=len;
                // A wider escort trace stays visible when sharing the ferry lane.
                pen.Line(a,b,(slot>=0?.42f:!primary?.23f:markGoal?.604f:.95f)*ink,Hex(0x082e45,.926f));
                pen.Line(a,b,(slot>=0?.26f:!primary?.115f:markGoal?.437f:.81f)*ink,tint);
                if(!primary)continue;
                // Skip off-screen dashes even on a route across the entire map.
                float near=Vector3.Dot(eye+lift-a,dir);
                float first=Max(0,near-reach),last=Min(len,near+reach);
                var right=Vector3.Cross(dir,Vector3.up);
                for(float t=first+Repeat(next-first,spacing);t<last;t+=spacing)
                {
                    var p=a+dir*t;
                    pen.Line(p-dir*Min(t,.261f*ink),p,.106f*ink,White);
                    if(t>.4f*ink&&Repeat(t,4*spacing)<spacing)
                    {
                        pen.Line(p+(-dir*.221f+right*.185f)*ink,p,.101f*ink,White);
                        pen.Line(p+(-dir*.221f-right*.185f)*ink,p,.101f*ink,White);
                    }
                }
                next=Repeat(next-len,spacing);
            }
            if(!primary||!markGoal)return;
            for(int i=1;i<path.Count-1;i++)
            {
                if((path[i].Mode==WarLeg.Transport)==(path[i+1].Mode==WarLeg.Transport))continue;
                var pier=At(path[i].X,path[i].Y,.26f)+lift;
                pen.Ring(pier,.58f*ink,.16f*ink,Hex(0x09213c),.86f,16);
                pen.Ring(pier,.46f*ink,.12f*ink,White,.14f,16);
                pen.Ring(pier,.28f*ink,0,RouteTint(WarLeg.Transport),1,16);
            }
            var goal=path[returning?0:path.Count-1];
            var pin=At(goal.X,goal.Y,.104f)+lift;
            float beat=Repeat(elapsed*.65f,1);
            pen.Ring(pin,(1.286f+beat*.942f)*ChartModelScale,.108f*ink,Hex(0xffde58,1-beat));
            if(zoom<=1.5f)pen.Ring(pin,1.48f*ChartModelScale,.109f*ink,Amber);
            pen.Brackets(pin,Amber,1.184f*ChartModelScale);
        }

        internal static readonly Color ReliefTint=Hex(0x61FFCB);
        readonly Dictionary<(int Seat,long Start,bool Home,bool Defense),int> reliefLead=new();
        readonly Dictionary<int,WarExpedition> contactColumns=new();

        // The simulation samples the objective centre. Deploy short of the
        // objective as the force approaches, leaving its garrison in view.
        Vector3 Column(WarExpedition e,out Vector3 facing,out float deployed)
        {
            var q=e.Sample(ExpeditionTime);
            var p=At(q.X,q.Y);
            float yaw=q.Heading*Deg2Rad;
            facing=new Vector3(Cos(yaw),0,-Sin(yaw));
            if(e.ContactWith>0)
            {
                // Leave room around the road contact for both formations.
                // Both map picking and rendering use the same offset.
                deployed=1;
                if(!contactColumns.TryGetValue(e.ContactWith,out var other))return p;
                var b=other.Sample(ExpeditionTime);
                var target=At(b.X,b.Y);
                var delta=target-p;
                facing=delta.sqrMagnitude>.001f?delta.normalized:e.ContactDefender?Vector3.left:Vector3.right;
                return (p+target)*.5f-facing*(2.37f*ChartModelScale);
            }
            var goal=e.Path[e.Path.Count-1];
            if(e.AssistStart>0)
            {
                // Keep the relief column on its approach road. The head of
                // each army already occupies the middle of the engagement.
                float gap=Min(e.Distance()*ChartScale*.5f,ChartModelScale*(3.4f+Min(6,e.Count)*.85f));
                deployed=1-Clamp01(Vector3.Distance(p,At(goal.X,goal.Y))/Max(.001f,gap*1.5f));
                return p-facing*(deployed*gap*(e.Phase==2?-1:1));
            }
            float stand=ChartModelScale*(e.Site==21?5.24f:4.32f);
            deployed=SmoothStep(1,0,Vector3.Distance(p,At(goal.X,goal.Y))/(stand*2.52f));
            // Keep a support column clear of an assault on the same destination.
            // The reverse leg must start from the same side of the objective.
            var offset=facing*stand;
            if(e.ReliefStart>0)
            {
                bool first=reliefLead.TryGetValue((e.ReliefFor,e.ReliefStart,e.ReliefHome,e.ReliefDefender),out int lead)&&e.Seat==lead;
                if(e.NpcJoint&&e.ReliefDefender)offset*=.56f;
                offset+=Vector3.Cross(facing,Vector3.up)*(ChartModelScale*(first?-3.6f:3.6f));
            }
            return p-offset*(deployed*(e.Phase==2?-1:1));
        }
        public Vector3 ExpeditionPixel(WarExpedition e)=>cam.WorldToScreenPoint(Column(e,out _,out _));

        // Both the chart and the radar use the untravelled part of the real
        // itinerary. Keep the simulation's path in outbound order.
        internal readonly List<Vector2> HoverRoute=new();

        internal void HighlightMarch(WarExpedition e,Color tint)
        {
            bool paused=e.ContactWith>0;
            if(e.Phase==1&&!paused||e.Path.Count<2)return;
            var q=e.Locate(ExpeditionTime,out int leg);
            HighlightRoute(e.Path,leg,new Vector2(q.X,q.Y),e.Phase==2||e.ContactReturn,paused,tint,Column(e,out _,out _));
        }

        internal void HighlightMarch(WarRun r,bool fleet,bool paused,Color tint)
        {
            // A naval escort and the main body have independent waypoints and
            // leg indices, even though both arrive on the same clock.
            var start=fleet?new Vector2(r.FleetX,r.FleetY):new Vector2(r.X,r.Y);
            HighlightRoute(fleet?r.Fleet:r.Path,fleet?r.FleetLeg:r.Leg,start,
                r.Phase==3||r.ContactReturn,paused,tint);
        }

        void HighlightRoute(List<WarPoint> path,int leg,Vector2 start,bool returning,bool paused,Color tint,Vector3? marker=null)
        {
            if(path==null||path.Count<2)return;
            int step=returning?-1:1;
            leg=Clamp(leg,1,path.Count-1);
            HoverRoute.Add(start);
            for(int i=returning?leg-1:leg;i>=0&&i<path.Count;i+=step)
            {
                var node=new Vector2(path[i].X,path[i].Y);
                if(node!=HoverRoute[HoverRoute.Count-1])HoverRoute.Add(node);
            }
            if(HoverRoute.Count<2){HoverRoute.Clear();return;}

            float ink=ChartInk,model=ChartModelScale;
            var lift=-cam.transform.forward*(5+model*3);
            Vector3 Spot(Vector2 p)=>At(p.x,p.y,.27f)+lift;
            var eye=Spot(focus);
            float reach=cam.orthographicSize*(cam.aspect+2)+5;
            var edge=Hex(0x071c35);
            var goal=Spot(HoverRoute[HoverRoute.Count-1]);
            // Anchor the chevrons to the fixed destination so they keep
            // flowing across bends as the head of the column advances.
            float gap=2.2f*ink;
            float offset=paused?gap*.5f:Repeat(-elapsed*1.65f*ink,gap);
            for(int i=HoverRoute.Count-1;i>0;i--)
            {
                var a=Spot(HoverRoute[i-1]);
                var b=Spot(HoverRoute[i]);
                var delta=b-a;
                float length=delta.magnitude;
                if(length<.001f)continue;
                var forward=delta/length;
                var right=Vector3.Cross(forward,Vector3.up);
                pen.Line(a,b,.65f*ink,edge,true);
                pen.Line(a,b,.43f*ink,tint,true);
                float near=Vector3.Dot(b-eye,forward);
                float lo=Max(0,near-reach),hi=Min(length-.37f*ink,near+reach);
                for(float t=lo+Repeat(offset-lo,gap);t<hi;t+=gap)
                {
                    var tip=b-forward*t;
                    var tail=tip-forward*(.36f*ink);
                    var wing=right*(.27f*ink);
                    pen.Line(tail+wing,tip,.27f*ink,edge,true);
                    pen.Line(tail-wing,tip,.27f*ink,edge,true);
                    pen.Line(tail+wing,tip,.12f*ink,White,true);
                    pen.Line(tail-wing,tip,.12f*ink,White,true);
                }
                offset=Repeat(offset-length,gap);
            }
            // Deployed units stand a little short of the logical position.
            var origin=Spot(start);
            if(marker is Vector3 anchor&&(anchor+lift-origin).sqrMagnitude>ink*ink*.25f)
            {
                pen.Line(anchor+lift,origin,.39f*ink,edge,true);
                pen.Line(anchor+lift,origin,.2f*ink,tint,true);
            }
            float radius=Max(model*1.45f,ink*.87f);
            float pulse=Repeat(elapsed*.75f,1);
            pen.Ring(goal,radius,.32f*ink,edge,0,40);
            pen.Ring(goal,radius,.17f*ink,tint,0,40);
            pen.Ring(goal,radius*(1+pulse*.64f),.09f*ink,new Color(tint.r,tint.g,tint.b,1-pulse),0,40);
        }

        void MarchGuide(WarExpedition e,Vector3 lift,float ink,Color tint)
        {
            var path=e.Path;
            for(int i=1;i<path.Count;i++)
            {
                var from=path[e.Phase==2?i:i-1];var to=path[e.Phase==2?i-1:i];
                var a=At(from.X,from.Y)+lift;var b=At(to.X,to.Y)+lift;
                var dir=b-a;
                float len=dir.magnitude;
                if(len<.01f)continue;
                dir/=len;
                pen.Line(a,b,.154f*ink,Hex(0x0c233a,.7f),true);
                pen.Line(a,b,.081f*ink,tint,true);
                var side=Vector3.Cross(dir,Vector3.up);
                float step=Max(1.43f*ink,len/44);
                for(float u=Repeat(elapsed*.9f,1)*step;u<len;u+=step)
                {
                    var tip=a+dir*u;
                    pen.Line(tip+(-dir+side)*(.21f*ink),tip,.086f*ink,White,true);
                    pen.Line(tip+(-dir-side)*(.21f*ink),tip,.086f*ink,White,true);
                }
            }
        }

        void ChartVolley(Vector3 from,Vector3 to,float age,float scale,bool heavy)
        {
            float flight=heavy?.34f:.18f;
            if(age<.108f)
            {
                pen.Glow(from,.55f*scale,Hex(0xff831c,.84f));
                pen.BattleBurst(from,.29f*scale,Hex(0xfffcca),6,age*8);
            }
            if(age<flight)
            {
                float t=age/flight;
                Vector3 Trace(float u)=>Vector3.Lerp(from,to,u)+Vector3.up*((heavy?2.46f:.26f)*scale*u*(1-u));
                pen.Ray(Trace(Max(0,t-.34f)),Trace(t),scale*.077f,Hex(0xffba31));
                return;
            }
            float f=(age-flight)/.58f;
            if(f>=1)return;
            if(f<.46f)
            {
                float r=(.34f+f*.94f)*scale;
                pen.Glow(to,r*1.87f,Hex(0xff6713,.85f));
                pen.BattleBurst(to,r,Hex(0xff6006),7,f*2);
                pen.BattleBurst(to,r*.72f,Hex(0xffd035),6,-f*2);
                pen.BattleBurst(to,r*.5f,White,5,f*2);
                pen.Ring(to,r*1.3f,.053f*scale,Hex(0xffe9aa,1-2*f),0,16);
            }
            for(int i=-1;i<=1;i++)
            {
                var plume=to+new Vector3(i*.24f+f*.21f,f*(1.34f-.29f*i),0)*scale;
                pen.BattleCloud(plume,(.121f+.26f*f)*scale,f*2+i,Hex(0x464153,.88f*(1-f)));
                if(heavy)pen.Chip(to+new Vector3(i*.99f,1.28f-f*2,0)*(scale*f),.069f*scale,i+f*7,Hex(0xff9527,1-f));
            }
        }

        void Counterfire(WarExpedition e,WarFront world,Vector3 goal,Vector3 mid,Vector3 side,
                         float time,float model,float ink,bool enemy)
        {
            int team=e.Target>=0?world.Seats[e.Target].Nation:e.Site>=0?world.Sites[e.Site].Nation:-1;
            var tint=Team(team<0?3:team);
            // A neutral site has a standing guard. Captured sites can also
            // deploy the reinforcements that actually reached their garrison.
            int reserve=e.Target>=0?world.Seats[e.Target].Strength:e.Site>=0?world.Sites[e.Site].Garrison+1:1;
            int shown=zoom<4?0:Min(3,reserve);
            if(shown==0)
            {
                ChartVolley(goal+Vector3.up*(model*.74f),mid,Repeat(time+.67f,1.54f),model*.82f,false);
                return;
            }
            var front=(mid-goal).normalized;
            for(int i=0;i<shown;i++)
            {
                int wing=i==0?1:i==1?-1:0;
                var pos=goal+(side*(wing*1.45f)+front*(wing==0?1.27f:.32f))*model;
                int kind=i==0&&e.Target>=0&&world.Seats[e.Target].Orders>=2?1:0;
                var target=mid+side*(wing*.48f*model)+Vector3.up*(.23f*model);
                var dir=target-pos;
                float age=Repeat(time+.46f+i*.59f,1.84f);
                float scale=model*(kind==0?1.29f:.89f);
                var guard=Unit(15100+e.Seat*4+i,kind,!enemy,pos+Vector3.up*(UnitHeight(kind)*scale),
                    Atan2(-dir.z,dir.x)*Rad2Deg,scale,0,age);
                pen.Ring(pos,.57f*model,.082f*ink,tint,0,16);
                ChartVolley(guard.Model.AutocannonTip,target,age,model*.8f,kind==1);
            }
        }

        // Pick the rendered figures and flags even when a convoy is spread
        // out. This list is rebuilt exclusively from the viewer's sight.
        public readonly List<(WarExpedition Force,Vector3 Pixel,float Radius)> FormationMarkers=new();
        void Columns(WarCompany c,WarFront world,Vector3 lift,float model,float ink)
        {
            HoverRoute.Clear();
            FormationMarkers.Clear();
            PlayerMarkers.Clear();
            reliefLead.Clear();
            contactColumns.Clear();
            foreach(var e in Sight.Forces)
                if(e.ContactWith>0)contactColumns[e.Seat+1]=e;
            pen.BeginBattleEffects(cam);
            foreach(var signal in Sight.Signals)
            {
                var point=At(signal.X,signal.Y,.16f)+lift;
                pen.Ring(point,(1.1f+.16f*Sin(elapsed*7))*model,.14f*ink,Amber,0,24);
                pen.Glow(point,.6f*model,Salmon);
            }
            foreach(var e in Sight.Forces)
            {
                if(e.Count<1||e.Path.Count<2)continue;
                var seat=world.Seats[e.Seat];
                var color=Team(seat.Nation);
                bool tracked=e.Seat==TrackedSeat,combat=e.Phase==1,relief=e.ReliefStart>0;
                bool assist=e.AssistStart>0;
                var route=relief||assist?ReliefTint:color;
                if(relief)
                {
                    var call=(e.ReliefFor,e.ReliefStart,e.ReliefHome,e.ReliefDefender);
                    if(!reliefLead.ContainsKey(call))reliefLead.Add(call,e.Seat);
                }
                bool contact=e.ContactWith>0;
                bool paired=contactColumns.TryGetValue(e.ContactWith,out var other);
                if(c!=null&&seat.Nation==world.Seats[c.Seat].Nation&&(tracked&&!contact||assist&&!combat&&zoom>3))
                    MarchGuide(e,lift,ink,route);
                var anchor=Column(e,out var fore,out var deployed);
                if(!pen.VisibleEffect(anchor,model*6))continue;
                var side=Vector3.Cross(fore,Vector3.up);
                var formationLift=lift*1.3f;
                var mid=anchor+formationLift;
                var end=e.Path[e.Path.Count-1];
                var goal=contact?(paired?mid+fore*(4.74f*model):mid):At(end.X,end.Y)+lift*1.3f;
                var strike=goal+Vector3.up*(.57f*model);
                bool support=e.Mission==3&&e.Site>=0;
                bool firing=contact?paired:combat&&!support&&!relief&&!assist;
                bool publicFight=combat&&!relief&&!assist&&(e.Record?.Start>0||paired);
                if(combat&&!relief&&!assist)
                {
                    if(!contact)
                        pen.SiegeMeter(goal,(e.Site==21?2.62f:1.59f)*model,.155f*ink,color,e.Progress(ExpeditionTime));
                    else if(!paired||!e.ContactDefender)
                    {
                        var point=(mid+goal)*.5f;
                        pen.SiegeMeter(point,1.14f*model,.155f*ink,Amber,e.Progress(ExpeditionTime));
                        if(publicFight)FormationMarkers.Add((e,cam.WorldToScreenPoint(point),Clamp(model*pixels*1.4f,14,70)));
                    }
                }
                else if(!combat&&!tracked)
                {
                    float pulse=Repeat(elapsed*1.67f+e.Seat*.39f,1);
                    for(int j=0;j<2;j++)
                    {
                        var tip=mid+fore*(1.36f*model+ink*(j+pulse)*.83f);
                        pen.Line(tip+(-fore+side)*(.27f*ink),tip,.133f*ink,route,true);
                        pen.Line(tip+(-fore-side)*(.27f*ink),tip,.133f*ink,route,true);
                    }
                }
                int shown=Min(e.Count,zoom<2&&!tracked?1:zoom<4?3:8);
                var record=paired&&e.ContactDefender?other.Record:e.Record;
                bool terrainFire=firing&&record is {FieldCell:>0};
                var roster=(contact||terrainFire)&&record?.Start>0?(e.ContactDefender?record.Guards:record.Squad):null;
                if(assist&&e.Survivors is {Count:>0})roster=e.Survivors;
                if(roster!=null)shown=Min(shown,roster.Count);
                int lead=e.Kind;
                // National rapid transport carries the whole land squad over
                // the water. It is a map marker, never a free combat actor.
                if(relief&&!combat&&WarData.Domain(lead)==0)
                {
                    if(!e.JointAttack){lead=7;shown=1;}
                    else if(e.Domain(ExpeditionTime)==1){lead=4;shown=1;}
                }
                if(lead==3&&!relief&&!combat)
                {
                    // Switch to carriers on the approach to the harbour.
                    var q=e.Sample(ExpeditionTime);
                    if(geography.Shore(q.X,q.Y)>0)lead=10;
                }
                bool enemy=c!=null&&seat.Nation!=c.Seat/32;
                float time=(ExpeditionTime-e.Start)*.001f;
                for(int i=0;i<shown;i++)
                {
                    int kind=roster!=null?roster[i].Kind:i==0?lead:relief?e.ReliefSecond:lead switch
                    {
                        3=>12,5=>5,10=>10,_=>i%3==0&&seat.Orders>=2?1:0
                    };
                    int row=(i+1)/2,wing=i==0?0:i%2==0?1:-1;
                    // Form a slim column along the road or bridge. Boats
                    // and aircraft use a wider V, then deploy at the target.
                    var line=WarData.Domain(kind)==0
                        ?fore*(((shown-1)*.5f-i)*(kind==0?.87f:1.08f))+side*(wing*.16f)
                        :fore*((shown/2)*.43f-row*1.08f)+side*(wing*(row%2==1?.76f:1.38f));
                    var fan=side*(wing*(row*.73f+.48f))-fore*((row%2)*.63f+row*.12f);
                    if((contact||assist)&&WarData.Domain(kind)==0)
                        fan=-fore*(i*.97f)+side*(wing*.09f);
                    var at=mid+Vector3.Lerp(line,fan,deployed)*model;
                    bool shooting=firing&&(!terrainFire||roster!=null&&
                        (record.RecentShots&WarRecord.ShotBit(roster[i].Id,e.ContactDefender))!=0);
                    var aim=shooting?strike-at:fore;
                    float age=shooting?Repeat(time+i*.249f+e.Seat*.133f,1.37f):100;
                    // Bank clear after each strafing pass. Use complete orbits
                    // over the engagement so the wing rejoins at the same point.
                    if(combat&&kind==5)
                    {
                        float lap=Repeat(time,5);
                        if(shooting)age=lap;
                        float angle=lap*(2*PI/5);
                        float bank=wing==0?1:wing;
                        at+=(fore*Sin(angle)+side*(bank*(1-Cos(angle))))*(model*(2.14f+row*.19f));
                        aim=fore*Cos(angle)+side*(bank*Sin(angle));
                    }
                    float yaw=Atan2(-aim.z,aim.x)*Rad2Deg;
                    float size=model*(kind==0?1.48f:.91f);
                    var actor=Unit(13000+e.Seat*10+i,kind,enemy,at+Vector3.up*(UnitHeight(kind)*size),
                        yaw,size,combat&&kind!=5?0:1,age,motion:columnAudio,mapLift:formationLift);
                    var center=actor.T.position+Vector3.up*(.31f*size);
                    FormationMarkers.Add((e,cam.WorldToScreenPoint(center),Clamp(size*pixels*.5f,12,58)));
                    if(shooting&&i<3)
                    {
                        var gun=actor.Model!=null?actor.Model.AutocannonTip:at+Vector3.up*(.42f*size);
                        ChartVolley(gun,strike+side*(wing*.49f*model),age,model*(i==0?1.12f:.77f),i==0);
                    }
                    if(!combat&&i<3&&WarData.Domain(kind)==0)
                    {
                        float t=Repeat(elapsed*1.87f+i*.31f,1);
                        pen.BattleCloud(at-fore*((.42f+t*.87f)*model)+Vector3.up*(.25f*t*model),
                            (.077f+t*.17f)*model,t*2,Hex(0xffdea1,.78f*(1-t)));
                    }
                }
                if(firing&&!contact&&(!terrainFire||(record.RecentShots&WarRecord.Counterfire)!=0))
                    Counterfire(e,world,goal,mid,side,time,model,ink,enemy);
                if(e.ExposedUntil>ExpeditionTime)
                    pen.Ring(mid,(1.68f+.14f*Sin(elapsed*7))*model,.11f*ink,Amber,0,24);
                pen.Ring(mid,(shown==1?.77f:1.36f)*model,(tracked?.18f:.09f)*ink,tracked?Amber:route,.115f,24);
                var flag=mid+cam.transform.up*model*(shown==1?.61f:1.32f);
                if(relief&&!combat&&WarData.Domain(lead)==2)flag+=cam.transform.up*model*1.35f;
                pen.MarchFlag(flag,ink*(tracked?1.05f:.83f),color,e.Phase==2,tracked,relief||assist);
                FormationMarkers.Add((e,cam.WorldToScreenPoint(flag+cam.transform.up*(ink*.69f)),18));
            }
        }

        public WarRun MovingParty {get;private set;}
        internal int FocusColumn;
        internal void RefocusColumn(){framed=null;mode=-1;}
        readonly WarRun[] marchSnapshot=new WarRun[WarCompany.ColumnCount],movingCopy=new WarRun[WarCompany.ColumnCount],
            fieldColumns=new WarRun[WarCompany.ColumnCount];
        internal WarRun MapColumn(int i)=>fieldColumns[i];
        internal readonly List<(int Slot,bool Fleet,Vector3 Pixel,float Radius)> PlayerMarkers=new();
        internal static Color ColumnTint(int slot)=>slot switch
        {
            0=>Hex(0x75EBFF),1=>Hex(0x74FFC1),_=>Hex(0xFFDA71)
        };

        internal WarRun SampleColumn(WarRun run,int slot,WarFront world)
        {
            if(run.Phase is not (0 or 3)||ExpeditionTime<=world.Now)return run;
            var sample=movingCopy[slot];
            if(marchSnapshot[slot]!=run||sample.Phase!=run.Phase||sample.Start!=run.Start||
               sample.End!=run.End||sample.HomeCallId!=run.HomeCallId)
            {
                marchSnapshot[slot]=run;
                movingCopy[slot]=run.MarchView();
            }
            WarRules.Position(movingCopy[slot],System.Math.Min(ExpeditionTime,run.End));
            return movingCopy[slot];
        }

        // A moving icon and its portrait must agree even if the first unit in
        // the roster belongs to a different branch or the transport is hired.
        internal WarLeg CurrentLeg(WarRun run)
        {
            if(run.Path.Count<2)return WarLeg.Road;
            var mode=run.Path[Clamp(run.Leg,1,run.Path.Count-1)].Mode;
            // The short pier approach reaches the ship's offshore anchorage.
            // Switch at the waterline, including on an early return.
            return mode==WarLeg.Landing&&geography.Shore(run.X,run.Y)<-1.5f?WarLeg.Transport:mode;
        }
        internal static int TravelKind(WarRun run,WarLeg mode)
        {
            if(mode==WarLeg.Transport)return 4;
            int domain=mode==WarLeg.Fleet?1:mode==WarLeg.Air?2:0;
            int fallback=mode==WarLeg.Air?7:-1;
            foreach(var u in run.Squad)
            {
                if(u.Health<=0||WarData.Domain(u.Kind)!=domain)continue;
                if(u.Kind==4){fallback=4;continue;}
                return u.Kind;
            }
            return fallback;
        }

        // Walk backwards along the itinerary for each visible follower. At
        // bends, no vehicle cuts across a corner. Stop at the previous pier
        // so the convoy forms gradually after disembarking.
        void ColumnTail(WarRun run,bool fleet,int lead,List<WarPoint> path,Vector3 lift,float model,int offset,int slot)
        {
            int domain=WarData.Domain(lead);
            if(zoom<3.1f||path.Count<2||lead<0||domain==2)return;
            int leg=Clamp(fleet?run.FleetLeg:run.Leg,1,path.Count-1);
            bool returning=run.Phase==3,passedLeader=false;
            var pos=fleet?At(run.FleetX,run.FleetY):At(run.X,run.Y);
            int shown=0;
            foreach(var unit in run.Squad)
            {
                int kind=unit.Kind;
                if(unit.Health<=0||WarData.Domain(kind)!=domain)continue;
                if(!passedLeader&&lead==kind){passedLeader=true;continue;}
                if(kind==4&&fleet&&run.Path.Exists(p=>p.Mode==WarLeg.Transport))continue;
                float gap=model*(domain==1?2.56f:1.69f);
                while(true)
                {
                    if(leg<1||leg>=path.Count)return;
                    var mode=path[leg].Mode;
                    if(mode is WarLeg.Transport or WarLeg.Landing)return;
                    var node=path[returning?leg:leg-1];
                    var end=At(node.X,node.Y);
                    var dir=pos-end;
                    float d=dir.magnitude;
                    if(d<gap)
                    {
                        pos=end;gap-=d;leg+=returning?1:-1;
                        continue;
                    }
                    pos-=dir*(gap/d);
                    float scale=model*(kind is 0 or 8 or 9?1.41f:1);
                    var actor=Unit(offset+(fleet?710:704)+shown,kind,false,pos+lift+Vector3.up*(UnitHeight(kind)*scale),
                        Atan2(-dir.z,dir.x)*Rad2Deg,scale,1,motion:columnAudio,mapLift:lift);
                    PlayerMarkers.Add((slot,fleet,cam.WorldToScreenPoint(actor.T.position+Vector3.up*(.31f*scale)),
                        Clamp(scale*pixels*.6f,12,58)));
                    break;
                }
                if(++shown>=(zoom<6?2:3))return;
            }
        }

        void PlayerColumn(WarRun run,bool fleet,Vector3 lift,float model,float ink,int slot)
        {
            var path=fleet?run.Fleet:run.Path;
            if(path==null||path.Count==0)return;
            var mode=fleet?WarLeg.Fleet:CurrentLeg(run);
            int kind=TravelKind(run,mode);
            if(mode==WarLeg.Fleet&&kind<0)return;
            var pos=fleet?At(run.FleetX,run.FleetY):At(run.X,run.Y);
            var formationLift=lift*1.5f;
            pos+=formationLift;
            var direction=Vector3.right;
            if(path.Count>1)
            {
                int i=Clamp(fleet?run.FleetLeg:run.Leg,1,path.Count-1);
                var a=path[i-1];var b=path[i];
                direction=new Vector3(b.X-a.X,0,a.Y-b.Y).normalized;
                if(run.Phase==3)direction=-direction;
            }
            int offset=slot==0?0:9000+slot*20;
            var color=slot==FocusColumn?RouteTint(mode):ColumnTint(slot);
            float heading=Atan2(-direction.z,direction.x)*Rad2Deg;
            float scale=model*(kind is 0 or 8 or 9?1.68f:1.18f);
            bool moving=run.Phase is 0 or 3;
            if(moving&&!fleet&&WarRules.TravelDomain(mode)==0&&run.ExposedUntil<=ExpeditionTime&&
               WarCover.At(run.X,run.Y)==WarCover.Forest&&run.Squad.Exists(u=>WarData.Domain(u.Kind)==0))
                pen.Ring(pos,1.53f*model,.095f*ink,Hex(0x65ff94),.12f,32);
            if(moving&&mode is (WarLeg.Road or WarLeg.Bridge or WarLeg.Fleet))
                ColumnTail(run,fleet,kind,path,formationLift,model,offset,slot);
            var actor=Unit(offset+(fleet?701:700),kind,false,pos+Vector3.up*(UnitHeight(kind)*scale),
                heading,scale,moving&&path.Count>1?1:0,motion:columnAudio,mapLift:formationLift);
            // Both the ground ring and the model are hover targets. Aircraft
            // can be quite far above their ground marker at close zoom.
            float radius=Clamp(model*pixels,15,70);
            PlayerMarkers.Add((slot,fleet,cam.WorldToScreenPoint(pos),radius));
            PlayerMarkers.Add((slot,fleet,cam.WorldToScreenPoint(actor.T.position+Vector3.up*(.31f*scale)),radius));
            if(run.Phase==2)
            {
                float pulse=Repeat(elapsed,1);
                pen.Ring(pos,(1.45f+pulse)*model,.12f*ink,Hex(0xff6144,1-pulse),0,32);
            }
            pen.Ring(pos,1.31f*model,.17f*ink,Hex(0x081932),.24f,32);
            pen.Ring(pos,1.27f*model,.103f*ink,color,.09f,32);
            pen.Ring(pos,1.07f*model,.054f*ink,White,0,32);
            var point=pos+direction*(model*1.58f);
            var side=Vector3.Cross(direction,Vector3.up);
            pen.Line(point+(-direction+side)*(.31f*model),point,.139f*ink,White,true);
            pen.Line(point+(-direction-side)*(.31f*model),point,.139f*ink,White,true);
        }

        void Chart(WarCompany c,WarFront world,WarRun run)
        {
            float model=ChartModelScale,ink=ChartInk;
            var lift=-cam.transform.forward*(5+model*3);
            foreach(var seat in world.Seats)
            {
                int team=seat.Nation;
                var p=At(seat.X,seat.Y,.039f);
                bool home=c!=null&&seat.Id==c.Seat;
                int type=home||!seat.AI||seat.Id%4==0?0:seat.Id%3==0?2:1;
                float size=home?.854f:type==0?.527f:.627f;
                Structure(200+seat.Id,type,Clamp(seat.Level,1,3),team,p,16,size*model);
                pen.Ring(p+Vector3.up*.034f,(home?1.266f:.791f)*model,.055f*ink,Team(team,.83f),.147f,20);
                if(home)
                {
                    float f=Repeat(elapsed*.85f,1);
                    pen.Ring(p+Vector3.up*.033f,(1.278f+.641f*f)*model,.06f*ink,Hex(0x1aeeff,1-f),0,32);
                    pen.IslandStandard(p+Vector3.up*(1.17f*model)+lift,0,Team(team),.899f*ink,0);
                }
            }
            foreach(var site in world.Sites)
            {
                var p=At(site.X,site.Y,.041f);
                int team=site.Nation<0?3:site.Nation;
                Structure(400+site.Id,ChartSites[site.Kind],site.Kind==7?3:1,team,p,-22,(site.Kind==7?1.169f:.811f)*model);
                pen.Ring(p+Vector3.up*.057f,(site.Kind==7?2.418f:1.312f)*model,.076f*ink,Team(team),.164f,29);
                if(site.Id!=run?.Site&&site.Kind!=7)
                    pen.IslandStandard(p+Vector3.up*(.932f*model)+lift,site.Kind,Team(team),.764f*ink,Sight.Tracked(site.Attacker)?.6f+.4f*Sin(elapsed*5):0);
            }
            for(int n=0;n<3;n++)
            for(int m=2;m<=8;m++)
            {
                var q=WarFront.ContractPoint(n,m);
                var p=At(q.X,q.Y,.053f);
                int id=600+n*10+m;
                if(m==4)Unit(id,12,false,p-Vector3.up*(.19f*model),-17,model,.55f);
                else
                {
                    Structure(id,ContractBuildings[m-2],m==8?3:1,3,p,-12,.82f*model);
                    if(m==6)Unit(id+30,3,true,p-Vector3.forward*(12.1f+.51f*model)-Vector3.up*.23f,0,model,.65f);
                }
                if(c!=null&&c.Seat/32==n)
                    pen.Ring(p+Vector3.up*.05f,1.32f*model,.088f*ink,Amber,.17f,24);
            }
            Columns(c,world,lift,model,ink);
            if(TrackedSeat<0)Plot(Alternate,false);
            MovingParty=run;
            for(int i=0;i<fieldColumns.Length;i++)
            {
                fieldColumns[i]=null;
                // A returned column is now represented by the base. Its old
                // route and moving icon would cover the defending garrison.
                if(c==null||i==FocusColumn||c.RunAt(i) is not {Phase:<4} other||other.HomeWaiting||other.HomeFighting||other.WaitingRefill)continue;
                var party=fieldColumns[i]=SampleColumn(other,i,world);
                if(TrackedSeat<0)
                {
                    Plot(party.Fleet,false,party.Phase==3,false,i);
                    Plot(party.Path,false,party.Phase==3,false,i);
                }
                PlayerColumn(party,false,lift,model,ink,i);
                PlayerColumn(party,true,lift,model,ink,i);
            }
            if(run!=null&&!run.HomeWaiting&&!run.HomeFighting&&!run.WaitingRefill)
            {
                if(TrackedSeat<0)
                {
                    Plot(run.Fleet,true,run.Phase==3,false);
                    Plot(run.Path,true,run.Phase==3);
                }
                if(run.End>0&&run.Phase<4)
                {
                    fieldColumns[FocusColumn]=MovingParty=SampleColumn(run,FocusColumn,world);
                    PlayerColumn(MovingParty,false,lift,model,ink,FocusColumn);
                    PlayerColumn(MovingParty,true,lift,model,ink,FocusColumn);
                }
            }
            for(int i=0;i<WarGeography.Patrols;i++)
            {
                var p=WarGeography.Patrol(i,2.64f*i+elapsed*(.047f+.008f*i),out var course);
                Unit(720+i,i%2==0?3:12,i>3,At(p.x,p.y,-.22f),Atan2(course.y,course.x)*Rad2Deg,1.16f*model,.65f);
            }
        }

        void Homecoming(WarRun run)
        {
            var north=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up).normalized;
            var horizon=At(12.58f,14.5f,-.34f)+north*10.774f;
            pen.Sunset(horizon,cam.ViewportToWorldPoint(new Vector3(.102f,.73f,21.75f)),elapsed);
            Structure(-600,17,3,0,At(11.5f,12.267f),0,1.968f);
            Structure(-601,0,3,0,At(12.587f,9.51f),-17,.85f);
            Structure(-603,10,1,0,At(10.076f,8.72f),28,.816f);
            for(int j=0;j<62;j++)
            {
                var p=At(.61f+.118f*j+.464f*Sin(j*.827f),5.11f+.193f*j,-.146f);
                float span=.414f+.384f*Cos(j*3.235f+.83f*elapsed);
                pen.Wisp(p-Vector3.right*span,p+Vector3.right*span,.038f,Hex(0xffbd59,.477f+.236f*Sin(j*7+elapsed)));
            }
            Structure(-607,3,1,0,At(8.318f,9.284f,.01f),17,.861f);
            Unit(-605,3,false,At(6.827f,10.483f,-.191f),16,1.481f);
            var jet=At(-4.6f+Repeat(12.31f+elapsed*2.967f,22),11.263f,2.728f);
            Unit(-606,5,false,jet,-7,1.48f,1);
            for(int side=-1;side<=1;side+=2)
            {
                var trail=jet-Vector3.right*.55f+Vector3.forward*(.31f*side);
                pen.Wisp(trail,trail-Vector3.right*3.4f-Vector3.up*.12f,.038f,Hex(0xffebbd,.59f));
            }
            int ground=0,boats=0,planes=0;
            for(int i=0;i<run.Squad.Count;i++)
            {
                var u=run.Squad[i];
                if(u.Health<=0)continue;
                if(WarData.Domain(u.Kind)==2)
                    Unit(823+i,u.Kind,false,At(-5+Repeat(2.71f+elapsed*3.278f+planes++*3.121f,22),8,3.347f),-8,1.24f,1);
                else if(WarData.Domain(u.Kind)==1)
                    Unit(823+i,u.Kind,false,At(5.724f-boats++*3.057f,14.23f,-.193f),5,1.372f,1);
                else
                {
                    bool infantry=u.Kind is 0 or 8 or 9;
                    float move=Repeat(elapsed*.793f-ground*1.61f+9.952f,11.64f);
                    bool even=ground++%2==0;
                    float x=11.5f+(infantry?(even?.54f:-.273f):(even?-.902f:.602f));
                    float scale=(infantry?1.85f:1.33f)*SmoothStep(0,1,move/.91f)*SmoothStep(0,1,(11.64f-move)/1.367f);
                    if(scale<.01f)continue;
                    var p=At(x,10.07f+move,.053f);
                    pen.Ring(p+Vector3.right*.097f,scale*.429f,0,Hex(0x180d1f),.34f,16);
                    Unit(823+i,u.Kind,false,p,90,scale,1);
                }
            }
        }
    }
}
