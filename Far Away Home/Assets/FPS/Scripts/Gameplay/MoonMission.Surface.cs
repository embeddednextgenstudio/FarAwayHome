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
            var material = Resources.Load<Material>("LunarRegolith");
            return material ? material : MakeMaterial("Lunar soil", new Color(.3f,.29f,.28f));
        }

        static float LunarHeight(float x, float z, bool flatCenter)
        {
            float h = (Mathf.PerlinNoise(x * .011f + 31.7f, z * .011f + 12.3f) - .5f) * 8f +
                      (Mathf.PerlinNoise(x * .052f, z * .052f) - .5f) * 1.2f;
            foreach (var crater in LunarCraters)
            {
                float dx = x - crater.x, dz = z - crater.y;
                float r2 = dx*dx + dz*dz;
                if (r2 > 3.24f*crater.z*crater.z) continue;
                float azimuth = Mathf.Atan2(dz,dx);
                float t = Mathf.Sqrt(r2)/crater.z;
                float debris = Mathf.PerlinNoise(x*.065f+12,z*.065f+24);
                t *= 1 + .058f*Mathf.Sin(azimuth*3) + .032f*Mathf.Cos(azimuth*7) + .06f*(debris-.5f);
                float rim = Mathf.Exp(-Mathf.Pow((t-1.02f)/.14f,2));
                float bowl = 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,1,t));
                float peak = crater.z > 100 ? .26f*Mathf.Exp(-t*t*38) : 0;
                float rays = Mathf.Pow(.5f+.5f*Mathf.Sin(azimuth*19+debris*2),4)
                    * Mathf.Max(0,1-Mathf.Abs(t-1.16f)*2.6f);
                h += crater.w * (peak - bowl + rim*(.19f+.18f*debris) + .11f*rays);
            }
            if (flatCenter)
            {
                float distance = Mathf.Sqrt(x*x+z*z);
                float apron = Mathf.Min(distance-38, Mathf.Max(Mathf.Abs(x)-84,Mathf.Abs(z-108)-58));
                h *= Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,48,apron));
                for (int i = 0; i < 3; i++)
                {
                    Vector3 site = HabitatSite(i);
                    float edge = Mathf.Max(Mathf.Abs(x-site.x)-31,Mathf.Abs(z-site.z)-33);
                    h *= Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,50,edge));
                }
            }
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
                    float height = LunarHeight(px + sample.x, pz + sample.y, flatCenter);
                    if (size > 5000 && Mathf.Max(Mathf.Abs(px),Mathf.Abs(pz)) < 800)
                        height = -70; // Keep distant scenery below the playable crater floors.
                    // Use local coordinates so the offset noise tiles bend along the same horizon.
                    float beyondPort = Mathf.Max(0, Mathf.Sqrt(px*px + pz*pz) - 350f);
                    vertices[z * n + x] = new Vector3(px, height - beyondPort*beyondPort / 10500f, pz);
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
            terrainMeshes.Add(mesh);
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

        void ScatterEjecta(MeshCollider terrain)
        {
            var rng = new System.Random(3407);
            float Sample() => (float)rng.NextDouble();
            var forms = new Mesh[7];
            var gravel = new System.Collections.Generic.List<Vector3>();
            var indices = new System.Collections.Generic.List<int>();
            var basalt = MakeMaterial("Impact breccia",new Color(.14f,.135f,.14f));
            basalt.SetFloat("_Smoothness",.09f);
            basalt.enableInstancing = true;
            for (int i = 0; i < 560; i++)
            {
                var basin = LunarCraters[i % LunarCraters.Length];
                float angle = Sample()*Mathf.PI*2;
                float radius = basin.z*(.88f+Sample()*.65f);
                float x = i < 350 ? basin.x+Mathf.Cos(angle)*radius : Sample()*570-285;
                float z = i < 350 ? basin.y+Mathf.Sin(angle)*radius : Sample()*570-285;
                if (Mathf.Abs(x)<86 && z > -46 && z < 172) continue;
                bool nearBase = false;
                for (int j = 0; j < 3; j++)
                {
                    var site = HabitatSite(j);
                    if (Mathf.Abs(site.x-x)<34 && Mathf.Abs(site.z-z)<36) nearBase = true;
                }
                if (nearBase) continue;
                var ray = new Ray(LunarOrigin+new Vector3(x,80,z),Vector3.down);
                if (!terrain.Raycast(ray,out var hit,180)) continue;
                float size = .28f + Mathf.Pow(Sample(),2)*(i < 350 ? 8 : 2);
                int variant = i % forms.Length;
                var rock = Block("Impact ejecta", hit.point-LunarOrigin, new Vector3(size,size*.72f,size*1.14f),basalt,PrimitiveType.Sphere);
                var filter = rock.GetComponent<MeshFilter>();
                if (!forms[variant])
                {
                    var mesh = Instantiate(filter.sharedMesh);
                    var vertices = mesh.vertices;
                    for (int v = 0; v < vertices.Length; v++)
                    {
                        var p = vertices[v];
                        float noise = Mathf.PerlinNoise(variant*5+p.x*4+p.y,p.z*4-p.y*2+9);
                        vertices[v] = p*(.63f+.8f*noise);
                    }
                    mesh.vertices = vertices;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    forms[variant] = mesh;
                    terrainMeshes.Add(mesh);
                }
                filter.sharedMesh = forms[variant];
                rock.localRotation = Quaternion.Euler(Sample()*45,Sample()*360,Sample()*30);
                rock.GetComponent<Collider>().enabled = false;
                if (size > 1.3f) rock.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                // Batch the smaller fragments. Keep their long axes roughly radial to the impact.
                for (int j=0; j<13; j++)
                {
                    float along = (Sample()-.5f)*22;
                    float across = (Sample()-.5f)*7;
                    float px = x + along*Mathf.Cos(angle) - across*Mathf.Sin(angle);
                    float pz = z + along*Mathf.Sin(angle) + across*Mathf.Cos(angle);
                    if (!terrain.Raycast(new Ray(LunarOrigin+new Vector3(px,80,pz),Vector3.down),out var chip,180)) continue;
                    float r = .08f + Sample()*Sample()*Mathf.Min(.86f,size*.4f);
                    Vector3 center = chip.point - LunarOrigin;
                    int first = gravel.Count;
                    gravel.Add(center + Vector3.up*r*.87f);
                    for (int k=0; k<5; k++)
                    {
                        float a = angle+k*Mathf.PI*.4f;
                        gravel.Add(center + new Vector3(Mathf.Cos(a),-.32f,Mathf.Sin(a)*.75f)*r*(.7f+Sample()));
                        indices.Add(first);
                        indices.Add(first+1+(k+1)%5);
                        indices.Add(first+1+k);
                    }
                }
            }
            var chips = new Mesh {name="Lunar impact fragments"};
            terrainMeshes.Add(chips);
            chips.SetVertices(gravel);
            chips.SetTriangles(indices,0);
            chips.RecalculateNormals();
            var rubble = new GameObject("Radial debris fields");
            rubble.transform.SetParent(district,false);
            rubble.AddComponent<MeshFilter>().sharedMesh = chips;
            rubble.AddComponent<MeshRenderer>().sharedMaterial = basalt;
        }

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
                    material.SetFloat("_Storms", 1f);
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
            sphere.GetComponent<Collider>().enabled = false;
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

        (Transform gate, Transform panel) BuildSurfaceGeometry(bool departure)
        {
            BeginSegment("Mission 03 · Lunar surface · " + (departure ? "launch pad" : "landing pad"));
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
            var terrain = BuildLunarTerrain(Vector3.zero, 1600f, 400, Vector2.zero, true, stone, true);
            Physics.SyncTransforms();
            ScatterEjecta(terrain.GetComponent<MeshCollider>());

            // Landing pad with edge lights.
            var landingPad = Block("Landing pad", new Vector3(0f, 0f, 0f), new Vector3(70f, .1f, 70f), steel, PrimitiveType.Cylinder);
            // Unity's primitive cylinder uses a capsule. A wide, thin pad would otherwise
            // have a much taller collision volume than its rendered surface.
            landingPad.GetComponent<Collider>().enabled = false;
            landingPad.gameObject.AddComponent<MeshCollider>().sharedMesh = landingPad.GetComponent<MeshFilter>().sharedMesh;
            for (int i = 0; i < 3; i++)
            {
                var ring = new GameObject("Landing circle").AddComponent<LineRenderer>();
                ring.transform.SetParent(district,false);
                ring.sharedMaterial = i == 1 ? amber : steel;
                ring.loop = true;
                ring.useWorldSpace = false;
                ring.startWidth = ring.endWidth = .16f;
                ring.positionCount = 64;
                for (int j=0;j<64;j++)
                {
                    float theta = j*Mathf.PI/32;
                    ring.SetPosition(j, new Vector3(-16+i*16+6*Mathf.Cos(theta),.125f,-6+6*Mathf.Sin(theta)));
                }
            }
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var lamp = Block("Pad edge light", new Vector3(Mathf.Cos(a) * 33f, .18f, Mathf.Sin(a) * 33f),
                    new Vector3(.7f, .2f, .7f), cyan);
                lamp.GetComponent<Collider>().enabled = false;
            }

            for (int i = 0; i < 3; i++)
                ParkJet(new[] { "Maxime's craft", "Maximus's craft", "Kai's craft" }[i],
                    new Vector3(-16f + i * 16f, .1f, -6f));

            // Colony exterior: pressure hull, habitat domes, masts, cargo.
            // Leave a real opening behind the sliding door and a recessed inner pressure seal.
            for (int side = -1; side <= 1; side += 2)
            {
                Block("Colony pressure hull", new Vector3(side*40,9,140), new Vector3(70,18,40), dark);
                Block("Airlock floor strip", new Vector3(side*3,.025f,125), new Vector3(.13f,.05f,10), cyan);
                Block("Inner seal marker", new Vector3(side*3.5f,3,129.8f), new Vector3(.16f,6,.12f), amber);
            }
            Block("Airlock canopy", new Vector3(0,12.5f,140), new Vector3(10,11,40), dark);
            if (departure) Block("Inner pressure seal", new Vector3(0,3.5f,145), new Vector3(10,7,30), steel);
            else BuildSpaceportLobby();
            SurfaceLight(new Vector3(0,5,125), new Color(.35f,.83f,1f), 12f, 4f);
            for (int i = -2; i < 2; i++)
                Block("Habitat dome", new Vector3(i * 30f + 15f + (i<0?-5f:5f), 2f, 132f), new Vector3(24f, 14f, 24f), steel, PrimitiveType.Sphere);
            Block("Market gallery", new Vector3(0,11.6f,119.4f), new Vector3(150,2.4f,1.3f), steel);
            for (int bay = -12; bay <= 12; bay++)
            {
                float x = bay*6;
                Block("Recessed glazing",new Vector3(x,11.6f,118.68f),new Vector3(5.5f,1.75f,.2f),dark);
                Block("Gallery light",new Vector3(x,12.28f,118.55f),new Vector3(5.1f,.12f,.1f),bay%5 == 0 ? amber : cyan);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int bay = 0; bay < 7; bay++)
                {
                    float x = side*(11+bay*9.8f);
                    for (int level = 0; level < 2; level++)
                        OrbitalAirlock.FitVisual(district,"Wall12",new Vector3(x,2.58f+level*5.15f,119.55f),
                            new Vector3(9.7f,5.1f,.87f),Quaternion.identity);
                    OrbitalAirlock.FitVisual(district,"Wall12",new Vector3(x,15.4f,119.55f),
                        new Vector3(9.7f,5,.87f),Quaternion.identity);
                    Block("Panel support", new Vector3(x+side*4.85f,9,119), new Vector3(.35f,18,1.25f),steel);
                }
                for (int pipe=0;pipe<3;pipe++)
                {
                    float x = side*(7.4f+pipe*.85f);
                    Block("Pressure riser",new Vector3(x,5,118.64f), new Vector3(.64f,5,.64f),
                        pipe == 0 ? steel : dark,PrimitiveType.Cylinder);
                    for(int band=1;band<=3;band++)
                        Block("Pipe clamp",new Vector3(x,band*2.7f,118.64f),new Vector3(.75f,.095f,.75f),steel,PrimitiveType.Cylinder);
                }
            }
            for (int i = -1; i <= 1; i++)
            {
                var stack = Block("Heat exchanger stack", new Vector3(i*46,21,145), new Vector3(3,3,3), steel, PrimitiveType.Cylinder);
                for (int j = 0; j < 3; j++)
                    Block("Stack collar", stack.localPosition + Vector3.up*(j*1.35f), new Vector3(3.35f,.13f,3.35f), dark, PrimitiveType.Cylinder);
                Block("Exhaust throat",stack.localPosition + Vector3.up*3.03f,new Vector3(2.56f,.05f,2.56f),dark,PrimitiveType.Cylinder);
                AddVacuumVent(stack.localPosition + Vector3.up*2.7f);
            }

            // Ports are recessed into the side walls. Keep the centre clear for the gate.
            for(int side=-1;side<=1;side+=2)
            {
                Block("Dock intercom",new Vector3(side*5.7f,1.42f,118.4f),new Vector3(.65f,1.08f,.48f),dark);
                Block("Cycle indicator",new Vector3(side*5.7f,1.58f,118.13f),new Vector3(.47f,.33f,.08f),cyan);
                for(int bay=0;bay<6;bay++)
                {
                    float x=side*(11f+bay*11);
                    Block("Bay power conduit",new Vector3(x,5.7f,118.35f),new Vector3(8.7f,.09f,.12f),bay==0?amber:cyan);
                    if (FAHQuality.Enabled && FAHQuality.Level>=FAHQuality.Tier.High && bay%2==0)
                        SurfaceLight(new Vector3(x,5.3f,116),new Color(.44f,.67f,1),8,2);
                }
            }
            // Pressure gate and controls.
            Block("Gate pillar L", new Vector3(-5.6f, 3.75f, 118.8f), new Vector3(1.4f, 7.5f, 1.8f), steel);
            Block("Gate pillar R", new Vector3(5.6f, 3.75f, 118.8f), new Vector3(1.4f, 7.5f, 1.8f), steel);
            Block("Gate lintel", new Vector3(0f, 7.7f, 118.8f), new Vector3(12.6f, 1.2f, 1.8f), steel);
            var gate = PressureDoor("Pressure gate door", new Vector3(0,0,119.3f), 10, 7);
            for (int side = -1; side <= 1; side += 2)
                Block("Airlock guide", new Vector3(side*4.65f,3.4f,118f), new Vector3(.11f,6.8f,.12f), cyan);
            Sign("PRESSURE GATE  ·  INDUSTRIAL MARKET", new Vector3(0f, 9.6f, 118f));
            var panel = new GameObject("Market airlock").transform;
            panel.SetParent(district, false);
            panel.localPosition = new Vector3(0,1.3f,117);
            SurfaceLight(new Vector3(0f, 9f, 112f), new Color(.7f, .9f, 1f), 55f, 6f);
            SurfaceLight(new Vector3(0f, 9f, -12f), new Color(.7f, .9f, 1f), 45f, 4f);

            // Sunlight low on the horizon for long shadows, blue earthshine fill, real Earth in the sky.
            var sun = new GameObject("Lunar sunlight").AddComponent<Light>();
            sun.transform.SetParent(district, false);
            sun.transform.rotation = Quaternion.Euler(24f, -38f, 0f);
            sun.type = LightType.Directional; sun.intensity = 1.9f; sun.shadows = LightShadows.Hard;
            var fill = new GameObject("Earthshine").AddComponent<Light>();
            fill.transform.SetParent(district, false);
            fill.transform.rotation = Quaternion.Euler(30f, 142f, 0f);
            fill.type = LightType.Directional; fill.color = new Color(.31f, .43f, .70f); fill.intensity = .4f;
            MakeEarth(new Vector3(-380f, 210f, 900f), 210f);
            DressLunarCity(sun);
            return (gate, panel);
        }

        static bool Raid(Phase phase) => phase is Phase.Survey or Phase.Uplink or Phase.Power or Phase.Evacuation;
        static bool Exterior(Phase phase) => Raid(phase) || phase is Phase.Surface or Phase.Launch;
        static Vector3 RaidPoint(Phase phase) => phase switch
        {
            Phase.Survey => HabitatSite(0)+new Vector3(0,1.4f,3.35f),
            Phase.Uplink => HabitatSite(1)+new Vector3(0,7.4f,-4),
            Phase.Power => HabitatSite(2)+new Vector3(0,1.4f,3.35f),
            _ => new Vector3(0,.8f,-11.5f)
        };

        Transform raidGate, raidPanel;
        bool defendersDeployed;
        void StartRaidLeg(Phase phase)
        {
            if (checkpoint.phase != phase) checkpoint.encounterCleared = false;
            checkpoint.phase=phase;
            defendersDeployed=checkpoint.encounterCleared || phase==Phase.Evacuation;
            if (phase==Phase.Evacuation && raidGate && raidPanel)
                SetInteraction("Cycle the pressure gate",()=>StartCoroutine(CycleGate(raidGate)),raidPanel,7f,()=>!cyclingGate);
            if (objective) Destroy(objective.gameObject);
            var point=RaidPoint(phase);
            string action=phase switch
            {
                Phase.Survey => "Extract signed manifest",
                Phase.Uplink => "Transmit from Tycho roof",
                Phase.Power => "Disable Faraday jammer",
                _ => "Board the formation and launch"
            };
            objective=new GameObject(action).transform;
            objective.SetParent(district,false);
            objective.localPosition=point;
            if (phase==Phase.Uplink)
            {
                Block("Relay mast",point+new Vector3(0,1,1),new Vector3(.35f,4,.35f),steel);
                for(int i=0;i<3;i++) Block("Relay band",point+new Vector3(0,2+i*.34f,1),
                    new Vector3(.85f,.08f,.85f),cyan,PrimitiveType.Cylinder);
            }
            SurfaceLight(point+Vector3.up,cyan.color,7,5);
            Say(phase switch
            {
                Phase.Survey => "NAOMI  I'm clear. Kepler has the original. Get inside and pull the signed record.",
                Phase.Uplink => "VOSS  These are fleet orders. Jet up to Tycho's roof and beam them to Mars.",
                Phase.Power => "KAI  Faraday is jamming our launch codes. Break the mech line and shut it down!",
                _ => "MAXIME  Flight controls are back. Race you to the apron."
            });
            SetInteraction(action,() =>
            {
                if (!FreeRoamSession.MissionThreeComplete)
                {
                    if (phase == Phase.Survey) session.Reward(Milestone.Evidence);
                    if (phase == Phase.Evacuation) session.Reward(Milestone.Evacuation);
                }
                if (phase==Phase.Survey) checkpoint.ledgerReceived=true;
                if (phase==Phase.Evacuation) Enter(Phase.Escape);
                else StartRaidLeg(phase==Phase.Survey ? Phase.Uplink : phase==Phase.Uplink ? Phase.Power : Phase.Evacuation);
            },objective,3.6f,()=>defendersDeployed && (phase!=Phase.Uplink || player.transform.position.y>LunarOrigin.y+6));
            session.SaveNow();
        }

        void UpdateRaid()
        {
            if (defendersDeployed || player.IsDead || !objective ||
                (objective.position-player.transform.position).sqrMagnitude>48*48) return;
            defendersDeployed=true;
            var phase=checkpoint.phase;
            if (phase==Phase.Evacuation) return;
            var site=HabitatSite(phase==Phase.Survey ? 0 : phase==Phase.Uplink ? 1 : 2);
            if (phase==Phase.Power) Spawn("Faraday siege mech",site+new Vector3(0,.05f,-16),false,false,true);
            for (int i=0;i<(phase==Phase.Uplink ? 4 : 2);i++)
            {
                bool air=phase!=Phase.Survey;
                var p=site+new Vector3((i%2==0 ? -1 : 1)*(5+i),air ? 8.5f : .06f,air ? -10+i*4 : -5);
                Spawn(air ? "Relay drone" : "Archive rifleman",p,air,false,false);
            }
            Say(phase==Phase.Survey ? "KAI  Riflemen inside Kepler!" : phase==Phase.Power ?
                "MAXIME  Bait the mech into firing. Shoot the core while it cools!" : "KAI  Drones above the array!");
        }

        void BuildLunarSurface(bool departure)
        {
            var (gate,panel) = BuildSurfaceGeometry(departure);
            if (!departure)
            {
                marketGate = gate;
                SetInteraction("Cycle the pressure gate", OpenMarketGate, panel, 15f, () => !cyclingGate);
            }

            if (departure)
            {
                objective = new GameObject("Maximus's jet").transform;
                objective.SetParent(district, false);
                objective.localPosition = new Vector3(0,.8f,-11.5f);
                SetInteraction("Board the formation and launch", () => Enter(Phase.Escape), objective, 5f);
                Say("VOSS  I have the first transmission. Your return route is marked. Board your craft.");
            }
            else
            {
                objective = panel;
                Say("VOSS  Touchdown confirmed. The industrial market is beyond the pressure gate.");
            }

            Physics.SyncTransforms();
            session.MoveMoonPlayer(LunarOrigin + new Vector3(8f, .18f, -20f), Quaternion.identity);
            player.GetComponent<Health>().Restore(player.GetComponent<Health>().MaxHealth);
            BuildParty();
            kai.localPosition = new Vector3(10,.12f,-19);
            max.localPosition = new Vector3(6,.12f,-19);
            if (InSpaceport) ArriveInLobby();
        }

