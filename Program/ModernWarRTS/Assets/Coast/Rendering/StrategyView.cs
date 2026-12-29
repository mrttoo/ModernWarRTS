using System.Collections.Generic;
using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Coast
{
    sealed partial class StageView
    {
        readonly List<StrategyTile> route=new();
        public int RouteTicks {get;private set;}
        const int StrategyScene=-10;
        public void StartStrategy(StrategyMatch match)
        {
            evacuationTick=-1;
            lateEvacuees.Clear();
            ResetStrikes();
            ClearStrategyActors();
            pen.End();
            if(map){map.SetActive(false);Object.Destroy(map);}
            stage=StrategyScene;
            BeginAtmosphere(match);
            portraitSide=match.LocalTeam;
            flagship=null;
            shipZoom=1;
            strategyColumns=match.Columns;
            strategyRows=match.Rows;
            formations=new List<StrategyUnit>[match.Tiles.Length*2];
            surveyed=new bool[match.Tiles.Length];
            maxMapZoom=match.Survival?6.4f:3.2f;
            cam.farClipPlane=match.Survival?115:85;
            CampaignZoom=match.Survival?2.15f:1;
            pan=Vector2.zero;
            if(match.Survival)
            {
                var home=match.Bases.Find(b=>b.team==match.LocalTeam);
                if(home!=null)CenterMap(home.tile.center);
            }
            map=StrategyTerrain.Create(match,paint);
            forts=new MeshFilter[match.Tiles.Length];
            craterImpact=new float[forts.Length];
            excavation=new Texture2D(match.Columns,match.Rows,TextureFormat.R8,false,true)
                {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            excavation.SetPixelData(new byte[match.Tiles.Length],0);
            excavation.Apply(false);
            var field=map.GetComponent<FieldResources>();
            field.Excavation=excavation;
            field.Ground.SetTexture("_Excavation",excavation);
            terrainParts=map.GetComponentsInChildren<FieldResources>();
            map.transform.SetParent(root,false);
            Shader.SetGlobalFloat("_CoastLit",0);
            Shader.SetGlobalFloat("_Dusk",0);
            cam.orthographic=true;
            cam.ResetProjectionMatrix();
        }
        public void EndStrategy()
        {
            ResetStrikes();
            portraitSide=0;
            SetMapShadows(false);
            flagship=null;
            cam.farClipPlane=85;
            ClearStrategyActors();
            pen.End();
        }
        StrategyUnit flagship;
        float shipZoom=1;
        public bool ShipView=>flagship!=null;
        public bool LostShip=>ShipView&&flagship.hp<=0;
        public float CameraZoom=>ShipView?shipZoom:CampaignZoom;
        public float CampaignZoom {get;private set;}=1;
        public void FollowShip(StrategyUnit ship)
        {
            flagship=ship;
        }

        public float ScaleAt(Hud ui,Vector3 p)
        {
            if(!ShipView)return MapScale;
            float depth=Vector3.Dot(p-cam.transform.position,cam.transform.forward);
            return ui.H/(2*Max(.15f,depth)*Tan(cam.fieldOfView*.5f*Deg2Rad));
        }

        void SternCamera(Hud ui,Rect area)
        {
            // Follow the hull's horizontal course. The rolling deck and rotating
            // guns move independently so they cannot shake or steer the camera.
            var course=actors.TryGetValue(flagship.id,out var ship)?ship.heading:17f;
            var keel=StrategyPosition(flagship);
            keel.y=flagship.Position.y;
            float distance=3.36f/shipZoom;
            float height=distance*.56f;
            cam.orthographic=false;
            cam.fieldOfView=37;
            var yaw=Quaternion.Euler(0,course,0);
            var look=Quaternion.Euler(21,90+course,0);
            var eye=keel-yaw*Vector3.right*distance+Vector3.up*height;
            // Leave room for the production panel without skewing the HUD canvas.
            float depth=Vector3.Dot(keel-eye,look*Vector3.forward);
            float px=ui.H/(2*depth*Tan(cam.fieldOfView*.5f*Deg2Rad));
            eye+=look*Vector3.right*((ui.W*.5f-area.center.x)/px);
            cam.transform.SetPositionAndRotation(eye,look);
            pen.Orient(cam.transform);
        }
        public float MapScale {get;private set;}
        Vector2 pan,mapPivot;
        Rect mapFootprint;
        int strategyColumns,strategyRows;
        float maxMapZoom;
        float MapWidth=>(strategyColumns+.5f)*1.7320508f;
        float MapDepth=>(strategyRows-1)*1.5f+2;
        Vector3 MapCenter=>new(MapWidth*.5f-.8660254f,0,1-MapDepth*.5f);
        // Normalized minimap coordinates use the centers of the farthest hexes.
        public Rect StrategyViewport(Rect area)
        {
            float width=MapWidth-1.7320508f,depth=(MapDepth-2)*Sin(50*Deg2Rad);
            float w=area.width/(MapScale*width),h=area.height/(MapScale*depth);
            return new Rect(.5f+pan.x/width-w*.5f,.5f+pan.y/depth-h*.5f,w,h);
        }
        public void ZoomMap(float factor,Vector2 anchor,Hud ui)
        {
            if(ShipView){shipZoom=Clamp(shipZoom*factor,.54f,1.55f);return;}
            float old=CampaignZoom;
            CampaignZoom=Clamp(old*factor,1,maxMapZoom);
            pan+=(anchor-mapPivot)*(1-old/CampaignZoom)/MapScale;
        }
        public void PanMap(Vector2 pixels)
        {
            if(!ShipView)pan+=pixels/MapScale;
        }
        public void CenterMap(Vector3 p)=>pan=new Vector2(p.x-MapCenter.x,(MapCenter.z-p.z)*Sin(50*Deg2Rad));
        public void StrategyCamera(Hud ui,Rect area)
        {
            float width=MapWidth+1,height=MapDepth*Sin(50*Deg2Rad)+.9f;
            float px=CampaignZoom*Min(area.width/width,area.height/height);
            MapScale=px;mapPivot=area.center;
            audioViewport=new Rect(area.x/ui.W,1-area.yMax/ui.H,area.width/ui.W,area.height/ui.H);
            if(ShipView){SternCamera(ui,area);PrepareLod();return;}
            cam.orthographic=true;
            float dx=Max(0,(width-area.width/px)*.5f),dy=Max(0,(height-area.height/px)*.5f);
            pan=new Vector2(Clamp(pan.x,-dx,dx),Clamp(pan.y,-dy,dy));
            cam.orthographicSize=ui.H/(2*px);
            var center=MapCenter;
            float halfWidth=area.width/(2*px)+1.5f;
            float halfDepth=area.height/(2*px*Sin(50*Deg2Rad))+1.5f;
            mapFootprint=new Rect(center.x+pan.x-halfWidth,center.z-pan.y/Sin(50*Deg2Rad)-halfDepth,halfWidth*2,halfDepth*2);
            var q=Quaternion.Euler(50,0,0);
            float x=(ui.W*.5f-area.center.x)/px+pan.x;
            float y=(area.center.y-ui.H*.5f)/px-pan.y;
            cam.transform.SetPositionAndRotation(MapCenter+q*new Vector3(x,y,-34),q);
            PrepareLod();
            pen.Orient(cam.transform);
        }
        public StrategyTile StrategyCell(StrategyMatch match,Hud ui,Vector2 point)
        {
            var ray=cam.ScreenPointToRay(ui.Pixel(point));
            if(ray.direction.y>=-.001f)return null;
            float nearest=float.PositiveInfinity;
            StrategyTile hit=null;
            foreach(var t in match.Tiles)
            {
                float depth=(t.center.y-ray.origin.y)/ray.direction.y;
                if(depth<=0||depth>=nearest)continue;
                var ground=ray.GetPoint(depth);
                float x=Abs(ground.x-t.center.x);
                float z=Abs(ground.z-t.center.z);
                if(x<=.86603f&&z+.57735f*x<=1){nearest=depth;hit=t;}
            }
            return hit;
        }
        public Vector2 StationPoint(Hud ui,StrategyUnit u)=>OnScreen(ui,OrderPosition(u));
        public Vector2 StrategyPoint(Hud ui,StrategyUnit u)=>
            OnScreen(ui,StrategyPosition(u)+Vector3.up*(Height(u.kind)*.38f));
        public StrategyUnit StrategyPick(StrategyMatch match,Hud ui,Vector2 point)
        {
            float near=1;
            StrategyUnit picked=null;
            foreach(var u in match.Units)
            {
                if(!match.Spotted(u))continue;
                float px=ScaleAt(ui,StrategyPosition(u));
                var center=StrategyPoint(ui,u);
                var d=(point-center)/px;
                float dist=d.x*d.x/.36f+d.y*d.y/.22f;
                if(u.kind==Kind.Fighter)
                {
                    float anchor=(point-OnScreen(ui,OrderPosition(u))).sqrMagnitude/(px*px);
                    dist=Min(dist,anchor/.09f);
                }
                if(dist<near){near=dist;picked=u;}
            }
            return picked;
        }
        // The last vertex closes the ring, avoiding sine and cosine per fog sector.
        static readonly Vector3[] hexCorners={
            Vector3.forward,new(.8660254f,0,.5f),new(.8660254f,0,-.5f),
            Vector3.back,new(-.8660254f,0,-.5f),new(-.8660254f,0,.5f),Vector3.forward
        };
        static Vector3 Corner(int n)=>hexCorners[n];
        void OutlineCell(StrategyTile t,Color ink,float thickness,float size=.928f)
        {
            Vector3 pos=t.center+Vector3.up*.048f;
            for(int i=0;i<6;i++)pen.Line(pos+Corner(i)*size,pos+Corner(i+1)*size,thickness,ink);
        }
        internal static readonly Color EscapeInk=Hex(0x32FFE0), DangerInk=Hex(0xFF233E);
        readonly HashSet<StrategyUnit> lateEvacuees=new();
        readonly List<List<StrategyTile>> escapePaths=new();
        readonly List<StrategyUnit> evacuees=new();
        int evacuationTick=-1;
        internal int LateEvacuationCount=>lateEvacuees.Count;
        internal bool LateEvacuation(StrategyUnit u)=>lateEvacuees.Contains(u);

        internal void RefreshEvacuations(StrategyMatch match)
        {
            bool warning=false;
            foreach(var s in match.strikes)
                if(match.IncomingNuke(s)){warning=true;break;}
            if(!warning)
            {
                evacuationTick=-1;
                lateEvacuees.Clear();
                evacuees.Clear();
                return;
            }
            // Reuse paths between frames. Re-evaluate reservations every simulation tick.
            if(evacuationTick!=match.Ticks)
            {
                evacuationTick=match.Ticks;
                lateEvacuees.Clear();
                evacuees.Clear();
                foreach(var u in match.Units)
                {
                    if(escapePaths.Count==evacuees.Count)escapePaths.Add(new List<StrategyTile>());
                    if(!match.PreviewEvacuation(u,escapePaths[evacuees.Count],out bool late))continue;
                    evacuees.Add(u);
                    if(late)lateEvacuees.Add(u);
                }
            }
        }

        void DrawEvacuations(StrategyMatch match)
        {
            RefreshEvacuations(match);
            if(FollowingStrike)return;
            var shadow=Hex(0x051A29,.92f);
            for(int i=0;i<evacuees.Count;i++)
            {
                var u=evacuees[i];
                bool late=LateEvacuation(u);
                var ink=late?DangerInk:EscapeInk;
                var from=OrderPosition(u)+Vector3.up*.26f;
                if(late)
                {
                    pen.Brackets(StrategyPosition(u),ink,.76f);
                    pen.Ring(from,.63f+.05f*Sin(clock*8),.095f,ink,.33f,24);
                }
                var path=escapePaths[i];
                if(path.Count==0)continue;
                foreach(var tile in path)
                {
                    var to=tile.center+Vector3.up*.32f;
                    var delta=to-from;
                    if(delta.sqrMagnitude>.01f)
                    {
                        pen.Line(from,to,.18f,shadow);
                        pen.Line(from,to,.087f,ink);
                        if(delta.sqrMagnitude>.72f)
                        {
                            var tip=from+delta*(.46f+.27f*Repeat(clock*1.7f,1));
                            var tail=tip-delta.normalized*.24f;
                            var wing=Vector3.Cross(Vector3.up,delta.normalized)*.18f;
                            pen.Line(tail+wing,tip,.095f,ink);
                            pen.Line(tail-wing,tip,.095f,ink);
                        }
                    }
                    from=to;
                }
                pen.Ring(from,.40f,.17f,shadow,.72f,24);
                pen.Ring(from,.40f,.09f,ink,.16f,24);
                pen.Ring(from,.13f,.05f,ink,1,12);
            }
        }

        void March(Vector3 a,Vector3 b,Color color)
        {
            var d=b-a;
            int count=Max(1,RoundToInt(d.magnitude/.32f));
            for(int j=0;j<count;j++)
            {
                float f=(j+Repeat(clock*2.8f,1))/count;
                var from=a+d*f;
                pen.Line(from,a+d*Min(1,f+.55f/count),.066f,color);
            }
        }
        void DrawRoute(StrategyMatch match,StrategyUnit u,StrategyTile destination,StrategyUnit focus,bool selected,bool direct=true)
        {
            if(!match.Preview(u,destination,focus,route,direct))
            {
                if(selected)OutlineCell(destination,Red,.079f);
                return;
            }
            bool attack=focus!=null?focus.team!=u.team:destination.site!=null&&destination.site.team!=0&&destination.site.team!=u.team;
            if(selected)
            {
                RouteTicks=u.next==null?0:u.Duration-u.elapsed;
                foreach(var step in route)RouteTicks+=u.TravelTicks(step);
            }
            var ink=attack?Hex(0xFFC538):Mint;
            if(selected)OutlineCell(u.baseDuty&&focus!=null&&focus==u.focus&&destination==u.goal?focus.Location:destination,ink,.079f);
            else ink.a=.62f;
            var from=OrderPosition(u);
            from.y=u.Position.y+.12f;
            void Step(StrategyTile tile)
            {
                var end=tile.center;
                end.y+=.12f;
                March(from,end,ink);
                from=end;
            }
            if(u.next!=null)Step(u.next);
            foreach(var step in route)Step(step);
            if(u.Escorting&&focus==u.focus)
            {
                var anchor=OrderPosition(focus)+Vector3.up*.16f;
                if((from-anchor).sqrMagnitude>.16f)March(from,anchor,ink);
                if(selected)pen.Ring(anchor,.78f,.064f,Mint,.18f,32);
            }
            if(selected&&u.CanSupport(focus))pen.Ring(OrderPosition(focus),.55f,.055f,Mint,.18f,24);
            if(selected&&attack)pen.Ring(destination.center+Vector3.up*.11f,.66f,.044f,Red,.18f,24);
        }
        internal System.Action<string> PhaseEnded {get;set;}
        bool mapShadows;
        void SetMapShadows(bool overview)
        {
            if(mapShadows==overview)return;
            mapShadows=overview;
            sun.shadowCustomResolution=overview?2048:4096;
        }
        public void StrategyFrame(StrategyMatch match,float dt,StrategyBase home,StrategyUnit unit,
            StrategyTile hover,StrategyUnit focus,StrategyTile placement,bool planning,
            List<StrategyUnit> selected=null,List<StrategyBase> bases=null,bool dragging=false,bool? strikePreview=null)
        {
            clock+=dt;
            RouteTicks=-1;
            SetMapShadows(!ShipView&&match.Survival&&MapScale<(mapShadows?40:34));
            Shader.SetGlobalFloat("_CoastTime",clock);
            var listener=Listener();
            if(CombatAudio!=null)CombatAudio.Listener=listener;
            BeginShake(planning?0:dt,listener);
            DrawStrategyActors(match,dt);
            FinishShake();
            DrawVision(match,home,unit,selected?.Count??0);
            DrawAtmosphere(match,dt);
            PhaseEnded?.Invoke("fog");
            foreach(var b in match.Bases)
            {
                bool picked=bases?.Contains(b)==true||b==home&&unit==null;
                OutlineCell(b.tile,picked?Gold:SideLight(b.team),picked?.092f:.051f);
                if(picked&&!dragging&&b.rallyPoint!=null)
                {
                    var anchor=b.rallyUnit!=null?OrderPosition(b.rallyUnit):b.rallyPoint.center;
                    var patrolInk=Hex(0xC79CFF);
                    var ink=b.rallyHold?Hex(0x83F58A):b.rallyPatrol?patrolInk:b.attackRally?Red:b.rallyAttackMove?Gold:Mint;
                    var origin=b.tile.center;
                    var patrolStart=origin;
                    foreach(var stop in b.rallyWaypoints)
                    {
                        if(!stop.patrol)patrolStart=stop.tile.center;
                        var stepInk=stop.patrol?patrolInk:stop.attackMove?Gold:Mint;
                        March(origin+Vector3.up*.25f,stop.tile.center+Vector3.up*.25f,stepInk);
                        OutlineCell(stop.tile,stepInk,.066f);
                        origin=stop.tile.center;
                    }
                    March(origin+Vector3.up*.25f,anchor+Vector3.up*.25f,ink);
                    if(b.rallyPatrol&&patrolStart!=origin&&anchor!=patrolStart)
                        March(anchor+Vector3.up*.25f,patrolStart+Vector3.up*.25f,ink);
                    if(b.rallyUnit!=null)pen.Ring(anchor+Vector3.up*.16f,.78f,.064f,ink,.18f,32);
                    else OutlineCell(b.rallyPoint,ink,.089f);
                }
                if(picked&&dragging&&hover!=null)
                    March(b.tile.center+Vector3.up*.2f,hover.center+Vector3.up*.2f,Gold);
                if(b.held>0&&match.Visible(b.tile))pen.Ring(b.tile.center+Vector3.up*.04f,.8f,.07f,SideLight(b.captor),.16f);
            }
            bool multiple=selected?.Count>1;
            var lookout=selected?.Find(v=>v.team==match.LocalTeam&&v.Ambushing);
            bool showAmbush=lookout!=null&&(!multiple||selected.TrueForAll(v=>v.Location==lookout.Location));
            if(showAmbush)
            {
                foreach(var t in match.Tiles)
                {
                    int d=lookout.Location.Distance(t);
                    if(d==0||d>StrategyMatch.AmbushRadius)continue;
                    foreach(var v in selected)
                    {
                        if(!v.Ambushing||d<v.Minimum||!match.HasFireLine(v,v.Location,t,v.kind==Kind.AA))continue;
                        OutlineCell(t,Hex(0x7BFF91,.88f),.044f,.89f);
                        break;
                    }
                }
            }
            if(multiple)
            {
                if(dragging&&hover!=null)
                    foreach(var order in match.PlanRally(selected,hover,focus,direct:!match.MoveIntoBase(hover)))
                        March(OrderPosition(order.unit),order.dest.center+Vector3.up*.16f,Mint);
                foreach(var u in selected)
                {
                    var source=OrderPosition(u);
                    if(u.Air)pen.Brackets(StrategyPosition(u),Gold,.66f);
                    pen.Ring(source,StackSize(u.Location,u.Air)>1?.53f:.72f,.062f,Gold,.16f,28);
                    if(!dragging&&!planning&&u.goal!=null)DrawRoute(match,u,u.goal,u.focus,false);
                }
            }
            if(planning)
                foreach(var u in match.Units)
                    if(u.team==match.LocalTeam&&u.goal!=null&&(u!=unit||multiple)&&(!dragging||selected?.Contains(u)!=true))DrawRoute(match,u,u.goal,u.focus,false);
            if(unit!=null&&!multiple)
            {
                var from=OrderPosition(unit);
                if(unit.Air)pen.Brackets(StrategyPosition(unit),Gold,.77f);
                from.y=unit.Position.y+.07f;
                pen.Ring(from,(StackSize(unit.Location,unit.Air)>1?.53f:.73f)+.03f*Sin(clock*5),.07f,Gold,.16f,36);
                if(!showAmbush)foreach(var t in match.Tiles)
                {
                    int d=unit.Location.Distance(t);
                    if(d>unit.Range)continue;
                    bool airTarget=unit.kind==Kind.AA||focus?.Location==t&&focus.Air;
                    if(unit.InRange(d)&&match.HasFireLine(unit,unit.Location,t,airTarget))
                        OutlineCell(t,Hex(unit.team==match.LocalTeam?0x90FFFF:0xFF655B,unit.HoldingPosition?.85f:.56f),unit.HoldingPosition?.042f:.023f,.86f);
                    else OutlineCell(t,Hex(0xFF6640,.85f),.031f,.86f);
                }
                if(unit.team==match.LocalTeam)
                {
                    if(dragging&&hover!=null&&match.CanJoin(unit,focus))
                        March(from,StrategyPosition(focus),Mint);
                    else
                    {
                        if(hover==null||(unit.QueuedCount>0||unit.Patrolling||unit.Escorting)&&!dragging){hover=unit.goal;focus=unit.focus;}
                        else focus=StrategyMatch.AttackTarget(unit,hover,focus);
                        if(hover!=null)DrawRoute(match,unit,hover,focus,true,direct:!dragging||!match.MoveIntoBase(hover));
                    }
                }
            }
            else if(hover!=null)OutlineCell(hover,White,.047f);
            if(dragging&&hover!=null)
                pen.Ring(hover.center+Vector3.up*.14f,.87f,.08f,Gold,.16f,32);
            // Use one representative route for a selection, even with hundreds of units.
            var lead=dragging?null:match.QueueLeader(selected);
            if(lead!=null&&lead.Patrolling&&lead.QueuedCount==0)
            {
                var routePoints=lead.patrolRoute;
                for(int i=0;i<routePoints.Count;i++)
                {
                    var dest=lead.PatrolMarker(i);
                    var color=i==lead.patrolIndex?Gold:Mint;
                    OutlineCell(dest,color,.06f);
                    if(routePoints.Count==2&&i!=lead.patrolIndex)continue;
                    var start=lead.PatrolMarker((i+routePoints.Count-1)%routePoints.Count);
                    if(start!=dest)March(start.center+Vector3.up*.24f,dest.center+Vector3.up*.24f,color);
                }
            }
            else if(lead!=null)
            {
                var from=lead.goal.center+Vector3.up*.24f;
                foreach(var order in lead.pending)
                {
                    var dest=match.Spotted(order.focus)?order.focus.Location:order.waypoint;
                    var end=dest.center+Vector3.up*.24f;
                    var color=order.rally==RallyStep.Hold?Hex(0x83F58A):order.attackMove?Gold:order.focus!=null&&order.focus.team!=lead.team?Red:Mint;
                    if(from!=end)March(from,end,color);
                    OutlineCell(dest,color,.051f);
                    from=end;
                }
            }
            if(placement!=null)OutlineCell(placement,Mint,.089f);
            DrawStrikes(match,strikePreview,hover);
            DrawEvacuations(match);
            Finish();
            PhaseEnded?.Invoke("submit");
        }
    }
}
