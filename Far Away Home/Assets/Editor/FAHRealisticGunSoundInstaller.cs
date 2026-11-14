#if UNITY_EDITOR
using System;
using System.Linq;
using Unity.FPS.Game;
using UnityEditor;
using UnityEngine;

/// <summary>Assign imported Realistic_Gun_Sound_FX clips to generated FPS weapons without touching scenes.</summary>
public sealed class FAHRealisticGunSoundInstaller : EditorWindow
{
    static readonly string[] WeaponNames = {
        "AK74", "NeonHexaBlaster", "PulseRifle", "ViperSMG", "Thunderforge",
        "Railstorm", "OverdriveLMG", "NovaSidearm"
    };
    static readonly string[] Hints = {
        "ak", "minigun", "m4", "uzi", "shotgun", "sniper", "machinegun", "pistol"
    };
    const string WeaponFolder = "Assets/FPS/Prefabs/Weapons/";
    AudioClip[] chosen = new AudioClip[8];
    bool[] enabled = { true, true, true, true, true, true, true, true };
    string status = "Use Auto-Find to search the imported sound pack, then review each clip before applying.";

    [MenuItem("Tools/Far Away Home/Weapons/Assign Realistic Gun Sounds")]
    static void Open() => GetWindow<FAHRealisticGunSoundInstaller>("Gun Sounds");

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Assigns per-weapon ShootSfx on existing weapon prefabs. Does not change firing, visuals, projectiles, or scenes. You can manually choose any AudioClip if automatic matching is imperfect.", MessageType.Info);
        if (GUILayout.Button("Auto-Find Clips in Realistic_Gun_Sound_FX")) AutoFind();
        for (int i = 0; i < WeaponNames.Length; i++)
        {
            EditorGUILayout.BeginHorizontal();
            enabled[i] = EditorGUILayout.Toggle(enabled[i], GUILayout.Width(22));
            EditorGUILayout.LabelField(WeaponNames[i], GUILayout.Width(125));
            chosen[i] = (AudioClip)EditorGUILayout.ObjectField(chosen[i], typeof(AudioClip), false);
            EditorGUILayout.EndHorizontal();
        }
        if (GUILayout.Button("Apply Selected Sounds", GUILayout.Height(32))) Apply();
        EditorGUILayout.HelpBox(status, MessageType.None);
    }

    void AutoFind()
    {
        var clips = AssetDatabase.FindAssets("t:AudioClip")
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Where(path => path.IndexOf("Realistic_Gun_Sound_FX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           path.IndexOf("Realistic Gun Sound", StringComparison.OrdinalIgnoreCase) >= 0)
            .OrderBy(path => path).ToArray();
        if (clips.Length == 0)
        {
            status = "No audio clips found in a folder matching Realistic_Gun_Sound_FX. Import or push the audio pack, or drag AudioClip assets into the slots manually.";
            return;
        }
        for (int i = 0; i < chosen.Length; i++)
        {
            string hint = Hints[i];
            string path = clips.FirstOrDefault(p => p.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0);
            if (path == null)
            {
                string[] alternates = i == 1 ? new[] { "machine", "automatic", "rifle" } :
                    i == 4 ? new[] { "benelli", "pump" } :
                    i == 5 ? new[] { "m107", "50cal", "rifle" } :
                    i == 6 ? new[] { "m249", "lmg", "automatic" } :
                    i == 7 ? new[] { "handgun", "m1911", "1911" } :
                    new[] { "rifle", "gun" };
                path = clips.FirstOrDefault(p => alternates.Any(a => p.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0));
            }
            if (path != null) chosen[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        status = "Found " + clips.Length + " imported clips. Review the matches before applying; some sounds may require manual selection.";
    }

    void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            status = "Exit Play Mode first.";
            return;
        }
        int updated = 0;
        string skipped = "";
        for (int i = 0; i < WeaponNames.Length; i++)
        {
            if (!enabled[i]) continue;
            if (!chosen[i]) { skipped += WeaponNames[i] + " (no clip), "; continue; }
            string path = WeaponFolder + "Weapon_" + WeaponNames[i] + ".prefab";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(path))
            {
                skipped += WeaponNames[i] + " (prefab missing), ";
                continue;
            }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var weapon = root.GetComponent<WeaponController>();
                if (!weapon) { skipped += WeaponNames[i] + " (controller missing), "; continue; }
                weapon.ShootSfx = chosen[i];
                weapon.UseContinuousShootSound = false;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                updated++;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        status = "Updated " + updated + " weapon prefabs. Skipped: " + (skipped.Length > 0 ? skipped : "none") +
                 ". Test volume and sound timing in Play Mode.";
    }
}
#endif
