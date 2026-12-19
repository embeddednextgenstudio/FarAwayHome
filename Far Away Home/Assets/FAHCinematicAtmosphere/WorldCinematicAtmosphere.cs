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

        sealed class LightZone
        {
            public GameObject root;
            public Vector3 center;
            public float range;
        }

        static WorldCinematicAtmosphere activeWorld;
        static readonly Color NightFog = new Color(.085f, .11f, .15f);
        static readonly Color NightAmbient = new Color(.10f, .125f, .17f);
        readonly List<LightZone> lightZones = new List<LightZone>();
        readonly List<(Renderer renderer,int slot,float dry,Color dryColor)> roadSurfaces = new();
        readonly List<(Renderer renderer,int slot,Material source,Material replacement)> roadReplacements = new();
        readonly Dictionary<Material,Material> litRoadCopies = new();
        readonly List<GameObject> districtHaze = new();
        MaterialPropertyBlock roadProperties;
        FAHRegionalPrecipitation precipitation;
        float roadWetness;
        UniversalAdditionalCameraData hazeCamera;
        CameraOverrideOption previousHazeDepth;
        readonly List<Object> ownedAssets = new List<Object>();

        [SerializeField] bool editorPreview;
        public bool IsEditorPreview => editorPreview;
        GameObject previousPilot;
        MarsDayNightWeather weather;
        Color oldNightFog, oldNightAmbient, oldDayFog, oldDayAmbient, oldNightKeyColor;
        float oldFogDensity, oldNightKeyIntensity;
        bool oldNightKeyShadows;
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
            roadProperties = new MaterialPropertyBlock();
            var pipelineName = GraphicsSettings.currentRenderPipeline.name;
            zoneBudget = pipelineName.EndsWith("Low") ? 1 : pipelineName.EndsWith("High") ||
                pipelineName.EndsWith("Ultra") ? 4 : 3;

            previousPilot = roots.FirstOrDefault(o => o.name == PilotName && o.activeSelf);

            bool mars = scene.path == "Assets/Main_Scene.unity";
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
                weather.NightKeyIntensity = .27f;
                weather.NightKeyUsesShadows = zoneBudget >= 4;
                weather.NightKeyColor = new Color(.65f,.73f,.90f);
                weather.DayFog = Color.Lerp(oldDayFog, new Color(.62f,.49f,.36f), .50f);
                weather.DayAmbient = Color.Lerp(oldDayAmbient, new Color(.31f,.34f,.37f), .34f);
                weather.ClearFogDensity = Mathf.Max(oldFogDensity, .00135f);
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
                    AddLightZone(name + " street lights", settlement.position, industrial, false);
                }
            }

            var downtown = FindRoot(roots, "City_Awat_Main_Level");
            if (downtown != null)
                AddLightZone("Awat downtown street lights", downtown.position + new Vector3(-19f,0,-22f), false, false);

            var home = FindRoot(roots, "FAH_ReadyMade_PlayerHome");
            if (home != null)
                AddLightZone("Player home approach lights", home.position + Vector3.left * 15f, false, true);



            var roads = FindRoot(roots, "FAH_VerticalCity_Infrastructure");
            if (roads != null)
            {
                foreach (Transform road in roads)
                {
                    if (!road.name.StartsWith("Level ") || !road.name.Contains("Road") && !road.name.Contains("Street")) continue;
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
            var meridian = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Glass Meridian World Sector");
            AddProbe("Glass Meridian street reflections", meridian, new Vector3(0,12,0), new Vector3(190,38,190), texture);
            AddProbe("Helix downtown street reflections", downtown, new Vector3(0,10,0), new Vector3(110,32,110), texture);
            AddHeightHaze(meridian, new Vector3(230,30,230));
            AddHeightHaze(downtown, new Vector3(140,24,140));
            foreach (var renderer in roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!renderer || renderer.bounds.size.y > 4f) continue;
                var materials = renderer.sharedMaterials;
                for (int i=0;i<materials.Length;i++)
                {
                    var material = materials[i];
                    if (!material || !material.name.Contains("Asphalt",System.StringComparison.OrdinalIgnoreCase) &&
                        !material.name.Contains("CompositeRoad",System.StringComparison.OrdinalIgnoreCase)) continue;
                    // The stylized road shader exposes a highlight slider but does not sample
                    // reflection probes. Use a PBR surface for streets that receive wetness.
                    if(material.shader.name!="Universal Render Pipeline/Lit" || !material.HasProperty("_Smoothness"))
                    {
                        if(editorPreview)continue;
                        if(!litRoadCopies.TryGetValue(material,out var lit))
                        {
                            var shader=Shader.Find("Universal Render Pipeline/Lit");
                            if(!shader)continue;
                            lit=new Material(shader){name=material.name+" (wet road)"};
                            if(material.HasProperty("_BaseMap"))
                            {
                                lit.SetTexture("_BaseMap",material.GetTexture("_BaseMap"));
                                lit.SetTextureScale("_BaseMap",material.GetTextureScale("_BaseMap"));
                                lit.SetTextureOffset("_BaseMap",material.GetTextureOffset("_BaseMap"));
                            }
                            if(material.HasProperty("_BaseColor"))lit.SetColor("_BaseColor",material.GetColor("_BaseColor"));
                            if(material.HasProperty("_BumpMap") && material.GetTexture("_BumpMap"))
                            {
                                lit.SetTexture("_BumpMap",material.GetTexture("_BumpMap"));
                                lit.SetFloat("_BumpScale",.65f);lit.EnableKeyword("_NORMALMAP");
                            }
                            lit.SetFloat("_Metallic",.08f);
                            lit.SetFloat("_Smoothness",.28f);
                            litRoadCopies.Add(material,lit);ownedAssets.Add(lit);
                        }
                        roadReplacements.Add((renderer,i,material,lit));
                        materials[i]=lit;renderer.sharedMaterials=materials;material=lit;
                    }
                    roadSurfaces.Add((renderer,i,Mathf.Min(.4f,material.GetFloat("_Smoothness")),material.GetColor("_BaseColor")));
                    if(!editorPreview)renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                }
            }
        }

        void AddHeightHaze(Transform district,Vector3 size)
        {
            if (!district) return;
            var shader = Shader.Find("Far Away Home/Local Atmosphere");
            if (!shader || !shader.isSupported) return;
            var haze = GameObject.CreatePrimitive(PrimitiveType.Cube);
            haze.name = "Low altitude district haze";
            haze.transform.SetParent(transform,false);
            haze.transform.position = district.position + Vector3.up*size.y*.4f;
            haze.transform.localScale = size;
            var collider = haze.GetComponent<Collider>(); collider.enabled=false; Release(collider);
            var material = new Material(shader) { name = "District height fog" };
            material.SetColor("_Tint",new Color(.44f,.42f,.39f));
            material.SetFloat("_Density",.008f);
            material.SetFloat("_Opacity",.12f);
            material.SetFloat("_ClearRadius",12f);
            ownedAssets.Add(material);
            var renderer = haze.GetComponent<Renderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            districtHaze.Add(haze);
        }

        static Transform FindRoot(GameObject[] roots, string name) => roots.FirstOrDefault(o => o.name == name)?.transform;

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
                material.SetColor("_EmissionColor", color * 3f);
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
            probe.mode = texture ? ReflectionProbeMode.Custom : ReflectionProbeMode.Realtime;
            if (texture) probe.customBakedTexture = texture;
            else { probe.refreshMode = ReflectionProbeRefreshMode.OnAwake; probe.resolution = 128; }
            probe.boxProjection = true;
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
        }

        void RefreshCameraAndLights()
        {
            var main = Camera.main;
            // The campaign player camera survives scene transfers in DontDestroyOnLoad.
            // It is still the correct weather camera while this world is the active scene.
            bool activeWorldScene=SceneManager.GetActiveScene()==gameObject.scene;
            if (main != null && main.gameObject.scene != gameObject.scene && !activeWorldScene) main = null;
            if (main == null)
            {
                foreach (var camera in Camera.allCameras)
                {
                    if (camera.gameObject.scene != gameObject.scene && !activeWorldScene || camera.cameraType != CameraType.Game ||
                        camera.targetTexture != null || camera.name.IndexOf("Weapon", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    if (main == null || camera.depth < main.depth) main = camera;
                }
            }
            Vector3 position = main != null ? main.transform.position : new Vector3(100000,100000,100000);
            foreach (var haze in districtHaze)
                if (haze) haze.SetActive((haze.transform.position-position).sqrMagnitude < 220f*220f);
            var data=main && districtHaze.Any(h=>h && h.activeSelf)?main.GetUniversalAdditionalCameraData():null;
            if(data!=hazeCamera)
            {
                RestoreHazeDepth();
                if(data){hazeCamera=data;previousHazeDepth=data.requiresDepthOption;data.requiresDepthTexture=true;}
            }
            if (!precipitation) precipitation=FindAnyObjectByType<FAHRegionalPrecipitation>();
            roadWetness=precipitation?precipitation.SurfaceWetness:0f;
            float snow=precipitation?precipitation.SurfaceSnow:0f;
            foreach (var road in roadSurfaces)
            {
                if (!road.renderer || (road.renderer.bounds.ClosestPoint(position)-position).sqrMagnitude>130f*130f) continue;
                road.renderer.GetPropertyBlock(roadProperties,road.slot);
                roadProperties.SetFloat("_Smoothness",Mathf.Lerp(Mathf.Lerp(road.dry,.86f,roadWetness),.25f,snow));
                Color wetColor=Color.Lerp(road.dryColor,road.dryColor*.65f,roadWetness);
                wetColor=Color.Lerp(wetColor,new Color(.86f,.91f,.94f,road.dryColor.a),snow*.58f);
                wetColor.a=road.dryColor.a;roadProperties.SetColor("_BaseColor",wetColor);
                road.renderer.SetPropertyBlock(roadProperties,road.slot);
            }
            if (lightZones.Count == 0) return;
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
            RestoreHazeDepth();
            foreach(var road in roadSurfaces)
            {
                if(!road.renderer)continue;
                road.renderer.GetPropertyBlock(roadProperties,road.slot);
                roadProperties.SetFloat("_Smoothness",road.dry);
                roadProperties.SetColor("_BaseColor",road.dryColor);
                road.renderer.SetPropertyBlock(roadProperties,road.slot);
            }
            foreach(var road in roadReplacements)
            {
                if(!road.renderer)continue;
                var materials=road.renderer.sharedMaterials;
                if(road.slot>=materials.Length || materials[road.slot]!=road.replacement)continue;
                materials[road.slot]=road.source;road.renderer.sharedMaterials=materials;
            }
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

        void RestoreHazeDepth()
        {
            if(hazeCamera)hazeCamera.requiresDepthOption=previousHazeDepth;
            hazeCamera=null;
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
