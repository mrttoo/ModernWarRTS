using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        void CommandDetails(ModelGeometry m)
        {
            // Gate controls, hazard markers, conduit and perimeter floodlights.
            m.Armor(.781f,.471f,0,.161f,.067f,.617f,Indigo,.022f,.007f);
            m.Box(.861f,.471f,0,.016f,.023f,.419f,Cyan);
            m.Box(.854f,.246f,0,.01f,.295f,.016f,Ink);
            foreach(int s in Signs)
            {
                m.Armor(.85f,.244f,s*.31f,.095f,.227f,.086f,Steel,.011f);
                m.Box(.899f,.28f,s*.31f,.012f,.071f,.059f,Ink);
                m.Box(.907f,.296f,s*.31f,.009f,.019f,.045f,Cyan);
                m.Pipe(.014f,Alloy,new(.825f,.17f,.318f*s),new(.787f,.097f,.392f*s),
                    new(.622f,.097f,.544f*s),new(.517f,.216f,.535f*s));
                for(int j=0;j<5;j++)
                    m.Box(.901f,.152f+.026f*j,s*.31f,.013f,.013f,.069f,j%2==0?Gold:Ink);
                if(level<=2)
                {
                    m.Armor(-.32f,.932f,.08f*s,.183f,.134f,.149f,Steel,.019f,.013f);
                    for(int j=-1;j<=1;j++)
                        m.Box(-.323f+.041f*j,1.001f,s*.08f,.02f,.014f,.102f,Ink);
                    m.Drum(.305f,.94f,s*.328f,.036f,.164f,Azure,8);
                    m.Drum(.305f,1.077f,s*.328f,.016f,.163f,Steel,7);
                    m.Drum(.305f,1.155f,s*.328f,.021f,.043f,Cyan,8);
                }
                for(int k=-1;k<=1;k+=2)
                {
                    m.Armor(.519f*k,.145f,.523f*s,.24f,.134f,.21f,Steel,.047f,.019f);
                    m.Drum(.519f*k,.239f,.523f*s,.058f,.068f,Ink,8);
                    m.Dome(.519f*k,.268f,.523f*s,.044f,.041f,.044f,Gold);
                }
            }
            for(int i=0;i<8;i++)
            {
                float t=i*Mathf.PI/4;
                var normal=new Vector3(Mathf.Cos(t),0,Mathf.Sin(t));
                var right=Vector3.Cross(normal,Vector3.up);
                var q=normal*.617f+Vector3.up*.691f;
                foreach(int s in Signs)
                {
                    var a=q+right*(s*.074f);
                    m.Rod(a-Vector3.up*.055f,a+Vector3.up*.055f,.009f,Steel,5);
                }
                var ledge=normal*.637f+Vector3.up*.581f;
                m.Rod(ledge-right*.218f,ledge+right*.218f,.017f,Indigo,6);
                if(i%2==0)continue;
                var vent=normal*.765f+Vector3.up*.35f;
                for(int j=0;j<4;j++)
                {
                    var pos=vent+Vector3.up*(.039f*j)-normal*(.013f*j);
                    m.Rod(pos-right*.112f,pos+right*.112f,.018f,j%2==0?Steel:Ink,5);
                }
            }
        }

        // Keep the silhouette in the map LOD. Only the inset lamps and railings
        // need extra geometry at close range.
        void Bastions(ModelGeometry m)
        {
            float top=level switch {2=>.84f,3=>.99f,_=>1.24f};
            foreach(int s in Signs)
            {
                float p=s*.51f;
                m.Drum(p,.105f,p,.259f,.18f,Indigo,8,.233f);
                m.Drum(p,top*.5f,p,.236f,top-.18f,0xE5D7C6,8,.176f);
                m.Drum(p,top-.22f,p,.212f,.113f,Azure,8,.195f);
                m.Drum(p,top-.146f,p,.207f,.049f,Gold,8);
                m.Drum(p,top-.086f,p,.185f,.084f,Ink,8);
                m.Drum(p,top-.079f,p,.19f,.041f,Cyan,8);
                m.Drum(p,top,p,.228f,.097f,Porcelain,8,.181f);
                m.Drum(p,top+.057f,p,.147f,.044f,Indigo,8);
                if(level<4)
                {
                    m.Dome(p,top+.078f,p,.121f,.118f,.121f,level==2?Ice:Gold,8);
                    continue;
                }
                if(s<0)continue; // The west tower carries the dish.
                m.Drum(p,1.412f,p,.106f,.21f,Azure,8,.068f);
                m.Drum(p,1.537f,p,.103f,.06f,Gold,8);
                m.Drum(p,1.694f,p,.042f,.276f,Steel,8,.021f);
                m.Drum(p,1.846f,p,.038f,.074f,Cyan,8);
            }
        }

        void CommandTower(ModelGeometry m)
        {
            bool citadel=level==4;
            float deck=citadel?1.42f:1.07f;
            float radius=citadel?.565f:.472f;
            m.Drum(0,(.84f+deck)*.5f,0,.478f,deck-.84f,Indigo,8,.356f);
            if(citadel)
            {
                m.Drum(0,1.052f,0,.48f,.093f,Azure,8);
                m.Drum(0,1.119f,0,.467f,.052f,Gold,8);
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI/4;
                    Vector3 n=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    m.Rod(n*.466f+Vector3.up*.87f,n*.361f+Vector3.up*deck,.083f,Ice,6,.053f);
                }
            }
            // Flared observation deck, continuous glass and a broad roof rim.
            m.Drum(0,deck,0,radius-.08f,.114f,Azure,8,radius);
            m.Drum(0,deck+.067f,0,radius,.046f,Gold,8);
            m.Drum(0,deck+.171f,0,radius-.066f,.179f,Ink,8,radius-.022f);
            m.Drum(0,deck+.167f,0,radius-.033f,.108f,Cyan,8,radius-.011f);
            if(!m.Far)
                for(int i=0;i<8;i++)
                {
                    float angle=(i+.5f)*Mathf.PI/4;
                    Vector3 n=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    m.Rod(n*(radius-.063f)+Vector3.up*(deck+.081f),
                        n*(radius-.019f)+Vector3.up*(deck+.265f),.031f,Indigo,6);
                }
            m.Drum(0,deck+.286f,0,radius+.027f,.102f,Porcelain,8,radius-.032f);
            m.Drum(0,deck+.346f,0,radius-.066f,.047f,citadel?Gold:Steel,8);
            if(!citadel)
            {
                m.Drum(0,1.513f,0,.14f,.159f,Indigo,8,.082f);
                return;
            }
            m.Drum(0,1.807f,0,.42f,.058f,Indigo,8);
            // A five-point brass insignia faces the player on the angled roof.
            (float x,float z) Point(int i)
            {
                float a=(129-36*i)*Mathf.Deg2Rad;
                float r=(i&1)==0?.387f:.173f;
                return (r*Mathf.Cos(a),r*Mathf.Sin(a));
            }
            for(int i=0;i<10;i+=2)
                m.Plan(1.864f,.062f,Gold,(0,0),Point(i-1),Point(i),Point(i+1));
        }

        void RoofEquipment(ModelGeometry m)
        {
            for(int i=-1;i<=1;i++){
                m.Armor(.339f,.903f,i*.204f,.19f,.132f,.166f,Porcelain,.021f,.013f);
                m.Box(.431f,.903f,i*.204f,.018f,.086f,.108f,Steel);
                for(int j=-1;j<=1;j++)m.Box(.442f,.903f,i*.204f+j*.031f,.008f,.072f,.012f,Ink);
            }
            m.Drum(-.19f,.88f,.221f,.138f,.064f,Azure,8,.096f);
            m.Armor(-.13f,.888f,-.235f,.287f,.116f,.231f,Porcelain,.024f,.021f);
            m.Drum(-.27f,.96f,-.19f,.068f,.201f,Azure,8);
            m.Drum(-.27f,1.154f,-.19f,.029f,.286f,Indigo,8);
            m.Drum(-.27f,1.14f,-.19f,.033f,.066f,Porcelain,8);
            m.Drum(-.27f,1.303f,-.19f,.057f,.047f,Azure,8);
            m.Drum(-.27f,1.37f,-.19f,.036f,.09f,Cyan,8);
            m.Drum(.117f,.96f,.117f,.121f,.246f,Indigo,8,.071f);
            m.Drum(-.19f,.926f,.221f,.097f,.044f,Ink,16);
            for(int j=-2;j<=2;j++)m.Box(-.19f+.033f*j,.951f,.221f,.016f,.012f,.154f,Alloy);
        }

        // Forward gun platform sits below the command deck and leaves the insignia clear.
        void DefenseTurret()
        {
            turret=Part(body,"Defense turret",new Vector3(.52f,.716f,-.52f),m=>
            {
                m.Drum(0,-.139f,0,.228f,.324f,Steel,8,.191f);
                m.Drum(0,-.023f,0,.212f,.068f,Gold,8);
                m.Drum(0,.029f,0,.184f,.057f,Indigo,8);
                foreach(int s in Signs)
                {
                    m.Armor(0,.146f,s*.14f,.311f,.209f,.105f,Azure,.037f,.023f);
                    m.Box(.014f,.245f,s*.14f,.131f,.019f,.061f,level>=3?Gold:Ice);
                }
            });
            gun=Part(turret,"Defense cannon",new Vector3(0,.158f,0),m=>
            {
                m.Armor(-.045f,0,0,.328f,.214f,.211f,Indigo,.033f,.018f);
                m.Armor(-.055f,.098f,0,.253f,.051f,.193f,Sky,.019f,.017f);
                m.Box(.071f,.097f,0,.034f,.033f,.105f,Cyan);
                int tubes=level>=3?2:1;
                for(int i=0;i<tubes;i++)
                {
                    float z=(2*i+1-tubes)*.055f;
                    float r=tubes==1?.063f:.044f;
                    m.Rod(new(.08f,0,z),new(.236f,0,z),r*1.22f,Alloy,8);
                    m.Barrel(new(.215f,0,z),new(.39f+.034f*level,0,z),r,Ink,Gold,8);
                }
            });
            muzzle=gun;
            muzzlePoint=new(.39f+.034f*level,0,0);
        }

        internal void AimDefense(bool active,Vector3? target,float kick)
        {
            if(turret.gameObject.activeSelf!=active)turret.gameObject.SetActive(active);
            if(!active)return;
            if(target.HasValue)
            {
                var d=body.InverseTransformPoint(target.Value)-turret.localPosition-Vector3.up*.158f;
                turret.localRotation=Quaternion.Euler(0,Mathf.Atan2(-d.z,d.x)*Mathf.Rad2Deg,0);
                float pitch=Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
                gun.localRotation=Quaternion.Euler(0,0,Mathf.Clamp(pitch,-28,78));
            }
            gun.localPosition=Vector3.up*.158f-Vector3.right*(kick*.078f);
        }

        void Headquarters()
        {
            Part(body,"Command post",Vector3.zero,m =>
            {
                if(m.Full)CommandDetails(m);
                // Stepped octagonal bunker, double brass band and wraparound glazing.
                m.Armor(0,.066f,0,1.59f,.132f,1.59f,0x817F87,.405f,.023f);
                m.Armor(0,.344f,0,1.548f,.504f,1.548f,0xE5D7C6,.393f,.144f,.013f);
                for(int j=0;j<2;j++){
                    float w=1.479f-j*.042f;
                    m.Armor(0,.282f+j*.065f,0,w,.038f,w,Gold,.374f-j*.013f,.011f);
                }
                m.Drum(0,.603f,0,.682f,.068f,Porcelain,8,.663f);
                m.Drum(0,.692f,0,.663f,.163f,Ink,8,.618f);
                m.Drum(0,.791f,0,.662f,.092f,Porcelain,8,.601f);
                m.Drum(0,.839f,0,.549f,.037f,Cream,8);
                for(int i=0;i<8;i++)
                {
                    float angle=(i+.5f)*Mathf.PI/4;
                    Vector3 n=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    for(int j=-1;j<=1;j++)
                    {
                        Vector3 c=new Vector3(Mathf.Cos(i*Mathf.PI/4),0,Mathf.Sin(i*Mathf.PI/4));
                        Vector3 t=Vector3.Cross(c,Vector3.up);
                        var p=c*.603f+t*(.146f*j);
                        var a=p-t*.067f;var b=p+t*.067f;
                        m.Plan(.692f,.109f,0x29D6FF,(a.x,a.z),(b.x,b.z),(b.x-c.x*.042f,b.z-c.z*.042f),(a.x-c.x*.042f,a.z-c.z*.042f));
                    }
                    Vector3 at=n*.847f;
                    m.Rod(at+Vector3.up*.06f,n*.666f+Vector3.up*.567f,.119f,Azure,6,.081f);
                    m.Rod(at+Vector3.up*.007f,at+Vector3.up*.136f,.133f,Indigo,6,.121f);
                    m.Rod(n*.665f+Vector3.up*.538f,n*.612f+Vector3.up*.649f,.083f,Azure,6,.059f);
                }
                m.Armor(.711f,.229f,0,.216f,.443f,.59f,Gold,.046f,.028f);
                m.Box(.817f,.223f,0,.035f,.367f,.442f,Indigo);
                for(int i=0;i<6;i++)m.Box(.84f,.098f+.052f*i,0,.018f,.047f,.408f,Azure);
                for(int i=0;i<3;i++)m.Box(.852f+.048f*i,.043f-.014f*i,0,.13f,.086f-.028f*i,.434f,Porcelain);
                foreach(int s in Signs){
                    m.Armor(.856f,.065f,.248f*s,.206f,.13f,.069f,Azure,.014f,.009f);
                    m.Box(.862f,.133f,.248f*s,.173f,.009f,.023f,Gold);
                    m.Box(.777f,.296f,.272f*s,.076f,.126f,.045f,Ink);
                    m.Box(.818f,.3f,.272f*s,.012f,.093f,.034f,Ice);
                    m.Armor(0,.157f,.752f*s,.278f,.17f,.068f,Steel,.012f,.014f);
                    for(int j=0;j<3;j++)m.Box(0,.112f+j*.041f,.788f*s,.204f,.023f,.011f,Rubber);
                }
                if(level>=2)Bastions(m);
                if(level>=3)CommandTower(m);
                else RoofEquipment(m);
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.PI/4;
                    var c=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var t=Vector3.Cross(c,Vector3.up);
                    var post=c*.542f+Vector3.up*.846f;
                    m.Rod(post,post+Vector3.up*.107f,.012f,Indigo,6);
                    m.Rod(post+Vector3.up*.104f,post+Vector3.up*.104f+t*.207f,.009f,Alloy,6);
                    m.Rod(post+Vector3.up*.104f,post+Vector3.up*.104f-t*.207f,.009f,Alloy,6);
                    m.Drum(post.x,.96f,post.z,.02f,.029f,i%2==0?Gold:Cyan,8);
                    var fascia=c*.637f+Vector3.up*.777f;
                    m.Rod(fascia-t*.232f,fascia+t*.232f,.013f,Azure,6);
                    m.Rod(fascia-t*.212f-Vector3.up*.151f,fascia+t*.212f-Vector3.up*.151f,.012f,Indigo,6);
                }
                foreach(int s in Signs)
                {
                    m.Rod(new(-.82f,.063f,.117f*s),new(-.641f,.837f,.117f*s),.017f,Steel,7);
                    m.Armor(0,.479f,s*.692f,.36f,.151f,.066f,Indigo,.018f,.012f);
                    for(int k=-2;k<=2;k++)m.Box(.062f*k,.482f,.732f*s,.041f,.084f,.018f,k==0?Gold:Cyan);
                    m.Box(.852f,.423f,.172f*s,.023f,.023f,.074f,Cyan);
                }
                for(int j=0;j<9;j++)
                    m.Box(-.81f+.019f*j,.117f+.083f*j,0,.028f,.022f,.241f,j%3==0?Gold:Alloy);
            });
            var mount=level switch
            {
                4=>new Vector3(-.54f,1.36f,-.54f),
                3=>new Vector3(0,1.62f,0),
                _=>new Vector3(.117f,1.113f,.117f)
            };
            radar = Part(body,"Satellite dish",mount,m =>
            {
                var axis = new Vector3(level==4?-.661f:.661f,.75f,0).normalized;
                m.Drum(0,0,0,.112f,.103f,Ink,10,.084f);
                m.Dish(Vector3.zero,axis,.318f,Alloy,0xE4D3BF,Ice);
                m.Ring(axis*.14f,axis*.165f,.322f,.309f,Azure,32);
                for(int j=0;j<8;j++)
                {
                    var d=Vector3.forward*Mathf.Cos(j*Mathf.PI/4)+Vector3.Cross(axis,Vector3.forward)*Mathf.Sin(j*Mathf.PI/4);
                    m.Rod(d*.082f-axis*.018f,d*.216f+axis*.041f,.009f,Steel,6);
                    m.Rod(d*.216f+axis*.041f,d*.315f+axis*.141f,.009f,Steel,6);
                }
                foreach(int s in Signs)m.Rod(axis*.398f,axis*.058f+Vector3.forward*(s*.184f),.012f,Indigo,6);
                m.Rod(axis*.023f,axis*.121f,.048f,Ink,10,.04f);
                m.Rod(axis*.119f,axis*.411f,.038f,Azure,10,.018f);
                m.Rod(axis*.409f,axis*.442f,.026f,Indigo,8);
                m.Rod(axis*.441f,axis*.449f,.023f,Alloy,8);
            });
            if(level==4)radar.localScale=Vector3.one*.7f;
            DefenseTurret();
        }
    }
}
