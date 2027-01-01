using System.IO;
using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Shared packed geometry for the Meshy exports in Tools/Infantry.
        sealed class PolyartData
        {
            readonly byte[] data;
            readonly int[,] offsets;

            public PolyartData(TextAsset asset,bool tank=false)
            {
                int parts=tank?3:8;
                offsets=new int[3,parts];
                data=asset.bytes;
                using var reader=new BinaryReader(new MemoryStream(data));
                // TNK1 and RFL1 use the same quantized face format.
                if(reader.ReadUInt32()!=(tank?0x314B4E54:0x314C4652))throw new InvalidDataException(asset.name);
                for(int tier=0;tier<3;tier++)
                for(int part=0;part<parts;part++)
                {
                    offsets[tier,part]=(int)reader.BaseStream.Position;
                    int count=reader.ReadUInt16();
                    reader.BaseStream.Position+=21*count;
                }
                if(reader.BaseStream.Position!=data.Length)throw new InvalidDataException(asset.name);
            }

            public void Draw(ModelGeometry model,int part,UnitModel unit)
            {
                bool enemy=unit.enemy;
                int level=unit.level;
                using var reader=new BinaryReader(new MemoryStream(data));
                reader.BaseStream.Position=offsets[model.Detail,part];
                int count=reader.ReadUInt16();
                Vector3 Point()=>new Vector3(reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16())*.0001f;
                for(int i=0;i<count;i++)
                {
                    var a=Point();
                    var b=Point();
                    var c=Point();
                    int r=reader.ReadByte(),g=reader.ReadByte(),blue=reader.ReadByte();
                    int rgb=(r<<16)|(g<<8)|blue;
                    if(unit.kind==Kind.Tank)
                    {
                        // tanks.py bakes the livery palette directly.
                        model.Facet(a,b,c,rgb);
                        continue;
                    }
                    // Tag the painted plates with the same palette used by
                    // StrategyLivery. Leather, skin and gunmetal stay neutral.
                    if(unit.kind==Kind.Medic)
                    {
                        if(blue>r*1.75f&&blue>g*1.35f&&blue>80)
                            rgb=blue<145?unit.shade:blue<225?unit.paint:unit.light;
                        else if(g>80&&blue>95&&blue>=g*.93f&&r<g*.55f)rgb=unit.glass;
                    }
                    else if(!enemy&&blue>r*1.75f&&blue>g*1.35f&&blue>80)
                        rgb=level>=3&&part==0&&a.y>.21f?Porcelain:blue<145?Indigo:blue<225?Azure:Sky;
                    else if(!enemy&&g>80&&blue>95&&r<g*.55f)rgb=Cyan;
                    else if(enemy&&r>100&&r>g*2&&r>blue*2)
                        rgb=level>=3&&part==0&&a.y>.21f?0x414453:r<165?Garnet:Scarlet;
                    else if(enemy&&r>155&&g>88&&blue<g*.4f)rgb=0xFFAD00;
                    model.Facet(a,b,c,rgb);
                }
            }
        }

        static PolyartData blueRifleman,redRifleman,medicData;
        PolyartData Soldier()
        {
            if(kind==Kind.Medic)return medicData??=new PolyartData(Resources.Load<TextAsset>("MedicPolyart"));
            if(enemy)return redRifleman??=new PolyartData(Resources.Load<TextAsset>("RedInfantryPolyart"));
            return blueRifleman??=new PolyartData(Resources.Load<TextAsset>("InfantryPolyart"));
        }

        void AssembleSoldier(Transform person,Transform chest,int member)
        {
            var model=Soldier();
            Transform Piece(Transform parent,string name,Vector3 offset,int index)=>
                Part(parent,name,offset,m=>model.Draw(m,index,this));
            Piece(chest,"Helmet and vest",Vector3.zero,0);
            rifles[member]=Piece(chest,kind==Kind.Medic?"First aid kit":"Carbine",new Vector3(0,.083f,0),1);
            for(int side=0;side<2;side++)
            {
                int leg=member*2+side,part=2+side*3;
                string prefix=side==0?"Left ":"Right ";
                legs[leg]=Piece(person,prefix+"thigh",new Vector3(0,.15f,side==0?-FootOffset:FootOffset),part);
                shins[leg]=Piece(legs[leg],prefix+"shin",Vector3.down*Bone,part+1);
                boots[leg]=Piece(shins[leg],prefix+"boot",Vector3.down*Bone,part+2);
            }
        }
    }

    internal sealed partial class ModelGeometry
    {
        // The baker has already oriented each face. A point on that face
        // makes the normal test in Face preserve its winding.
        public void Facet(Vector3 a,Vector3 b,Vector3 c,int color)=>Face(a,b,c,a,color);
    }
}
