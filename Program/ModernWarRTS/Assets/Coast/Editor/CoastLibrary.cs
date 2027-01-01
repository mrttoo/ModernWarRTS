using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Coast;
using Object = UnityEngine.Object;

public static class CoastLibrary
{
    const int Layer=29;
    static Material paint;
    static Camera camera;
    static string folder;
    static int files;
    static readonly string[] names={
        "Infantry","Tank","Howitzer","AntiAir","RedInfantry","RedTank",
        "Frigate","Patrol","Fighter","Gunship","RedGunship",
        "HQ","Fortress","House","Crane","Meadow","River","Beach","Pier",
        "Palm","Pine","Crate","Container","Sign","Fence","Rock","Bridge",
        "Rocket","Hybrid","Heavy","Mortar","Destroyer","Raider","Escort","Drone","IceFortress","StormFortress",
        "City","Canopy","FrostPine","Mesa"
    };
    static readonly Kind[] types={
        Kind.Infantry,Kind.Tank,Kind.Artillery,Kind.AA,Kind.Infantry,Kind.Tank,
        Kind.Frigate,Kind.Boat,Kind.Fighter,Kind.Heli,Kind.Heli,Kind.HQ,Kind.Boss,
        Kind.Rocket,Kind.Hybrid,Kind.Heavy,Kind.Mortar,Kind.Destroyer,Kind.Raider,Kind.Escort,Kind.Drone,Kind.Boss,Kind.Boss
    };

