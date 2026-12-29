using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        Transform suspension;
        MeshFilter[] wheels;
        const float Span=.56f, Radius=.09f, Circuit=2*Span+2*PI*Radius;
        const int Links=40, Frames=32;
        internal const float TrackPitch=Circuit/Links,TrackRun=Span,TrackOffset=.18f;
        // Two shoe pitches advance a wheel by one spoke. Share the phase meshes
        // across both sides, all tracked chassis, ranks and factions.
        const int MidFrames=8;
        static readonly Mesh[] beltFrames=new Mesh[Frames+MidFrames];
        static Mesh TrackFrame(float distance,bool medium=false)
        {
            int count=medium?MidFrames:Frames;
            int frame=FloorToInt(Repeat(distance*Links/(2*Circuit),1)*count)%count;
            int index=frame+(medium?Frames:0);
            if(!beltFrames[index])
            {
                var g=new ModelGeometry();
                Belt(g,frame/(float)count,medium);
                beltFrames[index]=g.Build("Track phase "+index);
            }
            return beltFrames[index];
        }
        static void Belt(ModelGeometry m,float phase,bool medium)
        {
            m.Side(0,.137f,0x121621,(-.37f,.052f),(-.32f,.138f),(.32f,.138f),(.37f,.052f),(.29f,-.038f),(-.29f,-.038f));
            m.Side(.07f,.013f,0x262938,(-.351f,.055f),(-.317f,.121f),(.317f,.121f),(.351f,.055f),(.276f,-.022f),(-.276f,-.022f));
            for(int i=0;i<5;i++)
            {
                float x=(i-2)*.135f,y=i==0||i==4?.057f:.046f;
                if(!medium)m.Wheel(x,y,phase);
                else
                {
                    m.Rod(new(x,y,.071f),new(x,y,.088f),.062f,Alloy,7);
                    m.Rod(new(x,y,.087f),new(x,y,.095f),.043f,Steel,7);
                }
            }
            for(int i=0;i<Links;i++)
            {
                // Bottom run travels backwards in chassis space. Each pad lies
                // tangent to the two straight runs or one of the sprockets.
                float d=Repeat((i+phase*2)*Circuit/Links,Circuit);
                bool top=d>=Circuit*.5f;
                if(top)d-=Circuit*.5f;
                float a=Clamp((d-Span)/Radius,0,PI);
                float s=top?-1:1;
                var c=new Vector2(s*(Span*.5f-Min(Span,d)-Radius*Sin(a)),.058f-s*Radius*Cos(a));
                var along=new Vector2(Cos(a),-Sin(a))*.019f;
                var across=new Vector2(Sin(a),Cos(a))*.009f;
                if(medium)
                {
                    if(top&&a==0)continue;
                    var p=c-along-across;var q=c+along-across;var r=c+along+across;var t=c-along+across;
                    m.Side(0,.166f,i%2==0?0x424B62:0x2B3141,(p.x,p.y),(q.x,q.y),(r.x,r.y),(t.x,t.y));
                    continue;
                }
                m.TrackShoe(c,along,-s*across,i%2==0?0x424B62:0x2B3141);
            }
        }
        void Roll(float distance,float radians)
        {
            if(detailTier==2)return;
            for(int i=0;i<2;i++)
            {
                Mesh next=TrackFrame(distance+(i==0?-TrackOffset:TrackOffset)*radians,detailTier==1);
                if(wheels[i].sharedMesh!=next)wheels[i].sharedMesh=next;
            }
        }
    }
}
