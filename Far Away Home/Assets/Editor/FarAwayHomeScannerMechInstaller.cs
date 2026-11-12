#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using System.Collections.Generic;
using UnityEngine;

public sealed class FarAwayHomeScannerMechInstaller : EditorWindow
{
    const string MechName = "FAH Assault Mech - Prototype";
    const string ScannerName = "FAH Planetary Scanner";
    GameObject assaultMechModel;

    [MenuItem("Tools/Far Away Home/Gameplay/Install Scanner and Assault Mech")]
    static void Open() => GetWindow<FarAwayHomeScannerMechInstaller>("Scanner + Assault Mech");

    [MenuItem("Tools/Far Away Home/Gameplay/Configure Existing Assault Mech Animation")]
    static void ConfigureExisting()
    {
        GameObject mech = GameObject.Find(MechName);
        if (mech == null)
        {
            EditorUtility.DisplayDialog("Assault Mech", "Install the Assault Mech in Main_Scene first.", "OK");
            return;
        }
        ConfigureAnimation(mech);
        EditorSceneManager.MarkSceneDirty(mech.scene);
    }

    [MenuItem("Tools/Far Away Home/Gameplay/Enable Exploration Scanner")]
    static void EnableScanner()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Scanner", "Exit Play Mode before configuring.", "OK");
            return;
        }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Scanner", "Player-tagged GameObject not found in the open scene.", "OK");
            return;
        }
        FarAwayHomeScanner scanner = player.GetComponent<FarAwayHomeScanner>();
        if (scanner == null) scanner = Undo.AddComponent<FarAwayHomeScanner>(player);
        scanner.ViewCamera = player.GetComponentInChildren<Camera>(true);
        EditorUtility.SetDirty(scanner);
        int registered = RegisterScanSubjects(player);
        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = player;
        EditorUtility.DisplayDialog("Exploration Scanner",
            "Scanner enabled. Registered " + registered +
            " authored flora/fauna/personnel scan targets. Other collider objects can be scanned automatically." +
            "\n\nV / Xbox Y: visor   |   Hold Q / Xbox X: scan\nSave Main_Scene.", "OK");
    }

    static int RegisterScanSubjects(GameObject player)
    {
        int registered = 0;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!t.gameObject.scene.IsValid() || t.IsChildOf(player.transform)) continue;
            bool flower = t.name == "Luminous Flower" || t.name == "Crystal Frond";
            bool wildlife = t.name == "Hovering Alien Pollinator" || t.name == "Gliding Dino Bird";
            string lower = t.name.ToLowerInvariant();
            bool person = !flower && !wildlife && (lower.Contains("asuna") ||
                lower.Contains("companion") || lower.Contains("soldier") ||
                lower.Contains("colonist") || lower.Contains("civilian"));
            // Register a single top-level character, not every nested body part.
            if (person && t.parent != null &&
                (t.parent.name.ToLowerInvariant().Contains("companion") ||
                 t.parent.name.ToLowerInvariant().Contains("soldier") ||
                 t.parent.name.ToLowerInvariant().Contains("asuna")))
                person = false;
            if (!flower && !wildlife && !person) continue;
            FarAwayHomeScanTarget target = t.GetComponent<FarAwayHomeScanTarget>();
            if (target == null) target = Undo.AddComponent<FarAwayHomeScanTarget>(t.gameObject);
            target.Subject = t.name;
            target.Classification = person ? "PERSONNEL / HUMANOID" :
                (wildlife ? "XENOFAUNA" : "XENOBOTANY");
            target.Description = person
                ? "Humanoid individual detected. Identity, role and health records require authorized access."
                : wildlife
                    ? "A mobile alien organism adapted to this planet's exposed terrain. Observe its movement and habitat."
                    : "A resilient extraterrestrial plant. Its luminous structures may aid pollination or communication.";
            if (t.GetComponent<Collider>() == null)
            {
                SphereCollider collider = Undo.AddComponent<SphereCollider>(t.gameObject);
                collider.isTrigger = true;
                collider.radius = person ? .75f : (wildlife ? 1.1f : 1.6f);
                collider.center = person ? Vector3.up : (wildlife ? Vector3.zero : Vector3.up);
            }
            EditorUtility.SetDirty(target);
            registered++;
        }
        return registered;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Planetary Scanner + Assault Mech", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("The scanner works on tagged scan targets. The mech uses a lightweight placeholder chassis unless you provide an imported Assault Mech prefab. Install in Main_Scene, outside Play Mode.", MessageType.Info);
        assaultMechModel = (GameObject)EditorGUILayout.ObjectField("Optional Assault Mech Model", assaultMechModel, typeof(GameObject), false);
        if (GUILayout.Button("Install Scanner + Mech", GUILayout.Height(35))) Install();
    }

    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Installation", "Exit Play Mode first.", "OK"); return;
        }
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Main_Scene.unity")
        {
            EditorUtility.DisplayDialog("Installation", "Open Assets/Main_Scene.unity first.", "OK"); return;
        }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Installation", "Player-tagged GameObject not found.", "OK"); return;
        }

        FarAwayHomeScanner scanner = player.GetComponent<FarAwayHomeScanner>();
        if (scanner == null) scanner = Undo.AddComponent<FarAwayHomeScanner>(player);
        scanner.ViewCamera = player.GetComponentInChildren<Camera>(true);
        EditorUtility.SetDirty(scanner);

        RegisterScanSubjects(player);

        GameObject existing = GameObject.Find(MechName);
        if (existing == null)
        {
            GameObject mech = new GameObject(MechName);
            Undo.RegisterCreatedObjectUndo(mech, "Create Assault Mech");
            mech.transform.position = player.transform.position + player.transform.forward * 12f;
            mech.transform.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            FarAwayHomeAssaultMech controller = mech.AddComponent<FarAwayHomeAssaultMech>();
            GameObject cockpit = new GameObject("Pilot Seat");
            cockpit.transform.SetParent(mech.transform, false);
            cockpit.transform.localPosition = new Vector3(0f, 2.4f, .2f);
            controller.Cockpit = cockpit.transform;
            if (assaultMechModel != null)
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(assaultMechModel);
                model.name = "Assault Mech - Imported Visual";
                model.transform.SetParent(mech.transform, false);
                model.transform.localPosition = Vector3.zero;
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                    c.enabled = false;
            }
            else
            {
                AddPart(mech.transform, PrimitiveType.Cube, "Armored Torso",
                    new Vector3(0f,2.1f,0f),new Vector3(2.1f,1.6f,1.7f));
                AddPart(mech.transform, PrimitiveType.Cube, "Left Leg",
                    new Vector3(-.75f,.85f,0f),new Vector3(.55f,1.7f,.65f));
                AddPart(mech.transform, PrimitiveType.Cube, "Right Leg",
                    new Vector3(.75f,.85f,0f),new Vector3(.55f,1.7f,.65f));
                AddPart(mech.transform, PrimitiveType.Cylinder, "Left Cannon",
                    new Vector3(-1.3f,2.3f,.8f),new Vector3(.35f,1.1f,.35f));
                AddPart(mech.transform, PrimitiveType.Cylinder, "Right Cannon",
                    new Vector3(1.3f,2.3f,.8f),new Vector3(.35f,1.1f,.35f));
            }
        }
        GameObject configuredMech = GameObject.Find(MechName);
        if (configuredMech != null) ConfigureAnimation(configuredMech);
        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = player;
        EditorUtility.DisplayDialog("Scanner and mech installed",
            "Scanner: V toggles visor; hold Q to scan flora, fauna, humans and other objects. Mech: approach and press E, WASD to move, left-click to fire, E to exit. Save Main_Scene. These are first-pass prototypes; test before relying on them for combat.", "OK");
    }

    static void ConfigureAnimation(GameObject mech)
    {
        FarAwayHomeAssaultMech controller = mech.GetComponent<FarAwayHomeAssaultMech>();
        if (controller == null) return;
        Animator animator = mech.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            EditorUtility.DisplayDialog("Mech animation",
                "No Animator found on the mech visual. Assign the imported mech model to the installer, or add its Animator to the model.", "OK");
            return;
        }
        controller.MechAnimator = animator;
        var clips = new List<AnimationClip>();
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Mech" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", System.StringComparison.OrdinalIgnoreCase))
                    clips.Add(clip);
        }
        // Keep a supplied controller if it already has the movement parameter.
        if (animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.name == "Moving" && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    EditorUtility.SetDirty(controller);
                    return;
                }
        }
        AnimationClip idle = FindClip(clips, "idle", "stand", "wait");
        AnimationClip walk = FindClip(clips, "walk", "move", "run", "forward");
        if (walk == null)
        {
            EditorUtility.DisplayDialog("Mech animation",
                "No walking animation clip was found in Assets/Mech. The third-person camera is enabled, but animated legs require a compatible walk clip. Check the model import error in Console.", "OK");
            EditorUtility.SetDirty(controller);
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated"))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated/Mech"))
            AssetDatabase.CreateFolder("Assets/FarAwayHomeGenerated", "Mech");
        string pathController = "Assets/FarAwayHomeGenerated/Mech/FAH_AssaultMech_Animator.controller";
        AnimatorController animatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(pathController);
        if (animatorController == null)
            animatorController = AnimatorController.CreateAnimatorControllerAtPath(pathController);
        foreach (ChildAnimatorState child in animatorController.layers[0].stateMachine.states)
            animatorController.layers[0].stateMachine.RemoveState(child.state);
        foreach (AnimatorControllerParameter parameter in animatorController.parameters)
            animatorController.RemoveParameter(parameter);
        animatorController.AddParameter("Moving", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine stateMachine = animatorController.layers[0].stateMachine;
        AnimatorState idleState = stateMachine.AddState("Idle");
        idleState.motion = idle != null ? idle : walk;
        idleState.speed = idle != null ? 1f : 0f;
        AnimatorState walkState = stateMachine.AddState("Walk");
        walkState.motion = walk;
        stateMachine.defaultState = idleState;
        AnimatorStateTransition startWalking = idleState.AddTransition(walkState);
        startWalking.hasExitTime = false;
        startWalking.duration = .15f;
        startWalking.AddCondition(AnimatorConditionMode.If, 0f, "Moving");
        AnimatorStateTransition stopWalking = walkState.AddTransition(idleState);
        stopWalking.hasExitTime = false;
        stopWalking.duration = .15f;
        stopWalking.AddCondition(AnimatorConditionMode.IfNot, 0f, "Moving");
        animator.runtimeAnimatorController = animatorController;
        animator.applyRootMotion = false;
        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Assault Mech animator configured: Idle=" + (idle != null ? idle.name : "static") +
            ", Walk=" + walk.name + ". Third-person camera activates on entry.");
    }

    static AnimationClip FindClip(List<AnimationClip> clips, params string[] terms)
    {
        foreach (string term in terms)
            foreach (AnimationClip clip in clips)
                if (clip.name.IndexOf(term, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return clip;
        return null;
    }

    static void AddPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pos;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
    }
}
#endif
