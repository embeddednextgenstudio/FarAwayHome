using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FAHSceneProbe : MonoBehaviour
{
    static string pending;
    static string loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (SceneManager.GetActiveScene().name != "SceneProbeMenu") return;
        var probe = new GameObject("Scene load probe");
        DontDestroyOnLoad(probe);
        probe.AddComponent<FAHSceneProbe>();
        SceneManager.sceneLoaded += Loaded;
        Debug.Log("FAH SCENE PROBE: control loaded");
        var args = System.Environment.GetCommandLineArgs();
        int index = System.Array.IndexOf(args, "-fahProbe");
        if (index >= 0 && index + 1 < args.Length) StartProbe(args[index + 1]);
    }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        loaded = scene.name;
        Debug.Log("FAH SCENE PROBE: loaded " + loaded);
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fahProbe") >= 0)
            Application.Quit(0);
    }

    void OnGUI()
    {
        var area = new Rect(24, 24, 420, 550);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Label(pending ?? loaded ?? "Control scene loaded");
        if (pending == null)
        {
            for (int i = 1; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (GUILayout.Button(name, GUILayout.Height(43))) StartProbe(name);
            }
        }
        else if (loaded == pending && GUILayout.Button("Return to probe menu", GUILayout.Height(45)))
        {
            pending = null;
            SceneManager.LoadScene("SceneProbeMenu");
        }
        GUILayout.EndArea();
    }

    static void StartProbe(string scene)
    {
        pending = scene;
        Debug.Log("FAH SCENE PROBE: loading " + scene);
        SceneManager.LoadSceneAsync(scene);
    }
}
