#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Builds a configured Mars colonist from UMA 3 sample assets already in this project.</summary>
public static class FarAwayHomeUmaColonistSetup
{
    const string Root = "Assets/UMA/UMA3/";
    const string PrefabPath = "Assets/FarAwayHomeGenerated/MarsUMAColonist.prefab";
    const string ControllerPath = "Assets/FarAwayHomeGenerated/MarsUMAColonist.controller";

    [MenuItem("Tools/Far Away Home/World/Configure Clothed Animated UMA Colonists")]
    static void Configure()
    {
        string sourcePath = Root + "Getting Started/UMADynamicCharacterAvatar Variant.prefab";
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
        {
            EditorUtility.DisplayDialog("UMA Colonists", "The repaired UMA sample prefab is missing: " + sourcePath, "OK");
            return;
        }
        string[] recipes = { "colors_top_Recipe", "colors_top_bottom_Recipe", "shoe_low_white_Recipe" };
        foreach (string recipe in recipes)
            if (AssetDatabase.LoadAssetAtPath<Object>(Root + "Wearables/Wardrobe/" + recipe + ".asset") == null)
            {
                EditorUtility.DisplayDialog("UMA Colonists", "Missing UMA wardrobe recipe: " + recipe, "OK");
                return;
            }

        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated"))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");

        AnimatorController controller = CreateController();
        if (controller == null) return;

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            instance.name = "MarsUMAColonist";
            MonoBehaviour avatar = null;
            foreach (MonoBehaviour component in instance.GetComponents<MonoBehaviour>())
                if (component != null && component.GetType().Name == "DynamicCharacterAvatar")
                { avatar = component; break; }
            if (avatar == null)
            {
                Debug.LogError("UMA Colonists: source prefab has no DynamicCharacterAvatar.");
                return;
            }
            SerializedObject so = new SerializedObject(avatar);
            SerializedProperty race = so.FindProperty("activeRace.name");
            if (race != null) race.stringValue = "Human Female 3.0";
            SerializedProperty load = so.FindProperty("loadFileOnStart");
            if (load != null) load.boolValue = false;
            SerializedProperty wardrobe = so.FindProperty("preloadWardrobeRecipes.recipes");
            if (wardrobe == null)
            {
                Debug.LogError("UMA Colonists: wardrobe serialization is not compatible with this UMA version.");
                return;
            }
            wardrobe.arraySize = recipes.Length;
            for (int i = 0; i < recipes.Length; i++)
            {
                SerializedProperty entry = wardrobe.GetArrayElementAtIndex(i);
                SerializedProperty name = entry.FindPropertyRelative("_recipeName");
                SerializedProperty enabled = entry.FindPropertyRelative("_enabledInDefaultWardrobe");
                SerializedProperty compatible = entry.FindPropertyRelative("_compatibleRaces");
                if (name != null) name.stringValue = recipes[i];
                if (enabled != null) enabled.boolValue = true;
                if (compatible != null)
                {
                    compatible.arraySize = 1;
                    compatible.GetArrayElementAtIndex(0).stringValue = "Human Female 3.0";
                }
            }
            // The repaired sample may contain a serialized recipe that overrides
            // the default wardrobe. Let the selected race and wardrobe build normally.
            SerializedProperty serializedRecipe = so.FindProperty("serializedRecipe");
            if (serializedRecipe != null) serializedRecipe.objectReferenceValue = null;
            SerializedProperty defaultController = so.FindProperty("raceAnimationControllers.defaultAnimationController");
            if (defaultController != null) defaultController.objectReferenceValue = controller;
            SerializedProperty legacyController = so.FindProperty("animationController");
            if (legacyController != null) legacyController.objectReferenceValue = controller;
            so.ApplyModifiedPropertiesWithoutUndo();

            Animator animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        }
        finally { Object.DestroyImmediate(instance); }

        GameObject colonist = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        foreach (MarsUmaPopulation population in Object.FindObjectsByType<MarsUmaPopulation>(FindObjectsSortMode.None))
        {
            Undo.RecordObject(population, "Assign clothed UMA colonist");
            population.CharacterPrefabs = new[] { colonist };
            EditorUtility.SetDirty(population);
            if (population.gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(population.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("UMA Colonists",
            "Created MarsUMAColonist with UMA 3.0 female clothing recipes and a Speed-driven idle/walk controller. " +
            "Assigned it to the scene population. Save the scene and enter Play Mode. " +
            "UMA's Global Library must still have the race and wardrobe assets registered.", "OK");
    }

    static AnimatorController CreateController()
    {
        AnimationClip idle = FindClip(Root + "Animation/Chal_Idle.controller");
        AnimationClip walk = FindClip(Root + "Animation/Chal_Walk.controller");
        if (idle == null || walk == null)
        {
            EditorUtility.DisplayDialog("UMA Colonists",
                "Could not find UMA's Chal_Idle and Chal_Walk animation clips. Check UMA 3 Animation assets.", "OK");
            return null;
        }
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        BlendTree tree = new BlendTree();
        tree.name = "Civilian Idle / Walk";
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        AssetDatabase.AddObjectToAsset(tree, controller);
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 1.6f);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = machine.AddState("Idle / Walk");
        state.motion = tree;
        machine.defaultState = state;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static AnimationClip FindClip(string controllerPath)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null) return null;
        foreach (AnimationClip clip in controller.animationClips)
            if (clip != null) return clip;
        return null;
    }
}
#endif
