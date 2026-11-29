#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Opt-in brighter daylight and precipitation setup for existing Mars weather.</summary>
public static class FAHDaylightWeatherUpgradeInstaller
{
    [MenuItem("Tools/Far Away Home/World/Upgrade Daylight and Weather")]
    static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Stop Play Mode","Stop Play Mode before applying weather settings.","OK");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "Main_Scene")
        {
            EditorUtility.DisplayDialog("Main_Scene required","Open Main_Scene and make it active.","OK");
            return;
        }
        MarsDayNightWeather weather = Object.FindFirstObjectByType<MarsDayNightWeather>();
        if (!weather)
        {
            EditorUtility.DisplayDialog("Existing weather required",
                "First install the existing Mars day/night system using Tools > Far Away Home > World > Add Mars Day Night and Sandstorms.","OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Upgrade daylight and weather?",
            "Brightens the existing day/night controller, preserving its sun and sandstorm system. " +
            "Adds optional camera-local rain, snow and lightning effects. " +
            "Rain/snow are disabled from automatic selection by default for a Mars-inspired setting. " +
            "Changes are Undoable. Continue?", "Upgrade", "Cancel")) return;

        Undo.RecordObject(weather,"Brighten Mars daytime");
        weather.MaxSunIntensity = 1.6f;
        weather.DayAmbient = new Color(.48f,.43f,.40f);
        weather.ClearFogDensity = .0008f;
        weather.FullDaySeconds = 2400f;
        weather.TimeOfDay = 10f;
        EditorUtility.SetDirty(weather);

        FAHRegionalPrecipitation controller = Object.FindFirstObjectByType<FAHRegionalPrecipitation>();
        if (!controller)
        {
            GameObject root = new GameObject("FAH Dynamic Precipitation - Optional");
            Undo.RegisterCreatedObjectUndo(root,"Create precipitation effects");
            controller = Undo.AddComponent<FAHRegionalPrecipitation>(root);
            controller.AllowRain = false;
            controller.AllowSnow = false;
            controller.AllowThunderstorms = false;
            controller.AutomaticWeather = false;
            controller.Mode = FAHRegionalPrecipitation.WeatherMode.Clear;
            controller.FollowTarget = Camera.main ? Camera.main.transform : weather.PlayerCamera;
            controller.RainParticles = CreatePrecipitation(root.transform,"Rain - local",false);
            controller.SnowParticles = CreatePrecipitation(root.transform,"Snow - local",true);
            var lightObject = new GameObject("Lightning flash - local");
            Undo.RegisterCreatedObjectUndo(lightObject,"Create lightning flash");
            lightObject.transform.SetParent(root.transform,false);
            var flash = lightObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.range = 85f;
            flash.color = new Color(.72f,.82f,1f);
            flash.shadows = LightShadows.None;
            flash.enabled = false;
            controller.LightningLight = flash;
        }
        RepairMaterial(controller.RainParticles);
        RepairMaterial(controller.SnowParticles);
        Selection.activeGameObject = controller.gameObject;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog("Daylight and weather ready",
            "Daylight settings upgraded. The existing day/night cycle and dust storms remain in control. " +
            "Select FAH Dynamic Precipitation - Optional and set Mode to Rain, Snow or Thunderstorm " +
            "with Automatic Weather OFF to preview in Play Mode. " +
            "For automated regional precipitation, enable Automatic Weather and the desired Allow options. " +
            "Save Main_Scene after inspecting the result.","OK");
    }

    [MenuItem("Tools/Far Away Home/World/Repair Weather Materials")]
    static void RepairWeather()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("Stop Play Mode before repairing weather.");return;}
        foreach(var controller in Object.FindObjectsByType<FAHRegionalPrecipitation>(FindObjectsSortMode.None))
        {
            RepairMaterial(controller.RainParticles);
            RepairMaterial(controller.SnowParticles);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        }
        AssetDatabase.SaveAssets();
    }
    static void RepairMaterial(ParticleSystem particles)
    {
        if(!particles)return;
        var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if(!shader){Debug.LogError("Weather: URP particle shader unavailable.");return;}
        const string path="Assets/FAH_WeatherParticles.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}
        mat.shader=shader;
        mat.SetFloat("_Surface",1);
        mat.SetFloat("_Blend",0);
        mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite",0);
        mat.SetColor("_BaseColor",Color.white);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType","Transparent");
        mat.renderQueue=3000;
        EditorUtility.SetDirty(mat);
        var renderer=particles.GetComponent<ParticleSystemRenderer>();
        Undo.RecordObject(renderer,"Repair weather material");
        renderer.sharedMaterial=mat;
        EditorUtility.SetDirty(renderer);
    }

    static ParticleSystem CreatePrecipitation(Transform parent,string name,bool snow)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go,"Create precipitation particles");
        go.transform.SetParent(parent,false);
        var particles = go.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = snow ? 5f : 1.5f;
        main.startSpeed = snow ? 1.5f : 19f;
        main.startSize = snow ? new ParticleSystem.MinMaxCurve(.05f,.13f) :
            new ParticleSystem.MinMaxCurve(.018f,.04f);
        main.startColor = snow ? new Color(.87f,.92f,1f,.72f) :
            new Color(.65f,.78f,1f,.48f);
        main.maxParticles = snow ? 900 : 1500;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(30f,1f,30f);
        var emission = particles.emission;
        emission.enabled = false;
        emission.rateOverTime = 0f;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = snow ? -2f : -19f;
        velocity.x = snow ? .6f : 1.8f;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = snow ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
        if (!snow) { renderer.lengthScale = 2.5f; renderer.velocityScale = .15f; }
        return particles;
    }
}
#endif
