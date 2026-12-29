using UnityEngine;

namespace Coast
{
    internal sealed partial class ModelGeometry
    {
        // Extrude a profile across the front of a gate, or along a fold of cloth.
        public void Profile(Vector3 origin,Vector3 across,Vector3 up,Vector3 depth,int color,
            params (float x,float y)[] points)
        {
            var a=new Vector3[points.Length];
            var b=new Vector3[points.Length];
            for(int i=0;i<a.Length;i++)
            {
                a[i]=origin+across*points[i].x+up*points[i].y-depth*.5f;
                b[i]=a[i]+depth;
            }
            Join(a,b,color);
        }
    }

    public sealed partial class UnitModel
    {
        const int Brass=0xFFBE32, Gilt=0xFFDF79, Wine=0x770E29, Crimson=0xD71D35,
            Snow=0xF4FDFF, SlateBlue=0x314A69, Glacier=0x91C3DE, Frost=0x45C9F6;
        bool Winter=>Kit==2;

        void FitEquipment()
        {
            string set=Winter?"Arctic ":"Commander ";
            if(soldiers!=null)
            {
                for(int i=0;i<soldiers.Length;i++)
                    Part(torsos[i],set+"uniform",new Vector3(0,-.111f,0),Uniform);
                // Keep the flag clear of the other two helmets. Portraits use only the leader.
                int bearer=parts!=null&&soldiers.Length>1?1:0;
                Part(torsos[bearer],set+"mast",Vector3.zero,m=>Mast(m,SquadFlag));
                Hoist(torsos[bearer],SquadFlag);
                if(Kit==1)FitCapes();
            }
            else if(suspension)
            {
                Part(suspension,set+"applique armor",Vector3.zero,Plating);
                Hoist(suspension,HullFlag);
            }
            else if(kind is Kind.Frigate or Kind.Escort or Kind.Boat)
            {
                Part(body,set+"bulwarks",Vector3.zero,Bulwarks);
                Hoist(body,SternFlag);
            }
            else if(kind is Kind.Fighter or Kind.Heli or Kind.Drone)
                Part(body,set+"airframe",Vector3.zero,AirKit);
        }

        void Uniform(ModelGeometry m)
        {
            if(kind==Kind.Medic)
            {
                // Keep the medical markings above both the hood and the officer's cap.
                m.Drum(0,.398f,0,.084f,.014f,Snow,10);
                m.Box(0,.41f,0,.122f,.012f,.039f,MedicalGreen);
                m.Box(0,.41f,0,.039f,.012f,.122f,MedicalGreen);
                foreach(int s in Signs)
                {
                    m.Box(0,.352f,.121f*s,.074f,.061f,.011f,Snow);
                    m.Box(0,.352f,.13f*s,.056f,.016f,.008f,MedicalGreen);
                    m.Box(0,.352f,.13f*s,.016f,.052f,.008f,MedicalGreen);
                }
            }
            if(Winter)
            {
                m.Armor(-.008f,.156f,0,.15f,.129f,.186f,0xBED3E2,.028f,.008f);
                m.Dome(-.028f,.298f,0,.105f,.098f,.117f,Snow,10,4);
                m.Armor(-.085f,.233f,0,.09f,.169f,.219f,Snow,.029f,-.008f);
                m.Rod(new(-.156f,.254f,-.119f),new(-.156f,.254f,.119f),.041f,Glacier,9);
                foreach(int s in Signs)
                {
                    m.Rod(new(-.156f,.254f,.055f*s),new(-.156f,.254f,.071f*s),.044f,SlateBlue,8);
                    m.Armor(-.105f,.176f,.09f*s,.076f,.083f,.051f,SlateBlue,.009f);
                    m.Armor(-.108f,.191f,.093f*s,.081f,.043f,.056f,Snow,.009f);
                    m.Box(-.111f,.192f,.122f*s,.034f,.024f,.009f,SlateBlue);
                    m.Armor(-.025f,.151f,.108f*s,.079f,.068f,.023f,Glacier,.008f);
                    m.Box(-.025f,.15f,.121f*s,.028f,.013f,.009f,SlateBlue);
                    m.Armor(.012f,.19f,.098f*s,.114f,.077f,.064f,Snow,.015f,.007f);
                    if(!m.Far)for(int i=0;i<6;i++)
                    {
                        float a=i*.52f;
                        float r=.035f+.008f*(i%2);
                        m.Dome(.106f*Mathf.Cos(a)-.016f,.221f+i*.013f,s*(.111f*Mathf.Sin(a)+.009f),
                            r,r*.89f,r,i%2==0?Snow:0xDBEFF6,6,3,-1.4f);
                    }
                }
                m.Armor(.057f,.312f,0,.153f,.023f,.196f,SlateBlue,.012f);
                m.Armor(.057f,.327f,0,.148f,.013f,.191f,Snow,.012f);
            }
            else
            {
                m.Drum(.002f,.321f,0,.114f,.028f,Wine,12,.124f);
                m.Drum(.002f,.338f,0,.125f,.011f,Brass,12);
                m.Drum(.002f,.363f,0,.125f,.04f,Crimson,12,.103f);
                m.Drum(.002f,.385f,0,.104f,.007f,Gilt,12);
                m.Drum(.002f,.39f,0,.088f,.006f,Crimson,12);
                m.Armor(.102f,.304f,0,.092f,.018f,.176f,Ink,.019f);
                m.Drum(.122f,.338f,0,.024f,.046f,Brass,6,.014f);
                foreach(int s in Signs)
                {
                    m.Armor(-.018f,.204f,.096f*s,.125f,.046f,.073f,Brass,.016f);
                    m.Armor(-.018f,.228f,.096f*s,.094f,.015f,.049f,Crimson,.01f);
                    if(m.Full)for(int i=0;i<5;i++)
                        m.Drum(-.06f+i*.021f,.183f,.13f*s,.008f,.056f,Gilt,5);
                }
            }
        }

