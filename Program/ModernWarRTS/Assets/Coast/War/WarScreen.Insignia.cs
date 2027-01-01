using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{
    sealed partial class WarScreen
    {
        enum Glyph { Eagle,Time,Gear,Port,Jet,Flag,Army,Fort,Energy,Route,Heart,Helmet }
        readonly Dictionary<Glyph,Texture2D> insignia=new();
        void Icon(Glyph design,Rect box)
        {
            if(!insignia.TryGetValue(design,out var sprite))
            {
                const int size=160;
                sprite=new Texture2D(size,size,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                var pixels=new Color32[size*size];
                for(int j=0;j<size;j++)for(int i=0;i<size;i++)
                    pixels[j*size+i]=PaintGlyph(design,(i+.5f)*2/size-1,(j+.5f)*2/size-1);
                sprite.SetPixels32(pixels);sprite.Apply(true,true);
                insignia.Add(design,sprite);
            }
            ui.Photo(box,sprite);
        }

        // Normalised coordinates with the origin at the centre of each die-cut badge.
        static Color PaintGlyph(Glyph design,float x,float y)
        {
            float a=Mathf.Abs(x),b=Mathf.Abs(y),r=x*x+y*y;
            bool Disc(float px,float py,float radius)=>(x-px)*(x-px)+(y-py)*(y-py)<=radius*radius;
            bool Box(float px,float py,float w,float h)=>Mathf.Abs(x-px)<=w&&Mathf.Abs(y-py)<=h;
            bool Line(float x1,float y1,float x2,float y2,float half)
            {
                float u=x2-x1,v=y2-y1;
                float t=Mathf.Clamp01(((x-x1)*u+(y-y1)*v)/(u*u+v*v));
                return Disc(x1+t*u,y1+t*v,half);
            }
            var silver=Color.Lerp(Hex(0x9FC9FB),Color.white,Mathf.Clamp01(.8f+y*.73f));
            var c=Color.clear;
            switch(design)
            {
                case Glyph.Eagle:
                    float edge=Mathf.Max(a,y+.24f*a,-y+.58f*a+.59f*a*a);
                    if(edge>.956f)return c;
                    c=edge>.909f?Hex(0x040B26):edge>.827f?silver:edge>.777f?Hex(0x052257):
                        Color.Lerp(Hex(0x041543),Hex(0x1955B7),.58f+y*.66f-x*.24f);
                    if(edge<.7f)
                    {
                        if(Line(-.56f,.23f,-.13f,.36f,.046f)||Line(-.5f,.095f,.09f,.25f,.062f)||
                           Line(-.34f,-.064f,.063f,.122f,.065f)||Line(-.263f,-.26f,.05f,.074f,.077f)||
                           Line(-.079f,.305f,.269f,.234f,.109f)||Line(.24f,.242f,.49f,.082f,.071f)||
                           Line(-.027f,.14f,.316f,.147f,.079f))c=Color.white;
                        if(Line(.132f,.277f,.223f,.255f,.032f))c=Deep;
                    }
                    break;
                case Glyph.Time:
                    if(r<.594f&&r>.372f||Box(0,.81f,.19f,.076f)||Box(0,.67f,.079f,.12f)||
                       Line(.51f,.42f,.65f,.55f,.081f)||Line(0,0,0,.42f,.055f)||Line(0,0,.264f,-.103f,.06f))c=silver;
                    break;
                case Glyph.Gear:
                    if(r>.065f&&(r<.436f||r<.752f&&Mathf.Cos(8*Mathf.Atan2(x,y))>.15f))c=silver;
                    break;
                case Glyph.Port:
                    if(Disc(0,.56f,.264f)&&!Disc(0,.56f,.124f)||Box(0,-.194f,.08f,.52f)||
                        Box(0,.119f,.505f,.076f)||Mathf.Abs(y+.703f-a*a*.95f)<.089f&&a<.742f||
                        a>.48f&&a<.782f&&y<-.02f&&y>-.363f&&y<.91f*(a-.74f))c=silver;
                    break;
                case Glyph.Jet:
                    if(a<.133f&&b<.755f||a<.85f&&y<.36f-.622f*a&&y>.053f-.457f*a||
                        a<.354f&&y<-.36f-.62f*a&&y>-.64f-.28f*a||Disc(0,.755f,.129f))c=silver;
                    break;
                case Glyph.Flag:
                    if(Line(-.498f,-.795f,-.498f,.78f,.076f)||x>-.47f&&x<.79f&&Mathf.Abs(y-.32f-.11f*Mathf.Sin(5*x+3))<.39f)c=silver;
                    break;
                case Glyph.Army:
                    if(Disc(0,.409f,.31f)||Disc(.59f,.289f,.227f)||Disc(-.59f,.289f,.227f)||
                        b<.584f&&y<-.026f&&(a<.395f-.48f*y||a>.524f&&a<.84f-.2f*y))c=silver;
                    break;
                case Glyph.Fort:
                    if(y<.739f-.85f*a&&y>.44f-.85f*a&&a<.95f||a<.686f&&a>.491f&&y>-.695f&&y<.31f-.7f*a||Box(0,-.345f,.287f,.26f))c=silver;
                    break;
                case Glyph.Energy:
                    if(y<=.89f&&y>=-.92f&&x>-.559f+.77f*y&&x<.55f+.73f*y&&
                       (y>-.11f&&x<.427f*y+.033f||y<.18f&&x>.438f*y-.061f))c=Amber;
                    break;
                case Glyph.Route:
                    if(Disc(-.59f,-.48f,.246f)&&!Disc(-.59f,-.48f,.10f)||Disc(.56f,.44f,.265f)&&!Disc(.56f,.44f,.107f)||
                       Line(-.381f,-.39f,.34f,.302f,.062f))c=silver;
                    break;
                case Glyph.Heart:
                    if(Box(0,0,.204f,.733f)||Box(0,0,.731f,.208f))c=Mint;
                    break;
                case Glyph.Helmet:
                    if(a<.808f&&y>-.186f&&y<.672f-a*a*1.03f||Box(0,-.21f,.92f,.091f)||Box(.29f,-.44f,.253f,.096f))c=silver;
                    break;
            }
            return c;
        }
        void Info(Rect box,Glyph symbol,string title,string number,Color? accent=null)
        {
            Plate(box);
            float h=box.height;
            Icon(symbol,R(box.x+12,box.y+6,h-12,h-12));
            Text(R(box.x+h+10,box.y,box.width*.38f,h),title,25,White,true);
            ui.Label(R(box.x+box.width*.46f,box.y,box.width*.54f-21,h),WarText.Display(number),28,accent??White,TextAnchor.MiddleRight,localizedText:true);
        }
        void Crest(Rect box,int number)
        {
            if(number==0)Icon(Glyph.Eagle,box);
            else ui.Panel(box,Marks[number],White);
        }
    }
}
