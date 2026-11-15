#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Installs an opt-in day/night cycle and local dust-storm particle emitter.</summary>
public static class FarAwayHomeMarsWeatherInstaller
{
    const string RootName = "FAH Mars Day Night and Sandstorms";

    [MenuItem("Tools/Far Away Home/World/Add Mars Day Night and Sandstorms")]
    static void Install()
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Selection.activeGameObject = existing;
            EditorUtility.DisplayDialog("Mars weather",
                "Already installed. Select the existing weather root to change its settings.","OK");
            return;
        }
        GameObject terrain = GameObject.Find("FAH Mars Planetary Surroundings");
        if (terrain == null)
        {
            EditorUtility.DisplayDialog("Mars weather","Generate Mars planetary surroundings first.","OK");
            return;
        }
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root,"Install Mars day/night and sandstorms");
        root.transform.position = terrain.transform.position;
        MarsDayNightWeather weather = root.AddComponent<MarsDayNightWeather>();

        Light existingSun = RenderSettings.sun;
        if (existingSun == null)
        {
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional && light.enabled)
                { existingSun = light; break; }
            }
        }
        // Create a dedicated sun so the scene's previous lighting can be restored.
        GameObject sunObject = new GameObject("Mars Sun - directional light");
        sunObject.transform.SetParent(root.transform,false);
        Light sun = sunObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .65f;
        sun.intensity = 1f;
        sun.color = new Color(1f,.85f,.72f);
        weather.Sun = sun;
        // Disable existing directional light only while this root is active in Play Mode.
        // Existing light is not modified by the installer.
        weather.LegacySun = existingSun;

        GameObject dust = new GameObject("Local drifting dust particles");
        dust.transform.SetParent(root.transform,false);
        ParticleSystem particles = dust.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = true;
        main.startLifetime = 4f;
        main.startSpeed = 6f;
        main.startSize = new ParticleSystem.MinMaxCurve(.05f,.18f);
        main.startColor = new Color(.74f,.43f,.27f,.35f);
        main.maxParticles = 1400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(45f,12f,45f);
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(3f,8f);
        velocity.y = new ParticleSystem.MinMaxCurve(0f,0f);
        velocity.z = new ParticleSystem.MinMaxCurve(-1.5f,2f);
        var emission = particles.emission;
        emission.enabled = false;
        var renderer = dust.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        // Particle rendering relies on Unity's built-in default particle material.
        weather.DustParticles = particles;
        weather.PlayerCamera = Camera.main != null ? Camera.main.transform : null;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Mars weather",
            "Added a dedicated sun, adjustable day/night timing and intermittent local dust storms. " +
            "The starfield is preserved. Test in Play Mode; adjust Time Of Day or Force Storm For Testing. Save the scene.","OK");
    }
}
#endif
