using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    internal sealed partial class Landscape
    {
        void CrateBands(Vector3 p,float s,float yaw)
        {
            using var lod=scenery.Include(Batch.Near);
            var x=Axis(yaw);var f=Vector3.Cross(Up,x);
            Vector3 At(float a,float y,float b)=>p+s*(x*a+Up*y+f*b);
            for(int i=-1;i<=1;i+=2)
            {
                var edge=At(i*.515f,.5f,0);
                for(int j=-1;j<=1;j++)Box(edge+f*(j*.221f*s),s*.026f,s*.814f,s*.019f,0x704121,yaw);
                for(int j=-1;j<=1;j+=2)
                {
                    Box(At(i*.514f,.5f,j*.412f),s*.086f,s,s*.133f,0xDA9650,yaw);
                    Box(At(i*.523f,.5f+j*.42f,0),s*.068f,s*.135f,s*.849f,0xDF9F63,yaw);
                    Box(At(i*.431f,.5f+j*.414f,.571f),s*.144f,s*.121f,s*.025f,0x4C5567,yaw);
                    var bolt=At(i*.431f,.5f+j*.414f,.584f);
                    Shaft(bolt,bolt+f*s*.016f,s*.032f,s*.026f,0xC3C2AF,7);
                    Box(At(i*.519f,.5f+j*.414f,.476f),s*.122f,s*.121f,s*.143f,0x515568,yaw);
                    var lug=At(i*.58f,.5f+j*.414f,.472f);
                    Shaft(lug,lug+x*s*.021f*i,s*.035f,s*.028f,0xD0BCA4,7);
                }
                Beam(At(.525f*i,.159f,-.382f),At(.525f*i,.839f,.382f),s*.059f,s*.092f,0xCC8949);
                Box(At(i*.309f,1.038f,0),s*.043f,s*.03f,s*.976f,0x454B59,yaw);
                Box(At(i*.309f,.524f,.565f),s*.043f,s*1.032f,s*.026f,0x454B59,yaw);
            }
            Box(At(-.147f,.674f,.518f),s*.232f,s*.222f,s*.026f,0xF8D594,yaw);
            for(int k=-1;k<=1;k++)Box(At(-.15f,.665f+.049f*k,.535f),s*(k==0?.133f:.178f),s*.021f,s*.017f,0x714122,yaw);
        }

        void FreightLocks(Vector3 p,int color)
        {
            using var lod=scenery.Include(Batch.Near);
            const int dark=0x203654,metal=0xBDC4C5;
            for(int s=-1;s<=1;s+=2)
            {
                for(int k=-1;k<=1;k+=2)
                {
                    Box(p+P(s*.66f,k*.294f,.287f),.044f,.479f,.038f,dark);
                    if(k==1)Box(p+P(s*.666f,0,.283f),.018f,.504f,.018f,dark);
                    for(int j=0;j<3;j++)
                    {
                        var hinge=p+P(.678f*s,.274f*k,.122f+.164f*j);
                        Box(hinge,.033f,.048f,.078f,metal);
                        Tube(hinge-Up*.029f,hinge+Up*.029f,.026f,.023f,0x68768A,8);
                    }
                    for(int j=0;j<2;j++)
                    {
                        var bolt=p+P(s*.687f,k*.135f,.051f+.469f*j);
                        Box(bolt,.036f,.052f,.093f,dark);
                        Shaft(bolt,bolt+Vector3.right*.032f*s,.017f,.014f,metal,6);
                        var corner=p+P(s*.633f,k*.309f,.027f+.535f*j);
                        Box(corner,.112f,.067f,.109f,0x374558);
                        Box(corner+P(s*.059f,0),.009f,.032f,.063f,0x101B31);
                        Box(corner+P(0,k*.058f),.064f,.031f,.011f,0x101B31);
                    }
                    Box(p+P(s*.691f,k*.078f,.237f),.032f,.021f,.165f,0xEB8B20);
                    Box(p+P(s*.697f,k*.135f,.248f),.036f,.054f,.031f,metal);
                }
                for(int i=0;i<6;i++)
                    Box(p+P(-.495f+i*.057f,s*.347f,.146f),.041f,.021f,.014f,i%2==0?metal:color);
                for(int i=-1;i<=1;i+=2)
                    Box(p+P(i*.231f,s*.349f,.047f),.104f,.033f,.015f,dark);
            }
        }

        void SignDetail(Vector3 p)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int j=0;j<2;j++)
            {
                var q=p+Up*(.286f+.158f*j);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(q+P(-.021f,-.03f,.055f*k),.484f,.009f,.013f,0xE9B365);
                    Box(q+P(.272f,-.032f,.026f*k),.071f,.011f,.012f,0x794121);
                    var lug=q+P(-.232f,-.031f,k*.027f);
                    Shaft(lug,lug-Vector3.forward*.013f,.011f,.009f,0xA4AAAF,7);
                }
                for(int k=0;k<3;k++)
                    Box(q+P(-.136f,-.033f,.026f*(k-1)),k==1?.101f:.129f,.008f,.013f,0xFFDF9A);
                Box(q+P(.288f,0),.059f,.083f,.05f,0xB86A29);
            }
            Tube(p+Up*.063f,p+Up*.083f,.071f,.068f,0xB49965,12);
            Tube(p+Up*.553f,p+Up*.603f,.036f,.029f,0xFFE581,12);
            Tube(p+Up*.602f,p+Up*.636f,.045f,.01f,0x344661,12);
        }

        void BridgeDetail(float x,float side)
        {
            using var lod=scenery.Include(Batch.Near);
            for(int k=-1;k<=1;k+=2)
            {
                float z=side*.774f;
                for(int i=0;i<2;i++)
                {
                    var q=P(x+.042f*k,z+.042f*(i%2==0?1:-1),.279f);
                    Tube(q,q+Up*.115f,.007f,.007f,0x364553,5);
                }
                for(int j=0;j<3;j++)
                {
                    var foot=P(x,z,-.269f+j*.124f);
                    if(k==1)Box(foot,.216f,.112f,.21f,0xA8A39F);
                    Box(foot+P(.097f*k,side*.093f),.045f,.109f,.056f,0xC6C6BC);
                }
            }
        }

        void PierFixtures(Vector3 p,Vector3 d,float s)
        {
            using var lod=scenery.Include(Batch.Near);
            var t=Vector3.Cross(d,Up);
            Vector3 At(float x,float z,float y)=>p+s*(x*t+z*d+Up*y);
            for(int side=-1;side<=1;side+=2)
            {
                var post=At(side*.131f,.177f,.03f);
                var mate=At(side*.131f,-.086f,.03f);
                Tube(mate-Up*.119f*s,mate+Up*.077f*s,.023f*s,.021f*s,0x425267,9);
                Tube(mate+Up*.074f*s,mate+Up*.095f*s,.032f*s,.031f*s,0xEDA030,9);
                var last=post+Up*.041f*s;
                for(int k=1;k<=6;k++)
                {
                    float a=k/6f;
                    var next=Vector3.Lerp(post,mate,a)+Up*(.041f-.025f*Sin(PI*a))*s;
                    Shaft(last,next,.006f*s,.006f*s,0xECD4A0,5);
                    last=next;
                }
                for(int j=-3;j<=3;j++)
                {
                    var stud=At(.112f*side,.057f*j,.024f);
                    Tube(stud,stud+Up*.006f*s,.009f*s,.007f*s,0x37435C,6);
                }
            }
        }
    }
}
