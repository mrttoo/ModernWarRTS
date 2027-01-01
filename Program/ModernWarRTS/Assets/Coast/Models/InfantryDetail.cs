using UnityEngine;

namespace Coast
{
    public sealed partial class UnitModel
    {
        // Recessed lens with a deep housing, a metallic bezel and a catchlight.
        static void Optic(ModelGeometry m,Vector3 p,float r,int lens,int frame)
        {
            var f=Vector3.right*r;
            m.Rod(p-f*.6f,p+f*.18f,r,Ink,10);
            m.Ring(p,p+f*.42f,r*.96f,r*.72f,frame);
            m.Rod(p+f*.14f,p+f*.34f,r*.71f,lens,10,r*.62f);
            var q=p+f*.35f+new Vector3(0,.21f,-.22f)*r;
            m.Rod(q,q+f*.035f,r*.16f,Ice,8);
        }

    }
}
