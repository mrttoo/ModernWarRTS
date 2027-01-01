using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        static PolyartData blueTank,redTank;

        void AssembleTank(float pivotX)
        {
            var model=enemy
                ? (redTank??=new PolyartData(Resources.Load<TextAsset>("RedTankPolyart"),true))
                : (blueTank??=new PolyartData(Resources.Load<TextAsset>("TankPolyart"),true));
            Part(suspension,"Armored hull",Vector3.zero,m=>
            {
                model.Draw(m,0,this);
                foreach(int side in Signs)
                {
                    // The distant chassis stands in for the two animated belts.
                    if(m.Far)
                        m.Side(TrackOffset*side,.171f,Rubber,(-.37f,.094f),(-.32f,.18f),
                            (.32f,.18f),(.37f,.094f),(.29f,.004f),(-.29f,.004f));
                    if(level<2)continue;
                    for(int i=0;i<2;i++)
                        m.Armor(-.221f+.178f*i,.212f,.273f*side,.17f,.099f,.052f,trim,.014f);
                    if(level==4)m.Box(-.13f,.225f,.301f*side,.279f,.019f,.009f,Gold);
                }
            });
            turret=Pivot(suspension,"Traverse",new Vector3(pivotX,.314f,0));
            Part(turret,"Mantlet",Vector3.zero,m=>
            {
                model.Draw(m,1,this);
                // Cover the inner end of the sliding barrel at all elevations.
                m.Rod(new(.158f,.094f,0),new(.226f,.094f,0),.06f,Steel,8);
                if(level<2)return;
                foreach(int side in Signs)
                {
                    m.Armor(-.157f,.098f,.192f*side,.125f,.105f,.068f,shade,.012f);
                    for(int i=1;i<level;i++)
                        m.Box(-.203f+.024f*i,.098f,.227f*side,.012f,.056f,.006f,Gold);
                }
            });
            muzzle=gun=Part(turret,"Cannon",Vector3.zero,m=>
            {
                model.Draw(m,2,this);
                // The red export leaves a wedge open behind the muzzle brake.
                if(enemy)m.Rod(new(.542f,.094f,0),new(.662f,.094f,0),.045f,Steel,8);
            });
            muzzlePoint=new Vector3(.724f,.094f,0);
        }
    }
}
