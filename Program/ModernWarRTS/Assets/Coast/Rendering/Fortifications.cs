using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Coast
{
    internal sealed partial class ModelGeometry
    {
        internal Mesh FortMesh(Fortification type)
        {
            if(type==Fortification.Crater)
            {
                // A scorched bowl, a broken lip and a skirt of displaced earth.
                Vector3 Ring(int i,int ring)
                {
                    i%=18;
                    float a=i*PI/9,noise=Sin(4.3f*i+1)*.05f;
                    float r=ring==0?.29f+noise:ring==1?.53f+noise:ring==2?.62f+noise:.77f+noise;
                    float y=ring==0?-.07f:ring==1?.082f+noise*.6f:ring==2?.069f+noise*.4f:.008f;
                    return new Vector3(Cos(a)*r,y,Sin(a)*r);
                }
                for(int i=0;i<18;i++)
                {
                    var inside=Vector3.down;
                    Face(Vector3.down*.105f,Ring(i,0),Ring(i+1,0),inside,i%3==0?0x432B23:0x352321);
                    for(int j=0;j<3;j++)
                    {
                        int color=j==0?(i%2==0?0x654030:0x573326):j==1?0xC08047:i%3==0?0x9A5832:0x865032;
                        Face(Ring(i,j),Ring(i,j+1),Ring(i+1,j+1),inside,color,Ring(i+1,j));
                    }
                    if(i%3==1)
                        Armor(Ring(i,2).x,.103f,Ring(i,2).z,.124f,.083f,.105f,0x73422C,.032f,.018f);
                }
            }
            else
            {
                bool concrete=type==Fortification.Bunker;
                Armor(0,.008f,0,1.38f,.028f,1.08f,0x593923,.18f);
                for(int i=-5;i<=5;i++)Box(.108f*i,.031f,0,.096f,.03f,.68f,i%2==0?0x956138:0x81512F);
                foreach(int s in new[]{-1,1})
                {
                    if(concrete)
                    {
                        Armor(0,.117f,s*.44f,1.34f,.23f,.24f,0x6D7471,.073f,.028f);
                        Box(0,.261f,s*.47f,1.07f,.093f,.246f,0x1F2D30);
                        Armor(0,.342f,s*.44f,1.39f,.10f,.33f,0xAAB4A5,.066f,.01f);
                        for(int i=-1;i<=1;i++)Box(i*.53f,.265f,s*.47f,.108f,.102f,.26f,0x7F9187);
                        Armor(s*.585f,.183f,0,.203f,.35f,.76f,0x899788,.048f,.012f);
                    }
                    else
                    {
                        Armor(0,.058f,s*.43f,1.32f,.155f,.29f,0x8D542A,.094f,.045f);
                        Box(0,.082f,s*.29f,1.22f,.156f,.052f,0x5D3927);
                        for(int i=-2;i<=2;i++)
                        {
                            Box(i*.273f,.093f,s*.268f,.05f,.19f,.044f,0xCB9055);
                            Armor(i*.268f,.164f,s*.432f,.259f,.099f,.189f,i%2==0?0xDBB773:0xCBA05E,.044f,.012f);
                        }
                        for(int i=-1;i<=1;i++)Armor(s*.61f,.092f,.185f*i,.218f,.137f,.173f,0xAF804A,.05f,.02f);
                    }
                }
                if(concrete)
                {
                    // Open centre keeps the occupying squad readable from above.
                    Armor(0,.411f,.377f,1.28f,.087f,.483f,0x7D8D77,.072f,.008f);
                    for(int i=-2;i<=2;i++)
                        Box(i*.23f,.398f,-.435f,.217f,.019f,.239f,i%2==0?0x849580:0x92A18A);
                    Box(-.38f,.46f,.38f,.272f,.025f,.226f,0x414D41);
                    for(int i=-2;i<=2;i++)Box(-.38f,.479f,.38f+.039f*i,.218f,.017f,.018f,0x8E9E91);
                    Rod(new Vector3(.51f,.44f,.49f),new Vector3(.51f,.79f,.49f),.017f,0x243036);
                    Box(.51f,.783f,.49f,.052f,.056f,.052f,0xFFB732);
                }
            }
            return Build(type.ToString());
        }
    }

    sealed partial class StageView
    {
        readonly Mesh[] fortMeshes=new Mesh[4];
        MeshFilter[] forts;
        float[] craterImpact;
        Texture2D excavation;

        void DelayCrater(StrategyTile tile,float duration)
        {
            if(tile.fort!=Fortification.Crater)return;
            int id=tile.id;
            var old=forts[id];
            if(old&&old.gameObject.activeSelf&&old.sharedMesh==fortMeshes[(int)Fortification.Crater])return;
            if(craterImpact[id]==0||craterImpact[id]>clock+duration)craterImpact[id]=clock+duration;
        }

        void DrawForts(StrategyMatch match)
        {
            if(!match.FortificationsEnabled)return;
            pendingFortBlast=false;
            bool changed=false;
            foreach(var tile in match.Tiles)
            {
                var filter=forts[tile.id];
                if(!filter&&tile.fort==Fortification.None)continue;
                var type=match.Visible(tile)?tile.fort:Fortification.None;
                // Only a change observed in sight is a new destruction event.
                bool built=filter&&filter.gameObject.activeSelf&&filter.sharedMesh!=fortMeshes[(int)Fortification.Crater];
                if(type==Fortification.Crater&&clock<craterImpact[tile.id])
                {
                    if(built)pendingFortBlast=true;
                    continue;
                }
                if(type==Fortification.Crater&&built)
                    BreakFort(tile,filter.transform,filter.sharedMesh==fortMeshes[(int)Fortification.Bunker]);
                craterImpact[tile.id]=0;
                int index=(int)type;
                if(type==Fortification.None)
                {
                    if(!filter||!filter.gameObject.activeSelf)continue;
                    filter.gameObject.SetActive(false);
                }
                else
                {
                    if(!fortMeshes[index])fortMeshes[index]=new ModelGeometry().FortMesh(type);
                    if(!filter)
                    {
                        var go=new GameObject("Field cover");
                        go.transform.SetParent(map.transform,false);
                        go.transform.localPosition=tile.center;
                        filter=forts[tile.id]=go.AddComponent<MeshFilter>();
                        go.AddComponent<MeshRenderer>().sharedMaterial=paint;
                    }
                    else if(filter.gameObject.activeSelf&&filter.sharedMesh==fortMeshes[index])continue;
                    filter.sharedMesh=fortMeshes[index];
                    filter.gameObject.SetActive(true);
                }
                excavation.SetPixel(tile.col,tile.row,type==Fortification.Crater?Color.white:Color.black);
                changed=true;
            }
            if(changed)excavation.Apply(false);
            DrawFortBreaks(match);
        }
    }
}
