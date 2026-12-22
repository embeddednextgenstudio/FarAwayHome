using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianClothingStore
    {
        internal sealed class Batch
        {
            sealed class Geometry
            {
                public readonly List<Vector3> Vertices = new();
                public readonly List<Vector2> UV = new();
                public readonly List<int> Triangles = new();

                public int Add(Vector3 position, float u, float v)
                {
                    int index = Vertices.Count;
                    Vertices.Add(position);
                    UV.Add(new Vector2(u, v));
                    return index;
                }

                public void Triangle(int a, int b, int c)
                {
                    Triangles.Add(a);
                    Triangles.Add(b);
                    Triangles.Add(c);
                }

                public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    int i = Add(a, 0, 0);
                    Add(b, 1, 0);
                    Add(c, 1, 1);
                    Add(d, 0, 1);
                    Triangle(i, i + 1, i + 2);
                    Triangle(i, i + 2, i + 3);
                }
            }

            readonly Transform parent;
            readonly List<Object> owned;
            readonly Dictionary<Material, Geometry> sections = new();

            public Batch(MeridianClothingStore store) : this(store.transform, store.owned) { }

            internal Batch(Transform parent, List<Object> owned)
            {
                this.parent = parent;
                this.owned = owned;
            }

            internal void Leaf(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var geometry = Section(material);
                geometry.Quad(a, b, c, d);
                geometry.Quad(d, c, b, a);
            }

            Geometry Section(Material material)
            {
                if (!sections.TryGetValue(material, out var section))
                    sections.Add(material, section = new Geometry());
                return section;
            }

            public void Floor(Material material, Vector3 position, float width, float depth)
            {
                float x = width * .5f, z = depth * .5f;
                Section(material).Quad(position + At(-x, 0, z), position + At(x, 0, z),
                    position + At(x, 0, -z), position + At(-x, 0, -z));
            }

            public void Box(Material material, Vector3 position, Vector3 size) =>
                Box(material, position, size, Quaternion.identity);

            public void Box(Material material, Vector3 position, Vector3 size, Quaternion rotation)
            {
                var half = size * .5f;
                Vector3 Corner(int x, int y, int z) => position + rotation * At(x * half.x, y * half.y, z * half.z);
                var a = Corner(-1, -1, -1);
                var b = Corner(1, -1, -1);
                var c = Corner(1, -1, 1);
                var d = Corner(-1, -1, 1);
                var e = Corner(-1, 1, -1);
                var f = Corner(1, 1, -1);
                var g = Corner(1, 1, 1);
                var h = Corner(-1, 1, 1);
                var geometry = Section(material);
                geometry.Quad(b, a, e, f);
                geometry.Quad(d, c, g, h);
                geometry.Quad(a, d, h, e);
                geometry.Quad(c, b, f, g);
                geometry.Quad(a, b, c, d);
                geometry.Quad(h, g, f, e);
            }

            public void Tube(Material material, Vector3 bottom, Vector3 top,
                float bottomX, float bottomZ, float topX, float topZ, int sides = 12)
            {
                var delta = top - bottom;
                if (delta.sqrMagnitude < .00000001f) return;
                var orientation = Quaternion.FromToRotation(Vector3.up, delta);
                Revolve(material, bottom, orientation, new[] { At(0, bottomX, bottomZ), At(delta.magnitude, topX, topZ) },
                    sides, 1, 0);
            }

            // Each profile row stores height, half-width and half-depth. Ripple breaks the uniform drape.
            public void Profile(Material material, DisplayPose pose, Vector3[] profile, int sides = 20,
                float squareness = .81f, float ripple = 0)
            {
                Revolve(material, pose.Origin, pose.Rotation, profile, sides, squareness, ripple);
            }

            void Revolve(Material material, Vector3 origin, Quaternion rotation, Vector3[] profile,
                int sides, float exponent, float ripple)
            {
                var geometry = Section(material);
                int first = geometry.Vertices.Count;
                for (int ring = 0; ring < profile.Length; ring++)
                {
                    var row = profile[ring];
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = 2 * Mathf.PI * i / sides;
                        float s = Mathf.Sin(angle), c = -Mathf.Cos(angle);
                        float fold = ripple * (Mathf.Sin(angle * 5 + ring * .62f) + .36f * Mathf.Cos(angle * 9 - ring));
                        float x = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), exponent) * (row.y + fold);
                        float z = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), exponent) * (row.z + fold);
                        geometry.Add(origin + rotation * At(x, row.x, z), i / (float)sides, row.x * 2f);
                    }
                    if (ring == 0) continue;
                    int upper = first + ring * sides;
                    int lower = upper - sides;
                    for (int i = 0; i < sides; i++)
                    {
                        int next = (i + 1) % sides;
                        geometry.Triangle(lower + i, upper + i, upper + next);
                        geometry.Triangle(lower + i, upper + next, lower + next);
                    }
                }
                Cap(geometry, first, sides, false);
                Cap(geometry, first + (profile.Length - 1) * sides, sides, true);
            }

            static void Cap(Geometry geometry, int start, int count, bool top)
            {
                int first = geometry.Vertices.Count;
                for (int i = 0; i < count; i++)
                    geometry.Add(geometry.Vertices[start + i], .5f, .5f);
                for (int i = 1; i < count - 1; i++)
                    geometry.Triangle(first, first + (top ? i + 1 : i), first + (top ? i : i + 1));
            }

            public void Flush(string name, System.Action<GameObject, Mesh, Material> configureRenderer = null)
            {
                var group = new GameObject(name) { hideFlags = parent.gameObject.hideFlags, layer = parent.gameObject.layer };
                group.transform.SetParent(parent, false);
                foreach (var (material, geometry) in sections)
                {
                    var mesh = new Mesh { name = name + " · " + material.name };
                    if (geometry.Vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
                    mesh.SetVertices(geometry.Vertices);
                    mesh.SetUVs(0, geometry.UV);
                    mesh.SetTriangles(geometry.Triangles, 0);
                    mesh.RecalculateNormals();
                    if (material.IsKeywordEnabled("_NORMALMAP")) mesh.RecalculateTangents();
                    owned.Add(mesh);
                    var part = new GameObject(material.name) { hideFlags = group.hideFlags, layer = group.layer };
                    part.transform.SetParent(group.transform, false);
                    if (configureRenderer != null)
                        configureRenderer(part, mesh, material);
                    else
                    {
                        part.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = part.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = material;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    mesh.UploadMeshData(true);
                }
                sections.Clear();
            }
        }
    }
}
