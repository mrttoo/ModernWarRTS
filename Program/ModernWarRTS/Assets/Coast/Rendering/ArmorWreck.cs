using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        readonly List<Color32> wreckColors=new();

        void BreakArmor(Actor actor,float birth,int seed)
        {
            var model=actor.model;
            var profile=Rules.BlastFor(actor.kind);
            float phase=seed*1.37f;
            var direction=Radial(phase);
            Fragment Freeze(bool upper)
            {
                var f=AcquireFragment();
                if(!f.snapshot)f.snapshot=new Mesh{name="Burnt armour"};
                model.WreckMesh(f.snapshot,upper,wreckColors);
                f.filter.sharedMesh=f.snapshot;
                var pivot=upper?model.TurretPivot:model.Body;
                f.scale=pivot.lossyScale;
                f.rotation=pivot.rotation;
                f.offset=upper?new Vector3(.055f,.114f,0):Vector3.zero;
                f.center=pivot.TransformPoint(f.offset);
                f.birth=birth;
                f.life=WreckLifetime;
                f.axis=direction;
                f.radius=(upper?.156f:.24f)*f.scale.x;
                f.fireScale=WreckFireScale(profile);
                f.fireSeconds=profile.FireSeconds;
                return f;
            }

            var hull=Freeze(false);
            hull.hull=hull.resting=true;
            hull.weight=1;
            hull.contact=0;
            hull.ground=hull.center.y;
            hull.seat=model.TurretPivot.position-hull.center;

            // The complete gun mount cartwheels out, then loses angular
            // momentum on the first bounce and rolls onto its side.
            var top=Freeze(true);
            top.tower=true;
            top.weight=.42f;
            float side=Sin(phase*3.1f)<0?-1:1;
            top.axis=(top.rotation*new Vector3(.32f*Cos(phase),.38f,side)).normalized;
            top.spin=308+52*Cos(phase*4);
            top.vel=direction*(1.08f+.23f*Cos(phase*2.3f))+Vector3.up*(6.1f+.36f*Sin(phase))
                +actor.T.right*(.32f*actor.move);
            top.landing=Quaternion.Euler(0,top.rotation.eulerAngles.y+side*83,0)*
                Quaternion.AngleAxis(side*72,Vector3.right);
        }

        void TurretBurst(Vector3 p,float age,float size,float phase)
        {
            float t=age/.55f;
            float heat=1-t*t;
            var tip=p+Vector3.up*(size*(.39f+.56f*Sin(PI*t)));
            pen.Glow(p,.61f*size,Hex(0xFF7D15,.8f*heat));
            pen.Flame(p,.19f*size*heat,tip.y-p.y,.08f*Sin(phase+12*t),heat);
            for(int i=0;i<9;i++)
            {
                float a=phase+i*2.4f;
                var q=p+size*(Radial(a)*t*(.35f+.21f*Sin(a*4))+
                    Vector3.up*t*(2.2f+.61f*Cos(a*5)-1.1f*t));
                pen.Wisp(Vector3.Lerp(p,q,.72f),q,.018f*size,Hex(0xFF7723,heat));
                pen.Chip(q,.026f*size,a+t*8,Hex(0xFFDF6B,heat));
            }
        }

        void DrawThrownTurret(Fragment f,Vector3 p,float age,float impact)
        {
            if(projection.Level(p,1.12f,1)==2)return;
            if(age<.56f)
            {
                float heat=1-age/.56f;
                var basePoint=p-f.rotation*Vector3.Scale(f.offset,f.scale);
                pen.Glow(basePoint,.21f*f.scale.x,Hex(0xFF6B10,.84f*heat));
                pen.Wisp(basePoint-f.vel*(.055f*heat),basePoint,.067f*f.scale.x,Hex(0xFFAE33,heat));
            }
            if(f.contact<0||impact>.31f)return;
            float t=impact/.31f;
            var ground=new Vector3(p.x,p.y-f.radius+.035f,p.z);
            for(int i=0;i<6;i++)
            {
                var q=ground+Radial(i*2.4f+f.axis.z)*(.19f+.36f*t)+Vector3.up*(.16f*t);
                pen.Puff(q,.06f+.108f*t,i+t,Hex(0xBE956A,.66f*(1-t)));
            }
        }
    }
}
