using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierChartHolograms : MonoBehaviour
    {
        readonly List<Material> materials = new();
        Mesh globe;

        internal static void Install(Transform ship)
        {
            var chart = ship.Find("Operations Hub/Planetary Chart");
            if (!chart || chart.TryGetComponent<CarrierChartHolograms>(out _)) return;
            var lineShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!lineShader) return;
            var projection = chart.gameObject.AddComponent<CarrierChartHolograms>();
            projection.globe = BuildGlobe();
            var hologram = Shader.Find("FarAwayHome/Companion Hologram");
            projection.AddPlanet("Mars", new(-.69f, .57f, .37f), .46f, new Color(1f, .39f, .24f), hologram, lineShader);
            projection.AddPlanet("Earth", new(.72f, .59f, -.20f), .55f, new Color(.22f, .77f, 1f), hologram, lineShader);
            projection.AddPlanet("Moon", new(1.03f, .52f, .08f), .19f, new Color(.66f, .79f, 1f), hologram, lineShader);
            projection.AddPlanet("Europa", new(-.33f, .43f, -.75f), .24f, new Color(.50f, .94f, .86f), hologram, lineShader);
        }

        void AddPlanet(string body, Vector3 position, float diameter, Color color, Shader hologram, Shader lineShader)
        {
            var original = transform.Find(body);
            var anchor = new GameObject(body + " hologram").transform;
            anchor.SetParent(transform, false);
            anchor.localPosition = original ? original.localPosition : position;
            anchor.localRotation = Quaternion.Euler(15f, 0f, 18f);
            anchor.localScale = Vector3.one * diameter;
            if (original) original.gameObject.SetActive(false);

            var renderer = anchor.gameObject.AddComponent<MeshRenderer>();
            anchor.gameObject.AddComponent<MeshFilter>().sharedMesh = globe;
            var tint = color;
            tint.a = .35f;
            var shell = hologram ? new Material(hologram) : HomeCompanionShower.TransparentMaterial(lineShader, body + " projection");
            if (hologram) shell.SetColor("_Tint", tint);
            else shell.SetColor("_BaseColor", tint);
            materials.Add(shell);
            renderer.sharedMaterial = shell;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var beam = HomeCompanionShower.TransparentMaterial(lineShader, body + " grid");
            color.a = .78f;
            beam.SetColor("_BaseColor", color);
            materials.Add(beam);
            foreach (float height in new[] { -.32f, -.17f, 0f, .17f, .32f })
                Ring(anchor, beam, Vector3.up * height, Quaternion.identity, Mathf.Sqrt(.255f - height * height));
            for (int i = 0; i < 3; i++)
                Ring(anchor, beam, Vector3.zero, Quaternion.Euler(0, i * 60f, 90f), .505f);

            var motion = anchor.gameObject.AddComponent<SpaceshipHologramMotion>();
            motion.DegreesPerSecond = new Vector3(0f, 18f, 0f);
            motion.BobAmplitude = .024f;
            motion.PhaseOffset = position.x;
        }

        static void Ring(Transform parent, Material material, Vector3 center, Quaternion rotation, float radius)
        {
            var ring = new GameObject("Projection grid").AddComponent<LineRenderer>();
            ring.transform.SetParent(parent, false);
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.widthMultiplier = .009f;
            ring.sharedMaterial = material;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            var points = new Vector3[64];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = 2f * Mathf.PI * i / points.Length;
                points[i] = center + rotation * new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }
            ring.positionCount = points.Length;
            ring.SetPositions(points);
        }

        static Mesh BuildGlobe()
        {
            const int columns = 48;
            const int rows = 24;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            for (int row = 0; row <= rows; row++)
            {
                float latitude = Mathf.PI * (row / (float)rows - .5f);
                for (int column = 0; column <= columns; column++)
                {
                    float longitude = 2f * Mathf.PI * column / columns;
                    var normal = new Vector3(Mathf.Cos(latitude) * Mathf.Cos(longitude),
                        Mathf.Sin(latitude), Mathf.Cos(latitude) * Mathf.Sin(longitude));
                    vertices.Add(normal * .5f);
                    normals.Add(normal);
                    if (row == rows || column == columns) continue;
                    int a = row * (columns + 1) + column;
                    int b = a + columns + 1;
                    faces.Add(a); faces.Add(b); faces.Add(a + 1);
                    faces.Add(a + 1); faces.Add(b); faces.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = "Smooth chart projection globe" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(faces, 0);
            return mesh;
        }

        void OnDestroy()
        {
            Dispose(globe);
            foreach (var material in materials) Dispose(material);
        }

        static void Dispose(Object asset)
        {
            if (!asset) return;
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }
    }
}
