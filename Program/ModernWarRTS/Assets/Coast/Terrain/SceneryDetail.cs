using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        // Two rings of hanging boughs break up the cone, preserving a clear centre
        // on occupied hexes. Local variation does not advance the terrain seed.
        void Boughs(Vector3 p,float radius,float h,float phase,int color,int count)
        {
            if(scenery.HasLod)
            {
                using var coarse=scenery.Include(Batch.Far);
                Tube(p,p+Up*h,radius,0,color,6,phase);
            }
            using var lod=scenery.Include(Batch.Near|Batch.Mid);
            float step=2*PI/count;
            var top=p+Up*h;
            for(int i=0;i<count;i++)
            {
                var d=Axis(phase-step*i);
                var l=Axis(phase-step*(i-.5f));
                var r=Axis(phase-step*(i+.5f));
                var tip=p+d*(radius*(1+.09f*Sin(i*3.62f+phase)))-Up*(.09f*h);
                var a=p+l*(radius*.7f)+Up*(.085f*h);
                var b=p+r*(radius*.7f)+Up*(.085f*h);
                var ridge=p+d*(.68f*radius)+Up*(.34f*h);
                var root=p-Up*(.11f*h);
                scenery.Tri(a,tip,ridge,Tint(color,.94f));
                scenery.Tri(tip,b,ridge,Tint(color,.81f));
                scenery.Tri(a,ridge,top,Tint(color,1.09f));
                scenery.Tri(ridge,b,top,Tint(color,.99f));
                scenery.Tri(tip,a,root,Tint(color,.56f));
                scenery.Tri(b,tip,root,Tint(color,.61f));
            }
        }
        void Fir(Vector3 p,float h,float width,int leaf,bool snow)
        {
            float phase=p.x*.83f+p.z*1.31f;
            Roots(p,h,0x563821);
            Bark(p,h,0x784B2F);
            Tube(p,p+Up*h*.54f,.068f*h,.038f*h,0x704632,7);
            for(int i=0;i<3;i++)
            {
                var q=p+Up*h*(.23f+.208f*i);
                float radius=width*(1-i*.17f);
                Boughs(q,radius,h*.397f,phase,i==0?0x154B3E:i==1?0x277455:leaf,7);
                PineSprays(q,radius,h*.397f,phase+.26f,i==0?0x155240:i==1?0x287C51:leaf,snow);
                if(snow)Boughs(q+Up*.061f*h,.92f*radius,.375f*h,phase,0xE9FCFF,7);
                phase+=.47f;
            }
        }

        void Roots(Vector3 p,float h,int color)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int i=0;i<5;i++)
            {
                var d=Axis(i*1.257f+p.x);
                var side=Vector3.Cross(d,Up)*.05f*h;
                var tip=p+d*.22f*h;
                var basePoint=p-Up*.014f;
                var topPoint=p+Up*.31f*h;
                scenery.Tri(basePoint+side,tip,topPoint,Tint(color,.85f));
                scenery.Tri(tip,basePoint-side,topPoint,Tint(color,1.08f));
            }
        }

        void RoofTools(Vector3 p,float size,int accent)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int i=-1;i<=1;i+=2)
            {
                Box(p+P(0,.403f*i,.091f)*size,1.04f*size,.125f*size,.04f*size,0xC5D5D9);
                Box(p+P(.494f*i,0,.091f)*size,.04f*size,.125f*size,.789f*size,0xB1C5CA);
            }
            var mast=p+P(-.322f,.195f,.257f)*size;
            Tube(mast,mast+Up*.241f*size,size*.021f,size*.012f,0x394766,6);
            Tube(mast+Up*.24f*size,mast+Up*.29f*size,size*.023f,size*.021f,0xFF7320,6);
            for(int i=0;i<3;i++)
                Box(p+P(.21f,.14f-i*.15f,.196f)*size,.176f*size,.014f*size,.056f*size,0x354662);
            Box(p+P(-.16f,-.094f,.128f)*size,.32f*size,.103f*size,.115f*size,accent);
        }
    }
}
