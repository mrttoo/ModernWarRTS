using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Coast.Hud;

namespace Coast
{
    sealed partial class StageView
    {
        const float WreckLifetime=15;
        readonly List<Vector3> contactVertices=new();

        // Retain substantial parts of the original model, not the small hot chips.
        // A heavy hull should land closer to the blast than the loose fittings.
        void KeepWreckage(int first,Kind kind)
        {
            var profile=Rules.BlastFor(kind);
            for(int rank=0;rank<3;rank++)
            {
                Fragment best=null;
                float volume=0;
                for(int i=first;i<flying;i++)
                {
                    var f=debris[i];
                    if(f.weight>0)continue;
                    var size=f.filter.sharedMesh.bounds.size;
                    float v=size.x*size.y*size.z;
                    if(v<=volume)continue;
                    volume=v;
                    best=f;
                }
                if(best==null)break;
                best.weight=rank==0?1f:rank==1?.65f:.36f;
                best.life=WreckLifetime-rank*.68f;
                best.fireScale=WreckFireScale(profile);
                best.fireSeconds=profile.FireSeconds*best.weight;
                best.vel=Vector3.Scale(best.vel,new Vector3(1-.72f*best.weight,
                    1-.19f*best.weight,1-.72f*best.weight));
            }
        }

        // Settle the rotated mesh against the terrain only once, so an upturned
        // piece of armour doesn't hover on the sphere used for the bounce.
        void SettleWreck(Fragment f,float ground)
        {
            f.ground=ground;
            f.filter.sharedMesh.GetVertices(contactVertices);
            var axis=Vector3.Scale(Quaternion.Inverse(f.rotation)*Vector3.up,f.scale);
            float bottom=0;
            foreach(var v in contactVertices)bottom=Min(bottom,Vector3.Dot(axis,v-f.offset));
            f.center.y=ground-bottom*.88f;
        }

        // Use the tank as the visual baseline. Keep the silhouette readable at map scale.
        static float WreckFireScale(Rules.BlastProfile profile)=>.65f+.07f*profile.FireDamage(Kind.Infantry,0);

        void DrawWreck(Fragment f,Vector3 p,float age,float remaining)
        {
            var screen=cam.WorldToViewportPoint(p);
            if(screen.z<0||screen.x<-.1f||screen.x>1.1f||screen.y<-.3f||screen.y>1.1f)return;
            bool far=projection.Level(p,1.12f,1)==2;
            bool primary=f.weight==1;
            float size=f.hull?Clamp(f.scale.x*1.22f,.81f,1.55f):Clamp(f.radius*5+.48f,.7f,1.25f)*f.weight;
            float phase=f.axis.x*6+f.axis.z*4;
            if(!far)
            {
                var mark=new Vector3(p.x,f.ground+.026f,p.z);
                float radius=(f.hull?.58f*f.scale.x:f.radius*1.7f+.17f)*remaining;
                pen.Ring(mark,radius,0,Hex(0x211B20,.39f*remaining),.39f*remaining,11);
                pen.Ring(mark,radius*.69f,0,Hex(0x140E12),.49f*remaining,9);
            }
            if(!primary&&(far||f.weight<.5f))return;
            // The damage clock starts at impact, before fragments settle.
            float left=f.fireSeconds-(age+f.contact);
            float fire=SmoothStep(0,1,age/.24f)*SmoothStep(0,1,left/1.2f);
            float smoke=SmoothStep(0,1,1+left/(primary?3.5f:2f));
            if(f.hull)
            {
                p+=f.seat*remaining;
                if(!far&&age<.55f)TurretBurst(p,age,size,phase);
            }
            DrawFireAndSmoke(p,age,size*f.fireScale,phase,primary,far,fire,smoke);
        }

        void DrawFireAndSmoke(Vector3 p,float age,float size,float phase,bool primary,bool far,float fire,float smoke)
        {
            if(smoke<=0)return;

            // Smoke puffs grow and drift in the same wind as impact smoke.
            int count=far?5:primary?12:7;
            float travel=far?1.45f:1.85f;
            for(int i=0;i<count;i++)
            {
                float t=Repeat(age/travel+i/(float)count,1);
                if(t*travel>age)continue;
                float spin=phase+i*2.4f+t*.93f;
                var drift=new Vector3(-.58f*t*t+.14f*t*Sin(spin),.18f+1.84f*t,.12f*Cos(spin*1.6f));
                var q=p+drift*size;
                float r=(.104f+.265f*t)*size*(1+.17f*Cos(spin*2));
                float opacity=smoke*SmoothStep(0,1,t*5)*SmoothStep(1,0,(t-.36f)/.64f);
                var tint=Color.Lerp(Hex(i%2==0?0x151216:0x251F20),Hex(0x504F56),t);
                tint.a=opacity*(primary?.96f:.78f);
                if(far)pen.MapSmoke(q,r,tint);
                else pen.Puff(q,r,spin,tint);
            }

            DrawFlames(p,age,size,phase,primary,far,fire);
        }

        void DrawFlames(Vector3 p,float age,float size,float phase,bool primary,bool far,float fire)
        {
            if(fire<=0)return;
            float flicker=.87f+.09f*Sin(age*16+phase)+.06f*Cos(age*31+phase);
            float strength=fire*flicker;
            var source=p+Vector3.up*(.06f*size);
            if(far){pen.MapFlash(source+Vector3.up*(.12f*size),size*.25f*strength);return;}
            if(primary)Illuminate(source+Vector3.up*.21f,.37f*strength);
            pen.Glow(source,.58f*size,Hex(0xFF5305,.56f*strength));
            for(int i=0;i<5;i++)
            {
                float a=phase+i*2.4f;
                var spot=source+Radial(a)*(i==4?0:.126f*size);
                float wave=Sin(a*4+age*12)+.55f*Cos(a*7+age*21);
                float height=(i==4?.59f:.39f)+wave*.109f;
                pen.Flame(spot,size*(.108f+.018f*wave)*fire,size*height*strength,
                    size*.079f*Sin(age*9+a),fire);
            }
            for(int j=0;j<4;j++)
            {
                float t=Repeat(age*(1.06f+.13f*j)+j*.27f,1);
                var ember=source+size*new Vector3(.17f*Sin(phase+j*5+t*4)-.23f*t*t,
                    .17f+t*(.75f+.073f*j),.13f*Cos(phase+j*7));
                pen.Chip(ember,.02f*size,phase+t*9,Hex(0xFFBE37,strength*(1-t)));
            }
        }
    }

    sealed partial class Signals
    {
        // A curved tongue with a bright core, in the existing transparent batch.
        internal void Flame(Vector3 basePoint,float width,float height,float lean,float alpha)
        {
            var shoulder=basePoint+up*(height*.31f)-right*(lean*.35f);
            var tip=basePoint+up*height+right*lean;
            var span=right*width;
            var bottom=basePoint-up*(width*.56f);
            Quad(bottom,shoulder-span,tip,shoulder+span,Hex(0xFF4405,.87f*alpha));
            Quad(bottom,shoulder-span*.69f,Vector3.Lerp(shoulder,tip,.59f),
                shoulder+span*.69f,Hex(0xFF9A0A,.98f*alpha));
            Tri(basePoint-span*.46f,basePoint+span*.46f,shoulder+up*(height*.12f),Hex(0xFFF59C,alpha));
        }
    }
}
