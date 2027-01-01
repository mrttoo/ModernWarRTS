using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static Coast.Hud;
using static Coast.WarData;

namespace Coast
{

    public sealed partial class CoastGame
    {
        WarScreen war;
        void OpenWar()
        {
            CancelGesture();toast=null;
            war=new WarScreen(ui,view.WarCamera(true),sound,OpenWarOnline,()=>{
                war.Dispose();war=null;view.WarCamera(false);OpenFront(Front.Title);
            });
            war.ShowFirstGuide();
        }
    }

    sealed partial class StageView
    {
        internal Camera WarCamera(bool open)
        {
            if(open){ClearActors();pen.End();}
            if(map)map.SetActive(!open);
            return cam;
        }
    }

    sealed partial class Hud
    {
        // Cut corners, a silver bevel and a thin inner highlight for command panels.
        internal void WarPlate(Rect r,Sprite frame)
        {
            var image=Use(r,0).img;
            image.sprite=frame;image.color=Color.white;image.type=UnityEngine.UI.Image.Type.Sliced;
        }

        internal bool WarControlOverlaps(Rect area)
        {
            foreach(var hit in hits)if(area.Overlaps(hit.rect))return true;
            return false;
        }
    }

    sealed partial class WarScreen : IDisposable
    {
        readonly Hud ui;
        readonly StageAudio sound;
        readonly Func<WarOnline> connect;
        readonly Action exit;
        readonly WarView view;
        const int CompactPanel=6;
        readonly Sprite[] styles=new Sprite[CompactPanel+2];
        readonly WarFront demo=WarFront.Create(1);
        internal WarOnline game;
        WarFront W=>game?.Front;
        WarCompany C=>game?.Company;
        internal int column;
        bool chartOnly,baseOnly;
        WarRun Run=>baseOnly?null:C?.RunAt(column);
        WarSeat Me=>W.Seats[C.Seat];
        WarGuild Guild=>W.Guild(C.Seat);
        long Now=>W?.Now??0;
        float X=>ui.W-425;
        bool DefenseEdit=>current==0&&tab==Tab.Build&&move==0&&(kind>=11||kind==9);
        float InteractiveWidth=>DefenseEdit||current==3?ui.W:X;
        enum Tab { Home, Build, Detail, Queue, Army, Guard, Map, Dispatch, Intel, Guild, Board, Players, Ranks, Logs, Captains, Team, Scout }
        Tab tab;
        int selected,kind=-1,turn,move,page,mission,site=-1,target=-1,person=-1,emblem,editing,nation=-1;
        int current=-1,oldPhase=-1,oldSeat=-1,lastTick;
        int picked=-1,dragUnit=-1;
        readonly List<int> squad=new();
        readonly List<int> via=new();
        bool addingStop;
        WarRun formation,preview;
        WarRun playback;
        WarRecord recording;
        float replayTime;
        bool live;
        readonly Stack<WarRun> undo=new();
        WarBuilding ghost;
        Action button,confirm;
        bool down,safe,automatic,half,pressed,dragging,modal;
        bool OnMap=>tab==Tab.Map||tab==Tab.Dispatch||tab==Tab.Intel||tab==Tab.Players||tab==Tab.Scout;
        Vector2 press,last;
        string note,question,title=WarText.Display("청람 용병단"),guildName=WarText.Display("푸른 파도"),code="";
        float noteUntil;
        Keyboard keyboard;
        static readonly Color Mint=Hex(0x61FFCB),Steel=Hex(0xBDDCF9),Deep=Hex(0x07152D);
        static Color Flag(int n)=>n==0?Hex(0x68CBFF):n==1?Hex(0xFF7564):n==2?Mint:Amber;
        static readonly string[] Areas={"해안 정착","군도 진출","합동 작전","수도 결전"};

