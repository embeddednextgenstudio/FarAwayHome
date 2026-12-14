using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class MarsPerimeterMegastructures : MonoBehaviour
    {
        const string MarsScene = "Assets/Main_Scene.unity";
        const string MountainRoot = "FAH Mars Planetary Surroundings";
        const string SkylineName = "Mars perimeter megastructures";

        enum Finish { Iron, Graphite, Ceramic, Copper, Windows, Beacons }
        enum Design { Foundry, Gate, Relay }

        readonly struct Site
        {
            public readonly string Name;
            public readonly Design Design;
            public readonly Vector2 Position;
            public readonly float Yaw, Height, Width;

            public Site(string name, Design design, float x, float z, float yaw, float height, float width)
            {
                Name = name;
                Design = design;
                Position = new Vector2(x, z);
                Yaw = yaw;
                Height = height;
                Width = width;
            }
        }

        // Fronts address the basin or Glass Meridian. Open stretches leave the mountain silhouette visible.
        static readonly Site[] Sites =
        {
            new("West escarpment foundry", Design.Foundry, -620, -292, 72, 222, 1.04f),
            new("West ridge relay", Design.Relay, -610, 185, 113, 183, .87f),
            new("Northern freight gate", Design.Gate, -300, 592, 158, 211, 1.04f),
            new("North ridge foundry", Design.Foundry, 260, 598, 186, 239, .93f),
            new("Meridian north relay", Design.Relay, 1070, 590, 167, 229, 1.04f),
            new("Southwest exchange", Design.Gate, -360, -585, 25, 177, .93f),
            new("Southern shelf relay", Design.Relay, 306, -585, -27, 207, .89f),
            new("Meridian south foundry", Design.Foundry, 980, -592, 10, 201, 1.06f),
            new("East plateau freight gate", Design.Gate, 1347, 365, -141, 229, 1.04f),
            new("Southeast survey relay", Design.Relay, 1335, -505, -32, 174, .96f),
        };

        readonly List<Mesh> meshes = new();
        Material[] materials;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode) => Build(scene);

        // Keep the skyline with the Mars scene, including when it is loaded additively.
        public static MarsPerimeterMegastructures Build(Scene scene)
        {
            if (scene.path != MarsScene || !scene.isLoaded) return null;

            Transform mountain = null;
            var surfaces = new List<MeshCollider>();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == MountainRoot)
                {
                    mountain = root.transform;
                    AddSurface(root, "Mars Hills and Mountain Ring", surfaces);
                }
                else if (root.name == "Glass Meridian Integration")
                {
                    AddSurface(root, "East Meridional Plateau", surfaces);
                }
            }

            if (!mountain || surfaces.Count == 0) return null;
            var existing = mountain.Find(SkylineName);
            if (existing) return existing.GetComponent<MarsPerimeterMegastructures>();

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return null;
            var skyline = new GameObject(SkylineName);
            SceneManager.MoveGameObjectToScene(skyline, scene);
            skyline.transform.SetParent(mountain, false);
            var owner = skyline.AddComponent<MarsPerimeterMegastructures>();
            owner.materials = CreateMaterials(shader);
            foreach (var site in Sites)
                owner.BuildLandmark(site, surfaces);
            return owner;
        }

        static void AddSurface(GameObject root, string name, List<MeshCollider> surfaces)
        {
            foreach (var surface in root.GetComponentsInChildren<MeshCollider>())
                if (surface.name == name && surface.enabled && surface.sharedMesh)
                    surfaces.Add(surface);
        }

        static bool TryGround(Vector3 location, List<MeshCollider> surfaces, out float height)
        {
            height = float.NegativeInfinity;
            foreach (var surface in surfaces)
            {
                var bounds = surface.bounds;
                if (location.x < bounds.min.x || location.x > bounds.max.x ||
                    location.z < bounds.min.z || location.z > bounds.max.z) continue;

                var origin = new Vector3(location.x, bounds.max.y + 2f, location.z);
                if (surface.Raycast(new Ray(origin, Vector3.down), out var hit, bounds.size.y + 4f))
                    height = Mathf.Max(height, hit.point.y);
            }
            return !float.IsNegativeInfinity(height);
        }

        void BuildLandmark(Site site, List<MeshCollider> surfaces)
        {
            var position = new Vector3(site.Position.x, 0, site.Position.y);
            if (!TryGround(position, surfaces, out float ground)) return;

            var rotation = Quaternion.Euler(0, site.Yaw, 0);
            float width = site.Width;
            float h = site.Height;
            var shape = new StructureMesh(width);
            position.y = ground;

            // Sink foundations through the sampled floor under their own footprint.
            void Foundation(float x, float z, float w, float d, float top, Finish finish)
            {
                float foot = ground;
                for (int ix = -2; ix <= 2; ix++)
                for (int iz = -2; iz <= 2; iz++)
                {
                    var sample = position + rotation * new Vector3((x + w * ix / 4) * width, 0, (z + d * iz / 4) * width);
                    if (TryGround(sample, surfaces, out float height))
                        foot = Mathf.Min(foot, height);
                }
                shape.Loft(finish, foot - ground - 10, x, z, w, d, 4,
                    top, x, z, w * .72f, d * .72f, 4);
            }

            Foundation(0, 0, 89, 69, 13, Finish.Iron);
            switch (site.Design)
            {
                case Design.Foundry:
                    Foundation(32, 7, 30, 45, 28, Finish.Graphite);
                    Foundry(shape, h);
                    break;
                case Design.Gate:
                    Foundation(-36, 16, 29, 34, 15, Finish.Iron);
                    Foundation(36, 16, 29, 34, 15, Finish.Iron);
                    Gate(shape, h);
                    break;
                case Design.Relay:
                    Foundation(-46, 7, 21, 28, h * .22f, Finish.Graphite);
                    Foundation(38, -7, 22, 27, h * .27f, Finish.Graphite);
                    Relay(shape, h);
                    break;
            }

            var landmark = new GameObject(site.Name, typeof(MeshFilter), typeof(MeshRenderer));
            landmark.layer = gameObject.layer;
            landmark.transform.SetParent(transform, false);
            landmark.transform.SetPositionAndRotation(position, rotation);
            var mesh = shape.ToMesh(site.Name);
            meshes.Add(mesh);
            landmark.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = landmark.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        static void Foundry(StructureMesh s, float h)
        {
            s.Loft(Finish.Graphite, 8, 0, 0, 68, 51, 9, h * .35f, -9, -4, 41, 38, 6);
            s.Loft(Finish.Iron, 18, -9, -5, 47, 39, 5, h * .74f, -13, -9, 41, 35, 7);
            s.Loft(Finish.Iron, h * .68f, -13, -9, 44, 37, 6, h * .92f, -19, -10, 26, 27, 6);
            s.Loft(Finish.Copper, h * .22f, 15, -6, 43, 35, 5, h * .52f, 13, -9, 25, 29, 5);
            s.Loft(Finish.Iron, h * .36f, 14, -5, 30, 31, 5, h * .61f, 25, -5, 53, 38, 7);
            s.Loft(Finish.Graphite, h * .61f, 25, -5, 53, 38, 7, h * .67f, 16, -5, 35, 32, 6);
            s.Beam(new Vector3(35, 22, 10), new Vector3(44, h * .61f, 9), 8, 12, Finish.Graphite);
            s.Beam(new Vector3(35, h * .38f, 15), new Vector3(1, h * .61f, 15), 5, 6, Finish.Graphite);

            for (int i = 0; i < 5; i++)
            {
                float x = -30 + i * 6;
                s.Box(Finish.Graphite, x, h * .55f, 10, 2.4f, h * (.31f + i * .013f), 5);
            }
            Gallery(s, 22, h * .61f, 13.8f, 42, 8);
            Gallery(s, -13, h * .79f, 9.5f, 30, 6);
            Gallery(s, -9, h * .32f, 17.5f, 33, 6);
            s.Box(Finish.Ceramic, -24, h * .86f, 2, 8, h * .1f, 7);
            Mast(s, -23, -10, h * .9f, h, 5);
            Mast(s, -9, -17, h * .85f, h * .956f, 3.2f);
            Mast(s, 31, -8, h * .64f, h * .76f, 3.6f);
        }

        static void Gate(StructureMesh s, float h)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float tip = h * (side == -1 ? 1f : .89f);
                s.Loft(Finish.Graphite, 8, side * 33, 12, 31, 41, 5,
                    h * .3f, side * 24, 1, 24, 26, 4);
                s.Loft(Finish.Ceramic, h * .22f, side * 25, 1, 25, 25, 4,
                    tip * .83f, side * 18, -6, 18, 19, 3);
                s.Loft(Finish.Ceramic, tip * .83f, side * 18, -6, 18, 19, 3,
                    tip, side * 14, -11, 6, 11, 2);
                s.Beam(new Vector3(side * 46, 13, 30), new Vector3(side * 23, h * .51f, 8),
                    11, 12, Finish.Iron);
                s.Beam(new Vector3(side * 28, h * .32f, 15), new Vector3(side * 19, tip * .83f, 5),
                    2.5f, 4.1f, Finish.Graphite);
                s.Box(Finish.Beacons, side * 14, tip * .98f, -6.5f, 2, 2.1f, 1.6f);
            }

            s.Loft(Finish.Iron, h * .58f, 0, -3, 42, 13, 4,
                h * .65f, -4, -3, 66, 24, 5);
            s.Loft(Finish.Ceramic, h * .65f, -4, -3, 66, 24, 5,
                h * .69f, -2, -3, 53, 17, 4);
            Gallery(s, -2, h * .655f, 9.2f, 46, 9);
            s.Beam(new Vector3(-23, h * .34f, 0), new Vector3(23, h * .57f, 0), 5, 6, Finish.Graphite);
            Gallery(s, 0, 17, 24, 57, 8);
        }

        static void Relay(StructureMesh s, float h)
        {
            s.Loft(Finish.Iron, 9, 0, 0, 63, 54, 8, h * .36f, 2, -4, 22, 25, 5);
            s.Loft(Finish.Graphite, h * .25f, 2, -4, 25, 27, 5, h * .79f, -4, -4, 23, 24, 5);
            s.Loft(Finish.Ceramic, h * .53f, -4, 1, 31, 23, 5, h * .82f, -8, -5, 35, 22, 6);
            s.Loft(Finish.Iron, h * .82f, -8, -5, 35, 22, 6, h * .86f, -8, -5, 24, 17, 4);
            s.Loft(Finish.Graphite, h * .31f, 0, 0, 61, 43, 8, h * .38f, 1, 0, 73, 52, 10);
            s.Loft(Finish.Copper, h * .38f, 1, 0, 73, 52, 10, h * .4f, 1, 0, 59, 39, 8);
            s.Beam(new Vector3(-46, 11, 6), new Vector3(-26, h * .34f, 6), 7, 9, Finish.Iron);
            s.Beam(new Vector3(38, 14, -7), new Vector3(24, h * .36f, -7), 7, 9, Finish.Iron);
            s.Box(Finish.Iron, -39, h * .38f, 6, 23, 6, 21);
            s.Box(Finish.Iron, 37, h * .39f, -7, 24, 7, 20);
            Gallery(s, 0, h * .378f, 26, 48, 9);
            Gallery(s, -8, h * .77f, 8, 21, 4);
            Mast(s, -15, -5, h * .82f, h, 4.6f);
            Mast(s, -4, -9, h * .83f, h * .95f, 3.2f);
            Mast(s, 5, -2, h * .8f, h * .92f, 2.2f);
            Mast(s, 38, -7, h * .4f, h * .62f, 3);
            Mast(s, -42, 6, h * .39f, h * .55f, 2.6f);
        }

        static void Gallery(StructureMesh s, float x, float y, float z, float width, int panes)
        {
            s.Box(Finish.Graphite, x, y, z, width, 4.1f, 3.4f);
            s.Box(Finish.Iron, x, y + 2.7f, z + .4f, width + 1.6f, 1.1f, 4.1f);
            float spacing = width / panes;
            for (int i = 0; i < panes; i++)
            {
                float paneX = x - width * .5f + spacing * (i + .5f);
                var finish = i % 4 == 2 ? Finish.Copper : Finish.Windows;
                s.Box(finish, paneX, y + .1f, z + 1.8f, spacing * .58f, .85f, .4f);
            }
        }

        static void Mast(StructureMesh s, float x, float z, float bottom, float top, float width)
        {
            float height = top - bottom;
            s.Box(Finish.Graphite, x, bottom + height * .32f, z, width, height * .64f, width);
            s.Box(Finish.Iron, x, bottom + height * .7f, z, width * .47f, height * .6f, width * .47f);
            s.Box(Finish.Beacons, x, top - .8f, z, width * .59f, 1.6f, width * .59f);
        }

        static Material[] CreateMaterials(Shader shader)
        {
            Material Surface(string name, Color color, float metal = .13f, float smoothness = .29f)
            {
                var material = new Material(shader) { name = name, color = color };
                material.SetFloat("_Metallic", metal);
                material.SetFloat("_Smoothness", smoothness);
                return material;
            }

            Material Light(string name, Color color, float intensity)
            {
                var material = Surface(name, color);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color.linear * intensity);
                return material;
            }

            return new[]
            {
                Surface("Oxidized structural alloy", new Color(.41f, .31f, .26f)),
                Surface("Graphite steel", new Color(.23f, .22f, .21f)),
                Surface("Dust-worn ceramic cladding", new Color(.69f, .61f, .51f), .04f, .24f),
                Surface("Copper service panels", new Color(.49f, .29f, .20f), .25f, .32f),
                Light("Warm gallery glazing", new Color(1f, .82f, .60f), 1.1f),
                Light("Amber obstruction lamps", new Color(1f, .4f, .12f), 2f),
            };
        }

        void OnDestroy()
        {
            foreach (var mesh in meshes) Release(mesh);
            if (materials != null)
                foreach (var material in materials) Release(material);
        }

        static void Release(Object resource)
        {
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }

        // One mesh per landmark keeps each cluster independently frustum-culled.
        sealed class StructureMesh
        {
            readonly float widthScale;
            readonly List<Vector3> vertices = new();
            readonly List<int>[] submeshes =
            {
                new(), new(), new(), new(), new(), new(),
            };

            public StructureMesh(float widthScale) => this.widthScale = widthScale;

            public void Box(Finish finish, float x, float y, float z, float width, float height, float depth)
            {
                float bevel = Mathf.Min(width, depth) * .14f;
                Loft(finish, y - height * .5f, x, z, width, depth, bevel,
                    y + height * .5f, x, z, width, depth, bevel);
            }

            public void Beam(Vector3 start, Vector3 end, float width, float depth, Finish finish)
            {
                var span = end - start;
                var matrix = Matrix4x4.TRS(start, Quaternion.FromToRotation(Vector3.up, span), Vector3.one);
                float bevel = Mathf.Min(width, depth) * .15f;
                Join(finish, Ring(0, 0, 0, width, depth, bevel, matrix),
                    Ring(span.magnitude, 0, 0, width, depth, bevel, matrix));
            }

            public void Loft(Finish finish,
                float y0, float x0, float z0, float w0, float d0, float b0,
                float y1, float x1, float z1, float w1, float d1, float b1)
            {
                Join(finish, Ring(y0, x0, z0, w0, d0, b0, Matrix4x4.identity),
                    Ring(y1, x1, z1, w1, d1, b1, Matrix4x4.identity));
            }

            Vector3[] Ring(float y, float x, float z, float width, float depth, float bevel, Matrix4x4 matrix)
            {
                float w = width * .5f, d = depth * .5f;
                float b = Mathf.Min(bevel, Mathf.Min(w, d) * .8f);
                Vector3 Point(float u, float v)
                {
                    var p = matrix.MultiplyPoint3x4(new Vector3(x + u, y, z + v));
                    return new Vector3(p.x * widthScale, p.y, p.z * widthScale);
                }

                return new[]
                {
                    Point(-w + b, -d), Point(w - b, -d), Point(w, -d + b), Point(w, d - b),
                    Point(w - b, d), Point(-w + b, d), Point(-w, d - b), Point(-w, -d + b),
                };
            }

            void Join(Finish finish, Vector3[] lower, Vector3[] upper)
            {
                var indices = submeshes[(int)finish];
                for (int i = 0; i < lower.Length; i++)
                {
                    int next = (i + 1) % lower.Length;
                    int first = vertices.Count;
                    vertices.Add(lower[i]);
                    vertices.Add(upper[i]);
                    vertices.Add(upper[next]);
                    vertices.Add(lower[next]);
                    indices.Add(first);
                    indices.Add(first + 1);
                    indices.Add(first + 2);
                    indices.Add(first);
                    indices.Add(first + 2);
                    indices.Add(first + 3);
                }
                Cap(indices, lower, false);
                Cap(indices, upper, true);
            }

            void Cap(List<int> indices, Vector3[] ring, bool top)
            {
                int first = vertices.Count;
                vertices.AddRange(ring);
                for (int i = 1; i < ring.Length - 1; i++)
                {
                    indices.Add(first);
                    indices.Add(first + (top ? i + 1 : i));
                    indices.Add(first + (top ? i : i + 1));
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, subMeshCount = submeshes.Length };
                mesh.SetVertices(vertices);
                for (int i = 0; i < submeshes.Length; i++)
                    mesh.SetTriangles(submeshes[i], i, false);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
