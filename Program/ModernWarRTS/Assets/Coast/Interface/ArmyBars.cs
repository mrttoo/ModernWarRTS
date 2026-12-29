using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Coast
{
    // One retained canvas element instead of two independently laid-out Images
    // per unit. The enclosing HUD still owns ordering, scale and lifetime.
    internal sealed class ArmyBars : Graphic
    {
        struct Bar
        {
            public Rect rect;
            public float fraction;
            public bool selected,enemy;
        }
        readonly List<Bar> bars=new(512);
        readonly List<(Rect rect,Color32 color)> dots=new();

        internal void BeginFrame()
        {
            bars.Clear();
            dots.Clear();
            SetVerticesDirty();
        }

        internal void Add(Rect rect,float fraction,bool enemy,bool selected)
        {
            bars.Add(new Bar{rect=rect,fraction=fraction,enemy=enemy,selected=selected});
        }

        internal void Dot(Rect rect,Color32 color)=>dots.Add((rect,color));

        static void Band(VertexHelper vh,float x,float y,float w,float h,Color32 top,Color32 bottom)
        {
            int n=vh.currentVertCount;
            vh.AddVert(new Vector3(x,-y),top,Vector2.zero);
            vh.AddVert(new Vector3(x+w,-y),top,Vector2.zero);
            vh.AddVert(new Vector3(x+w,-y-h),bottom,Vector2.zero);
            vh.AddVert(new Vector3(x,-y-h),bottom,Vector2.zero);
            vh.AddTriangle(n,n+1,n+2);
            vh.AddTriangle(n+2,n+3,n);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach(var (rect,color) in dots)
                Band(vh,rect.x,rect.y,rect.width,rect.height,color,color);
            Color32 dark=new(5,8,19,255);
            foreach(var bar in bars)
            {
                var r=bar.rect;
                if(bar.selected)Band(vh,r.x-1.5f,r.y-1.5f,r.width+3,r.height+3,Hud.Amber,Hud.Amber);
                Band(vh,r.x,r.y,r.width,r.height,dark,dark);
                float w=(r.width-4.2f)*Mathf.Clamp01(bar.fraction);
                if(w<=.25f)continue;
                Band(vh,r.x+2.1f,r.y+2.1f,w,r.height-4.2f,
                    bar.enemy?new Color32(255,133,126,255):new Color32(128,255,198,255),
                    bar.enemy?new Color32(252,57,62,255):new Color32(18,225,171,255));
            }
        }
    }
}