    [MenuItem("Coast/Export Polyart GLB")]
    public static void Export()
    {
        string[] args=Environment.GetCommandLineArgs();
        int opt=Array.IndexOf(args,"-artOut");
        folder=opt>=0?args[opt+1]:Path.GetFullPath("../../Art/Models");
        if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before exporting.");
        Directory.CreateDirectory(folder);
        var stage=new GameObject("Coast catalogue"){hideFlags=HideFlags.HideAndDontSave};
        paint=new Material(Resources.Load<Shader>("CoastPaint"));
        camera=stage.AddComponent<Camera>();
        camera.enabled=false;camera.cullingMask=1<<Layer;camera.orthographic=true;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.909f,.885f,.867f);
        camera.nearClipPlane=.05f;camera.farClipPlane=60;
        camera.allowHDR=false;
        var key=new GameObject("Softbox").AddComponent<Light>();
        key.transform.parent=stage.transform;
        key.type=LightType.Directional;key.cullingMask=1<<Layer;
        key.transform.rotation=Quaternion.LookRotation(new Vector3(-.41f,-.94f,.42f));
        files=0;
        try{
            Sheet("01-Ground",0,6);
            Sheet("02-Sea-Air",6,5);
            Sheet("03-Structures",11,4);
            Sheet("04-Terrain",15,4);
            Sheet("05-Props",19,8);
            Sheet("06-Armor",27,6);
            Sheet("07-Fleet",33,4);
            Sheet("08-Biomes",37,4);
            foreach(bool enemy in new[]{false,true})
            {
                var medic=new UnitModel(Kind.Medic,enemy,1,paint);
                try
                {
                    medic.PosePortrait();
                    new CoastGlb().Save(medic.Root,Path.Combine(folder,enemy?"RedMedic.glb":"Medic.glb"));
                    ++files;
                }
                finally{Object.DestroyImmediate(medic.Root);}
            }
            CheckBudgets();
            Debug.Log("COAST_LIBRARY_OK "+files);
        }
        finally{
            UnitModel.ReleaseMeshes();
            Object.DestroyImmediate(paint);
            Object.DestroyImmediate(stage);
        }
    }
    // Count occurrences, not unique meshes. Tracks, squad members and turret
    // batteries all reuse meshes but are drawn once per active transform.
    static void CheckBudgets()
    {
        const long limit=15000;
        long peak=0;
        int variants=0;
        for(Kind kind=0;kind<Kind.Count;kind++)
        {
            long largest=0;
            for(int side=0;side<2;side++)
            for(int level=1;level<=4;level++)
            {
                var unit=new UnitModel(kind,side==1,level,paint);
                try
                {
                    unit.Animate(0,0,0,0,true);
                    long count=0;
                    foreach(var filter in unit.Root.GetComponentsInChildren<MeshFilter>())
                    {
                        Mesh mesh=filter.sharedMesh;
                        for(int i=0;i<mesh.subMeshCount;i++)count+=mesh.GetIndexCount(i)/3;
                    }
                    if(count>limit)Debug.LogError($"COAST_OVER_BUDGET {kind} side={side} level={level} tris={count}");
                    largest=Math.Max(largest,count);
                    variants++;
                }
                finally{Object.DestroyImmediate(unit.Root);}
            }
            peak=Math.Max(peak,largest);
            Debug.Log($"COAST_UNIT_PEAK {kind} {largest}");
        }
        if(peak>limit)throw new InvalidOperationException($"Unit budget exceeded. Maximum is {peak} triangles.");
        Debug.Log($"COAST_BUDGET_PASS variants={variants} peak={peak} limit={limit}");
    }

    static void Sheet(string name,int first,int count)
    {
        int w=count==8?2400:1920,h=1200;
        var sheet=new Texture2D(w,h,TextureFormat.RGB24,false);
        int half=count/2;
        for(int j=0;j<count;j++)
        {
            int id=first+j;
            var root=Create(id);
            try{
                root.name=names[id];
                new CoastGlb().Save(root,Path.Combine(folder,names[id]+".glb"));
                ++files;
                int cols=j<half?half:count-half;
                int row=j<half?1:0;
                int col=j<half?j:j-half;
                Preview(root,id,sheet,w/cols,h/2,col*w/cols,row*h/2);
            }
            finally{
                if(IsScenery(id))Object.DestroyImmediate(root.GetComponentInChildren<MeshFilter>().sharedMesh);
                Object.DestroyImmediate(root);
            }
        }
        File.WriteAllBytes(Path.Combine(folder,name+".png"),sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
    }
    static bool IsScenery(int id)=>id is >=13 and <27 or >=37;
    static GameObject Create(int id)
    {
        if(IsScenery(id))return SceneryKit.Create(names[id],paint);
        var type=types[id>=27?id-14:id];
        var u=new UnitModel(type,id is 4 or 5 or 7 or 10 or 12 or 29 or 30 or 32 or 34 or 35 or 36,id==35?2:id==36?3:1,paint);
        u.Animate(.16f,0,0,0,id==2||id==3);
        if(id==0)
        {
            // Single model for placement tools. The game groups three of these.
            for(int i=u.Body.childCount-1;i>0;i--)Object.DestroyImmediate(u.Body.GetChild(i).gameObject);
            u.Body.GetChild(0).localPosition=Vector3.zero;
        }
        return u.Root;
    }
    static void Preview(GameObject root,int id,Texture2D sheet,int w,int h,int x,int y)
    {
        float pitch=id>=27?25:id>=15?29:id==8?36:id>=6&&id<=10?21:14;
        float angle=id switch{6=>152,7=>136,8=>132,9=>135,10=>135,11=>67,12=>107,13=>-27,14=>23,15=>-30,16=>-23,17=>-38,18=>29,>=19=>22,_=>34};
        root.transform.rotation=Quaternion.Euler(0,angle,0);
        var view=Quaternion.Euler(pitch,0,0);
        Bounds b=default;
        bool first=true;
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
        {
            filter.gameObject.layer=Layer;
            var matrix=Matrix4x4.Rotate(Quaternion.Inverse(view))*filter.transform.localToWorldMatrix;
            foreach(var p in filter.sharedMesh.vertices)
            {
                Vector3 q=matrix.MultiplyPoint3x4(p);
                if(first){b=new Bounds(q,Vector3.zero);first=false;}
                else b.Encapsulate(q);
            }
        }
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
        var old=RenderTexture.active;
        try{
            camera.targetTexture=rt;
            camera.aspect=w/(float)h;
            camera.orthographicSize=Mathf.Max(b.extents.y,b.extents.x/camera.aspect)*1.12f;
            camera.transform.SetPositionAndRotation(view*(b.center-Vector3.forward*18),view);
            camera.Render();
            RenderTexture.active=rt;
            sheet.ReadPixels(new Rect(0,0,w,h),x,y,false);
        }
        finally{camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);}
    }
}
