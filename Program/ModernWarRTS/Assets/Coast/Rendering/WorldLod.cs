using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    // The same projected size works for the orthographic map, narrow stage
    // camera and wide-angle pursuit camera. Use a dead band to prevent chatter.
    internal readonly struct LodProjection
    {
        readonly Vector3 eye,forward;
        readonly float pixels;
        readonly bool perspective;
        readonly bool full;

        internal LodProjection(Camera camera,bool forceFull)
        {
            var t=camera.transform;
            eye=t.position;
            forward=t.forward;
            perspective=!camera.orthographic;
            pixels=Max(1,camera.pixelHeight)*.5f/(perspective?Tan(.5f*camera.fieldOfView*Deg2Rad):camera.orthographicSize);
            full=forceFull;
        }

        internal int Level(Vector3 center,float diameter,int previous,float padding=0)
        {
            if(full)return 0;
            float depth=perspective?Max(.05f,Vector3.Dot(center-eye,forward)-padding):1;
            float projected=pixels*diameter/depth;
            if(projected>=(previous==0?116:138))return 0;
            if(projected>=(previous==2?54:45))return 1;
            return 2;
        }
    }

    sealed partial class StageView
    {
        LodProjection projection;
        bool fullDetail;
        FieldResources[] terrainParts=System.Array.Empty<FieldResources>();

        void PrepareLod()
        {
            projection=new LodProjection(cam,fullDetail);
            foreach(var part in terrainParts)part.ApplyLod(projection);
        }

        void SelectLod(Actor a,Vector3 position,float scale)
        {
            float size=a.kind switch
            {
                Kind.Boss=>3.18f,Kind.HQ=>1.83f,
                Kind.Frigate or Kind.Escort=>1.88f,Kind.Fighter or Kind.Heli=>1.31f,
                Kind.Infantry or Kind.Medic=>.56f,Kind.Drone=>.85f,_=>1.06f
            };
            a.model.SelectDetail(projection.Level(position,size*scale,a.model.DetailTier));
        }
    }
}
