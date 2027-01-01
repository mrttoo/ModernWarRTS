using System;
using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    // Standalone renderer regression test. Launch with -batchmode -coastTest -lodTest.
    sealed partial class StageView
    {
        static long Triangles(Transform parent)
        {
            long total=0;
            foreach(var filter in parent.GetComponentsInChildren<MeshFilter>())
                if(filter.sharedMesh&&filter.GetComponent<MeshRenderer>().enabled)
                    total+=filter.sharedMesh.GetIndexCount(0)/3;
            return total;
        }

        static void CheckTank(UnitModel tank,int side)
        {
            var gun=tank.TurretPivot.Find("Cannon").GetComponent<MeshFilter>();
            var hull=tank.Body.Find("Suspension/Armored hull").GetComponent<MeshFilter>();
            var left=tank.Body.Find("Port tracks").GetComponent<MeshFilter>();
            var right=tank.Body.Find("Starboard tracks").GetComponent<MeshFilter>();
            for(int tier=0;tier<3;tier++)
            {
                tank.SelectDetail(tier);
                tank.Pose(0,1,65,false,.17f,.1f,0,7,1,100,0);
                var tip=gun.transform.InverseTransformPoint(tank.Muzzle);
                var bounds=gun.sharedMesh.bounds;
                if(Abs(tip.x-bounds.max.x)>.005f||bounds.size.x<.49f||
                   Abs(tip.y-bounds.center.y)>.012f||Abs(tip.z-bounds.center.z)>.012f||
                   Vector3.Dot(tank.Bore(0),gun.transform.right)<.999f)
                    throw new InvalidOperationException($"Tank barrel alignment {side}/{tier}");
                if(hull.sharedMesh.bounds.size.z<.51f||hull.sharedMesh.bounds.size.x<.76f)
                    throw new InvalidOperationException($"Tank hull {side}/{tier}");
                if(tier<2&&left.sharedMesh==right.sharedMesh)
                    throw new InvalidOperationException($"Tank track phases {side}/{tier}");
            }
        }

        internal void CheckModels()
        {
            for(var k=Kind.Infantry;k<Kind.Count;k++)
            {
                long high=0,middle=0,low=0;
                for(int side=0;side<=1;side++)
                {
                    var m=new UnitModel(k,side==1,1,paint,true);
                    long Count(int tier)
                    {
                        m.SelectDetail(tier);
                        m.Pose(.5f,.7f,22,false,.1f,0,0,0,1,.1f,.4f);
                        return Triangles(m.Root.transform);
                    }
                    long a=Count(0),b=Count(1),c=Count(2);
                    if(k==Kind.Tank)CheckTank(m,side);
                    if(k==Kind.Medic)
                    {
                        if(a>15000||m.Marchers!=1||b==c)
                            throw new InvalidOperationException($"Medic {side}: {a}/{b}/{c} triangles, {m.Marchers} members");
                        var waist=m.Body.Find("Medic/Waist");
                        for(int tier=0;tier<3;tier++)
                        {
                            m.SelectDetail(tier);
                            foreach(string part in new[]{"Helmet and vest","First aid kit"})
                            {
                                var mesh=waist.Find(part).GetComponent<MeshFilter>().sharedMesh;
                                if(!mesh||!Array.Exists(mesh.colors32,p=>p.r==0&&p.g==132&&p.b==94))
                                    throw new InvalidOperationException($"Missing medic marking on {part} {side}/{tier}");
                            }
                        }
                    }
                    if(k==Kind.Infantry)
                    {
                        if(a>15000||m.Marchers!=(side==0?3:1))
                            throw new InvalidOperationException($"Infantry squad {side}: {a} triangles, {m.Marchers} members");
                        for(int tier=0;tier<3;tier++)
                        {
                            m.SelectDetail(tier);
                            for(int member=0;member<m.Marchers;member++)
                            {
                                var tip=m.RifleTip(member);
                                var nearest=float.MaxValue;
                                foreach(var filter in m.Body.GetChild(member).GetComponentsInChildren<MeshFilter>())
                                {
                                    if(filter.name!="Carbine"||!filter.sharedMesh)continue;
                                    foreach(var v in filter.sharedMesh.vertices)
                                        nearest=Min(nearest,Vector3.Distance(tip,filter.transform.TransformPoint(v)));
                                }
                                if(nearest>.026f)throw new InvalidOperationException($"Rifle muzzle offset {side}/{tier}: {nearest}");
                            }
                        }
                    }
                    if(c==0||c>b||b>=a||Count(0)!=a)
                        throw new InvalidOperationException($"LOD {k}/{side} {a}/{b}/{c}");
                    high+=a;middle+=b;low+=c;
                    m.Root.SetActive(false);
                    UnityEngine.Object.Destroy(m.Root);
                }
                Debug.Log($"LOD_MODEL {k} sides=2 triangles={high}/{middle}/{low}");
            }
        }

        readonly Kind[] formation={Kind.Tank,Kind.Artillery,Kind.Infantry,Kind.Raider,Kind.AA,
            Kind.Mortar,Kind.Heavy,Kind.Hybrid,Kind.Destroyer,Kind.Rocket};

        internal void BenchmarkFrame(float size,bool force,float time)
        {
            cam.orthographic=true;
            cam.orthographicSize=size;
            var rotation=Quaternion.Euler(54,-8,0);
            var center=new Vector3(StageHex.MidX,0,-.65f);
            cam.transform.SetPositionAndRotation(center-rotation*Vector3.forward*32,rotation);
            fullDetail=force;
            PrepareLod();
            Shader.SetGlobalFloat("_CoastTime",time);
            for(int i=0;i<200;i++)
            {
                int x=i%20,y=i/20;
                bool red=x>=10;
                if(!actors.TryGetValue(i,out var actor))
                {
                    var k=formation[(x+y*3)%formation.Length];
                    actors[i]=actor=new Actor{kind=k,model=new UnitModel(k,red,1,paint,true)};
                    actor.T.SetParent(root,false);
                    actor.T.localScale=Vector3.one*.54f;
                }
                float t=time+i*.71f;
                var p=center+new Vector3((x-9.5f)*.85f+.11f*Sin(t),.06f,(y-4.5f)*.58f);
                actor.T.SetPositionAndRotation(p,Quaternion.Euler(0,red?173:7,0));
                SelectLod(actor,p,.54f);
                float age=Repeat(t,1.49f);
                actor.model.Pose(t,.85f,Sin(t)*23,false,time*.72f,0,0,0,1,age,UnitModel.Kick(age,.38f));
            }
        }

        internal long CountBenchmark(string label)
        {
            long units=0;
            foreach(var a in actors.Values)units+=Triangles(a.T);
            long terrain=Triangles(map.transform);
            Debug.Log($"LOD_GEOMETRY {label} actors={actors.Count} unit={units} map={terrain} total={units+terrain}");
            return units+terrain;
        }
    }

    public sealed partial class CoastGame
    {
        bool lodBenchmark;
        IEnumerator CheckLod(Camera camera)
        {
            Debug.Log("LOD_DEVICE "+SystemInfo.graphicsDeviceName);
            view.Enter(26);
            view.CheckModels();
            yield return null;
            float scale=camera.pixelHeight/900f;
            view.BenchmarkFrame(.95f*scale,false,0);
            long high=view.CountBenchmark("near");
            yield return Capture("lod-near");
            view.BenchmarkFrame(3.5f*scale,false,0);
            long mid=view.CountBenchmark("mid");
            yield return Capture("lod-mid");
            float overview=6.6f*scale;
            view.BenchmarkFrame(overview,false,0);
            long far=view.CountBenchmark("far");
            yield return Capture("lod-auto");
            view.BenchmarkFrame(overview,true,0);
            if(view.CountBenchmark("fixed")!=high||far>=mid||mid>=high)
                throw new InvalidOperationException("LOD transitions");
            yield return Capture("lod-full");

            // Explicit render once per frame. Exclude warm-up, counts and readback.
            camera.enabled=false;
            const int samples=60;
            var data=new[]{new double[2*samples],new double[2*samples]};
            for(int pass=0;pass<4;pass++)
            {
                int mode=pass==0||pass==3?0:1;
                for(int i=-24;i<samples;i++)
                {
                    double start=Time.realtimeSinceStartupAsDouble;
                    view.BenchmarkFrame(overview,mode==0,(i+24)/60f);
                    camera.Render();
                    yield return null;
                    if(i>=0)data[mode][pass/2*samples+i]=(Time.realtimeSinceStartupAsDouble-start)*1000;
                }
            }
            foreach(var values in data)
            {
                Array.Sort(values);
                string label=values==data[0]?"fixed":"auto";
                Debug.Log($"LOD_TIMING {label} n={values.Length} median_ms={values[samples]:F3} p95_ms={values[113]:F3}");
            }
        }
    }
}
