using System.Collections.Generic;
using UnityEngine;
using static Coast.Hud;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        struct Sample
        {
            public float birth;
            public Vector3 left,right;
        }
        sealed class Wake
        {
            public readonly Sample[] path=new Sample[24];
            public int head,count;
            public float last=-5;
        }
        void Slipstream(Actor a,FighterUnit unit)
        {
            Transform body=a.model.Body;
            if(unit.kind==Kind.Drone)return;
            if(unit.kind==Kind.Heli)
            {
                var rotor=a.model.Rotor;
                // Fading blade tips describe a sweep between frames.
                for(int k=0;k<4;k++)
                {
                    float start=k*PI*.5f;
                    var prev=rotor.TransformPoint(.653f*Cos(start),.013f,.653f*Sin(start));
                    for(int i=1;i<=7;i++)
                    {
                        float angle=start+.111f*i;
                        var end=rotor.TransformPoint(.653f*Cos(angle),.013f,.653f*Sin(angle));
                        pen.Line(prev,end,.036f,Hex(unit.enemy?0xFF5F32:0xFFDF61,.36f-i*.05f),true);
                        prev=end;
                    }
                }
                bool sea=Field.Sea&&unit.pos.y<.62f;
                for(int i=0;i<14;i++)
                {
                    float t=Repeat(playTime*1.55f+i*.618f,1);
                    float angle=i*2.4f-playTime*1.41f;
                    Vector3 dir=new(Cos(angle),0,Sin(angle));
                    var q=a.T.position+dir*(.35f+.49f*t);
                    q.y=.042f+.058f*t;
                    pen.Puff(q,.035f+.07f*t,angle,Hex(sea||Snow?0xC9FAFF:0xFFDA96,.28f*Sin(t*PI)));
                }
                return;
            }
            a.wake??=new Wake();
            var w=a.wake;
            const float interval=.024f;
            float now=playTime;
            if(now-w.last>.32f)w.count=0;
            const float z=.56f;
            var centre=body.TransformPoint(-.452f,.048f,0);
            var span=body.TransformVector(0,0,z);
            var current=new Sample{left=centre-span,right=centre+span,birth=now};
            for(int side=0;side<2;side++)
            {
                var prior=side==0?current.left:current.right;
                for(int i=1;i<=w.count;i++)
                {
                    var s=w.path[(w.head-i+w.path.Length)%w.path.Length];
                    float age=(now-s.birth)/.49f;
                    if(age>=1)break;
                    var point=side==0?s.left:s.right;
                    float fade=(1-age)*(1-age);
                    pen.Line(prior,point,.013f+.026f*age,
                        Hex(0xBDF8FF,(.29f+.55f*Abs(a.bank))*fade),true);
                    prior=point;
                }
            }
            if(now-w.last>=interval)
            {
                w.path[w.head]=current;
                w.head=(w.head+1)%w.path.Length;
                w.count=Min(w.count+1,w.path.Length);
                w.last=now;
            }
        }

        struct GroundMark
        {
            public Vector3 p,forward;
            public float birth,scale;
            public int index,member;
            public StrategyTile tile;
            public bool enemy;
        }
        readonly Queue<GroundMark> tracks=new(512);

        // Sample every link or foot that crossed the ground between the two
        // rendered poses, including on fast-forward and network updates.
        void PrintJourney(Actor a,Vector3 start,float heading,float distance,float scale,StrategyMatch match=null)
        {
            float travel=a.distance-distance;
            var end=a.T.position;
            if(travel<=0||travel>1.5f||(end-start).sqrMagnitude>2.25f)return;
            bool boot=a.kind is Kind.Infantry or Kind.Medic;
            float pitch=boot?UnitModel.Stride*.5f:UnitModel.TrackPitch;
            int members=boot?a.model.Marchers:1;
            for(int i=0;i<members;i++)
            {
                float offset=boot?i*UnitModel.MarchOffset*UnitModel.Stride:-UnitModel.TrackRun;
                int first=FloorToInt((distance+offset)/pitch)+1;
                int last=FloorToInt((a.distance+offset)/pitch);
                for(int index=first;index<=last;index++)
                {
                    float t=Clamp01((index*pitch-offset-distance)/travel);
                    var p=Vector3.Lerp(start,end,t);
                    float size=Lerp(scale,a.T.localScale.x,t);
                    var forward=Quaternion.Euler(0,LerpAngle(heading,a.heading,t),0)*Vector3.right;
                    if(boot)
                    {
                        var sole=a.model.MarchLanding(i,index);
                        p+=size*(forward*sole.x+Vector3.Cross(forward,Vector3.up)*sole.z);
                    }
                    var contact=boot?p:p-forward*(UnitModel.TrackRun*.5f*size);
                    var tile=match==null?null:TileBelow(contact,match);
                    if(match!=null&&(tile==null||tile.sea||tile.terrain==GroundType.Bridge||
                        tile.fort==Fortification.Crater))continue;
                    float ground=tile!=null?tile.center.y:GroundBelow(contact,null);
                    if(ground<-.03f)continue;
                    p.y=ground+.024f;
                    tracks.Enqueue(new GroundMark{p=p,forward=forward,birth=playTime,scale=size,
                        index=index,member=boot?i:-1,tile=tile,enemy=match!=null&&a.campaignUnit.team!=match.LocalTeam});
                }
            }
        }

        void DrawTracks(StrategyMatch match=null)
        {
            // Convert elapsed simulation time to the menu column's distance.
            // A halt stops new contacts while old tracks and dust fade in place.
            const float speed=.84f;
            while(tracks.Count>0&&(playTime-tracks.Peek().birth)*speed>=2.95f)tracks.Dequeue();
            bool snow=match!=null?match.Region==2:Snow;
            foreach(var s in tracks)
            {
                float age=(playTime-s.birth)*speed;
                if(match!=null)
                {
                    if(!ShipView&&!mapFootprint.Contains(new Vector2(s.p.x,s.p.z)))continue;
                    if(s.enemy&&!match.GroundVisible(s.tile))continue;
                    if(s.tile.fort==Fortification.Crater)continue;
                }
                bool small=match!=null&&!ShipView&&MapScale*s.scale<50;
                if(s.member<0)TreadStamp(s.p,s.forward,s.scale,s.index,age,snow,small);
                else if(age<2.41f)BootStamp(s.p,s.forward,s.scale,s.index,s.member,age,snow,small);
            }
        }
    }
}
