using UnityEngine;

namespace Coast
{
    // The unit material is shared with the game and is not owned by the map.
    internal sealed class FieldResources : MonoBehaviour
    {
        public Mesh Surface, Props;
        public Material Ground;
        public Texture2D Noise, Occlusion;
        public Texture2D Excavation;
        internal ForestTree[] Trees;

        sealed class LodSet
        {
            internal MeshFilter filter;
            internal Mesh near,mid,far;
            internal int level;
            internal bool props;
        }
        readonly System.Collections.Generic.List<LodSet> sets=new();

        internal void Register(MeshFilter filter,Mesh mid,Mesh far,bool props)
        {
            sets.Add(new LodSet{filter=filter,near=filter.sharedMesh,mid=mid,far=far,props=props});
        }

        internal void ApplyLod(LodProjection projection)
        {
            foreach(var set in sets)
            {
                // Landscape vertices are in world space. Ignore the offshore
                // backing sheet when estimating how close the camera is.
                var bounds=set.near.bounds;
                float padding=Mathf.Min(set.props?5:9,bounds.extents.magnitude*.7f);
                int level=projection.Level(bounds.center,set.props?.86f:1.15f,set.level,padding);
                if(level==set.level)continue;
                set.filter.sharedMesh=level==0?set.near:level==1?set.mid:set.far;
                set.level=level;
            }
        }

        void OnDestroy()
        {
            foreach(var set in sets)
            {
                Destroy(set.mid);
                Destroy(set.far);
            }
            Destroy(Surface);
            Destroy(Props);
            Destroy(Ground);
            Destroy(Noise);
            Destroy(Occlusion);
            Destroy(Excavation);
        }
    }
}
