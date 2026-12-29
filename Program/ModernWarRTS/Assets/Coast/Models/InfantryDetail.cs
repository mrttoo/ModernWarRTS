using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Recessed lens with a deep housing, a metallic bezel and a catchlight.
        static void Optic(ModelGeometry m,Vector3 p,float r,int lens,int frame)
        {
            var f=Vector3.right*r;
            m.Rod(p-f*.6f,p+f*.18f,r,Ink,10);
            m.Ring(p,p+f*.42f,r*.96f,r*.72f,frame);
            m.Rod(p+f*.14f,p+f*.34f,r*.71f,lens,10,r*.62f);
            var q=p+f*.35f+new Vector3(0,.21f,-.22f)*r;
            m.Rod(q,q+f*.035f,r*.16f,Ice,8);
        }

        void InfantryRig(ModelGeometry m)
        {
            int canvas=enemy?Steel:0xBC874A;
            // Hinged night vision optics, reinforced face mask and split visor.
            foreach(int s in Signs)
            {
                Optic(m,new(.115f,.342f,s*.017f),.016f,glass,Steel);
                m.Rod(new(.089f,.34f,s*.018f),new(.111f,.342f,s*.017f),.017f,Ink,10);
                m.Pipe(.004f,shade,new(.117f,.296f,s*.062f),new(.129f,.291f,s*.052f),
                    new(.13f,.265f,s*.049f),new(.12f,.257f,s*.021f),new(.125f,.264f,0));
                m.Rod(new(.062f,.284f,s*.085f),new(.101f,.286f,s*.083f),.0035f,Ice,6);
                m.Rod(new(-.027f,.264f,s*.097f),new(-.027f,.264f,s*.114f),.027f,Rubber,10);
                m.Ring(new(-.027f,.264f,s*.112f),new(-.027f,.264f,s*.118f),.025f,.019f,Alloy);
                for(int j=-1;j<=1;j++)m.Box(-.027f,.264f+j*.008f,s*.115f,.026f,.003f,.004f,Steel);
                m.Pipe(.005f,Steel,new(-.054f,.279f,s*.107f),new(-.055f,.314f,s*.1f),
                    new(-.043f,.332f,s*.089f),new(-.004f,.336f,s*.089f));
                for(int j=0;j<4;j++)
                    m.Armor(-.038f+j*.022f,.334f,s*.089f,.015f,.017f,.01f,j==0?Gold:Ink,.002f);
                m.Armor(.084f,.242f,s*.042f,.047f,.038f,.038f,shade,.009f,.004f);
                Optic(m,new(.109f,.242f,s*.041f),.014f,Steel,Rubber);
                // Rear pack flap, seams, cinch buckles, utility pockets and bedroll.
                m.Armor(-.104f,.17f,s*.079f,.047f,.081f,.026f,canvas,.007f);
                m.Box(-.103f,.193f,s*.094f,.05f,.021f,.008f,enemy?Ink:0xE9B668);
                m.Box(-.103f,.178f,s*.096f,.014f,.022f,.006f,Steel);
                m.Box(-.103f,.179f,s*.1f,.007f,.01f,.003f,Gold);
                m.Ring(new(-.148f,.235f,s*.044f),new(-.148f,.235f,s*.055f),.028f,.023f,Ink);
                for(int j=0;j<2;j++)
                {
                    float x=-.031f+j*.063f;
                    m.Box(x,.109f,s*.102f,.015f,.035f,.006f,Ink);
                    m.Box(x,.109f,s*.106f,.011f,.009f,.004f,Alloy);
                }
                m.Armor(.068f,.172f,.034f*s,.031f,.062f,.043f,shade,.004f);
                m.Box(.085f,.18f,s*.034f,.007f,.021f,.036f,paint);
                m.Box(.089f,.17f,s*.034f,.004f,.012f,.011f,Alloy);
            }
            m.Rod(new(-.148f,.235f,-.075f),new(-.148f,.235f,.075f),.024f,enemy?Steel:0x8A7242,12);
            m.Armor(.103f,.241f,0,.04f,.039f,.069f,Ink,.012f,.003f);
            for(int i=-1;i<=1;i++)m.Box(.124f,.24f+i*.008f,0,.006f,.003f,.041f,Alloy);
            m.Armor(.123f,.274f,0,.01f,.023f,.009f,shade,.002f);
            // Painted crown stripe follows the helmet, leaving the rim free.
            for(int i=0;i<12;i++)
            {
                Vector3 Band(float a)=>new(.002f+.103f*Cos(a),.301f+.084f*Sin(a),0);
                float a=.62f+i*.18f;
                var p=Band(a);var q=Band(a+.18f);
                m.Side(0,.024f,enemy?Garnet:Porcelain,(p.x,p.y-.005f),(p.x,p.y+.002f),(q.x,q.y+.002f),(q.x,q.y-.005f));
            }
        }

        void CarbineDetail(ModelGeometry m)
        {
            Optic(m,new(.158f,.04f,-.029f),.016f,glass,Steel);
            m.Ring(new(.099f,.039f,-.029f),new(.11f,.039f,-.029f),.018f,.012f,Ink);
            m.Drum(.132f,.055f,-.029f,.009f,.01f,Steel,8);
            m.Side(-.029f,.035f,Ink,(.116f,-.012f),(.151f,-.012f),(.167f,-.071f),(.134f,-.076f));
            m.Side(-.029f,.039f,Steel,(.131f,-.067f),(.167f,-.061f),(.17f,-.073f),(.134f,-.078f));
            m.Barrel(new(.269f,.007f,-.029f),new(.302f,.007f,-.029f),.016f,Ink,Alloy,8);
            foreach(int s in Signs)
            {
                m.Armor(.013f,.008f,s*.12f,.064f,.042f,.011f,shade,.006f);
                Rank(m,.013f,.009f,s*.127f,.025f);
                m.Armor(.194f,.005f,-.029f+s*.022f,.079f,.027f,.012f,Steel,.004f);
                for(int i=0;i<5;i++)m.Box(.165f+i*.014f,.006f,-.029f+s*.029f,.007f,.018f,.004f,Ink);
                for(int i=0;i<3;i++)m.Box(.278f+.008f*i,.007f,-.029f+s*.016f,.004f,.011f,.003f,Steel);
                m.Rod(new(.068f,.008f,-.029f+s*.021f),new(.068f,.008f,-.029f+s*.026f),.005f,Alloy,6);
                var elbow=new Vector3(.031f,-.037f,s*.096f);
                m.Armor(elbow.x,elbow.y,elbow.z,.062f,.05f,.064f,shade,.011f,.004f);
            }
            m.Box(.096f,.012f,-.053f,.036f,.012f,.006f,Alloy);
            m.Box(.096f,.012f,-.057f,.029f,.007f,.003f,Ink);
        }
    }
}
