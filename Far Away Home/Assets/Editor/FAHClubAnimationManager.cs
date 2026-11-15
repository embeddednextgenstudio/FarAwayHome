using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FAHClubAnimationManager : EditorWindow
{
    const string Menu = "Tools/Far Away Home/NPCs/";
    const string Source = "Assets/Animations Database";
    const string Generated = "Assets/FarAwayHomeGenerated/ClubDancePools";
    static readonly string[] Names = { "Hip Hop Dancing", "Rumba Dancing", "Arms Hip Hop Dance" };

    FAHUMADanceAnimatorKeeper selected;
    Vector2 scroll;
    string inventory;

    [MenuItem(Menu + "Animation Manager")]
    static void Open() => GetWindow<FAHClubAnimationManager>("Animation Manager");

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Nightclub Dance Pools", EditorStyles.boldLabel);
        if (GUILayout.Button("Scan animation database")) inventory = Audit();
        if (!string.IsNullOrEmpty(inventory)) EditorGUILayout.TextArea(inventory);

        selected = (FAHUMADanceAnimatorKeeper)EditorGUILayout.ObjectField(
            "Nightclub dancer", selected, typeof(FAHUMADanceAnimatorKeeper), true);
        if (GUILayout.Button("Use selected dancer") && Selection.activeGameObject)
            selected = Selection.activeGameObject.GetComponentInParent<FAHUMADanceAnimatorKeeper>();
        if (selected)
        {
            var dancer = new SerializedObject(selected);
            dancer.Update();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode ||
                !IsClubDancer(selected)))
            {
                EditorGUILayout.PropertyField(dancer.FindProperty("DanceProfile"));
                EditorGUILayout.PropertyField(dancer.FindProperty("VariationSeed"));
                dancer.ApplyModifiedProperties();
            }
            if (selected.DanceProfile)
            {
                var pool = new SerializedObject(selected.DanceProfile);
                pool.Update();
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    foreach (var name in new[] { "Dances", "RelaxedIdle", "DanceSeconds", "IdleSeconds",
                        "Speed", "PauseChance", "RepeatCooldown", "FadeSeconds" })
                        EditorGUILayout.PropertyField(pool.FindProperty(name), true);
                    pool.ApplyModifiedProperties();
                }
                foreach (var e in selected.DanceProfile.Dances)
                    if (!FAHClubDanceProfile.IsCompatible(e.Clip))
                        EditorGUILayout.HelpBox($"Needs a Humanoid clip: {(e.Clip ? e.Clip.name : "empty entry")}", MessageType.Warning);
            }
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("Playing", selected.CurrentPooledClip ? selected.CurrentPooledClip.name : "Original controller");
                EditorGUILayout.LabelField("Transitions", selected.PoolTransitions.ToString());
                Repaint();
            }
        }
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("Apply three-dancer pilot")) ApplyPilot();
        EditorGUILayout.EndScrollView();
    }

    static bool IsClubDancer(FAHUMADanceAnimatorKeeper dancer)
    {
        if (EditorUtility.IsPersistent(dancer)) return false;
        for (var parent = dancer.transform.parent; parent; parent = parent.parent)
            if (parent.name == "FAH_NeonDisco_Building") return true;
        return false;
    }

    [MenuItem(Menu + "Apply Three-Dancer Pilot")]
    public static void ApplyPilot()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Main_Scene.unity") throw new InvalidOperationException("Open Main_Scene in Edit Mode.");
        var club = scene.GetRootGameObjects().SingleOrDefault(o => o.name == "FAH_NeonDisco_Building");
        if (!club) throw new InvalidOperationException("Nightclub root is missing.");
        var dancers = club.GetComponentsInChildren<FAHUMADanceAnimatorKeeper>()
            .Where(d => d.DanceController)
            .OrderBy(d => d.name, StringComparer.Ordinal).Take(3).ToArray();
        if (dancers.Length < 3) throw new InvalidOperationException("Three configured nightclub dancers are required.");

        EnsureFolder("Assets", "FarAwayHomeGenerated");
        EnsureFolder("Assets/FarAwayHomeGenerated", "ClubDancePools");
        var clips = Names.Select(ImportHumanoidCopy).ToArray();
        var idle = AssetDatabase.LoadAllAssetsAtPath("Assets/FreeTestCharacterAsuna/FBX/Animations/001Idle.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => c.name == "Idle1" && FAHClubDanceProfile.IsCompatible(c));
        var profiles = new[]
        {
            Profile("Energetic", clips, idle, new[] { 6f, 1f, 2.3f }, new Vector2(12,21), new Vector2(.98f,1.06f), .10f),
            Profile("Relaxed", clips, idle, new[] { 1f, 6f, 1.5f }, new Vector2(16,29), new Vector2(.93f,1.01f), .24f),
            Profile("Expressive", clips, idle, new[] { 2f, 1.5f, 6f }, new Vector2(14,25), new Vector2(.96f,1.05f), .14f)
        };

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Apply nightclub dance pilot");
        for (int i = 0; i < dancers.Length; i++)
        {
            Undo.RecordObject(dancers[i], "Configure dance pool");
            dancers[i].DanceProfile = profiles[i];
            // Stable per-dancer seeds make the first three weighted selections easy to reproduce.
            dancers[i].VariationSeed = new[] { 101, 201, 301 }[i];
            PrefabUtility.RecordPrefabInstancePropertyModifications(dancers[i]);
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = dancers[0].gameObject;
        Debug.Log($"Nightclub dance pilot configured on {string.Join(", ", dancers.Select(d => d.name))}. Save the scene manually after review.");
    }

    static FAHClubDanceProfile Profile(string name, AnimationClip[] clips, AnimationClip idle,
        float[] weights, Vector2 duration, Vector2 speed, float pause)
    {
        string path = Generated + "/" + name + ".asset";
        var profile = AssetDatabase.LoadAssetAtPath<FAHClubDanceProfile>(path);
        if (profile) return profile;
        profile = CreateInstance<FAHClubDanceProfile>();
        profile.name = name;
        profile.Dances = clips.Select((clip, i) => new FAHClubDanceProfile.Entry { Clip = clip, Weight = weights[i] }).ToArray();
        profile.RelaxedIdle = idle;
        profile.DanceSeconds = duration;
        profile.Speed = speed;
        profile.PauseChance = pause;
        AssetDatabase.CreateAsset(profile, path);
        AssetDatabase.SaveAssetIfDirty(profile);
        return profile;
    }

    static AnimationClip ImportHumanoidCopy(string name)
    {
        string destination = Generated + "/" + name + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(destination);
        if (FAHClubDanceProfile.IsCompatible(existing)) return existing;
        string original = Source + "/" + name + ".fbx";
        if (!File.Exists(original)) throw new FileNotFoundException("Add the original local dance FBX.", original);

        string scratch = AssetDatabase.GenerateUniqueAssetPath(Generated + "/Temporary Retarget.fbx");
        try
        {
            File.Copy(original, scratch);
            AssetDatabase.ImportAsset(scratch, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(scratch) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Couldn't import " + original);
            var takes = importer.defaultClipAnimations;
            if (takes.Length == 0) throw new InvalidOperationException("No animation take in " + original);
            foreach (var take in takes)
            {
                take.loopTime = true;
                take.loopPose = true;
                take.lockRootRotation = true;
                take.lockRootHeightY = true;
                take.lockRootPositionXZ = true;
            }
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.clipAnimations = takes;
            importer.SaveAndReimport();

            var motion = AssetDatabase.LoadAllAssetsAtPath(scratch).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal) &&
                    FAHClubDanceProfile.IsCompatible(c));
            if (!motion)
                throw new InvalidOperationException($"{name} could not be retargeted to a Humanoid. Check its avatar mapping.");
            var copy = Instantiate(motion);
            copy.name = name;
            copy.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(copy, destination);
            AssetDatabase.SaveAssetIfDirty(copy);
            return copy;
        }
        finally
        {
            AssetDatabase.DeleteAsset(scratch);
        }
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    public static string Audit()
    {
        if (!AssetDatabase.IsValidFolder(Source)) return "Animations Database is missing.";
        var rows = new List<string> { "Category\tAsset\tClip\tSeconds\tRig\tLoop\tRoot motion" };
        foreach (var path in AssetDatabase.GetAllAssetPaths().Where(p =>
            p.StartsWith(Source + "/", StringComparison.Ordinal) &&
            (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
            if (clips.Length == 0) rows.Add($"{Category(name)}\t{name}\tMissing");
            foreach (var clip in clips)
                rows.Add($"{Category(name)}\t{name}\t{clip.name}\t{clip.length:F2}\t{(clip.isHumanMotion ? "Humanoid" : clip.legacy ? "Legacy" : "Generic")}\t{clip.isLooping}\t{clip.hasMotionCurves || clip.hasRootCurves}");
        }
        return string.Join("\n", rows);
    }

    static string Category(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("danc")) return "Dance";
        if (n.Contains("walk") || n.Contains("run") || n.Contains("sprint") || n.Contains("turn")) return "Locomotion";
        if (n.Contains("pose") || n.Contains("sitting") || n.Contains("laying")) return "Posture";
        if (n.Contains("talk") || n.Contains("question") || n.Contains("gesture") || n.Contains("excited")) return "Social";
        if (n.Contains("rifle") || n.Contains("death") || n.Contains("kick") || n.Contains("cover") || n.Contains("punch")) return "Combat";
        return "Other action";
    }
}
