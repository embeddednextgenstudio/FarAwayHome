using UnityEngine;
using Random = UnityEngine.Random;

namespace FarAwayHome.Gameplay
{
    // Softer desert look: fine wind ripples, rounded dunes, rock towers, ruins,
    // streaming sand and warm distance haze.
    internal sealed partial class MarsSandboard
    {
        static readonly Color SandColor = new(.80f, .58f, .37f);
        ParticleSystem ribbons;
        Renderer ringRenderer;
        Material ringOriginal, ringSand;
        float ribbonBudget;
        MeshCollider ringSource;
        bool hazeApplied, fogWas;
        Color fogColorWas;
        float fogDensityWas;
        FogMode fogModeWas;

        // Height of the sand actually drawn: the edges are blended down, so Surface() alone floats.
        Vector3 OnSand(float x, float z)
        {
            Vector3 point = Point(x, z);
            var ground = GetComponent<MeshCollider>();
            return ground && ground.Raycast(new Ray(point + Vector3.up * 200f, Vector3.down), out var hit, 600f)
                ? hit.point : point;
        }

        void BuildDesert(MeshCollider ring)
        {
            ApplySandTexture();
            ringRenderer = ring.GetComponent<Renderer>();
            ringSand = Finish(SandColor * .93f, .03f);
            ringSand.SetTexture("_BaseMap", sand.GetTexture("_BaseMap"));
            ringSand.SetTextureScale("_BaseMap", new Vector2(40f, 40f));

            var rock = Finish(new Color(.62f, .32f, .2f), .02f);
            var rockBand = Finish(new Color(.75f, .46f, .28f), .02f);
            var adobe = Finish(new Color(.66f, .43f, .25f), .02f);
            var shade = Finish(new Color(.16f, .09f, .06f), .0f);
            var rng = new System.Random(71);
            float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // Overlapping dunes along both sides hide the hard edges and give soft silhouettes.
            for (float z = 10f; z < Length; z += 34f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (HalfWidth + Range(12f, 20f));
                    Vector3 basePoint = OnSand(side * HalfWidth, z) + transform.right * (x - side * HalfWidth) + Vector3.down * 7f;
                    // Sink further where the surrounding hills are lower, so no dune edge hangs in the air.
                    if (ring.Raycast(new Ray(basePoint + Vector3.up * 700f, Vector3.down), out var under, 1600f))
                        basePoint.y = Mathf.Min(basePoint.y, under.point.y - 2f);
                    Dune(basePoint, new Vector3(Range(17f, 22f), Range(8f, 16f), Range(28f, 46f)), Range(-25f, 25f));
                }

            // Layered sandstone towers well outside the riding line.
            for (float z = 45f; z < Length - 30f; z += Range(38f, 70f))
            {
                float x = (rng.Next(2) == 0 ? -1f : 1f) * Range(25f, 33f);
                Vector3 foot = OnSand(x, z);
                float y = -1.6f, width = Range(3.2f, 6f);
                int layers = 4 + rng.Next(4);
                for (int i = 0; i < layers; i++)
                {
                    float height = Range(1.1f, 2.4f);
                    Rock(foot + Vector3.up * (y + height * .5f), new Vector3(width, height, width * Range(.75f, 1.2f)),
                        i % 2 == 0 ? rock : rockBand, rng.Next());
                    y += height * .72f;
                    width *= Range(.78f, 1.04f);
                }
            }

            // Buried adobe ruins and two gateways high over the track.
            foreach (float z in new[] { 118f, 290f, 410f, 560f, 700f })
            {
                float x = (rng.Next(2) == 0 ? -1f : 1f) * Range(22f, 27f);
                for (int i = 0; i < 3; i++)
                {
                    float height = Range(2.5f, 5.5f);
                    var house = Part(transform, "Ruin", transform.InverseTransformPoint(OnSand(x, z + i * 4f)) +
                        Vector3.up * (height * .5f - .9f), new Vector3(Range(3f, 4.5f), height, 3.6f), adobe);
                    house.localRotation = Quaternion.Euler(Range(-6f, 6f), Range(-30f, 30f), Range(-7f, 7f));
                    Part(house, "Doorway", new Vector3(-Mathf.Sign(x) * .505f, -.12f, 0f), new Vector3(.02f, .45f, .28f), shade);
                }
            }
            foreach (float z in new[] { 190f, 655f })
            {
                Vector3 left = OnSand(-24f, z), right = OnSand(24f, z);
                float top = Mathf.Max(left.y, right.y) + 15f;
                foreach (var foot in new[] { left, right })
                    Part(transform, "Gate tower", transform.InverseTransformPoint(new Vector3(foot.x, (foot.y + top) * .5f - .5f, foot.z)),
                        new Vector3(4f, top - foot.y + 3f, 4f), adobe);
                var beam = Part(transform, "Gate beam", transform.InverseTransformPoint((left + right) * .5f), new Vector3(1f, 1.6f, 2f), adobe);
                beam.position = new Vector3(beam.position.x, top, beam.position.z);
                beam.localScale = new Vector3(48f, 1.6f, 2f);
            }
            BuildRibbons();
        }

