using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        // Use the battle's own odd-row hex geometry for both the briefing
        // and the clickable inset. Only base ownership is public in the fog.
        Texture2D radar;
        Color32[] pixels;
        int radarTick;
        bool showRadar,radarPress;
        StrategyTile radarDestination;
        bool radarAttack;
        float radarMarkUntil;
        StrategyMatch preview;
        const int RadX=12,RadY=10;
        Rect RadarArea=>R(21,ui.H-167,216,115);
        Rect RadarKey=>R(15,ui.H-43,showRadar?228:162,35);
        Rect RadarFrame=>R(RadarArea.x-6,RadarArea.y-6,RadarArea.width+12,RadarArea.height+12);
        bool OverRadar(Vector2 point)=>RadarKey.Contains(point)||showRadar&&RadarFrame.Contains(point);

        void ReleaseRadar()
        {
            if(radar!=null)Destroy(radar);
            radar=null;
            radarDestination=null;
            pixels=null;
            preview=null;
        }
        void BuildRadar()
        {
            ReleaseRadar();
            var board=strategy;
            if(board==null)board=preview=StrategyMatch.CreateSurvival(4,1,0);
            radar=new Texture2D(board.Columns*RadX+6,board.Rows*RadY+4,TextureFormat.RGBA32,false)
                {name="Battle minimap",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            pixels=new Color32[radar.width*radar.height];
            PaintRadar(board);
        }
        void PaintRadar(StrategyMatch board)
        {
            radarTick=board.Ticks;
            int w=radar.width,h=radar.height;
            System.Array.Fill(pixels,(Color32)Hex(0x0A2947));
            foreach(var t in board.Tiles)
            {
                int cx=6+t.col*RadX+(t.row&1)*6,cy=h-7-t.row*RadY;
                Color ink=Hex(t.terrain switch
                {
                    GroundType.Water=>0x127294,GroundType.Forest=>0x1D665A,
                    GroundType.Hill=>0xB1905A,GroundType.Bridge=>0xFFD376,
                    GroundType.Road=>0x95AF87,_=>0x548A6B
                });
                if(board!=preview&&!board.Visible(t))ink=Color.Lerp(ink,Hex(0x092344),.65f);
                if(board.FalloutAt(t,out int concentration)!=null)
                    ink=Color.Lerp(ink,Color.Lerp(FalloutInk,Amber,concentration*.01f),.78f);
                Color32 fill=ink;
                for(int dy=-6;dy<=6;dy++)
                {
                    int span=6-Max(0,Abs(dy)-3)*2;
                    for(int dx=-span;dx<span;dx++)pixels[(cy+dy)*w+cx+dx]=fill;
                }
                if(t.roads==null)continue;
                foreach(var n in t.roads)
                {
                    int x=(n.col-t.col)*RadX+((n.row&1)-(t.row&1))*6;
                    int y=(t.row-n.row)*RadY;
                    for(int k=0;k<=6;k++)pixels[(cy+y*k/12)*w+cx+x*k/12]=(Color32)Color.Lerp(ink,White,.45f);
                }
            }
            radar.SetPixels32(pixels);
            radar.Apply(false);
        }
        static Vector2 MapDot(Rect r,StrategyTile tile,StrategyMatch board)=>new Vector2(
            r.x+r.width*(.5f+tile.col+(tile.row&1)*.5f)/(board.Columns+.5f),
            r.y+r.height*(.7f+tile.row)/(board.Rows+.4f));

        static float RadarBaseSize(int team)=>team==0?6:9;

        void MapBases(Rect r,StrategyMatch board,int players,bool full)
        {
            foreach(var b in board.Bases)
            {
                int team=b.team<=players?b.team:0;
                Vector2 p=MapDot(r,b.tile,board);
                float d=full?(team==0?14:23):RadarBaseSize(team);
                Color color=team==0?Grey:StageView.SideLight(team);
                if(!full&&b.held>0&&board.Visible(b.tile)&&board.Ticks%12<6)color=Amber;
                int style=BunkoonSteam.PostStyle(board,b);
                if(style!=0)ui.Fill(Mid(p.x,p.y,d+6,d+6),style==3?Aqua:Amber);
                ui.Fill(Mid(p.x,p.y,d+3,d+3),Navy);
                ui.Fill(Mid(p.x,p.y,d,d),color);
                if(full&&team!=0)ui.Label(Mid(p.x,p.y-1,d,d),"P"+team,14,Navy);
                else if(team==0)ui.Fill(Mid(p.x,p.y,d*.52f,d*.52f),Navy);
            }
        }

        // Use the same span between outer hex centers for the camera frame and input.
        Rect RadarCenters
        {
            get
            {
                var r=RadarArea;
                var inset=MapDot(r,strategy.Tile(0,0),strategy)-r.min;
                return new Rect(r.min+inset,r.size-2*inset);
            }
        }

        Vector3 RadarPosition(Vector2 pointer)
        {
            // PointToNormalized clamps a drag past the rim to the nearest map edge.
            var p=Rect.PointToNormalized(RadarCenters,pointer);
            return new Vector3(p.x*(strategy.Columns-.5f)*1.7320508f,0,-p.y*(strategy.Rows-1)*1.5f);
        }

        StrategyTile RadarTileAt(Vector2 pointer)
        {
            // Nearest center on the flat hex grid, independent of elevation, camera and fog.
            var point=RadarPosition(pointer);
            StrategyTile closest=null;
            float best=float.PositiveInfinity;
            foreach(var tile in strategy.Tiles)
            {
                var delta=tile.center-point;
                float distance=delta.x*delta.x+delta.z*delta.z;
                if(distance>=best)continue;
                best=distance;
                closest=tile;
            }
            return closest;
        }

        StrategyTile RadarTargetAt(Vector2 pointer,out StrategyUnit hit)
        {
            hit=null;
            // Base icons are drawn over the dots and can extend past their hex.
            foreach(var site in strategy.Bases)
            {
                if(!EnemySide(site.team)&&!strategy.CanAssignToBase(squad,site.tile))continue;
                var p=MapDot(RadarArea,site.tile,strategy);
                float size=RadarBaseSize(site.team);
                if(Mid(p.x,p.y,size,size).Contains(pointer))return site.tile;
            }

            var tile=RadarTileAt(pointer);
            if(tile.site!=null)return tile;
            // Read only contacts shown on the minimap. Stacked units share a dot.
            for(int i=strategy.Units.Count-1;i>=0;i--)
            {
                var enemy=strategy.Units[i];
                if(!EnemySide(enemy.team)||!strategy.Spotted(enemy)||enemy.Location!=tile)continue;
                hit??=enemy;
                foreach(var unit in pickedUnits)
                    if(Rules.CanAttack(unit.kind,enemy.kind)){hit=enemy;return tile;}
            }
            return tile;
        }

        // Per-tile alerts persist through minimap folding and unit destruction.
        // Refresh the expiry without restarting the pulse during sustained fire.
        struct RadarAlert
        {
            public float started,until;
            public void Trigger(float now)
            {
                if(now>=until)started=now;
                until=now+3f;
            }
            public float Pulse(float now)
            {
                if(now>=until)return 0;
                float phase=Repeat(now-started,.75f);
                return 1-SmoothStep(0,1,InverseLerp(.28f,.50f,phase));
            }
        }
        RadarAlert[] radarAlerts;
        void AlertRadar(StrategyTile tile)
        {
            radarAlerts[tile.id].Trigger(Time.unscaledTime);
            if(tutorialActive||SurvivalOver)return;
            sound.ReportAttack(tile.site?.team==LocalSide&&tile.site.hitUntil>strategy.Ticks);
        }

        void DrawRadarAlerts(Rect r)
        {
            float now=Time.unscaledTime;
            for(int i=0;i<radarAlerts.Length;i++)
            {
                float pulse=radarAlerts[i].Pulse(now);
                if(pulse<=0)continue;
                var p=MapDot(r,strategy.Tiles[i],strategy);
                float d=26-7*pulse;
                ui.Panel(Mid(p.x,p.y,d,d),Skin.Disc,Hex(0xFF1329,.34f*pulse));
                ui.Panel(Mid(p.x,p.y,d,d),Skin.Halo,Hex(0xFF172A,pulse));
                ui.Panel(Mid(p.x,p.y,8,8),Skin.Disc,Hex(0xFF1022,pulse));
            }
        }

        void DrawRadar(StrategyTile forecastCenter,bool cinematic=false)
        {
            if(!cinematic)
            {
                ui.Button(RadarKey,showRadar?GameText.T("지도 접기   [M]"):GameText.T("지도 펼치기   [M]"),()=>showRadar=!showRadar,Skin.Panel,16);
                if(!showRadar)return;
            }
            // Build only after the briefing, once the player has chosen a mission.
            if(radar==null)BuildRadar();
            if(strategy.Ticks-radarTick>=10)PaintRadar(strategy);
            var r=RadarArea;
            ui.Panel(RadarFrame,Skin.Panel);
            ui.Photo(r,radar);
            if(forecastCenter!=null)
            {
                var forecast=strategy.PredictFallout();
                var ink=strategy.Visible(forecastCenter)?Amber:Salmon;
                float size=r.width/(strategy.Columns+.5f);
                foreach(var tile in strategy.Tiles)
                {
                    if(forecast.Dose(forecastCenter,tile)==0)continue;
                    var p=MapDot(r,tile,strategy);
                    ui.Panel(Mid(p.x,p.y,size,size),Skin.Disc,
                        tile.Distance(forecastCenter)<=MissileStrike.Radius(true)?ink:FalloutInk);
                }
            }
            foreach(var strike in strategy.strikes)
            {
                if(strike.tactical&&strike.team!=LocalSide&&strategy.Ticks<strike.Impact)
                {
                    float width=r.width/(strategy.Columns+.5f);
                    foreach(var tile in strategy.FalloutFootprint(strike))
                    {
                        var p=MapDot(r,tile,strategy);
                        ui.Panel(Mid(p.x,p.y,width,width),Skin.Disc,strike.DamageAt(tile)>0?Salmon:FalloutInk);
                    }
                    var center=MapDot(r,strike.target,strategy);
                    ui.Panel(Mid(center.x,center.y,19,19),Skin.Aim,White);
                }
                if(!strike.Radioactive(strategy.Ticks))continue;
                var site=MapDot(r,strike.target,strategy);
                ui.Panel(Mid(site.x,site.y,14,14),Skin.Aim,FalloutInk);
            }
            var dots=strategy.Units.Count>=64?ui.BeginArmyBars():null;
            int count=0;
            foreach(var u in strategy.Units)
            {
                if(!strategy.Spotted(u))continue;
                var p=MapDot(r,u.Location,strategy);
                bool late=view.LateEvacuation(u);
                var color=late?StageView.DangerInk:u.team==LocalSide?White:StageView.SideLight(u.team);
                var rect=Mid(p.x,p.y,late?6:3,late?6:3);
                if(dots==null)ui.Fill(rect,color);
                else
                {
                    if(count==15000){dots=ui.BeginArmyBars();count=0;}
                    dots.Dot(rect,color);
                    count++;
                }
            }
            MapBases(r,strategy,strategy.PlayerCount,false);
            if(cinematic)return;
            if(!view.ShipView)
            {
                var centers=RadarCenters;
                var window=view.StrategyViewport(CampaignArea);
                var lo=centers.min+Vector2.Scale(window.min,centers.size);
                var hi=centers.min+Vector2.Scale(window.max,centers.size);
                float x=Max(r.x,lo.x),y=Max(r.y,lo.y);
                float w=Min(r.xMax,hi.x)-x,h=Min(r.yMax,hi.y)-y;
                ui.Fill(R(x,y,w,1.6f),Amber);ui.Fill(R(x,y+h-1.6f,w,1.6f),Amber);
                ui.Fill(R(x,y,1.6f,h),Amber);ui.Fill(R(x+w-1.6f,y,1.6f,h),Amber);
            }
            if(!DrawingBox)
            {
                foreach(var b in strategy.Bases)
                {
                    if(b.rallyPoint==null||!(ShowProduction&&b==workshop||pickedBases.Contains(b)))continue;
                    foreach(var stop in b.rallyWaypoints)
                    {
                        var dot=MapDot(r,stop.tile,strategy);
                        ui.Panel(Mid(dot.x,dot.y,9,9),Skin.Disc,Navy);
                        ui.Panel(Mid(dot.x,dot.y,6,6),Skin.Disc,stop.patrol?Hex(0xC79CFF):stop.attackMove?Amber:Aqua);
                    }
                    var p=MapDot(r,b.rallyPoint,strategy);
                    ui.Panel(Mid(p.x,p.y,21,21),Skin.Aim,Navy);
                    ui.Panel(Mid(p.x,p.y,18,18),Skin.Aim,b.rallyHold?HoldInk:b.rallyPatrol?Hex(0xC79CFF):b.attackRally?Salmon:b.rallyAttackMove?Amber:Aqua);
                }
            }
            if(radarDestination!=null&&Time.unscaledTime<radarMarkUntil)
            {
                var p=MapDot(r,radarDestination,strategy);
                float d=16+14*Clamp01(radarMarkUntil-Time.unscaledTime);
                ui.Panel(Mid(p.x,p.y,d+3,d+3),Skin.Aim,Navy);
                ui.Panel(Mid(p.x,p.y,d,d),Skin.Aim,radarAttack?Salmon:Amber);
            }
            if(strategy.Story!=null)DrawGoals(strategy.Story,r);
            DrawRadarAlerts(r);
        }
    }
}
