using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Coast
{
    // A compact retained uGUI layer. Nodes stay allocated and are updated in drawing order.
    sealed partial class Hud : IDisposable
    {
        public enum Skin { Panel, Card, Active, Gold, Dark, Red, Bar, Rank, Shade, Life, Danger, Cobalt, Ivory, Tag, Price, Spotlight, Flat, Coin, Arrow, Shield, Pause, Play, Previous, Aim, Chevron, Skull, Advance, Spark, Shadow, Tab, Crest, Prism, Glint, Lock, Stripes, Medal, Wings, Rays, Banner, Disc, Halo, Check, Fade, Finger, RightMouse, LeftMouse, Book }
        public static readonly Color White=Hex(0xFCFAFF), Aqua=Hex(0x5CFBFF), Amber=Hex(0xFFDF37),
            Navy=Hex(0x102341), Grey=Hex(0xBDD2EA), Salmon=Hex(0xFF8379);
        public static Color Hex(int value,float alpha=1) => new Color32((byte)(value>>16),(byte)(value>>8),(byte)value,(byte)(alpha*255));
        readonly Canvas canvas;
        readonly Font font,display;
        readonly Dictionary<Skin,Sprite> sprites = new();
        readonly List<Node> nodes = new();
        readonly List<(Rect rect,Action action)> hits = new();
        int used;
        public float W,H,Scale;
        public Vector2 pointer;
        public bool down;
        public const float Side=450;
        public static Rect R(float x,float y,float w,float h)=>new Rect(x,y,w,h);

        sealed class Node
        {
            public GameObject go;
            public RectTransform rt;
            public UnityEngine.UI.Image img;
            public UnityEngine.UI.RawImage photo;
            public ArmyBars bars;
            public UnityEngine.UI.Text text;
            public string measuredLine;
            public int measuredSize;
            public float measuredWidth;
            public Outline weight;
            public int type;
            public Node(Transform parent, int type, Font font)
            {
                this.type=type;
                go=new GameObject(type==0?"Plate":type==1?"Label":type==3?"Army HP":type==4?"Guide Hand":"Portrait",typeof(RectTransform));
                rt=go.GetComponent<RectTransform>();
                rt.SetParent(parent,false);
                rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
                if (type==1)
                {
                    text=go.AddComponent<UnityEngine.UI.Text>();
                    text.font=font;
                    text.fontStyle=FontStyle.Bold;
                    text.supportRichText=false;
                    text.horizontalOverflow=HorizontalWrapMode.Wrap;
                    text.verticalOverflow=VerticalWrapMode.Truncate;
                    text.resizeTextForBestFit=true;
                    text.raycastTarget=false;
                    weight=go.AddComponent<Outline>();
                    weight.useGraphicAlpha=true;
                }
                else if(type==3)
                {
                    bars=go.AddComponent<ArmyBars>();
                    bars.raycastTarget=false;
                }
                else if (type==0||type==4)
                {
                    if(type==4)rt.pivot=new Vector2(.26f,.91f);
                    img=go.AddComponent<UnityEngine.UI.Image>();
                    img.raycastTarget=false;
                }
                else
                {
                    photo=go.AddComponent<UnityEngine.UI.RawImage>();
                    photo.raycastTarget=false;
                }
            }
        }

        public Hud()
        {
            var root=new GameObject("Stage HUD",typeof(RectTransform));
            canvas=root.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=50;
            var scaler=root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            font=Font.CreateDynamicFontFromOSFont(new []{"Malgun Gothic","맑은 고딕","Apple SD Gothic Neo","Noto Sans CJK KR","Noto Sans KR","Yu Gothic","Microsoft YaHei","Microsoft JhengHei","Arial"},32);
            display=Font.CreateDynamicFontFromOSFont(new []{"Impact","Arial Black","Arial"},112);
            Resize();
        }
        public void Resize()
        {
            Scale=Mathf.Min(Screen.width/1600f,Screen.height/900f);
            W=Screen.width/Scale; H=Screen.height/Scale;
        }
        public Vector2 ScreenPoint(Vector3 p)=>new Vector2(p.x/Scale,H-p.y/Scale);
        public Vector3 Pixel(Vector2 p)=>new Vector3(p.x*Scale,(H-p.y)*Scale,0);
        public void Begin() { used=0; hits.Clear(); }
        public void End()
        {
            for(int i=used;i<nodes.Count && nodes[i].go.activeSelf;i++) nodes[i].go.SetActive(false);
        }
        Node Use(Rect r,int type)
        {
            int n=used++;
            if(n>=nodes.Count||nodes[n].type!=type)
            {
                int i=n+1;
                while(i<nodes.Count && nodes[i].type!=type) ++i;
                Node item;
                if(i<nodes.Count){item=nodes[i]; nodes.RemoveAt(i);}
                else item=new Node(canvas.transform,type,font);
                nodes.Insert(n,item);
                item.rt.SetSiblingIndex(n);
            }
            Node node=nodes[n];
            if(!node.go.activeSelf)node.go.SetActive(true);
            var pos=new Vector2(r.x,-r.y);
            if(node.rt.anchoredPosition!=pos) node.rt.anchoredPosition=pos;
            if(node.rt.sizeDelta!=r.size)node.rt.sizeDelta=r.size;
            return node;
        }
        public void Panel(Rect r, Skin skin=Skin.Panel, Color? tint=null)
        {
            if(r.width<=0||r.height<=0)return;
            if((skin<=Skin.Red || skin==Skin.Rank||skin==Skin.Cobalt||skin==Skin.Ivory) && r.height>=35){
                float offset=skin==Skin.Gold?5:3;
                Panel(R(r.x-1,r.y+offset,r.width+2,r.height+1),Skin.Shade);
            }
            var i=Use(r,0).img;
            if(!sprites.TryGetValue(skin,out Sprite sprite)) sprites[skin]=sprite=Make(skin);
            i.sprite=sprite;
            i.type=skin<Skin.Flat?UnityEngine.UI.Image.Type.Sliced:UnityEngine.UI.Image.Type.Simple;
            i.color=tint??Color.white;
        }
        public void Fill(Rect r,Color c)=>Panel(r,Skin.Flat,c);
        public void Photo(Rect r,Texture rt, float alpha=1,Rect? uv=null)
        {
            if(!rt)return;
            var i=Use(r,2).photo;
            i.texture=rt;
            i.uvRect=uv??new Rect(0,0,1,1);
            i.color=new Color(1,1,1,alpha);
        }
        public void Label(Rect r,string line,int size=26,Color? color=null,TextAnchor align=TextAnchor.MiddleCenter,bool wrap=false,bool logo=false,bool localizedText=false)
        {
            if(string.IsNullOrEmpty(line))return;
            if(!localizedText)line=BunkoonSteam.Control(line);
            var node=Use(r,1);
            var t=node.text;
            var ink=color??White;
            var face=logo?display:font;
            if(t.font!=face)t.font=face;
            // Thicken large headings without blurring small Korean glyphs.
            float edge=size>=50?1.12f:size>=29?.62f:size>=23?.35f:0;
            if(node.weight.enabled!=(edge>0))node.weight.enabled=edge>0;
            if(edge>0){
                node.weight.effectColor=ink;
                node.weight.effectDistance=new Vector2(edge,edge);
            }
            t.alignment=align;
            t.fontSize=size;
            bool localized=GameText.Index!=0;
            t.resizeTextMinSize=Math.Min(localized?10:13,size);
            bool multiline=wrap||localized&&r.height>=size*2.2f;
            int max=size;
            // Unity can break a translated button in the middle of a word even with
            // nonbreaking spaces. Measure at the design size and fit it to one row.
            if(localizedText&&localized&&!multiline&&line.IndexOf('\n')<0)
            {
                if(node.measuredLine!=line||node.measuredSize!=size)
                {
                    var settings=t.GetGenerationSettings(Vector2.zero);
                    settings.resizeTextForBestFit=false;
                    settings.fontSize=size;
                    node.measuredWidth=t.cachedTextGeneratorForLayout.GetPreferredWidth(line,settings)/t.pixelsPerUnit;
                    node.measuredLine=line;
                    node.measuredSize=size;
                }
                if(node.measuredWidth>r.width-4)
                    max=Mathf.Clamp(Mathf.FloorToInt(size*(r.width-4)/node.measuredWidth),t.resizeTextMinSize,size);
            }
            t.resizeTextMaxSize=max;
            t.text=multiline?line:line.Replace(' ','\u00a0');
            t.color=ink;
        }
        public void Hit(Rect r, Action onClick)=>hits.Add((r,onClick));
        public Action At(Vector2 p)
        {
            for(int i=hits.Count-1;i>=0;i--) if(hits[i].rect.Contains(p))return hits[i].action;
            return null;
        }
        public void Block() { hits.Clear(); Hit(R(0,0,W,H),()=>{}); }
        // Custom button contents follow the raised/pressed face. Hit testing stays on the original rect.
        public Rect ButtonFace(Rect r,Action onClick,Skin skin)
        {
            bool hover=r.Contains(pointer);
            var hit=r;
            if(hover&&onClick!=null)r.y+=down?3:-2;
            Panel(r,skin,hover&&onClick!=null&&down?Hex(0xDCEAFF):Color.white);
            if(hover && onClick!=null && skin!=Skin.Gold)Fill(new Rect(r.x+10,r.yMax-5,r.width-20,2),Aqua);
            if(onClick!=null)Hit(hit,onClick);
            return r;
        }
        public void Button(Rect r,string line,Action onClick,Skin skin=Skin.Card,int size=24,Color? ink=null)
        {
            r=ButtonFace(r,onClick,skin);
            Label(R(r.x+6,r.y-1,r.width-12,r.height),line,size,ink??(skin==Skin.Gold||skin==Skin.Ivory?Navy:White));
        }
        public ArmyBars BeginArmyBars()
        {
            var bars=Use(R(0,0,W,H),3).bars;
            bars.BeginFrame();
            return bars;
        }
        public void Meter(Rect r,float amount,bool enemy=false)
        {
            Panel(r,Skin.Bar);
            float pad=r.height>18?3:2.1f;
            float w=Mathf.Clamp01(amount)*(r.width-pad*2);
            if(w>.25f)Panel(R(r.x+pad,r.y+pad,w,r.height-2*pad),enemy?Skin.Danger:Skin.Life);
        }

        // Nine-sliced facets retain the same rim width for tall panels and narrow keys.
        const int PlateBorder=23;
        static Color Metal(Skin skin,float a,float b,float v,float t,float cut)
        {
            if(skin==Skin.Spotlight)
            {
                // The transparent middle stretches while the soft rim stays the same width.
                float x=Mathf.Max(0,PlateBorder-a),y=Mathf.Max(0,PlateBorder-b);
                return Hex(0xFFFFFF,Mathf.SmoothStep(0,1,Mathf.Sqrt(x*x+y*y)/(PlateBorder-1)));
            }
            float d=Mathf.Min(Mathf.Min(a,b),(a+b-cut)*.707107f);
            if(skin==Skin.Shade)return Hex(0x030611,Mathf.Clamp01((d+1)*.27f)*.62f);
            if(skin==Skin.Bar)return Hex(0x050813,Mathf.Clamp01(d+.5f));
            if(skin==Skin.Life||skin==Skin.Danger){
                var line=skin==Skin.Life?Color.Lerp(Hex(0x12E1AB),Hex(0x79FFC1),t):
                    Color.Lerp(Hex(0xFC393E),Hex(0xFF7973),t);
                if(t>.53f)line=Color.Lerp(line,Color.white,.08f);
                line.a=Mathf.Clamp01(d+.5f);return line;
            }
            Color top=Hex(0x244575),bottom=Hex(0x0F2041),edge=Hex(0x5284C0);
            float bevel=5;
            switch(skin){
                case Skin.Card:top=Hex(0x305689);bottom=Hex(0x1A345D);edge=Hex(0x5279A5);bevel=4;break;
                case Skin.Dark:top=Hex(0x152E52);bottom=Hex(0x091930);edge=Hex(0x355478);bevel=3;break;
                case Skin.Active:top=Hex(0x18C7CE);bottom=Hex(0x047692);edge=Hex(0x73FFF3);break;
                case Skin.Gold:top=Hex(0xFFE863);bottom=Hex(0xFFAB09);edge=Hex(0xFFB51D);bevel=9;break;
                case Skin.Red:top=Hex(0xE44838);bottom=Hex(0x90243A);edge=Hex(0xFF7760);break;
                case Skin.Rank:top=Hex(0x774A1C);bottom=Hex(0x432114);edge=Hex(0xFFBA26);bevel=3;break;
                case Skin.Cobalt:top=Hex(0x337CF1);bottom=Hex(0x123B9C);edge=Hex(0x699EFF);bevel=6;break;
                case Skin.Ivory:top=Hex(0xFFFFF7);bottom=Hex(0xDDDFD8);edge=Hex(0xBCC8CB);bevel=5;break;
                case Skin.Tag:top=Hex(0x3266BB);bottom=Hex(0x1B3A76);edge=Hex(0x569DD6);bevel=2;break;
                case Skin.Price:top=Hex(0x193663);bottom=Hex(0x10234B);edge=Hex(0x42608B);bevel=2;break;
            }
            bool gold=skin==Skin.Gold;
            float light=b<a?(v>48?1:0):.47f;
            Color c=Color.Lerp(bottom,top,t);
            if(d<1.6f)c=gold?Hex(0x7C420B):Hex(0x06142D);
            else if(d<bevel+1){
                c=Color.Lerp(gold?Hex(0xD47102):edge*.54f,Color.Lerp(edge,Color.white,gold?.52f:.22f),light);
                if(a+b-cut<1.4143f*Mathf.Min(a,b))c=Color.Lerp(c,edge,.64f);
            }
            else if(d<bevel+2)c=Color.Lerp(edge,Color.white,.34f);
            else if(t>.52f)c=Color.Lerp(c,Color.white,gold?.115f:.036f);
            c.a=Mathf.Clamp01(d+.5f);
            return c;
        }

        static Color Coin(float p,float q)
        {
            var coin=Color.clear;
            for(int i=0;i<4;i++)
            {
                float x=p+(i<2?.23f:-.24f), y=q+.48f-.31f*i;
                if(Mathf.Abs(x)>.67f)continue;
                float arc=.335f*Mathf.Sqrt(1-x*x/.45f);
                if(y>arc||y< -arc-.26f)continue;
                coin=Color.Lerp(Hex(0xB45604),Hex(0xFFAD00),.45f+.5f*Mathf.Sin(x*9));
                if(y< -arc-.21f)coin=Hex(0x843805);
                else if(y>= -arc)coin=y< -arc+.075f||y>arc-.055f?Hex(0xFFFFAA):Hex(0xFFCF0B);
                else if(x<-.18f&&x>-.3f)coin=Hex(0xFFD338);
            }
            return coin;
        }

        static Color Emblem(Skin skin,float p,float q)
        {
            float m=Mathf.Abs(p),h=Mathf.Abs(q),rr=Mathf.Sqrt(p*p+q*q);
            if(skin>=Skin.Crest)return Decoration(skin,p,q);
            var c=Color.white;
            switch(skin)
            {
                case Skin.Shadow: c=Hex(0x000411,.84f*Mathf.Clamp01((1-rr)*3)); break;
                case Skin.Coin:return Coin(p,q);
                case Skin.Skull:
                    bool skull=p*p+(q-.12f)*(q-.12f)*1.2f<.78f || m<.53f&&q<.04f&&q>-.89f;
                    bool eye=(m-.4f)*(m-.4f)+Mathf.Pow((q-.38f*m+.26f)*1.26f,2)<.065f;
                    if(!skull||eye||(m<.14f&&q<-.23f-m&&q>-.44f)||(Mathf.Abs(m-.18f)<.056f&&q<-.61f))return Color.clear;
                    return Color.Lerp(Hex(0xFFD892),Hex(0xFFFBE9),q*.5f+.5f);
                case Skin.Shield:
                    float d=Mathf.Max(m-.78f,Mathf.Max(q-.89f+m*.32f,-q-.94f+m*.68f+m*m*.74f));
                    if(d>.1f)return Color.clear;
                    if(d>0)return Hex(0x042038);
                    if(d>-.14f)return Color.white;
                    return Color.Lerp(Hex(0x00BECF),Hex(0x2CFFFF),.5f+q*.38f-p*.23f);
                case Skin.Pause:c.a=h<.67f&&m>.14f&&m<.54f?1:0;break;
                case Skin.Play:
                case Skin.Previous:
                    float tip=skin==Skin.Play?p:-p;
                    c.a=Mathf.Clamp01(Mathf.Min(tip+.78f,.93f-tip-h*1.85f)*32f+.5f);
                    break;
                case Skin.Advance:c.a=m<.95f&&h<.79f-((p+.95f)%.95f)*.82f?1:0;break;
                case Skin.Arrow:
                    float local=p+.75f+h*.38f;
                    c.a=h<.67f&&local>0&&local<1.77f&&local%.59f<.282f?1:0;break;
                case Skin.Chevron:
                    float z=q+m*1.06f;
                    if(z<.02f||z>.94f||m>.92f)return Color.clear;
                    return z>.84f?Hex(0xFFFFD3):z<.18f?Hex(0xAB5A03):Color.Lerp(Hex(0xFFAE00),Hex(0xFFFF74),z);
                case Skin.Aim:c.a=rr<.15f||Mathf.Abs(rr-.72f)<.081f||Mathf.Min(m,h)<.076f&&rr>.43f?1:0;break;
                case Skin.Spark:c.a=Mathf.Clamp01(1-rr)*Mathf.Clamp01(2-7*m*h);break;
                case Skin.Tab:
                    float dash=p+q*.155f;
                    if(dash>.81f||h>.975f||p<-.99f)return Color.clear;
                    return dash>.777f||h>.88f?Hex(0xAFBCD3):Hex(0x101D35);
            }
            return c;
        }

        static Sprite Make(Skin skin)
        {
            bool plate=skin<Skin.Flat;
            bool small=skin==Skin.Bar||skin==Skin.Life||skin==Skin.Danger;
            int n=skin==Skin.Flat?2:small?16:skin>=Skin.Crest?192:96;
            // Banners can span most of the viewport. Keep their tapered edges sharp.
            int width=skin==Skin.Banner?1024:n;
            var tex=new Texture2D(width,n,TextureFormat.RGBA32,false){name="Coast UI "+skin,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[width*n];
            float cut=small?2:skin==Skin.Gold?17:skin==Skin.Panel?13:skin==Skin.Tag||skin==Skin.Price?7:10;
            for(int y=0;y<n;y++) for(int x=0;x<width;x++)
            {
                float u=x+.5f,v=y+.5f,t=v/n;
                pixels[y*width+x]=plate?Metal(skin,Mathf.Min(u,n-u),Mathf.Min(v,n-v),v,t,cut):
                    Emblem(skin,2*u/width-1,2*t-1);
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);
            float bdr=small?3:plate?PlateBorder:0;
            return Sprite.Create(tex,new Rect(0,0,width,n),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*bdr);
        }
        public void Dispose()
        {
            foreach(var s in sprites.Values)if(s){Object.Destroy(s.texture);Object.Destroy(s);}
            if(display&&display!=font)Object.Destroy(display);
            if(font)Object.Destroy(font);
            if(canvas)Object.Destroy(canvas.gameObject);
        }
    }
}
