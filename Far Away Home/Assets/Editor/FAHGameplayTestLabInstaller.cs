#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.FPS.Gameplay;

/// <summary>Creates a test-only scene copy; never edits the original gameplay scene.</summary>
public static class FAHGameplayTestLabInstaller
{
    const string ScenePath = "Assets/FPS/Scenes/Gameplay_TestLab.unity";
    const string ModelName = "Robot_02__Black__ok";
    const string FlamethrowerPickup = "Assets/FPS/Prefabs/Pickups/Pickup_OwnSciFiFlamethrower.prefab";

    [MenuItem("Tools/Far Away Home/Test Lab/Create Test Lab From Open Scene")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Open a gameplay scene first",
                "Open your existing playable FPS scene (with a player), save it, then run this command.", "OK");
            return;
        }
        if (!FindPlayer())
        {
            EditorUtility.DisplayDialog("No player in scene",
                "Open an existing gameplay scene containing PlayerCharacterController, not the main menu.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) &&
            !EditorUtility.DisplayDialog("Replace test scene?",
                "Gameplay_TestLab already exists. Overwrite the test copy? Your source scene is untouched.",
                "Overwrite", "Cancel")) return;

        if (scene.path == ScenePath)
        {
            EditorUtility.DisplayDialog("Open the original gameplay scene",
                "Do not generate a test lab from Gameplay_TestLab itself. Open the original playable scene first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveScene(scene, ScenePath, true))
        {
            EditorUtility.DisplayDialog("Save failed", "Could not create the test scene copy.", "OK");
            return;
        }
        var test = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var player = FindPlayer();
        var root = new GameObject("TEST LAB - Arquivo and Flamethrower");
        var dog = new GameObject("Arquivo Companion");
        dog.transform.SetParent(root.transform);
        // Start behind and to the side, outside the first-person camera view.
        dog.transform.position = player.transform.position - player.transform.forward * 3.5f + player.transform.right * 2f;
        dog.transform.position = new Vector3(dog.transform.position.x, player.transform.position.y, dog.transform.position.z);
        var ai = dog.AddComponent<FAHArquivoCompanion>();
        ai.Player = player.transform;

        var model = FindArquivoModel();
        if (model)
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, test);
            visual.name = "Arquivo Model (check scale and orientation)";
            visual.transform.SetParent(dog.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            // Normalize the imported FBX to a 0.7m standing height, regardless of its source units.
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                if (bounds.size.y > 0.0001f)
                {
                    visual.transform.localScale *= Mathf.Clamp(0.7f / bounds.size.y, 0.000001f, 100000f);
                    bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    visual.transform.position += new Vector3(dog.transform.position.x - bounds.center.x,
                        dog.transform.position.y - bounds.min.y, dog.transform.position.z - bounds.center.z);
                }
            }
            // Keep the visual out of FPS collision and raycast queries.
            foreach (var t in visual.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            ai.Visual = visual.transform;
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true))
                UnityEngine.Object.DestroyImmediate(rb);
            // Rig-specific walking animation remains a separate task.
        }
        else
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            marker.name = "Arquivo placeholder - import Robot_02__Black__ok.fbx";
            marker.transform.SetParent(dog.transform, false);
            marker.transform.localScale = new Vector3(.65f, .45f, 1f);
            marker.transform.localPosition = Vector3.up * .45f;
            UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
            ai.Visual = marker.transform;
            Debug.LogWarning("Arquivo FBX not found in Assets. Import Robot_02__Black__ok.fbx then recreate the Test Lab.");
        }

        var pickup = AssetDatabase.LoadAssetAtPath<GameObject>(FlamethrowerPickup);
        if (pickup)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(pickup, test);
            instance.name = "TEST - Flamethrower Pickup";
            instance.transform.SetParent(root.transform);
            instance.transform.position = player.transform.position + player.transform.forward * 3f + Vector3.up * .8f;
        }
        else Debug.LogWarning("Flamethrower pickup not built. Install/build it first, then recreate Test Lab.");

        var sign = new GameObject("TEST LAB Instructions");
        sign.transform.SetParent(root.transform);
        sign.AddComponent<FAHTestLabInstructions>();
        EditorSceneManager.MarkSceneDirty(test);
        EditorSceneManager.SaveScene(test);
        Selection.activeGameObject = dog;
        EditorUtility.DisplayDialog("Test lab created",
            "Created Gameplay_TestLab.unity from the playable scene. Press Play. G = Follow/Stay; H = Come. " +
            "Arquivo FBX and flamethrower pickup are added when available.", "OK");
    }

    static PlayerCharacterController FindPlayer()
    {
        return UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
    }

    static GameObject FindArquivoModel()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Model"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path)
                .Equals(ModelName, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }
}
#endif
