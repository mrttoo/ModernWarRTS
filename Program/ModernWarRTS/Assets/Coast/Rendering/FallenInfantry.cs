using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        const float BodyLifetime=12f;
        sealed class FallenSquad
        {
            internal UnitModel model;
            internal UnitModel.Casualty[] members;
            internal int seed;
            internal bool blast,settled;
            internal float birth;
        }
        readonly List<FallenSquad> casualties=new();

        void StartInfantryFall(Actor actor,float birth,int seed,bool blast)
        {
            if(actor.effectOwned)return;
            actor.effectOwned=true;
            if(casualties.Count>=24)RemoveCasualty(0);
            casualties.Add(new FallenSquad{model=actor.model,birth=birth,seed=seed,blast=blast});
        }

        void RemoveCasualty(int i)
        {
            var root=casualties[i].model.Root;
            root.SetActive(false);
            Object.Destroy(root);
            casualties.RemoveAt(i);
        }

        void ClearInfantryFalls()
        {
            for(int i=casualties.Count-1;i>=0;i--)RemoveCasualty(i);
        }

        void DrawInfantryFalls(float now,StrategyMatch match)
        {
            for(int i=casualties.Count-1;i>=0;i--)
            {
                var squad=casualties[i];
                float age=now-squad.birth;
                if(age<0)continue;
                if(age>=BodyLifetime){RemoveCasualty(i);continue;}
                if(squad.members==null)
                {
                    squad.members=squad.model.ReleaseEquipment(squad.blast,squad.seed);
                    foreach(var c in squad.members)
                    {
                        // Stop near a bank instead of leaving bodies above open water.
                        Vector3 Rest(Vector3 dest,float height)
                        {
                            float floor=GroundBelow(dest,match);
                            for(int j=0;j<4&&floor<0;j++)
                            {
                                dest=Vector3.Lerp(dest,c.hip,.39f);
                                floor=GroundBelow(dest,match);
                            }
                            if(match!=null&&TileBelow(dest,match) is {fort:Fortification.Crater} tile)
                            {
                                float r=Vector2.Distance(new Vector2(dest.x,dest.z),new Vector2(tile.center.x,tile.center.z));
                                floor+=r<.29f?Lerp(-.105f,-.07f,r/.29f):r<.53f?Lerp(-.07f,.08f,(r-.29f)/.24f):
                                    Lerp(.08f,0,(r-.53f)/.24f);
                            }
                            dest.y=floor+height*c.scale;
                            return dest;
                        }
                        c.landing=Rest(c.landing,.078f);
                        c.helmet.finish=Rest(c.helmet.finish,.066f);
                        c.rifle.finish=Rest(c.rifle.finish,.026f);
                    }
                }
                float fade=SmoothStep(0,1,(BodyLifetime-age)/1.25f);
                bool far=projection.Level(squad.model.Body.position,1.13f,1)==2;
                squad.model.SelectDetail(far?2:1);
                if(squad.settled&&fade>=1)continue;
                squad.settled=age>1.45f;
                for(int j=0;j<squad.members.Length;j++)
                {
                    var c=squad.members[j];
                    squad.model.Fall(c,j,squad.blast,age,fade);
                    float t=(age-c.flight)/.34f;
                    if(t<0||t>=1||far)continue;
                    var ground=c.landing-Vector3.up*(.055f*c.scale);
                    for(int k=0;k<5;k++)
                    {
                        float a=c.phase+k*2.4f;
                        var center=ground+c.scale*(Radial(a)*(.06f+.195f*t)+Vector3.up*(.096f*t));
                        pen.Puff(center,c.scale*(.052f+.067f*t),a+t,Hex(0xBC9A72,.54f*(1-t)));
                    }
                }
            }
        }
    }
}
