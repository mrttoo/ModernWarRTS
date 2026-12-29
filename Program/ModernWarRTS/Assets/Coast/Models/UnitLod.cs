using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Tiers share the original animated pivots. Mesh data is built only once
        // per part, and never while crossing a distance threshold.
        sealed class MovingPart
        {
            public MeshFilter filter;
            public MeshRenderer renderer;
            public Mesh[] original, current;

            public void Apply(int tier)
            {
                var mesh=current[tier];
                renderer.enabled=mesh!=null;
                filter.sharedMesh=mesh;
            }
        }

        static readonly System.Collections.Generic.Dictionary<Mesh,Mesh[]> detailSets=new();
        static readonly System.Collections.Generic.Dictionary<(Mesh,int),Mesh[]> teamSets=new();
        static readonly System.Collections.Generic.Dictionary<(Mesh,int),Mesh> paintedMeshes=new();
        static readonly System.Collections.Generic.List<Mesh> detailMeshes=new();
        readonly System.Collections.Generic.List<MovingPart> parts;
        int detailTier;
        internal int DetailTier=>detailTier;

        static void ReleaseDetailMeshes()
        {
            foreach(var mesh in detailMeshes)
            {
                if(!mesh)continue;
                if(Application.isPlaying)Object.Destroy(mesh);
                else Object.DestroyImmediate(mesh);
            }
            detailMeshes.Clear();
            detailSets.Clear();
            fractures.Clear();
            teamSets.Clear();
            paintedMeshes.Clear();
        }

        void RegisterLods(Transform part,Mesh original,System.Action<ModelGeometry> draw)
        {
            if(!detailSets.TryGetValue(original,out var set))
            {
                set=new Mesh[]{original,null,null};
                for(int tier=1;tier<=2;tier++)
                {
                    var g=new ModelGeometry(kind,enemy,tier);
                    draw(g);
                    if(g.Empty)continue;
                    set[tier]=g.Build(GameText.T(original.name)+" LOD"+tier);
                    detailMeshes.Add(set[tier]);
                }
                detailSets.Add(original,set);
            }
            parts.Add(new MovingPart{filter=part.GetComponent<MeshFilter>(),renderer=part.GetComponent<MeshRenderer>(),
                original=set,current=set});
        }

        internal void SelectDetail(int tier)
        {
            if(parts==null||detailTier==tier)return;
            detailTier=tier;
            foreach(var part in parts)part.Apply(tier);
            if(wheels!=null)
                foreach(var wheel in wheels)wheel.GetComponent<MeshRenderer>().enabled=tier!=2;
        }

        // At map scale the track belt is built into the hull, and a rifleman's
        // lower legs and boots form one piece that still swings from the hip.
        void MapHull(ModelGeometry m,bool heavy)
        {
            m.Armor(0,.164f,0,.758f,.177f,.443f,paint,.057f,.029f,.0f,-.025f);
            m.Box(.236f,.265f,0,.113f,.051f,.163f,shade);
            m.Box(.299f,.275f,0,.024f,.037f,.129f,glass);
            m.Drum(0,.266f,0,.19f,.031f,shade,8);
            foreach(int sign in Signs)
            {
                float z=.188f*sign;
                m.Side(z,.171f,Rubber,(-.37f,.052f),(-.32f,.138f),(.32f,.138f),(.37f,.052f),(.29f,-.038f),(-.29f,-.038f));
                m.Armor(0,.189f,z,.763f,.116f,.157f,heavy?paint:trim,.035f,.006f);
                for(int i=-1;i<=1;i++)
                    m.Box(i*.228f,.184f,.271f*sign,.171f,.059f,.027f,heavy?shade:Steel);
                m.Box(-.169f,.249f,z,.077f,.017f,.154f,enemy?Scarlet:Gold);
                m.Box(.388f,.18f,z,.035f,.062f,.096f,glass);
            }
        }

        void MapSoldier(ModelGeometry m)
        {
            m.Box(0,.171f,0,.129f,.128f,.162f,shade);
            m.Box(-.096f,.185f,0,.093f,.156f,.15f,enemy?Steel:0xB88746);
            m.Box(.025f,.26f,0,.171f,.073f,.157f,Ink);
            m.Box(.088f,.276f,0,.067f,.043f,.163f,glass);
            m.Dome(.002f,.299f,0,.109f,.093f,.107f,level>=3?trim:paint,8,3);
            m.Drum(.002f,.305f,0,.113f,.028f,enemy?Scarlet:Porcelain,8);
        }
    }
}
