using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianSphere
    {
        enum FoodKind { Steak, Pork, Fish }

        const int FoodTextureSize = 512;
        const float GrateTop = .287f;

        readonly List<UnityEngine.Object> grillAssets = new();
        Material coal, smoke, fin, eyeWhite, eyeBlack, bone;

        T Keep<T>(T asset) where T : UnityEngine.Object { grillAssets.Add(asset); return asset; }

        static float Noise(float x, float y) =>
            Mathf.PerlinNoise(x, y) * .65f + Mathf.PerlinNoise(x * 2.7f + 11, y * 2.7f + 5) * .35f;

        static float Band(float value, float width) =>
            1 - Mathf.SmoothStep(0, 1, Mathf.Abs(value - Mathf.Round(value)) / width);

        void BuildGrillMaterials()
        {
            if (coal) return;
            charred = FoodMaterial("Seared beef", FoodKind.Steak, .72f);
            pork = FoodMaterial("Roast pork", FoodKind.Pork, .74f);
            fishSkin = FoodMaterial("Grilled bream", FoodKind.Fish, .72f);
            fin = Finish("Crisped fin", new Color(.2f, .13f, .07f), 0, .35f);
            eyeWhite = Finish("Cooked eye", new Color(.82f, .8f, .7f), 0, .6f);
            eyeBlack = Finish("Pupil", new Color(.02f, .02f, .02f), 0, .7f);
            bone = Finish("Chop bone", new Color(.74f, .63f, .45f), 0, .3f);
            coal = CoalMaterial();

            var smokeShader = Resources.Load<Shader>("GrillSmoke");
            if (smokeShader && smokeShader.isSupported) { smoke = new Material(smokeShader); finishes.Add(smoke); }
        }

        // Albedo plus a normal map, both generated from the same height field.
        Material FoodMaterial(string label, FoodKind kind, float smoothness)
        {
            int size = FoodTextureSize;
            var colors = new Color[size * size];
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float grain = Noise(u * 38, v * 38), patch = Noise(u * 6 + 3, v * 9 + 7);
                    Color c;
                    float h = grain * .35f;
                    float mark;
                    if (kind == FoodKind.Fish)
                    {
                        // v = 0 or 1 is the back, v = .5 the belly.
                        float side = Mathf.Abs(Mathf.Cos(v * Mathf.PI * 2));
                        bool back = Mathf.Cos(v * Mathf.PI * 2) > 0;
                        c = Color.Lerp(new Color(.66f, .62f, .5f), back ? new Color(.17f, .21f, .18f) : new Color(.86f, .78f, .6f), side * side);
                        float row = v * 46, column = u * 52 + (Mathf.FloorToInt(row) & 1) * .5f;
                        float dx = column - Mathf.Floor(column), dy = row - Mathf.Floor(row) - .5f;
                        float rim = Band(Mathf.Sqrt(dx * dx + dy * dy) - .5f, .16f) * (u > .24f ? 1 : 0);
                        c *= 1 - rim * .28f;
                        h += (1 - dx) * .4f * (u > .24f ? 1 : 0);
                        c = Color.Lerp(c, new Color(.62f, .34f, .09f), Mathf.InverseLerp(.42f, .72f, patch));
                        float gill = Band((u - .23f - Mathf.Abs(Mathf.Sin(v * Mathf.PI * 2)) * .035f) * 1.0f, .012f);
                        c *= 1 - gill * .6f; h -= gill * .5f;
                        // Three scored cuts showing pale flesh with scorched lips.
                        float cut = 0;
                        for (int k = 0; k < 3; k++)
                        {
                            float line = u - (.4f + k * .14f) - Mathf.Sin(v * Mathf.PI * 2) * .06f + (grain - .5f) * .012f;
                            if (side < .75f) cut = Mathf.Max(cut, Mathf.Clamp01(1 - Mathf.Abs(line) / .022f));
                        }
                        c = Color.Lerp(c, new Color(.22f, .09f, .025f), Mathf.Clamp01(cut * 2.5f));
                        c = Color.Lerp(c, new Color(.93f, .84f, .68f), Mathf.InverseLerp(.35f, .7f, cut));
                        h -= cut * 1.3f;
                        mark = Band((u + v * .7f) * 6, .11f) * .75f;
                    }
                    else
                    {
                        bool beef = kind == FoodKind.Steak;
                        c = Color.Lerp(beef ? new Color(.36f, .11f, .045f) : new Color(.66f, .32f, .11f),
                            beef ? new Color(.68f, .29f, .11f) : new Color(.96f, .63f, .3f), patch);
                        float vein = Band(Noise(u * 9 + 17, v * 13 + 2) * 5, .08f) * Mathf.InverseLerp(.35f, .6f, Noise(u * 4, v * 4));
                        c = Color.Lerp(c, beef ? new Color(.78f, .55f, .35f) : new Color(.94f, .76f, .5f), vein * .8f);
                        h += vein * .25f + patch * .5f;
                        // Browned fat along one edge of the cut.
                        float fat = Mathf.Clamp01(1 - Mathf.Abs(Mathf.Repeat(v + .5f, 1) - .5f) / (beef ? .06f : .09f) + (patch - .5f));
                        c = Color.Lerp(c, new Color(.83f, .6f, .28f), fat);
                        mark = Band((u * 1.25f + v * 1.9f) * 3.4f + (grain - .5f) * .12f, .13f);
                    }
                    c = Color.Lerp(c, new Color(.09f, .04f, .018f), mark * .82f);
                    c = Color.Lerp(c, new Color(.08f, .035f, .012f), Mathf.InverseLerp(.68f, .9f, Noise(u * 17 + 9, v * 17)) * .7f);
                    c *= .9f + grain * .3f;
                    c.a = 1;
                    colors[y * size + x] = c;
                    height[y * size + x] = h - mark * .45f;
                }

            var bumps = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int left = (x + size - 1) % size, right = (x + 1) % size;
                    int down = (y + size - 1) % size, up = (y + 1) % size;
                    var n = new Vector3((height[y * size + left] - height[y * size + right]) * 3.2f,
                        (height[down * size + x] - height[up * size + x]) * 3.2f, 1).normalized;
                    bumps[y * size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
                }

            var material = Finish(label, Color.white, 0, smoothness);
            material.mainTexture = MakeTexture(label, colors, size, false);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_BumpMap", MakeTexture(label + " normal", bumps, size, true));
            return material;
        }

        Texture2D MakeTexture(string label, Color[] pixels, int size, bool linear)
        {
            var texture = Keep(new Texture2D(size, size, TextureFormat.RGBA32, true, linear));
            texture.name = label;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        Material CoalMaterial()
        {
            const int size = 128;
            var colors = new Color[size * size];
            var glow = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float crack = Band(Noise(u * 7, v * 7) * 4, .13f);
                    colors[y * size + x] = Color.Lerp(new Color(.035f, .028f, .025f), new Color(.3f, .27f, .24f),
                        Mathf.InverseLerp(.55f, .8f, Noise(u * 19, v * 19)));
                    glow[y * size + x] = Color.Lerp(Color.black, new Color(1, .28f, .02f), crack);
                }
            var material = Finish("Glowing charcoal", Color.white, 0, .08f);
            material.mainTexture = MakeTexture("Charcoal", colors, size, false);
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", MakeTexture("Ember cracks", glow, size, false));
            material.SetColor("_EmissionColor", Color.white * 2.6f);
            return material;
        }

        // A closed lofted body. u runs along x, v runs around the cross-section.
        Mesh FoodMesh(FoodKind kind, int seed)
        {
            const int rings = 40, sides = 32;
            var vertices = new Vector3[(rings + 1) * (sides + 1)];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[rings * sides * 6];
            bool fish = kind == FoodKind.Fish;
            float length = fish ? .39f : kind == FoodKind.Steak ? .25f : .23f;
            for (int i = 0; i <= rings; i++)
            {
                float u = i / (float)rings;
                float width, thick;
                if (fish)
                {
                    float body = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, .72f)), .8f);
                    width = Mathf.Max(.072f * body, u > .5f && u < .995f ? .016f : 0);
                    thick = Mathf.Max(.03f * body, u > .5f && u < .995f ? .006f : 0);
                }
                else
                {
                    float edge = Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(Mathf.Abs(2 * u - 1), 3.2f)), .5f);
                    width = (kind == FoodKind.Steak ? .095f : .08f + .025f * u) * edge;
                    thick = (.038f + seed % 3 * .004f) * Mathf.Pow(edge, .5f) * (edge > 0 ? 1 : 0);
                }
                for (int j = 0; j <= sides; j++)
                {
                    float a = j % sides / (float)sides * Mathf.PI * 2;
                    float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                    float ragged = fish ? 1 : .84f + .32f * Noise(seed + u * 3.1f, cos * 1.7f + 4);
                    float lumpy = fish ? 1 : .82f + .36f * Noise(seed * 3 + u * 6, sin * 2 + cos * 2 + 9);
                    int index = i * (sides + 1) + j;
                    vertices[index] = new Vector3((u - .5f) * length,
                        Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), fish ? .95f : .6f) * thick * lumpy,
                        Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), fish ? 1f : .75f) * width * ragged);
                    uvs[index] = new Vector2(u, j / (float)sides);
                }
            }
            int t = 0;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + sides + 1;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                    triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
                }
            var mesh = Keep(new Mesh { name = kind + " cut" });
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Transform MeshPart(Transform parent, string label, Vector3 position, Mesh mesh, Material material)
        {
            var item = new GameObject(label).transform;
            item.SetParent(parent, false);
            item.localPosition = position;
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return item;
        }

        void AddFood(Transform parent, Vector3 grill, FoodKind kind, float x, float z, int seed)
        {
            var at = grill + new Vector3(x, GrateTop + (kind == FoodKind.Fish ? .028f : .034f), z);
            var item = MeshPart(parent, kind.ToString(), at, FoodMesh(kind, seed),
                kind == FoodKind.Fish ? fishSkin : kind == FoodKind.Steak ? charred : pork);
            float turn = (seed % 5 - 2) * 4;
            if (kind == FoodKind.Fish)
            {
                item.localRotation = Quaternion.Euler(0, 90 + turn, 0);
                var tail = Keep(new Mesh { name = "Tail fin" });
                tail.vertices = new[] { new Vector3(.182f, 0, 0), new Vector3(.262f, .004f, .055f),
                    new Vector3(.228f, 0, 0), new Vector3(.262f, .004f, -.055f),
                    new Vector3(.182f, 0, 0), new Vector3(.262f, .004f, .055f),
                    new Vector3(.228f, 0, 0), new Vector3(.262f, .004f, -.055f) };
                tail.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
                tail.RecalculateNormals();
                MeshPart(item, "Tail", Vector3.zero, tail, fin);
                Part(item, "Eye", new Vector3(-.152f, .019f, .012f), new Vector3(.021f, .009f, .021f), eyeWhite, PrimitiveType.Sphere);
                Part(item, "Pupil", new Vector3(-.152f, .0235f, .012f), new Vector3(.01f, .004f, .01f), eyeBlack, PrimitiveType.Sphere);
            }
            else
            {
                item.localRotation = Quaternion.Euler(0, turn * 4 + seed * 37 % 23 - 11, 0);
                item.localScale = Vector3.one * (.9f + seed * 13 % 7 * .03f);
                if (kind == FoodKind.Pork)
                    Part(item, "Bone", new Vector3(-.13f, 0, .035f), new Vector3(.024f, .045f, .024f), bone,
                        PrimitiveType.Capsule).localRotation = Quaternion.Euler(0, 20, 90);
            }
        }

        // Thin round rods in a frame. A cylinder is 2 units tall, so y scale is half the length.
        void AddGrate(Transform parent, Vector3 origin)
        {
            var across = Quaternion.Euler(90, 0, 0);
            var along = Quaternion.Euler(0, 0, 90);
            for (int i = -16; i <= 16; i++)
                Part(parent, "Grate rod", origin + new Vector3(i * .045f, .278f, 0), new Vector3(.009f, .27f, .009f),
                    steel, PrimitiveType.Cylinder).localRotation = across;
            for (int side = -1; side <= 1; side += 2)
            {
                Part(parent, "Grate rail", origin + new Vector3(0, .274f, side * .27f), new Vector3(.018f, .74f, .018f),
                    steel, PrimitiveType.Cylinder).localRotation = along;
                Part(parent, "Grate end", origin + new Vector3(side * .74f, .274f, 0), new Vector3(.018f, .27f, .018f),
                    steel, PrimitiveType.Cylinder).localRotation = across;
            }
        }

        void AddCoals(Transform parent, Vector3 origin)
        {
            var random = new System.Random(71);
            for (int i = 0; i < 48; i++)
            {
                float Next() => (float)random.NextDouble();
                var at = origin + new Vector3(-.69f + (i % 16) * .092f + Next() * .03f,
                    .212f + Next() * .012f, -.16f + (i / 16) * .16f + Next() * .04f);
                Part(parent, "Coal", at, new Vector3(.06f + Next() * .03f, .03f + Next() * .02f, .055f + Next() * .04f), coal)
                    .localRotation = Quaternion.Euler(Next() * 30 - 15, Next() * 180, Next() * 30 - 15);
            }
        }

        void AddSmoke(Transform parent, Vector3 origin)
        {
            if (!smoke) return;
            Emitter(parent, "Grill smoke", origin + Vector3.up * .4f, 30, 2.4f, 3.2f, .06f, .11f, .2f, .28f, 110,
                new Color(.72f, .7f, .68f), new Color(.5f, .51f, .53f), .11f, 3.8f, .05f);
            Emitter(parent, "Grill sparks", origin + Vector3.up * .27f, 5, .4f, .9f, .006f, .012f, .35f, .8f, 12,
                new Color(1, .75f, .25f), new Color(1, .25f, .02f), 1, .4f, .25f);
        }

        void Emitter(Transform parent, string label, Vector3 position, float rate, float minLife, float maxLife,
            float minSize, float maxSize, float minRise, float maxRise, int limit,
            Color from, Color to, float alpha, float growth, float turbulence)
        {
            var item = new GameObject(label);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            var particles = item.AddComponent<ParticleSystem>();

            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startSpeed = 0;
            main.maxParticles = limit;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.Pause;

            var emission = particles.emission;
            emission.rateOverTime = rate;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.1f, .02f, .28f);

            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(.01f, .07f);
            velocity.y = new ParticleSystem.MinMaxCurve(minRise, maxRise);
            velocity.z = new ParticleSystem.MinMaxCurve(-.03f, .03f);

            var noise = particles.noise;
            noise.enabled = true;
            noise.strength = turbulence;
            noise.frequency = .8f;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(Mathf.Max(1, growth), AnimationCurve.Linear(0, 1 / Mathf.Max(1, growth), 1, Mathf.Min(1, growth)));

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(from, 0), new GradientColorKey(to, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(alpha, .15f), new GradientAlphaKey(0, 1) });
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            var renderer = item.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smoke;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            particles.Play();
        }

        void AddFireLight(Transform parent, Vector3 origin)
        {
            var item = new GameObject("Fire glow");
            item.transform.SetParent(parent, false);
            item.transform.localPosition = origin + Vector3.up * .5f;
            var light = item.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1, .48f, .14f);
            light.range = 2.4f;
            light.shadows = LightShadows.None;
            item.AddComponent<GrillFlicker>();
        }

        void ReleaseGrillAssets()
        {
            foreach (var asset in grillAssets) Destroy(asset);
            grillAssets.Clear();
        }
    }

    sealed class GrillFlicker : MonoBehaviour
    {
        Light glow;
        void Awake() => glow = GetComponent<Light>();
        void Update() =>
            glow.intensity = .9f + Mathf.PerlinNoise(Time.time * 7, transform.position.x) * .9f;
    }
}
