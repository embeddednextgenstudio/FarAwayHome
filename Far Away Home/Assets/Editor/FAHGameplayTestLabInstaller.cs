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

    [MenuItem("Tools/Far Away Home/Test Lab/SAFE Reset Arquivo (Disable All Instances)")]
    public static void SafeResetArquivo()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before resetting Arquivo.", "OK");
            return;
        }
        int disabled = 0;
        var scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Arquivo Companion" && t.name != "Arquivo Model (check scale and orientation)" &&
                    t.name != "Arquivo placeholder - import Robot_02__Black__ok" &&
                    t.name != "TEST LAB - Arquivo and Flamethrower") continue;
                if (t.name == "TEST LAB - Arquivo and Flamethrower")
                {
                    // Keep unrelated pickup and test instructions active.
                    continue;
                }
                if (t.gameObject.activeSelf)
                {
                    Undo.RecordObject(t.gameObject, "Disable Arquivo for FPS safety");
                    t.gameObject.SetActive(false);
                    disabled++;
                }
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog("Arquivo isolated", "Disabled " + disabled +
            " Arquivo object(s). Test FPS controls now. Do not enable Arquivo until its FBX hierarchy is inspected.", "OK");
    }

    [MenuItem("Tools/Far Away Home/Test Lab/Repair Arquivo in Open Scene")]
    public static void RepairArquivo()
    {
        var dog = GameObject.Find("Arquivo Companion");
        var player = FindPlayer();
        if (!dog || !player)
        {
            EditorUtility.DisplayDialog("Arquivo repair", "Open the test scene with Arquivo and the FPS player first.", "OK");
            return;
        }
        var ai = dog.GetComponent<FAHArquivoCompanion>();
        if (!ai) ai = dog.AddComponent<FAHArquivoCompanion>();
        ai.Player = player.transform;
        ai.Follow = false;
        ai.FollowDistance = 3.5f;
        ai.MinimumCameraDistance = 2.5f;
        ai.Follow = false; // First test: stationary and safely away from camera.
        dog.transform.position = player.transform.position - player.transform.forward * 4f + player.transform.right * 2f;
        foreach (var visual in dog.GetComponentsInChildren<Renderer>(true))
        {
            var go = visual.gameObject;
            go.layer = 2;
        }
        var visualRoot = ai.Visual ? ai.Visual : (dog.transform.childCount > 0 ? dog.transform.GetChild(0) : null);
        if (visualRoot)
        {
            ai.Visual = visualRoot;
            foreach (var t in visualRoot.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            foreach (var collider in visualRoot.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            foreach (var rb in visualRoot.GetComponentsInChildren<Rigidbody>(true))
                UnityEngine.Object.DestroyImmediate(rb);
            var renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > .0001f) visualRoot.localScale *= .7f / b.size.y;
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                visualRoot.position += new Vector3(dog.transform.position.x - b.center.x,
                    dog.transform.position.y - b.min.y, dog.transform.position.z - b.center.z);
            }
        }
        // Keep the robot isolated until FPS controls and FBX hierarchy are verified.
        dog.SetActive(false);
        EditorUtility.SetDirty(dog);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Arquivo repaired",
            "Arquivo has been resized and DISABLED for safety. Verify FPS controls first. Do not enable the robot until its model hierarchy has been inspected.", "OK");
    }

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
            EditorUtility.DisplayDialog("Use original scene", "Open your original gameplay scene, not the existing test lab.", "OK");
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
        dog.transform.position = player.transform.position - player.transform.forward * 4f + player.transform.right * 2f;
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
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > .0001f) visual.transform.localScale *= .7f / b.size.y;
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                visual.transform.position += new Vector3(dog.transform.position.x - b.center.x,
                    dog.transform.position.y - b.min.y, dog.transform.position.z - b.center.z);
            }
            foreach (var t in visual.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            ai.Visual = visual.transform;
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(collider);
            foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true))
                UnityEngine.Object.DestroyImmediate(rb);
            // Model proportions are unknown: deliberately do not guess a rig or force scale.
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
        dog.SetActive(false);
        Selection.activeGameObject = dog;
        EditorUtility.DisplayDialog("Test lab created",
            "Created Gameplay_TestLab.unity. Arquivo starts DISABLED for safety. Verify player movement first. " +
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
