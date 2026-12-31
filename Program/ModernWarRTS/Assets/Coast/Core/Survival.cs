using System;

namespace Coast
{
    internal sealed partial class StrategyMatch
    {
        public const int SurvivalColumns=Width*2, SurvivalRows=Height*2;
        public const int SurvivalStartingGold=100;
        public const string SurvivalName="해풍 군도";
        public int Winner {get;private set;}
        int botMask;
        readonly int[] deaths=new int[5],frags=new int[5];
        readonly int[] knockedOutAt={-1,-1,-1,-1,-1};
        public bool IsBot(int team)=>team>0&&team<=PlayerCount&&(botMask&(1<<team))!=0;
        public bool Eliminated(int team)=>team<=0||team>PlayerCount||knockedOutAt[team]>=0;
        public int SurvivalTicks(int team)=>team<1||team>PlayerCount?0:Eliminated(team)?knockedOutAt[team]:Ticks;
        public int TeamKills(int team)=>frags[team];
        public int TeamLosses(int team)=>deaths[team];

        public int TrainingLevel {get;private set;}=StandardDifficulty;

        public static StrategyMatch CreateTraining(int level=StandardDifficulty)
        {
            if(level<1||level>MaxDifficulty)throw new ArgumentOutOfRangeException(nameof(level));
            var match=CreateSurvival(4,1,(1<<2)|(1<<3)|(1<<4));
            match.TrainingLevel=level;
#if UNITY_EDITOR
            foreach(var b in match.Bases)b.editorPlayer=match.LocalTeam;
#endif
            foreach(var b in match.Bases)b.difficultyLevel=level;
            return match;
        }

        public static StrategyMatch CreateSurvival(int players,int localTeam,int botMask)
        {
            if(players<2||players>4)throw new ArgumentOutOfRangeException(nameof(players));
            if(localTeam<1||localTeam>players)throw new ArgumentOutOfRangeException(nameof(localTeam));
            var match=new StrategyMatch(SurvivalColumns,SurvivalRows,0,players,localTeam){botMask=botMask};
            match.BuildSurvival();
            match.RefreshVision();
            return match;
        }

        // One continuous sea, two tidal channels and two cross-channel bridges.
        // Opposite shores rotate 180 degrees, preserving the odd-row hex offset.
        static bool SurvivalWater(int x,int y)
        {
            int edge=Math.Min(y,SurvivalRows-1-y);
            int side=Math.Min(x,SurvivalColumns-1-x);
            if(side<2||edge<2)return true;
            if(side<4&&edge is 9 or 10 or 11 or 12)return true;
            if(edge<3&&side is >=4 and <=9 or >=17 and <=19)return true;
            if(edge<4&&side is 10 or 11 or 15)return true;
            return edge<=10&&x==(y<Height?Width-1:Width);
        }

        void BuildSurvival()
        {
            string[] names={"청해항","북서 사령부","해솔항","남동 사령부","백사항","북동 사령부","노을항","남서 사령부",
                "해송 초소","솔바람 고개","해오름 초소","매봉 관측소","은빛 초소","구름 고개","갈매기 초소","독수리 고지"};
            for(int player=1;player<=4;player++)
            {
                bool east=player==2||player==3, south=player==2||player==4;
                int X(int x)=>east?Columns-1-x:x;
                int Y(int y)=>south?Rows-1-y:y;
                int team=player<=PlayerCount?player:0;
                Base(X(5),Y(3),team,names[Bases.Count],team==0?0:SurvivalStartingGold);
                Base(X(8),Y(8),0,names[Bases.Count],0);
            }
            for(int player=1;player<=4;player++)
            {
                bool east=player==2||player==3,south=player==2||player==4;
                var port=Bases[2*player-2].tile;
                var hq=Bases[2*player-1].tile;
                Base(east?30:13,south?22:5,0,names[Bases.Count],0);
                Base(east?26:17,south?16:11,0,names[Bases.Count],0);
                var coastal=Bases[Bases.Count-2].tile;
                var inland=Bases[Bases.Count-1].tile;
                Pave(port,hq);
                Pave(hq,coastal);
                Pave(hq,inland);
                Pave(coastal,inland);
            }
            Pave(Bases[1].tile,Bases[7].tile);
            Pave(Bases[5].tile,Bases[3].tile);
            Pave(Bases[9].tile,Bases[15].tile);
            Pave(Bases[13].tile,Bases[11].tile);
            Pave(Bases[9].tile,Bases[13].tile);
            Pave(Bases[15].tile,Bases[11].tile);
            void Cross(int x,int y,int from,int to)
            {
                var bridge=Tile(x,y);
                var a=Tile(x-1,y);
                var b=Tile(x+1,y);
                bridge.SetTerrain(GroundType.Bridge);
                Link(a,bridge);
                Link(bridge,b);
                Pave(Bases[from].tile,a);
                Pave(b,Bases[to].tile);
            }
            Cross(21,6,8,12);
            Cross(22,21,14,10);
            foreach(var t in Tiles)
            {
                if(t.sea||t.site!=null||t.roads!=null)continue;
                bool deployment=false;
                foreach(int n in t.neighbors)if(Tiles[n].site!=null){deployment=true;break;}
                if(deployment)continue;
                int x=Math.Min(t.col,Columns-1-t.col),y=Math.Min(t.row,Rows-1-t.row);
                if(TerrainSample(x,y,48)%5==0)continue;
                uint patch=TerrainSample(x>>1,y>>1,19)%100;
                if(patch<26)t.SetTerrain(GroundType.Hill);
                else if(patch>=56)t.SetTerrain(GroundType.Forest);
            }
        }

        public void Forfeit(int team)
        {
            if(!Survival||Finished||Eliminated(team))return;
            foreach(var b in Bases)
                if(b.team==team)
                {
                    b.team=b.gold=b.built=b.hitUntil=0;
                    b.ResetDefense();
                    Captured?.Invoke(b);
                }
            CheckSurvival();
            RefreshVision();
        }

        void CheckSurvival()
        {
            // Settle every base before eliminating anyone. A simultaneous base
            // swap is legal. A player's survival clock freezes on their last loss.
            int remaining=0;
            for(int team=1;team<=PlayerCount;team++)
            {
                if(Eliminated(team))continue;
                int count=Owned(team);
                if(count==0)
                {
                    knockedOutAt[team]=Ticks;
                    foreach(var u in Units)if(u.team==team)u.hp=0;
                    Units.RemoveAll(Dead);
                    foreach(var b in Bases)if(b.captor==team)b.captor=b.held=0;
                    continue;
                }
                remaining++;
                if(count==Bases.Count)Winner=team;
            }
            Kills=frags[LocalTeam];
            Losses=deaths[LocalTeam];
            Won=Winner==LocalTeam;
            Finished=Winner!=0||remaining==0;
        }
    }
}
