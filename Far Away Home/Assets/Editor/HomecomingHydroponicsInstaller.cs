#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HomecomingHydroponicsInstaller
{
    [MenuItem("Tools/Far Away Home/Missions/Install Hydroponic Grow Station")]
    static void Install()
    {
        GameObject existing = GameObject.Find("FAH Hydroponic Grow Station");
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Hydroponics", "Grow station already exists; existing placement preserved.", "OK");
            return;
        }
        GameObject root = new GameObject("FAH Hydroponic Grow Station");
        Undo.RegisterCreatedObjectUndo(root, "Install hydroponics");
        Transform ship = GameObject.Find("FAH Giant Spaceship - Generated")?.transform;
        root.transform.position = (ship != null ? ship.position : Vector3.zero) + new Vector3(0f, 0f, 0f);
        GameObject tray = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tray.name = "Grow Tray";
        tray.transform.SetParent(root.transform, false);
        tray.transform.localPosition = new Vector3(0f, .7f, 0f);
        tray.transform.localScale = new Vector3(2.5f, .6f, 1.4f);
        GameObject plant = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        plant.name = "Seedling Placeholder";
        plant.transform.SetParent(root.transform, false);
        plant.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        plant.transform.localScale = new Vector3(.65f, .65f, .65f);
        HomecomingHydroponics hydro = Undo.AddComponent<HomecomingHydroponics>(root);
        hydro.PlantRenderer = plant.GetComponent<Renderer>();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Hydroponics installed",
            "A prototype grow station was created. Move it to a reachable ship room and save the scene. It unlocks after Mission 01 completion; E / Xbox X plants and harvests fruit. Fruit is a stored counter, not yet a consumable inventory item.", "OK");
    }
}
#endif