        public WarScreen(Hud hud,Camera cam,StageAudio audio,Func<WarOnline> enter,Action leave,string spectateKey=null)
        {
            ui=hud;view=new WarView(cam);sound=audio;connect=enter;exit=leave;
            autoSpectateKey=spectateKey??BunkoonSteam.Key("CoastWarAutoSpectate");
            LoadAutoSpectate();
            for(int i=0;i<CompactPanel;i++)styles[i]=Border(i);
            // Smaller bevels leave space for two lines in the map's compact switches.
            styles[CompactPanel]=Border(0,180);
            styles[CompactPanel+1]=Border(1,180);
            BindKeyboard();
        }
        void BindKeyboard()
        {
            if(Keyboard.current==keyboard)return;
            if(keyboard!=null)keyboard.onTextInput-=Type;
            keyboard=Keyboard.current;if(keyboard!=null)keyboard.onTextInput+=Type;
        }
        void Type(char ch)
        {
            if(editing==0||char.IsControl(ch)||char.IsSurrogate(ch)||ch=='<'||ch=='>')return;
            if(editing==3){if(char.IsDigit(ch)&&code.Length<6)code+=ch;return;}
            if(editing==1&&title.Length<14)title+=ch;
            if(editing==2&&guildName.Length<14)guildName+=ch;
        }
        public void Save()=>game?.Save();
        public void Dispose()
        {
            if(keyboard!=null)keyboard.onTextInput-=Type;
            view.Dispose();game?.Dispose();
            if(chartImage)UnityEngine.Object.Destroy(chartImage);
            foreach(var map in tacticalMaps)if(map)UnityEngine.Object.Destroy(map);
            foreach(var icon in insignia.Values)UnityEngine.Object.Destroy(icon);
            foreach(var style in styles){UnityEngine.Object.Destroy(style.texture);UnityEngine.Object.Destroy(style);}
        }

        static Sprite Border(int id,float pixelsPerUnit=100)
        {
            const int n=80;
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            bool gold=id==2,lit=id==1;
            Color edge=gold?Hex(0xFFF4A5):lit?Hex(0x72FFFF):id==3?Hex(0xFFECE3):Hex(0xDEE9FF);
            Color top=gold?Hex(0xFFEA47):lit?Hex(0x064568):id==3?Hex(0xC91A22):id==4?Hex(0x07142D):id==5?Hex(0x164C9D):Hex(0x112448);
            Color bottom=gold?Hex(0xFFBE00):lit?Hex(0x04122E):id==3?Hex(0x77051A):Hex(0x020A21);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                int a=Math.Min(x,n-1-x),b=Math.Min(y,n-1-y);
                float d=Mathf.Min(a,b,(a+b-(gold?22:17))*.7071f),f=y/(n-1f);
                Color col=Color.Lerp(bottom,top,f);
                if(id==4)col.a=.974f;
                if(lit)col=Color.Lerp(col,Hex(0x02E7FF),.63f*Mathf.Exp(-.163f*Mathf.Max(0,d-5)));
                if(d<9)col=Color.Lerp(col,edge,(gold?.67f:.24f)*Mathf.Clamp01((9-d)/5)*f);
                if(d<6)col=gold?Color.Lerp(Hex(0xBC6800),edge,f):lit?Hex(0x04b2dc):Hex(0x283d61);
                if(d<4.5f)col=Color.Lerp(edge,White,f*.53f);
                if(d<1.7f)col=Hex(0x020518);
                if(d<0)col.a=Mathf.Clamp01(d+1);
                texture.SetPixel(x,y,col);
            }
            texture.Apply();
            return Sprite.Create(texture,new Rect(0,0,n,n),Vector2.one*.5f,pixelsPerUnit,0,SpriteMeshType.FullRect,new Vector4(27,27,27,27));
        }
        void Plate(Rect r,int i=0)=>ui.WarPlate(r,styles[i]);
        void Text(Rect r,string s,int size=21,Color? col=null,bool left=false,bool wrap=false)=>
            ui.Label(r,WarText.Display(s),size,col??White,left?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter,wrap,localizedText:true);
        void Btn(Rect r,string s,Action click,int style=0,int size=22,Color? ink=null)
        {
            bool over=click!=null&&r.Contains(ui.pointer);
            if(click!=null)ui.Hit(r,click);
            if(over)r.y+=down?2:-2;
            if(style==2)ui.Fill(R(r.x+19,r.yMax-2,r.width-38,5),Hex(0x903D00,.9f));
            Plate(r,over&&style==0?1:style);
            Text(R(r.x+6,r.y,r.width-12,r.height-2),s,size,ink??(style==2?Hex(0x060C23):click==null?Grey:White));
        }
        void Tell(string msg){note=msg;noteUntil=Time.unscaledTime+3.2f;}
        void Ask(string q,Action yes){question=q;confirm=yes;editing=0;}
        void Change(Tab next)
        {
            PinMarch(MarchPin.None);
            if(baseOnly&&OnField(next)&&C!=null)
            {
                baseOnly=false;
                if(C.RunAt(column)!=null){SelectColumn(column,true);return;}
            }
            EndReliefTracking(false);
            if(npcBattle!=null)LeaveNpcBattle(false);
            StopObserving(false);
            if(next!=Tab.Map)addingStop=false;
            if(next!=Tab.Dispatch&&next!=Tab.Map||!OnMap){via.Clear();preview=null;}
            tab=next;page=0;move=turn=0;kind=-1;editing=0;ghost=null;
            attackRoutes=null;
        }
        bool Send(string op,int a=0,int b=0,int d=0,string text=null,int[] ids=null,int source=-1)
        {
            if(game==null||game.Busy){Tell("전선 응답 대기 중");return false;}
            var command=new WarCommand{Op=op,Column=source<0?column:source,A=a,B=b,C=d,Text=text,Ids=ids,Via=op=="march"?via.ToArray():null};
            pendingReply=CommandReply(command);
            game.Send(command);
            ConfirmReply();
            if(!string.IsNullOrEmpty(game.Error)){Tell(game.Error);game.Error="";return false;}
            return true;
        }
        void StartSession(WarOnline next)
        {
            pendingReply=default;
            note=null;
            ResetColumns();
            game?.Dispose();game=next;oldSeat=-1;oldPhase=-1;nation=-1;site=target=-1;playback=null;
            squad.Clear();preview=null;formation=null;mission=selected=0;Change(Tab.Home);editing=0;
        }
        void Back()
        {
            if(guidePage>=0){CloseGuide();return;}
            if(confirm!=null){confirm=null;return;}
            if(homeRaidOpen){homeRaidOpen=false;return;}
            if(callsOpen){if(callSeat>=0)CloseAid();else CloseCalls();return;}
            if(trackingRelief>=0){EndReliefTracking(true);return;}
            if(aidOpen){CloseAid();return;}
            if(npcBattle!=null){LeaveNpcBattle();return;}
            if(playback!=null){playback=null;return;}
            if(editing!=0){editing=0;return;}
            if(observed!=null){StopObserving();return;}
            if(current==1&&marchPin!=MarchPin.None){DismissMarch();return;}
            if(game==null){exit();return;}
            if(kind>=0){kind=-1;move=turn=0;attackRoutes=null;return;}
            if(C==null&&tab==Tab.Team){Change(Tab.Home);return;}
            if(Run!=null)
            {
                if(current==1)OpenCompany();
                else SelectColumn(column,true);
                return;
            }
            if(C!=null&&tab!=Tab.Home&&Run==null)
            {
                Change(tab==Tab.Dispatch||tab==Tab.Intel?Tab.Map:Tab.Home);return;
            }
            if(C==null){StartSession(null);return;}
            Ask("전쟁 모드를 나갈까요?\n기지와 진행 상황은 저장됩니다.",exit);
        }

