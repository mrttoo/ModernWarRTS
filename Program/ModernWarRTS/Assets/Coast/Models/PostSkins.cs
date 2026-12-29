using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        Transform fieldRoof,fullRoof;
        bool Iron=>Kit==3;
        int Stone=>Iron?0xE9BC84:0xFFF1D9;
        int Soffit=>Iron?0x453A39:0x213454;
        int Tiles=>Iron?0xD7692E:0x234590;
        int Windows=>Iron?0x21F4D7:0xFFBA3A;

        internal void SetPostCondition(bool intact)
        {
            if(!fullRoof||fullRoof.gameObject.activeSelf==intact)return;
            fieldRoof.gameObject.SetActive(!intact);
            fullRoof.gameObject.SetActive(intact);
        }

        void SkinnedHeadquarters()
        {
            string set=Iron?"Iron Citadel ":"Vanguard ";
            float eaves=.45f+.103f*(level-1);
            float deck=level==1?.36f:level==2?.492f:.628f;
            Part(body,set+"keep",Vector3.zero,m=>Keep(m,eaves,deck));
            Hoist(body,GateFlag(eaves));
            // Preserve the live defense gun, its muzzle transform and tracking.
            DefenseTurret();
            turret.localPosition=new Vector3(.56f,deck+.126f,-.585f);
            turret.localScale=Vector3.one*.66f;
            if(level==4)
            {
                fieldRoof=Part(body,set+"field station",Vector3.up*eaves,FieldStation);
                fullRoof=Part(body,set+"command tower",Vector3.up*eaves,CommandRoof);
                if(!Iron)Hoist(fullRoof,TowerFlag);
                fieldRoof.gameObject.SetActive(false);
            }
            radar=Part(body,set+"scanner",new Vector3(-.363f,eaves+(level>=3?.582f:.273f),.565f),m=>
            {
                if(m.Far)m.Armor(0,0,0,.086f,.126f,.292f,Tiles);
                else m.Dish(Vector3.zero,new Vector3(.77f,.638f,0),.153f,Stone,Soffit,Brass);
            });
        }

        void Keep(ModelGeometry m,float eaves,float deck)
        {
            float width=level==1?1.41f:level==2?1.59f:1.77f;
            m.Armor(0,.053f,0,1.65f,.106f,width,Soffit,.157f,.015f);
            m.Armor(0,.122f,0,1.61f,.058f,width-.044f,Stone,.145f,.012f);
            m.Armor(-.073f,.1f+eaves*.5f,0,1.013f,eaves-.12f,.881f,Stone,.053f);
            m.Armor(-.073f,.204f,0,1.075f,.129f,.935f,Soffit,.059f);
            m.Armor(-.073f,eaves-.036f,0,1.06f,.071f,.925f,Soffit,.044f);
            m.Armor(-.073f,eaves,0,1.084f,.031f,.954f,Brass,.046f);
            // At T2 the two barracks open out. At T3 the ends become watchtowers.
            foreach(int s in Signs)
            {
                float z=.568f*s;
                if(level>=2)
                {
                    float h=level==2?.429f:.548f;
                    m.Armor(-.023f,h*.5f,z,1.064f,h,.414f,Stone,.055f);
                    m.Armor(-.023f,h,z,1.12f,.054f,.459f,Soffit,.055f);
                    m.Armor(-.023f,h+.082f,z,1.129f,.131f,.47f,Tiles,.05f,.108f);
                    m.Box(-.023f,h+.147f,z,.926f,.021f,.082f,Brass);
                    m.Box(.004f,h-.143f,.777f*s,.87f,.129f,.036f,Soffit);
                    for(int i=-2;i<=2;i++)m.Box(i*.166f,h-.144f,.797f*s,.114f,.082f,.013f,Windows);
                }
                else
                {
                    m.Box(-.069f,.322f,.444f*s,.813f,.12f,.022f,Soffit);
                    for(int j=-2;j<=2;j++)m.Box(-.07f+j*.157f,.327f,.46f*s,.108f,.074f,.017f,Windows);
                }
                if(level>=3)
                {
                    float height=Iron?eaves+.245f:eaves+(s<0&&level==3?.57f:.121f);
                    Watchtower(m,-.397f,.636f*s,height);
                    m.Armor(.418f,.357f,.683f*s,.55f,.502f,.32f,Stone,.06f,.031f);
                    m.Armor(.418f,.614f,.683f*s,.55f,.078f,.323f,Soffit,.053f);
                    if(level==4)
                    {
                        m.Box(.706f,.442f,.661f*s,.029f,.395f,.181f,Brass);
                        m.Box(.724f,.46f,.661f*s,.015f,.366f,.141f,Iron?0x007978:0x1656BA);
                        foreach(int t in Signs)m.Rod(new(.737f,.497f,.661f*s+.055f*t),
                            new(.737f,.414f,.661f*s),.016f,Gilt,5);
                    }
                }
                // Pairs of low segmented defensive walls leave a clear route to the portal.
                if(!m.Far)for(int i=0;i<3;i++)for(int j=0;j<2;j++)
                    m.Armor(.735f,.187f+j*.068f,s*(.29f+.127f*i+.026f*j),.105f,.073f,.125f,
                        Iron?0xA38353:0xB6A583,.024f,.008f);
            }
            m.Drum(.56f,deck*.5f,-.585f,.202f,deck,Soffit,8,.166f);
            m.Drum(.56f,deck,-.585f,.184f,.062f,Brass,8);
            float mast=level<3?.15f:eaves+.183f;
            float mount=eaves+(level>=3?.582f:.273f);
            m.Drum(-.363f,(mast+mount)*.5f,.565f,.029f,mount-mast,Soffit,7);
            Mast(m,GateFlag(eaves));
            Gate(m,eaves);
            if(level==2)
            {
                // Recessed second floor above the two lower wings.
                m.Armor(-.066f,eaves+.114f,0,.912f,.244f,.721f,Stone,.05f);
                m.Armor(-.066f,eaves+.139f,0,.935f,.112f,.747f,Soffit,.054f);
                foreach(int s in Signs)for(int i=-2;i<=2;i++)
                    m.Box(-.066f+.155f*i,eaves+.14f,.378f*s,.116f,.071f,.018f,Windows);
                for(int i=-1;i<=1;i++)m.Box(.407f,eaves+.14f,.175f*i,.019f,.072f,.132f,Windows);
                m.Armor(-.066f,eaves+.247f,0,1.038f,.048f,.843f,Brass,.059f);
                m.Armor(-.066f,eaves+.348f,0,1.052f,.18f,.855f,Tiles,.062f,.157f);
                m.Armor(-.066f,eaves+.447f,0,.756f,.047f,.562f,Soffit,.051f);
                Antenna(m,-.322f,eaves+.45f,-.156f);
                if(Iron)
                {
                    m.Drum(.047f,eaves+.479f,.049f,.168f,.072f,Brass,8);
                    m.Drum(.047f,eaves+.564f,.049f,.139f,.111f,Windows,8);
                    m.Drum(.047f,eaves+.646f,.049f,.189f,.083f,Tiles,8,.113f);
                    m.Drum(.047f,eaves+.691f,.049f,.1f,.023f,Soffit,8);
                }
                else
                {
                    m.Armor(.044f,eaves+.502f,.049f,.278f,.092f,.201f,Stone,.01f);
                    for(int i=-2;i<=2;i++)m.Box(.044f+i*.047f,eaves+.549f,.049f,.022f,.014f,.156f,Soffit);

                }
            }
            else if(level<4)
            {
                if(Iron)
                {
                    m.Armor(-.082f,eaves+.107f,0,1.151f,.212f,1.018f,Tiles,.035f,.194f);
                    m.Armor(-.082f,eaves+.218f,0,.798f,.04f,.652f,Soffit,.028f);
                    Beacon(m,-.126f,eaves+.234f,0,.142f+.025f*level);
                }
                else Gable(m,-.066f,eaves,1.147f,.543f,.265f);
                if(level==3&&Iron)Antenna(m,-.475f,eaves+.084f,-.267f);
            }
            else m.Armor(-.083f,eaves+.035f,0,1.04f,.094f,.991f,Tiles,.086f,.053f);
        }

        void Gate(ModelGeometry m,float eaves)
        {
            float h=eaves+.014f;
            m.Armor(.493f,h*.5f,0,.243f,h,.534f,Stone,.028f);
            m.Box(.618f,h*.45f,0,.039f,h*.84f,.343f,Soffit);
            for(int i=-1;i<=1;i+=2)
            {
                m.Box(.644f,h*.426f,i*.072f,.023f,h*.704f,.135f,Iron?0x265054:0x654335);
                m.Box(.66f,h*.576f,i*.072f,.014f,h*.229f,.098f,Windows);
                m.Armor(.626f,h*.5f,i*.226f,.106f,h,.084f,Soffit,.012f);
                m.Box(.683f,h*.62f,i*.226f,.019f,.126f,.042f,Windows);
                m.Box(.447f,h*.687f,i*.35f,.035f,.131f,.124f,Soffit);
                m.Box(.471f,h*.69f,i*.35f,.017f,.084f,.083f,Windows);
            }
            for(int i=0;i<3;i++)m.Box(.692f+i*.074f,.063f-i*.018f,0,.138f,.129f-i*.036f,.438f,Stone);
            Gable(m,.496f,h,.377f,.339f,.18f);
            m.Box(.692f,h+.015f,0,.045f,.087f,.629f,Soffit);
            foreach(int s in Signs)for(int i=0;i<3;i++)
                m.Profile(new Vector3(.724f,h,0),Vector3.forward*s,Vector3.up,Vector3.right*.018f,
                    i==0?Gilt:Brass,(.028f,.037f-.037f*i),(.266f-.041f*i,.077f-.037f*i),
                    (.229f-.041f*i,.041f-.037f*i),(.029f,.006f-.037f*i));
            m.Profile(new Vector3(.749f,h,0),Vector3.forward,Vector3.up,Vector3.right*.032f,Brass,
                (0,.12f),(.073f,.04f),(0,-.093f),(-.073f,.04f));
        }

        void Gable(ModelGeometry m,float x,float y,float length,float half,float rise)
        {
            m.Profile(new Vector3(x,y,0),Vector3.forward,Vector3.up,Vector3.right*length,Stone,
                (-half,0),(half,0),(0,rise));
            foreach(int s in Signs)
            {
                void Pitch(float width,int color,float h)=>
                    m.Profile(new Vector3(x,y,0),Vector3.forward*s,Vector3.up,Vector3.right*width,color,
                        (0,rise+h), (half,h), (half,h+.045f), (0,rise+h+.045f));
                Pitch(length+.026f,Tiles,0);
                Pitch(length+.042f,Brass,-.029f);
                if(!m.Far)for(int i=-2;i<=2;i++)
                {
                    float offset=i*.21f*length;
                    m.Rod(new(x+offset,y+rise+.04f,0),new(x+offset,y+.04f,half*s),.012f,Soffit,5);
                }
            }
            m.Box(x,y+rise+.041f,0,length+.045f,.044f,.075f,Brass);
        }

        void Beacon(ModelGeometry m,float x,float y,float z,float r)
        {
            m.Drum(x,y+.03f,z,r,.064f,Soffit,10);
            m.Drum(x,y+.109f,z,r*.85f,.098f,Windows,10);
            if(!m.Far)for(int i=0;i<8;i++)
                m.Drum(x+r*.827f*Mathf.Cos(i*Mathf.PI/4),y+.107f,z+r*.827f*Mathf.Sin(i*Mathf.PI/4),.014f,.109f,Soffit,5);
            m.Drum(x,y+.166f,z,r,.034f,Brass,10);
            m.Dome(x,y+.182f,z,r,r*.82f,r,Tiles,10);
            m.Drum(x,y+.189f+r*.82f,z,.028f,.094f,Gilt,6,.006f);
        }

        void Watchtower(ModelGeometry m,float x,float z,float h)
        {
            if(Iron)
            {
                m.Drum(x,h*.5f,z,.236f,h,Stone,8,.164f);
                m.Drum(x,h-.082f,z,.192f,.081f,Soffit,8);
                Beacon(m,x,h-.058f,z,.213f);
            }
            else
            {
                m.Armor(x,h*.5f,z,.395f,h,.398f,Stone,.05f,.063f);
                m.Armor(x,h-.164f,z,.416f,.048f,.387f,Soffit);
                m.Armor(x,h-.075f,z,.348f,.135f,.341f,Windows,.035f,-.017f);
                m.Armor(x,h+.041f,z,.444f,.107f,.423f,Tiles,.042f,.067f);
                m.Box(x,h+.097f,z,.324f,.019f,.297f,Brass);
                foreach(int s in Signs)m.Box(x,h-.08f,z+s*.158f,.378f,.162f,.026f,Soffit);
                if(level==3&&z<0)Antenna(m,x,h+.09f,z);
            }
        }

        static void Antenna(ModelGeometry m,float x,float y,float z)
        {
            m.Drum(x,y+.262f,z,.024f,.549f,Ink,6,.009f);
            m.Drum(x,y+.539f,z,.019f,.036f,0xFF4433,6);
            for(int j=0;j<3;j++)m.Box(x,y+.318f+j*.067f,z,.024f,.017f,.242f-.042f*j,Brass);
        }

        void FieldStation(ModelGeometry m)
        {
            m.Drum(0,.144f,0,.367f,.168f,Soffit,12,.322f);
            m.Drum(0,.233f,0,.361f,.048f,Brass,12);
            if(!Iron)
            {
                m.Dome(0,.509f,0,.383f,.389f,.383f,Snow,12,7,-.81f);
                m.Drum(0,.352f,0,.357f,.019f,Glacier,12);
                return;
            }
            m.Dome(0,.247f,0,.343f,.344f,.343f,Tiles,12,5);
            var axis=new Vector3(.79f,.49f,-.37f).normalized;
            var p=new Vector3(0,.316f,0);
            m.Rod(p,p+axis*.47f,.153f,Soffit,12);
            m.Rod(p+axis*.4f,p+axis*.514f,.163f,Brass,12);
            m.Rod(p+axis*.514f,p+axis*.539f,.13f,Windows,12);
        }

        void CommandRoof(ModelGeometry m)
        {
            if(Iron)
            {
                m.Drum(0,.246f,0,.37f,.358f,Stone,12);
                m.Drum(0,.313f,0,.385f,.161f,Soffit,12);
                m.Drum(0,.323f,0,.387f,.105f,Windows,12);
                m.Drum(0,.448f,0,.427f,.083f,Brass,12);
                m.Dome(0,.485f,0,.413f,.393f,.413f,Tiles,12,6);
                for(int i=0;i<12;i++)
                {
                    float a=i*Mathf.PI/6;
                    Vector3 n=new(Mathf.Cos(a),0,Mathf.Sin(a));
                    m.Rod(n*.386f+Vector3.up*.157f,n*.386f+Vector3.up*.424f,.037f,Stone,6);
                    if(!m.Far)for(int j=0;j<4;j++)
                    {
                        Vector3 Rib(float t)=>n*(.414f*Mathf.Cos(t))+Vector3.up*(.485f+.397f*Mathf.Sin(t));
                        m.Rod(Rib(j*Mathf.PI/8),Rib((j+1)*Mathf.PI/8),.012f,Brass,5);
                    }
                }
                m.Drum(0,.912f,0,.051f,.175f,Gilt,7,.006f);
            }
            else
            {
                m.Armor(0,.308f,0,.555f,.505f,.542f,Stone,.061f,.046f);
                m.Armor(0,.528f,0,.692f,.079f,.68f,Soffit,.105f);
                m.Armor(0,.671f,0,.578f,.217f,.57f,Windows,.088f,-.053f);
                foreach(int s in Signs)for(int j=-1;j<=1;j++)
                {
                    m.Rod(new(.283f*s,.554f,j*.176f),new(.347f*s,.779f,j*.21f),.022f,Soffit,5);
                    m.Rod(new(j*.176f,.554f,.283f*s),new(j*.21f,.779f,.347f*s),.022f,Soffit,5);
                }
                m.Armor(0,.793f,0,.727f,.052f,.717f,Brass,.086f);
                m.Armor(0,.867f,0,.722f,.117f,.711f,Tiles,.088f,.112f);
                Mast(m,TowerFlag);
            }
        }
    }
}
