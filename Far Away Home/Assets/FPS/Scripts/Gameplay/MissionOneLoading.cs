using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    // Survives the title scene until the orbital camera has its first shot.
    public sealed class MissionOneLoading : MonoBehaviour
    {
        static MissionOneLoading active;
        AsyncOperation load;
        Texture2D mars;
        GUIStyle text;
        float started;

        public static void Begin()
        {
            if (active) return;
            active = new GameObject("Mission 01 · orbital transfer").AddComponent<MissionOneLoading>();
            DontDestroyOnLoad(active.gameObject);
            active.started = Time.realtimeSinceStartup;
            active.mars = Resources.Load<Texture2D>("MarsTravel/MarsSurface");
        }

        public static void Track(AsyncOperation operation)
        {
            if (active) active.load = operation;
        }

        internal static void Close()
        {
            if (!active) return;
            active.gameObject.SetActive(false);
            Destroy(active.gameObject);
            active = null;
        }

        void Update()
        {
            if (load == null || !load.isDone) return;
            if (SceneManager.GetActiveScene().name != "Main_Scene" ||
                Time.realtimeSinceStartup - started > 90f) Close();
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            var prior = GUI.color;
            GUI.depth = -20000;
            float w = Screen.width, h = Screen.height;
            float time = Time.realtimeSinceStartup - started;
            var amber = new Color(1f,.65f,.29f);
            var pale = new Color(.83f,.93f,.95f);
            void Fill(Rect area, Color color)
            {
                GUI.color = color;
                GUI.DrawTexture(area,Texture2D.whiteTexture);
            }
            Fill(new Rect(0,0,w,h),new Color(.015f,.033f,.047f));
            if (mars)
            {
                GUI.color = new Color(.73f,.56f,.44f,.68f);
                GUI.DrawTextureWithTexCoords(new Rect(0,0,w,h),mars,
                    new Rect(.17f+time*.003f,.3f,.55f,.55f*h/w));
            }
            Fill(new Rect(0,0,w,h),new Color(.015f,.03f,.05f,.52f));
            float left = w*.085f;
            float top = h*.62f;
            float length = w*.46f;
            text ??= new GUIStyle(GUI.skin.label) { fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft };
            void Caption(string line,float y,float size,Color color)
            {
                GUI.color = Color.white;
                text.normal.textColor=color;
                text.fontSize=Mathf.Max(12,Mathf.RoundToInt(Mathf.Min(w*.055f,h*size)));
                GUI.Label(new Rect(left,y,w*.84f,h*.1f),line,text);
            }
            Caption("MISSION 01     /     MARS ORBIT",top-h*.09f,.024f,amber);
            Caption("GLASS MERIDIAN",top,.064f,pale);
            float progress=load==null ? 0f : Mathf.Clamp01(load.progress/.9f);
            Fill(new Rect(left,top+h*.12f,length,3f),new Color(.6f,.75f,.8f,.28f));
            Fill(new Rect(left,top+h*.12f,length*progress,3f),amber);
            Fill(new Rect(left+length*Mathf.Repeat(time*.42f,1f),top+h*.12f-3f,4f,9f),pale);
            Caption(load!=null && load.isDone ? "ACQUIRING ORBITAL FEED" :
                $"LOADING MARS    {Mathf.RoundToInt(progress*100f)}%",top+h*.135f,.021f,pale);
            GUI.color=prior;
            GUI.depth=depth;
        }
    }
}
