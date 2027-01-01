using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    // Shot composition, screen picking and the palette studio share the exact
    // same models. Only the strategic chart uses a different world scale.
    sealed partial class WarView : IDisposable
    {
        internal const float ChartScale=.51f, Altitude=120;
        const int StudioLayer=29;
        readonly Transform root;
        readonly Camera cam,studio;
        readonly Material paint;
        readonly Signals pen;
        readonly Dictionary<int,Mesh> made=new();
        readonly Dictionary<int,RenderTexture> portraits=new();
        readonly Dictionary<int,Piece> pieces=new();
        readonly List<int> unused=new();
        readonly Vector3 priorPosition;
        readonly Quaternion priorRotation;
        readonly bool priorOrtho;
        readonly float priorSize,priorFar,priorDusk,priorFov;
        readonly Vector4 priorSky;
        GameObject shore,chartTerrain;
        WarGeography geography;
        public WarGeography Geography(WarFront world)
        {
            if(geography==null||geography.Version!=world.MapVersion)geography=new WarGeography(world);
            return geography;
        }
        int chartVersion,chartNumber,chartSeason;
        GameObject nursery;
        int mode=-1,terrain=-1,iteration;
        public WarCombat Recon=>mode==2?recon:null;
        float zoom=1,elapsed,dt;
        Vector2 focus;
        Quaternion shot;
        float pixels;
        public float BattleMarkerScale=>Clamp(pixels/122f,.46f,1);
        LodProjection battleProjection;
        StageAudio columnAudio;
        bool raid;
        public bool Layout,Detail,RoutePreview;
        public long ExpeditionTime;
        public int TrackedSeat=-1;
        bool wasDetail,wasLayout;
        WarRun framed;
        public List<WarPoint> Alternate;
        public WarView(Camera camera)
        {
            cam=camera;
            priorPosition=cam.transform.position;
            priorRotation=cam.transform.rotation;
            priorOrtho=cam.orthographic;
            priorSize=cam.orthographicSize;
            priorFov=cam.fieldOfView;
            priorFar=cam.farClipPlane;
            priorDusk=Shader.GetGlobalFloat("_Dusk");
            priorSky=Shader.GetGlobalVector("_CoastSky");
            root=new GameObject("전쟁 모드 · 해안 작전").transform;
            paint=new Material(Resources.Load<Material>("InstancedEnamel"));
            paint.SetFloat("_WarFill",.244f);
            paint.enableInstancing=SystemInfo.supportsInstancing;
            pen=new Signals(root,cam.transform.up);
            studio=new GameObject("용병단 도감").AddComponent<Camera>();
            studio.enabled=false;
            studio.transform.SetParent(root,false);
            studio.cullingMask=1<<StudioLayer;
            studio.clearFlags=CameraClearFlags.SolidColor;
            studio.backgroundColor=Color.clear;
            studio.allowHDR=false;
            studio.orthographic=true;
            studio.nearClipPlane=.05f;
            studio.farClipPlane=22;
            studio.renderingPath=RenderingPath.Forward;
            Shader.SetGlobalFloat("_CoastLit",0);
            Shader.SetGlobalFloat("_VesselCount",0);
            Shader.SetGlobalFloat("_SeaHitCount",0);
            Shader.SetGlobalVector("_CoastSky",Vector4.zero);
        }

        public void Dispose()
        {
            Shader.SetGlobalFloat("_WarFogScale",0);
            if(FogMap)Object.Destroy(FogMap);
            if(!root)return;
            root.gameObject.SetActive(false);
            pen.Dispose();
            foreach(var p in portraits.Values)
            {
                if(!p)continue;
                p.Release(); Object.Destroy(p);
            }
            foreach(var m in made.Values)if(m)Object.Destroy(m);
            Object.Destroy(paint);
            Object.Destroy(root.gameObject);
            Shader.SetGlobalFloat("_CoastLit",0);
            Shader.SetGlobalFloat("_Dusk",priorDusk);
            Shader.SetGlobalVector("_CoastSky",priorSky);
            if(!cam)return;
            cam.transform.SetPositionAndRotation(priorPosition,priorRotation);
            cam.orthographic=priorOrtho;
            cam.orthographicSize=priorSize;
            cam.fieldOfView=priorFov;
            cam.farClipPlane=priorFar;
            cam.ResetProjectionMatrix();
        }

        sealed class Piece
        {
            internal Transform T;
            internal UnitModel Model;
            internal int Skin, Frame;
            internal float Distance, Yaw, Aim, Scale, SelectedUntil;
            internal bool Placed;
        }
        static int Skin(int kind,bool building,int level,int team)=>kind+1+(building?32:0)+level*128+(team+1)*1024;
        Mesh Decor(int kind,bool building,int level,int team)
        {
            int k=Skin(kind,building,level,team);
            if(!made.TryGetValue(k,out Mesh mesh))
            {
                if(building&&kind>=18)
                {
                    if(!nursery)
                    {
                        nursery=new GameObject("공유 수목");
                        nursery.transform.SetParent(root,false);
                        nursery.SetActive(false);
                    }
                    mesh=new Landscape(8).WarGrove(nursery,paint,kind-18);
                }
                else mesh=building?WarModels.Facility(kind,level,team):WarModels.Equipment(kind,team==1);
                made.Add(k,mesh);
            }
            return mesh;
        }
        Transform Painted(Transform parent,Mesh mesh)
        {
            var go=new GameObject(mesh.name);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=paint;
            return go.transform;
        }
        static Kind Source(int k)=>k switch
        {
            0 or 9=>Kind.Infantry,1=>Kind.Tank,2=>Kind.Artillery,3=>Kind.Frigate,
            5=>Kind.Fighter,8=>Kind.Medic,10=>Kind.Raider,11=>Kind.Heavy,
            12=>Kind.Boat,13=>Kind.Escort,14=>Kind.Drone,15=>Kind.Heli,_=>Kind.Count
        };

        Piece Create(int kind,bool building,int level,int team,bool thumbnail)
        {
            var o=new Piece{Skin=Skin(kind,building,level,team)};
            var skin=building?Kind.Count:Source(kind);
            if(skin==Kind.Count) o.T=Painted(root,Decor(kind,building,level,team));
            else
            {
                o.Model=new UnitModel(skin,team==1,level,paint,!thumbnail);
                o.Model.WarLivery();
                o.T=o.Model.Root.transform;
                o.T.SetParent(root,false);
                if(kind is 3 or 9)Painted(o.T,Decor(kind,false,level,team));
                if(thumbnail)o.Model.PosePortrait();
            }
            return o;
        }
        Piece ObjectAt(int id,int kind,bool building,int level,int team)
        {
            if(!pieces.TryGetValue(id,out Piece o)||o.Skin!=Skin(kind,building,level,team))
            {
                if(o!=null)Remove(o.T.gameObject);
                o=Create(kind,building,level,team,false);
                pieces[id]=o;
            }
            o.Frame=iteration;
            return o;
        }
        static void Remove(GameObject go)
        {
            if(!go)return;
            go.SetActive(false);
            if(Application.isPlaying)Object.Destroy(go);
        }
        public Texture Portrait(int unitKind,bool enemy=false)=>Picture(unitKind,false,enemy);
        public Texture BuildingPortrait(int buildingKind,bool enemy=false)=>Picture(buildingKind,true,enemy);
        Texture Picture(int k,bool building,bool enemy)
        {
            int key=Skin(k,building,1,enemy?1:0);
            if(portraits.TryGetValue(key,out var img)&&img.IsCreated())return img;
            if(img)Object.Destroy(img);
            var item=Create(k,building,1,enemy?1:0,true);
            var t=item.T;
            foreach(var child in t.GetComponentsInChildren<Transform>(true))child.gameObject.layer=StudioLayer;
            t.rotation=Quaternion.Euler(0,building?k>=13?63:-27:k is 0 or 8 or 9?48:145,0);
            var q=Quaternion.Euler(building?k>=13?17:26:WarData.Domain(k)==2?32:19,0,0);
            var bounds=new Bounds(Vector3.zero,Vector3.zero);
            var inverse=Matrix4x4.Rotate(Quaternion.Inverse(q));
            foreach(var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                var matrix=inverse*mf.transform.localToWorldMatrix;
                if(mf.sharedMesh!=null)
                    foreach(var point in mf.sharedMesh.vertices)bounds.Encapsulate(matrix.MultiplyPoint3x4(point));
            }
            img=new RenderTexture(384,256,24,RenderTextureFormat.ARGB32)
                {antiAliasing=4,name=building?"시설 도감":"병종 도감"};
            studio.targetTexture=img;studio.aspect=1.5f;
            studio.orthographicSize=Max(.1f,Max(bounds.extents.y,bounds.extents.x/studio.aspect)*1.025f);
            studio.transform.SetPositionAndRotation(q*(bounds.center-Vector3.forward*9),q);
            try {studio.Render();}
            finally {studio.targetTexture=null;Remove(t.gameObject);}
            portraits[key]=img;
            return img;
        }

        float Ratio=>mode==1?ChartScale:1;
        Vector3 At(float x,float y,float h=0)=>new(x*Ratio,Altitude+h,-y*Ratio);
        public Vector3 Point(float x,float y)=>cam.WorldToScreenPoint(At(x,y));
        // On a raid the runway sits behind the ground formation. Lift the
        // aircraft row clear of all sixteen selectable ground cells.
        static float StagingAltitude(bool isRaid)=>isRaid?3.77f:1.2f;
        const float DeployPitch=1.48f;
        Vector3 StagingPoint(int slot,bool isRaid)
        {
            if(isRaid)return At(WarCombat.SlotX(slot,true),WarCombat.SlotY(slot,true));
            if(slot==20)return At(5.85f,4.1f);
            if(slot==21)return At(7.4f,5.5f);
            if(slot>=22)return At(-.38f,11.9f+(slot-22)*2.68f);
            if(slot>=16)return At(2.24f+(slot-16)*1.8f,3.05f-(slot%2)*.79f);
            return At(3.74f+(slot%4-1.5f)*DeployPitch,9.26f+(slot/4-1.5f)*DeployPitch);
        }
        public Vector3 SlotPoint(int slot,bool isRaid)=>
            cam.WorldToScreenPoint(StagingPoint(slot,isRaid)+Vector3.up*(slot>=20?StagingAltitude(isRaid):0));
        public void FocusSlot(int slot,bool isRaid)
        {
            if(mode!=2||slot<0||slot>=24)return;
            if(!isRaid)Frame(3.74f,7.12f);
            else if(slot>=16&&slot<20)Frame(10,.2f,.7f);
            else Frame(11.5f,20.7f);
        }
        public Vector3 ActorPoint(WarActor actor)=>
            cam.WorldToScreenPoint(At(actor.X,actor.Y,UnitHeight(actor.Kind)+
                (actor.Building>=0?actor.Building switch {0=>2.43f,11 or 12=>.9f,_=>1.35f}:actor.Domain==1?.9f:.68f)));
        public Vector2 Pick(Vector2 pixel)
        {
            var r=cam.ScreenPointToRay(pixel);
            if(Abs(r.direction.y)<.001f)return new Vector2(-100,-100);
            var v=r.GetPoint((Altitude-r.origin.y)/r.direction.y);
            return new Vector2(v.x,-v.z)/Ratio;
        }
        const float MaxChartZoom=48;
        public float MapZoom=>zoom;
        public Vector2 MapFocus=>focus;
        public (Vector2 Focus,float Zoom)? ResumeChart;
        public (Vector2 Focus,float Zoom)? ResumeBattle;
        public void Overview()=>Frame(WarFront.MapCenter,WarFront.MapCenter);
        public void Region(float x,float y)=>Frame(x,y,WarFront.MapScale);
        public void FitRoute(WarRun run)=>FitPath(run?.Path,run?.Fleet);
        public void FitPath(List<WarPoint> path,List<WarPoint> fleet=null)
        {
            if(path==null||path.Count==0){Overview();return;}
            Vector2 min=Vector2.one*WarFront.MapSize,max=Vector2.zero;
            void Include(List<WarPoint> route)
            {
                foreach(var p in route)
                {
                    var q=new Vector2(p.X,p.Y);
                    min=Vector2.Min(min,q);max=Vector2.Max(max,q);
                }
            }
            Include(path);
            if(fleet!=null)Include(fleet);
            var center=(max+min)*.5f;
            var span=max-min;
            Frame(center.x,center.y,Min(WarFront.MapScale,WarFront.MapSize/Max(1,Max(span.x/.75f,span.y/.73f))));
        }
        void LimitMap()
        {
            float edge=WarFront.MapCenter*Max(0,2/zoom-1);
            focus.x=Clamp(focus.x,edge,WarFront.MapSize-edge);
            focus.y=Clamp(focus.y,edge,WarFront.MapSize-edge);
        }
        public void ZoomMap(float steps,Vector2? pixel=null)
        {
            if(mode!=1)return;
            var anchor=pixel.HasValue?Pick(pixel.Value):focus;
            zoom=Clamp(zoom*Pow(1.225f,steps),1,MaxChartZoom);
            if(pixel.HasValue)
            {
                PositionCamera();
                focus+=anchor-Pick(pixel.Value);
            }
            LimitMap();
            PositionCamera();
        }
        public void Frame(float x,float y,float zoom=1)
        {
            focus=new Vector2(x,y);
            this.zoom=mode==1?Clamp(zoom,1,MaxChartZoom):Clamp(zoom,.7f,3.6f);
            if(mode==1)LimitMap();
        }
        public void Pan(float dx,float dy,float zoom)
        {
            var offset=shot*new Vector3(-dx,dy,0)/Max(.001f,pixels);
            var delta=offset-shot*Vector3.forward*(offset.y/(shot*Vector3.forward).y);
            focus+=new Vector2(delta.x,-delta.z)/Ratio;
            if(mode==1){LimitMap();return;}
            focus.x=Clamp(focus.x,-2,25);
            focus.y=Clamp(focus.y,-2,24);
            this.zoom=Clamp(this.zoom*Pow(1.152f,Clamp(zoom,-4,4)),.7f,3.6f);
        }
        void PositionCamera()
        {
            var scale=Min(cam.pixelWidth/1600f,cam.pixelHeight/900f);
            var h=cam.pixelHeight/Max(.001f,scale);
            bool wide=mode==3||Layout;
            float pitch=mode switch{0=>Layout?32:Detail?28:32,1=>35,2=>raid?39:31,4=>13,_=>raid?31:29};
            float yaw=mode switch{0=>Layout?-19:Detail?27:16,1=>0,2=>raid?5:2,4=>-11,_=>raid?-19:12};
            shot=Quaternion.Euler(pitch,yaw,0);
            float span=mode switch{0=>Layout?27.4f:21.8f,1=>57f*WarFront.MapScale,2=>raid?9.78f:9.74f,4=>8.52f,_=>raid?26.8f:22.64f};
            float px=(wide?1456:1094)/span*zoom;
            pixels=px;
            var center=At(focus.x,focus.y);
            var offset=shot*new Vector3(wide?0:213/px,Layout?-35/px:Detail?.5f:-18/px,0);
            cam.orthographic=mode!=4;
            cam.orthographicSize=h/(2*px);
            cam.ResetProjectionMatrix();
            float depth=mode==1?64+cam.orthographicSize/Tan(pitch*Deg2Rad):32;
            cam.farClipPlane=mode==1?2*depth+60:112;
            cam.transform.SetPositionAndRotation(center+offset-shot*Vector3.forward*depth,shot);
            if(mode==4)
            {
                const float distance=11;
                cam.transform.position=center-shot*Vector3.forward*distance;
                cam.fieldOfView=2*Atan(h/900*Tan(19.5f*Deg2Rad)/zoom)*Rad2Deg;
            }
            pen.Orient(cam.transform);
        }

        internal static Vector2 ContactCenter(WarCombat battle)
        {
            Vector2 min=new(24,20),max=Vector2.zero;
            foreach(var a in battle.Actors)
            {
                if(!a.Alive||a.Kind<0)continue;
                var p=new Vector2(a.X,a.Y);
                min=Vector2.Min(min,p);
                max=Vector2.Max(max,p);
            }
            return (min+max)*.5f-Vector2.up;
        }

        public void Show(int next,WarCompany c,WarFront w,WarRun run,StageAudio sound,int lastTick)
        {
            iteration++;
            dt=Min(Time.unscaledDeltaTime,.1f);
            elapsed+=dt;
            Shader.SetGlobalFloat("_CoastTime",elapsed);
            Shader.SetGlobalFloat("_Dusk",next==4?.84f:0);
            Shader.SetGlobalFloat("_CoastLit",0);
            // An intercepted raid still carries the original mission. The
            // field arena determines the terrain while that march is paused.
            bool isRaid=next==3&&run?.Battle!=null?run.Battle.Raid:
                run!=null&&!run.Encounter&&WarCombat.IsRaid(run.Mission);
            int scene=next is 0 or 1 or 4?next:isRaid?3:2;
            if(mode!=next||raid!=isRaid||wasLayout!=Layout||wasDetail&&!Detail)
            {
                mode=next;raid=isRaid;
                zoom=1;
                framed=null;
                focus=mode switch
                {
                    0=>new Vector2(11.5f,Layout?10:10.95f),
                    1=>Vector2.one*WarFront.MapCenter,
                    2=>raid?new Vector2(11.5f,20.7f):new Vector2(3.74f,7.12f),
                    4=>new Vector2(12.58f,14.5f),
                    _=>run?.Battle?.FieldClash==true?ContactCenter(run.Battle):
                        raid?new Vector2(11.5f,11.65f):new Vector2(11.46f,7.1f)
                };
            }
            UpdateFog(mode==1,c);
            if(mode==1&&RoutePreview&&run!=null&&run!=framed&&
                (framed==null||run.End==0||framed.Start!=run.Start||framed.Phase!=run.Phase))FitRoute(run);
            framed=RoutePreview?run:null;
            if(ResumeBattle.HasValue)
            {
                var arena=ResumeBattle.Value;
                if(mode==3)Frame(arena.Focus.x,arena.Focus.y,arena.Zoom);
                ResumeBattle=null;
            }
            if(mode==1&&ResumeChart.HasValue)
            {
                var chart=ResumeChart.Value;
                Frame(chart.Focus.x,chart.Focus.y,chart.Zoom);
                ResumeChart=null;
            }
            wasLayout=Layout;wasDetail=Detail;
            bool rebuild=scene==1&&chartTerrain&&(w.MapVersion!=chartVersion||w.Number!=chartNumber||w.Season!=chartSeason);
            if(terrain!=scene||rebuild)
            {
                if(terrain==1)shore.SetActive(false);
                else Remove(shore);
                if(rebuild){Remove(chartTerrain);chartTerrain=null;}
                if(scene==1&&chartTerrain)
                {
                    shore=chartTerrain;
                    shore.SetActive(true);
                    SeaWaves.Configure(Landscape.ChartSeaRadius);
                }
                else
                {
                    shore=new Landscape(8).WarShore(paint,scene==1?Geography(w):null,scene);
                    shore.transform.SetParent(root,false);
                    shore.transform.position=Vector3.up*Altitude;
                    if(scene==1)
                    {
                        chartTerrain=shore;
                        chartVersion=w.MapVersion;chartNumber=w.Number;chartSeason=w.Season;
                    }
                }
                terrain=scene;
            }
            PositionCamera();
            // Only actual marching columns opt into audio on the world map.
            // The base display, route previews and scenery use Unit() too.
            columnAudio=mode==1&&c!=null?sound:null;
            if(sound!=null&&(mode==3||columnAudio!=null))
                sound.Listener=new StageView.BattleListener(cam,new Rect(0,0,1,1),false,Altitude);
            if(mode==3)battleProjection=new LodProjection(cam,false);
            wideBattle=mode==3&&pixels<85&&run?.Battle?.Actors.Count>=96;
            if(mode==0&&c!=null){Base(c);Grove(c.Buildings);}
            if((mode==2||mode==3)&&raid&&run!=null)Grove(run.Defenses);
            if(mode==1&&w!=null)Chart(c,w,run);
            if((mode==2||mode==3)&&run!=null)Action(run,mode==3?sound:null,lastTick);
            if(mode==4&&run!=null)Homecoming(run);
        }

        // A preview shares the built mesh and moves with the cursor until confirmed.
        public void Ghost(WarBuilding b)
        {
            Structure(-899,b.Kind,1,0,At(b.X+(WarData.Width(b)-1)*.5f,b.Y+(WarData.Height(b)-1)*.5f,.088f),b.Rotation*90);
        }

        public void End()
        {
            unused.Clear();
            foreach(var pair in pieces)
            {
                if(pair.Value.Frame==iteration)continue;
                Remove(pair.Value.T.gameObject);unused.Add(pair.Key);
            }
            foreach(int k in unused)pieces.Remove(k);
            pen.End();
        }

        public void AssaultRoute(List<Vector2> trail)
        {
            // Lift the projected line clear of structures along the view axis.
            Vector3 Spot(Vector2 p)=>At(p.x,p.y,.125f)-cam.transform.forward*5;
            for(int i=1;i<trail.Count;i++)
            {
                var a=Spot(trail[i-1]);var b=Spot(trail[i]);
                pen.Line(a,b,.167f,Hex(0x651629));
                pen.Line(a,b,.091f,Hex(0xff5944));
                if((i+(int)(elapsed*5))%4==0)pen.Line(a,b,.095f,Amber);
            }
            if(trail.Count>1)pen.Ring(Spot(trail[trail.Count-1]),.264f,.068f,Amber);
        }
        public void Grid(bool shown)
        {
            if(!shown)return;
            var light=Hex(0xe6fff9,.63f);
            for(int i=0;i<=24;i++)pen.Line(At(i-.5f,-.5f,.1f),At(i-.5f,19.5f,.1f),.023f,light);
            for(int i=0;i<=20;i++)pen.Line(At(-.5f,i-.5f,.1f),At(23.5f,i-.5f,.1f),.023f,light);
        }
        public void Highlight(int x,int y,int width,int height,Color tint,float radius=0)
        {
            var mid=At(x+(width-1)*.5f,y+(height-1)*.5f,.116f);
            if(radius>0)
            {
                pen.Ring(mid,radius,.072f,Hex(0x0dfaff),.265f);
                pen.Ring(mid,radius+.045f,.035f,Hex(0xc8ffff,.82f));
            }
            var low=tint;low.a=.24f;
            pen.Tile(mid,width,height,low);
            for(int i=-1;i<=1;i+=2)
            {
                var u=Vector3.right*(width*.5f);
                var v=Vector3.forward*(height*.5f);
                pen.Line(mid+u*i+v,mid+u*i-v,.054f,tint);
                pen.Line(mid+v*i+u,mid+v*i-u,.054f,tint);
                foreach(int j in new[]{-1,1})
                {
                    var p=mid+u*i+v*j;
                    pen.Glow(p,.253f,tint);
                    pen.Line(p,p-Vector3.right*i*.275f,.09f,Amber);
                    pen.Line(p,p-Vector3.forward*j*.275f,.09f,Amber);
                }
            }
        }
    }
}
