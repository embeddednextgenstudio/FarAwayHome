#if UNITY_EDITOR
using FarAwayHome.SpaceTravel;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Repairs the missing spaceport exterior model in the currently open Unity scene.
/// Explicitly opt-in: it never edits the original model asset or other scene geometry.
/// </summary>
public static class FAHSpaceportShipInstaller
{
    const string ModelPath = "Assets/Own created 3D Objects/spaceship/Vesper9_Explorer.obj";
    const string InstalledName = "FAH Vesper9 Explorer - Spaceport Exterior";

    [MenuItem("Tools/Far Away Home/Space Travel/Fix Missing Spaceship")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Exit Play Mode", "Stop Play Mode before installing the spaceship.", "OK");
            return;
        }

        FAHSpaceTravelManager manager = Object.FindObjectOfType<FAHSpaceTravelManager>();
        if (manager == null || manager.FirstSpaceport == null || manager.FirstSpaceport.LandingAnchor == null)
        {
            EditorUtility.DisplayDialog("Spaceport not ready",
                "Open the city scene and generate both spaceports first. The travel manager and City 1 landing anchor are required.", "OK");
            return;
        }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            EditorUtility.DisplayDialog("Ship model missing",
                "Could not load " + ModelPath + ". Check that the model exists and has imported successfully.", "OK");
            return;
        }

        GameObject installed = GameObject.Find(InstalledName);
        if (installed == null)
        {
            installed = (GameObject)PrefabUtility.InstantiatePrefab(model, manager.gameObject.scene);
            if (installed == null)
            {
                EditorUtility.DisplayDialog("Instantiation failed", "Unity could not instantiate the ship model.", "OK");
                return;
            }
            Undo.RegisterCreatedObjectUndo(installed, "Install Vesper9 spaceport spaceship");
            installed.name = InstalledName;
        }

        // Place a wrapper at the dock, leaving the original imported model untouched.
        Transform anchor = manager.FirstSpaceport.LandingAnchor;
        Undo.RecordObject(installed.transform, "Align spaceship at landing pad");
        installed.transform.SetParent(null, true);
        installed.transform.localScale = Vector3.one;
        installed.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        installed.SetActive(true);

        // Center visible geometry over the pad and raise its lowest point to deck level.
        Renderer[] renderers = installed.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            EditorUtility.DisplayDialog("No visible ship geometry",
                "The imported Vesper9 model has no MeshRenderer. Inspect its import settings.", "OK");
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        float horizontal = Mathf.Max(bounds.size.x, bounds.size.z);
        if (horizontal > 0.01f)
        {
            // The generated pad is 34 m across; allow room for clearance.
            float scale = Mathf.Clamp(28f / horizontal, 0.001f, 1000f);
            installed.transform.localScale *= scale;
        }

        renderers = installed.GetComponentsInChildren<Renderer>(true);
        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        Vector3 delta = new Vector3(anchor.position.x - bounds.center.x,
            anchor.position.y - bounds.min.y + 0.35f,
            anchor.position.z - bounds.center.z);
        installed.transform.position += delta;

        // Store a dedicated ship-pivot anchor, because the runtime manager
        // resets exterior ship position to LandingAnchor during Awake.
        // Move the landing anchor to the corrected root pivot (not the visual center).
        Undo.RecordObject(anchor, "Match landing anchor to ship model pivot");
        anchor.position = installed.transform.position;
        anchor.rotation = installed.transform.rotation;

        Undo.RecordObject(manager, "Assign exterior spaceship");
        manager.ExteriorShip = installed.transform;

        // The cockpit-only reference cannot serve as a nine-room walkable interior.
        GameObject giantInterior = GameObject.Find("FAH Giant Spaceship - Generated");
        if (giantInterior != null)
        {
            Undo.RecordObject(manager, "Connect walkable spaceship interior");
            manager.InteriorRoot = giantInterior.transform;
            Transform atrium = giantInterior.transform.Find("Central Atrium");
            if (atrium != null)
            {
                Transform arrival = giantInterior.transform.Find("Space Travel Interior Arrival");
                if (arrival == null)
                {
                    var arrivalObject = new GameObject("Space Travel Interior Arrival");
                    Undo.RegisterCreatedObjectUndo(arrivalObject, "Create ship interior arrival");
                    arrival = arrivalObject.transform;
                    arrival.SetParent(giantInterior.transform, false);
                    arrival.position = atrium.position + Vector3.up * 1.1f;
                }
                manager.InteriorArrival = arrival;
            }
        }

        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        Selection.activeGameObject = installed;
        SceneView.lastActiveSceneView?.FrameSelected();
        Debug.Log("FAH: Vesper9 ship installed on City 1 pad and linked to Space Travel Manager. Save the scene (Ctrl+S), enter Play Mode, and check boarding.", installed);
        EditorUtility.DisplayDialog("Spaceship installed",
            "Vesper9_Explorer is now placed at City 1 and linked to the travel manager. Save the scene with Ctrl+S, then press Play. If your giant interior exists, it was also linked.", "OK");
    }
}
#endif
