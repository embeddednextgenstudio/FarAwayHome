using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

internal sealed class FAHCharacterStudio : EditorWindow
{
    GameObject source, weapon;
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
