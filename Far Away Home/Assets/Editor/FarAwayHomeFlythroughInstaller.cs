using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds a repeat-safe optional cinematic route through the generated nine-room spaceship.</summary>
public static class FarAwayHomeFlythroughInstaller
{
    [MenuItem("Tools/Far Away Home/Create Spaceship Cinematic Flythrough")]
    static void Create()
    {
        GameObject ship = GameObject.Find("FAH Giant Spaceship - Generated");
        if (ship == null)
        {
            EditorUtility.DisplayDialog("Flythrough", "Open Main_Scene and build the giant spaceship first. No changes made.", "OK");
            return;
        }
        string[] rooms = { "Crew Quarters", "Central Atrium", "Reactor Core", "Central Atrium", "Command Bridge", "Hangar" };
        foreach (string name in rooms)
            if (ship.transform.Find(name) == null)
            {
                EditorUtility.DisplayDialog("Flythrough", "Cannot find spaceship room: " + name, "OK");
                return;
            }

        GameObject host = GameObject.Find("FAH Cinematic Flythrough");
        if (host == null)
        {
            host = new GameObject("FAH Cinematic Flythrough");
            Undo.RegisterCreatedObjectUndo(host, "Create cinematic flythrough");
        }
        // Keep the cinematic camera out of gameplay by default.
        Camera camera = host.GetComponent<Camera>();
        if (camera == null) camera = Undo.AddComponent<Camera>(host);
        camera.fieldOfView = 65f;
        camera.depth = 100f;
        camera.enabled = false;
        AudioListener listener = host.GetComponent<AudioListener>();
        if (listener != null) Object.DestroyImmediate(listener);

        FarAwayHomeFlythrough fly = host.GetComponent<FarAwayHomeFlythrough>();
        if (fly == null) fly = Undo.AddComponent<FarAwayHomeFlythrough>(host);
        fly.Duration = 22f;
        fly.PlayOnEnable = true;
        fly.HideOtherCameras = true;
        fly.FreezeGameTime = false;

        Transform path = host.transform.Find("Waypoints");
        if (path == null)
        {
            GameObject holder = new GameObject("Waypoints");
            Undo.RegisterCreatedObjectUndo(holder, "Create cinematic waypoints");
            holder.transform.SetParent(host.transform, false);
            path = holder.transform;
        }
        // Preserve manually edited waypoints on subsequent installer runs.
        if (path.childCount == 0)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                Transform room = ship.transform.Find(rooms[i]);
                GameObject point = new GameObject((i + 1).ToString("00") + " - " + rooms[i]);
                Undo.RegisterCreatedObjectUndo(point, "Create flythrough waypoint");
                point.transform.SetParent(path, true);
                point.transform.position = room.position + new Vector3(0f, 2.7f, 0f);
            }
        }
        Transform[] waypoints = new Transform[path.childCount];
        for (int i = 0; i < path.childCount; i++)
            waypoints[i] = path.GetChild(i);
        for (int i = 0; i < waypoints.Length; i++)
        {
            Vector3 direction = (i + 1 < waypoints.Length ? waypoints[i + 1].position - waypoints[i].position :
                waypoints[i].position - waypoints[i - 1].position);
            direction.y = 0f;
            if (direction.sqrMagnitude > .01f) waypoints[i].rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
        fly.Waypoints = waypoints;
        host.transform.SetPositionAndRotation(waypoints[0].position, waypoints[0].rotation);
        host.SetActive(false); // opt-in preview: never hijack the normal game on Play.\n        EditorUtility.SetDirty(fly);
        EditorSceneManager.MarkSceneDirty(host.scene);
        Selection.activeGameObject = host;
        EditorUtility.DisplayDialog("Flythrough ready",
            "Created a 22-second camera path through the real spaceship. The entire flythrough GameObject is INACTIVE by default to protect gameplay. To preview, enter Play Mode, enable its Camera component, then activate the FAH Cinematic Flythrough GameObject in the Hierarchy. For an intro VIDEO, record this camera with Unity Recorder and import the resulting video into the intro scene.", "OK");
    }
}
