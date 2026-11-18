#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Non-destructive cinematic look installer for the existing URP Mars scene.
/// Adjusts weather lighting and fog while preserving existing scene materials.
/// </summary>
public static class FarAwayHomeCinematicMarsInstaller
{
    const string RootName = "FAH Cinematic Mars Look";
    const string Folder = "Assets/FarAwayHomeGenerated/CinematicMars";
    const string BackupPath = Folder + "/Scene Lighting Backup.asset";

    [MenuItem("Tools/Far Away Home/World/Apply Cinematic Mars Visual Upgrade")]
    static void Apply()
    {
        if (GraphicsSettings.currentRenderPipeline == null)
        {
            EditorUtility.DisplayDialog("Cinematic Mars",
                "This tool requires URP. No changes were made. Check your active render pipeline.", "OK");
            return;
        }
        if (Shader.Find("Universal Render Pipeline/Lit") == null)
        {
            EditorUtility.DisplayDialog("Cinematic Mars",
                "URP Lit shader was not found. No changes were made.", "OK");
            return;
        }
        EnsureFolder();
        MarsDayNightWeather weather = Object.FindFirstObjectByType<MarsDayNightWeather>();
        MarsAtmosphereController atmosphere = Object.FindFirstObjectByType<MarsAtmosphereController>();
        if (weather == null)
        {
            EditorUtility.DisplayDialog("Cinematic Mars",
                "MarsDayNightWeather was not found. Run the Mars day/night installer first.", "OK");
            return;
        }
        // Snapshot original values once, not on subsequent apply calls.
        CinematicMarsBackup backup = AssetDatabase.LoadAssetAtPath<CinematicMarsBackup>(BackupPath);
        if (backup == null)
        {
            backup = ScriptableObject.CreateInstance<CinematicMarsBackup>();
            backup.WeatherJson = EditorJsonUtility.ToJson(weather);
            backup.AtmosphereJson = atmosphere != null ? EditorJsonUtility.ToJson(atmosphere) : "";
            backup.Sun = weather.Sun;
            backup.SunShadowMode = weather.Sun != null ? weather.Sun.shadows : LightShadows.None;
            backup.SunShadowStrength = weather.Sun != null ? weather.Sun.shadowStrength : 1f;
            backup.SunShadowBias = weather.Sun != null ? weather.Sun.shadowBias : .05f;
            AssetDatabase.CreateAsset(backup, BackupPath);
        }

        Undo.RecordObject(weather, "Cinematic Mars lighting");
        weather.MaxSunIntensity = 1.15f;
        weather.NoonSunColor = new Color(1f, .89f, .79f);
        weather.SunsetSunColor = new Color(1f, .55f, .34f);
        weather.DayAmbient = new Color(.24f, .245f, .26f);
        weather.NightAmbient = new Color(.018f, .025f, .045f);
        weather.DayFog = new Color(.50f, .36f, .30f);
        weather.NightFog = new Color(.055f, .07f, .105f);
        weather.StormFog = new Color(.45f, .30f, .23f);
        weather.ClearFogDensity = .00085f;
        EditorUtility.SetDirty(weather);
        if (atmosphere != null)
        {
            Undo.RecordObject(atmosphere, "Disable competing distance haze");
            atmosphere.EnableDistanceHaze = false;
            EditorUtility.SetDirty(atmosphere);
        }
        if (weather.Sun != null)
        {
            Undo.RecordObject(weather.Sun, "Cinematic Mars sun");
            weather.Sun.shadows = LightShadows.Soft;
            weather.Sun.shadowStrength = .78f;
            weather.Sun.shadowBias = .045f;
            EditorUtility.SetDirty(weather.Sun);
        }

        EditorSceneManager.MarkSceneDirty(weather.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Cinematic Mars", "Mars lighting updated. Save the scene and compare in Game view.", "OK");
    }

    [MenuItem("Tools/Far Away Home/World/Restore Previous Mars Visual Settings")]
    static void Restore()
    {
        CinematicMarsBackup backup = AssetDatabase.LoadAssetAtPath<CinematicMarsBackup>(BackupPath);
        if (backup == null)
        {
            EditorUtility.DisplayDialog("Cinematic Mars", "No saved visual-settings backup exists.", "OK");
            return;
        }
        MarsDayNightWeather weather = Object.FindFirstObjectByType<MarsDayNightWeather>();
        MarsAtmosphereController atmosphere = Object.FindFirstObjectByType<MarsAtmosphereController>();
        if (weather != null && !string.IsNullOrEmpty(backup.WeatherJson))
        {
            Undo.RecordObject(weather, "Restore Mars weather");
            EditorJsonUtility.FromJsonOverwrite(backup.WeatherJson, weather);
            EditorUtility.SetDirty(weather);
        }
        if (atmosphere != null && !string.IsNullOrEmpty(backup.AtmosphereJson))
        {
            Undo.RecordObject(atmosphere, "Restore Mars atmosphere");
            EditorJsonUtility.FromJsonOverwrite(backup.AtmosphereJson, atmosphere);
            EditorUtility.SetDirty(atmosphere);
        }
        if (backup.Sun != null)
        {
            Undo.RecordObject(backup.Sun, "Restore Mars sunlight");
            backup.Sun.shadows = backup.SunShadowMode;
            backup.Sun.shadowStrength = backup.SunShadowStrength;
            backup.Sun.shadowBias = backup.SunShadowBias;
            EditorUtility.SetDirty(backup.Sun);
        }
        GameObject root = GameObject.Find(RootName);
        if (root != null) Undo.DestroyObjectImmediate(root);
        if (weather != null) EditorSceneManager.MarkSceneDirty(weather.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Cinematic Mars",
            "Original weather and atmosphere settings restored; cinematic volume removed. Save the scene.", "OK");
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/FarAwayHomeGenerated"))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/FarAwayHomeGenerated", "CinematicMars");
    }
}

public sealed class CinematicMarsBackup : ScriptableObject
{
    [TextArea(3, 20)] public string WeatherJson;
    [TextArea(3, 20)] public string AtmosphereJson;
    public Light Sun;
    public LightShadows SunShadowMode;
    public float SunShadowStrength;
    public float SunShadowBias;
}
#endif