#if UNITY_EDITOR
        // Exercise the runtime meshes without entering Play Mode or touching the campaign save.
        public static string CheckLunarGeometry(Action<Transform> inspect = null)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Run the geometry check in Edit Mode.");
            var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Lunar geometry check");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,preview);
            var mission = root.AddComponent<MoonMission>();
            try
            {
                var (gate, _) = mission.BuildSurfaceGeometry(true);
                Physics.SyncTransforms();
                var report = new System.Text.StringBuilder();
                foreach (var door in mission.surfaceDoors) CheckDoor(door.door);
                CheckDoor(gate);
                void CheckDoor(Transform door)
                {
                    var visible = door.GetComponentInChildren<MeshRenderer>().bounds;
                    var collision = door.GetComponent<BoxCollider>().bounds;
                    report.AppendLine($"{door.name} base {visible.min.y-LunarOrigin.y:F3}, width {visible.size.x:F2}, height {visible.size.y:F2}");
                    if ((visible.center-collision.center).magnitude > .1f ||
                        Mathf.Abs(visible.size.y-collision.size.y) > .05f || Mathf.Abs(visible.size.x-collision.size.x) > .05f)
                        throw new InvalidOperationException(report.ToString());
                }
                var jet = mission.district.Find("Maximus's craft").GetComponentInChildren<MeshCollider>();
                var ray = new Ray(jet.bounds.center + Vector3.up*5,Vector3.down);
                bool hitHull = jet.Raycast(ray,out _,10);
                report.AppendLine($"Jet {jet.bounds.size} hull hit {hitHull}");
                if (!hitHull) throw new InvalidOperationException(report.ToString());
                var terrain = mission.district.GetComponentInChildren<MeshCollider>();
                int grounded = 0;
                foreach (var unit in mission.district.GetComponentsInChildren<MarsRenewableEnergy>())
                {
                    var down = new Ray(unit.transform.position+Vector3.up*2, Vector3.down);
                    if (terrain.Raycast(down,out var hit,4) && Mathf.Abs(hit.distance-2)<.05f) grounded++;
                }
                report.AppendLine($"Grounded solar arrays {grounded}/9");
                if (grounded != 9) throw new InvalidOperationException(report.ToString());
                if (inspect != null)
                {
                    mission.checkpoint = new Checkpoint { phase = Phase.Surface };
                    mission.BuildParty();
                    mission.kai.localPosition = new Vector3(-1,.11f,-19);
                    mission.max.localPosition = new Vector3(1,.11f,-19);
                    foreach (var actor in new[] { mission.kai, mission.max })
                    {
                        actor.localRotation = Quaternion.Euler(0,180,0);
                        var suit = actor.GetComponentInChildren<FAHPlayerSpacesuit>();
                        bool fitted = suit && suit.PreviewFit();
                        string expected = actor == mission.kai ? "Kai · head and neck" : "head_01";
                        bool visible = Array.Exists(actor.GetComponentsInChildren<SkinnedMeshRenderer>(),
                            skin => skin.enabled && !skin.forceRenderingOff && skin.sharedMesh && skin.sharedMesh.name == expected);
                        report.AppendLine(actor.name + " pressure garment " + fitted + ", face " + visible);
                        if (!fitted || !visible) throw new InvalidOperationException(report.ToString());
                    }
                    foreach (var vent in mission.district.GetComponentsInChildren<ParticleSystem>())
                        if (vent.name == "Pressurization discharge") vent.Simulate(3f);
                    inspect(mission.district);
                }
                return report.ToString();
            }
            finally
            {
                foreach (var mesh in mission.terrainMeshes) if (mesh) DestroyImmediate(mesh);
                foreach (var mat in mission.materials) if (mat) DestroyImmediate(mat);
                foreach (var avatar in mission.avatars.Values) if (avatar) DestroyImmediate(avatar);
                mission.avatars.Clear();
                mission.terrainMeshes.Clear();
                mission.materials.Clear();
                mission.district = null;
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
            }
        }
