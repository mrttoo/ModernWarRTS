using System;
using System.Collections.Generic;

namespace Coast
{
    // IDs in a battle are one-based, stable list indices. The simulation never removes
    // actors, including wrecks, and stores no object references in its persisted state.
    [Serializable]
    public sealed class WarActor
    {
        public int Id, UnitId, Kind=-1, Building=-1, Level=1, Hp, MaxHp, Slot=-1, Order;
        public int Support; // Zero for the original armies, otherwise supporting seat + 1.
        public int SupportColumn;
        public int LastShot=-1000, LastHit=-1000, DiedTick=-1, Killer, Shots, Kills, DamageDealt;
        public int ExposedUntil;
        public int AmbushUntil,AmbushTick;
        public bool ForestApproach,PassedForest;
        public bool Ambushing=>ForestApproach||AmbushUntil>0;
        public bool Enemy, Moving, Active=true, Objective, Powered=true, NpcRelief;
        public float X,Y, DirX=1,DirY, Range;
        public int Carrier, Escort, Target, Ready, Width=1, Height=1, Priority, Aim, XP;
        public float HomeX,HomeY, Speed, Heading, NextX,NextY;
        public bool HasWaypoint, Healed, DelayAir;
        public int Domain => Kind<0?0:WarData.Domain(Kind);
        public bool Cover => UnitId==-1;
        public bool Fort => Building>=11;
        public bool Alive => Active && Hp>0;
    }

    [Serializable]
    public sealed class WarProjectile
    {
        public int Source,Target,StartTick,EndTick,Damage;
        public float FromX,FromY,ToX,ToY,Radius;
        public bool Arc;
    }

    [Serializable]
    public sealed partial class WarCombat
    {
        public const int Hz=20;
        public int Mission,Ticks,Limit,Wave,Damage,Capture,RetireTicks,AidCount;
        public int FieldCell;
        public bool Raid,Done,Win,Retreat,AutoRetreat;
        public float GoalX=18,GoalY=9;
        public string Reason="";
        public List<WarActor> Actors=new List<WarActor>();
        public List<WarProjectile> Shots=new List<WarProjectile>();
        public int GoalActor,CaptureTicks,Deployed,Seed=90217,Power,PowerDraw;
        public int InfantryUntil;
        public bool Duel;
        public bool FieldClash=>Mission==14&&Duel;
        const int Infantry=0, Tank=1, Artillery=2, Dreadnought=3, Transport=4, Jet=5,
            Bomber=6, Airlift=7, Sapper=8, AT=9, Carrier=10, Heavy=11, Boat=12,
            Frigate=13, Drone=14, Heli=15;
        const int Command=0, Airfield=4, Housing=5, Stores=6, Hospital=7, Workshop=8,
            Generator=9, Radar=10, Wall=11, Gate=12, Turret=13, Mortar=14,
            AntiAir=15, CoastGun=16;
        const int Advance=0, Hold=1, Escort=2, Rush=3, Breach=4, Suppress=5,
            CutPower=6, StrikeHQ=7, WaitAA=8;

        readonly struct Profile
        {
            public readonly int Hp,Damage,Cooldown,Armor;
            public readonly float Range,Speed,Min,Splash;
            public Profile(int hp,int damage,int ticks,float range,float speed,int armor=0,float min=0,float splash=0)
            {
                Hp=hp; Damage=damage; Cooldown=ticks; Range=range; Speed=speed;
                Armor=armor; Min=min; Splash=splash;
            }
        }

