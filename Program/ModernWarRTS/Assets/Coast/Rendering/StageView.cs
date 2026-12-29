using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView : IDisposable
    {
        sealed class Actor
        {
            public UnitModel model;
            public StrategyUnit campaignUnit;
            public StrategyUnit previousTarget;
            public Kind lastIncoming=Kind.Count;
            public int observedPostTeam;
            public PostFailure failure;
            public Kind kind;
            public int level;
            public float heading,aim,bank,move,ready,pitch,distance,turn;
            public float yawVelocity,aimVelocity,turretRate;
            public float previousDistance;
            public bool deployed,effectOwned;
            public Wake wake;
            public ShipTrail foam;
            public FighterPatrol patrol;
            public FormationMotion motion;
            public Vector3 exit,direction;
            public Discharge discharge;
            public int shot=-1000;
            Transform rootTransform;
            public Transform T=>rootTransform??=model.Root.transform;
        }
        readonly Dictionary<int,Actor> actors=new();
        readonly HashSet<int> present=new();
        readonly List<int> old=new();
        readonly Dictionary<(Kind,int,int),RenderTexture> portraits=new();
        readonly Camera cam,studio;
        readonly Signals pen;
        readonly ShipWash wash;
        readonly Vector4[] fleet=new Vector4[16], courses=new Vector4[16];
        readonly Texture2D windMap;
        int vessels;
        readonly Material paint;
        readonly Transform root;
        readonly Light sun;
        GameObject map;
        int stage;
        float zoom,clock,playTime,overviewBlend,lastFrame=-1;
        public float Clock=>clock;
        public bool Overview;
        const int StudioMask=1<<29;

        public StageView()
        {
            QualitySettings.antiAliasing=4;
            QualitySettings.pixelLightCount=2;
            QualitySettings.shadowDistance=55;
            QualitySettings.shadows=ShadowQuality.All;
            QualitySettings.shadowResolution=ShadowResolution.VeryHigh;
            QualitySettings.shadowProjection=ShadowProjection.CloseFit;
            QualitySettings.shadowCascades=1;
            root=new GameObject("청람 전장").transform;
            cam=NewCam("Main Camera",~StudioMask);
            defaultSky=cam.backgroundColor;
            cam.orthographic=false;
            cam.farClipPlane=85;
            cam.transform.rotation=Quaternion.Euler(40,0,0);
            cam.tag="MainCamera";
            cam.gameObject.AddComponent<AudioListener>();
            Camera.onPreCull+=ApplyShake;
            Camera.onPostRender+=RestoreProjection;
            studio=NewCam("Portrait camera",StudioMask);
            studio.enabled=false;
            studio.backgroundColor=Color.clear;
            studio.allowHDR=false;
            pen=new Signals(root,cam.transform.up);
            wash=new ShipWash(root);
            // Keep the instanced shader variants in standalone builds as well.
            paint=new Material(Resources.Load<Material>("InstancedEnamel"));
            paint.enableInstancing=SystemInfo.supportsInstancing;
            windMap=Landscape.WindMap();
            Shader.SetGlobalTexture("_CoastWind",windMap);
            sun=new GameObject("Morning sun").AddComponent<Light>();
            sun.transform.parent=root;
            sun.type=LightType.Directional;
            sun.transform.rotation=DaySun;
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.88f;
            sun.shadowBias=.025f;sun.shadowNormalBias=.18f;sun.shadowNearPlane=.2f;
            sun.shadowCustomResolution=4096;
            RenderSettings.sun=sun;RenderSettings.fog=false;
        }

        Camera NewCam(string name,int mask)
        {
            var c=new GameObject(name).AddComponent<Camera>();
            c.transform.parent=root;c.orthographic=true;
            c.clearFlags=CameraClearFlags.SolidColor;c.cullingMask=mask;
            c.nearClipPlane=.1f;c.farClipPlane=60;c.allowHDR=false;c.allowMSAA=true;
            c.renderingPath=RenderingPath.Forward;
            return c;
        }
        public Texture Icon(Kind k,bool enemy=false,int level=1)=>Portrait(k,enemy?-1:1,level);
        int portraitSide;
        public Texture TeamIcon(Kind kind,int team,int level=1)=>Portrait(kind,team,level,team==portraitSide?BunkoonSteam.Army:0);
        Texture Portrait(Kind k,int team,int level,int style=0)
        {
            bool enemy=team is -1 or 2;
            var key=(k,team+8*style,level);
            if(portraits.TryGetValue(key,out var saved))return saved;
            var m=new UnitModel(k,enemy,level,paint,kit:style);
            if(style!=0||team!=-1&&team!=1)m.StrategyLivery(team,style);
            foreach(var t in m.Root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=29;
            m.Root.transform.rotation=Quaternion.Euler(0,k==Kind.HQ?40:enemy?168:k==Kind.Tank?34:k is Kind.Infantry or Kind.Medic?33:18,0);
            m.PosePortrait();
            var q=Quaternion.Euler(k==Kind.Fighter?36:k==Kind.Boss?26:k is Kind.Infantry or Kind.Medic?11:15,0,0);
            var bounds=new Bounds(Vector3.zero,Vector3.zero);
            foreach(var mf in m.Root.GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 toCam=Matrix4x4.Rotate(Quaternion.Inverse(q))*mf.transform.localToWorldMatrix;
                foreach(var p in mf.sharedMesh.vertices)bounds.Encapsulate(toCam.MultiplyPoint3x4(p));
            }
            var tex=new RenderTexture(384,216,24,RenderTextureFormat.ARGB32){antiAliasing=4,name="Portrait "+k};
            studio.targetTexture=tex;studio.aspect=16f/9;
            studio.orthographicSize=Mathf.Max(bounds.extents.y,bounds.extents.x/studio.aspect)*1.065f;
            studio.transform.SetPositionAndRotation(q*(bounds.center-Vector3.forward*6),q);
            // Cache portraits in the same daylight regardless of the battle conditions.
            var rotation=sun.transform.rotation;
            var strength=sun.shadowStrength;
            var tint=Shader.GetGlobalVector("_CoastSky");
            Shader.SetGlobalVector("_CoastSky",Vector4.zero);
            sun.transform.rotation=DaySun;
            sun.shadowStrength=.88f;
            try {studio.Render();}
            finally
            {
                sun.transform.rotation=rotation;
                sun.shadowStrength=strength;
                Shader.SetGlobalVector("_CoastSky",tint);
                studio.targetTexture=null;
            }
            m.Root.SetActive(false);Object.Destroy(m.Root);
            portraits.Add(key,tex);
            return tex;
        }
        public Vector2 OnScreen(Hud h,Vector3 pos)
        {
            var projected=cam.WorldToScreenPoint(pos);
            return projected.z<cam.nearClipPlane?new Vector2(-100000,-100000):h.ScreenPoint(projected);
        }
        public Vector3 Pointer(Hud h,Vector2 point)
        {
            Ray ray=cam.ScreenPointToRay(h.Pixel(point));
            return ray.GetPoint(-ray.origin.y/ray.direction.y);
        }
        readonly Dictionary<int,Vector3?> landing=new();
        float landedAt;
        public void Land(int id,Vector3? from)
        {
            landing.Clear();
            landing[id]=from;
            landedAt=clock;
        }
        public void LandStack(List<Troop> units,Vector3 from)
        {
            landing.Clear();
            foreach(var unit in units)landing[unit.id]=from;
            landedAt=clock;
        }
        public void LandRally(Campaign c)
        {
            landing.Clear();
            foreach(var move in c.rally)
                if(move.from!=move.dest)landing[move.unit.id]=Field.At(StageHex.Center(move.from));
            landedAt=clock;
        }
        public void Enter(int number)
        {
            landing.Clear();
            cam.orthographic=false;
            ClearActors();
            if(stage==number)return;
            stage=number;
            Field.Sea=stage>=6;
            if(map){map.SetActive(false);Object.Destroy(map);}
            Shader.SetGlobalFloat("_Dusk",number==10?1:0);
            map=Battlefield.Create(number,paint);
            terrainParts=map.GetComponentsInChildren<FieldResources>();
            map.transform.SetParent(root);
        }
        public void ClearActors()
        {
            airRounds.Clear();
            podRounds.Clear();
            rounds.Clear();
            ClearShake();
            foreach(var a in actors.Values)if(!a.effectOwned){a.model.Root.SetActive(false);Object.Destroy(a.model.Root);}
            wash.End();
            ClearDebris();
            lastFrame=-1;tracks.Clear();actors.Clear();blasts.Clear();muzzles.Clear();longShots.Clear();lastWarning=0;stormHit=-100;ResetIce();
        }
        public void CameraStep(float dt,Hud h,bool fighting,bool boss,bool snap)
        {
            clock+=dt;
            Shader.SetGlobalFloat("_CoastTime",clock);
            float goal=fighting?(boss?2:1):0;
            zoom=snap?goal:Mathf.MoveTowards(zoom,goal,dt*1.7f);
            float t=Mathf.SmoothStep(0,1,zoom),u=Mathf.SmoothStep(0,1,zoom-1);
            overviewBlend=snap?(Overview?1:0):Mathf.MoveTowards(overviewBlend,Overview?1:0,dt*4);
            float overview=Mathf.SmoothStep(0,1,overviewBlend);
            Shader.SetGlobalFloat("_CoastPlanning",1-t);
            float gridWidth=Mathf.Lerp(Field.Sea?18.7f:15.6f,(StageHex.Width+3)*1600/(1600-Hud.Side),overview);
            float width=Mathf.Lerp(gridWidth,StageHex.Width+4f,t);
            float px=1600/width;
            float cx=Mathf.Lerp(Mathf.Lerp(4.66f,StageHex.MidX,overview)+Hud.Side*.5f/px,StageHex.MidX,t)-u*.25f;
            float cz=(Field.Sea?-.49f:-1.48f)+u*.82f;
            float distance=Mathf.Lerp(43,49,t);
            cam.fieldOfView=Mathf.Rad2Deg*2*Mathf.Atan(h.H/(2*px*distance));
            cam.transform.rotation=Quaternion.Euler(Mathf.Lerp(54,51,t),-9*u,0);
            cam.transform.position=new Vector3(cx,0,cz)-cam.transform.forward*distance;
            PrepareLod();
            pen.Orient(cam.transform);
        }
        public float Pan(Vector3 p)=>Mathf.Clamp((cam.WorldToViewportPoint(p).x-.5f)*1.45f,-.79f,.79f);
        public Vector3 Position(int id)=>actors.TryGetValue(id,out var a)?a.T.position:Vector3.zero;
        public float Height(Kind k)=>k switch{
            Kind.HQ=>1.29f,Kind.Infantry or Kind.Medic=>.61f,Kind.Drone=>.4f,Kind.Heli=>.61f,Kind.Fighter=>.48f,
            Kind.Artillery or Kind.Mortar or Kind.Rocket=>.91f,Kind.AA or Kind.Hybrid=>.88f,Kind.Frigate or Kind.Escort=>1.18f,Kind.Boss=>1.55f,Kind.Boat=>.56f,_=>.73f};
        static float Flight(Kind k)=>k==Kind.Drone?1.64f:k==Kind.Heli?1.22f:k==Kind.Fighter?1.54f:0;
        static float Heading(Vector3 d)=>Mathf.Atan2(-d.z,d.x)*Mathf.Rad2Deg;
        Actor Draw(int id,Kind k,bool enemy,int level,Vector3 p,bool moving,bool hold,float heading,
                   float? aim,float age,float dt,float scale=1,FighterUnit unit=null,Vector3 sight=default,float throttle=1,int kit=0)
        {
            present.Add(id);
            if(!actors.TryGetValue(id,out var a)||a.kind!=k||a.level!=level||a.model.Kit!=kit)
            {
                if(a!=null){a.model.Root.SetActive(false);Object.Destroy(a.model.Root);}
                actors[id]=a=new Actor{kind=k,level=level,heading=heading,aim=aim??heading,model=new UnitModel(k,enemy,level,paint,stage>0||stage==StrategyScene,kit)};
                a.T.SetParent(root,false);
                if(k==Kind.Infantry)a.distance=Mathf.Repeat(id*.119f,.315f);
            }
            bool live=unit!=null;
            bool air=Rules.Air(k),ship=Rules.Sea(k);
            float time=(live?playTime:clock)+Mathf.Repeat(id*.7831f,3.1f);
            bool snap=!live||!a.deployed||dt>.32f;
            float elapsed=snap?0:dt;
            bool jet=live&&k==Kind.Fighter;
            bool locked=live&&unit.VisibleTarget!=null;
            if(air)p.y+=Flight(k)+.046f*Mathf.Sin(time*3+id);
            if(live&&k==Kind.Heli)
            {
                p+=new Vector3(.064f*Mathf.Sin(time*1.95f),.047f*Mathf.Cos(time*1.74f),.13f*Mathf.Sin(time*1.55f));
            }
            float previous=a.heading,oldAim=a.aim;
            float steer=ship?.23f:air?.16f:.086f;
            if(!moving&&!air&&k!=Kind.HQ&&k!=Kind.Boss&&a.deployed)heading=previous;
            if(!snap&&!jet)
            {
                // Soften sudden route and formation changes without changing simulation cells.
                p=Vector3.Lerp(a.T.position,p,1-Mathf.Exp(-elapsed*(ship?10:air?14:29)));
                if(elapsed>0)
                    a.heading=Mathf.SmoothDampAngle(previous,heading,ref a.yawVelocity,steer,ship?110:375,elapsed);
            }
            else {a.heading=heading;a.yawVelocity=0;a.aimVelocity=0;}
            float goal=aim??a.heading;
            if(locked)
            {
                goal=Heading(sight-p);
                // Match even a long traverse to the end of the simulation's aim window.
                float window=unit.aimTick/(float)Battle.Hz-playTime;
                steer=Mathf.Clamp(window*.42f,.037f,.113f);
            }
            if(jet)a.aim=a.heading;
            else if(snap)a.aim=goal;
            else if(elapsed>0)
            {
                float rate=locked?Mathf.Max(280,Mathf.Abs(Mathf.DeltaAngle(oldAim,goal))*9):air?220:190;
                a.aim=Mathf.SmoothDampAngle(oldAim,goal,ref a.aimVelocity,steer,rate,elapsed);
                if(locked)
                {
                    float remaining=unit.aimTick/(float)Battle.Hz-playTime;
                    if(remaining>=-elapsed&&remaining<.09f)
                    {
                        float lockOn=Mathf.Clamp01(elapsed/(Mathf.Max(0,remaining)+elapsed));
                        a.aim=Mathf.LerpAngle(a.aim,goal,lockOn);
                        a.aimVelocity*=1-lockOn;
                    }
                }
            }
            float change=Mathf.DeltaAngle(previous,a.heading);
            a.turretRate=elapsed>0?Mathf.DeltaAngle(oldAim-previous,a.aim-a.heading)/elapsed:0;
            float spin=air?Mathf.DeltaAngle(oldAim,a.aim):change;
            float turn=elapsed>0?Mathf.Clamp(spin/elapsed/(ship?60:air?108:195),-1,1):0;
            float blend=snap?1:1-Mathf.Exp(-elapsed*9);
            float velocity=moving?throttle:0;
            if(jet)
            {
                velocity=unit.airspeed/unit.spec.speed;
                turn=unit.turnRate/Battle.JetTurn;
            }
            a.move=Mathf.Lerp(a.move,velocity,blend);
            a.ready=Mathf.Lerp(a.ready,locked?1:0,blend);
            if(snap||elapsed>0)a.bank=Mathf.Lerp(a.bank,turn,blend);
            float elevation=0;
            if(locked)
            {
                var d=sight-p;
                float length=Mathf.Max(.15f,new Vector2(d.x,d.z).magnitude);
                float angle=Mathf.Atan2(d.y-Height(k)*.74f,length)*Mathf.Rad2Deg;
                elevation=k switch{
                    Kind.Tank or Kind.Heavy or Kind.Destroyer or Kind.Raider=>Mathf.Clamp(angle,-4,9),
                    Kind.AA or Kind.Hybrid=>Mathf.Clamp(angle-28,-24,25),
                    Kind.Mortar=>MortarPitch(d,scale),
                    Kind.Artillery or Kind.Rocket=>Mathf.Clamp(17-length*3,-7,10),
                    Kind.Infantry=>Mathf.Clamp(angle,-7,11),_=>0};
            }
            a.pitch=Mathf.Lerp(a.pitch,elevation,blend);
            a.previousDistance=a.distance;
            Vector3 oldPosition=live?a.T.position:p;
            if(!snap&&elapsed>0)
            {
                Vector3 delta=p-oldPosition;
                delta.y=0;
                float step=k is Kind.Infantry or Kind.Medic?delta.magnitude:Vector3.Dot(a.T.right,delta);
                a.distance+=Mathf.Clamp(step/scale,-elapsed*1.6f,elapsed*1.6f);
                a.turn+=change*Mathf.Deg2Rad;
            }
            a.deployed=live;
            if(stage>0||stage==StrategyScene)SelectLod(a,p,scale);
            a.T.SetPositionAndRotation(p,Quaternion.Euler(0,a.heading,0));
            a.T.localScale=Vector3.one*scale;
            float recovery=k switch{Kind.Artillery or Kind.Mortar or Kind.Rocket=>.49f,Kind.Tank=>.31f,Kind.Heavy or Kind.Destroyer=>.55f,Kind.Boss=>.41f,_=>.24f};
            a.model.Pose(time,a.move,Mathf.DeltaAngle(a.heading,a.aim),hold,a.distance,a.turn,
                         a.bank,a.pitch,a.ready,live?age:100,live?UnitModel.Kick(age,recovery,k):0);
            if(Rules.Sea(k))
            {
                bool fortress=k==Kind.Boss;
                float length=scale*(fortress?1.43f:!enemy?.99f:.46f);
                float beam=scale*(fortress?1.13f:!enemy?.235f:.145f);
                if(fortress)ShipContact(a,length,beam);
                else Sail(a,length,beam,stage==-1?viewAge:playTime,live||moving);
                pen.Waterline(p,a.T.rotation,length,beam,time,a.move,fortress);
            }
            if(!Rules.Air(k)&&!Rules.Sea(k))
            {
                if(live&&moving&&!snap&&k!=Kind.HQ)PrintJourney(a,oldPosition,previous,a.previousDistance,scale);
                float radius=(k==Kind.HQ?.74f:k==Kind.Infantry?.27f:.34f)*scale;
                for(int j=0;j<3;j++)pen.Ring(p+Vector3.up*.016f,radius*(1.18f-.16f*j),0,Color.black,.1f,14);
            }
            return a;
        }
        // Registered only by drawn vessels. Hidden ships must leave no contact on the sea.
        void ShipContact(Actor a,float length,float beam)
        {
            if(vessels>=fleet.Length)return;
            var p=a.T.position;
            var dir=a.T.right;
            fleet[vessels]=new Vector4(p.x,p.z,length,beam);
            courses[vessels++]=new Vector4(dir.x,dir.z,a.move,p.y);
        }
        void Finish()
        {
            old.Clear();
            foreach(var item in actors)if(!present.Contains(item.Key))old.Add(item.Key);
            foreach(int id in old)
            {
                var a=actors[id];
                actors.Remove(id);
                // A sinking ship or falling aircraft still needs its posed model.
                if(a.effectOwned)continue;
                a.model.Root.SetActive(false);
                Object.Destroy(a.model.Root);
            }
            bool lit=flashes[0].w>0;
            Shader.SetGlobalFloat("_CoastLit",lit?1:0);
            if(lit)
            {
                Shader.SetGlobalVectorArray("_CoastFlashes",flashes);
                Array.Clear(flashes,0,flashes.Length);
            }
            Shader.SetGlobalFloat("_SeaHitCount",seaHitCount);
            if(seaHitCount>0)Shader.SetGlobalVectorArray("_SeaHits",seaHits);
            seaHitCount=0;
            Shader.SetGlobalVectorArray("_CoastVessels",fleet);
            Shader.SetGlobalVectorArray("_CoastCourses",courses);
            Shader.SetGlobalFloat("_VesselCount",vessels);
            vessels=0;
            present.Clear();pen.End();wash.End();
        }
        static readonly Color Mint=Hex(0x54FFEA), Gold=Hex(0xFFDE17), Red=Hex(0xFF4038);
        void Range(Vector2 cell,float range,float min,Kind kind)
        {
            pen.Reach(cell,range,min,stage,kind);
        }
        static Vector3 SlotOffset(int count,int slot)
        {
            if(count<2)return Vector3.zero;
            if(count==2)return new Vector3(slot==0?-.225f:.225f,0,slot==0?.095f:-.095f);
            return slot==2?new Vector3(0,0,.215f):new Vector3(slot==0?-.213f:.213f,0,-.145f);
        }

        public void Plan(Campaign c,int selected,bool stackSelected,Kind? buy,int hx,int hy,float dt,int merged,float sinceMerge,Vector3 mergeStart,bool coaching,
            HashSet<int> group,Dictionary<int,int> destinations)
        {
            Weather(true);
            Troop pick=c.Find(selected);
            Kind? item=buy??pick?.kind;
            bool air=item.HasValue&&Rules.Air(item.Value);
            if(Stages.Get(stage).boss&&Overview)
            {
                Vector3 boss=Field.At(7,0)+Vector3.up*.028f;
                pen.Ring(boss,.67f,.04f,Red,.13f);
                pen.Ring(boss,.5f,.02f,Red);
            }
            var board=Stages.Get(stage).board;
            for(int x=1;x<=StageHex.Deploy;x++)for(int y=board.firstRow;y<=StageHex.LastRow;y++)
            {
                var pos=Field.At(x,y)+Vector3.up*(board.Height(StageHex.Index(x,y))+.028f);
                var unit=c.At(x,y,air);
                bool valid=stackSelected?c.CanMoveStack(pick.x,pick.y,x,y):item.HasValue&&c.CanPlace(item.Value,x,y,selected)&&(!buy.HasValue||c.Gold>=Rules.Get(item.Value).cost);
                bool target=!stackSelected&&item.HasValue&&c.MergeAt(x,y,item.Value,pick?.level??1,selected)!=null;
                Color tile=Hex(0x00D6DD,.032f);
                if(item.HasValue&&valid)tile=Hex(0x35FDE1,.072f);
                if(x==hx&&y==hy&&item.HasValue)tile=valid||target?Hex(0x27FFD4,.53f):Hex(0xFF2920,.5f);
                Color edge=y<=0?Hex(0x9FE9FF):Hex(0x77F8E7);
                if(item.HasValue&&!valid&&!target)edge=Hex(0x305875,.63f);
                if(target||pick!=null&&!pick.reserve&&pick.x==x&&pick.y==y)edge=Gold;
                bool arrival=destinations.ContainsKey(StageHex.Index(x,y));
                if(arrival)
                {
                    tile=Hex(0x18FFD0,.47f);
                    edge=Mint;
                }
                pen.HexTile(pos,tile,edge,target||arrival?.036f:.017f,.96f);
                bool teachMerge=stage==3&&c.Cleared==2&&c.MergeCount==0&&!item.HasValue&&unit!=null&&
                    c.Units.Exists(other=>other!=unit&&other.kind==unit.kind&&other.level==unit.level);
                if(target||(group.Count==0&&!coaching&&(teachMerge||c.Cleared==0&&c.Deployed==1&&unit==null&&x==3&&y==3)))
                    pen.HexTile(pos+Vector3.up*.01f,Hex(0xFFBE31,.18f),Gold,.042f,.86f+.032f*Mathf.Sin(clock*5));
                if(item.HasValue&&x==hx&&y==hy&&!valid&&!target&&unit==null)
                {
                    pen.Line(pos-new Vector3(.21f,0,.21f),pos+new Vector3(.21f,0,.21f),.052f,Red);
                    pen.Line(pos-new Vector3(.21f,0,-.21f),pos+new Vector3(.21f,0,-.21f),.052f,Red);
                }
            }
            foreach(var unit in c.Units)
            {
                if(unit.reserve)continue;
                Vector3 p=Field.At(unit.x,unit.y)+Vector3.up*board.Height(StageHex.Index(unit.x,unit.y));
                Vector3 marker=p+Vector3.up*.05f;
                float scale=Rules.Air(unit.kind)?.61f:Rules.Sea(unit.kind)?.449f:unit.kind==Kind.Infantry?1.04f:.92f;
                bool airborne=Rules.Air(unit.kind);
                int surface=c.SurfaceAt(unit.x,unit.y);
                int count=airborne?c.CountAt(unit.x,unit.y)-surface:surface;
                bool shared=count>1;
                if(shared)
                {
                    scale*=airborne?.68f:count==2?.52f:.445f;
                    int slot=c.Slot(unit,true);
                    p+=airborne?Vector3.right*(slot==0?-.265f:.265f):SlotOffset(count,slot);
                    if(unit.id==selected||stackSelected&&unit.x==pick.x&&unit.y==pick.y)pen.Ring(p+Vector3.up*.082f,.207f,.032f,Gold,.16f);
                }
                if(group.Contains(unit.id))
                {
                    pen.Ring(p+Vector3.up*.08f,shared?.222f:.41f,.037f,Gold,.17f);
                    if(!shared||c.Slot(unit,true)==0)pen.HexTile(marker,Hex(0xFFCD00,.18f),Gold,.04f,.89f);
                }
                if(airborne)
                {
                    // The selectable model is tethered to its slot even with both layers occupied.
                    var basePoint=p+Vector3.up*.05f;
                    pen.Ring(basePoint,shared?.16f:.24f,.025f,Mint,.22f);
                    p.z-=surface==0?.29f:.06f;
                    if(!shared)scale*=.87f;
                    float lift=unit.kind==Kind.Heli?1.12f:unit.kind==Kind.Fighter?1.24f:1.18f;
                    p.y+=lift-Flight(unit.kind);
                    pen.Line(basePoint,p+Vector3.up*Flight(unit.kind),.02f,Mint,true);
                }
                if(merged==unit.id)
                {
                    float t=Mathf.Clamp01(sinceMerge*1.7f);
                    scale*=1+.26f*Mathf.Sin(t*Mathf.PI);
                    pen.Ring(marker,.47f,.085f,Hex(0xFFAD05,.42f),.16f);
                    pen.Ring(marker,.453f,.038f,Gold,.08f);
                    pen.Ring(marker,.442f,.016f,Hex(0xFFFAD6));
                    for(int j=0;j<10;j++)
                    {
                        float phi=j*2.4f;
                        float life=Mathf.Repeat(clock*1.5f+j*.618f,1);
                        var dir=new Vector3(Mathf.Cos(phi),.65f+Mathf.Abs(Mathf.Sin(phi*8)),Mathf.Sin(phi));
                        Vector3 spark=marker+dir*(.26f+.25f*life);
                        pen.Ray(spark,spark+dir*(.1f*(1-life)),.028f,Gold);
                    }
                    for(int i=0;i<11;i++)
                    {
                        float phase=(i*.618f+clock*.73f)%1;
                        Vector3 q=marker+new Vector3(.46f*Mathf.Cos(i*4),phase*.75f,.46f*Mathf.Sin(i*4));
                        pen.Burst(q,.044f*(1-phase),Gold,4,0,.23f);
                        if(t<1){
                            float u=Mathf.Clamp01(t*1.8f-i*.055f);
                            pen.Burst(Vector3.Lerp(mergeStart,marker,u)+Vector3.up*(.15f+.6f*Mathf.Sin(u*Mathf.PI)),.052f,Mint,5);
                        }
                    }
                }
                else if(unit.id==selected)
                {
                    pen.HexTile(marker,Hex(0xFFE336,.2f),Gold,.043f,.85f);
                    var stat=Rules.Get(unit.kind);
                    if(stackSelected)
                    {
                        if(hx!=0&&c.CanMoveStack(unit.x,unit.y,hx,hy))
                            pen.Line(marker,Field.At(hx,hy)+Vector3.up*(board.Height(StageHex.Index(hx,hy))+.07f),.044f,Mint);
                    }
                    else if(unit.hold)Range(StageHex.Center(unit.x,unit.y),stat.range,stat.min,unit.kind);
                    else
                    {
                        var end=Field.At(unit.x+2,unit.y)+Vector3.up*.045f;
                        for(int j=0;j<12;j++)pen.Line(Vector3.Lerp(marker,end,j/12f),Vector3.Lerp(marker,end,(j+.64f)/12f),.039f,Mint);
                        for(int s=-1;s<=1;s+=2)pen.Line(end,end+new Vector3(-.2f,0,.18f*s),.045f,Mint);
                    }
                }
                if(landing.TryGetValue(unit.id,out var origin)&&merged!=unit.id)
                {
                    float age=clock-landedAt;
                    float fall=Mathf.Clamp01(age/.14f);
                    if(origin.HasValue)
                    {
                        p+=(origin.Value-Field.At(unit.x,unit.y))*(1-Mathf.SmoothStep(0,1,fall));
                        p.y+=.29f*Mathf.Sin(Mathf.PI*fall);
                    }
                    else p.y+=.46f*(1-fall*fall);
                    float f=Mathf.Clamp01((age-.14f)/.43f);
                    scale*=.85f+.15f*fall+.13f*Mathf.Sin(f*8)*(1-f);
                    if(f>0&&f<1)
                    {
                        pen.Ring(marker,.16f+.53f*f,.063f*(1-f),Hex(0x82FFF9,1-f),.12f*(1-f),12);
                        for(int i=0;i<12;i++)
                        {
                            float angle=i*2.4f;
                            Vector3 dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                            Vector3 q=marker+dir*(.21f+f*(i%3==0?.55f:.34f));
                            q.y+=(.15f+.07f*(i%4))*4*f*(1-f);
                            pen.Burst(q,.056f*(1-f),i%3==0?Gold:Mint,4);
                        }
                    }
                    if(f>=1)landing.Remove(unit.id);
                }
                Draw(unit.id,unit.kind,false,unit.level,p,false,unit.hold,unit.kind==Kind.Infantry?18:6,null,0,dt,scale);
            }
            Finish();
        }
        public void Dispose()
        {
            ClearSkyGlobals();
            ClearForestFires();
            Camera.onPreCull-=ApplyShake;
            Camera.onPostRender-=RestoreProjection;
            Shader.SetGlobalFloat("_CoastLit",0);
            pen.Dispose();wash.Dispose();
            foreach(var mesh in strikeMeshes)if(mesh)Object.Destroy(mesh);
            foreach(var mesh in fortMeshes)if(mesh)Object.Destroy(mesh);
            foreach(var mesh in rubbleMeshes)if(mesh)Object.Destroy(mesh);
            if(splinter)Object.Destroy(splinter);
            if(burntTrunk)Object.Destroy(burntTrunk);
            if(brokenStump)Object.Destroy(brokenStump);
            foreach(var p in portraits.Values){p.Release();Object.Destroy(p);}
            if(root)Object.Destroy(root.gameObject);
            if(paint)Object.Destroy(paint);
            if(scrap)Object.Destroy(scrap);
            if(masonry)Object.Destroy(masonry);
            foreach(var fragment in debris)if(fragment.snapshot)Object.Destroy(fragment.snapshot);
            if(windMap)Object.Destroy(windMap);
            UnitModel.ReleaseMeshes();
        }
    }
}