        void ApplySandTexture()
        {
            const int size = 512;
            var colour = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            owned.Add(colour);
            owned.Add(normal);
            var relief = new float[size * size];
            var pixels = new Color[size * size];
            var rng = new System.Random(19);
            for (int i = 0; i < pixels.Length; i++)
            {
                float u = i % size * Mathf.PI * 2f / size, v = i / size * Mathf.PI * 2f / size;
                // Whole-number frequencies keep the tile seamless.
                float phase = 30f * v + 3f * u + 1.6f * Mathf.Sin(2f * u + v) + .7f * Mathf.Sin(5f * u - 3f * v);
                float ripple = Mathf.Pow(.5f + .5f * Mathf.Sin(phase), 1.7f);
                float patch = .5f + .5f * Mathf.Sin(u + 2f * v + Mathf.Sin(3f * u));
                float grain = (float)rng.NextDouble();
                relief[i] = ripple * (.3f + .7f * patch) + grain * .12f;
                float value = .9f + .05f * ripple * patch + .05f * patch + .05f * grain;
                pixels[i] = new Color(value, value, value);
            }
            colour.SetPixels(pixels);
            colour.Apply(true, true);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = relief[y * size + (x + 1) % size] - relief[y * size + (x + size - 1) % size];
                float dy = relief[(y + 1) % size * size + x] - relief[(y + size - 1) % size * size + x];
                Vector3 n = new Vector3(-dx * 1.1f, -dy * 1.1f, 1f).normalized;
                pixels[y * size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1f);
            }
            normal.SetPixels(pixels);
            normal.Apply(true, true);
            sand.color = SandColor;
            sand.SetTexture("_BaseMap", colour);
            sand.SetTexture("_BumpMap", normal);
            sand.EnableKeyword("_NORMALMAP");
        }

        // A barchan-like mound: long gentle windward side, steep slip face.
        void Dune(Vector3 centre, Vector3 size, float yaw)
        {
            const int rings = 14, sides = 40;
            var points = new Vector3[rings * sides + 1];
            var uv = new Vector2[points.Length];
            var triangles = new System.Collections.Generic.List<int>();
            var turn = Quaternion.Euler(0f, yaw, 0f);
            points[0] = Vector3.up * size.y;
            for (int r = 1; r <= rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float t = r / (float)rings, a = s * Mathf.PI * 2f / sides;
                    float x = Mathf.Cos(a) * t, z = Mathf.Sin(a) * t;
                    float profile = Mathf.Pow(Mathf.Cos(t * Mathf.PI * .5f), x > 0f ? 2.2f : 1.15f);
                    int i = (r - 1) * sides + s + 1;
                    points[i] = new Vector3(x * size.x, profile * size.y, z * size.z + x * x * size.z * .25f);
                    uv[i] = new Vector2(points[i].x / 10f, points[i].z / 9f);
                }
            for (int s = 0; s < sides; s++) triangles.AddRange(new[] { 0, (s + 1) % sides + 1, s + 1 });
            for (int r = 1; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = (r - 1) * sides + s + 1, b = (r - 1) * sides + (s + 1) % sides + 1;
                    triangles.AddRange(new[] { a, b, a + sides, b, b + sides, a + sides });
                }
            Scenery("Side dune", centre, turn, points, uv, triangles.ToArray(), sand);
        }