        static readonly Profile[] Units={
            // HP, raw damage, ticks per shot, range, tiles/sec, armor, minimum range, splash.
            new Profile(155,15,14,4.3f,.68f),                  // Infantry
            new Profile(540,71,42,5.6f,.84f,8,0,.58f),          // Tank
            new Profile(245,108,68,13.5f,.58f,2,2.8f,1.45f),   // Howitzer
            new Profile(930,135,62,12.6f,.83f,10,0,1.25f),     // Battleship
            new Profile(545,0,20,0,.93f,5),                    // Landing craft
            new Profile(270,95,28,6.8f,3.7f,2),                // Fighter
            new Profile(395,190,65,4.5f,2.8f,4,0,1.65f),       // Bomber
            new Profile(400,0,20,0,1.9f,3),                    // Transport aircraft
            new Profile(188,32,19,3.2f,.75f,1),                // Engineer
            new Profile(180,80,36,5.7f,.62f),                  // Anti-tank squad
            new Profile(305,26,16,4.8f,1.18f,4),               // APC
            new Profile(810,107,45,6.2f,.63f,13,0,.9f),        // Heavy tank
            new Profile(320,28,13,6.1f,1.4f,2),               // Patrol boat
            new Profile(720,51,17,8.8f,1.05f,6),               // Air defense ship
            new Profile(135,11,21,5.8f,2.15f),                 // Recon drone
            new Profile(355,56,22,6.8f,2.3f,4,0,.8f),           // Attack helicopter
        };
        static readonly Profile[] Guns={
            new Profile(0,45,20,5,0),
            new Profile(0,85,80,8,0,0,3,1),
            new Profile(0,50,20,7,0),
            new Profile(0,110,60,9,0)
        };
        static Profile Weapon(WarActor a) => a.Kind>=0?Units[a.Kind]:
            a.Building>=Turret?Guns[a.Building-Turret]:default;
        public static float Range(int kind) => kind>=0&&kind<Units.Length ? Units[kind].Range : 0;
        public static float MinRange(int kind) => kind>=0&&kind<Units.Length ? Units[kind].Min : 0;
        public static int Durability(int kind,int level)
        {
            if(kind==Command)return 1000+500*level;
            if(kind<=Airfield)return 300+300*level;
            if(kind<=Radar)return 200+200*level;
            if(kind==Wall)return 50+150*level;
            if(kind==Gate)return 100+200*level;
            return 250+250*level;
        }

        WarActor Actor(int id)=>id>0&&id<=Actors.Count?Actors[id-1]:null;
        public int Health(int unitId)=>ReadHealth(unitId,false);
        public int GuardHealth(int unitId)=>ReadHealth(unitId,true);

        public int SupportHealth(int seat,int index,int column=0)=>ReadHealth(index+1,false,seat+1,column);

        int ReadHealth(int id,bool enemy,int support=0,int column=0)
        {
            foreach(var a in Actors)
                if(a.Support==support && a.SupportColumn==column && a.UnitId==id && (support!=0||a.Enemy==enemy) && a.Kind>=0)
                    return (100*a.Hp+a.MaxHp-1)/a.MaxHp;
            // Includes reserves that did not travel into the battle area.
            return 100;
        }

        WarActor Add(int kind,bool enemy,float x,float y)
        {
            int hp=kind>=0?Units[kind].Hp:380;
            var a=new WarActor{ Id=Actors.Count+1, Kind=kind, Enemy=enemy, X=x,Y=y,
                HomeX=x,HomeY=y,DirX=enemy?-1:1,Heading=enemy?(float)Math.PI:0,
                Hp=hp,MaxHp=hp,Range=Range(kind),Ready=5+Actors.Count%11 };
            Actors.Add(a);
            return a;
        }
        WarActor Build(int kind,int level,float x,float y,int width=1,int height=1,bool enemy=true)
        {
            var a=Add(-1,enemy,x,y);
            a.Building=kind; a.Level=level; a.Width=width; a.Height=height;
            a.MaxHp=a.Hp=Durability(kind,level);
            a.Range=Weapon(a).Range;
            return a;
        }

