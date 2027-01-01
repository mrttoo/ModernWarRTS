using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class Hud
    {
        // Normalized icon space, with the same enamel, gold and ivory as the models.
        static Color Decoration(Skin skin,float x,float y)
        {
            if(skin==Skin.Finger)return Glove(x,y);
            if(skin==Skin.RightMouse||skin==Skin.LeftMouse)
            {
                float rim=.91f-Sqrt(x*x+Pow(Max(0,Abs(y)-.32f)*1.5f,2));
                if(rim<0)return Color.clear;
                if(rim<.13f||Abs(y-.1f)<.065f||y>0&&Abs(x)<.075f)return Navy;
                return y>.1f&&(x>0)==(skin==Skin.RightMouse)?Amber:White;
            }
            float u=Abs(x),v=Abs(y);
            if(skin==Skin.Book)
            {
                // Both leaves arch away from the spine. Draw the binding behind the pages.
                float page=y-.2f*Sin(u*3.25f);
                if(x>.29f&&x<.56f&&page<.55f&&page>-.02f-Abs(x-.425f))
                    return x<.42f?Hex(0xFF6753):Hex(0xCB3036);
                if(u>.98f||page<-.84f||page>(u>.83f?.43f:.60f))return Color.clear;
                if(u>.92f||page<-.78f||page>(u>.83f?.37f:.54f))return Navy;
                if(u>.83f||page<-.65f)return page<-.72f?Hex(0xC66B13):Amber;
                if(u<.035f||page<-.52f)return Hex(0xC89A54);
                if(x<-.18f&&x>-.69f&&Abs(page-.22f)<.22f&&Repeat(page,.18f)<.06f)return Hex(0x947B57);
                return Color.Lerp(Hex(0xECD19A),Hex(0xFFFFEF),Clamp01(.36f+u+page*.35f));
            }
            if(skin==Skin.Fade)return new Color(1,1,1,SmoothStep(1,0,(x+.35f)/1.35f));
            if(skin==Skin.Disc||skin==Skin.Halo)
            {
                float d=Sqrt(x*x+y*y);
                float a=skin==Skin.Halo?Min(d-.912f,1-d):1-d;
                return new Color(1,1,1,Clamp01(a*62));
            }
            if(skin==Skin.Check)
            {
                float dx=Abs(x+.29f);
                float line=y+.61f-dx;
                if(x<-.98f||x>.99f||Abs(line)>.217f||y>.77f||y>.38f-x*.05f&&x<-.29f)return Color.clear;
                return Color.white;
            }
            if(skin==Skin.Glint)
            {
                float r=Sqrt(x*x+y*y);
                float a=Max(0,1-r);
                return new Color(1,1,1,Clamp01(a*a+.94f*Clamp01(1-Abs(x*y)*30-r)));
            }
            if(skin==Skin.Prism)
            {
                float p=x+.26f*y;
                float f=Repeat(p*2.1f+.4f,1);
                float q=y*.5f+.5f;
                float shade=f<q*.6f?.44f:f<1-q*.48f?.08f:.86f;
                return new Color(1,1,1,shade*(.51f+.4f*u));
            }
            if(skin==Skin.Stripes)
                return Repeat(x*3.5f+y*.5f,1)<.5f?Color.white:Color.clear;
            if(skin==Skin.Rays)
            {
                float r=Sqrt(x*x+y*y);
                float ray=Repeat(Atan2(y,x)*3.82f,1);
                return new Color(1,1,1,Clamp01(1-r)*(ray<.52f?.99f:.26f));
            }
            if(skin==Skin.Banner)
            {
                return new Color(1,1,1,Clamp01((.999f-u-.065f*v)*512));
            }
            if(skin==Skin.Lock)
            {
                float r=Sqrt(x*x+Pow(Max(0,y-.34f),2));
                if(y>.06f&&r>.338f&&r<.53f)return Color.white;
                if(u>.69f||y>.15f||y<-.78f||u+Abs(y+.315f)>1.04f)return Color.clear;
                if(x*x+Pow(y+.255f,2)<.021f||u<.081f&&y<-.25f&&y>-.56f)return Color.clear;
                return Color.white;
            }
            if(skin==Skin.Wings)
            {
                float row=(.84f-y+.42f*u)*2.63f;
                int n=FloorToInt(row);
                if(n<1||n>3||u<.135f||u>1-(n-1)*.103f||row-n>.84f)return Color.clear;
                return row-n<.18f?Hex(0xFFFAB7):row-n>.67f?Hex(0xB9600C):
                    Color.Lerp(Hex(0xFF960C),Hex(0xFFEA67),u);
            }
            bool medal=skin==Skin.Medal;
            float edge=Max(u-.789f,Max(y-.96f+.33f*u,-y-.956f+.65f*u+u*u*.42f));
            if(medal)edge=Max(Max(u,v),Max((u*.866f+v*.5f),(v*.866f+u*.5f)))-.96f;
            if(edge>0)return Color.clear;
            if(edge>-.051f)return Hex(0x0A1B3B);
            if(edge>-.113f)return y>-.02f?Hex(0xFFF4A3):Hex(0xDD7916);
            if(edge>-.195f)return x>y?Hex(0xFFB21D):Hex(0xFFDA42);
            float dy=y-(medal?0:.055f);
            float radius=Sqrt(x*x+dy*dy);
            float slice=Repeat(Atan2(x,dy)+PI/5,PI*.4f)-PI/5;
            float h=medal?.674f:.548f;
            float tip=radius*(Cos(slice)+2.014f*Abs(Sin(slice)));
            if(tip<h)
            {
                if(tip>h*.905f)return Hex(0xFFF2A3);
                return slice>0?Hex(0xFFAC0E):Hex(0xFFEC5F);
            }
            return edge>-.242f?Hex(0x0F2C69):x>0?Hex(0x1545AC):Hex(0x327CF9);
        }
    }
}
