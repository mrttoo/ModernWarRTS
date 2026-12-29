using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        static Material capeMaterial;
        MeshRenderer[] capes;

        void FitCapes()
        {
            if(!capeMaterial)
            {
                capeMaterial=new Material(material){name="Commander capes"};
                capeMaterial.EnableKeyword("COAST_CAPE");
            }
            capes=new MeshRenderer[torsos.Length];
            for(int i=0;i<capes.Length;i++)
            {
                var mount=new Vector3(kind==Kind.Medic?-.169f:-.141f,.132f,0);
                var t=Part(torsos[i],"Commander cape",mount,m=>m.Cape(Crimson,Wine,Brass));
                var cape=capes[i]=t.GetComponent<MeshRenderer>();
                cape.sharedMaterial=capeMaterial;
                cape.localBounds=new Bounds(new Vector3(-.078f,-.093f,0),new Vector3(.35f,.29f,.53f));
            }
        }

        void BillowCapes(Vector3 direction,float gust)
        {
            // Keep the shoulders locked to the torso. Express the wind in each
            // soldier's frame so changing aim does not rotate the wind with it.
            for(int i=0;i<capes.Length;i++)
            {
                var local=torsos[i].InverseTransformDirection(direction);
                float strength=.82f+.12f*gust;
                flagProperties.SetVector(Flutter,new Vector4(phase+i*1.87f,drive,
                    local.z*strength,-local.x*strength));
                capes[i].SetPropertyBlock(flagProperties);
            }
        }
    }

    internal sealed partial class ModelGeometry
    {
        internal void Cape(int red,int wine,int gold)
        {
            // The hem and trim use the same vertices along each seam. Both
            // faces follow the same folds, including at lower detail levels.
            int across=Full?20:Far?6:10;
            int rows=Full?10:Far?3:6;
            Vector3 Point(int column,float s)
            {
                float side=column*2f/across-1;
                float wrap=.068f*Pow(Abs(side),4)*Max(0,1-4*s);
                float pleat=(.004f+.004f*s)*Cos(side*PI*5);
                return new Vector3(wrap+pleat,-.2f*s,side*(.087f+.034f*s));
            }
            void Band(float from,float to,bool trim)
            {
                for(int i=0;i<across;i++)
                {
                    var a=Point(i,from);var b=Point(i+1,from);
                    var c=Point(i+1,to);var d=Point(i,to);
                    int color=trim?gold:(i*5/across)%2==0?red:0xAC122D;
                    Face(a,b,c,Vector3.right,color,d);
                    Face(a,b,c,Vector3.left,trim?gold:wine,d);
                }
            }
            for(int j=0;j<rows;j++)Band(.83f*j/rows,.83f*(j+1)/rows,false);
            Band(.83f,.91f,true);
            Band(.91f,1,false);
        }
    }
}
