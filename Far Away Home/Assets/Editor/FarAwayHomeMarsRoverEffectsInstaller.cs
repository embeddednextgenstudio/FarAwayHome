#if UNITY_EDITOR
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Repeat-safe setup for dust, cosmetic suspension and rover audio.</summary>
public static class FarAwayHomeMarsRoverEffectsInstaller
{
    const string RoverName = "FAH Mars Exploration Rover";
    const string DustRoot = "FAH Six Wheel Dust Effects";

    [MenuItem("Tools/Far Away Home/World/Add Rover Suspension Dust and Sounds")]
    static void Install()
    {
        GameObject roverObject = GameObject.Find(RoverName);
        if (roverObject == null)
        {
            EditorUtility.DisplayDialog("Rover Effects", "Create the Mars rover first.", "OK");
            return;
        }
        MarsTwoSeatRover rover = roverObject.GetComponent<MarsTwoSeatRover>();
        if (rover == null || rover.Wheels == null || rover.Wheels.Length == 0)
        {
            EditorUtility.DisplayDialog("Rover Effects", "The rover has no assigned wheels.", "OK");
            return;
        }
        MarsRoverEffects effects = roverObject.GetComponent<MarsRoverEffects>();
        if (effects == null) effects = Undo.AddComponent<MarsRoverEffects>(roverObject);
        Transform old = roverObject.transform.Find(DustRoot);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        GameObject root = new GameObject(DustRoot);
        Undo.RegisterCreatedObjectUndo(root, "Create rover dust");
        root.transform.SetParent(roverObject.transform, false);

        ParticleSystem[] systems = new ParticleSystem[rover.Wheels.Length];
        for (int i = 0; i < rover.Wheels.Length; i++)
        {
            Transform wheel = rover.Wheels[i];
            if (wheel == null) continue;
            GameObject go = new GameObject("Wheel dust " + (i + 1));
            Undo.RegisterCreatedObjectUndo(go, "Create wheel dust");
            // Parent to the rover, not the spinning wheel: the emitter stays
            // upright and behind the tire rather than spinning around its axle.
            go.transform.SetParent(root.transform, false);
            Vector3 local = roverObject.transform.InverseTransformPoint(wheel.position);
            go.transform.localPosition = local + new Vector3(0f, -.40f, -.40f);
            go.transform.localRotation = Quaternion.Euler(-30f, 180f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.55f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(.65f, 1.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.98f, .76f, .56f, 1f),
                new Color(.91f, .62f, .43f, 1f));
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -.03f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = .17f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve grow = new AnimationCurve(
                new Keyframe(0f, .55f), new Keyframe(.5f, 1.2f), new Keyframe(1f, 2.1f));
            size.size = new ParticleSystem.MinMaxCurve(1f, grow);
            var color = ps.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1f,.83f,.66f),0f),
                    new GradientColorKey(new Color(.84f,.55f,.39f),1f)
                },
                new[] {
                    new GradientAlphaKey(0f,0f),
                    new GradientAlphaKey(.16f,.95f),
                    new GradientAlphaKey(.65f,.7f),
                    new GradientAlphaKey(0f,1f)
                });
            color.color = new ParticleSystem.MinMaxGradient(fade);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = DustMaterial();
            renderer.sortingOrder = 5;
            systems[i] = ps;
        }
        Undo.RecordObject(effects, "Configure rover effects");
        effects.WheelDust = systems;
        EditorUtility.SetDirty(effects);
        EditorSceneManager.MarkSceneDirty(roverObject.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = roverObject;
        EditorUtility.DisplayDialog("Rover Effects",
            "Added visual suspension, six subtle dust emitters and procedural electric-motor/tire audio. " +
            "Optional Engine Loop and Tire Loop audio clips can be assigned to Mars Rover Effects. " +
            "Save the scene, then test in Play Mode.", "OK");
    }

    static Material DustMaterial()
    {
        const string folder = "Assets/FarAwayHomeGenerated";
        const string path = folder + "/Rover Mars Dust.mat";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets", "FarAwayHomeGenerated");

        // Soft radial alpha prevents opaque square particles.
        const string texturePath = folder + "/Rover Mars Dust Soft Circle.asset";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        bool newTexture = texture == null;
        if (newTexture)
            texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        {
            int width = texture.width;
            texture.name = "Rover Mars Dust Soft Circle";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[width * width];
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = (x + .5f - width * .5f) / (width * .5f);
                float dy = (y + .5f - width * .5f) / (width * .5f);
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance * distance), .8f);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            if (newTexture) AssetDatabase.CreateAsset(texture, texturePath);
            else EditorUtility.SetDirty(texture);
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            material = new Material(shader);
            material.name = "Rover Mars Dust";
            AssetDatabase.CreateAsset(material, path);
        }
        // URP Particles/Unlit uses SurfaceType = 1 for transparent and
        // BlendingMode = 0 for alpha. Force both on existing materials too.
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_SurfaceType")) material.SetFloat("_SurfaceType", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_BlendMode")) material.SetFloat("_BlendMode", 0f);
        if (material.HasProperty("_SrcBlend"))
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(material);
        return material;
    }

}
#endif
