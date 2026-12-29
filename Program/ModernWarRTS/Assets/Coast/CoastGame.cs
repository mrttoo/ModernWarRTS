using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartFromTemplate()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "OutdoorsScene" ||
                FindAnyObjectByType<CoastGame>() != null) return;
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                go.SetActive(false);
            new GameObject("청람 해안").AddComponent<CoastGame>();
        }
    }

    public static class Field
    {
        public static bool Sea;
        public static Vector3 At(float x,float row)=>At(new Vector2(x+StageHex.Offset(Mathf.RoundToInt(row)),row));
        public static Vector3 At(Vector2 point)=>new Vector3(point.x,0,(2.5f-point.y)*StageHex.Pitch);
        public static (int x,int y) Pick(Vector3 p,bool wholeBoard=false)
        {
            for(int row=Sea?StageHex.SeaRow:1;row<=StageHex.LastRow;row++)
            {
                int col=Mathf.RoundToInt(p.x-StageHex.Offset(row));
                if(col<1||col>(wholeBoard?StageHex.Width:StageHex.Deploy))continue;
                var delta=p-At(col,row);
                if(Mathf.Abs(delta.x)+Mathf.Abs(delta.z)*1.7320508f<=1.00001f)return(col,row);
            }
            return (0,-1);
        }
    }
}
