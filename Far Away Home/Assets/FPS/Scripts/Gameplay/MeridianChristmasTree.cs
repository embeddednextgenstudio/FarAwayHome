using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed class MeridianChristmasTree : MonoBehaviour
    {
        const string MapName = "Christmas tree · Glass Meridian";
        static readonly Vector3 Plaza = new(983f, -5.83f, -61f);
        static readonly Color[] LightColors = { new(1f,.22f,.14f), new(.30f,1f,.49f), new(.22f,.53f,1f), new(1f,.76f,.24f) };
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        readonly List<Object> owned = new();
        readonly MeshRenderer[] strands = new MeshRenderer[LightColors.Length];
        Transform waypoint;
        FieldTerminal registeredMap;
        MaterialPropertyBlock lights;
        float nextTwinkle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main_Scene" || FindAnyObjectByType<MeridianChristmasTree>()) return;
            var tree = new GameObject("Glass Meridian Christmas tree");
            SceneManager.MoveGameObjectToScene(tree, scene);
            tree.AddComponent<MeridianChristmasTree>();
        }

        IEnumerator Start()
        {
            Vector3 site = default;
            for (int attempt = 0; attempt < 15; attempt++)
            {
                yield return new WaitForSecondsRealtime(.5f);
                if (FindSite(out site)) break;
            }
            if (site == default) yield break;
            transform.position = site;
            BuildTree();
            waypoint = new GameObject("Christmas tree approach").transform;
            waypoint.SetParent(transform, false);
            waypoint.localPosition = new Vector3(3.2f, 0, 1f);
            while (!FieldTerminal.Instance) yield return new WaitForSecondsRealtime(.5f);
            registeredMap = FieldTerminal.Instance;
            var locations = new List<FieldTerminal.Location>(registeredMap.Locations ?? System.Array.Empty<FieldTerminal.Location>());
            locations.Add(new FieldTerminal.Location { Name = MapName, Point = waypoint });
            registeredMap.Locations = locations.ToArray();
        }

        static bool FindSite(out Vector3 site)
        {
            foreach (var offset in new[] { Vector3.zero, new Vector3(-4,0,0), new Vector3(-4,0,4) })
            {
                var candidate = Plaza + offset;
                if (!Physics.Raycast(candidate + Vector3.up * 3f, Vector3.down, out var floor, 6f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    floor.collider.name != "Foundations" || floor.normal.y < .85f ||
                    Mathf.Abs(floor.point.y - Plaza.y) > 1.4f) continue;
                if (Physics.CheckBox(floor.point + Vector3.up * 3.45f, new Vector3(2.55f,3.15f,2.55f),
                    Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(floor.point + Vector3.up * 1.1f, Vector3.up, 20f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                site = floor.point + Vector3.up * .025f;
                return true;
            }
            site = default;
            return false;
        }

        void BuildTree()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (!lit || !unlit) return;
            var wood = Paint(lit, new Color(.19f,.24f,.27f));
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Fir trunk";
            trunk.transform.SetParent(transform, false);
            trunk.transform.localPosition = Vector3.up * .47f;
            trunk.transform.localScale = new Vector3(.72f,.47f,.72f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = wood;
            Destroy(trunk.GetComponent<Collider>());

            for (int tier = 0; tier < 5; tier++)
            {
                float y = .8f + tier * .96f;
                float radius = 2.52f - tier * .41f;
                var pine = Paint(unlit, Color.Lerp(new Color(.015f,.18f,.21f), new Color(.08f,.53f,.48f), tier / 4f));
                const int tips = 32;
                var vertices = new Vector3[tips * 2 + 1];
                var faces = new List<int>();
                vertices[^1] = new Vector3(0,y+2.25f,0);
                for (int i = 0; i < tips; i++)
                {
                    float angle = (i + tier * .35f) * 2f * Mathf.PI / tips;
                    var ray = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    vertices[i] = Vector3.up * (y + (i % 2) * .17f) + ray * radius * (i % 2 == 0 ? 1f : .93f);
                    vertices[i+tips] = Vector3.up * (y + .63f) + ray * radius * .78f;
                    int next = (i+1)%tips;
                    faces.AddRange(new[] { i, i+tips, next, next, i+tips, next+tips, i+tips, vertices.Length-1, next+tips });
                }
                DrawMesh("Colony light sculpture · tier "+tier, vertices, faces.ToArray(), pine);
            }

            var marble = Paint(unlit, Color.white);
            lights = new MaterialPropertyBlock();
            for (int strand = 0; strand < strands.Length; strand++)
            {
                var vertices = new List<Vector3>();
                var faces = new List<int>();
                for (int bulb = 0; bulb < 25; bulb++)
                {
                    int tier = bulb % 5;
                    float angle = (bulb / 5 * 4 + strand) * Mathf.PI / 10f + tier * .7f;
                    float height = .91f + tier * .96f + .22f * ((strand + bulb / 5) % 3);
                    float radius = (2.52f - tier * .41f) * (.98f - .055f * ((strand + bulb / 5) % 3));
                    AddBulb(new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius), vertices, faces);
                }
                strands[strand] = DrawMesh("Christmas lights", vertices.ToArray(), faces.ToArray(), marble);
                SetLamp(strand, 1.4f);
            }

            var starMaterial = Paint(unlit, new Color(1f,.67f,.12f) * 2.7f);
            for (int view = 0; view < 2; view++)
            {
                var vertices = new Vector3[11];
                vertices[10] = Vector3.up * 7.27f;
                var faces = new List<int>();
                var turn = Quaternion.Euler(0,90f*view,0);
                for (int i = 0; i < 10; i++)
                {
                    float a = i * Mathf.PI / 5f;
                    float radius = i % 2 == 0 ? .68f : .29f;
                    vertices[i] = vertices[10] + turn * new Vector3(Mathf.Sin(a)*radius,Mathf.Cos(a)*radius,0);
                    int next = (i+1)%10;
                    faces.AddRange(new[] { i,next,10,next,i,10 });
                }
                DrawMesh("Golden star", vertices, faces.ToArray(), starMaterial);
            }
        }

        static void AddBulb(Vector3 point, List<Vector3> vertices, List<int> faces)
        {
            int start = vertices.Count;
            vertices.AddRange(new[] { point+Vector3.up*.086f, point+Vector3.down*.086f,
                point+Vector3.right*.083f, point+Vector3.forward*.083f,
                point+Vector3.left*.083f, point+Vector3.back*.083f });
            for (int i = 0; i < 4; i++)
            {
                int a = start+2+i, b = start+2+(i+1)%4;
                faces.AddRange(new[] { start,b,a,start+1,a,b });
            }
        }

        Material Paint(Shader shader, Color color)
        {
            var material = new Material(shader) { color = color };
            owned.Add(material);
            return material;
        }

        MeshRenderer DrawMesh(string label, Vector3[] vertices, int[] faces, Material material)
        {
            var mesh = new Mesh { name = label, vertices = vertices, triangles = faces };
            mesh.RecalculateNormals();
            owned.Add(mesh);
            var part = new GameObject(label);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        void Update()
        {
            if (lights == null || Time.unscaledTime < nextTwinkle) return;
            nextTwinkle = Time.unscaledTime + .12f;
            var camera = Camera.main;
            if (!camera || (camera.transform.position - transform.position).sqrMagnitude > 160f * 160f) return;
            for (int i = 0; i < strands.Length; i++)
            {
                float pulse = Mathf.Sin(Time.unscaledTime * (2.9f+i*.28f)+i*1.9f);
                SetLamp(i, Mathf.Lerp(.37f,2.45f,Mathf.SmoothStep(0f,1f,(pulse+1f)*.5f)));
            }
        }

        void SetLamp(int strand, float brightness)
        {
            lights.SetColor(BaseColor, LightColors[strand]*brightness);
            strands[strand].SetPropertyBlock(lights);
        }

        void OnDestroy()
        {
            if (registeredMap && registeredMap.Locations != null)
            {
                var locations = new List<FieldTerminal.Location>(registeredMap.Locations);
                locations.RemoveAll(item => item.Point == waypoint);
                registeredMap.Locations = locations.ToArray();
            }
            foreach (var asset in owned) if (asset) Destroy(asset);
        }
    }
}
