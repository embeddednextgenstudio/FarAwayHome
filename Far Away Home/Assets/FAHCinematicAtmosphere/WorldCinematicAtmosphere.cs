using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class WorldCinematicAtmosphere : MonoBehaviour
    {
        public const string RootName = "FAH World Cinematic Atmosphere";
        const string PilotName = "FAH Cinematic Atmosphere - City Night";

        enum Look { Mars, City, Residential, Industrial, Club, Ship, Research, Arcade, Shooter }
        sealed class LightZone
        {
            public GameObject root;
            public Vector3 center;
            public float range;
        }

        static WorldCinematicAtmosphere activeWorld;
        static readonly Color NightFog = new Color(.105f, .145f, .23f);
        static readonly Color NightAmbient = new Color(.115f, .15f, .23f);
        readonly Dictionary<Look, VolumeProfile> profiles = new Dictionary<Look, VolumeProfile>();
        readonly List<LightZone> lightZones = new List<LightZone>();
        readonly List<Object> ownedAssets = new List<Object>();

        [SerializeField] bool editorPreview;
        public bool IsEditorPreview => editorPreview;
        GameObject previousPilot;
        Volume baseVolume;
        MarsDayNightWeather weather;
        Color oldNightFog, oldNightAmbient, oldDayFog, oldDayAmbient, oldNightKeyColor;
        float oldFogDensity, oldNightKeyIntensity;
        bool oldNightKeyShadows;
        Camera trackedCamera;
        UniversalAdditionalCameraData cameraData;
        bool originalPost, originalHdr, addedCameraData;
        LayerMask originalVolumeMask;
        Material lampHousing, lampLens;
        float nextRefresh;
        int zoneBudget;
        bool configured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            activeWorld = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InstallBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            RefreshScene(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene == SceneManager.GetActiveScene()) RefreshScene(scene);
        }

        static void OnActiveSceneChanged(Scene previous, Scene current) => RefreshScene(current);

        static void RefreshScene(Scene scene)
        {
            if (activeWorld != null && activeWorld.gameObject.scene == scene) return;
            if (activeWorld != null)
            {
                activeWorld.gameObject.SetActive(false);
                Destroy(activeWorld.gameObject);
                activeWorld = null;
            }
            activeWorld = Create(scene, false);
        }

        public static bool Supports(Scene scene)
        {
            switch (scene.path)
            {
                case "Assets/Main_Scene.unity":
                case "Assets/Arcade_Level.unity":
                case "Assets/Arcade_Mini_Game.unity":
                case "Assets/Arcade_Hal_Game_Scene1.unity":
                case "Assets/Space_Shooter_Arcade_Game.unity":
                case "Assets/FPS/Scenes/MainScene.unity":
                    return true;
                default: return false;
            }
        }

        public static WorldCinematicAtmosphere Create(Scene scene, bool preview)
        {
            if (!scene.IsValid() || !scene.isLoaded || !Supports(scene) ||
                !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)) return null;
            var roots = scene.GetRootGameObjects();
            foreach (var candidate in roots)
            {
                if (candidate.TryGetComponent<WorldCinematicAtmosphere>(out var existing) && existing.editorPreview == preview)
                    return existing;
            }

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var world = root.AddComponent<WorldCinematicAtmosphere>();
            world.editorPreview = preview;
            world.Configure(scene, roots);
            if (preview)
            {
                foreach (var child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            }
            return world;
        }

        void Configure(Scene scene, GameObject[] roots)
        {
            var pipelineName = GraphicsSettings.currentRenderPipeline.name;
            zoneBudget = pipelineName.EndsWith("Low") ? 1 : pipelineName.EndsWith("High") ||
                pipelineName.EndsWith("Ultra") ? 4 : 3;

            previousPilot = roots.FirstOrDefault(o => o.name == PilotName && o.activeSelf);

            bool mars = scene.path == "Assets/Main_Scene.unity";
            Look sceneLook = mars ? Look.Mars : scene.path == "Assets/Space_Shooter_Arcade_Game.unity"
                ? Look.Shooter : scene.path == "Assets/FPS/Scenes/MainScene.unity" ? Look.Research : Look.Arcade;
            baseVolume = AddVolume("Scene-wide color grade", Vector3.zero, Vector3.zero, sceneLook, 39f, .85f, 0);
            if (mars)
            {
                AddMarsDistricts(roots);
                if (!editorPreview)
                {
                    var weatherRoot = roots.FirstOrDefault(o => o.name == "FAH Mars Day Night and Sandstorms");
                    if (weatherRoot != null) weather = weatherRoot.GetComponent<MarsDayNightWeather>();
                    if (weather != null)
                    {
                        oldNightFog = weather.NightFog;
                        oldNightAmbient = weather.NightAmbient;
                        oldDayFog = weather.DayFog;
                        oldDayAmbient = weather.DayAmbient;
                        oldFogDensity = weather.ClearFogDensity;
                        oldNightKeyIntensity = weather.NightKeyIntensity;
                        oldNightKeyColor = weather.NightKeyColor;
                        oldNightKeyShadows = weather.NightKeyUsesShadows;
                    }
                }
            }
            configured = true;
            Activate();
        }

        void OnEnable()
        {
            if (configured) Activate();
        }

        void Activate()
        {
            if (previousPilot != null) previousPilot.SetActive(false);
            if (weather != null)
            {
                weather.NightFog = NightFog;
                weather.NightAmbient = NightAmbient;
                weather.NightKeyIntensity = .36f;
                weather.NightKeyUsesShadows = zoneBudget >= 4;
                weather.NightKeyColor = new Color(.57f,.73f,1f);
                weather.DayFog = Color.Lerp(oldDayFog, new Color(.43f,.49f,.59f), .27f);
                weather.DayAmbient = Color.Lerp(oldDayAmbient, new Color(.37f,.44f,.54f), .17f);
                weather.ClearFogDensity = Mathf.Max(oldFogDensity, .0018f);
            }
            if (editorPreview)
            {
                foreach (var zone in lightZones) zone.root.SetActive(true);
            }
            else RefreshCameraAndLights();
        }

        void AddMarsDistricts(GameObject[] roots)
        {
            var settlements = FindRoot(roots, "FAH WORLD EXPANSION - Prototype Settlements");
            if (settlements != null)
            {
                foreach (Transform settlement in settlements)
                {
                    string name = settlement.name;
                    bool industrial = name.StartsWith("HELIX") || name.StartsWith("REDSTONE");
                    Look look = industrial ? Look.Industrial : name.StartsWith("ECHO") ? Look.Research :
                        name.StartsWith("AURORA") ? Look.City : Look.Residential;
                    Vector3 size = name.StartsWith("HELIX") || name.StartsWith("AURORA")
                        ? new Vector3(120f, 35f, 110f) : new Vector3(75f, 26f, 75f);
                    AddDistrict(settlement, Vector3.up * 8f, size, look, 44f, .78f, 19f);
                    AddLightZone(name + " street lights", settlement.position, industrial, false);
                }
            }

            var downtown = FindRoot(roots, "City_Awat_Main_Level");
            AddDistrict(downtown, new Vector3(-4f,22f,-5f), new Vector3(124f,58f,87f), Look.City, 44f, .82f, 21f);
            if (downtown != null)
                AddLightZone("Awat downtown street lights", downtown.position + new Vector3(-19f,0,-22f), false, false);

            var home = FindRoot(roots, "FAH_ReadyMade_PlayerHome");
            AddDistrict(home, new Vector3(-7f,4f,0f), new Vector3(60f,23f,65f), Look.Residential, 45f, .78f, 16f);
            if (home != null)
                AddLightZone("Player home approach lights", home.position + Vector3.left * 15f, false, true);
            AddDistrict(FindRoot(roots, "FAH PLAYABLE HABITAT - Prototype"), Vector3.up * 6, new Vector3(50,22,49),
                Look.Residential, 45f, .74f, 13f);

            foreach (var hideout in roots.Where(o => o.name.StartsWith("Building_Hideout")))
                AddDistrict(hideout.transform, new Vector3(0,4,4), new Vector3(39,19,40), Look.Residential, 46f, .74f, 9f);

            AddDistrict(FindRoot(roots, "FAH_NeonDisco_Building"), Vector3.up * 4f, new Vector3(22f,10f,20f),
                Look.Club, 60f, .90f, 5f);
            AddDistrict(FindRoot(roots, "FAH Giant Spaceship - Generated"), new Vector3(36,4,36), new Vector3(115,14,115),
                Look.Ship, 55f, .82f, 7f);
            var station = FindRoot(roots, "FAH Mission 01 - Research Station");
            AddDistrict(station, new Vector3(0,3,24), new Vector3(23,10,72),
                Look.Research, 56f, .86f, 7f);
            AddDistrict(FindRoot(roots, "FAH Mars Oasis and Vegetation"), new Vector3(0,19,-4), new Vector3(192,95,228),
                Look.Residential, 43f, .57f, 24f);

            var roads = FindRoot(roots, "FAH_VerticalCity_Infrastructure");
            if (roads != null)
            {
                foreach (Transform road in roads)
                {
                    if (!road.name.StartsWith("Level ") || !road.name.Contains("Road") && !road.name.Contains("Street")) continue;
                    AddDistrict(road, Vector3.up * 4f, new Vector3(34,16,76), Look.City, 48f, .73f, 12f);
                    AddLightZone(road.name + " shoulder lights", road.position - Vector3.up * .10f, false, true);
                }
            }

            var texture = roots.SelectMany(o => o.GetComponentsInChildren<ReflectionProbe>(true))
                .Select(p => p.customBakedTexture as Cubemap).FirstOrDefault(t => t != null);
            if (texture == null) texture = RenderSettings.customReflectionTexture as Cubemap;
            if (texture != null)
            {
                AddProbe("Awat downtown reflection", downtown, new Vector3(-5,18,-5), new Vector3(95,43,65), texture);
                AddProbe("Vertical city road reflection", roads, new Vector3(8,8,104), new Vector3(72,22,180), texture);
            }
        }

        static Transform FindRoot(GameObject[] roots, string name) => roots.FirstOrDefault(o => o.name == name)?.transform;

        void AddDistrict(Transform anchor, Vector3 offset, Vector3 size, Look look, float priority, float weight, float blend)
        {
            if (anchor == null) return;
            AddVolume(anchor.name, anchor.position + offset, size, look, priority, weight, blend);
        }

        Volume AddVolume(string name, Vector3 center, Vector3 size, Look look, float priority, float weight, float blend)
        {
            var holder = Child(name, transform, center);
            bool global = size == Vector3.zero;
            if (!global)
            {
                var bounds = holder.AddComponent<BoxCollider>();
                bounds.size = size;
                bounds.isTrigger = true;
                bounds.excludeLayers = ~0;
            }
            var volume = holder.AddComponent<Volume>();
            volume.isGlobal = global;
            volume.priority = priority;
            volume.weight = weight;
            volume.blendDistance = blend;
            volume.sharedProfile = GetProfile(look);
            return volume;
        }

        VolumeProfile GetProfile(Look look)
        {
            if (profiles.TryGetValue(look, out var existing)) return existing;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = look + " atmosphere";
            profiles.Add(look, profile);
            ownedAssets.Add(profile);

            float exposure = .12f, temperature = -5f, saturation = -8f, lift = .019f, bloomStrength = .13f;
            switch (look)
            {
                case Look.Mars: exposure = .24f; temperature = -6f; lift = .031f; break;
                case Look.City: exposure = .30f; temperature = -8f; lift = .042f; break;
                case Look.Residential: exposure = .29f; temperature = 2f; lift = .036f; bloomStrength = .10f; break;
                case Look.Industrial: exposure = .16f; temperature = -4f; saturation = -13f; lift = .039f; break;
                case Look.Club: exposure = .04f; temperature = -2f; saturation = 1f; bloomStrength = .22f; break;
                case Look.Ship: exposure = .17f; temperature = -3f; lift = .026f; bloomStrength = .09f; break;
                case Look.Research: exposure = .16f; temperature = -4f; saturation = -10f; bloomStrength = .09f; break;
                case Look.Arcade: exposure = .06f; temperature = -2f; saturation = 0f; lift = .008f; bloomStrength = .08f; break;
                case Look.Shooter: exposure = 0f; temperature = 0f; saturation = 0f; lift = .005f; bloomStrength = .06f; break;
            }

            Add<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(exposure);
            color.saturation.Override(saturation);
            color.contrast.Override(1f);
            color.colorFilter.Override(Color.white);
            Add<WhiteBalance>(profile).temperature.Override(temperature);
            var levels = Add<LiftGammaGain>(profile);
            levels.lift.Override(new Vector4(1,1,1,lift));
            if (look == Look.Mars || look == Look.City || look == Look.Industrial || look == Look.Residential)
                levels.gamma.Override(new Vector4(1,1,1,.14f));
            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.49f);
            bloom.intensity.Override(bloomStrength);
            bloom.scatter.Override(.47f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(3);
            Add<Vignette>(profile).intensity.Override(.04f);
            Add<DepthOfField>(profile).mode.Override(DepthOfFieldMode.Off);
            Add<FilmGrain>(profile).intensity.Override(0f);
            Add<ChromaticAberration>(profile).intensity.Override(0f);
            return profile;
        }

        T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>(false);
            ownedAssets.Add(component);
            return component;
        }

        void AddLightZone(string name, Vector3 origin, bool industrial, bool streetLamps)
        {
            var zone = Child(name, transform, origin);
            var first = origin + new Vector3(-4.5f,0,-7f);
            var second = origin + new Vector3(4.5f,0,7f);
            Color cool = new Color(.64f,.81f,1f);
            Color accent = industrial ? new Color(.53f,.65f,1f) : new Color(.66f,.52f,.91f);
            if (streetLamps)
            {
                AddStreetLamp(zone.transform, first, cool);
                AddStreetLamp(zone.transform, second, accent);
            }
            else
            {
                AddSpot(zone.transform, first + Vector3.up * 6f, first + new Vector3(3,0,2), cool, 120f, 17f);
                AddSpot(zone.transform, second + Vector3.up * 5f, second + new Vector3(-2,0,-3), accent, 97f, 15f);
            }

            // Switch the light components as a group, while retaining the lamp meshes.
            var lights = Child("Local realtime lighting", zone.transform, origin);
            foreach (var spot in zone.GetComponentsInChildren<Light>())
                spot.transform.SetParent(lights.transform, true);
            lightZones.Add(new LightZone { root = lights, center = origin, range = streetLamps ? 39f : 46f });
        }

        void AddStreetLamp(Transform parent, Vector3 foot, Color color)
        {
            if (lampHousing == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null)
                {
                    lampHousing = MakeLampMaterial(shader, "District lamp housing", new Color(.16f,.22f,.29f), false);
                    lampLens = MakeLampMaterial(shader, "District lamp lens", new Color(.42f,.77f,.98f), true);
                }
            }
            if (lampHousing != null)
            {
                LampPart(parent, foot + Vector3.up * 2.1f, new Vector3(.13f,4.2f,.14f), lampHousing);
                LampPart(parent, foot + new Vector3(-.38f,4.19f,0), new Vector3(.89f,.17f,.25f), lampHousing);
                LampPart(parent, foot + new Vector3(-.69f,4.10f,0), new Vector3(.22f,.036f,.21f), lampLens);
            }
            AddSpot(parent, foot + new Vector3(-.68f,4.04f,0), foot + Vector3.left * 2.1f, color, 111f, 12f);
        }

        Material MakeLampMaterial(Shader shader, string label, Color color, bool emission)
        {
            var material = new Material(shader) { name = label };
            material.SetColor("_BaseColor", color);
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 1.65f);
            }
            ownedAssets.Add(material);
            return material;
        }

        void LampPart(Transform parent, Vector3 position, Vector3 dimensions, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = "Street lamp housing";
            part.transform.SetParent(parent, false);
            part.transform.position = position;
            part.transform.localScale = dimensions;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Release(collider);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void AddSpot(Transform parent, Vector3 source, Vector3 target, Color color, float intensity, float range)
        {
            var fixture = Child("Shielded architectural light", parent, source);
            fixture.transform.rotation = Quaternion.LookRotation(target - source);
            var light = fixture.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = range;
            light.spotAngle = 98f;
            light.innerSpotAngle = 65f;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        void AddProbe(string name, Transform anchor, Vector3 offset, Vector3 size, Cubemap texture)
        {
            if (anchor == null) return;
            var probe = Child(name, transform, anchor.position + offset).AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = texture;
            probe.intensity = .56f;
            probe.size = size;
            probe.blendDistance = 3f;
            probe.importance = 0;
        }

        static GameObject Child(string name, Transform parent, Vector3 position)
        {
            var result = new GameObject(name);
            result.transform.SetParent(parent, false);
            result.transform.position = position;
            return result;
        }

        void Update()
        {
            if (editorPreview || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .25f;
            RefreshCameraAndLights();

            if (weather != null)
            {
                float sunHeight = Mathf.Sin((weather.TimeOfDay - 6f) * 15f * Mathf.Deg2Rad);
                float daylight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.10f,.23f,sunHeight));
                baseVolume.weight = Mathf.Lerp(.92f, .56f, daylight);
            }
        }

        void RefreshCameraAndLights()
        {
            var main = Camera.main;
            if (main != null && main.gameObject.scene != gameObject.scene) main = null;
            if (main == null)
            {
                foreach (var camera in Camera.allCameras)
                {
                    if (camera.gameObject.scene != gameObject.scene || camera.cameraType != CameraType.Game ||
                        camera.targetTexture != null || camera.name.IndexOf("Weapon", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    if (main == null || camera.depth < main.depth) main = camera;
                }
            }
            if (main != trackedCamera)
            {
                RestoreCamera();
                if (main != null && !main.TryGetComponent<UniversalAdditionalCameraData>(out cameraData))
                {
                    cameraData = main.gameObject.AddComponent<UniversalAdditionalCameraData>();
                    addedCameraData = true;
                }
                if (cameraData != null && cameraData.renderType == CameraRenderType.Base)
                {
                    trackedCamera = main;
                    originalPost = cameraData.renderPostProcessing;
                    originalHdr = main.allowHDR;
                    originalVolumeMask = cameraData.volumeLayerMask;
                    cameraData.renderPostProcessing = true;
                    cameraData.volumeLayerMask = originalVolumeMask.value | 1;
                    main.allowHDR = true;
                }
            }

            if (lightZones.Count == 0) return;
            Vector3 position = main != null ? main.transform.position : new Vector3(100000,100000,100000);
            for (int z = 0; z < lightZones.Count; z++)
            {
                var zone = lightZones[z];
                float dist = (zone.center - position).sqrMagnitude;
                int nearer = 0;
                for (int i = 0; i < lightZones.Count && nearer < zoneBudget; i++)
                {
                    var other = lightZones[i];
                    float otherDist = (other.center - position).sqrMagnitude;
                    if (otherDist >= other.range * other.range) continue;
                    if (otherDist < dist || (otherDist == dist && i < z)) nearer++;
                }
                bool wanted = dist < zone.range * zone.range && nearer < zoneBudget;
                if (zone.root.activeSelf != wanted) zone.root.SetActive(wanted);
            }
        }

        void RestoreCamera()
        {
            if (trackedCamera != null)
            {
                trackedCamera.allowHDR = originalHdr;
                if (cameraData != null)
                {
                    cameraData.renderPostProcessing = originalPost;
                    cameraData.volumeLayerMask = originalVolumeMask;
                }
            }
            if (addedCameraData && cameraData != null) Release(cameraData);
            trackedCamera = null;
            cameraData = null;
            addedCameraData = false;
        }

        public void RemoveEditorPreview()
        {
            if (!editorPreview || Application.isPlaying) return;
            if (previousPilot != null && previousPilot.scene.isLoaded) previousPilot.SetActive(true);
            previousPilot = null;
            ReleaseAssets();
            DestroyImmediate(gameObject);
        }

        void OnDisable()
        {
            if (!configured) return;
            RestoreCamera();
            if (weather != null)
            {
                weather.NightFog = oldNightFog;
                weather.NightAmbient = oldNightAmbient;
                weather.DayFog = oldDayFog;
                weather.DayAmbient = oldDayAmbient;
                weather.ClearFogDensity = oldFogDensity;
                weather.NightKeyIntensity = oldNightKeyIntensity;
                weather.NightKeyColor = oldNightKeyColor;
                weather.NightKeyUsesShadows = oldNightKeyShadows;
            }
            if (previousPilot != null && previousPilot.scene.isLoaded) previousPilot.SetActive(true);
        }

        void OnDestroy() => ReleaseAssets();

        void ReleaseAssets()
        {
            foreach (var asset in ownedAssets) if (asset != null) Release(asset);
            ownedAssets.Clear();
        }

        static void Release(Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
