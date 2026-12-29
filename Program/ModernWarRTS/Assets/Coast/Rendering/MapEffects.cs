using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class Signals
    {
        static readonly Vector3[] circle=BuildCircle();
        static Vector3[] BuildCircle()
        {
            var result=new Vector3[10];
            for(int i=0;i<result.Length;i++)result[i]=Rad(2*PI*i/result.Length);
            return result;
        }

        // Share the inner and outer vertices of a small team marker. It is
        // only a few pixels across when the full survival map is visible.
        internal void MapMarker(Vector3 p,float radius,Color32 team)
        {
            int start=points.Count;
            Color32 shade=new Color32(6,25,56,46);
            points.Add(p);colors.Add(shade);
            float inner=radius-.04f;
            int last=start+2*circle.Length-1;
            foreach(var d in circle)
            {
                int k=points.Count;
                points.Add(p+d*inner);colors.Add(team);
                points.Add(p+d*radius);colors.Add(team);
                triangles.Add(last);triangles.Add(k);triangles.Add(k+1);
                triangles.Add(last);triangles.Add(k+1);triangles.Add(last+1);
                last=k;
            }
            // The centre stays translucent without interpolating team color over it.
            int first=points.Count;
            last=first+circle.Length-1;
            foreach(var d in circle)
            {
                int k=points.Count;
                points.Add(p+d*inner);colors.Add(shade);
                triangles.Add(start);triangles.Add(last);triangles.Add(k);
                last=k;
            }
        }

        internal void MapFlash(Vector3 p,float r)
        {
            var x=right*r;
            var y=up*r;
            Quad(p-x,p+y,p+x,p-y,Hex(0xFF7114,.89f));
            Quad(p-x*.52f,p+y*.76f,p+x*.52f,p-y*.76f,Hex(0xFFF5A4));
        }

        internal void MapSmoke(Vector3 p,float r,Color tint)
        {
            var x=right*r;
            var y=up*r;
            var a=p-x+y*.37f;
            var b=p+x-y*.4f;
            Quad(a,p+y,p+x*.85f+y*.59f,b,tint);
            tint.r*=.73f;tint.g*=.73f;tint.b*=.73f;
            Quad(b,p-y,p-x*.76f-y*.61f,a,tint);
        }
    }

    sealed partial class StageView
    {
        // Retain the shot, impact time, surface type and destruction cue.
        // Drop sub-pixel sparks and the many individual smoke lobes at map scale.
        void MapImpact(Blast hit,float age)
        {
            if(hit.bullet){RifleImpact(hit,age,true);return;}
            if(hit.surface){SurfaceImpact(hit,age,true);return;}
            hit.Dimensions(1.7320508f,out float r,out float reach);
            var p=hit.p;
            bool light=r<.2f;
            float flash=1-age/(light?.16f:.31f);
            if(!light)
            {
                float life=age/(hit.kill?1.36f:1.04f);
                float spread=Min(1,life*5);
                var q=p+Vector3.up*(r*life*1.95f);
                float drift=r*spread*.54f;
                var tint=Hex(hit.sea?0xC5F4FF:0x52485A,Min(1,age*12)*(1-life)*.9f);
                pen.MapSmoke(q-Vector3.right*drift,r*spread*.88f,tint);
                tint=Color.Lerp(tint,hit.sea?Color.white:Color.gray,.46f);
                tint.a=spread*(1-life)*.88f;
                pen.MapSmoke(q+Vector3.right*drift+Vector3.up*(r*.42f),r*spread*.83f,tint);
                if(age<.44f&&!hit.air)
                {
                    var ground=new Vector3(p.x,hit.sea?-.105f:hit.groundY+.046f,p.z);
                    float wave=reach>0?Lerp(.53f*r,reach,1-Pow(1-age/.44f,3)):r*(.53f+age*3.7f);
                    pen.Ring(ground,wave,r*.14f,Hex(hit.sea?0x9DEFFF:0xFFCE52,.75f-age*1.7f),0,8);
                }
            }
            if(flash<=0)return;
            if(!light)Illuminate(p,r*2*flash*flash);
            pen.MapFlash(p,r*(1.52f*flash+.18f));
            if(light)return;
            var d=Radial(hit.seed)*r*(1-flash);
            for(int i=-1;i<=1;i+=2)
            {
                var q=p+d*(2*i)+Vector3.up*(r*flash*(1-flash)*5);
                pen.Line(q-d*(i*.6f),q,r*.105f,Hex(0xFFB234,flash),true);
            }
        }

        void MapTrail(Trail trail,float progress,float intensity)
        {
            var prev=trail.start;
            var color=Hex(0xFFBC45,intensity);
            for(int i=1;i<=5;i++)
            {
                var point=trail.At(progress*(i*.2f));
                pen.Line(prev,point,.068f,color,true);
                prev=point;
            }
        }
    }
}