        // In a shared battle the host and the tracked force can be on opposite sides.
        bool AutoWatchTrackedNpc=>FollowingExpedition&&C!=null&&
            AutoSpectate(W.Seats[observed.Seat].Nation==Me.Nation?WatchGroup.AlliedNpc:WatchGroup.EnemyNpc);
        WarExpedition WatchedApproach=>AutoWatchTrackedNpc&&(observed.Phase!=1||observed.AssaultWaiting)?observed:null;

        public void Update()
        {
            BindKeyboard();
            if(game!=null)
            {
                if(game.Offline&&game.Speed>4&&AnyDeployment())game.Speed=1;
                game.Tick(npcBattle!=null||playback!=null&&playback==followPlayback,WatchedApproach);
                ConfirmReply();
                if(!string.IsNullOrEmpty(game.Error)&&!game.Lost){Tell(game.Error);game.Error="";}
            }
            var kb=Keyboard.current;var mouse=Mouse.current;
            if(!Application.isFocused){pressed=false;button=null;pressedMarch=null;lastMarchClick=double.NegativeInfinity;return;}
            if(kb?.f1Key.wasPressedThisFrame==true)
            {
                if(guidePage>=0)CloseGuide();else OpenGuide();
                return;
            }
            if(guidePage>=0&&kb!=null)
            {
                if(kb.leftArrowKey.wasPressedThisFrame){GoToGuidePage(Math.Max(0,guidePage-1));return;}
                if(kb.rightArrowKey.wasPressedThisFrame){GoToGuidePage(Math.Min(GuideTopics.Length-1,guidePage+1));return;}
            }
            if(kb?.escapeKey.wasPressedThisFrame==true){Back();return;}
            if(mouse?.rightButton.wasPressedThisFrame==true)
            {
                int i=current==2&&!modal?HitUnit(ui.ScreenPoint(mouse.position.ReadValue())):-1;
                if(i>=0)
                {
                    Remember();picked=i;
                    var unit=formation.Squad[i];
                    if(unit.Slot>=0)Reserve(unit);
                    else PickUnit(i);
                }
                else Back();
                return;
            }
            if(current==2&&!modal&&kb!=null&&kb.ctrlKey.isPressed&&kb.zKey.wasPressedThisFrame)
            {
                if(undo.Count>0)formation=undo.Pop();else Tell("되돌릴 배치가 없습니다.");
                return;
            }
            if(editing!=0&&kb!=null)
            {
                if(kb.backspaceKey.wasPressedThisFrame)
                {
                    string Cut(string a)=>a.Length==0?a:a.Substring(0,a.Length-1);
                    if(editing==1)title=Cut(title);else if(editing==2)guildName=Cut(guildName);else code=Cut(code);
                }
                if(kb.enterKey.wasPressedThisFrame)editing=0;
            }
            if(guidePage<0&&kind>=0&&kb?.rKey.wasPressedThisFrame==true)turn=(turn+1)%4;
            var pointer=Pointer.current;if(pointer==null)return;
            Vector2 p=ui.pointer=ui.ScreenPoint(pointer.position.ReadValue());
            ui.down=down=pointer.press.isPressed;
            if(mouse!=null&&p.x<InteractiveWidth&&!modal&&C!=null)
            {
                float wheel=mouse.scroll.ReadValue().y;
                if(wheel!=0)
                {
                    if(current==1)view.ZoomMap(Mathf.Sign(wheel),followingNpc||followingColumn?null:ui.Pixel(p));
                    else view.Pan(0,0,Mathf.Sign(wheel));
                }
            }
            if(pointer.press.wasPressedThisFrame)
            {
                pressed=true;dragging=false;press=last=p;button=ui.At(p);
                // A fast column may leave the cursor between press and release.
                // Capture the hit now, but leave the gesture free to pan.
                pressedMarch=button==null&&current==1&&!modal&&!addingStop&&trackingRelief<0?MarchAt(p):null;
                editing=0;
                if(current==2&&!modal)dragUnit=HitUnit(p);
            }
            if(!pressed)return;
            if((p-press).sqrMagnitude>100)dragging=true;
            if(down&&dragging&&button==null&&dragUnit<0&&kind<0&&!modal&&press.x<InteractiveWidth)
            {
                if(current==1)StopFollowingMarch();
                view.Pan(p.x-last.x,p.y-last.y,0);
            }
            last=p;
            if(!pointer.press.wasReleasedThisFrame)return;
            pressed=false;
            if(current==2&&!modal&&dragUnit>=0&&dragging&&p.x<X)Place(dragUnit,Slot(p));
            else if(!dragging&&button!=null){sound?.Click();button();}
            else if(!modal&&button==null&&p.x<InteractiveWidth&&(!dragging||kind>=0))WorldClick(p,pressedMarch);
            button=null;dragUnit=-1;pressedMarch=null;
        }
        static string Clock(long ms)
        {
            int s=(int)Math.Max(0,(ms+999)/1000);
            return s>=86400?s/86400+"일 "+s%86400/3600+"시":s>=3600?s/3600+"시 "+s%3600/60+"분":(s/60).ToString("00")+":"+(s%60).ToString("00");
        }
        void Field(Rect r,int id,string text)
        {
            Btn(r,(text.Length==0?(id==3?"참가 번호 6자리":"이름 입력"):WarText.User(text))+(editing==id?"  ▏":""),()=>editing=id,editing==id?1:0);
            ui.Hit(R(r.xMax-40,r.y,40,r.height),()=>{editing=id;if(id==1)title="";if(id==2)guildName="";if(id==3)code="";});
            Text(R(r.xMax-40,r.y,36,r.height),"×",22,Grey);
        }
        void Head(string label,string sub=null)
        {
            Plate(R(X-8,-12,445,ui.H+24),4);
            ui.Hit(R(X-8,0,445,ui.H),()=>{});
            Plate(R(X+5,5,408,80));
            Text(R(X+13,5,390,78),label,44);
            if(sub!=null)Text(R(X+10,86,395,34),sub,18,Steel);
        }
        Rect MainRect=>R(X+8,ui.H-129,400,112);
        void Main(string text,Action click,int style=2)=>Btn(MainRect,text,click,style,49);
        void Row(int i,string text,Action click,int style=0)=>Btn(R(X+10,132+i*74,395,66),text,click,style);
        void Paging(int count,int per,float y)
        {
            int end=Math.Max(0,(count-1)/per);page=Math.Min(page,end);
            if(end==0)return;
            Btn(R(X+12,y,88,44),"‹",()=>page=page==0?end:page-1);
            Text(R(X+100,y,210,44),(page+1)+"  /  "+(end+1),20);
            Btn(R(X+316,y,88,44),"›",()=>page=page==end?0:page+1);
        }
        void Bar(float x,float y,float width,float ratio,Color color,float h=10)
        {
            ui.Fill(R(x-2,y-2,width+4,h+4),Hex(0x040925));
            ui.Fill(R(x,y,width,h),Hex(0x24384F));
            float w=width*Mathf.Clamp01(ratio);
            ui.Fill(R(x,y,w,h),color);
            ui.Fill(R(x,y,w,h*.29f),Color.Lerp(color,White,.54f));
            if(h>=14)for(int i=1;i<6;i++)ui.Fill(R(x+i*width/6-1,y,2,h),Deep);
        }

