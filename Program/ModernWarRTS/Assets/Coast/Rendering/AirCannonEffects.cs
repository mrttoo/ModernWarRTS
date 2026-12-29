using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        // A burst is visual only. The simulation still resolves one attack.
        struct AirRound
        {
            public int shooter,contact,index;
            public Kind victim;
            public bool jet,flak,hybrid,enemy,missed,water,plate,arrived;
            public float time,seed,flight,groundY;
            public Vector3 start,goal,axis;
        }
        readonly List<AirRound> airRounds=new(64);

        void StartAirBurst(Actor a,int id,float now,Vector3 target,int contact,Kind victim,bool missed,bool enemy)
        {
            bool jet=a.kind==Kind.Fighter;
            if(jet)
            {
                // Missiles can turn after launch. A fixed cannon cannot.
                var muzzle=a.model.AutocannonTip;
                if(Vector3.Dot(a.model.Body.right,(target-muzzle).normalized)<Battle.LaunchCos)return;
                now+=.095f; // Let the missile clear the nose first.
            }
            bool flak=a.kind is Kind.AA or Kind.Hybrid;
            int count=flak?UnitModel.FlakRounds:7;
            for(int i=0;i<count;i++)
                airRounds.Add(new AirRound{shooter=id,contact=contact,index=i,time=now+i*(flak?UnitModel.VolleyDelay:.05f),
                    goal=target,victim=victim,jet=jet,flak=flak,hybrid=a.kind==Kind.Hybrid,
                    enemy=enemy,missed=missed,seed=id*2.14f+now*3.5f+i*2.4f});
        }

        bool LaunchRound(ref AirRound r,Actor a,StrategyMatch match)
        {
            r.start=r.flak?a.model.FlakTip(r.index):a.model.AutocannonTip;
            var p=r.goal;
            if(!r.missed&&r.contact!=0&&present.Contains(r.contact))
            {
                var target=actors[r.contact];
                p=target.T.position+Vector3.up*(Height(r.victim)*(r.flak&&Rules.Air(r.victim)?.15f:.36f));
                // Lead a fast crossing target once, then keep the shell ballistic.
                if(r.flak&&r.victim==Kind.Fighter)
                {
                    float speed=match==null?target.move*Rules.Get(Kind.Fighter).speed:target.patrol.Throttle*4.6f*Rules.MovementScale;
                    p+=target.T.right*(speed*FlakFlight(r.start,p));
                }
            }
            if(r.hybrid)
            {
                // Resolve the selected barrel again after aiming at the live
                // contact. Previously fired rounds keep their original vectors.
                a.model.AimFlak(p);
                r.start=a.model.FlakTip(r.index);
            }
            var line=p-r.start;
            if(r.jet&&Vector3.Dot(a.model.Body.right,line.normalized)<.62f)return false;
            line.y=0;
            line.Normalize();
            var side=Vector3.Cross(line,Vector3.up);
            if(r.hybrid&&!Rules.Air(r.victim))
            {
                float spread=r.missed?.055f:.22f;
                p+=side*((r.index-2.5f)*spread)+line*(.10f*Sin(r.seed));
                var tile=match==null?null:TileBelow(p,match);
                r.groundY=tile?.center.y??GroundBelow(p,match);
                r.water=tile!=null?tile.terrain==GroundType.Water:r.groundY<0;
                r.plate=!r.missed&&!r.water&&r.index==3&&Rules.Armor(r.victim);
                if(r.plate)p-=line*.43f;
                else p.y=r.groundY+.04f;
            }
            else if(r.flak)
            {
                float offset=(r.index-2.5f)*.19f;
                p+=side*(offset+.079f*Sin(r.seed))+Vector3.up*(.17f*Cos(r.seed))+line*(.18f*Sin(r.seed*2));
            }
            else if(Rules.Air(r.victim))
                p+=side*(.13f*Sin(r.seed))+Vector3.up*(.09f*Cos(r.seed));
            else
            {
                // Walk the burst forward. Sample every impact separately so
                // one burst can cross a shoreline.
                bool ship=Rules.Sea(r.victim);
                r.plate=r.index==3&&!r.missed&&(Rules.Armor(r.victim)||ship);
                if(r.plate)p-=line*.33f;
                else
                {
                    p+=line*((r.index-3)*(ship?.55f:.39f))+side*(.11f*Sin(r.seed));
                    if(ship)p+=side*.46f;
                    var tile=match==null?null:TileBelow(p,match);
                    float ground=tile?.center.y??GroundBelow(p,match);
                    r.water=tile!=null?tile.terrain==GroundType.Water||ship&&tile.terrain==GroundType.Bridge:ground<0;
                    p.y=(r.water&&match!=null?-.14f:ground)+.04f;
                }
            }
            r.goal=p;
            r.axis=(p-r.start).normalized;
            r.flight=r.flak?FlakFlight(r.start,p):Clamp(Vector3.Distance(p,r.start)/26,.105f,.27f);
            if(r.jet&&r.index==0)CombatAudio?.Fire(Kind.Heli,r.shooter+a.shot,r.start);
            return true;
        }

        void DrawAirBursts(float now,StrategyMatch match)
        {
            for(int i=airRounds.Count-1;i>=0;i--)
            {
                var r=airRounds[i];
                float t=now-r.time;
                if(t<0)continue;
                var a=present.Contains(r.shooter)?actors[r.shooter]:null;
                float lifetime=r.flak?FlakLife:.49f;
                if(t>=r.flight+lifetime||r.flight==0&&(a==null||!LaunchRound(ref r,a,match)))
                {
                    airRounds[i]=airRounds[airRounds.Count-1];
                    airRounds.RemoveAt(airRounds.Count-1);
                    continue;
                }
                bool far=projection.Level(r.start,1.1f,1)==2;
                bool visible=match==null||ShipView||mapFootprint.Contains(new Vector2(r.start.x,r.start.z));
                if(r.flak)
                {
                    DrawFlak(ref r,a,t,visible,far,match);
                    airRounds[i]=r;
                    continue;
                }
                if(visible&&t<.065f&&a!=null)
                {
                    float f=1-Pow(t/.065f,2);
                    var tip=a.model.AutocannonTip;
                    var core=tip+r.axis*(.115f*f);
                    if(far)pen.MapFlash(core,.18f*f);
                    else
                    {
                        Illuminate(core,.26f*f);
                        pen.Glow(core,.34f*f,Hex(0xFF7210,.82f*f));
                        pen.Ray(tip+r.axis*(.44f*f),tip,.082f*f,Hex(0xFF9110,f));
                        pen.Burst(core,.157f*f,Hex(0xFFAD18,f),7,r.seed,.39f);
                        pen.Burst(core,.088f*f,Hex(0xFFFFD9,f),5,-r.seed,.55f);
                    }
                }
                if(visible&&!far&&t<.43f)
                {
                    float f=t/.43f;
                    var drift=new Vector3(-.18f,.38f,.12f)+Radial(r.seed)*.16f;
                    var smoke=r.start+r.axis*(.11f+.31f*(1-Exp(-7*f)))+drift*f;
                    pen.Puff(smoke,.046f+.165f*f,r.seed+f,Hex(0xB6BFCB,.63f*(1-f)));
                }
                float age=t-r.flight;
                if(age<.016f)
                {
                    var tip=Vector3.Lerp(r.start,r.goal,t/r.flight);
                    BulletStreak(r.start,tip,r.enemy,far,far?1.15f:1.65f);
                }
                if(age>=0&&age<.47f)
                {
                    bool air=Rules.Air(r.victim);
                    if(!r.arrived&&match!=null&&!r.jet&&r.index==3&&age<.25f)
                        CombatAudio?.Hit(r.missed?Kind.Infantry:r.victim,r.goal,false,false,(int)r.seed,
                            r.water||r.plate&&Rules.Sea(r.victim));
                    r.arrived=true;
                    if(match==null||ShipView||mapFootprint.Contains(new Vector2(r.goal.x,r.goal.z)))
                    {
                        if(r.water)StrafeSplash(r,age,far);
                        else if(!air||!r.missed&&r.index==3)
                            RifleImpact(new Blast{p=r.goal,target=r.plate||air?r.victim:Kind.Infantry,
                                groundY=r.goal.y-(air||r.plate?.32f:.04f),snow=match==null?Snow:match.Region==2,
                                incoming=Atan2(r.axis.z,r.axis.x),seed=r.seed},age,far);
                    }
                }
                airRounds[i]=r;
            }
        }

        void StrafeSplash(in AirRound r,float age,bool far)
        {
            var p=r.goal;
            p.y+=.39f*SeaWaves.Height(p,clock);
            float f=age/.47f,fade=1-f*f;
            pen.Ring(p,.065f+.41f*f,.042f*fade,Hex(0xD3FBFF,.85f*fade),.06f*fade,far?10:18);
            float lift=(1-Exp(-16*f))*fade;
            var spread=new Vector3(r.axis.x,0,r.axis.z)*(.24f*lift);
            var crest=p+spread+Vector3.up*(lift*(.75f+.15f*Cos(r.seed)));
            pen.WaterJet(p,crest,spread,.114f*(1-.69f*f),fade);
            if(far)return;
            for(int i=0;i<8;i++)
            {
                float a=r.seed+2.4f*i;
                var v=Radial(a)*.53f+Vector3.up*(2.27f+.65f*Sin(3*a));
                var drop=p+f*(v-Vector3.up*(3*f));
                if(drop.y<=p.y)continue;
                var tail=drop-(v-Vector3.up*(6*f))*Min(f,.09f);
                pen.Wisp(tail,drop,.022f,Hex(0x9CE6FF,.94f*fade));
                pen.Puff(drop,.028f*fade,a,Hex(0xF3FFFF,fade));
            }
        }
    }
}