        void Plating(ModelGeometry m)
        {
            Mast(m,HullFlag);
            int rim=Winter?SlateBlue:Brass;
            int panel=Winter?Snow:Crimson;
            foreach(int s in Signs)
            {
                float z=s*.286f;
                m.Side(z,.05f,rim,(-.407f,.209f),(-.34f,.306f),(.31f,.306f),(.4f,.212f),(.32f,.125f),(-.335f,.125f));
                int count=m.Far?1:Winter?5:3;
                float len=.665f/count;
                for(int i=0;i<count;i++)
                {
                    float x=-.33f+(i+.5f)*len;
                    m.Armor(x,.218f,z,len-.009f,.151f,.089f,panel,.013f,.012f,.006f,-.024f);
                    if(m.Far)continue;
                    if(Winter)
                    {
                        m.Box(x+.019f,.181f,s*.33f,len*.49f,.064f,.007f,i%2==0?Glacier:SlateBlue);
                        m.Box(x-.01f,.245f,s*.325f,len*.39f,.058f,.007f,0x95AFC2);
                    }
                    else foreach(int dir in Signs)
                        m.Side(s*.331f,.009f,Gilt,(x,.16f),(x+.08f*dir,.26f),(x+.036f*dir,.26f),(x,.214f));
                    if(m.Full)foreach(int dir in Signs)
                        m.Rod(new(x+len*.34f*dir,.268f,s*.316f),new(x+len*.34f*dir,.268f,s*.336f),.009f,Ink,6);
                }
                m.Armor(-.05f,.309f,s*.234f,.601f,.02f,.133f,rim,.014f);
                for(int i=0;i<3;i++)
                    m.Armor(-.25f+i*.20f,.327f,s*.235f,.184f,.023f,.115f,Winter&&i==1?Glacier:panel,.012f,.007f);
            }
            var front=new Vector3(.441f,.156f,0);
            var slope=new Vector3(-.124f,.177f,0);
            var depth=new Vector3(.028f,.02f,0);
            m.Profile(front,Vector3.forward,slope,depth,rim,(-.1f,0),(.1f,0),(.154f,1),(-.154f,1));
            m.Profile(front+depth*.46f,Vector3.forward,slope,depth*.38f,panel,
                (-.092f,.09f),(.092f,.09f),(.13f,.91f),(-.13f,.91f));
            foreach(int s in Signs)
                m.Profile(front+depth*.74f,Vector3.forward,slope,depth*.25f,Winter?Frost:Gilt,
                    (0,.18f),(.108f*s,.74f),(.055f*s,.74f),(0,.48f));
        }

        void Bulwarks(ModelGeometry m)
        {
            Mast(m,SternFlag);
            foreach(int s in Signs)
            {
                m.Armor(-.135f,.079f,.207f*s,1.096f,.146f,.045f,Winter?SlateBlue:Brass,.01f);
                for(int i=0;i<5;i++)
                {
                    float x=-.559f+.21f*i;
                    m.Side(s*.231f,.036f,Winter?(i%2==0?Snow:Glacier):Crimson,
                        (x-.11f,.024f),(x-.077f,.141f),(x+.113f,.141f),(x+.081f,.024f));
                    if(!m.Far)foreach(int d in Signs)
                        m.Side(s*.251f,.01f,Winter?SlateBlue:Gilt,(x-.05f,.082f+d*.042f),
                            (x+.034f,.082f),(x+.092f,.082f),(x+.008f,.082f+d*.042f));
                }
                m.Plan(.17f,.055f,Winter?Snow:Brass,(.349f,.18f*s),(.35f,.239f*s),(.763f,.089f*s),(.71f,.039f*s));
            }
        }