        void Rock(Vector3 centre, Vector3 size, Material material, int seed)
        {
            const int rows = 9, sides = 18;
            var points = new Vector3[(rows + 1) * (sides + 1)];
            var uv = new Vector2[points.Length];
            var triangles = new System.Collections.Generic.List<int>();
            float offset = seed % 997 * .13f;
            for (int r = 0; r <= rows; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float v = r / (float)rows, a = (s % sides) * Mathf.PI * 2f / sides;
                    float bulge = Mathf.Pow(Mathf.Sin(Mathf.Lerp(.04f, .96f, v) * Mathf.PI), .35f);
                    float noise = .72f + .55f * Mathf.PerlinNoise(offset + Mathf.Cos(a) * 2f + v * 2f, offset + Mathf.Sin(a) * 2f);
                    float radius = r == 0 || r == rows ? 0f : bulge * noise * .5f;
                    int i = r * (sides + 1) + s;
                    points[i] = new Vector3(Mathf.Cos(a) * radius * size.x, (v - .5f) * size.y, Mathf.Sin(a) * radius * size.z);
                    uv[i] = new Vector2(s / (float)sides, v);
                    if (r == rows || s == sides) continue;
                    triangles.AddRange(new[] { i, i + sides + 1, i + 1, i + 1, i + sides + 1, i + sides + 2 });
                }
            Scenery("Sandstone tower", centre, Quaternion.identity, points, uv, triangles.ToArray(), material);
        }

        void Scenery(string label, Vector3 position, Quaternion rotation, Vector3[] points, Vector2[] uv, int[] triangles, Material material)
        {
            var mesh = new Mesh { name = label, vertices = points, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            owned.Add(mesh);
            var item = new GameObject(label);
            item.transform.SetPositionAndRotation(position, transform.rotation * rotation);
            item.transform.SetParent(transform, true);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Thin, fast streaks of sand skimming over the surface.
        void BuildRibbons()
        {
            var material = new Material(windSand.GetComponent<ParticleSystemRenderer>().sharedMaterial) { name = "Sand streaks" };
            var texture = new Texture2D(32, 128, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            owned.Add(material);
            owned.Add(texture);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 32; x++)
                {
                    float across = Mathf.Sin(x / 31f * Mathf.PI), along = Mathf.Sin(y / 127f * Mathf.PI);
                    float wisps = Mathf.PerlinNoise(x * .45f, y * .045f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, across * along * wisps * wisps * 1.8f));
                }
            texture.Apply(true, true);
            material.SetTexture("_BaseMap", texture);
            ribbons = MakeSpray("Sand streaks", material, 700, 0f);
            ribbons.transform.SetParent(transform, false);
            var renderer = ribbons.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 7f;
            renderer.velocityScale = .05f;
            var noise = ribbons.noise;
            noise.enabled = true;
            noise.strength = .6f;
            noise.frequency = .25f;
            ribbons.Play();
        }

        void StreamSand()
        {
            UpdateDesertHaze(riding);
            if (!player || !ribbons || Time.timeScale <= 0f) return;
            Vector3 local = transform.InverseTransformPoint(player.transform.position);
            if (local.z < -30f || local.z > Length + 30f || Mathf.Abs(local.x - Bend(local.z)) > HalfWidth + 20f) return;
            float gust = .35f + Mathf.PerlinNoise(Time.time * .23f, 0f) * 1.3f;
            ribbonBudget += Mathf.Min(.1f, Time.deltaTime) * 190f * gust;
            while (ribbonBudget >= 1f)
            {
                ribbonBudget--;
                float z = Mathf.Clamp(local.z + Random.Range(-10f, 55f), 6f, Length - 10f);
                float x = Random.Range(-28f, 28f);
                ribbons.Emit(new ParticleSystem.EmitParams
                {
                    position = Point(x, z) + Vector3.up * Random.Range(.04f, .3f),
                    velocity = transform.right * Random.Range(5f, 10f) * gust + transform.forward * Random.Range(-1f, 1f),
                    startSize = Random.Range(.18f, .6f),
                    startLifetime = Random.Range(.6f, 1.5f),
                    startColor = new Color(.98f, .82f, .6f, Random.Range(.2f, .45f))
                }, 1);
            }
        }

        // Warm haze and matching horizon hills apply only while riding, then restore.
        void UpdateDesertHaze(bool wanted)
        {
            if (wanted == hazeApplied) return;
            hazeApplied = wanted;
            if (wanted)
            {
                fogWas = RenderSettings.fog;
                fogColorWas = RenderSettings.fogColor;
                fogDensityWas = RenderSettings.fogDensity;
                fogModeWas = RenderSettings.fogMode;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(.86f, .72f, .58f);
                RenderSettings.fogDensity = .0026f;
                if (ringRenderer)
                {
                    ringOriginal = ringRenderer.sharedMaterial;
                    ringRenderer.sharedMaterial = ringSand;
                }
                return;
            }
            RenderSettings.fog = fogWas;
            RenderSettings.fogColor = fogColorWas;
            RenderSettings.fogDensity = fogDensityWas;
            RenderSettings.fogMode = fogModeWas;
            if (ringRenderer && ringOriginal) ringRenderer.sharedMaterial = ringOriginal;
        }
    }
}
