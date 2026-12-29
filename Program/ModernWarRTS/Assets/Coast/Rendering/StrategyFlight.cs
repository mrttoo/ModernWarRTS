using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    // Work in map coordinates (east, south). The assigned hex stays responsible
    // for movement reservations, visibility and weapon range.
    internal struct FighterPatrol
    {
        const float LongAxis=3.85f, ShortAxis=2.28f;
        float east,south;
        Vector2 position,anchor,course;
        float yaw,rate,speed,lift,travel;
        int hand;
        public float Heading=>yaw*Rad2Deg;
        public float Bank=>rate/1.8f;
        public float Throttle=>Clamp01(speed/4.6f);
        public Vector3 Position=>new Vector3(position.x,lift,-position.y);

        public void Advance(int id,Vector3 station,bool moving,float dt,StrategyMatch match)
        {
            var next=new Vector2(station.x,-station.z);
            if(hand==0)
            {
                east=(match.Columns-.5f)*1.7320508f;
                south=(match.Rows-1)*1.5f;
                position=anchor=next;
                // Give nearby aircraft separate initial headings and heights.
                hand=(id&1)==0?1:-1;
                var inward=new Vector2(east*.5f,south*.5f)-position;
                yaw=Atan2(inward.y,inward.x)+.56f*Sin(id*2.4f);
                speed=3.7f;
                lift=2.06f;
            }

            // Substep steering even at double speed. Never drag the jet sideways
            // when the centre of its patrol changes or a new order reverses it.
            int steps=CeilToInt(Min(dt,.5f)*60);
            if(steps==0)return;
            float step=Min(dt,.5f)/steps;
            if(moving&&next!=anchor)course=(next-anchor).normalized;
            for(int i=1;i<=steps;i++)
            {
                var center=Vector2.Lerp(anchor,next,i/(float)steps);
                center.x=Clamp(center.x,LongAxis+.3f,east-LongAxis-.3f);
                center.y=Clamp(center.y,ShortAxis+1.48f,south-ShortAxis-.52f);
                travel=Lerp(travel,moving?1:0,1-Exp(-step*4));
                Follow(center,step);
            }
            anchor=next;
            float altitude=1.96f+.09f*(id%3)+.19f*Abs(Bank)+.08f*Sin(yaw*2+id);
            lift=Lerp(lift,altitude,1-Exp(-dt*3));
        }

        void Follow(Vector2 center,float dt)
        {
            // Steer toward a point ahead on the ellipse. The chord determines
            // the turn radius, so the ends bank harder than the long passes.
            Vector2 r=position-center;
            float angle=r.sqrMagnitude<.12f?yaw:Atan2(r.y/ShortAxis,r.x/LongAxis);
            angle+=hand*.82f;
            // Close on a moving station instead of spiralling behind it.
            float intercept=Max(travel,Clamp01((r.magnitude-4.2f)/1.6f));
            var target=center+new Vector2(LongAxis*Cos(angle),ShortAxis*Sin(angle))*(1-.87f*intercept);
            // Lead the moving station on long runs. Fade the lead near the
            // shoreline so a turn at a corner still has room to roll out.
            float room=Min(Min(center.x,east-center.x),Min(center.y,south-center.y));
            target+=course*(travel*Clamp(room-4.2f,0,2.6f));
            var line=target-position;
            float error=Atan2(line.y,line.x)-yaw;
            float demand=2*speed*Sin(error)/Clamp(line.magnitude,.75f,3.4f);
            if(Cos(error)<0)
            {
                float turn=Abs(rate)>.25f?Sign(rate):hand;
                demand=(Abs(Sin(error))<.35f?turn:Sign(Sin(error)))*1.8f;
            }
            // Bank back toward the board before the next turn could carry us
            // off the coast. Keep turning instead of clamping the jet in place.
            var ahead=position+new Vector2(Cos(yaw),Sin(yaw))*(speed*.67f);
            if(ahead.x<0||ahead.x>east||ahead.y<.55f||ahead.y>south)
            {
                var inside=new Vector2(Clamp(ahead.x,2,east-2),Clamp(ahead.y,3,south-2))-ahead;
                float side=Sin(Atan2(inside.y,inside.x)-yaw);
                float turn=Abs(rate)>.25f?Sign(rate):hand;
                demand=(Abs(side)<.36f?turn:Sign(side))*1.8f;
            }
            rate=MoveTowards(rate,Clamp(demand,-1.8f,1.8f),dt*5.2f);
            float catchup=Clamp01(-Vector2.Dot(r,course)/3);
            float cruise=Lerp(4.6f,Lerp(2.95f,5.25f,catchup),travel*Clamp01(room-4.2f));
            cruise=Lerp(cruise,2.85f,Abs(Bank));
            speed=MoveTowards(speed,cruise,dt*(cruise>speed?2.4f:3.6f));
            yaw+=rate*dt;
            position+=new Vector2(Cos(yaw),Sin(yaw))*(speed*dt);
        }
    }
}