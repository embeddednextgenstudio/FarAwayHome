#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Non-destructive cinematic look installer for the existing URP Mars scene.
/// Creates a dedicated global volume; does not replace existing scene materials.
/// </summary>
public static class FarAwayHomeCinematicMarsInstaller
{
    const string RootName = "FAH Cinematic Mars Look";
    const string Folder = "Assets/FarAwayHomeGenerated/CinematicMars";
    const string ProfilePath = Folder + "/Mars Cinematic Volume.asset";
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

        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }
        Tonemapping tonemap = GetOrAdd<Tonemapping>(profile);
        tonemap.mode.Override(TonemappingMode.ACES);
        ColorAdjustments grading = GetOrAdd<ColorAdjustments>(profile);
        grading.postExposure.Override(-.12f);
        grading.contrast.Override(13f);
        grading.colorFilter.Override(new Color(1f, .965f, .93f));
        grading.saturation.Override(-13f);
        WhiteBalance balance = GetOrAdd<WhiteBalance>(profile);
        balance.temperature.Override(-4f);
        balance.tint.Override(-3f);
        Bloom bloom = GetOrAdd<Bloom>(profile);
        bloom.threshold.Override(1.3f);
        bloom.intensity.Override(.12f);
        bloom.scatter.Override(.58f);
        Vignette vignette = GetOrAdd<Vignette>(profile);
        vignette.intensity.Override(.14f);
        vignette.smoothness.Override(.38f);
        // Persist every override as a subasset, not just an in-memory object.
        foreach (VolumeComponent component in profile.components)
        {
            if (component == null) continue;
            if (!AssetDatabase.Contains(component))
                AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(component);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(ProfilePath, ImportAssetOptions.ForceUpdate);
        profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null || !profile.TryGet<Tonemapping>(out _) ||
            !profile.TryGet<ColorAdjustments>(out _) ||
            !profile.TryGet<WhiteBalance>(out _) ||
            !profile.TryGet<Bloom>(out _) ||
            !profile.TryGet<Vignette>(out _))
        {
            Debug.LogError("Cinematic Mars: volume overrides did not persist in " + ProfilePath);
            EditorUtility.DisplayDialog("Cinematic Mars",
                "Volume overrides failed to save. Check Console and asset permissions.", "OK");
            return;
        }

        GameObject root = GameObject.Find(RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Create Cinematic Mars volume");
        }
        Volume volume = root.GetComponent<Volume>();
        if (volume == null) volume = Undo.AddComponent<Volume>(root);
        Undo.RecordObject(volume, "Configure Cinematic Mars volume");
        volume.isGlobal = true;
        volume.priority = 30f;
        volume.weight = 1f;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(volume);
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Cinematic Mars",
            "Cinematic Mars installed. Save the scene and compare in Game view. " +
            "For URP post-processing, enable Post Processing on the active camera and renderer. " +
            "The day/night and sandstorm systems remain active. " +
            "Use Restore Previous Mars Visual Settings to undo.", "OK");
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

    static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component;
        if (!profile.TryGet(out component)) component = profile.Add<T>(true);
        component.active = true;
        if (!AssetDatabase.Contains(component))
            AssetDatabase.AddObjectToAsset(component, profile);
        return component;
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
