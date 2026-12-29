using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    sealed partial class StageView
    {
        // Reservations, weapon range and travel time belong to the simulation.
        // Steer the visible formation within that route, including between snapshots.
        struct FormationMotion
        {
            public Vector3 previous,position,velocity,axis;
            public Vector3 route,travel;
            public float radius,weight,maxStep;
            public int link;
        }

        readonly List<Actor> movingActors=new();
        readonly List<(Actor a,Actor b)> nearby=new();
        readonly Dictionary<Vector2Int,int> bins=new();
        const float BinWidth=3.4f;

        static float TravelHeading(ref FormationMotion m,Vector3 step,float dt)
        {
            // Keep the final route bearing while the unit straightens after a pass.
            if(m.velocity.sqrMagnitude==0)return Heading(m.route);
            float speed=m.velocity.magnitude;
            var forward=m.velocity/speed;
            if(Vector3.Dot(m.route,forward)<.99f)m.travel=m.velocity;
            m.route=forward;

            // Average the final displacement, including clearance, across simulation ticks.
            // A small forward bias prevents a single contact from flipping the vehicle.
            m.travel=Vector3.Lerp(m.travel,step/dt,1-Exp(-dt*13));
            float along=Max(speed*.4f,Vector3.Dot(m.travel,forward));
            float across=m.travel.x*forward.z-m.travel.z*forward.x;
            float offset=Atan2(across,along)*Rad2Deg;
            return Heading(forward)+Clamp(offset,-65,65);
        }

        void PlanMotion(Actor actor,Vector3 anchor,float dt)
        {
            var u=actor.campaignUnit;
            ref var m=ref actor.motion;
            var start=actor.deployed?m.position:anchor;
            var delta=anchor-start;
            bool flying=u.kind==Kind.Fighter;
            if(flying)
            {
                // Keep the jet's turn radius and speed. Clear traffic vertically.
                m.velocity=new Vector3(Cos(actor.patrol.Heading*Deg2Rad),0,-Sin(actor.patrol.Heading*Deg2Rad))*4.6f;
                m.position=anchor;
                m.position.y=Lerp(start.y,anchor.y,1-Exp(-dt*3));
            }
            else
            {
                m.velocity=u.next==null?Vector3.zero:(u.next.center-u.tile.center)*
                    ((float)Battle.Hz/u.Duration);
                m.velocity.y=0;
                // Allow room for turning without snapping to a new formation slot.
                m.maxStep=Min(.10f,Max(1.25f,m.velocity.magnitude*1.5f)*dt);
                m.position=start+Vector3.ClampMagnitude(delta*(1-Exp(-dt*20)),m.maxStep);
            }
            m.previous=start;
            m.weight=u.next!=null?1f:.26f;
            m.radius=u.kind switch
            {
                Kind.Infantry or Kind.Medic=>.41f,
                Kind.Heli=>.74f,Kind.Drone=>.53f,Kind.Fighter=>.68f,
                Kind.Frigate or Kind.Escort=>.285f,Kind.Boat=>.25f,
                Kind.Heavy or Kind.Rocket or Kind.Artillery or Kind.Destroyer=>.65f,
                Kind.Raider or Kind.Mortar or Kind.Repair=>.535f,
                _=>.60f
            };
            float spine=u.kind switch {Kind.Frigate or Kind.Escort=>.49f,Kind.Boat=>.35f,_=>0};
            m.axis=spine==0?Vector3.zero:new Vector3(Cos(actor.heading*Deg2Rad),0,-Sin(actor.heading*Deg2Rad))*spine;
            movingActors.Add(actor);
        }

        void SpaceFormation(float dt)
        {
            bins.Clear();
            nearby.Clear();
            // Build a short neighbor list once, not an all-pairs scan per pass.
            for(int i=0;i<movingActors.Count;i++)
            {
                var a=movingActors[i];
                ref var m=ref a.motion;
                var cell=new Vector2Int(FloorToInt(m.position.x/BinWidth),FloorToInt(m.position.z/BinWidth));
                for(int x=cell.x-1;x<=cell.x+1;x++)
                for(int z=cell.y-1;z<=cell.y+1;z++)
                {
                    if(!bins.TryGetValue(new Vector2Int(x,z),out int j))continue;
                    for(;j>=0;j=movingActors[j].motion.link)
                    {
                        var b=movingActors[j];
                        if(a.campaignUnit.Air!=b.campaignUnit.Air)continue;
                        var r=m.position-b.motion.position;
                        r.y=0;
                        if(r.sqrMagnitude>BinWidth*BinWidth)continue;
                        if(a.kind==Kind.Fighter||b.kind==Kind.Fighter)
                        {
                            ClearFlight(a,b,r,dt);
                            continue;
                        }
                        if(a.campaignUnit.Air&&Abs(m.position.y-b.motion.position.y)>.78f)continue;
                        nearby.Add((a,b));
                    }
                }
                m.link=bins.TryGetValue(cell,out int head)?head:-1;
                bins[cell]=i;
            }
            if(dt>0)
                foreach(var pair in nearby)SteerPair(pair.a,pair.b,dt);
            // Repeat for chains of contacts. No transform is published until the
            // whole group is solved, so picking, aiming and effects see one pose.
            for(int pass=0;pass<8;pass++)
            {
                bool contact=false;
                foreach(var pair in nearby)contact|=Separate(pair.a,pair.b);
                if(!contact)break;
            }
            foreach(var a in movingActors)
            {
                ref var m=ref a.motion;
                // All neighbors share the same displacement budget, even when paused.
                if(a.deployed&&a.kind!=Kind.Fighter)
                    m.position=m.previous+Vector3.ClampMagnitude(m.position-m.previous,m.maxStep);
                if(!a.deployed||!m.previous.Equals(m.position)||Rules.Sea(a.kind))
                    a.T.position=m.position;
            }
        }

        static void ClearFlight(Actor a,Actor b,Vector3 r,float dt)
        {
            if(a.kind!=Kind.Fighter||(b.kind==Kind.Fighter&&a.campaignUnit.id<b.campaignUnit.id))
            {
                (a,b)=(b,a);
                r=-r;
            }
            ref var high=ref a.motion;
            ref var low=ref b.motion;
            var velocity=high.velocity-low.velocity;
            float lead=Clamp(-Vector3.Dot(r,velocity)/Max(.01f,velocity.sqrMagnitude),0,.4f);
            float gap=high.radius+low.radius;
            if((r+velocity*lead).sqrMagnitude>gap*gap)return;
            float rise=low.position.y+.85f-high.position.y;
            if(rise>0)high.position.y+=r.sqrMagnitude<gap*gap?rise:Min(rise,dt*3.5f);
        }

        static float ReachOn(ref FormationMotion m,Vector3 normal)=>
            m.radius+Abs(Vector3.Dot(m.axis,normal));

        void SteerPair(Actor a,Actor b,float dt)
        {
            // A tile swap already has a curved lane in StrategyOffset. A second
            // lateral push would fight that curve on each approach frame.
            var first=a.campaignUnit;
            var second=b.campaignUnit;
            if(first.next==second.tile&&second.next==first.tile&&
               StackSize(first.tile,first.Air)==2&&StackSize(second.tile,second.Air)==2)return;
            ref var x=ref a.motion;
            ref var y=ref b.motion;
            var v=x.velocity-y.velocity;
            if(v.sqrMagnitude<.001f)return;
            var r=x.previous-y.previous;
            r.y=0;
            var forward=v.normalized;
            float ahead=-Vector3.Dot(r,forward);
            if(ahead<=0||ahead>2.8f)return;
            var side=new Vector3(forward.z,0,-forward.x);
            float offset=Vector3.Dot(r,side);
            // Pass on the nearer side. Exactly opposing traffic keeps right.
            if(offset<-.035f)side=-side;
            float width=ReachOn(ref x,side)+ReachOn(ref y,side)+.05f;
            float need=width-Abs(offset);
            if(need<=0)return;
            float lead=Clamp01((2.8f-ahead)/1.8f);
            float shift=Min(need*lead*lead*(3-2*lead),dt*2.6f);
            var correction=side*(shift/(x.weight+y.weight));
            x.position+=correction*x.weight;
            y.position-=correction*y.weight;
        }

        static bool Separate(Actor a,Actor b)
        {
            ref var x=ref a.motion;
            ref var y=ref b.motion;
            var r=x.position-y.position;
            r.y=0;
            float distance=r.magnitude;
            var before=x.previous-y.previous;
            before.y=0;
            var normal=distance>.0001f?r/distance:before.sqrMagnitude>.0001f?before.normalized:Vector3.right;
            // A correction from a third neighbor must never exchange the two
            // centres in one frame. Project back onto the original contact side.
            if(Vector3.Dot(before,normal)<0)
            {
                normal=before.normalized;
                distance=Vector3.Dot(r,normal);
            }
            float depth=ReachOn(ref x,normal)+ReachOn(ref y,normal)-distance;
            if(depth<=.0001f)return false;
            // A long ship can clear another along its beam even if their
            // longitudinal projections overlap.
            BeamGap(x.axis,r,ref x,ref y,ref normal,ref depth);
            BeamGap(y.axis,r,ref x,ref y,ref normal,ref depth);
            if(depth<=.0001f)return false;
            var step=normal*(depth/(x.weight+y.weight));
            x.position+=step*x.weight;
            y.position-=step*y.weight;
            return true;
        }

        static void BeamGap(Vector3 axis,Vector3 r,ref FormationMotion a,ref FormationMotion b,
            ref Vector3 normal,ref float depth)
        {
            if(axis.sqrMagnitude==0)return;
            var beam=new Vector3(-axis.z,0,axis.x).normalized;
            float d=Vector3.Dot(r,beam);
            float gap=ReachOn(ref a,beam)+ReachOn(ref b,beam)-Abs(d);
            if(gap>=depth)return;
            normal=d<0?-beam:beam;
            depth=gap;
        }
    }
}
