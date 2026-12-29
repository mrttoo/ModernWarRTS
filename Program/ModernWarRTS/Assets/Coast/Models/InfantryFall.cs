using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // A standing rifle and its gripping arms are drawn as one mesh. Only
        // separate them on impact, so marching formations retain their batching.
        internal sealed class Casualty
        {
            internal Transform person,left,right;
            internal Vector3 hip,landing;
            internal Quaternion facing;
            internal float phase,flight,scale;
            internal Drop helmet,rifle;
        }

        internal struct Drop
        {
            internal Transform item;
            internal Vector3 start,finish,pivot;
            internal Quaternion origin,rest;
            internal float duration;

            internal Drop(Transform item,Transform heldBy,Vector3 offset,Vector3 end,
                          Quaternion rest,float duration)
            {
                this.item=item;
                start=heldBy.TransformPoint(offset);
                origin=heldBy.rotation;
                pivot=offset;
                finish=end;
                this.rest=rest;
                this.duration=duration;
            }

            internal void Toss(float age,float scale,float height,float turns,float fade)
            {
                float t=Clamp01(age/duration);
                float bounce=Clamp01((age-duration)/.24f);
                var p=Vector3.Lerp(start,finish,.88f*t+.12f*bounce);
                p.y=Lerp(start.y,finish.y,t)+height*4*(t*(1-t)+.091f*bounce*(1-bounce));
                var rotation=Quaternion.Slerp(origin,rest,t)*
                    Quaternion.Euler(360*turns*t,0,360*t+Sin(PI*bounce)*19);
                item.localScale=Vector3.one*fade;
                item.SetPositionAndRotation(p-rotation*pivot*(scale*fade),rotation);
            }
        }

        internal Casualty[] ReleaseEquipment(bool blast,int seed)
        {
            var members=new Casualty[soldiers.Length];
            float scale=body.lossyScale.x;
            for(int i=0;i<members.Length;i++)
            {
                var person=soldiers[i];
                var chest=torsos[i];
                float phase=seed*1.37f+i*2.4f;
                float side=i==2?1:i==1?-1:Sin(phase)>0?1:-1;
                var forward=person.right;
                var across=person.forward;
                float spread=i==1?-.26f:i==2?.29f:0;
                var dest=person.position+scale*(across*(spread+.07f*Sin(phase))-
                    forward*((blast?.79f:.146f)+(blast?.24f:.051f)*Cos(phase)));
                var helmet=Part(body,"Loose helmet",Vector3.zero,RiflemanHelmet);
                var gun=Part(body,"Loose rifle",Vector3.zero,m=>{
                    RifleBody(m);
                    m.Rod(new(.255f,.007f,-.029f),new(.302f,.007f,-.029f),.014f,Ink,6);
                    m.Armor(.036f,.002f,-.029f,.076f,.042f,.034f,Steel,.006f);
                });
                // Remove the combined meshes (including any uniform headgear).
                foreach(Transform child in chest)child.gameObject.SetActive(false);
                var vest=Part(chest,"Fallen vest",new Vector3(0,-.111f,0),m=>RiflemanVest(m,true));
                Transform Arm(float sign)=>Part(chest,"Loose sleeve",new Vector3(0,.084f,.09f*sign),m=>{
                    var elbow=new Vector3(.008f,-.068f,0);
                    var hand=new Vector3(.018f,-.132f,0);
                    m.Rod(Vector3.zero,elbow,.034f,trim,7,.029f);
                    m.Armor(0,0,0,.073f,.066f,.058f,paint,.011f);
                    m.Rod(elbow,hand,.03f,trim,7,.023f);
                    m.Armor(hand.x,hand.y,0,.044f,.044f,.047f,Rubber,.008f);
                });
                float flight=blast?.88f+.08f*Cos(phase):.49f+.056f*Sin(phase);
                members[i]=new Casualty{
                    person=person,hip=chest.position,facing=person.rotation,phase=phase,scale=scale,
                    left=Arm(-1),right=Arm(1),landing=dest,flight=flight,
                    helmet=new Drop(helmet,vest,new Vector3(0,.306f,0),
                        dest+scale*(across*side*(blast?.52f:.282f)-forward*.31f),
                        person.rotation*Quaternion.Euler(0,phase*57,0),flight+.17f),
                    rifle=new Drop(gun,rifles[i],new Vector3(.147f,0,-.029f),
                        dest+scale*(forward*(blast?.55f:.314f)-across*side*.169f),
                        person.rotation*Quaternion.Euler(90,phase*82,0),flight+.029f)
                };
            }
            if(Palette>=0)
            {
                int team=Palette%8;
                Palette=-1;
                StrategyLivery(team,Kit);
            }
            SelectDetail(1);
            return members;
        }

        internal void Fall(Casualty c,int index,bool blast,float age,float fade)
        {
            float t=Clamp01(age/c.flight),ease=SmoothStep(0,1,t);
            float bounce=Clamp01((age-c.flight)/.23f);
            float arc=4*t*(1-t),hop=4*bounce*(1-bounce);
            float twist=Sin(c.phase);
            // The waist follows a ballistic arc for blasts. Under rifle fire
            // the knees fold first and the weight rolls back onto the pack.
            var hip=Vector3.Lerp(c.hip,c.landing,blast?t:ease);
            if(blast)hip.y+=(1.13f+.24f*twist)*(arc+.09f*hop);
            else hip.y+=c.scale*(-.031f*arc+.014f*hop);
            float angle=90*ease+(blast?24*arc:0)+5*hop;
            var rotation=c.facing*Quaternion.Euler((blast?49:12)*arc*twist,
                (blast?61:23)*twist*ease,angle);
            var waist=Vector3.up*.15f;
            c.person.localScale=Vector3.one*fade;
            c.person.SetPositionAndRotation(hip-rotation*waist*(c.scale*fade),rotation);
            var torso=torsos[index];
            torso.localPosition=waist;
            torso.localRotation=Quaternion.Euler(0,twist*11*ease,13*arc+2*ease);
            c.left.localRotation=Quaternion.Euler(39+twist*16+33*arc,0,58*(1-t)-29*ease);
            c.right.localRotation=Quaternion.Euler(-34+twist*18-45*arc,0,62*(1-t)-27*ease);
            for(int j=0;j<2;j++)
            {
                int leg=index*2+j;
                float side=j==0?-1:1;
                float bend=(blast?33:48)*arc+ease*(9+side*twist*7);
                legs[leg].SetLocalPositionAndRotation(waist+Vector3.forward*(side*FootOffset),
                    Quaternion.Euler(-side*(11*ease+arc*16),0,bend-21*ease));
                shins[leg].localRotation=Quaternion.Euler(0,0,-bend*1.72f);
                boots[leg].localRotation=Quaternion.Euler(0,side*17*ease,9*arc);
            }
            c.helmet.Toss(age,c.scale,blast?1.53f:.28f,blast?2:1,fade);
            c.rifle.Toss(age,c.scale,blast?1.08f:.129f,1,fade);
        }
    }
}
