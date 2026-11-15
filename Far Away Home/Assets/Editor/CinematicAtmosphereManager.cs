using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    internal enum AtmospherePreset { CityNight, Residential, Industrial, NeonNightclub, DaylightDawn }
    internal enum AtmosphereQuality { Low, Medium, High, Ultra }

    [Serializable]
    internal sealed class AtmosphereSettings
    {
        public AtmospherePreset preset;
        public AtmosphereQuality quality = AtmosphereQuality.Medium;
        public Vector3 area = new Vector3(24f, 12f, 30f);
        public Vector3 positionOffset;
        public bool haze = true, architecturalLighting = true, reflections = true;
        public Color hazeTint = new Color(.29f,.41f,.59f);
        public Color fillTint = new Color(.68f,.80f,1f);
        public Color lampTint = new Color(.67f,.83f,.98f);
        public Color accentTint = new Color(.68f,.38f,1f);
        public float bloom = .14f, bloomThreshold = 1.46f, exposure = .34f, contrast = 1f, saturation = -13f;
        public float temperature = -5f, shadowLift = .085f, hazeDensity = .012f, fillIntensity = 128f, vignette = .04f;
        public int LightCount => quality == AtmosphereQuality.Low ? 2 : quality == AtmosphereQuality.Medium ? 3 : 4;

        public static AtmosphereSettings For(AtmospherePreset preset, AtmosphereQuality quality)
        {
            var s = new AtmosphereSettings { preset = preset, quality = quality };
            switch (preset)
            {
                case AtmospherePreset.Residential:
                    s.fillTint = new Color(.82f,.88f,1f);
                    s.lampTint = new Color(1f,.80f,.56f);
                    s.exposure = .38f; s.bloom = .11f; s.temperature = 2f; s.hazeDensity = .008f;
                    break;
                case AtmospherePreset.Industrial:
                    s.fillTint = new Color(.73f,.84f,.95f);
                    s.lampTint = new Color(1f,.80f,.58f);
                    s.exposure = .11f; s.contrast = 5f; s.hazeDensity = .021f; s.fillIntensity = 155f;
                    break;
                case AtmospherePreset.NeonNightclub:
                    s.fillTint = new Color(.44f,.59f,1f);
                    s.lampTint = new Color(.39f,.83f,1f);
                    s.accentTint = new Color(1f,.25f,.73f);
                    s.exposure = .05f; s.bloom = .22f; s.bloomThreshold = 1.38f; s.saturation = -3f;
                    s.hazeTint = new Color(.27f,.23f,.46f); s.hazeDensity = .018f;
                    s.architecturalLighting = false;
                    break;
                case AtmospherePreset.DaylightDawn:
                    s.fillTint = new Color(1f,.88f,.76f);
                    s.exposure = -.05f; s.saturation = -6f; s.temperature = 4f;
                    s.bloom = .08f; s.hazeDensity = .008f; s.fillIntensity = 50f;
                    break;
            }
            if (quality == AtmosphereQuality.Low) { s.bloom = 0f; s.haze = false; s.reflections = false; }
            return s;
        }
    }

    public sealed class CinematicAtmosphereManager : EditorWindow
    {
        [SerializeField] AtmosphereSettings settings = new AtmosphereSettings();
        [SerializeField] Transform anchor;
        Vector2 scroll;
        float renderScale = .85f, shadowDistance = 42f;
        int shadowResolution = 1024;
        bool ambientOcclusion = true;
        string status;

        [MenuItem("Tools/Far Away Home/World/Cinematic Atmosphere Manager")]
        static void Open() => GetWindow<CinematicAtmosphereManager>("Cinematic Atmosphere");

        [MenuItem("Tools/Far Away Home/World/Preview City Night")]
        public static void PreviewCityNight() =>
            CityNightPrototype.Apply(AtmosphereSettings.For(AtmospherePreset.CityNight, AtmosphereQuality.Medium), null);

        [MenuItem("Tools/Far Away Home/World/Create Standard Atmosphere Quality Assets")]
        static void CreateStandardQualityAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var generator = CreateInstance<CinematicAtmosphereManager>();
            try
            {
                foreach (AtmosphereQuality quality in Enum.GetValues(typeof(AtmosphereQuality)))
                {
                    generator.settings = AtmosphereSettings.For(AtmospherePreset.CityNight, quality);
                    generator.LoadPipelineDefaults(quality);
                    generator.CreatePipelineCopy();
                }
            }
            finally { DestroyImmediate(generator); }
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Local atmosphere preview", EditorStyles.boldLabel);
            var preset = (AtmospherePreset)EditorGUILayout.EnumPopup("Preset", settings.preset);
            var quality = (AtmosphereQuality)EditorGUILayout.EnumPopup("Quality", settings.quality);
            if (preset != settings.preset || quality != settings.quality)
            {
                var area = settings.area;
                var offset = settings.positionOffset;
                bool qualityChanged = settings.quality != quality;
                settings = AtmosphereSettings.For(preset, quality);
                settings.area = area;
                settings.positionOffset = offset;
                if (qualityChanged) LoadPipelineDefaults(quality);
            }

            anchor = (Transform)EditorGUILayout.ObjectField("Scene anchor", anchor, typeof(Transform), true);
            if (GUILayout.Button("Use selected scene object")) anchor = Selection.activeTransform;
            settings.positionOffset = EditorGUILayout.Vector3Field("World offset", settings.positionOffset);
            var size = EditorGUILayout.Vector3Field("Volume size (m)", settings.area);
            settings.area = new Vector3(Mathf.Max(10f,size.x), Mathf.Max(4f,size.y), Mathf.Max(12f,size.z));
            EditorGUILayout.HelpBox("With no anchor selected, the preview uses the player-home exterior. One managed local preview per scene. Unity scene saving is manual.", MessageType.Info);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Post-processing", EditorStyles.boldLabel);
            settings.exposure = EditorGUILayout.Slider("Exposure (EV)", settings.exposure, -2f, 2f);
            settings.contrast = EditorGUILayout.Slider("Contrast", settings.contrast, -20f, 20f);
            settings.saturation = EditorGUILayout.Slider("Saturation", settings.saturation, -35f, 25f);
            settings.temperature = EditorGUILayout.Slider("Temperature", settings.temperature, -40f, 40f);
            settings.shadowLift = EditorGUILayout.Slider("Shadow lift", settings.shadowLift, 0f, .16f);
            settings.bloom = EditorGUILayout.Slider("Bloom intensity", settings.bloom, 0f, .4f);
            settings.bloomThreshold = EditorGUILayout.Slider("Bloom threshold", settings.bloomThreshold, 1f, 2.5f);
            settings.vignette = EditorGUILayout.Slider("Vignette", settings.vignette, 0f, .18f);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Local lighting and atmosphere", EditorStyles.boldLabel);
            settings.architecturalLighting = EditorGUILayout.Toggle("Architectural lighting", settings.architecturalLighting);
            using (new EditorGUI.DisabledScope(!settings.architecturalLighting))
            {
                settings.fillTint = EditorGUILayout.ColorField("Ambient fill", settings.fillTint);
                settings.fillIntensity = EditorGUILayout.Slider("Fill intensity", settings.fillIntensity, 0f, 220f);
                settings.lampTint = EditorGUILayout.ColorField("Street light tint", settings.lampTint);
                if (settings.LightCount > 3) settings.accentTint = EditorGUILayout.ColorField("Accent tint", settings.accentTint);
                EditorGUILayout.LabelField("Local light limit", settings.LightCount.ToString());
            }
            using (new EditorGUI.DisabledScope(settings.quality == AtmosphereQuality.Low))
            {
                settings.haze = EditorGUILayout.Toggle("Local haze", settings.haze);
                settings.hazeTint = EditorGUILayout.ColorField("Haze tint", settings.hazeTint);
                settings.hazeDensity = EditorGUILayout.Slider("Haze density", settings.hazeDensity, 0f, .04f);
                settings.reflections = EditorGUILayout.Toggle("Local reflection probe", settings.reflections);
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Apply or replace local preview")) Run(() => CityNightPrototype.Apply(settings, anchor));
                if (GUILayout.Button("Frame preview")) CityNightPrototype.Frame();
                if (GUILayout.Button("Remove local preview")) Run(Remove);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Optional URP quality asset", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Creates a separate pipeline copy for manual assignment in Project Settings → Quality. The active pipeline and renderer are left intact.", MessageType.None);
            renderScale = EditorGUILayout.Slider("Render scale", renderScale, .5f, 1.25f);
            shadowDistance = EditorGUILayout.Slider("Shadow distance", shadowDistance, 0f, 130f);
            shadowResolution = EditorGUILayout.IntPopup("Main shadow resolution", shadowResolution,
                new[] { "512", "1024", "2048", "4096" }, new[] { 512, 1024, 2048, 4096 });
            ambientOcclusion = EditorGUILayout.Toggle("SSAO in cloned renderer", ambientOcclusion);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Create URP quality copy")) Run(CreatePipelineCopy);
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        void Run(Action action)
        {
            status = string.Empty;
            try { action(); }
            catch (Exception ex) { status = ex.Message; }
        }

        static void Remove()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var obj in scene.GetRootGameObjects())
            {
                if (obj.name != CityNightPrototype.RootName) continue;
                Undo.DestroyObjectImmediate(obj);
                EditorSceneManager.MarkSceneDirty(scene);
                return;
            }
        }

        void LoadPipelineDefaults(AtmosphereQuality quality)
        {
            var index = (int)quality;
            renderScale = new[] { .70f, .85f, 1f, 1f }[index];
            shadowDistance = new[] { 28f, 42f, 65f, 90f }[index];
            shadowResolution = new[] { 512, 1024, 2048, 4096 }[index];
            ambientOcclusion = quality != AtmosphereQuality.Low;
        }

        void CreatePipelineCopy()
        {
            var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (source == null) throw new InvalidOperationException("An active URP asset is required.");
            const string folder = CityNightPrototype.Generated;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/FAHCinematicAtmosphere", "Generated");
            var pipelinePath = AssetDatabase.GenerateUniqueAssetPath(folder + "/City Atmosphere URP " + settings.quality + ".asset");
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), pipelinePath))
                throw new InvalidOperationException("Unity could not copy the active pipeline asset.");

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_RenderScale").floatValue = renderScale;
            serialized.FindProperty("m_ShadowDistance").floatValue = shadowDistance;
            serialized.FindProperty("m_MainLightShadowmapResolution").intValue = shadowResolution;
            serialized.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = settings.LightCount;
            if (settings.haze && settings.quality != AtmosphereQuality.Low)
                serialized.FindProperty("m_RequireDepthTexture").boolValue = true;
            var renderers = serialized.FindProperty("m_RendererDataList");
            for (int i = 0; i < renderers.arraySize; i++)
            {
                var reference = renderers.GetArrayElementAtIndex(i);
                if (!(reference.objectReferenceValue is UniversalRendererData renderer)) continue;
                string rendererPath = AssetDatabase.GenerateUniqueAssetPath(folder + "/City Atmosphere Renderer " + settings.quality + ".asset");
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(renderer), rendererPath))
                    throw new InvalidOperationException("Unity could not copy a URP renderer.");
                var copy = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
                foreach (var feature in copy.rendererFeatures)
                {
                    if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion" ||
                        AssetDatabase.GetAssetPath(feature) != rendererPath) continue;
                    feature.SetActive(ambientOcclusion);
                    var data = new SerializedObject(feature);
                    var downsample = data.FindProperty("m_Settings.Downsample");
                    if (downsample != null) downsample.boolValue = (int)settings.quality < (int)AtmosphereQuality.High;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feature);
                }
                AssetDatabase.SaveAssetIfDirty(copy);
                reference.objectReferenceValue = copy;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(pipeline);
            EditorGUIUtility.PingObject(pipeline);
            status = "Created " + pipelinePath;
        }
    }
}