        WarActor AddUnit(WarUnit unit,bool enemy,int slot,float x,float y)
        {
            var a=Add(unit.Kind,enemy,x,y);
            a.UnitId=unit.Id; a.XP=unit.XP; a.Order=unit.Order; a.Slot=slot;
            // ReadHealth rounds up. Round down on contact deployment to
            // prevent a wounded column healing at each new interception.
            a.Hp=Math.Min(a.MaxHp,(a.MaxHp*Math.Max(1,unit.Health)+(FieldClash?0:99))/100);
            if(Raid && !enemy)
            {
                a.DirX=0; a.DirY=-1; a.Heading=-(float)Math.PI/2;
                a.DelayAir=a.Domain==2 && a.Order==WaitAA;
                if(a.DelayAir)a.Active=false;
            }
            return a;
        }

        void Objective(WarActor a,int hp)
        {
            a.Objective=true; GoalActor=a.Id;
            a.Hp=a.MaxHp=hp;
        }

        public static WarCombat Start(WarRun r,List<WarBuilding> buildings=null,List<WarUnit> guards=null,int? fieldCell=null)
        {
            int mission=ObjectiveType(r);
            var b=new WarCombat{Mission=mission, Raid=IsRaid(mission),
                FieldCell=fieldCell??(r.Practice?0:WarCover.Battlefield(r.X,r.Y)),
                Seed=90217+mission*193+r.Site*313};
            if(mission==14&&(guards??r.Guards) is {Count:>0} opponent)
            {
                // Real columns meet in the open. The scripted ambush and its
                // roadblocks are still used for a contract with no opponent.
                b.Duel=true;
                b.Limit=45;
                b.DeployContact(r.Squad,false);
                b.DeployContact(opponent,true);
                bool ships=b.Actors.Exists(a=>a.Domain==1);
                bool ground=b.Actors.Exists(a=>a.Domain==0);
                b.GoalX=11.5f;
                b.GoalY=ships?(ground?6.5f:1.5f):9.5f;
                return b;
            }
            b.Limit=mission==10?45:mission==14?60:mission==4||mission==7||mission==2||mission==15?120:
                b.Raid || mission==5||mission==6||mission==12 ?150:90;
            b.Deploy(r.Squad,false);
            if(b.Raid)b.SetRaid(buildings,guards);
            else b.SetField(guards);
            b.AssignEscorts();
            b.UpdatePower();
            return b;
        }

        void SetRaid(List<WarBuilding> buildings,List<WarUnit> guards)
        {
            GoalX=12; GoalY=9;
            if(buildings!=null)
            {
                foreach(var s in buildings)
                {
                    if(s.Level<=0)continue;
                    int width=WarData.Width(s),height=WarData.Height(s);
                    var a=Build(s.Kind,s.Level,s.X+(width-1)*.5f,s.Y+(height-1)*.5f,width,height);
                    a.Priority=s.Priority;
                    if(s.Kind==Command)
                    {
                        GoalX=a.X; GoalY=Math.Min(19,s.Y+height);
                        Objective(a,a.MaxHp);
                    }
                }
            }
            if(GoalActor==0)
            {
                Objective(Build(Command,1,12,7,3,3),1500);
                Build(1,1,8.5f,7.5f,2,2);
                Build(Generator,1,14.5f,9.5f,2,2);
                Build(Turret,1,9.5f,11.5f,2,2);
                Build(Mortar,1,14.5f,11.5f,2,2).Priority=1;
                for(int i=7;i<=16;i++)if(i!=11&&i!=12)Build(Wall,1,i,13);
                Build(Gate,1,11.5f,13,2);
                Add(Infantry,true,11,11);
            }
            if(guards==null)return;
            int n=0;
            foreach(var g in guards)
            {
                if(g.Kind==Transport||g.Kind==Airlift)continue;
                int x=(int)GoalX+(n%3-1)*2, y=WarData.Domain(g.Kind)==1?-2:(int)GoalY+2;
                if(WarData.Domain(g.Kind)==0)FindSpace(ref x,ref y);
                var a=AddUnit(g,true,-1,x,y);
                a.Order=Advance;
                if(a.Domain==2)
                {
                    a.DelayAir=true;
                    a.Active=false;
                    a.Ready=Hz*(n+1);
                }
                n++;
            }
        }

