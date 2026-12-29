using System;
using static Coast.BunkoonSteam;

namespace Coast
{
    internal static class StoryBook
    {
        internal const int Total=300, Free=4, PerPage=12, Pages=Total/PerPage;
        internal static bool Entitled(int n)=>n>=1&&n<=Total&&(n<=Free||Owns(Pack.Story));
        internal static string Voice(int n)=>"Story"+n.ToString("000",System.Globalization.CultureInfo.InvariantCulture);
        internal static string Sector(int page)=>page==0?Text("story_origin"):Text("sector_"+page);
        internal static string Title(int n)=>n<=PerPage?Text("story_title_"+n):
            Sector((n-1)/PerPage)+" · "+Text("phase_"+((n-1)%PerPage+1));

        // Each twelve-mission arc follows one theatre. Keep the recipe stable:
        // saves store the mission number and reconstruct the initial battlefield.
        static readonly int[] biomes={0, 0,0,0,2,1,1,1,3,3,2,2,0,1,3,3,3,0,0,1,2,3,3,2,0};
        static readonly Kind[] support={Kind.Heli,Kind.Infantry,Kind.Frigate,Kind.Repair,
            Kind.Tank,Kind.Destroyer,Kind.Fighter,Kind.Medic,Kind.Artillery,Kind.AA,Kind.Hybrid,Kind.Rocket};
        static readonly Kind[] opposition={Kind.Tank,Kind.AA,Kind.Heli,Kind.Destroyer,Kind.Artillery,
            Kind.Infantry,Kind.Frigate,Kind.Hybrid,Kind.Fighter,Kind.Rocket,Kind.Escort,Kind.Tank};

        internal static StrategyMatch Create(int n,string forward)
        {
            if(n<=PerPage||n>Total)throw new ArgumentOutOfRangeException(nameof(n));
            int arc=(n-1)/PerPage,beat=(n-1)%PerPage;
            int wing=(beat==11)?4:(beat*3+arc)%5;
            int map=biomes[arc]*TheaterOperation.PerTheater+wing;
            var shape=TheaterOperation.All[map];
            // Adjacent columns differ by at most one row. Leave two open sea lanes,
            // the southern land route and the starting garrisons unobstructed.
            uint seed=unchecked((uint)n*2654435761u);
            int Pick(int max)
            {
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
                return (int)(seed%(uint)max);
            }
            var coast=new char[StrategyMatch.Width];
            int row=2+Pick(3);
            for(int x=0;x<coast.Length;x++)
            {
                row=Math.Clamp(row+Pick(3)-1,2,x>=6&&x<=15?6:5);
                coast[x]=(char)('0'+row);
            }
            // Use the original theatre's port column so a tidal inlet never runs through it.
            var op=new TheaterOperation(Title(n),Sector(arc),forward,new string(coast),
                shape.north,8+Pick(5),support[beat],opposition[(beat*5+arc)%opposition.Length],
                Text("story_body_"+n),Text("tactic_"+(beat+1)),n);
            return new StrategyMatch(true,map,op);
        }
    }
}
