using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        static Rect Mid(float x,float y,float w,float h)=>R(x-w*.5f,y-h*.5f,w,h);
        static float Ease(float f)=>1-Mathf.Pow(1-Mathf.Clamp01(f),3);
        static float Bounce(float age)
        {
            float t=Mathf.Clamp01(age/.42f);
            return Mathf.Sin(t*7.8f)*(1-t);
        }
        void Facets(Rect r,float opacity=.16f)
        {
            ui.Panel(R(r.x+11,r.y+6,r.width-22,r.height-13),Skin.Prism,Hex(0xFFFFFF,opacity));
        }
        void Shine(float x,float y,float size,float opacity=1)
        {
            ui.Panel(Mid(x,y,size,size),Skin.Glint,Hex(0xFFFFDE,opacity));
        }
        void Sparkles(float x,float y,float rx,float ry,float t,int count)
        {
            for(int i=0;i<count;i++)
            {
                float phase=Mathf.Repeat(t*1.16f+i*.618f,1);
                float size=(24+i%4*10)*Mathf.Sin(phase*Mathf.PI);
                Shine(x+rx*Mathf.Cos(i*2.4f),y+ry*Mathf.Sin(i*2.4f)-43*phase,size);
            }
        }

        int resultBestLevel;
        bool newRecord;
        float recordShownAt;
        const float TimePanelHalf=64;
        bool timeAwardPlayed;

        static string ClearClock(int ticks)=>
            $"{ticks/(60*Battle.Hz):00}:{ticks/Battle.Hz%60:00}.{ticks%Battle.Hz*100/Battle.Hz:00}";

        static string BestClock(int ticks)=>ticks>0?ClearClock(ticks):"—";
        static string HighestClear(int best)=>best>0?GameText.F($"최고 클리어 난이도  {best}단계"):
            GameText.T("최고 클리어 난이도")+"  —";

        void TimeLevelButton(Rect r,int level,int selected,System.Action choose)
        {
            bool active=level==selected;
            int ticks=clearTicks[level-1];
            ui.Button(r,"",choose,active?Skin.Gold:Skin.Card);
            ui.Label(R(r.x+4,r.y+2,r.width-8,r.height*.48f),level.ToString(),21,active?Navy:White);
            ui.Label(R(r.x+3,r.y+r.height*.47f,r.width-6,r.height*.46f),BestClock(ticks),
                17,active?Navy:ticks>0?Aqua:Grey);
        }

        static string ClearTimeComparison(bool won,int elapsed,int previous)
        {
            if(previous<=0)return won?GameText.T("첫 기록"):null;
            if(elapsed==previous)return GameText.T("최단 기록과 동일");
            decimal seconds=Mathf.Abs(elapsed-previous)/(decimal)Battle.Hz;
            if(!won)return elapsed<previous?GameText.F($"{seconds:0.00}초 일찍 종료"):GameText.F($"{seconds:0.00}초 늦게 종료");
            return elapsed<previous?GameText.T("신기록!")+"  "+GameText.F($"{seconds:0.00}초 빠름"):
                GameText.F($"{seconds:0.00}초 늦음");
        }

        void DrawClearTimes(float x,float y,float width,int level)
        {
            int best=clearTicks[level-1];
            // Give the medal its own beat before the stopwatch locks into place.
            float age=newTimeRecord?Time.unscaledTime-recordShownAt-(newRecord?1.15f:0):-1;
            if(age>=0&&!timeAwardPlayed)
            {
                timeAwardPlayed=true;
                sound.FastestClear();
            }
            float left=x-width*.5f,step=width/clearTicks.Length;
            float spin=Ease(age/.32f);
            float pulse=age<0?0:Mathf.Max(0,1-Mathf.Abs(age-.32f)/.32f);
            var mint=Hex(0x62FFD1);
            var ink=newTimeRecord?mint:Aqua;
            ui.Fill(R(left,y-29,width,2),Hex(0x467097));
            // Stopwatch and sweeping second hand.
            float dial=left+23;
            ui.Panel(Mid(dial,y,31,31),Skin.Halo,ink);
            ui.Fill(Mid(dial,y-18,9,4),ink);
            float angle=(spin*2+.125f)*Mathf.PI*2;
            for(int j=0;j<=10;j+=2)
                ui.Panel(Mid(dial+j*Mathf.Sin(angle),y-j*Mathf.Cos(angle),3,3),Skin.Disc,ink);
            ui.Label(R(left+48,y-20,208,40),GameText.T("난이도별 최단 시간"),21,White,TextAnchor.MiddleLeft);
            string clock=BestClock(best);
            ui.Label(Mid(x,y,205,42),GameText.F($"{level}단계  ·  {clock}"),23,ink);
            // Compare with the pre-battle record even after saving a faster victory.
            int elapsed=BattleElapsedTicks;
            string label=ClearTimeComparison(strategy.Won,elapsed,previousClearTicks);
            if(label!=null)
            {
                Color tone=newTimeRecord?mint:!strategy.Won?Grey:elapsed>previousClearTicks?Salmon:Aqua;
                float badge=x+width*.5f-127;
                ui.Panel(Mid(badge,y,248,35+6*pulse),Skin.Banner,Color.Lerp(tone,White,pulse));
                ui.Label(Mid(badge,y,220,34),label,19,Navy);
                if(age>=0&&age<1.25f)
                {
                    Shine(badge-106+212*Ease(age/.85f),y-16,57,1-age/1.25f);
                    Shine(dial,y,68,pulse);
                }
            }
            for(int i=0;i<clearTicks.Length;i++)
            {
                float cx=left+(i+.5f)*step;
                bool current=i+1==level;
                ui.Fill(Mid(cx,y+63,step-4,60),current?Hex(0x135168):Hex(0x0B2243));
                ui.Fill(Mid(cx,y+34,step-4,3),current?ink:Hex(0x456588));
                ui.Label(Mid(cx,y+50,step-5,27),(i+1).ToString(),19,current?ink:Grey);
                ui.Label(Mid(cx,y+76,step-7,27),BestClock(clearTicks[i]),16,
                    current?ink:clearTicks[i]>0?White:Grey);
                if(current&&pulse>0)
                {
                    ui.Fill(Mid(cx,y+63,step-4,58),Hex(0x75FFF1,pulse*.24f));
                    Shine(cx,y+34,52,pulse);
                }
            }
        }

        // Snapshot the old best before the mode-specific victory save overwrites it.
        void SetVictoryRecord(int level,int previousBest)
        {
            newRecord=level>previousBest;
            resultBestLevel=Mathf.Max(previousBest,level);
        }

        void DrawVictoryRecord(float x,float y,bool compact)
        {
            // The strike camera may still be running when the match ends.
            if(recordShownAt<0)
            {
                recordShownAt=Time.unscaledTime;
                if(newRecord)sound.PersonalBest();
            }
            float age=newRecord?Time.unscaledTime-recordShownAt:2;
            float spread=Ease(age/.32f);
            float hit=Mathf.Max(0,age-.19f);
            float burst=Ease(hit/.65f);
            float flash=Mathf.Clamp01(hit/.08f)*(1-Ease(hit/.8f));
            float scale=1+.46f*(1-Ease(age/.2f))+.22f*Bounce(hit);
            float w=compact?640:580;
            var trim=newRecord?Amber:Aqua;
            float medalY=compact?y:y-83;
            float size=(compact?55:98)*scale;

            ui.Panel(Mid(x,y,w,52),Skin.Banner,trim);
            ui.Panel(Mid(x,y,w-6,48),Skin.Banner,Hex(0x0B2243));
            if(newRecord)
            {
                ui.Panel(Mid(x-160,y,126,36),Skin.Banner,Amber);
                ui.Label(Mid(x-160,y,114,34),GameText.T("신기록!"),21,Navy);
            }
            ui.Label(Mid(x+(newRecord?77:0),y,newRecord?304:430,42),
                GameText.F($"최고 클리어 난이도  {resultBestLevel}단계"),25,trim);

            if(!compact)ui.Panel(Mid(x,medalY,100+207*spread,92),Skin.Wings);
            for(int side=-1;side<=1;side+=2)
            {
                float mx=compact?x+side*(w*.5f-39):x;
                if(flash>0)
                {
                    ui.Panel(Mid(mx,medalY,size*2.45f,size*2.45f),Skin.Rays,Hex(0xFFD960,flash));
                    ui.Panel(Mid(mx,medalY,size*(1+burst),size*(1+burst)),Skin.Halo,Hex(0xFFF0A6,flash));
                }
                ui.Panel(Mid(mx,medalY,size,size),Skin.Medal);
                if(age<1.05f)Shine(mx+size*(Mathf.Clamp01(hit/.65f)-.5f),medalY-size*.2f,size*.8f,flash);
                if(!compact)break;
            }
            if(age>=.19f&&age<1.65f)
            {
                for(int i=0;i<14;i++)
                {
                    float t=Mathf.Clamp01((hit-i%4*.06f)/1.25f);
                    float dx=(compact?268:47)+Ease(t)*(54+i%7*(compact?9:29));
                    float dy=(i%5-2)*(compact?12:21)*Ease(t)+24*t*t;
                    float d=(27+i%3*13)*Mathf.Sin(Mathf.PI*Mathf.Sqrt(t));
                    Shine(x+(i%2==0?dx:-dx),medalY+dy,d);
                }
            }
        }
    }
}
