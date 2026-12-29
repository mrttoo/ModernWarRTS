using UnityEngine;

namespace Coast
{
    sealed partial class StageView
    {
        Texture2D commander;
        public Texture2D Commander()=>commander??=Resources.Load<Texture2D>("HanDoyun");
    }
}
