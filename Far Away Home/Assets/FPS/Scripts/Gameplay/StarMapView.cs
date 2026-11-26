using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    // A camera-free render pass keeps the navigation model out of the world and physics.
    public sealed class StarMapView : IDisposable
    {
        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly int Bands = Shader.PropertyToID("_Bands");
        static readonly int Flat = Shader.PropertyToID("_Flat");
        static readonly int PlanetMap = Shader.PropertyToID("_PlanetMap");
        static readonly int MapBlend = Shader.PropertyToID("_MapBlend");

        readonly StarMapCatalog catalog;
        readonly int[] parent;
        readonly Vector3[] positions;
        readonly Color[] colors;
        readonly Material material;
        readonly Texture2D mars;
        readonly MaterialPropertyBlock properties = new();
        readonly CommandBuffer commands = new() { name = "Vesper navigation projection" };
        readonly Mesh sphere, orbit, belt, stars, route;
        readonly Vector3[] routeVertices = new Vector3[2];
        public RenderTexture Image { get; }

        Quaternion rotation = Quaternion.identity;
        Vector3 focus;
        float extent;
        float spin;

        public StarMapView(StarMapCatalog catalog, Shader shader)
        {
            this.catalog = catalog;
            parent = new int[catalog.bodies.Length];
            positions = new Vector3[parent.Length];
            colors = new Color[parent.Length];
            for (int i = 0; i < parent.Length; i++)
            {
                var body = catalog.bodies[i];
                parent[i] = Array.FindIndex(catalog.bodies, candidate => candidate.id == body.parent);
                if (!ColorUtility.TryParseHtmlString(body.color, out colors[i])) colors[i] = Color.white;
            }

            material = new Material(shader);
            mars = Resources.Load<Texture2D>("MarsTravel/MarsSurface");
            sphere = CreateSphere();
            orbit = CreateOrbit();
            belt = CreateBelt();
            stars = CreateStars();
            route = new Mesh { name = "Vesper course line" };
            route.MarkDynamic();
            route.vertices = routeVertices;
            route.SetIndices(new[] { 0, 1 }, MeshTopology.Lines, 0);
            Image = new RenderTexture(720, 576, 16, RenderTextureFormat.ARGB32) { name = "Vesper star map SDR" };
            Image.Create();
        }

        public void Render(float time, Quaternion viewingRotation, float zoom, int selected, string plotted,string origin="mars")
        {
            rotation = viewingRotation;
            spin = time * 7f;
            for (int i = 0; i < positions.Length; i++)
            {
                var body = catalog.bodies[i];
                float angle = (body.phase + time * body.speed * 12f) * Mathf.Deg2Rad;
                float orbitSize = body.orbit;
                Vector3 center = parent[i] < 0 ? Vector3.zero : positions[parent[i]];
                float incline = parent[i] > 0 ? .13f : .012f;
                positions[i] = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * incline, Mathf.Sin(angle)) * orbitSize;
            }
            Vector3 desiredFocus = Vector3.Lerp(Vector3.zero, positions[selected], Mathf.InverseLerp(1.3f, 2.6f, zoom));
            focus = Application.isPlaying
                ? Vector3.Lerp(focus, desiredFocus, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime))
                : desiredFocus;
            extent = 21f / zoom;
            float halfWidth = extent * Image.width / Image.height;
            var camera = focus + rotation * Vector3.back * 58f;
            var view = Matrix4x4.TRS(camera, rotation, new Vector3(1f, 1f, -1f)).inverse;
            var clip = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-halfWidth, halfWidth, -extent, extent, .1f, 125f), true);
            commands.Clear();
            commands.SetRenderTarget(Image);
            commands.ClearRenderTarget(true, true, new Color(.017f, .031f, .054f));
            commands.SetViewProjectionMatrices(view, clip);

            Draw(stars, Matrix4x4.TRS(focus + rotation * Vector3.forward * 45f, rotation,
                new Vector3(halfWidth, extent, 1f)), new Color(.18f, .28f, .38f), true);
            Draw(belt, Matrix4x4.Rotate(Quaternion.Euler(0f, time * .20f, 0f)), new Color(.22f, .32f, .43f), true);
            for (int i = 0; i < positions.Length; i++)
            {
                var body = catalog.bodies[i];
                if (body.orbit > 0f && (body.size > .13f || selected == i))
                {
                    var center = parent[i] < 0 ? Vector3.zero : positions[parent[i]];
                    var tint = selected == i ? new Color(.32f, .66f, .88f) : new Color(.10f, .18f, .26f);
                    Draw(orbit, Matrix4x4.TRS(center, Quaternion.identity, Vector3.one * body.orbit), tint, true);
                }
                if (body.id == "saturn")
                {
                    for (int band = 0; band < 5; band++)
                        Draw(orbit, Matrix4x4.TRS(positions[i], Quaternion.Euler(20, 0, 15),
                            Vector3.one * (1.23f + band * .067f)), new Color(.59f, .45f, .30f), true);
                }
            }

            var site=catalog.FindSite(plotted);
            int originIndex=Array.FindIndex(catalog.bodies,item=>item.id==origin);
            int destination=site==null ? -1 : Array.FindIndex(catalog.bodies,item=>item.id==site.body);
            if (originIndex>=0 && destination>=0)
            {
                routeVertices[0]=positions[originIndex]+new Vector3(.3f,.32f,.2f);
                routeVertices[1]=positions[destination]+(destination==originIndex ?
                    new Vector3(.95f,.44f,.8f) : new Vector3(.15f,.32f,.12f));
                route.vertices = routeVertices;
                Draw(route, Matrix4x4.identity, new Color(.3f, 1f, .77f), true);
            }
            for (int i = 0; i < positions.Length; i++)
            {
                var body = catalog.bodies[i];
                float size = body.size;
                if (i == selected)
                {
                    var halo = Matrix4x4.TRS(positions[i], rotation * Quaternion.Euler(-90f, 0, 0),
                        Vector3.one * (size + Mathf.Max(.22f, extent * .018f)));
                    Draw(orbit, halo, new Color(.42f, .82f, 1f), true);
                }
                Draw(sphere, Matrix4x4.TRS(positions[i], Quaternion.Euler(0f, spin * (.23f + i * .055f), 0f),
                    Vector3.one * size), colors[i], body.kind == "Star",
                    body.kind is "Gas giant" or "Ice giant" ? 1f : 0f,
                    body.id == "mars" ? mars : null);
            }
            Graphics.ExecuteCommandBuffer(commands);
        }

        void Draw(Mesh mesh, Matrix4x4 matrix, Color color, bool flat, float bands = 0f, Texture texture = null)
        {
            properties.Clear();
            properties.SetColor(Tint, color);
            properties.SetFloat(Flat, flat ? 1f : 0f);
            properties.SetFloat(Bands, bands);
            properties.SetFloat(MapBlend, texture ? 1f : 0f);
            if (texture) properties.SetTexture(PlanetMap, texture);
            commands.DrawMesh(mesh, matrix, material, 0, 0, properties);
        }

        public Vector2 ScreenPoint(int index, Rect viewport)
        {
            Vector3 point = Quaternion.Inverse(rotation) * (positions[index] - focus);
            var ratio = (float)Image.width / Image.height;
            return viewport.center + new Vector2(point.x * viewport.width / (2f * extent * ratio),
                -point.y * viewport.height / (2f * extent));
        }

        public int Pick(Vector2 mouse, Rect viewport)
        {
            int best = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < positions.Length; i++)
            {
                Vector2 point = ScreenPoint(i, viewport);
                if (!viewport.Contains(point)) continue;
                float radius = Mathf.Max(9f, catalogueRadius(i, viewport));
                float distance = (point - mouse).sqrMagnitude / (radius * radius);
                if (distance > 1f || distance >= nearest) continue;
                nearest = distance;
                best = i;
            }
            return best;
        }

        float catalogueRadius(int i, Rect viewport) => catalog.bodies[i].size * viewport.height / (2f * extent) + 5f;

        static Mesh CreateOrbit()
        {
            const int segments = 80;
            var points = new Vector3[segments + 1];
            var order = new int[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                points[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                order[i] = i;
            }
            var mesh = new Mesh { name = "Vesper orbit line", vertices = points };
            mesh.SetIndices(order, MeshTopology.LineStrip, 0);
            return mesh;
        }

        static Mesh CreateStars()
        {
            const int count = 160;
            var random = new System.Random(239);
            var vertices = new Vector3[count * 2];
            var indices = new int[vertices.Length];
            for (int i = 0; i < count; i++)
            {
                var center = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, 0f);
                vertices[i * 2] = center;
                vertices[i * 2 + 1] = center + Vector3.right * (.003f + i % 4 * .0012f);
                indices[i * 2] = i * 2;
                indices[i * 2 + 1] = i * 2 + 1;
            }
            var mesh = new Mesh { name = "Vesper star field", vertices = vertices };
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
            return mesh;
        }

        static Mesh CreateBelt()
        {
            const int debris = 130;
            var points = new Vector3[debris * 2];
            var indices = new int[points.Length];
            var random = new System.Random(19);
            for (int i = 0; i < debris; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = 7.6f + (float)random.NextDouble() * 1.92f;
                var at = new Vector3(Mathf.Cos(angle) * radius, ((float)random.NextDouble() - .5f) * .28f, Mathf.Sin(angle) * radius);
                points[i * 2] = at;
                points[i * 2 + 1] = at + new Vector3(.08f, .015f, .02f);
                indices[i * 2] = i * 2;
                indices[i * 2 + 1] = i * 2 + 1;
            }
            var mesh = new Mesh { name = "Vesper asteroid belt", vertices = points };
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
            return mesh;
        }

        static Mesh CreateSphere()
        {
            const int rings = 16, slices = 32;
            var vertices = new Vector3[(rings + 1) * (slices + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[rings * slices * 6];
            int face = 0;
            for (int row = 0; row <= rings; row++)
            for (int col = 0; col <= slices; col++)
            {
                float u = (float)col / slices, v = (float)row / rings;
                float azimuth = u * Mathf.PI * 2f, elevation = v * Mathf.PI;
                int index = row * (slices + 1) + col;
                vertices[index] = new Vector3(Mathf.Sin(elevation) * Mathf.Cos(azimuth), Mathf.Cos(elevation),
                    Mathf.Sin(elevation) * Mathf.Sin(azimuth));
                uv[index] = new Vector2(u, 1f - v);
                if (row == rings || col == slices) continue;
                int next = index + slices + 1;
                triangles[face++] = index; triangles[face++] = index + 1; triangles[face++] = next;
                triangles[face++] = index + 1; triangles[face++] = next + 1; triangles[face++] = next;
            }
            var mesh = new Mesh { name = "Vesper planet sphere", vertices = vertices, normals = vertices, uv = uv, triangles = triangles };
            return mesh;
        }

        public void Dispose()
        {
            commands.Release();
            Image.Release();
            DestroyResource(Image);
            DestroyResource(material);
            DestroyResource(sphere);
            DestroyResource(orbit);
            DestroyResource(belt);
            DestroyResource(stars);
            DestroyResource(route);
        }

        static void DestroyResource(UnityEngine.Object asset)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(asset);
            else UnityEngine.Object.DestroyImmediate(asset);
        }
    }
}
