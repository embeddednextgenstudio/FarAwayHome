#if UNITY_EDITOR
using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEngine;

public static class FarAwayHomeDiverseUmaColonists
{
    const string Base = "Assets/FarAwayHomeGenerated/MarsUMAColonist.prefab";
    const string Wardrobe = "Assets/UMA/UMA3/Wearables/Wardrobe/";
    const string Hair = "Assets/UMA/UMA3/Wearables/HairAndBeards/";

    [MenuItem("Tools/Far Away Home/World/Generate Diverse UMA Colony")]
    static void Generate()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Base);
        if (source == null)
        {
            EditorUtility.DisplayDialog("UMA Colony", "First run Configure Clothed Animated UMA Colonists to create MarsUMAColonist.prefab.", "OK");
            return;
        }
        string[][] sets = {
            new[] {"colors_top_Recipe","colors_top_bottom_Recipe","shoe_low_white_Recipe","Hair_CurveUnder_Recipe"},
            new[] {"tshirt_turquoise_Recipe","tights_gray_Recipe","shoe_low_white_Recipe","Hair_CurveUnder_Recipe"},
            new[] {"male_tshirt_white_Recipe","male_sweatpants_black_Recipe","male_shoes_tall_Recipe","Hair_CurveUnder_Recipe"},
            new[] {"male_hoodie_blue_Recipe","male_sportpants_grey_Recipe","male_shoes_tall_Recipe","Hair_CurveUnder_Recipe"}
        };
        string[] races = {"Human Female 3.0","Human Female 3.0","Human Male 3.0","Human Male 3.0"};
        Color[] hair = {new Color(.9f,.72f,.28f),new Color(.07f,.055f,.045f),
                        new Color(.4f,.22f,.11f),new Color(.68f,.3f,.12f)};
        float[] sizes = {.95f,1.04f,1.09f,.98f};
        List<GameObject> results = new List<GameObject>();
        for (int i = 0; i < sets.Length; i++)
        {
            bool valid = true;
            foreach (string recipe in sets[i])
                if (AssetDatabase.LoadAssetAtPath<Object>((recipe.StartsWith("Hair_") ? Hair : Wardrobe) + recipe + ".asset") == null)
                { Debug.LogWarning("Missing UMA recipe: " + recipe); valid = false; }
            if (!valid) continue;
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                instance.name = "MarsUMAColonist_Variant_" + (i + 1).ToString("00");
                instance.transform.localScale = Vector3.one * sizes[i];
                MonoBehaviour avatar = null;
                foreach (MonoBehaviour behaviour in instance.GetComponents<MonoBehaviour>())
                    if (behaviour != null && behaviour.GetType().Name == "DynamicCharacterAvatar")
                    { avatar = behaviour; break; }
                if (avatar == null) { Debug.LogError("UMA avatar missing"); continue; }
                SerializedObject so = new SerializedObject(avatar);
                SerializedProperty race = so.FindProperty("activeRace.name");
                if (race != null) race.stringValue = races[i];
                SerializedProperty recipes = so.FindProperty("preloadWardrobeRecipes.recipes");
                if (recipes == null) { Debug.LogError("UMA wardrobe fields unavailable"); continue; }
                recipes.arraySize = sets[i].Length;
                for (int j = 0; j < sets[i].Length; j++)
                {
                    SerializedProperty entry = recipes.GetArrayElementAtIndex(j);
                    SerializedProperty name = entry.FindPropertyRelative("_recipeName");
                    SerializedProperty enabled = entry.FindPropertyRelative("_enabledInDefaultWardrobe");
                    SerializedProperty compatible = entry.FindPropertyRelative("_compatibleRaces");
                    if (name != null) name.stringValue = sets[i][j];
                    if (enabled != null) enabled.boolValue = true;
                    if (compatible != null)
                    {
                        compatible.arraySize = 1;
                        compatible.GetArrayElementAtIndex(0).stringValue = races[i];
                    }
                }
                SerializedProperty colors = so.FindProperty("characterColors._colors");
                if (colors != null)
                    for (int c = 0; c < colors.arraySize; c++)
                    {
                        SerializedProperty color = colors.GetArrayElementAtIndex(c);
                        SerializedProperty name = color.FindPropertyRelative("name");
                        if (name == null || name.stringValue != "Hair") continue;
                        SerializedProperty mask = color.FindPropertyRelative("channelMask");
                        if (mask != null && mask.isArray && mask.arraySize > 0)
                            mask.GetArrayElementAtIndex(0).colorValue = hair[i];
                        SerializedProperty baseColor = color.FindPropertyRelative("_color");
                        if (baseColor != null) baseColor.colorValue = hair[i];
                    }
                so.ApplyModifiedPropertiesWithoutUndo();
                var appearance = instance.GetComponent<FarAwayHome.Gameplay.MarsUmaAppearance>();
                if (appearance == null) appearance = instance.AddComponent<FarAwayHome.Gameplay.MarsUmaAppearance>();
                appearance.Seed = 701 + i * 271;
                appearance.HairColor = hair[i];
                string path = "Assets/FarAwayHomeGenerated/" + instance.name + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(instance, path);
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset != null) results.Add(asset);
            }
            finally { Object.DestroyImmediate(instance); }
        }
        if (results.Count == 0) { Debug.LogError("No UMA colonist variants created"); return; }
        foreach (MarsUmaPopulation population in Object.FindObjectsByType<MarsUmaPopulation>(FindObjectsSortMode.None))
        {
            Undo.RecordObject(population, "Assign diverse UMA colonists");
            population.CharacterPrefabs = results.ToArray();
            EditorUtility.SetDirty(population);
            if (population.gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(population.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("UMA Colony", "Created " + results.Count +
            " female/male variants with different outfits, hair colors and height scales. Save the scene and test in Play Mode.", "OK");
    }
}
#endif