        void SetField(List<WarUnit> opponent)
        {
            Wave=1;
            if(Mission==4) GoalY=2;
            if(Mission==3||Mission==10){GoalX=5;GoalY=10;}
            if(Mission==0||Mission==4||Mission==7)
            {
                var a=Add(Mission==4?Transport:-1,false,1,GoalY);
                Objective(a,Mission==4?610:345);
            }
            if(Mission==3||Mission==10)
                Objective(Build(Radar,1,GoalX,GoalY,1,1,false),Mission==10?460:750);
            if(Mission==2||Mission==5||Mission==6||Mission==12)
                Objective(Build(Command,1,GoalX+1.5f,GoalY,2,2),Mission==2?400:Mission==5?375:Mission==6?620:880);

            // Concrete roadblocks offer a flanking path and conceal direct fire.
            if(Mission!=4 && Mission!=5)
            {
                Build(Wall,1,10,7,1,1,false).UnitId=-1;
                Build(Wall,1,12,12,1,1,false).UnitId=-1;
            }
            if(opponent!=null && opponent.Count>0)
            {
                Duel=true;
                Deploy(opponent,true);
                return;
            }
            switch(Mission)
            {
                case 0:
                    Add(Infantry,true,10,8);
                    Add(Infantry,true,13,11);
                    break;
                case 1:
                    Add(Infantry,true,18,8);
                    Add(Infantry,true,16,11);
                    Add(Infantry,true,20,10);
                    break;
                case 3: case 10:
                    Wave=0; Reinforce();
                    break;
                case 4:
                    Add(Boat,true,13,1);
                    Build(CoastGun,1,18,5).Hp=275;
                    break;
                case 5:
                    Build(CoastGun,1,15,5).Hp=290;
                    Add(Infantry,true,19,8);
                    Add(Infantry,true,17,10);
                    break;
                case 7:
                    Build(AntiAir,1,14,7).Hp=190;
                    Add(Infantry,true,14,10);
                    Add(Infantry,true,19,8);
                    break;
                case 14:
                    Add(Infantry,true,10,9);
                    Add(Infantry,true,12,11);
                    break;
                case 15:
                    // Both emplacements remain functional until destroyed. No
                    // capture squad or ground occupation is required.
                    GoalX=16;GoalY=9;
                    Objective(Build(AntiAir,1,14,8),215);
                    Objective(Build(Mortar,1,18,11),315);
                    Add(Infantry,true,17,10);
                    Add(Carrier,true,19,7);
                    break;
                case 16:
                    // The column crosses the road from south to north. Escort
                    // units screen the western flank of the unarmed truck.
                    GoalX=14;GoalY=4;
                    Objective(Add(-1,true,14,18),295);
                    Add(Infantry,true,13,16).Order=Escort;
                    Add(Carrier,true,13,18).Order=Escort;
                    break;
                default:
                    Add(Infantry,true,17,9);
                    Add(Infantry,true,18,11);
                    Add(Tank,true,15,8);
                    if(Mission==6||Mission==12)
                    {
                        Build(CoastGun,1,18,5);
                        Add(Carrier,true,17,6);
                        Add(Jet,true,20,4);
                    }
                    if(Mission==12)
                    {
                        Add(Tank,true,15,11);
                        Build(Turret,1,17,12);
                    }
                    break;
            }
        }

        void Reinforce()
        {
            if(Duel || Mission!=3 && Mission!=10)return;
            if(Wave>0 && (Mission==10 || Wave>=3 || Ticks<Wave*Hz*30))return;
            Wave++;
            Add(Infantry,true,19,8+Wave);
            if(Mission==3)
            {
                Add(Infantry,true,20,12-Wave);
                if(Wave>1)Add(Wave==2?Carrier:Tank,true,21,9);
                if(Wave==3) Add(Infantry,true,19,7);
            }
        }
    }
}