        void AirKit(ModelGeometry m)
        {
            int panel=Winter?Snow:Crimson;
            int rim=Winter?Frost:Brass;
            foreach(int s in Signs)
            {
                if(kind==Kind.Fighter)
                {
                    m.Plan(.069f,.028f,panel,(-.409f,.19f*s),(-.428f,.474f*s),(-.338f,.474f*s),(.012f,.19f*s));
                    m.Plan(.088f,.014f,rim,(-.31f,.19f*s),(-.409f,.474f*s),(-.37f,.474f*s),(-.18f,.19f*s));
                    if(Winter)
                    {
                        // Insulated wingtip tanks with capped noses and retaining bands.
                        float tip=.586f*s;
                        m.Rod(new(-.542f,.056f,tip),new(-.201f,.056f,tip),.062f,Snow,8);
                        m.Rod(new(-.201f,.056f,tip),new(-.11f,.056f,tip),.062f,Glacier,8,.012f);
                        m.Rod(new(-.542f,.056f,tip),new(-.593f,.056f,tip),.062f,SlateBlue,8,.033f);
                        for(int i=0;i<2;i++)
                            m.Rod(new(-.465f+i*.163f,.056f,tip),new(-.437f+i*.163f,.056f,tip),.066f,SlateBlue,8);
                    }
                    else
                    {
                        m.Side(.55f*s,.046f,rim,(-.492f,.046f),(-.55f,.179f),(-.472f,.179f),(-.295f,.046f));
                        m.Side(.55f*s,.054f,Wine,(-.474f,.062f),(-.524f,.162f),(-.477f,.162f),(-.343f,.062f));
                        m.Side(.124f*s,.046f,Crimson,(-.492f,.096f),(-.557f,.314f),(-.457f,.314f),(-.228f,.096f));
                        m.Side(.124f*s,.052f,Brass,(-.557f,.315f),(-.457f,.315f),(-.419f,.278f),(-.547f,.278f));
                    }
                }
                else
                {
                    float z=(kind==Kind.Heli?.135f:.083f)*s;
                    m.Side(z,.052f,panel,(-.166f,.067f),(.011f,.059f),(.084f,-.056f),(-.131f,-.042f));
                    m.Side(z,.063f,rim,(-.126f,.072f),(-.072f,.072f),(-.018f,-.046f),(-.066f,-.046f));
                    if(Winter)
                    {
                        for(int j=0;j<3;j++)
                            m.Armor(-.118f+j*.068f,.019f,z+s*.035f,.062f,.119f,.043f,
                                j==1?SlateBlue:Glacier,.009f,.003f);
                        if(kind==Kind.Heli)
                        {
                            float ski=.168f*s;
                            foreach(int d in Signs)
                                m.Rod(new(.042f+.143f*d,-.099f,s*.075f),new(.042f+.143f*d,-.237f,ski),.023f,SlateBlue,6);
                            m.Side(ski,.087f,Snow,(-.235f,-.262f),(.253f,-.262f),(.345f,-.194f),(.231f,-.22f),(-.207f,-.22f));
                            m.Box(.005f,-.262f,ski,.478f,.016f,.091f,Frost);
                        }
                    }
                    else
                    {
                        m.Armor(-.064f,.036f,z+s*.031f,.218f,.12f,.067f,Crimson,.018f,.012f);
                        foreach(int d in Signs)
                            m.Side(z+s*.065f,.016f,Brass,(-.15f,.03f+.058f*d),(-.033f,.03f),
                                (.039f,.03f),(-.07f,.03f+.058f*d));
                        if(kind==Kind.Heli)
                        {
                            m.Side(s*.025f,.018f,rim,(-.711f,.222f),(-.647f,.225f),(-.58f,.139f),(-.68f,.149f));
                            m.Side(s*.155f,.028f,Wine,(-.611f,.084f),(-.653f,.184f),(-.594f,.184f),(-.484f,.084f));
                            m.Side(s*.155f,.035f,Brass,(-.653f,.185f),(-.594f,.185f),(-.571f,.162f),(-.644f,.162f));
                        }
                    }
                }
            }
        }
    }
}
