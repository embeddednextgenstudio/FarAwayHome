using System;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // Mission 03 · real lunar surface: touchdown pad, procedural cratered terrain, colony exterior, pressure gate,
    // proper Earth globe and ring beacons. Replaces the cube "pressure district" arrival and the gray sphere "Moon".
    public sealed partial class MoonMission
    {
        // x, z, radius, depth (metres). Kept outside the flat landing zone.
        static readonly Vector4[] LunarCraters =
        {
            new(-320f, 180f, 95f, 22f), new(410f, 260f, 140f, 34f), new(-520f, -340f, 180f, 40f),
            new(300f, -420f, 110f, 26f), new(60f, 520f, 160f, 36f), new(-180f, 420f, 70f, 16f),
            new(620f, -60f, 120f, 28f), new(-660f, 60f, 150f, 32f)
        };

        bool savedAmbientKnown;
        UnityEngine.Rendering.AmbientMode savedAmbientMode;
        Color savedAmbientColor;
        float savedFarClip;

        Material LunarRegolith()
        {
            var material = MakeMaterial("Lunar regolith", new Color(.34f, .35f, .37f));
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (cast) ApplySurface(material, cast.ConcreteAlbedo, cast.ConcreteNormal, 1f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", .06f);
            return material;
        }

        static float LunarHeight(float x, float z, bool flatCenter)
        {
            float h = (Mathf.PerlinNoise(x * .011f + 31.7f, z * .011f + 12.3f) - .5f) * 8f +
                      (Mathf.PerlinNoise(x * .052f, z * .052f) - .5f) * 1.2f;
            foreach (var crater in LunarCraters)
            {
                float dx = x - crater.x, dz = z - crater.y;
                float t = Mathf.Sqrt(dx * dx + dz * dz) / crater.z;
                if (t < 1f) h -= crater.w * (1f - t * t);
                else if (t < 1.8f) h += crater.w * .3f * Mathf.Exp(-(t - 1f) * (t - 1f) * 24f);
            }
            if (flatCenter)
                h *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(170f, 300f, Mathf.Sqrt(x * x + z * z)));
            return h;
        }

        Transform BuildLunarTerrain(Vector3 center, float size, int cells, Vector2 sample, bool flatCenter,
            Material material, bool solid)
        {
            int n = cells + 1;
            var vertices = new Vector3[n * n];
            var uv = new Vector2[n * n];
            var triangles = new int[cells * cells * 6];
            float step = size / cells, half = size * .5f;
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    float px = -half + x * step, pz = -half + z * step;
                    vertices[z * n + x] = new Vector3(px, LunarHeight(px + sample.x, pz + sample.y, flatCenter), pz);
                    uv[z * n + x] = new Vector2(px, pz) / 16f;
                }
            int t = 0;
            for (int z = 0; z < cells; z++)
                for (int x = 0; x < cells; x++)
                {
                    int i = z * n + x;
                    triangles[t++] = i; triangles[t++] = i + n; triangles[t++] = i + 1;
                    triangles[t++] = i + 1; triangles[t++] = i + n; triangles[t++] = i + n + 1;
                }
            var mesh = new Mesh { name = "Lunar terrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var obj = new GameObject("Lunar terrain");
            obj.transform.SetParent(district, false);
            obj.transform.localPosition = center;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (solid) obj.AddComponent<MeshCollider>().sharedMesh = mesh;
            return obj.transform;
        }

        // Same Earth the orbital scenes use: globe mesh + ShadowsEarthOrbital shader + albedo (no flat white disc).
        void MakeEarth(Vector3 position, float diameter)
        {
            var assets = Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            var shader = Resources.Load<Shader>("ShadowsEarthOrbital");
            if (assets && assets.FreeEarthModel && assets.FreeEarthAlbedo && shader)
            {
                var globe = Instantiate(assets.FreeEarthModel, district, false);
                globe.name = "Earth";
                globe.transform.localPosition = position;
                foreach (var behaviour in globe.GetComponentsInChildren<MonoBehaviour>(true)) if (behaviour) behaviour.enabled = false;
                foreach (var shape in globe.GetComponentsInChildren<Collider>(true)) shape.enabled = false;
                var renderers = globe.GetComponentsInChildren<MeshRenderer>(true);
                MeshRenderer surface = null;
                foreach (var renderer in renderers)
                    if (renderer.name.StartsWith("Planet")) { surface = renderer; break; }
                if (surface && surface.sharedMaterial)
                {
                    foreach (var renderer in renderers) renderer.enabled = renderer == surface;
                    Bounds bounds = surface.bounds;
                    float extent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                    globe.transform.localScale *= diameter / Mathf.Max(.001f, extent);
                    var material = new Material(shader) { name = "Planet Earth · Mission 03" };
                    material.SetTexture("_BaseMap", assets.FreeEarthAlbedo);
                    material.SetFloat("_UseColorMap", 1f);
                    materials.Add(material);
                    surface.sharedMaterial = material;
                    globe.AddComponent<ConstantRotation>().RotatingSpeed = .04f;
                    return;
                }
                globe.SetActive(false);
                Destroy(globe);
            }
            var fallback = MakeMaterial("Earth fallback", new Color(.12f, .32f, .62f));
            var sphere = Block("Earth", position, Vector3.one * diameter, fallback, PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
        }

        // Fly-through gate instead of a screen-filling cyan ball. Completion radius (11 m) is unchanged.
        Transform BuildBeaconRing(string title, Vector3 position, float radius)
        {
            var root = new GameObject(title).transform;
            root.SetParent(district, false);
            root.localPosition = position;
            for (int ring = 0; ring < 2; ring++)
            {
                var line = new GameObject("Ring " + ring).AddComponent<LineRenderer>();
                line.transform.SetParent(root, false);
                line.useWorldSpace = false; line.loop = true;
                line.positionCount = 56;
                float r = ring == 0 ? radius : radius * .55f;
                for (int i = 0; i < 56; i++)
                {
                    float a = i * Mathf.PI * 2f / 56f;
                    line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                }
                line.startWidth = line.endWidth = ring == 0 ? .7f : .25f;
                line.sharedMaterial = cyan;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var glow = new GameObject("Beacon glow").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.type = LightType.Point; glow.color = new Color(.2f, .85f, 1f); glow.range = 40f; glow.intensity = 5f;
            return root;
        }

        void SurfaceLight(Vector3 point, Color color, float range, float intensity)
        {
            var light = new GameObject("Pad light").AddComponent<Light>();
            light.transform.SetParent(district, false);
            light.transform.localPosition = point;
            light.type = LightType.Point; light.color = color; light.range = range; light.intensity = intensity;
        }

        void BuildLunarSurface(bool departure)
        {
            district = new GameObject("Mission 03 · Lunar surface · " + (departure ? "launch pad" : "landing pad")).transform;
            district.SetParent(transform, false);
            district.position = LunarOrigin;
            steel = MakeMaterial("Pad steel", new Color(.30f, .33f, .37f));
            dark = MakeMaterial("Colony hull", new Color(.15f, .17f, .20f));
            cyan = MakeMaterial("Pad lights", new Color(.10f, .72f, .83f), true);
            amber = MakeMaterial("Gate warning", new Color(.95f, .48f, .10f), true);
            var cast = Resources.Load<PenalColonyCast>("PenalColonyCast");
            if (cast)
            {
                ApplySurface(steel, cast.SteelAlbedo, cast.SteelNormal, 4f);
                ApplySurface(dark, cast.SteelAlbedo, cast.SteelNormal, 3f);
            }
            stone = LunarRegolith();
            BuildLunarTerrain(new Vector3(0,-11,0), 5200f, 104, new Vector2(2200,1600), false, stone, false);
            BuildLunarTerrain(Vector3.zero, 1600f, 160, Vector2.zero, true, stone, true);

            var rng = new System.Random(7);
            for (int i = 0; i < 70; i++)
            {
                float x = (float)(rng.NextDouble() * 1400 - 700), z = (float)(rng.NextDouble() * 1400 - 700);
                if (x * x + z * z < 200f * 200f) continue;
                float s = 1.5f + (float)rng.NextDouble() * 4.5f;
                var rock = Block("Boulder", new Vector3(x, LunarHeight(x, z, true) + s * .2f, z),
                    new Vector3(s, s * .6f, s * .8f), stone, PrimitiveType.Sphere);
                rock.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                Destroy(rock.GetComponent<Collider>());
            }

            // Landing pad with edge lights.
            var landingPad = Block("Landing pad", new Vector3(0f, 0f, 0f), new Vector3(70f, .1f, 70f), steel, PrimitiveType.Cylinder);
            // Unity's primitive cylinder uses a capsule. A wide, thin pad would otherwise
            // have a much taller collision volume than its rendered surface.
            landingPad.GetComponent<Collider>().enabled = false;
            landingPad.gameObject.AddComponent<MeshCollider>().sharedMesh = landingPad.GetComponent<MeshFilter>().sharedMesh;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var lamp = Block("Pad edge light", new Vector3(Mathf.Cos(a) * 33f, .18f, Mathf.Sin(a) * 33f),
                    new Vector3(.7f, .2f, .7f), cyan);
                Destroy(lamp.GetComponent<Collider>());
            }

            // The three Mars craft, parked on the pad.
            var fighter = PlayerJet.LoadPrefab();
            string[] names = { "Maxime's craft", "Maximus's craft", "Kai's craft" };
            for (int i = 0; i < 3; i++)
            {
                var point = new Vector3(-16f + i * 16f, .1f, -6f);
                if (fighter) DisplayModel(fighter, names[i], point, 5f);
                else Block(names[i], point + Vector3.up, new Vector3(6f, 2f, 9f), steel);
            }

            // Colony exterior: pressure hull, habitat domes, masts, cargo.
            Block("Colony pressure hull", new Vector3(0f, 9f, 140f), new Vector3(150f, 18f, 40f), dark);
            for (int i = -2; i <= 2; i++)
                Block("Habitat dome", new Vector3(i * 30f + 15f, 2f, 122f), new Vector3(24f, 14f, 24f), steel, PrimitiveType.Sphere);
            Block("Hull window strip", new Vector3(0f, 11f, 119.8f), new Vector3(120f, .6f, .15f), cyan);
            for (int i = 0; i < 3; i++)
            {
                float x = -46f + i * 46f;
                Block("Relay mast", new Vector3(x, 14f, 150f), new Vector3(1.2f, 28f, 1.2f), steel);
                Block("Relay dish", new Vector3(x, 28f, 150f), new Vector3(7f, .5f, 7f), steel, PrimitiveType.Cylinder);
            }
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                Block("Cargo container", new Vector3(side * (30f + i * 4f), 1.3f, 96f + i * 3f), new Vector3(6f, 2.6f, 2.4f), steel);
                Block("Container stripe", new Vector3(side * (30f + i * 4f), 2.7f, 96f + i * 3f), new Vector3(6.1f, .25f, 2.5f), amber);
            }

            // Pressure gate and controls.
            Block("Gate pillar L", new Vector3(-5.6f, 3.75f, 118.8f), new Vector3(1.4f, 7.5f, 1.8f), steel);
            Block("Gate pillar R", new Vector3(5.6f, 3.75f, 118.8f), new Vector3(1.4f, 7.5f, 1.8f), steel);
            Block("Gate lintel", new Vector3(0f, 7.7f, 118.8f), new Vector3(12.6f, 1.2f, 1.8f), steel);
            var airlock = Resources.Load<GameObject>("WorldAdditions/AirlockVisuals/Door");
            if (airlock) DisplayModel(airlock, "Pressure gate door", new Vector3(0f, 0f, 119.3f), 6.8f);
            else Block("Airlock door", new Vector3(0f, 3.4f, 119.5f), new Vector3(9.8f, 6.8f, .4f), steel);
            Sign("PRESSURE GATE  ·  INDUSTRIAL MARKET", new Vector3(0f, 9.6f, 118f));
            var panel = Block(departure ? "Boarding ramp" : "Airlock controls",
                departure ? new Vector3(0f, .35f, -11.5f) : new Vector3(0f, .75f, 114f),
                departure ? new Vector3(2.4f, .7f, 1.4f) : new Vector3(.65f, 1.5f, .5f), dark);
            if (!departure)
            {
                var status = Block("Airlock status display", new Vector3(0f, 1.28f, 113.72f), new Vector3(.45f, .24f, .04f), cyan);
                status.GetComponent<Collider>().enabled = false;
            }
            SurfaceLight(new Vector3(0f, 9f, 112f), new Color(.7f, .9f, 1f), 55f, 6f);
            SurfaceLight(new Vector3(0f, 9f, -12f), new Color(.7f, .9f, 1f), 45f, 4f);

            // Sunlight low on the horizon for long shadows, blue earthshine fill, real Earth in the sky.
            var sun = new GameObject("Lunar sunlight").AddComponent<Light>();
            sun.transform.SetParent(district, false);
            sun.transform.rotation = Quaternion.Euler(24f, -38f, 0f);
            sun.type = LightType.Directional; sun.intensity = 1.9f; sun.shadows = LightShadows.Soft;
            var fill = new GameObject("Earthshine").AddComponent<Light>();
            fill.transform.SetParent(district, false);
            fill.transform.rotation = Quaternion.Euler(30f, 142f, 0f);
            fill.type = LightType.Directional; fill.color = new Color(.31f, .43f, .70f); fill.intensity = .4f;
            MakeEarth(new Vector3(-380f, 210f, 900f), 210f);
            DressLunarCity();

            if (departure)
            {
                objective = panel;
                SetInteraction("Board the formation and launch", () => Enter(Phase.Escape), panel, 5f);
                Say("VOSS  I have the first transmission. Your return route is marked. Board your craft.");
            }
            else
            {
                objective = panel;
                SetInteraction("Cycle the pressure gate", () =>
                {
                    Say("Pressure gate cycling. Entering the industrial market.");
                    Enter(Phase.Market);
                }, panel, 5f);
                Say("VOSS  Touchdown confirmed. The industrial market is beyond the pressure gate.");
            }

            Physics.SyncTransforms();
            session.MoveMoonPlayer(LunarOrigin + new Vector3(0f, .3f, -20f), Quaternion.identity);
            player.GetComponent<Health>().Restore(player.GetComponent<Health>().MaxHealth);
            BuildParty();
        }

        void DressLunarCity()
        {
            var assets = Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            var hull = MakeMaterial("Habitat insulation", new Color(.57f,.59f,.61f));
            var solar = MakeMaterial("Photovoltaic glass", new Color(.045f,.095f,.18f));
            solar.SetFloat("_Smoothness", .65f);
            for (int i = 0; i < 3; i++)
            {
                float x = -230f + i * 230f;
                float z = 240f + i % 2 * 75f;
                float y = LunarHeight(x,z,true);
                Block("Pressurized habitation complex", new Vector3(x,y+9,z), new Vector3(94,18,42), hull);
                for (int j = -2; j <= 2; j++)
                {
                    float bay = x + j * 18f;
                    Block("Habitat module", new Vector3(bay,y+7,z-24), new Vector3(16,14,24), steel);
                    Block("Window bank", new Vector3(bay,y+9,z-36.1f), new Vector3(12,1.3f,.18f), cyan);
                    Block("Roof radiator", new Vector3(bay,y+19,z), new Vector3(9,.5f,18), solar);
                    Block("Hull service rib", new Vector3(bay+8,y+9,z-21.1f), new Vector3(.65f,17,.4f), dark);
                }
                for (int j = 0; j < 3; j++)
                {
                    float px = x-38+j*28;
                    Block("Solar array footing", new Vector3(px,y+3,z+38), new Vector3(.8f,6,.8f), steel);
                    var panel = Block("Solar array",new Vector3(px,y+6,z+38),new Vector3(22,.6f,12),solar);
                    panel.localRotation = Quaternion.Euler(22,0,0);
                }
            }
            for (int i = 0; i < 10; i++)
            {
                float x = (i%2 == 0 ? -1 : 1) * (23 + i*4);
                Vector3 point = new(x,0,45+i*6);
                if (assets && assets.CargoCase) DisplayModel(assets.CargoCase,"Freight container",point,2.1f);
            }
            for (int i = -3; i <= 3; i++)
            {
                float x = i*22;
                Block("Pressure hull rib", new Vector3(x,9,119.7f),new Vector3(.65f,17,.5f),steel);
                Block("Service trunk",new Vector3(x,17.8f,130),new Vector3(1.7f,1.1f,19),steel);
                if (i%2 == 0) AddVacuumVent(new Vector3(x,18.6f,134));
            }
            AddLunarTraffic(new Vector3(0,55,210), 210, 4);
        }

        void AddVacuumVent(Vector3 point)
        {
            var vent = new GameObject("Pressurization discharge").AddComponent<ParticleSystem>();
            vent.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            vent.transform.SetParent(district,false);
            vent.transform.localPosition = point;
            vent.transform.localRotation = Quaternion.Euler(-90,0,0);
            var main = vent.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.4f,1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f,7f);
            main.startSize = new ParticleSystem.MinMaxCurve(.18f,.6f);
            main.startColor = new Color(.82f,.91f,1f,.35f);
            main.gravityModifier = 0;
            main.maxParticles = 48;
            var shape = vent.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            var emission = vent.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 7, 11, 2, 1.4f) });
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader)
            {
                var material = new Material(shader);
                materials.Add(material);
                vent.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            }
            vent.Play();
        }
    }
}