#endif

        bool cyclingGate;
        Transform marketGate;

        void OpenMarketGate()
        {
            if (marketGate && !cyclingGate && !player.IsDead && checkpoint.phase == Phase.Surface)
                StartCoroutine(CycleGate(InSpaceport ? lobbyDoor : marketGate));
        }

        void CheckMarketApproach(Vector3 local)
        {
            if (checkpoint.phase != Phase.Surface || InSpaceport || !marketGate || cyclingGate || !input || !input.CanProcessInput()) return;
            Vector3 offset = local - marketGate.localPosition;
            if (Mathf.Abs(offset.x) < 5f && Mathf.Abs(offset.z) < 9f && offset.y > -1f && offset.y < 6f)
                OpenMarketGate();
        }

        System.Collections.IEnumerator CycleGate(Transform gate)
        {
            cyclingGate = true;
            Physics.SyncTransforms();
            Say("Pressure equalizing · industrial market");
            Vector3 closed = gate.localPosition;
            for (float time = 0; time < 1.6f; time += Time.deltaTime)
            {
                if (!gate || !cyclingGate || player.IsDead || !gate.gameObject.activeInHierarchy)
                {
                    if (gate) gate.localPosition = closed;
                    cyclingGate = false;
                    yield break;
                }
                gate.localPosition = closed + Vector3.up * Mathf.SmoothStep(0, 7.1f, time / 1.6f);
                yield return null;
            }
            if (gate && cyclingGate && !player.IsDead && gate.gameObject.activeInHierarchy)
                Enter(checkpoint.phase is Phase.Launch or Phase.Evacuation ? Phase.MarketReturn : Phase.Market);
            cyclingGate = false;
        }

        void ParkJet(string title, Vector3 point)
        {
            var craft = Fighter(title, point, steel);
            // Imported craft use different pivots and aspect ratios. Keep the apron aisle clear.
            var bounds = new Bounds();
            bool found = false;
            foreach (var part in craft.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.enabled) continue;
                if (!found) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
                found = true;
            }
            if (found)
            {
                float scale = Mathf.Min(1f, 7.5f / Mathf.Max(.01f, bounds.size.x),
                    6f / Mathf.Max(.01f, bounds.size.z));
                var foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                craft.localScale *= scale;
                craft.position = district.TransformPoint(point) - (foot - craft.position) * scale;
            }
            if (checkpoint?.phase == Phase.Departure && found)
            {
                // One smooth, grounded hull. Concave landing gear and low wing meshes
                // otherwise leave a crouch-height trap between the apron and the belly.
                var hull=craft.gameObject.AddComponent<BoxCollider>();
                var body=new Bounds();
                bool first=true;
                foreach (var part in craft.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!part.enabled) continue;
                    if (first) body=part.bounds; else body.Encapsulate(part.bounds);
                    first=false;
                }
                hull.center=craft.InverseTransformPoint(body.center);
                hull.size=body.size/craft.lossyScale.x;
                return;
            }
            foreach (var filter in craft.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                // The imported fighter is one static mesh. Preserve the open space underneath its wings.
                if (filter.TryGetComponent<Collider>(out var existing) && existing.enabled) continue;
                var hull = filter.gameObject.AddComponent<MeshCollider>();
                hull.sharedMesh = filter.sharedMesh;
            }
        }

        Transform PressureDoor(string title, Vector3 foot, float width, float height)
        {
            var root = new GameObject(title).transform;
            root.SetParent(district, false);
            root.localPosition = foot;
            var upright = Quaternion.Euler(0,0,90);
            if (!OrbitalAirlock.FitVisual(root, "Door", Vector3.up*(height*.5f), new Vector3(width,height,.32f),upright))
                Block("Pressure seal", foot + Vector3.up*height*.5f, new Vector3(width,height,.25f),steel).SetParent(root,true);
            OrbitalAirlock.FitVisual(district,"DoorFrame",foot + Vector3.up*(height*.5f),new Vector3(width*1.1f,height*1.09f,.65f),upright);
            // Cover the reversed lettering on the inside with an upright interior sign.
            var back = Block("Interior pressure seal",foot + new Vector3(0,height*.5f,.19f),
                new Vector3(width-.08f,height-.08f,.06f),steel);
            back.GetComponent<Collider>().enabled = false;
            back.SetParent(root,true);
            var label = Sign("THE ARK",foot + new Vector3(0,height*.5f,.235f));
            label.localRotation = Quaternion.Euler(0,180,0);
            label.SetParent(root,true);
            var barrier = root.gameObject.AddComponent<BoxCollider>();
            barrier.center = Vector3.up * (height * .5f);
            barrier.size = new Vector3(width,height,.32f);
            return root;
        }

        readonly System.Collections.Generic.List<(Transform door, Vector3 foot)> surfaceDoors = new();

        void UpdateSurfaceDoors()
        {
            Vector3 local = player.transform.position - LunarOrigin;
            foreach (var (door, foot) in surfaceDoors)
            {
                var delta = local - foot;
                bool nearby = Mathf.Abs(delta.x) < 3.6f && Mathf.Abs(delta.z) < 5f && Mathf.Abs(delta.y) < 3.2f;
                door.localPosition = Vector3.MoveTowards(door.localPosition, foot + Vector3.up * (nearby ? 3.6f : 0f), 5f * Time.deltaTime);
            }
        }

        void DressLunarCity(Light sun)
        {
            MarsRenewableEnergy array = null;
            foreach (var unit in FindObjectsByType<MarsRenewableEnergy>(FindObjectsInactive.Include))
                if (unit.SolarPivot && !unit.transform.IsChildOf(transform)) { array = unit; break; }

            string[] facilities = { "KEPLER  /  SURVEY", "TYCHO  /  OPERATIONS", "FARADAY  /  POWER" };
            for (int i = 0; i < facilities.Length; i++)
            {
                var site = HabitatSite(i);
                BuildHabitat(site, facilities[i], i);
                if (!array) continue;
                for (int j = -1; j <= 1; j++)
                {
                    var stand = Instantiate(array, district, false);
                    stand.name = "Lunar solar array";
                    stand.transform.localPosition = site + new Vector3(j*16,0,24);
                    stand.transform.localRotation = Quaternion.identity;
                    stand.Sun = sun;
                    stand.SolarPivot.localRotation = Quaternion.Euler(28,0,0);
                    stand.gameObject.SetActive(true);
                    var mast = stand.gameObject.AddComponent<CapsuleCollider>();
                    mast.center = Vector3.up*1.35f;
                    mast.height = 2.7f;
                    mast.radius = .21f;
                    var frame = stand.SolarPivot.gameObject.AddComponent<BoxCollider>();
                    frame.size = new Vector3(10,.35f,5);
                }
            }
            for (int i = -3; i <= 3; i++)
            {
                float x = i*22;
                if (i != 0) Block("Pressure hull rib", new Vector3(x,9,119.7f),new Vector3(.65f,17,.5f),steel);
                Block("Service trunk",new Vector3(x,17.8f,130),new Vector3(1.7f,1.1f,19),steel);
            }
            AddLunarTraffic(new Vector3(0,55,210), 210, 4);
        }

        static Vector3 HabitatSite(int i) => new Vector3((i-1)*230,0,i == 1 ? 315 : 240);

        void BuildHabitat(Vector3 site, string label, int index)
        {
            // One continuous walkable floor per facility, with a threshold flush to the graded site.
            Transform Part(string name, float x, float y, float z, float w, float h, float d, Material skin) =>
                Block(name, site + new Vector3(x,y,z), new Vector3(w,h,d), skin);
            FitStation(site,index);
            Part("Foundation",0,-1.45f,0,36,3,24,dark);
            Part("Rear bulkhead",0,3,11.7f,36,6,.6f,steel);
            Part("Ceiling",0,6.1f,0,36,.4f,24,dark);
            if (index == 1)
            {
                Sign("TYCHO   /   ROOF RELAY", site + new Vector3(0,4.4f,11.25f));
                Sign("EVA PACK   /   ASCEND OUTSIDE", site + new Vector3(0,3.45f,11.25f));
                SurfaceLight(site + new Vector3(0,4.7f,-6),new Color(.72f,.88f,1f),18,7);
                SurfaceLight(site + new Vector3(0,4.7f,7),new Color(.72f,.88f,1f),18,7);
            }
            Part("Entrance lintel",0,4.7f,-11.7f,4,2.6f,.6f,steel);
            Part("Airlock awning",0,4.2f,-13,7,.28f,4,dark);
            Part("Entry light",0,4,-14.8f,6,.12f,.1f,cyan);
            Sign(label,site + new Vector3(0,5.15f,-12.1f));
            if (index == 1) Sign("ROOF RELAY   /   EVA PACK",site + new Vector3(0,4.65f,-12.26f));
            var door = PressureDoor(label + " airlock", site + new Vector3(0,.05f,-11.7f),4,3.4f);
            surfaceDoors.Add((door,door.localPosition));
            SurfaceLight(site + new Vector3(0,3.7f,-14),new Color(.44f,.83f,1),12,3);
            SurfaceLight(site + new Vector3(0,4.2f,-8),new Color(.72f,.87f,1),12f,4f);
            Part("Airlock threshold",0,.055f,-11.2f,3.9f,.01f,.14f,cyan);
            var terminal = Resources.Load<GameObject>("WorldAdditions/scifi-computer");
            var display = Resources.Load<GameObject>("WorldAdditions/scifi-display-earth");
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Side bulkhead",side*17.7f,3,0,.6f,6,24,steel);
                Part("Front sill",side*10,1,-11.7f,16,2,.6f,steel);
                Part("Front fascia",side*10,5,-11.7f,16,2,.6f,steel);
                var pane = Part("Observation window",side*10,3,-11.7f,16,2,.16f,dark);
                pane.GetComponent<Renderer>().enabled = false;
                for (int bay = 0; bay <= 4; bay++)
                {
                    float x = side*(2.15f+bay*3.9f);
                    Part("Window mullion",x,3,-11.95f,.25f,6,.55f,dark);
                    Part("Roof reinforcement",x,6.4f,0,.36f,.3f,24,steel);
                }
                Part("Roof conduit",side*11,6.6f,0,1.1f,.42f,21,steel);
                Part("Entry strip",side*2.15f,1.7f,-12.26f,.11f,3.3f,.11f,cyan);
                Part("Task lighting",side*8,5.76f,0,.4f,.12f,19,cyan);
                SurfaceLight(site + new Vector3(side*8,4.9f,0),index == 2 ? new Color(1,.73f,.45f) : new Color(.8f,.9f,1),20,6);
                for (int j = -1; j <= 1; j++)
                {
                    float x = side*(index == 1 ? 7 : 12);
                    float z = j*6;
                    Part("Equipment bench",x,.55f,z,4,1,1.6f,dark);
                    if (terminal) DisplayModel(terminal,"Diagnostic station", site + new Vector3(x,1.05f,z),.94f);
                    OrbitalAirlock.FitVisual(district,"Wall12",site + new Vector3(side*(3+(j+1)*5.75f),3,11.3f),
                        new Vector3(5.7f,5.8f,.3f),Quaternion.identity);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int bay = 0; bay < 3; bay++)
                {
                    OrbitalAirlock.FitVisual(district,"Wall12",site+new Vector3(side*18.15f,3,8*bay-8),
                        new Vector3(.5f,5.9f,7.9f),Quaternion.Euler(0,side*90,0));
                    OrbitalAirlock.FitVisual(district,"Wall12",site+new Vector3(side*(4.7f+bay*5.25f),1,-12.1f),
                        new Vector3(5.1f,1.9f,.3f),Quaternion.identity);
                }
                Part("Fascia rail",side*10,5.95f,-12.2f,16,.22f,.45f,dark);
                Part("Window gasket",side*10,4,-12.2f,16,.18f,.45f,dark);
                Part("Navigation light",side*16,5.42f,-12.17f,2.4f,.12f,.18f,index == 2 ? amber : cyan);
                for (int bay = 0; bay < 2; bay++)
                {
                    var p = site + new Vector3(side*15,7.66f,bay*5);
                    Block("Roof heat exchanger",p,new Vector3(3.2f,1.35f,3.2f),steel,PrimitiveType.Cylinder);
                    Block("Radiator cap",p+Vector3.up*1.35f,new Vector3(3.3f,.16f,3.3f),dark,PrimitiveType.Cylinder);
                }
            }
            Part("Central console",0,.58f,5,4,1.06f,3,steel);
            if (index == 1 && display) DisplayModel(display,"Orbital telemetry",site+new Vector3(0,1.11f,5),2.6f);
            else for (int i = -1; i <= 1; i++)
            {
                var unit = Block(index == 0 ? "Sample canister" : "Power cell",site+new Vector3(i,1.8f,5),
                    new Vector3(.65f,.7f,.65f),steel,PrimitiveType.Cylinder);
                Block("Status band",unit.localPosition,new Vector3(.68f,.08f,.68f),index == 0 ? cyan : amber,PrimitiveType.Cylinder);
            }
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
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f,4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f,4.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.7f,2.7f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
            main.startColor = new Color(.76f,.83f,.92f,.38f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            var shape = vent.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .65f;
            shape.angle = 9f;
            var emission = vent.emission;
            emission.rateOverTime = 16;
            var size = vent.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.55f,1,3.4f));
            var fade = vent.colorOverLifetime;
            fade.enabled = true;
            var ramp = new Gradient();
            ramp.SetKeys(new[] { new GradientColorKey(Color.white,0),new GradientColorKey(Color.gray,1) },
                new[] {new GradientAlphaKey(0,0),new GradientAlphaKey(.85f,.15f),new GradientAlphaKey(0,1)});
            fade.color = ramp;
            var noise = vent.noise;
            noise.enabled = true;
            noise.strength = .62f;
            noise.frequency = .35f;
            var smoke = Resources.Load<Material>("LunarVapor");
            if (smoke) vent.GetComponent<ParticleSystemRenderer>().sharedMaterial = smoke;
            if (Application.isPlaying) vent.Play();
        }
    }
}
