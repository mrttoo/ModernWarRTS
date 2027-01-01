using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Coast
{
    public sealed partial class UnitModel
    {
        public GameObject Root { get; }
        public Vector3 Muzzle => muzzle.TransformPoint(muzzlePoint);
        public Transform Body => body;
        public Vector3 RifleTip(int index) => rifles[index].TransformPoint(muzzlePoint);
        internal Vector3 EjectionPort(int index)=>rifles[index].TransformPoint(.112f,.011f,-.053f);

        const int Ink = 0x14203B, Rubber = 0x161A27, Steel = 0x46516B, Alloy = 0x8793AB,
            Porcelain = 0xFFF2D4, Cream = 0xDED4BA, Ice = 0xFFFDF0, Gold = 0xFFB80D,
            Azure = 0x1748BB, Sky = 0x317CFF, Indigo = 0x10295D, Cyan = 0x19EDFF,
            Scarlet = 0xE23828, Garnet = 0x8B1F21, Lava = 0xFF6D12;
        static readonly int[] Signs = { -1, 1 };

        readonly Kind kind;
        readonly bool enemy;
        readonly int level;
        readonly Material material;
        readonly int paint, shade, light, trim, glass;
        readonly Transform body;
        Transform muzzle, turret, gun, radar, rotor, stabilizers, tail, jet;
        Vector3 muzzlePoint;
        Transform[] soldiers, legs, rifles, towers, cannons;

        static readonly Dictionary<(Kind, bool, int, string), Mesh> meshes = new();

        // Instances and interface miniatures share immutable meshes for the life of the game.
        public static void ReleaseMeshes()
        {
            ReleaseDetailMeshes();
            blueRifleman=redRifleman=medicData=null;
            blueTank=redTank=null;
            foreach(var fabric in new[]{clothMaterial,capeMaterial})
            {
                if(!fabric)continue;
                if(Application.isPlaying)Object.Destroy(fabric);
                else Object.DestroyImmediate(fabric);
            }
            foreach (Mesh mesh in meshes.Values)
                if (mesh)
                {
                    if (Application.isPlaying) Object.Destroy(mesh);
                    else Object.DestroyImmediate(mesh);
                }
            meshes.Clear();
            for(int i=0;i<beltFrames.Length;i++)
            {
                if(!beltFrames[i])continue;
                if(Application.isPlaying)Object.Destroy(beltFrames[i]);
                else Object.DestroyImmediate(beltFrames[i]);
                beltFrames[i]=null;
            }
        }

        internal readonly int Kit;

        public UnitModel(Kind kind, bool enemy, int level, Material mat,bool worldLod=false,int kit=0)
        {
            Kit=kit;
            if(worldLod)parts=new List<MovingPart>(kind==Kind.Infantry?24:6);
            this.kind = kind;
            this.enemy = enemy;
            this.level = Mathf.Clamp(level, 1, 4);
            material = mat;
            paint = enemy ? Scarlet : Azure;
            shade = enemy ? Garnet : Indigo;
            light = enemy ? 0xFF6741 : Sky;
            trim = enemy ? 0x414453 : Porcelain;
            glass = enemy ? 0xFFAD00 : Cyan;

            Root = new GameObject(kind.ToString());
            body = Pivot(Root.transform, "Chassis", Vector3.zero);
            muzzle = body;
            switch (kind)
            {
                case Kind.Medic:
                case Kind.Infantry: Squad(); break;
                case Kind.Repair:
                case Kind.Rocket:
                case Kind.Mortar:
                case Kind.Destroyer:
                case Kind.Raider:
                case Kind.Heavy:
                case Kind.Hybrid:
                case Kind.Tank:
                case Kind.AA:
                case Kind.Artillery: TrackedVehicle(); break;
                case Kind.HQ:
                    if(Kit is 3 or 4)SkinnedHeadquarters();
                    else Headquarters();
                    break;
                case Kind.Escort:
                case Kind.Frigate:
                case Kind.Boat: Ship(); break;
                case Kind.Drone: Quadcopter(); break;
                case Kind.Heli: Helicopter(); break;
                case Kind.Fighter: Fighter(); break;
                case Kind.Boss: Fortress(); break;
            }
            if(Kit is 1 or 2)FitEquipment();
            Animate(0, 0, 0, 0, false);
        }

        static Transform Pivot(Transform parent, string name, Vector3 offset)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = offset;
            return t;
        }

        Transform Part(Transform parent, string name, Vector3 offset, Action<ModelGeometry> shape)
        {
            var key = (kind, enemy, level, name);
            if (!meshes.TryGetValue(key, out var mesh) || !mesh)
            {
                var geometry = new ModelGeometry(kind,enemy);
                shape(geometry);
                mesh = geometry.Build($"{kind} {name}");
                meshes[key] = mesh;
            }
            var part=MeshPart(parent,name,offset,mesh);
            if(parts!=null)RegisterLods(part,mesh,shape);
            return part;
        }

        Transform MeshPart(Transform parent,string name,Vector3 offset,Mesh mesh)
        {
            var t=Pivot(parent,name,offset);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return t;
        }

        public void PosePortrait()
        {
            Animate(0,0,0,0,false);
            if(kind==Kind.Tank)
            {
                var hinge=new Vector3(.21f,.094f,0);
                gun.localRotation=Quaternion.Euler(0,0,enemy?4:15);
                gun.localPosition=hinge-gun.localRotation*hinge;
            }
            if(kind==Kind.Infantry)
            {
                // A single rifleman's outline stays legible in the small shop tile.
                soldiers[0].localPosition=Vector3.zero;
                for(int i=1;i<soldiers.Length;i++)soldiers[i].gameObject.SetActive(false);
            }
        }

        public void Animate(float time, float move, float aim, float recoil, bool hold)
        {
            Pose(time,move,aim,hold,0,0,0,0,0,100,recoil);
        }

        internal void Pose(float time,float move,float aim,bool hold,float distance,float turn,
                           float bank,float pitch,float ready,float age,float recoil)
        {
            var yaw=Quaternion.Euler(0,aim,0);
            switch(kind)
            {
                case Kind.Medic:
                case Kind.Infantry:
                    March(time,move,aim,distance,ready,age,pitch);
                    break;
                case Kind.Repair:
                    Roll(distance,turn);
                    suspension.localRotation=Quaternion.Euler(bank*2,0,move*Mathf.Sin(distance*43)*.82f);
                    break;
                case Kind.Artillery:
                case Kind.Rocket:
                case Kind.Mortar:
                case Kind.Destroyer:
                case Kind.Raider:
                case Kind.Heavy:
                case Kind.Hybrid:
                case Kind.Tank:
                case Kind.AA:
                    Traverse(time,move,yaw,distance,turn,pitch,bank,hold,age,recoil);
                    break;
                case Kind.Escort:
                case Kind.Frigate:
                case Kind.Boat:
                    // Sail adds the local water slope after this turn and throttle trim.
                    body.localRotation=Quaternion.Euler(bank*4,0,move*(kind==Kind.Boat?3:1.25f)+recoil*.9f);
                    turret.localRotation=yaw;
                    gun.localPosition=-DeckAxis*(recoil*(kind==Kind.Escort?.091f:.123f));
                    if(radar)radar.localRotation=Quaternion.Euler(0,time*104,0);
                    break;
                case Kind.Drone:
                    body.localRotation=yaw*Quaternion.Euler(-bank*19,0,-11*move+recoil*6);
                    body.localPosition=Vector3.up*(.058f*Mathf.Sin(time*4.7f));
                    for(int i=0;i<props.Length;i++)
                        props[i].localRotation=Quaternion.Euler(0,(i%2==0?1:-1)*time*1350,0);
                    break;
                case Kind.Heli:
                    body.localRotation=yaw*Quaternion.Euler(2.9f*Mathf.Sin(time*2.4f)-bank*14,0,
                        -8*move+recoil*3-2*ready+1.8f*Mathf.Sin(time*2.06f));
                    rotor.localRotation=Quaternion.Euler(0,time*1025+22,0);
                    tail.localRotation=Quaternion.Euler(0,0,time*1530);
                    break;
                case Kind.Fighter:
                    body.localRotation=yaw*Quaternion.Euler(-bank*36+3*Mathf.Sin(time*2.3f),0,
                        2.1f*move+2.4f*Mathf.Sin(time*3.1f)-ready*3);
                    jet.localScale=new Vector3(.84f+.34f*move+.27f*Mathf.Abs(bank)+.1f*Mathf.Sin(time*43f),1,1);
                    break;
                case Kind.HQ:
                    radar.localRotation = Quaternion.Euler(0, -40 + 8 * Mathf.Sin(time*.67f), 0);
                    break;
                case Kind.Boss:
                    radar.localRotation = Quaternion.Euler(0,time*(level==3?78:12),0);
                    // Stagger the batteries in projection, independent of the firing direction.
                    const float deckYaw = -65;
                    body.localRotation = Quaternion.Euler(0, deckYaw, 0);
                    float traverse = Mathf.DeltaAngle(deckYaw, aim);
                    for (int i = 0; i < towers.Length; i++)
                    {
                        // Keep the outer mounts facing over the sea, clear of the radar dome.
                        float bearing = i switch
                        {
                            0 => Mathf.Clamp(traverse*.55f - 13, -20, 12),
                            1 => Mathf.Clamp(traverse + 14, 26, 52),
                            2 => 16,
                            _ => 9
                        };
                        towers[i].localRotation = Quaternion.Euler(0, bearing, 0);
                        if (i >= 2) cannons[i].localRotation = Quaternion.Euler(0, 0, 21);
                        cannons[i].localPosition = new Vector3(-recoil * (i<2 ? .11f : .04f),0,0);
                    }
                    break;
            }
        }
    }
}
