using System;
using System.Linq;
using UMA.CharacterSystem;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

internal sealed class FAHCharacterStudio : EditorWindow
{
    GameObject source, weapon;
    DynamicCharacterAvatar avatar;
    Editor avatarEditor;
    string dnaFilter = "", wardrobeSlot = "Chest", wardrobeRecipe = "";
    Color skin = Color.white, hair = Color.black, eyes = Color.gray;
    bool showInspector;
    void OnDisable() { if (avatarEditor) DestroyImmediate(avatarEditor); }
    void Appearance()
    {
        EditorGUILayout.LabelField("UMA Appearance Workshop", EditorStyles.boldLabel);
        var selected = (DynamicCharacterAvatar)EditorGUILayout.ObjectField("Scene avatar", avatar, typeof(DynamicCharacterAvatar), true);
        if (selected != avatar) { avatar = selected; if (avatarEditor) DestroyImmediate(avatarEditor); avatarEditor = null; }
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Create male UMA")) CreateAvatar("Human Male 3.0");
            if (GUILayout.Button("Create female UMA")) CreateAvatar("Human Female 3.0");
        }
        if (!avatar) return;
        if (GUILayout.Button("Focus character in Scene view")) { Selection.activeGameObject = avatar.gameObject; if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected(); }
        if (GUILayout.Button("Male race")) avatar.ChangeRace("Human Male 3.0");
        if (GUILayout.Button("Female race")) avatar.ChangeRace("Human Female 3.0");
        dnaFilter = EditorGUILayout.TextField("Filter facial/body DNA", dnaFilter);
        var values = avatar.GetDNAValues();
        if (values != null)
        foreach (var pair in values.OrderBy(x => x.Key))
        {
            if (pair.Key.IndexOf(dnaFilter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            EditorGUI.BeginChangeCheck();
            float v = EditorGUILayout.Slider(ObjectNames.NicifyVariableName(pair.Key), pair.Value, 0, 1);
            if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(avatar, "Edit character DNA"); avatar.SetDNA(pair.Key, v, true); EditorUtility.SetDirty(avatar); }
        }
        skin = EditorGUILayout.ColorField("Skin", skin); hair = EditorGUILayout.ColorField("Hair", hair); eyes = EditorGUILayout.ColorField("Eyes", eyes);
        if (GUILayout.Button("Apply colors")) { avatar.SetColorValue("Skin", skin); avatar.SetColorValue("Hair", hair); avatar.SetColorValue("Eyes", eyes); avatar.UpdateColors(true); }
        wardrobeSlot = EditorGUILayout.TextField("Wardrobe slot", wardrobeSlot);
        wardrobeRecipe = EditorGUILayout.TextField("Indexed recipe name", wardrobeRecipe);
        if (GUILayout.Button("Equip wardrobe recipe") && !string.IsNullOrWhiteSpace(wardrobeRecipe)) { avatar.SetSlot(wardrobeSlot, wardrobeRecipe); avatar.BuildCharacter(); }
        showInspector = EditorGUILayout.Foldout(showInspector, "Full UMA wardrobe, DNA and preview controls");
        if (showInspector) { Editor.CreateCachedEditor(avatar, null, ref avatarEditor); if (avatarEditor) avatarEditor.OnInspectorGUI(); }
        if (GUILayout.Button("Save editable UMA definition")) { string p = EditorUtility.SaveFilePanelInProject("Save UMA definition", characterName, "txt", "Save appearance preset"); if (!string.IsNullOrEmpty(p)) { System.IO.File.WriteAllText(p, avatar.GetAvatarDefinitionString(false, false)); AssetDatabase.Refresh(); } }
        if (GUILayout.Button("Load editable UMA definition")) { string p = EditorUtility.OpenFilePanel("Load UMA definition", Application.dataPath, "txt"); if (!string.IsNullOrEmpty(p)) avatar.LoadAvatarDefinition(System.IO.File.ReadAllText(p)); }
    }
    void CreateAvatar(string race)
    {
        const string path = "Assets/UMA/Core/Defaults/UMADynamicCharacterAvatar.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) { Debug.LogError("UMA starter prefab missing: " + path); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (!go) return;
        Undo.RegisterCreatedObjectUndo(go, "Create UMA character"); go.name = characterName;
        avatar = go.GetComponentInChildren<DynamicCharacterAvatar>();
        if (!avatar) { Debug.LogError("Starter prefab has no DynamicCharacterAvatar"); return; }
        avatar.ChangeRace(race); Selection.activeGameObject = go;
    }
    string characterName = "Rosey";
    AnimationClip idle, walk, run, aim, fire, reload;
    float health = 100, speed = 3.5f, accuracy = .75f;
    bool armed;
    Vector2 scroll;
    [MenuItem("Far Away Home/Character Studio")]
    static void Open() => GetWindow<FAHCharacterStudio>("Character Studio");
    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Far Away Home Character Studio", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Customize an UMA avatar using its wardrobe and DNA tools, then bake it with UMA Prefab Maker. Assign the baked humanoid prefab here.", MessageType.Info);
        characterName = EditorGUILayout.TextField("Character name", characterName);
        Appearance();
        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Baked character export", EditorStyles.boldLabel);
        source = (GameObject)EditorGUILayout.ObjectField("Baked UMA prefab", source, typeof(GameObject), false);
        if (source)
        {
            var preview = AssetPreview.GetAssetPreview(source);
            if (preview) GUILayout.Label(preview, GUILayout.Width(160), GUILayout.Height(160));
        }
        EditorGUILayout.LabelField("Animation clips", EditorStyles.boldLabel);
        idle = Clip("Idle", idle); walk = Clip("Walk", walk); run = Clip("Run", run);
        armed = EditorGUILayout.Toggle("Armed character", armed);
        if (armed)
        {
            aim = Clip("Aim", aim); fire = Clip("Fire", fire); reload = Clip("Reload", reload);
            weapon = (GameObject)EditorGUILayout.ObjectField("Weapon prefab", weapon, typeof(GameObject), false);
            accuracy = EditorGUILayout.Slider("Accuracy (profile)", accuracy, 0, 1);
        }
        health = EditorGUILayout.FloatField("Health (profile)", health);
        speed = EditorGUILayout.FloatField("Movement speed", speed);
        EditorGUILayout.HelpBox("Exports a humanoid prefab and animation controller. Combat states and profile values are setup data; existing NPC AI must be connected in a later integration.", MessageType.Info);
        string error = Validate();
        if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
        using (new EditorGUI.DisabledScope(error != null))
            if (GUILayout.Button("Export character prefab")) Export();
        EditorGUILayout.EndScrollView();
    }
    static AnimationClip Clip(string label, AnimationClip clip) => (AnimationClip)EditorGUILayout.ObjectField(label, clip, typeof(AnimationClip), false);
    string Validate()
    {
        if (!source || !EditorUtility.IsPersistent(source)) return "Assign a baked UMA prefab.";
        var animator = source.GetComponentInChildren<Animator>(true);
        if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman) return "A valid humanoid Animator avatar is required.";
        if (!idle || !walk || !run) return "Assign idle, walk and run clips.";
        if (armed && (!weapon || !aim || !fire || !reload)) return "Assign weapon and combat clips.";
        if (string.IsNullOrWhiteSpace(characterName) || characterName.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || characterName.Contains("/") || characterName.Contains("\\")) return "Enter a valid character name.";
        if (health <= 0 || speed <= 0) return "Health and speed must be positive.";
        return null;
    }
    void Export()
    {
        string path = EditorUtility.SaveFilePanelInProject("Export character", characterName.ToLowerInvariant() + "-uma", "prefab", "For Rosey use Assets/Resources/WorldAdditions/rosey-uma.prefab");
        if (string.IsNullOrEmpty(path)) return;
        if (AssetDatabase.LoadMainAssetAtPath(path)) { EditorUtility.DisplayDialog("Existing prefab", "Choose a new path to avoid overwriting a character.", "OK"); return; }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        if (!instance) return;
        try
        {
            instance.name = characterName;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = instance.GetComponentInChildren<Animator>(true);
            string controllerPath = AssetDatabase.GenerateUniqueAssetPath(System.IO.Path.ChangeExtension(path, ".controller"));
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var machine = controller.layers[0].stateMachine;
            var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(idle, 0); tree.AddChild(walk, .5f); tree.AddChild(run, 1);
            var locomotion = machine.AddState("Locomotion"); locomotion.motion = tree; machine.defaultState = locomotion;
            if (armed)
            {
                AddCombat("Aim", aim); AddCombat("Fire", fire); AddCombat("Reload", reload);
                void AddCombat(string name, AnimationClip clip)
                {
                    controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
                    var state = machine.AddState(name); state.motion = clip;
                    var enter = machine.AddAnyStateTransition(state); enter.hasExitTime = false; enter.canTransitionToSelf = false; enter.AddCondition(AnimatorConditionMode.If, 0, name);
                    var exit = state.AddTransition(locomotion); exit.hasExitTime = true; exit.exitTime = 1;
                }
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var agent = instance.GetComponent<NavMeshAgent>();
            if (!agent) agent = instance.AddComponent<NavMeshAgent>();
            agent.speed = speed;
            agent.enabled = false;
            var saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
            if (saved)
            {
                System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(path, ".json"), JsonUtility.ToJson(new Profile { characterName = characterName, health = health, speed = speed, accuracy = accuracy, armed = armed, weaponAssetPath = weapon ? AssetDatabase.GetAssetPath(weapon) : "" }, true));
                AssetDatabase.Refresh(); AssetDatabase.SaveAssets(); Selection.activeObject = saved;
            }
        }
        finally { DestroyImmediate(instance); }
    }
    [Serializable] sealed class Profile { public string characterName, weaponAssetPath; public float health, speed, accuracy; public bool armed; }
}