        Texture2D chartImage;
        const float RadarScale=126f/WarFront.MapSize;
        float RadarTop=>ui.H-251-(Me.Partner>=0&&Run==null?55:0);
        void Radar()
        {
            if(!chartImage)
            {
                const int size=256;
                const float ratio=size/(float)WarFront.MapSize;
                chartImage=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                var map=view.Geography(W);
                for(int v=0;v<size;v++)
                for(int u=0;u<size;u++)
                {
                    float mx=(u+.5f)/ratio,my=(v+.5f)/ratio;
                    float d=map.Shore(mx,my)*ratio;
                    float tone=Mathf.PerlinNoise(mx*.023f,my*.023f);
                    int cover=WarCover.At(mx,my);
                    var color=d<-1.5f?Color.Lerp(Hex(0x023B6B),Hex(0x006B90),tone):
                        d<0?Hex(0x23BBCC):d<.87f?Hex(0xFFDD92):
                        cover==WarCover.Hill?Hex(0x747961):cover==WarCover.Forest?Hex(0x146344):
                        Color.Lerp(Hex(0x0A795B),Hex(0x9ECA52),tone);
                    chartImage.SetPixel(u,size-1-v,color);
                }
                chartImage.Apply();
            }
            float y=RadarTop;
            var rc=R(16,y,140,140);Plate(rc);
            ui.Photo(R(23,y+7,126,126),chartImage);
            var bases=ui.BeginArmyBars();
            foreach(var b in W.Seats)
                bases.Dot(R(22+b.X*RadarScale,y+6+b.Y*RadarScale,2.4f,2.4f),Flag(b.Nation));
            for(int m=2;m<=8;m++)
            {
                var q=WarFront.ContractPoint(Me.Nation,m);
                bases.Dot(R(21.5f+q.X*RadarScale,y+5.5f+q.Y*RadarScale,3,3),Amber);
            }
            foreach(var b in W.Sites)
                ui.Panel(R(20.5f+b.X*RadarScale,y+4.5f+b.Y*RadarScale,5,5),Skin.Disc,Flag(b.Nation));
            ui.Photo(R(23,y+7,126,126),view.FogMap);
            ExpeditionRadar(y);
            ColumnRadar(y);
            var p=Run==null?null:view.MovingParty??Run;
            if(p?.Fleet is {Count:>0}&&WarView.TravelKind(p,WarLeg.Fleet)>=0)
            {
                float fx=23+p.FleetX*RadarScale,fy=y+7+p.FleetY*RadarScale;
                ui.Panel(R(fx-5,fy-5,10,10),Skin.Disc,White);
                ui.Panel(R(fx-3,fy-3,6,6),Skin.Disc,WarView.RouteTint(WarLeg.Fleet));
            }
            float x=p?.X??Me.X,z=p?.Y??Me.Y;
            ui.Panel(R(17+x*RadarScale,y+1+z*RadarScale,12,12),Skin.Disc,White);
            ui.Panel(R(20+x*RadarScale,y+4+z*RadarScale,6,6),Skin.Disc,p==null?Amber:WarView.RouteTint(view.CurrentLeg(p)));
            if(current==1)
            {
                Vector2 Corner(float px,float py)
                {
                    var q=view.Pick(ui.Pixel(new Vector2(px,py)))*RadarScale;
                    return new Vector2(23+Mathf.Clamp(q.x,0,126),y+7+Mathf.Clamp(q.y,0,126));
                }
                var lo=Corner(0,78);var hi=Corner(X,ui.H-(Run==null?92:0));
                ui.Fill(R(lo.x,lo.y,hi.x-lo.x,1.5f),White);
                ui.Fill(R(lo.x,hi.y,hi.x-lo.x,1.5f),White);
                ui.Fill(R(lo.x,lo.y,1.5f,hi.y-lo.y),White);
                ui.Fill(R(hi.x,lo.y,1.5f,hi.y-lo.y+1.5f),White);
            }
            ui.Hit(rc,()=>{
                if(current==0){mission=Math.Min(2,C.Stage);site=target=-1;squad.Clear();preview=null;Change(Tab.Map);}
                else
                {
                    StopFollowingMarch();
                    view.Frame((ui.pointer.x-23)/RadarScale,(ui.pointer.y-y-7)/RadarScale,Mathf.Max(6,view.MapZoom));
                }
            });
        }

