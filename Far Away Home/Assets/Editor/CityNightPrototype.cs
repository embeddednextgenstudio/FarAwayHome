using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    public static class CityNightPrototype
    {
        internal const string RootName = "FAH Cinematic Atmosphere - City Night";
        const string Folder = "Assets/FAHCinematicAtmosphere";
        internal const string Generated = Folder + "/Generated";

        internal static void Apply(AtmosphereSettings settings, Transform anchor)
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid())
                throw new InvalidOperationException("Switch to Edit Mode in the target scene.");
            Vector3 center;
            if (anchor == null)
            {
                var home = scene.GetRootGameObjects().SingleOrDefault(x => x.name == "FAH_ReadyMade_PlayerHome");
                if (home == null) throw new InvalidOperationException("Select a scene object to anchor the preview.");
                center = home.transform.position + new Vector3(-11f, 2.8f, 0f);
            }
            else
            {
                if (anchor.gameObject.scene != scene) throw new InvalidOperationException("Select an anchor in the active scene.");
                if (anchor.root.name == RootName) throw new InvalidOperationException("Choose an anchor outside the generated preview.");
                center = anchor.position + Vector3.up * 2.8f;
            }
            var shader = Shader.Find("Far Away Home/Local Atmosphere");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("The URP haze shader is unavailable.");
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Folder, "Generated");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply cinematic City Night preview");
            var old = scene.GetRootGameObjects().SingleOrDefault(o => o.name == RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(RootName);
            root.transform.position = center + settings.positionOffset;
            Undo.RegisterCreatedObjectUndo(root, "Add city night preview");

            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = settings.area;
            // Exclude Layers filters physics contacts while preserving the Volume's distance query.
            trigger.excludeLayers = ~0;
            root.layer = 0;
            var volume = root.AddComponent<Volume>();
            volume.isGlobal = false;
            volume.blendDistance = 7f;
            volume.priority = 40f;
            volume.sharedProfile = Profile(settings, scene.name);

            if (settings.haze && settings.quality != AtmosphereQuality.Low)
            {
                var atmosphere = GameObject.CreatePrimitive(PrimitiveType.Cube);
                atmosphere.name = "Blue-gray local distance haze";
                UnityEngine.Object.DestroyImmediate(atmosphere.GetComponent<Collider>());
                atmosphere.transform.SetParent(root.transform, false);
                atmosphere.transform.localPosition = new Vector3(-2f, 1f, 0f);
                atmosphere.transform.localScale = new Vector3(settings.area.x + 10f, 7f, settings.area.z + 6f);
                var hazeMaterial = GetMaterial(scene.name + " " + settings.preset + " Haze", shader, settings.hazeTint);
                Undo.RecordObject(hazeMaterial, "Configure local atmosphere");
                hazeMaterial.SetColor("_Tint", settings.hazeTint);
                hazeMaterial.SetFloat("_Density", settings.hazeDensity);
                hazeMaterial.SetFloat("_Opacity", .15f);
                EditorUtility.SetDirty(hazeMaterial);
                AssetDatabase.SaveAssetIfDirty(hazeMaterial);
                var renderer = atmosphere.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = hazeMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            if (settings.architecturalLighting)
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                var dark = GetMaterial("Lamp Housing", lit, new Color(.16f,.19f,.24f));
                var glow = GetMaterial(settings.preset + " Lamp Diffuser", lit, settings.lampTint);
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", settings.lampTint * 2.2f);
                EditorUtility.SetDirty(glow);
                AssetDatabase.SaveAssetIfDirty(glow);
                float spread = Mathf.Min(settings.area.z * .28f, 8.5f);
                Spot(root.transform, "Cool architectural fill", new Vector3(-6f,6.8f,-.8f),
                    new Vector3(2f,-1.8f,0f), settings.fillTint, settings.fillIntensity, 20f, 105f);
                if (settings.LightCount > 1) StreetLamp(root.transform, new Vector3(-4f,-2.8f,-spread), dark, glow, settings.lampTint);
                if (settings.LightCount > 2) StreetLamp(root.transform, new Vector3(-4f,-2.8f, spread), dark, glow, settings.lampTint);
                if (settings.LightCount > 3)
                    Spot(root.transform, "Violet entry accent", new Vector3(2.2f,2.8f,-7.7f),
                        new Vector3(4f,-.4f,-5f), settings.accentTint, 25f, 8f, 70f);
            }
            if (settings.reflections && settings.quality >= AtmosphereQuality.Medium)
                AddReflection(root.transform, settings.area);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
            Frame();
        }

        internal static void Frame()
        {
            var root = GameObject.Find(RootName);
            var view = SceneView.lastActiveSceneView;
            if (root == null || view == null) return;
            view.sceneLighting = true;
            view.sceneViewState.showImageEffects = true;
            view.drawGizmos = false;
            view.orthographic = false;
            Selection.activeObject = null;
            view.LookAtDirect(root.transform.position + new Vector3(3f,-.8f,0f),
                Quaternion.LookRotation(new Vector3(1f,-.08f,-.19f)), 9f);
            view.Repaint();
        }

        static VolumeProfile Profile(AtmosphereSettings settings, string sceneName)
        {
            string path = Generated + "/" + sceneName + " - " + settings.preset + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);
            var grade = Add<ColorAdjustments>(profile);
            grade.postExposure.Override(settings.exposure);
            grade.contrast.Override(settings.contrast);
            grade.saturation.Override(settings.saturation);
            grade.colorFilter.Override(Color.white);
            var white = Add<WhiteBalance>(profile);
            white.temperature.Override(settings.temperature);
            white.tint.Override(0f);
            var split = Add<ShadowsMidtonesHighlights>(profile);
            split.shadows.Override(new Vector4(.94f,.99f,1.045f,settings.shadowLift));
            split.midtones.Override(new Vector4(.99f,1f,1.02f,0f));
            split.highlights.Override(new Vector4(1.035f,1f,.96f,0f));
            Add<LiftGammaGain>(profile).lift.Override(new Vector4(1f,1f,1f,settings.shadowLift * .28f));
            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(settings.bloomThreshold);
            bloom.intensity.Override(settings.bloom);
            bloom.scatter.Override(.48f);
            bloom.highQualityFiltering.Override(settings.quality == AtmosphereQuality.Ultra);
            bloom.downscale.Override(settings.quality < AtmosphereQuality.High ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half);
            bloom.maxIterations.Override(settings.quality < AtmosphereQuality.High ? 3 : 4);
            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(settings.vignette);
            vignette.smoothness.Override(.41f);
            var dof = Add<DepthOfField>(profile);
            dof.mode.Override(DepthOfFieldMode.Off);
            Add<FilmGrain>(profile).intensity.Override(0f);
            Add<ChromaticAberration>(profile).intensity.Override(0f);
            foreach (var component in profile.components) EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            return profile;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing))
            {
                Undo.RecordObject(existing, "Adjust atmosphere profile");
                return existing;
            }
            var component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        static Material GetMaterial(string name, Shader shader, Color color)
        {
            string path = Generated + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Tint")) material.SetColor("_Tint", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void StreetLamp(Transform root, Vector3 foot, Material shell, Material diffuser, Color tint)
        {
            var lamp = new GameObject("Street lamp");
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = foot;
            LampPart(lamp.transform, "Post", new Vector3(0,2.1f,0), new Vector3(.14f,4.2f,.14f), shell);
            LampPart(lamp.transform, "Cantilever", new Vector3(-.37f,4.2f,0), new Vector3(.88f,.16f,.26f), shell);
            LampPart(lamp.transform, "Recessed cyan lens", new Vector3(-.71f,4.099f,0), new Vector3(.23f,.04f,.22f), diffuser);
            Spot(lamp.transform, "Street pool", new Vector3(-.70f,4.06f,0),
                new Vector3(-1f,0,0), tint, 112f, 12f, 105f);
        }

        static void LampPart(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Light Spot(Transform parent, string name, Vector3 position, Vector3 aim, Color color,
            float intensity, float range, float angle)
        {
            var fixture = new GameObject(name);
            fixture.transform.SetParent(parent, false);
            fixture.transform.localPosition = position;
            fixture.transform.localRotation = Quaternion.LookRotation(aim-position);
            var light = fixture.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .7f;
            light.shadows = LightShadows.None;
            return light;
        }

        static void AddReflection(Transform parent, Vector3 area)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/FAHGraphicsV4/CoolExteriorReflection.asset");
            if (texture == null) texture = RenderSettings.customReflectionTexture as Cubemap;
            if (texture == null) return;
            var probeObject = new GameObject("Local district reflection");
            probeObject.transform.SetParent(parent, false);
            var probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = texture;
            probe.size = area + new Vector3(2f, 0f, 2f);
            probe.blendDistance = 2f;
            probe.intensity = .72f;
            probe.importance = 0;
        }
    }
}
