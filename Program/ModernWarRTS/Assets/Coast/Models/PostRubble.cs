using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Reuse the post's actual team-coloured walls. The defense gun has its
        // own rules and remains on the surviving corner of the foundation.
        sealed class BrokenPost
        {
            internal Transform rubble;
            internal Vector3 mount;
            internal readonly List<Transform> intact=new();
            internal readonly List<(Transform piece,Vector3 origin,Quaternion rotation,float delay,float tilt,float drop)> pieces=new();
        }
        BrokenPost broken;
        internal bool IsRuin=>broken!=null;

        internal void BreakPost(bool animate)
        {
            if(broken!=null)return;
            broken=new BrokenPost{mount=turret.localPosition};
            foreach(Transform child in body)
                if(child!=turret&&child.gameObject.activeSelf)broken.intact.Add(child);
            if(animate)
            {
                foreach(var part in parts)
                {
                    var pivot=part.filter.transform;
                    if(!pivot.gameObject.activeInHierarchy||pivot.IsChildOf(turret)||
                       part.renderer==standard||part.renderer==towerStandard)continue;
                    var mesh=part.current[1];
                    if(!mesh)continue;
                    if(pivot==radar||pivot==fullRoof||pivot==fieldRoof||mesh.bounds.size.x<1)
                    {
                        AddSection(pivot,mesh,pivot==radar?.86f:1.27f,pivot==radar?87:-34);
                        continue;
                    }
                    if(!fractures.TryGetValue(mesh,out var walls))
                    {
                        walls=ModelGeometry.Split(mesh,0,4);
                        foreach(var wall in walls)if(wall)detailMeshes.Add(wall);
                        fractures.Add(mesh,walls);
                    }
                    for(int j=0;j<walls.Length;j++)
                        if(walls[j])AddSection(pivot,walls[j],1.04f+.185f*j,(j<2?1:-1)*(j%3==0?29:14));
                }
            }
            foreach(var child in broken.intact)child.gameObject.SetActive(false);
            var key=(kind,enemy,level,"Collapsed command post");
            if(!meshes.TryGetValue(key,out var ruin))
            {
                var m=new ModelGeometry();
                Ruins(m);
                meshes[key]=ruin=m.Build("Command post ruins");
            }
            broken.rubble=MeshPart(body,key.Item4,Vector3.zero,ruin);

            void AddSection(Transform pivot,Mesh mesh,float delay,float tilt)
            {
                var piece=MeshPart(body,"Failing wall",pivot.localPosition,mesh);
                piece.localScale=pivot.localScale;
                piece.localRotation=pivot.localRotation;
                float drop=pivot.localPosition.y+mesh.bounds.max.y*pivot.localScale.y+.44f;
                broken.pieces.Add((piece,pivot.localPosition,pivot.localRotation,delay,tilt,drop));
            }
        }

        internal void CollapsePost(float age)
        {
            if(broken==null)return;
            float fall=SmoothStep(0,1,(age-1.51f)/.89f);
            turret.localPosition=Vector3.Lerp(broken.mount,new Vector3(.52f,.267f,-.52f),fall);
            broken.rubble.localPosition=Vector3.down*(.48f*(1-SmoothStep(0,1,(age-1.04f)/.83f)));
            foreach(var section in broken.pieces)
            {
                float t=Clamp01((age-section.delay)/.93f);
                float d=t*t;
                var p=section.origin+new Vector3(-section.tilt*.005f*d,-section.drop*d,.095f*d);
                section.piece.SetLocalPositionAndRotation(p,
                    Quaternion.Euler(9*d,section.tilt*.19f*d,section.tilt*d)*section.rotation);
            }
            if(age>=2.65f)ReleaseWalls();
        }

        void ReleaseWalls()
        {
            foreach(var section in broken.pieces)
            {
                section.piece.gameObject.SetActive(false);
                Object.Destroy(section.piece.gameObject);
            }
            broken.pieces.Clear();
        }

        internal void RestorePost()
        {
            if(broken==null)return;
            ReleaseWalls();
            broken.rubble.gameObject.SetActive(false);
            Object.Destroy(broken.rubble.gameObject);
            foreach(var child in broken.intact)child.gameObject.SetActive(true);
            turret.localPosition=broken.mount;
            broken=null;
        }

        static void Ruins(ModelGeometry m)
        {
            m.Armor(0,.034f,0,1.62f,.085f,1.59f,0x4C4850,.33f);
            m.Armor(0,.082f,0,1.37f,.043f,1.31f,0x282832,.23f);
            m.Armor(.52f,.154f,-.52f,.405f,.224f,.411f,0x645E60,.061f,.032f);
            // Broken courses, exposed reinforcement and fallen roof beams.
            for(int i=0;i<22;i++)
            {
                float a=i*2.4f;
                float r=.18f+.48f*Abs(Sin(a*1.6f));
                float x=r*Cos(a),z=r*Sin(a);
                float h=.086f+.128f*Abs(Cos(a*4));
                m.Armor(x,.091f+h*.38f,z,.21f+.14f*Abs(Sin(a)),h,.207f,
                    i%3==0?0xAB9C89:i%3==1?0x524E53:0x716C69,.037f,.025f,.008f,.047f*Sin(a));
            }
            for(int j=0;j<6;j++)
            {
                float a=j*PI/3;
                var p=new Vector3(.68f*Cos(a),.07f,.68f*Sin(a));
                var tangent=new Vector3(-Sin(a),0,Cos(a));
                float height=.15f+.21f*Abs(Sin(7*a));
                m.Rod(p,p+Vector3.up*height,.137f,0x8F8277,5,.097f);
                m.Rod(p+Vector3.up*height,p+Vector3.up*(height+.13f)+tangent*.074f,.012f,0x353642,5);
                m.Rod(p+Vector3.up*height,-p*.42f+Vector3.up*.213f,.054f,j%2==0?0x41404A:0x635346,4);
            }
            m.Side(-.67f,.09f,0xA29381,(-.54f,.066f),(-.54f,.44f),(-.32f,.39f),(-.24f,.24f),(.08f,.14f),(.08f,.07f));
            m.Side(.62f,.11f,0x776D66,(-.31f,.07f),(-.29f,.16f),(.04f,.235f),(.13f,.39f),(.37f,.31f),(.38f,.07f));
        }
    }
}
