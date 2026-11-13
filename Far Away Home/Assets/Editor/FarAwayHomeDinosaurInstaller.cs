#if UNITY_EDITOR
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FarAwayHomeDinosaurInstaller
{
    const string Base = "Assets/FerociousIndustries/PBRDinosaurs/";
    const string GroupName = "FAH Mars Dinosaur Wildlife";
    static readonly string[] PrefabPaths =
    {
        Base + "PBRVelociraptor/Prefabs/PBR/LODG/Raptor_Animated_LODG_Blue.prefab",
        Base + "PBRVelociraptor/Prefabs/PBR/LODG/Raptor_Animated_LODG_Green.prefab",
        Base + "PBRVelociraptor/Prefabs/PBR/LODG/Raptor_Animated_LODG_Orange.prefab",
        Base + "PBRStegasaurus/Prefabs/LODG/Stegasaurus_Green.prefab",
        Base + "PBRStegasaurus/Prefabs/LODG/Stegasaurus_Purple.prefab",
        Base + "PBRPachycephalasaurus/Prefabs/PBR/Pachycephalasaurus_SandFemale.prefab",
        Base + "PBRPachycephalasaurus/Prefabs/PBR/Pachycephalasaurus_Blue.prefab"
    };
    static readonly string[] Controllers =
    {
        Base + "PBRVelociraptor/Animators/DemoAnimatorWalk.controller",
        Base + "PBRVelociraptor/Animators/DemoAnimatorWalk.controller",
        Base + "PBRVelociraptor/Animators/DemoAnimatorWalk.controller",
        Base + "PBRStegasaurus/Animators/DemoAnimator_Walk.controller",
        Base + "PBRStegasaurus/Animators/DemoAnimator_Walk.controller",
        Base + "PBRPachycephalasaurus/Animators/DemoAnimatorWalk.controller",
        Base + "PBRPachycephalasaurus/Animators/DemoAnimatorWalk.controller"
    };
    static readonly string[] Calls =
    {
        Base + "PBRVelociraptor/Audio Clips/",
        Base + "PBRVelociraptor/Audio Clips/",
        Base + "PBRVelociraptor/Audio Clips/",
        Base + "PBRStegasaurus/Audio Clips/",
        Base + "PBRStegasaurus/Audio Clips/",
        Base + "PBRPachycephalasaurus/Audio Clips/",
        Base + "PBRPachycephalasaurus/Audio Clips/"
    };

    [MenuItem("Tools/Far Away Home/World/Populate Mars with Dinosaurs")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Mars Dinosaurs", "Exit Play Mode first.", "OK");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Mars Dinosaurs", "Open Main_Scene first.", "OK");
            return;
        }
        GameObject existing = GameObject.Find(GroupName);
        if (existing != null)
        {
            EditorUtility.DisplayDialog("Mars Dinosaurs",
                "Dinosaurs are already installed. Use Remove Mars Dinosaurs before reinstalling.", "OK");
            Selection.activeObject = existing;
            return;
        }
        List<GameObject> prefabs = new List<GameObject>();
        for (int i = 0; i < PrefabPaths.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPaths[i]);
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("Mars Dinosaurs",
                    "Missing dinosaur prefab: " + PrefabPaths[i], "OK");
                return;
            }
            prefabs.Add(prefab);
        }

        Transform player = null;
        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null) player = tagged.transform;
        Vector3 center = player != null ? player.position : Vector3.zero;
        Random.State previousRandom = Random.state;
        Random.InitState(13087);
        GameObject group = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group, "Populate Mars with Dinosaurs");
        int spawned = 0;
        List<Vector3> placed = new List<Vector3>();
        try
        {
            // A modest number for a mid-range laptop; place outside the colony.
            for (int i = 0; i < 15; i++)
            {
                int kind = i % prefabs.Count;
                bool placedOne = false;
                for (int attempt = 0; attempt < 55 && !placedOne; attempt++)
                {
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    float radius = Random.Range(85f, 235f);
                    Vector3 probe = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    if (!TryLandscape(probe, out Vector3 ground)) continue;
                    if (Mathf.Abs(ground.y - center.y) > 75f) continue;
                    bool tooClose = false;
                    foreach (Vector3 prior in placed)
                        if ((prior - ground).sqrMagnitude < 14f * 14f) { tooClose = true; break; }
                    if (tooClose) continue;
                    // Avoid structures and characters within a small area.
                    Collider[] nearby = Physics.OverlapSphere(ground + Vector3.up * 2f, 7f);
                    foreach (Collider hit in nearby)
                    {
                        if (hit is TerrainCollider) continue;
                        string n = hit.name.ToLowerInvariant();
                        if (n.Contains("building") || n.Contains("colony") || n.Contains("player") ||
                            n.Contains("wall") || n.Contains("base") || n.Contains("road"))
                        { tooClose = true; break; }
                    }
                    if (tooClose) continue;

                    GameObject dino = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[kind], scene);
                    if (dino == null) continue;
                    Undo.RegisterCreatedObjectUndo(dino, "Add Mars Dinosaur");
                    dino.name = "Mars Dinosaur - " + prefabs[kind].name + " " + (spawned + 1);
                    dino.transform.SetParent(group.transform, true);
                    dino.transform.position = ground;
                    dino.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    // Prefab original scale is preserved.
                    foreach (Animator animator in dino.GetComponentsInChildren<Animator>(true))
                    {
                        if (animator.runtimeAnimatorController == null)
                            animator.runtimeAnimatorController =
                                AssetDatabase.LoadAssetAtPath<AnimatorController>(Controllers[kind]);
                        animator.applyRootMotion = false;
                    }
                    FarAwayHomeDinosaurRoamer roam = dino.AddComponent<FarAwayHomeDinosaurRoamer>();
                    roam.Home = ground;
                    roam.WanderRadius = kind < 3 ? 24f : 13f;
                    roam.MoveSpeed = kind < 3 ? 1.8f : .8f;
                    roam.ActivationDistance = 125f;
                    roam.Calls = FindCalls(Calls[kind]);
                    placed.Add(ground);
                    spawned++;
                    placedOne = true;
                }
            }
        }
        finally { Random.state = previousRandom; }
        if (spawned == 0)
        {
            Undo.DestroyObjectImmediate(group);
            EditorUtility.DisplayDialog("Mars Dinosaurs",
                "No suitable ground colliders found. Add/enable TerrainCollider or a landscape MeshCollider named Terrain, Ground, Mars or Landscape, then try again.", "OK");
            return;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = group;
        EditorUtility.DisplayDialog("Mars Dinosaurs",
            "Placed " + spawned + " animated dinosaur prefabs on detected Mars ground. " +
            "Save Main_Scene (Ctrl+S). They wander locally, make occasional sounds, and pause movement when far from the player. " +
            "If you want more, adjust the installer count and reinstall.", "OK");
    }

    static AudioClip[] FindCalls(string directory)
    {
        List<AudioClip> clips = new List<AudioClip>();
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { directory.TrimEnd('/') });
        for (int i = 0; i < guids.Length && clips.Count < 3; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!(path.ToLowerInvariant().Contains("roar") || path.ToLowerInvariant().Contains("growl") ||
                  path.ToLowerInvariant().Contains("bark"))) continue;
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) clips.Add(clip);
        }
        return clips.ToArray();
    }

    static bool TryLandscape(Vector3 position, out Vector3 ground)
    {
        ground = Vector3.zero;
        RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * 350f,
            Vector3.down, 800f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        bool found = false;
        foreach (RaycastHit hit in hits)
        {
            if (Vector3.Angle(hit.normal, Vector3.up) > 32f) continue;
            string name = hit.collider.name.ToLowerInvariant();
            if (!(hit.collider is TerrainCollider) &&
                !name.Contains("terrain") && !name.Contains("ground") &&
                !name.Contains("mars") && !name.Contains("landscape")) continue;
            if (hit.point.y > best)
            {
                best = hit.point.y;
                ground = hit.point;
                found = true;
            }
        }
        return found;
    }

    [MenuItem("Tools/Far Away Home/World/Remove Mars Dinosaurs")]
    public static void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject group = GameObject.Find(GroupName);
        if (group == null) return;
        Undo.DestroyObjectImmediate(group);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
}
#endif