        public void Draw()
        {
            ui.Begin();
            var c=C;var r=Run;int phase=r?.Phase??-1;
            view.ExpeditionTime=game?.ExpeditionTime??0;
            view.Sight.Refresh(W,c,view.ExpeditionTime);
            SyncHomeRaid();
            if(c==null&&oldSeat>=0)
            {
                ResetColumns();
                oldSeat=-1;nation=-1;site=target=-1;confirm=null;playback=null;
                squad.Clear();preview=null;Change(Tab.Home);
                Tell("새 시즌이 시작되었습니다. 국가를 다시 선택하세요.");
            }
            if(c!=null&&oldSeat!=c.Seat){oldSeat=c.Seat;Change(Tab.Home);mission=Math.Min(1,c.Stage);automatic=c.Auto;}
            if(phase!=oldPhase)
            {
                bool switched=oldPhase==-2;
                if(phase is -1 or 0 or 3)chartOnly=false;
                else if(FollowingExpedition)chartOnly=true;
                if(callsOpen)CloseCalls();
                if(ownSource>=0)CloseAid();
                EndReliefTracking(false);
                // An unrelated player column can change phase while we are
                // following an NPC, including during the spectator result card.
                if(!FollowingExpedition)
                {
                    if(npcBattle!=null)LeaveNpcBattle(false);
                    StopObserving(false);
                }
                // A returning column can change phase while the commander
                // is watching the defense of the base.
                if(playback!=followPlayback&&(recording?.Defender!=true||recording.Start!=c?.Defense?.Start))playback=null;
                confirm=null;dragUnit=-1;editing=0;button=null;pressed=false;
                if(phase==1){RestoreDraft(r);if(!switched)sound?.Brief();}
                if(phase==2)
                {
                    if(followingColumn)chartOnly=!AutoWatchColumn;
                    if(!switched)sound?.Launch();
                    lastTick=switched||r.AidStart>0?r.Battle?.Ticks??0:0;
                }
                if(phase==3&&!switched)sound?.Result(r.Won);
                if(phase==-1)
                {
                    if(!FollowingExpedition)Change(Tab.Home);
                    squad.Clear();site=target=-1;mission=Math.Min(2,c?.Stage??0);preview=null;sound?.Plan(6);
                }
                oldPhase=phase;
            }
            if(game?.Lost==true)StopObserving(false);
            else if(c!=null)RefreshObserved();
            if(playback!=followPlayback)followPlayback=null;
            if(playback!=null)AdvancePlayback();
            if(npcBattle!=null)SyncNpcBattle();
            var tracking=TrackingRelief();
            bool watch=FollowingExpedition?AutoWatchTrackedNpc:AutoWatchColumn;
            if(watch&&c!=null&&tracking==null)WatchFollowedBattle();
            if(followingColumn&&AutoWatchColumn&&phase==2)chartOnly=false;
            bool showOrder=r!=null&&(chartOnly||phase==1&&r.WaitingAssault);
            current=c==null?1:playback!=null||npcBattle!=null?3:FollowingExpedition||showOrder?1:
                phase==1?2:phase==2?3:phase==4?4:r!=null||OnMap?1:0;
            var show=npcBattle??playback??r;
            if(c!=null&&r==null&&current==1)show=Preview();
            if(current==2)show=formation;
            if(tracking!=null){current=1;show=null;}
            // A deployment or live battle temporarily owns the camera. Keep
            // the strategic pin and zoom only for a force being followed.
            if(c==null||game.Lost||current==4)PinMarch(MarchPin.None);
            else if(current!=1)
            {
                if(!FollowingMarch)PinMarch(MarchPin.None);
                else if(marchZoom==0)marchZoom=view.MapZoom;
            }
            if(npcBattle==null&&(current!=1||r!=null))view.Alternate=null;
            view.Defending=npcBattle!=null?watchingDefense:playback!=null?recording.Defender:
                c!=null&&r!=null&&(r.ContactWith>0?r.ContactDefender:r.AidDefender||WarRules.Duel(c,r)&&!r.Capture);
            view.SelectedSlot=current==2&&picked>=0&&picked<formation.Squad.Count?formation.Squad[picked].Slot:-1;
            view.Layout=DefenseEdit;view.Detail=current==0&&tab==Tab.Detail;
            view.RoutePreview=current==1&&(r!=null||tab==Tab.Map);
            if(current==1&&tracking==null&&c!=null&&!game.Lost)SyncObservation();
            view.FocusColumn=column;
            view.Show(current,c,W??demo,show,game?.Lost==true?null:sound,lastTick);
            if(current==3&&show?.Battle!=null)lastTick=show.Battle.Ticks;
#if WAR_BENCHMARK
            viewFinished=Time.realtimeSinceStartupAsDouble;
#endif
            modal=c==null||confirm!=null||game.Lost||ownSource>=0||callsOpen||homeRaidOpen;
            if(c==null||game.Lost)Lobby();
            else
            {
                if(current==0)BasePanel();
                routeLabel=routeLegend=default;
                if(tracking!=null)ReliefRoute(tracking);
                else if(current==1)
                {
                    if(observed!=null)ObservationPanel();
                    else if(showOrder)ColumnMap(r);
                    else if(r!=null)Trip(r);
                    else MapPanel();
                    ExpeditionOverlay();
                }
                if(current==2)Deployment();
                if(current==3)Combat(show);
                if(current==4)Report(r);
                if(npcBattle==null&&tracking==null)Top();
                if(current==1||current==0&&tab==Tab.Home&&Me.Partner<0)Radar();
                if(r==null&&playback==null&&npcBattle==null&&!DefenseEdit)Dock();
                if(npcBattle==null&&tracking==null&&playback==null&&!DefenseEdit&&kind<0)ColumnBar();
                if(ownSource>=0)OwnAidPicker();
                if(tracking==null&&(observed==null||callsOpen)&&!addingStop&&confirm==null&&
                    (current==1||current==0&&tab==Tab.Home))AttackCallOverlay();
                HomeRaidOverlay();
                if(current==1&&!modal&&!aidOpen)
                {
                    ColumnLabels();
                    ExpeditionTooltip();
                }
            }
            if(note!=null&&Time.unscaledTime<noteUntil)
            {var n=R((ui.W-700)*.5f,homeRaidOpen?ui.H/2-365:ui.H-185,700,56);Plate(n);Text(n,note,21,Amber);}
            if(confirm!=null)
            {
                ui.Block();ui.Fill(R(0,0,ui.W,ui.H),Hex(0x031128,.66f));float x=ui.W/2-331,y=ui.H/2-156;
                Plate(R(x,y,662,312),4);Text(R(x+25,y+16,612,165),question,26,White,false,true);
                Btn(R(x+28,y+210,288,76),"취소",()=>confirm=null);
                Btn(R(x+344,y+210,288,76),"확인",()=>{var action=confirm;confirm=null;action?.Invoke();},2);
            }
            if(guidePage>=0){modal=true;DrawGuide();}
            else if(walking)DrawWalk();
            sound?.UpdateMix(Time.unscaledDeltaTime,(show?.Battle?.Ticks??0)/(float)WarCombat.Hz);
#if WAR_BENCHMARK
            hudFinished=Time.realtimeSinceStartupAsDouble;
#endif
            view.End();
            ui.End();
        }
    }
}
