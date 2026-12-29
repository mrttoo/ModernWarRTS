using UnityEngine;

namespace Coast
{
    public sealed partial class Battle
    {
        // Distances are grid cells. A tight turn costs speed and a faster
        // aircraft needs a larger radius for the same lateral acceleration.
        internal const float JetMinimum = 2.48f*Rules.MovementScale, JetAcceleration = 2.2f, JetBrake = 3.6f;
        internal const float JetTurn = 88f, JetRoll = 248f;
        internal const float LaunchCos = .78801075f; // 38 degrees on either side of the nose

        // A leg runs to the opposite end of the patrol area, even if a target
        // crosses behind us. Switch legs only once per pass and commit to the bank.
        void PlanFlight(FighterUnit jet)
        {
            float center=jet.hold?Mathf.Clamp(jet.start.x,5.1f,StageHex.Width-4.1f):StageHex.MidX;
            float span=jet.hold?2.2f:5.1f;
            if((jet.pos.x-center)*jet.leg>=span)
            {
                jet.bankSign=jet.leg*(jet.pos.y<4.5f?1:-1);
                jet.leg=-jet.leg;
            }
            if(jet.dir.x*jet.leg>.72f)jet.bankSign=0;

            FighterUnit chase = null, lockOn = null;
            float best = float.MaxValue, bestLock = float.MaxValue;
            foreach (var other in Units)
            {
                if (!other.alive || !other.enemy || !Rules.CanAttack(Kind.Fighter, other.kind)) continue;
                var line = other.pos - jet.pos;
                float distance = line.magnitude;
                float facing = Vector2.Dot(jet.dir, line) / Mathf.Max(.001f, distance);
                float score = distance + 1.6f * (1 - facing) - (jet.target == other ? .65f : 0);
                if (!jet.hold && other.spotted && line.x*jet.leg>1.25f && score<best)
                {
                    chase=other;
                    best=score;
                }
                if (!other.spotted || distance < .65f || distance > jet.range || facing < LaunchCos || score >= bestLock) continue;
                bestLock = score;
                lockOn = other;
            }

            // Offset outbound and return lanes. A shot of opportunity never
            // reverses the flight path or interrupts the current turn.
            float home=Mathf.Clamp(jet.start.y,1.25f,7.75f);
            float lane=jet.leg>0?home:home+(home<4.5f?3.6f:-3.6f);
            float forward=Mathf.Max(3.5f,span-(jet.pos.x-center)*jet.leg);
            if(chase!=null)
            {
                var intercept=chase.pos+(chase.moving?chase.dir*(chase.spec.speed*Rules.MovementScale*.33f):Vector2.zero);
                lane=Mathf.Clamp(intercept.y,.6f,8.3f);
                forward=Mathf.Max(2.6f,(intercept.x-jet.pos.x)*jet.leg);
            }
            jet.course=new Vector2(jet.leg,Mathf.Clamp((lane-jet.pos.y)/forward,-.84f,.84f));
            if (jet.target != lockOn) jet.aimTick = Ticks + 2;
            jet.target = lockOn;
            jet.status = jet.bankSign!=0 ? "선회" : chase==null ? "초계" : "요격";
            if (lockOn != null) TryFire(jet, lockOn);
        }

        static void Fly(FighterUnit jet)
        {
            float angle = Vector2.SignedAngle(jet.dir, jet.course);
            if(jet.bankSign!=0)angle=jet.bankSign*Mathf.Abs(angle);
            float limit = Mathf.Min(JetTurn, 305f / jet.airspeed);
            float demand = Mathf.Clamp(angle * 3.35f, -limit, limit);
            jet.turnRate = Mathf.MoveTowards(jet.turnRate, demand, JetRoll / Hz);
            float cruise = (jet.hold ? 3.15f : jet.spec.speed)*Rules.MovementScale;
            float speed = Mathf.Lerp(cruise, JetMinimum, Mathf.Abs(jet.turnRate) / JetTurn);
            jet.airspeed = Mathf.MoveTowards(jet.airspeed, speed,
                (speed > jet.airspeed ? JetAcceleration : JetBrake) / Hz);
            float turn = jet.turnRate * Mathf.Deg2Rad / Hz;
            float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
            var d = jet.dir;
            jet.dir = new Vector2(d.x * c - d.y * s, d.x * s + d.y * c).normalized;
            jet.pos += jet.dir * (jet.airspeed / Hz);
            jet.moving = true;
        }
    }
}