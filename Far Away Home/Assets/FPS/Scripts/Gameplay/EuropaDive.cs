using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class EuropaDive : MonoBehaviour
    {
        public const string SiteId = "europa-research";
        Scene returnScene;
        List<GameObject> pausedWorld;
        System.Action depart;

        const string Models = "EuropaModels/";
        const string GuideKey = "FAH.Europa.FieldGuide.v1";
        static readonly Vector3 Station = new(0, -8, 0);
        static readonly Vector3 Reef = new(-25, -24, 80);
        static readonly Vector3 Vents = new(30, -54, 185);
        static readonly string[] Species = { "Ribbon fish", "Vent crawler", "Glassback leviathan", "Banded reef fish" };
        static readonly string[] Habitat = { "Lantern reef", "Thermal field", "Deep passage", "Lantern reef" };
        static readonly string[] Notes =
        {
            "A solitary ribbon fish that darts away when a vessel gets close.",
            "A bottom dweller that retreats from the lights into the vent rocks.",
            "A broad-winged giant that follows a circuit between the reef and the thermal field.",
            "A striped reef fish that patrols close to the lantern fronds."
        };

        sealed class Animal
        {
            internal Transform Body;
            internal Vector3 Home;
            internal float Phase;
            internal int Species;
        }

        readonly List<Animal> animals = new();
        readonly List<(PlayableGraph graph, AnimationClipPlayable clip, float length, float phase)> modelLoops = new();
        readonly Dictionary<string, Material> importedMaterials = new();
        Transform orbitPlanet;
        ParticleSystem marineSnow;
        readonly List<(Transform root, Quaternion rest, float phase)> reefFronds = new();
        static readonly Color ShallowWater = new(.050f, .18f, .22f);
        static readonly Color DeepWater = new(.019f, .069f, .106f);
        float arrivalStarted;
        TextAsset modelCredits;
        bool creditsOpen;
        readonly List<Object> owned = new();
        Transform sub;
        Camera view;
        AudioSource expeditionMusic, propulsionAudio;
        AudioLowPassFilter propulsionFilter;
        Transform searchlights;
        Shader diveSurfaceShader;
        readonly Transform[] lightSockets = new Transform[2];
        readonly Vector4[] lampPositions = new Vector4[2];
        readonly Vector4[] lampDirections = new Vector4[2];
        static readonly int LampPosition = Shader.PropertyToID("_EuropaLampPosition");
        static readonly int LampDirection = Shader.PropertyToID("_EuropaLampDirection");
        static readonly int LampEnabled = Shader.PropertyToID("_EuropaLampEnabled");
        readonly List<ParticleSystem> thrusterWake = new(4);
        float yaw, pitch, speed, sonarUntil, noticeUntil, scanProgress;
        int scanned, scanning = -1;
        string notice;
        bool guideOpen, missionMenu, returning;
        Vector3 velocity;
        GUIStyle panel, textStyle, hint;
        static readonly Color Ink = new(.48f, .92f, .98f);

        public static void Launch()
        {
            Scene source = SceneManager.GetActiveScene();
            var sea = SceneManager.CreateScene("Europa Ocean");
            SceneManager.SetActiveScene(sea);
            new GameObject("Europa expedition").AddComponent<EuropaDive>();
            SceneManager.UnloadSceneAsync(source);
        }

        public static void LaunchFromOrbit(Scene source, System.Action onDeparture)
        {
            var sea = SceneManager.CreateScene("Europa Ocean");
            SceneManager.SetActiveScene(sea);
            var expedition = new GameObject("Europa expedition").AddComponent<EuropaDive>();
            expedition.returnScene = source;
            expedition.depart = onDeparture;
            expedition.pausedWorld = new List<GameObject>();
            foreach (var root in source.GetRootGameObjects())
            {
                if (!root.activeSelf) continue;
                expedition.pausedWorld.Add(root);
                root.SetActive(false);
            }
        }

        void LeaveDive()
        {
            if (returning) return;
            returning = true;
            CaptureCursor(false);
            if (!returnScene.IsValid() || !returnScene.isLoaded)
            {
                SceneManager.LoadScene("IntroMenu");
                return;
            }

            var sea = gameObject.scene;
            var world = pausedWorld;
            var resume = depart;
            SceneManager.SetActiveScene(returnScene);
            var unloading = SceneManager.UnloadSceneAsync(sea);
            unloading.completed += _ =>
            {
                foreach (var root in world)
                    if (root) root.SetActive(true);
                resume?.Invoke();
            };
        }

        void Start()
        {
            Time.timeScale = 1f;
            diveSurfaceShader = Resources.Load<Shader>("EuropaDiveSurface");
            Shader.SetGlobalFloat(LampEnabled, 0f);
            scanned = PlayerPrefs.GetInt(GuideKey);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ShallowWater;
            RenderSettings.fogDensity = .013f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.32f, .44f, .49f);

            var iceLight = new GameObject("Light through the ice").AddComponent<Light>();
            iceLight.transform.SetParent(transform, false);
            iceLight.transform.rotation = Quaternion.Euler(64f, -23f, 0);
            iceLight.type = LightType.Directional;
            iceLight.color = new Color(.45f, .76f, .89f);
            iceLight.intensity = .88f;
            iceLight.shadows = LightShadows.None;

            BuildFloor();
            var station = Paint(new Color(.32f, .46f, .51f));
            var signal = Paint(new Color(.12f, .73f, .76f), 1.5f);
            Shape("Research station", PrimitiveType.Cylinder, transform, Station + new Vector3(0, 0, -12), new(16, 5, 16), station, solid: true);
            Shape("Docking ring marker", PrimitiveType.Cube, transform, Station + new Vector3(0, -3, 0), new(7, .4f, 9), signal);
            Lamp("Station beacon", Station + Vector3.up * 3f, Ink, 20f, 5f);

            var random = new System.Random(81247);
            var stone = Paint(new Color(.15f, .24f, .25f));
            var kelp = Paint(new Color(.13f, .52f, .39f));
            var blooms = Paint(new Color(.12f, .65f, .58f), .85f);
            var heat = Paint(new Color(1f, .43f, .18f), 1.1f);

            BuildLanternReef(random, kelp, blooms);
            for (int i = 0; i < 34; i++)
            {
                float x = Range(random, -75, 76), z = Range(random, 19, 240);
                float size = Range(random, 1.5f, 7f);
                var rock = Shape("Basalt outcrop", PrimitiveType.Sphere, transform, new(x, Floor(x, z) - .45f, z),
                    new(size, size * .72f, size * 1.35f), stone, solid: true);
                rock.localRotation = Quaternion.Euler(Range(random, -25, 25), Range(random, 0, 360), 0);
            }
            BuildIceCanopy();
            for (int i = 0; i < 7; i++)
            {
                float x = Vents.x + Range(random, -17, 17), z = Vents.z + Range(random, -13, 17);
                float y = Floor(x, z);
                float size = Range(random, 3f, 7f);
                Shape("Thermal chimney", PrimitiveType.Cylinder, transform, new(x, y + size * .5f, z), new(2.7f, size * .5f, 2.7f), stone, solid: true);
                Shape("Hot vent opening", PrimitiveType.Sphere, transform, new(x, y + size, z), new(1.7f, .3f, 1.7f), heat);
                if (i < 3)
                {
                    Lamp("Vent glow", new(x, y + size + 1f, z), new Color(1f, .40f, .19f), 12f, 2.4f);
                    VentBubbles(new Vector3(x, y + size, z), heat);
                }
            }

            var ribbon = Paint(new Color(.12f, .68f, .88f), .5f);
            var shell = Paint(new Color(.83f, .47f, .26f), .18f);
            var glassback = Paint(new Color(.30f, .53f, .71f));
            MakeAnimal(0, Reef + new Vector3(-13f, 4f, -10f), .4f, ribbon);
            MakeAnimal(0, Reef + new Vector3(13f, 2f, 6f), 2.45f, ribbon);
            MakeAnimal(0, Reef + new Vector3(-6f, -4f, 23f), 4.7f, ribbon);
            MakeAnimal(0, Reef + new Vector3(27f, -5f, 43f), 6.15f, ribbon);
            for (int i = 0; i < 5; i++)
            {
                Vector3 home = Vents + new Vector3(Range(random, -14, 14), 0, Range(random, -10, 10));
                home.y = Floor(home.x, home.z) + 1f;
                MakeAnimal(1, home, i * 1.7f, shell);
            }
            MakeAnimal(2, new(5f, -38f, 142f), 1.7f, glassback);
            var banded = Paint(new Color(.36f, .52f, .47f));
            MakeAnimal(3, Reef + new Vector3(-27f, -3f, 3f), 1.15f, banded);
            MakeAnimal(3, Reef + new Vector3(3f, -5f, -17f), 3.3f, banded);
            MakeAnimal(3, Reef + new Vector3(20f, -6f, 17f), 5.85f, banded);

            sub = new GameObject("Oriole research submarine").transform;
            sub.SetParent(transform, false);
            sub.position = Station;
            if (!FitImportedModel(sub, "Submarine", 5.85f, 90f, null, 0f))
            {
                var hull = Paint(new Color(.91f, .72f, .33f));
                Shape("Pressure hull", PrimitiveType.Sphere, sub, Vector3.zero, new(2.4f, 1.7f, 5.3f), hull);
                Shape("Forward observation window", PrimitiveType.Sphere, sub, new(0, .18f, 1.9f), new(1.7f, .95f, 1.5f), station);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Shape("Thruster pod", PrimitiveType.Capsule, sub, new(sign * 1.21f, -.3f, -.55f), new(.43f, 1.15f, .43f), station)
                        .localRotation = Quaternion.Euler(90, 0, 0);
                    Shape("Navigation light", PrimitiveType.Sphere, sub, new(sign * 1.05f, .06f, 1.72f), Vector3.one * .23f, signal);
                }
            }
            ConfigureSubmarineEffects();

            view = new GameObject("Submarine camera").AddComponent<Camera>();
            view.transform.SetParent(transform, false);
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = RenderSettings.fogColor;
            view.farClipPlane = 290f;
            view.fieldOfView = 65f;
            view.transform.SetPositionAndRotation(Station + new Vector3(0, 2.7f, -8f), Quaternion.identity);
            view.gameObject.AddComponent<AudioListener>();
            view.tag = "MainCamera";
            BuildMarineSnow();
            StartAmbience();
            StartSubmarineAudio();
            CaptureCursor(true);
            Notice("Follow the reef beacon and scan marine life.");
            modelCredits = Resources.Load<TextAsset>(Models + "Credits");
            if (depart == null) BeginArrival();
        }

        void ConfigureSubmarineEffects()
        {
            searchlights = new GameObject("Twin submersible searchlights").transform;
            searchlights.SetParent(sub, false);
            var lens = Paint(new Color(.54f, .89f, 1f), 1.65f);
            var nozzle = Paint(new Color(.15f, .58f, .96f), 1.35f);
            var beamMaterial = EffectMaterial(new Color(.27f, .78f, 1f, .095f), true);
            var cloudMaterial = EffectMaterial(new Color(.24f, .67f, 1f, .58f), false);
            var bubbleMaterial = EffectMaterial(new Color(.62f, .89f, 1f, .9f), false);
            Mesh beam = beamMaterial ? MakeSearchBeam() : null;

            foreach (float side in new[] { -1f, 1f })
            {
                var socket = new GameObject("Forward lamp").transform;
                socket.SetParent(searchlights, false);
                lightSockets[side < 0f ? 0 : 1] = socket;
                socket.localPosition = new Vector3(side * .70f, -.21f, 2.67f);
                socket.localRotation = Quaternion.Euler(9f, side * 4f, 0f);
                Shape("Glowing headlight lens", PrimitiveType.Sphere, socket, Vector3.zero,
                    new Vector3(.35f, .28f, .19f), lens);

                var lamp = socket.gameObject.AddComponent<Light>();
                lamp.type = LightType.Spot;
                lamp.color = new Color(.62f, .86f, 1f);
                lamp.range = 57f;
                lamp.spotAngle = 51f;
                lamp.innerSpotAngle = 31f;
                lamp.intensity = 4.2f;
                lamp.shadows = LightShadows.None;

                if (beam)
                {
                    var haze = new GameObject("Visible headlight shaft");
                    haze.transform.SetParent(socket, false);
                    haze.AddComponent<MeshFilter>().sharedMesh = beam;
                    var renderer = haze.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = beamMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                Vector3 exhaust = new(side * .61f, -.24f, -2.72f);
                Shape("Thruster glow", PrimitiveType.Sphere, sub, exhaust, new Vector3(.34f, .30f, .24f), nozzle);
                if (cloudMaterial) MakeThrusterWake(exhaust, cloudMaterial, false);
                if (bubbleMaterial) MakeThrusterWake(exhaust, bubbleMaterial, true);
            }
        }

        Material EffectMaterial(Color tint, bool beam)
        {
            var shader = Resources.Load<Shader>("EuropaSubmarineGlow");
            if (!shader) return null;
            var material = new Material(shader);
            material.SetColor("_Tint", tint);
            material.SetFloat("_BeamMode", beam ? 1f : 0f);
            owned.Add(material);
            return material;
        }

        Mesh MakeSearchBeam()
        {
            const int planes = 5, segments = 8;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int plane = 0; plane < planes; plane++)
            {
                float angle = plane * Mathf.PI / planes;
                var across = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                for (int step = 0; step <= segments; step++)
                {
                    float t = step / (float)segments;
                    Vector3 middle = Vector3.forward * Mathf.Lerp(.11f, 31f, t);
                    Vector3 edge = across * Mathf.Lerp(.14f, 7.3f, t);
                    int v = vertices.Count;
                    vertices.Add(middle - edge);
                    vertices.Add(middle + edge);
                    uv.Add(new Vector2(0, t));
                    uv.Add(new Vector2(1, t));
                    colors.Add(Color.white);
                    colors.Add(Color.white);
                    if (step < segments)
                        triangles.AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
                }
            }

            var mesh = new Mesh { name = "Submarine light shafts" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            owned.Add(mesh);
            return mesh;
        }

        void MakeThrusterWake(Vector3 position, Material material, bool bubbles)
        {
            var emitter = new GameObject(bubbles ? "Propeller bubbles" : "Blue-white propeller wake");
            emitter.transform.SetParent(sub, false);
            emitter.transform.localPosition = position;
            emitter.transform.localRotation = Quaternion.Euler(-5f, 180f, 0f);
            var particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.maxParticles = bubbles ? 64 : 110;
            main.startLifetime = bubbles ? new ParticleSystem.MinMaxCurve(.65f, 1.65f) : new ParticleSystem.MinMaxCurve(.8f, 2.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, bubbles ? 6.1f : 9f);
            main.startSize = bubbles ? new ParticleSystem.MinMaxCurve(.11f, .20f) : new ParticleSystem.MinMaxCurve(.44f, .92f);
            main.gravityModifier = -.045f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = bubbles ? 18f : 8f;
            shape.radius = .12f;
            var emission = particles.emission;
            emission.rateOverTime = 0f;

            var color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(.72f, .32f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .72f, 1f, bubbles ? 1.45f : 3.2f));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = bubbles ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.7f;
            renderer.velocityScale = .06f;
            thrusterWake.Add(particles);
            particles.Play();
        }

        void SetWakeThrottle(float throttle)
        {
            for (int i = 0; i < thrusterWake.Count; i++)
            {
                var emission = thrusterWake[i].emission;
                float density = thrusterWake[i].main.maxParticles > 64 ? 36f : 19f;
                emission.rateOverTime = Mathf.Clamp01(throttle) * density;
            }
        }

        static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());

        static float Floor(float x, float z) => -15f - Mathf.Clamp(z, 0f, 240f) * .265f +
            Mathf.Sin(x * .095f) * 2.2f + Mathf.Cos(z * .12f) * 1.7f;

        void BuildFloor()
        {
            const int columns = 36, rows = 59;
            var vertices = new Vector3[columns * rows];
            var uv = new Vector2[vertices.Length];
            var indices = new List<int>();
            for (int z = 0; z < rows; z++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int i = z * columns + x;
                    float px = -105f + x * 6f, pz = -25f + z * 5f;
                    vertices[i] = new Vector3(px, Floor(px, pz), pz);
                    uv[i] = new Vector2(px * .081f, pz * .081f);
                    if (x + 1 < columns && z + 1 < rows)
                        indices.AddRange(new[] { i, i + columns, i + 1, i + 1, i + columns, i + columns + 1 });
                }
            }
            var mesh = new Mesh { name = "Europa ocean floor", vertices = vertices, uv = uv };
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            owned.Add(mesh);
            var ground = new GameObject("Continuous ocean floor");
            ground.transform.SetParent(transform, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var sediment = Paint(new Color(.30f, .43f, .46f));
            sediment.SetTexture("_BaseMap", WaterRockTexture(new Color(.27f, .34f, .35f), new Color(.79f, .84f, .79f), 31f));
            sediment.SetFloat("_CausticStrength", .65f);
            ground.AddComponent<MeshRenderer>().sharedMaterial = sediment;
        }

        void BuildIceCanopy()
        {
            const int columns = 32, rows = 47;
            var vertices = new Vector3[columns * rows];
            var uv = new Vector2[vertices.Length];
            var indices = new List<int>();
            for (int z = 0; z < rows; z++)
                for (int x = 0; x < columns; x++)
                {
                    int i = z * columns + x;
                    float px = -108f + x * 7f, pz = -25f + z * 6.3f;
                    float shelf = Mathf.PerlinNoise(px * .027f + 6f, pz * .022f + 14f);
                    float ridges = Mathf.PerlinNoise(px * .105f + 9f, pz * .10f + 18f);
                    vertices[i] = new Vector3(px, .38f + shelf * 5.2f + ridges * 1.2f, pz);
                    uv[i] = new Vector2(px * .056f, pz * .056f);
                    if (x + 1 < columns && z + 1 < rows)
                        indices.AddRange(new[] { i, i + 1, i + columns, i + 1, i + columns + 1, i + columns });
                }

            var ice = Paint(new Color(.37f, .60f, .66f), .13f);
            ice.SetTexture("_BaseMap", WaterRockTexture(new Color(.25f, .43f, .49f), new Color(.84f, .95f, .96f), 63f));
            var mesh = new Mesh { name = "Continuous ridged ice canopy", vertices = vertices, uv = uv };
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var ceiling = new GameObject("Europa ice canopy");
            ceiling.transform.SetParent(transform, false);
            ceiling.AddComponent<MeshFilter>().sharedMesh = mesh;
            ceiling.AddComponent<MeshRenderer>().sharedMaterial = ice;
        }

        Texture2D WaterRockTexture(Color dark, Color light, float seed)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true)
            {
                name = "Europa mineral surface",
                wrapMode = TextureWrapMode.Repeat,
                anisoLevel = 4
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float broad = TileNoise(u, v, 4f, seed);
                    float grain = TileNoise(u, v, 24f, seed + 17f);
                    float ridges = .5f + .5f * Mathf.Sin((u * 2f + v * 3f) * Mathf.PI * 2f + broad * 9f);
                    pixels[y * size + x] = Color.Lerp(dark, light, broad * .53f + grain * .26f + ridges * .21f);
                }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            owned.Add(texture);
            return texture;

            static float TileNoise(float u, float v, float scale, float offset)
            {
                float a = Mathf.Lerp(Mathf.PerlinNoise(u * scale + offset, v * scale + offset),
                    Mathf.PerlinNoise((u - 1f) * scale + offset, v * scale + offset), u);
                float b = Mathf.Lerp(Mathf.PerlinNoise(u * scale + offset, (v - 1f) * scale + offset),
                    Mathf.PerlinNoise((u - 1f) * scale + offset, (v - 1f) * scale + offset), u);
                return Mathf.Lerp(a, b, v);
            }
        }

        void BuildLanternReef(System.Random random, Material kelp, Material blooms)
        {
            var blade = MakeFrondMesh();
            var colors = Paint(new Color(.18f, .40f, .41f));
            for (int patch = 0; patch < 7; patch++)
            {
                float angle = patch * 2.4f;
                Vector3 center = Reef + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (9f + patch * 2.6f);
                for (int i = 0; i < 5; i++)
                {
                    float x = center.x + Range(random, -6f, 6f), z = center.z + Range(random, -5f, 5f);
                    float y = Floor(x, z);
                    var root = new GameObject("Lantern kelp cluster").transform;
                    root.SetParent(transform, false);
                    root.localPosition = new Vector3(x, y, z);
                    Quaternion rest = Quaternion.Euler(Range(random, -9f, 9f), Range(random, 0f, 360f), Range(random, -12f, 12f));
                    root.localRotation = rest;
                    reefFronds.Add((root, rest, patch + i * .63f));

                    float height = Range(random, 2.7f, 7.6f);
                    for (int j = 0; j < 3; j++)
                    {
                        var leaf = new GameObject("Curved kelp blade");
                        leaf.transform.SetParent(root, false);
                        leaf.transform.localRotation = Quaternion.Euler(j * 11f - 10f, j * 117f, j * 10f);
                        leaf.transform.localScale = new Vector3(Range(random, .65f, 1.35f), height * (1f - j * .13f), 1f);
                        leaf.AddComponent<MeshFilter>().sharedMesh = blade;
                        leaf.AddComponent<MeshRenderer>().sharedMaterial = j == 2 ? colors : kelp;
                    }
                    Shape("Lantern bud", PrimitiveType.Sphere, root, new Vector3(.10f, height * .78f, .31f),
                        new Vector3(.22f, .40f, .22f), blooms);
                }
            }
        }

        Mesh MakeFrondMesh()
        {
            const int steps = 9;
            var points = new Vector3[(steps + 1) * 2];
            var triangles = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float width = .025f + Mathf.Sin(t * Mathf.PI) * .28f;
                var center = new Vector3(Mathf.Sin(t * 3.2f) * .19f, t, t * t * .58f);
                points[i * 2] = center - Vector3.right * width;
                points[i * 2 + 1] = center + Vector3.right * width;
                if (i == steps) continue;
                int v = i * 2;
                triangles.AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
            }
            var vertices = new List<Vector3>(points);
            vertices.AddRange(points);
            int faceCount = triangles.Count;
            for (int i = 0; i < faceCount; i += 3)
                triangles.AddRange(new[] { triangles[i] + points.Length, triangles[i + 2] + points.Length, triangles[i + 1] + points.Length });
            var mesh = new Mesh { name = "Two-sided lantern kelp blade" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            return mesh;
        }

        void BuildMarineSnow()
        {
            var material = EffectMaterial(new Color(.54f, .77f, .82f, .44f), false);
            if (!material) return;
            var emitter = new GameObject("Suspended marine snow");
            emitter.transform.SetParent(view.transform, false);
            emitter.transform.localPosition = Vector3.forward * 9f;
            marineSnow = emitter.AddComponent<ParticleSystem>();
            marineSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = marineSnow.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.maxParticles = 210;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(.048f, .11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.015f, .08f);
            var shape = marineSnow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(17f, 10f, 23f);
            var emission = marineSnow.emission;
            emission.rateOverTime = 24f;
            var velocity = marineSnow.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-.035f, .045f);
            velocity.y = new ParticleSystem.MinMaxCurve(-.12f, -.06f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.045f, .035f);
            var colors = marineSnow.colorOverLifetime;
            colors.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.85f, .18f),
                    new GradientAlphaKey(.85f, .74f), new GradientAlphaKey(0f, 1f) });
            colors.color = fade;
            marineSnow.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            marineSnow.Play();
            marineSnow.Emit(100);
        }

        void TickWaterAtmosphere()
        {
            float depth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 68f, -sub.position.y));
            Color water = Color.Lerp(ShallowWater, DeepWater, depth);
            RenderSettings.fogColor = water;
            RenderSettings.fogDensity = Mathf.Lerp(.0125f, .0195f, depth);
            view.backgroundColor = water;
            foreach (var frond in reefFronds)
            {
                float drift = Time.time * .46f + frond.phase;
                frond.root.localRotation = frond.rest * Quaternion.Euler(
                    Mathf.Sin(drift) * 4f, 0f, Mathf.Cos(drift * .85f) * 3.5f);
            }
        }

        Material Paint(Color color, float emission = 0f)
        {
            var shader = diveSurfaceShader ? diveSurfaceShader :
                Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { color = color };
            material.SetFloat("_Smoothness", .25f);
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            owned.Add(material);
            return material;
        }

        static Transform Shape(string label, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool solid = false)
        {
            var item = GameObject.CreatePrimitive(type);
            item.name = label;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            item.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid)
            {
                var collider = item.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
            }
            return item.transform;
        }

        void VentBubbles(Vector3 position, Material material)
        {
            var emitter = new GameObject("Rising vent particles");
            emitter.transform.SetParent(transform, false);
            emitter.transform.SetPositionAndRotation(position, Quaternion.LookRotation(Vector3.up, Vector3.forward));
            var particles = emitter.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.8f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(.035f, .16f);
            main.maxParticles = 50;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = 10f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = .34f;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            particles.Play();
        }

        void Lamp(string label, Vector3 position, Color color, float range, float intensity)
        {
            var lamp = new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = position;
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.range = range;
            lamp.intensity = intensity;
        }

        void MakeAnimal(int type, Vector3 home, float phase, Material material)
        {
            var root = new GameObject(Species[type]).transform;
            root.SetParent(transform, false);
            root.localPosition = home;
            bool imported = type switch
            {
                0 => FitImportedModel(root, "AlienFish", 1.18f, 0f, "AlienFishColor", phase),
                2 => FitImportedModel(root, "MantaRay", 13.5f, 0f, "MantaRayColor", phase),
                3 => FitImportedModel(root, "Tilapia", 1.12f, 0f, "TilapiaColor", phase),
                _ => false
            };
            float size = type == 2 ? 8f : type == 1 ? 1.15f : .52f;
            if (!imported)
            {
                Shape("Body", PrimitiveType.Sphere, root, Vector3.zero, new Vector3(.74f, .42f, 1.7f) * size, material);
                if (type != 1)
                {
                    Shape("Tail", PrimitiveType.Sphere, root, Vector3.back * size * .74f,
                        new Vector3(.10f, .67f, .62f) * size, material).localRotation = Quaternion.Euler(-26, 0, 0);
                    for (int side = -1; side <= 1; side += 2)
                        Shape("Fin", PrimitiveType.Sphere, root, Vector3.right * side * size * .35f,
                            new Vector3(.69f, .09f, .38f) * size, material).localRotation = Quaternion.Euler(0, side * 24f, 0);
                }
            }
            animals.Add(new Animal { Body = root, Home = home, Phase = phase, Species = type });
        }

        bool FitImportedModel(Transform parent, string modelName, float extent, float yawOffset, string texture, float phase)
        {
            var prefab = Resources.Load<GameObject>(Models + modelName);
            if (!prefab) return false;

            var mount = new GameObject(modelName + " model").transform;
            mount.SetParent(parent, false);
            var model = Instantiate(prefab, mount, false);
            model.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f) * model.transform.localRotation;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            var bounds = new Bounds();
            bool visible = false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (modelName == "Tilapia" && renderer.name == "Cube")
                {
                    renderer.enabled = false;
                    continue;
                }

                var box = renderer.localBounds;
                var matrix = mount.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = matrix.MultiplyPoint3x4(new Vector3(
                        (corner & 1) == 0 ? box.min.x : box.max.x,
                        (corner & 2) == 0 ? box.min.y : box.max.y,
                        (corner & 4) == 0 ? box.min.z : box.max.z));
                    if (visible) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); visible = true; }
                }

                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string slot = materials[i] ? materials[i].name : "main_hull";
                    var mapped = texture != null ? ImportedMaterial(texture) : ImportedMaterial(slot + "_BaseColor", slot + "_Emission");
                    if (mapped) materials[i] = mapped;
                }
                renderer.sharedMaterials = materials;
            }

            float width = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (!visible || width < .001f)
            {
                mount.gameObject.SetActive(false);
                Destroy(mount.gameObject);
                return false;
            }

            float scale = extent / width;
            mount.localScale = Vector3.one * scale;
            mount.localPosition = -bounds.center * scale;

            foreach (var clip in Resources.LoadAll<AnimationClip>(Models + modelName))
            {
                if (clip.legacy || clip.length < .01f || clip.name.StartsWith("__preview__", System.StringComparison.Ordinal)) continue;
                var animator = model.GetComponent<Animator>();
                if (!animator) animator = model.AddComponent<Animator>();
                animator.enabled = true;
                animator.applyRootMotion = false;
                var graph = PlayableGraph.Create(modelName + " swim");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetSpeed(0);
                AnimationPlayableOutput.Create(graph, "Swim cycle", animator).SetSourcePlayable(playable);
                graph.Play();
                modelLoops.Add((graph, playable, clip.length, phase));
                break;
            }
            return true;
        }

        Material ImportedMaterial(string colorName, string emissionName = null)
        {
            if (importedMaterials.TryGetValue(colorName, out var cached)) return cached;
            var map = Resources.Load<Texture2D>(Models + colorName);
            if (!map)
            {
                importedMaterials[colorName] = null;
                return null;
            }
            var material = Paint(Color.white);
            material.name = colorName;
            material.SetTexture("_BaseMap", map);
            if (emissionName != null)
            {
                var emission = Resources.Load<Texture2D>(Models + emissionName);
                if (emission)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetTexture("_EmissionMap", emission);
                    material.SetColor("_EmissionColor", Color.white);
                }
            }
            importedMaterials[colorName] = material;
            return material;
        }

        void BeginArrival()
        {
            var ice = ImportedMaterial("EuropaIceColor");
            if (!ice) return;

            orbitPlanet = new GameObject("Europa orbital approach").transform;
            orbitPlanet.SetParent(transform, false);
            orbitPlanet.position = new Vector3(0f, 950f, 0f);
            Shape("Europa ice globe", PrimitiveType.Sphere, orbitPlanet, Vector3.zero, Vector3.one * 35f, ice);
            var stars = Paint(new Color(.49f, .65f, .84f), 1.5f);
            var random = new System.Random(179);
            for (int i = 0; i < 53; i++)
            {
                var point = new Vector3(Range(random, -90f, 90f), Range(random, -58f, 58f), Range(random, 42f, 78f));
                Shape("Distant star", PrimitiveType.Sphere, orbitPlanet, point,
                    Vector3.one * Range(random, .065f, .17f), stars);
            }
            arrivalStarted = Time.unscaledTime;
            RenderSettings.fog = false;
            if (marineSnow) marineSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            view.backgroundColor = new Color(.004f, .007f, .018f);
            TickArrival();
        }

        void TickArrival()
        {
            float elapsed = Time.unscaledTime - arrivalStarted;
            if (elapsed >= 5.5f || Keyboard.current?.enterKey.wasPressedThisFrame == true ||
                Keyboard.current?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true)
            {
                orbitPlanet.gameObject.SetActive(false);
                Destroy(orbitPlanet.gameObject);
                orbitPlanet = null;
                RenderSettings.fog = true;
                view.backgroundColor = RenderSettings.fogColor;
                view.transform.SetPositionAndRotation(Station + new Vector3(0f, 2.25f, -8.6f), Quaternion.identity);
                if (marineSnow) { marineSnow.Play(); marineSnow.Emit(100); }
                Notice("Follow the reef beacon and scan marine life.");
                return;
            }

            float glide = Mathf.SmoothStep(0f, 1f, elapsed / 5.5f);
            Vector3 offset = Vector3.Lerp(new Vector3(-12f, 5f, -57f), new Vector3(9f, 2f, -43f), glide);
            view.transform.SetPositionAndRotation(orbitPlanet.position + offset, Quaternion.LookRotation(-offset));
            orbitPlanet.GetChild(0).localRotation = Quaternion.Euler(8f, elapsed * 6f, -9f);
        }

        void StartAmbience()
        {
            const int rate = 12000;
            var samples = new float[rate * 4];
            var random = new System.Random(120);
            float low = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                low = Mathf.Lerp(low, Range(random, -1f, 1f), .024f);
                samples[i] = low * .27f + Mathf.Sin(i * (Mathf.PI * 2f * 29f / rate)) * .012f;
            }
            for (int i = 0; i < 300; i++)
            {
                float fade = i / 300f;
                samples[i] *= fade;
                samples[samples.Length - 1 - i] *= fade;
            }
            var wave = AudioClip.Create("Europa deep water ambience", samples.Length, 1, rate, false);
            wave.SetData(samples, 0);
            owned.Add(wave);
            var audio = gameObject.AddComponent<AudioSource>();
            audio.clip = wave;
            audio.loop = true;
            audio.volume = .26f;
            audio.Play();
        }

        void StartSubmarineAudio()
        {
            var theme = GameMusic.Enabled ? Resources.Load<AudioClip>("EuropaAudio/Exploration_Loop") : null;
            if (theme)
            {
                expeditionMusic = CreateLoop("Unknown Horizons exploration music", transform, theme);
                expeditionMusic.volume = .27f;
                expeditionMusic.Play();
            }

            var motorLoop = MakeSubmarineMotor();
            owned.Add(motorLoop);
            propulsionAudio = CreateLoop("Submarine electric drive and propeller", sub, motorLoop);
            propulsionAudio.transform.localPosition = new Vector3(0f, -.3f, -2.35f);
            propulsionAudio.spatialBlend = .25f;
            propulsionAudio.volume = 0f;
            propulsionFilter = propulsionAudio.gameObject.AddComponent<AudioLowPassFilter>();
            propulsionFilter.cutoffFrequency = 600f;
            propulsionAudio.Play();
        }

        static AudioSource CreateLoop(string label, Transform parent, AudioClip clip)
        {
            var emitter = new GameObject(label);
            emitter.transform.SetParent(parent, false);
            var audio = emitter.AddComponent<AudioSource>();
            audio.clip = clip;
            audio.playOnAwake = false;
            audio.loop = true;
            audio.dopplerLevel = 0f;
            return audio;
        }

        static AudioClip MakeSubmarineMotor()
        {
            const int sampleRate = 16000, duration = 4;
            var samples = new float[sampleRate * duration];
            var turbulence = new float[samples.Length];
            var random = new System.Random(445);
            for (int i = 0; i < turbulence.Length; i++)
                turbulence[i] = Range(random, -1f, 1f);

            // Prime the low-pass noise from the end of the loop to join without a click.
            float water = 0f;
            for (int i = turbulence.Length - 1500; i < turbulence.Length; i++)
                water = Mathf.Lerp(water, turbulence[i], .028f);
            float cycle = Mathf.PI * 2f / sampleRate;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i * cycle;
                water = Mathf.Lerp(water, turbulence[i], .028f);
                float blades = .68f + .20f * Mathf.Sin(t * 9.5f) + .09f * Mathf.Sin(t * 19f);
                float drive = .28f * Mathf.Sin(t * 42f) + .13f * Mathf.Sin(t * 84f) +
                    .07f * Mathf.Sin(t * 126f) + .035f * Mathf.Sin(t * 169f);
                samples[i] = blades * (drive + water * .36f);
            }
            var clip = AudioClip.Create("Europa submarine motor loop", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void UpdateDiveAudio(float throttle, bool submerged)
        {
            float mix = 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime);
            if (expeditionMusic)
                expeditionMusic.volume = Mathf.Lerp(expeditionMusic.volume, missionMenu || guideOpen || creditsOpen ? .15f : .27f, mix);
            if (!propulsionAudio) return;

            throttle = Mathf.Clamp01(throttle);
            float volume = submerged ? Mathf.Lerp(.095f, .43f, throttle) : 0f;
            propulsionAudio.volume = Mathf.Lerp(propulsionAudio.volume, volume, mix);
            propulsionAudio.pitch = Mathf.Lerp(propulsionAudio.pitch, Mathf.Lerp(.78f, 1.27f, throttle), mix);
            propulsionFilter.cutoffFrequency = Mathf.Lerp(570f, 1330f, throttle);
        }

        void Update()
        {
            if (!sub || returning) return;
            if (orbitPlanet) { UpdateDiveAudio(0f, false); TickArrival(); return; }
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                if (creditsOpen) creditsOpen = false;
                else if (guideOpen) guideOpen = false;
                else missionMenu = !missionMenu;
                CaptureCursor(!guideOpen && !missionMenu);
            }
            if (!missionMenu && (keys?.tabKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true))
            {
                guideOpen = !guideOpen;
                CaptureCursor(!guideOpen);
            }
            if (missionMenu || guideOpen || creditsOpen)
            {
                UpdateDiveAudio(0f, false);
                SetWakeThrottle(0f);
                return;
            }

            float dt = Time.deltaTime;
            Vector2 look = pad == null ? Vector2.zero : pad.rightStick.ReadValue() * (76f * dt);
            if (Mouse.current != null) look += Mouse.current.delta.ReadValue() * .075f;
            if (keys != null)
                look += new Vector2(Axis(keys.rightArrowKey.isPressed, keys.leftArrowKey.isPressed),
                    Axis(keys.upArrowKey.isPressed, keys.downArrowKey.isPressed)) * (65f * dt);
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -60f, 60f);
            sub.rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector2 drive = pad == null ? Vector2.zero : pad.leftStick.ReadValue();
            float lift = pad == null ? 0f : pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            if (keys != null)
            {
                drive.x += Axis(keys.dKey.isPressed, keys.aKey.isPressed);
                drive.y += Axis(keys.wKey.isPressed, keys.sKey.isPressed);
                lift += Axis(keys.spaceKey.isPressed, keys.leftCtrlKey.isPressed);
            }

            var requested = Vector3.ClampMagnitude(sub.forward * drive.y + sub.right * drive.x + Vector3.up * lift, 1f);
            velocity = Vector3.MoveTowards(velocity, requested * 13f, 9f * dt);
            Vector3 travel = velocity * dt;
            if (travel.sqrMagnitude > .000001f && Physics.SphereCast(sub.position, 1.2f,
                travel.normalized, out var obstruction, travel.magnitude + .1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                travel = travel.normalized * Mathf.Max(0f, obstruction.distance - .12f);
                velocity = Vector3.ProjectOnPlane(velocity, obstruction.normal);
            }
            var next = sub.position + travel;
            next.x = Mathf.Clamp(next.x, -89f, 89f);
            next.z = Mathf.Clamp(next.z, -15f, 252f);
            next.y = Mathf.Clamp(next.y, Floor(next.x, next.z) + 2.1f, -1.6f);
            sub.position = next;
            speed = velocity.magnitude;
            float throttle = Mathf.Max(requested.magnitude * .60f, speed / 13f);
            SetWakeThrottle(throttle);
            UpdateDiveAudio(throttle, true);

            var cameraPosition = sub.TransformPoint(new Vector3(0f, 2.25f, -8.6f));
            cameraPosition.y = Mathf.Max(cameraPosition.y, Floor(cameraPosition.x, cameraPosition.z) + .55f);
            view.transform.position = Vector3.Lerp(view.transform.position, cameraPosition, 1f - Mathf.Exp(-8f * dt));
            view.transform.rotation = Quaternion.LookRotation(sub.position + sub.forward * 10f - view.transform.position);
            TickWaterAtmosphere();
            UpdateCreatures(dt);
            foreach (var motion in modelLoops)
            {
                motion.clip.SetTime(Mathf.Repeat(Time.time + motion.phase, motion.length));
                motion.graph.Evaluate(0f);
            }
            if (keys?.qKey.wasPressedThisFrame == true || pad?.buttonNorth.wasPressedThisFrame == true)
                sonarUntil = Time.unscaledTime + 6f;
            if (keys?.fKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true)
                searchlights.gameObject.SetActive(!searchlights.gameObject.activeSelf);
            UpdateSearchlightProjection();
            Scan(keys?.eKey.isPressed == true || pad?.buttonWest.isPressed == true, dt);
            if ((sub.position - Station).sqrMagnitude <= 36f &&
                (keys?.rKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true))
                Dock();
        }

        void UpdateSearchlightProjection()
        {
            bool enabled = searchlights && searchlights.gameObject.activeSelf;
            Shader.SetGlobalFloat(LampEnabled, enabled ? 1f : 0f);
            if (!enabled) return;
            for (int i = 0; i < lightSockets.Length; i++)
            {
                lampPositions[i] = lightSockets[i].position;
                lampDirections[i] = lightSockets[i].forward;
            }
            Shader.SetGlobalVectorArray(LampPosition, lampPositions);
            Shader.SetGlobalVectorArray(LampDirection, lampDirections);
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);

        void UpdateCreatures(float dt)
        {
            foreach (var animal in animals)
            {
                float pace = animal.Species == 2 ? .16f : .41f + Mathf.Repeat(animal.Phase * .37f, .24f);
                float t = Time.time * pace + animal.Phase;
                float radius = animal.Species == 2 ? 37f : animal.Species == 1 ? 1.4f : animal.Species == 3 ? 3.8f : 5.2f;
                var target = animal.Home + new Vector3(Mathf.Cos(t) * radius, Mathf.Sin(t * .81f) * 2f, Mathf.Sin(t) * radius);
                if (animal.Species == 1)
                {
                    target.y = Floor(target.x, target.z) + .82f;
                    if ((sub.position - animal.Home).sqrMagnitude < 64f) target = animal.Home;
                }
                else
                {
                    Vector3 fromSub = animal.Body.position - sub.position;
                    Vector3 fromCamera = animal.Body.position - view.transform.position;
                    float clearance = animal.Species == 2 ? 11f : 5f;
                    if (fromSub.sqrMagnitude < clearance * clearance) target += fromSub.normalized * clearance;
                    if (fromCamera.sqrMagnitude < clearance * clearance) target += fromCamera.normalized * clearance;
                }
                var delta = target - animal.Body.position;
                if (delta.sqrMagnitude < .001f) continue;
                animal.Body.rotation = Quaternion.RotateTowards(animal.Body.rotation, Quaternion.LookRotation(delta), 110f * dt);
                animal.Body.position = Vector3.MoveTowards(animal.Body.position, target, (animal.Species == 2 ? 6.1f : 4.7f) * dt);
                var position = animal.Body.position;
                position.y = Mathf.Clamp(position.y, Floor(position.x, position.z) + .65f, -2f);
                animal.Body.position = position;
            }
        }

        void Scan(bool held, float dt)
        {
            int target = -1;
            float best = 30f;
            foreach (var animal in animals)
            {
                Vector3 delta = animal.Body.position - sub.position;
                float range = delta.magnitude;
                if (range >= best || Vector3.Dot(delta.normalized, sub.forward) < .88f) continue;
                best = range;
                target = animal.Species;
            }
            if (target != scanning || !held) scanProgress = 0f;
            scanning = target;
            if (!held || target < 0 || (scanned & (1 << target)) != 0) return;
            scanProgress += dt;
            if (scanProgress < 1.1f) return;
            scanned |= 1 << target;
            PlayerPrefs.SetInt(GuideKey, scanned);
            PlayerPrefs.Save();
            Notice("Field guide updated · " + Species[target]);
        }

        void Dock()
        {
            sub.position = Station;
            sub.rotation = Quaternion.identity;
            velocity = Vector3.zero;
            yaw = pitch = speed = 0f;
            SetWakeThrottle(0f);
            foreach (var plume in thrusterWake) plume.Clear();
            Notice("Docked at Europa Research Station.");
        }

        void Notice(string value)
        {
            notice = value;
            noticeUntil = Time.unscaledTime + 4f;
        }

        static void CaptureCursor(bool capture)
        {
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        void OnGUI()
        {
            if (!sub || returning) return;
            int typeSize = Mathf.Clamp(Screen.height / 54, 15, 24);
            panel ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(12, 12, 8, 8) };
            textStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = Color.white } };
            hint ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Ink } };
            panel.fontSize = hint.fontSize = textStyle.fontSize = typeSize;
            float w = Screen.width, h = Screen.height;
            if (orbitPlanet)
            {
                GUI.Label(new Rect(w * .2f, h * .11f, w * .6f, 38f), "EUROPA · ORBITAL APPROACH", hint);
                GUI.Label(new Rect(w * .2f, h * .87f, w * .6f, 34f), "Enter / A · Begin dive", hint);
                return;
            }

            if (creditsOpen && modelCredits)
            {
                GUI.Box(new Rect(w * .18f, h * .08f, w * .64f, h * .84f), "");
                GUI.Label(new Rect(w * .21f, h * .11f, w * .58f, h * .71f), modelCredits.text, textStyle);
                if (GUI.Button(new Rect(w * .40f, h * .84f, w * .20f, 36f), "Back")) creditsOpen = false;
                return;
            }

            if (missionMenu)
            {
                GUI.Box(new Rect(w * .29f, h * .33f, w * .42f, h * .32f), "");
                GUI.Label(new Rect(w * .34f, h * .36f, w * .32f, 34f), "EUROPA DIVE PAUSED", hint);
                if (GUI.Button(new Rect(w * .36f, h * .43f, w * .28f, 38f), "Resume") ||
                    Gamepad.current?.buttonSouth.wasPressedThisFrame == true)
                { missionMenu = false; CaptureCursor(true); }
                if (GUI.Button(new Rect(w * .36f, h * .49f, w * .28f, 38f), (depart == null ? "Return to title / Y" : "Launch to orbit / Y")) ||
                    Gamepad.current?.buttonNorth.wasPressedThisFrame == true)
                LeaveDive();
                if (modelCredits && GUI.Button(new Rect(w * .36f, h * .55f, w * .28f, 38f), "Model credits"))
                    creditsOpen = true;
                return;
            }

            if (guideOpen)
            {
                GUI.Box(new Rect(w * .18f, h * .14f, w * .64f, h * .65f), "");
                GUI.Label(new Rect(w * .22f, h * .18f, w * .56f, 42f), "EUROPA FIELD GUIDE", hint);
                for (int i = 0; i < Species.Length; i++)
                {
                    string entry = (scanned & (1 << i)) != 0 ? Species[i] + " · " + Habitat[i] + "\n" + Notes[i] : "Uncatalogued · " + Habitat[i];
                    GUI.Label(new Rect(w * .23f, h * (.27f + i * .108f), w * .54f, h * .11f), entry, textStyle);
                }
                GUI.Label(new Rect(w * .23f, h * .73f, w * .54f, 34f), "Tab / Menu · Close", hint);
                return;
            }

            string zone = sub.position.z < 35f ? "RESEARCH STATION" : sub.position.z < 122f ? "LANTERN REEF" : "THERMAL FIELD";
            GUI.Box(new Rect(22, 22, Mathf.Min(w - 44f, 420f), 74f),
                $"EUROPA  /  {zone}\nDepth {-sub.position.y:0} m  ·  Speed {speed:0.0} m/s", panel);
            float middle = w * .5f;
            GUI.Label(new Rect(middle - 15f, h * .5f - 18f, 30f, 36f), "+", hint);
            if (scanning >= 0)
            {
                string scanText = (scanned & (1 << scanning)) != 0 ? Species[scanning] + " · Logged" :
                    scanProgress > 0f ? $"Scanning · {Mathf.Clamp01(scanProgress / 1.1f):P0}" : "Hold E / X · Scan lifeform";
                GUI.Box(new Rect(middle - 135f, h * .59f, 270f, 34f), scanText, panel);
            }
            DrawBeacon(Station, "Station", sonarUntil > Time.unscaledTime);
            DrawBeacon(Reef, "Lantern reef", sonarUntil > Time.unscaledTime || sub.position.z < 45f);
            DrawBeacon(Vents, "Thermal field", sonarUntil > Time.unscaledTime || (scanned & 1) != 0);
            if ((sub.position - Station).sqrMagnitude <= 36f)
                GUI.Label(new Rect(25, 108, 310, 31), "R / A · Dock", textStyle);
            if (noticeUntil > Time.unscaledTime)
                GUI.Label(new Rect(w * .15f, h * .77f, w * .7f, 36f), notice, hint);
            GUI.Label(new Rect(12, h - 54, w - 24, 25),
                "WASD / Left stick · Pilot    Space / Ctrl / Triggers · Ascend / descend    Q / Y · Sonar", hint);
            GUI.Label(new Rect(12, h - 30, w - 24, 25),
                "F / RB · Lights    Tab / Menu · Field guide    Esc / B · Pause", hint);
        }

        void DrawBeacon(Vector3 point, string label, bool visible)
        {
            if (!visible || !view || (point - sub.position).sqrMagnitude < 100f) return;
            var viewport = view.WorldToViewportPoint(point);
            if (viewport.z <= 0f || viewport.x < .04f || viewport.x > .96f || viewport.y < .10f || viewport.y > .90f) return;
            GUI.Label(new Rect(viewport.x * Screen.width - 105f, (1f - viewport.y) * Screen.height - 18f, 210f, 36f),
                $"{label} · {Vector3.Distance(point, sub.position):0} m", hint);
        }

        void OnDestroy()
        {
            CaptureCursor(false);
            Shader.SetGlobalFloat(LampEnabled, 0f);
            foreach (var motion in modelLoops) if (motion.graph.IsValid()) motion.graph.Destroy();
            foreach (var element in owned) if (element) Destroy(element);
        }
    }
}