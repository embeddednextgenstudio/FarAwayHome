using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Gameplay
{
    public sealed class FreeJetThrusters : MonoBehaviour
    {
        readonly Transform[] jets = new Transform[2];
        Material plasma;
        Mesh plume;
        float length;
        public float Throttle = .5f;
        internal bool Backpack;

        void Start()
        {
            var shader = Shader.Find("FarAwayHome/Effects/Soft Flow");
            if (!shader) return;
            if (!GetHullBounds(out var bounds)) return;

            plasma = new Material(shader);
            plasma.SetColor("_Tint", new Color(.16f, .52f, 1.15f));
            plume = MakePlume();
            length = Backpack ? .65f : Mathf.Max(.2f, bounds.size.z * .16f);
            float width = Backpack ? .075f : Mathf.Max(.015f, bounds.size.x * .056f);

            var sockets = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string label = t.name.ToLowerInvariant();
                if (label.Contains("nozzle") || label.Contains("exhaust_socket") || label.Contains("thruster_socket"))
                    sockets.Add(t);
            }
            sockets.Sort((a, b) => transform.InverseTransformPoint(a.position).x.CompareTo(transform.InverseTransformPoint(b.position).x));
            for (int i = 0; i < jets.Length; i++)
            {
                var anchor = new GameObject("Soft ion exhaust");
                anchor.layer = gameObject.layer;
                anchor.transform.SetParent(transform, false);
                anchor.transform.localPosition = sockets.Count >= 2
                    ? transform.InverseTransformPoint(sockets[i == 0 ? 0 : sockets.Count - 1].position)
                    : new Vector3(bounds.center.x + bounds.size.x * (i == 0 ? -.095f : .095f),
                        bounds.center.y, bounds.min.z + bounds.size.z * .065f);
                if (Backpack)
                {
                    anchor.transform.localPosition = new Vector3(i == 0 ? -.2f : .2f, -.31f, -.01f);
                    anchor.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                }
                anchor.transform.localScale = new Vector3(width, width, length);
                anchor.AddComponent<MeshFilter>().sharedMesh = plume;
                var visual = anchor.AddComponent<MeshRenderer>();
                visual.sharedMaterial = plasma;
                visual.shadowCastingMode = ShadowCastingMode.Off;
                visual.receiveShadows = false;
                jets[i] = anchor.transform;
            }
            Update();
        }

        bool GetHullBounds(out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var box = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = box.center + Vector3.Scale(box.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var point = transform.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                    if (found) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); found = true; }
                }
            }
            return found;
        }

        static Mesh MakePlume()
        {
            var points = new Vector3[12];
            var uv = new Vector2[12];
            var indices = new int[18];
            for (int i = 0; i < 3; i++)
            {
                int v = i * 4, k = i * 6;
                float angle = i * Mathf.PI / 3f;
                var side = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                points[v] = -side;
                points[v + 1] = side;
                points[v + 2] = -side + Vector3.back;
                points[v + 3] = side + Vector3.back;
                uv[v] = Vector2.zero; uv[v + 1] = Vector2.right; uv[v + 2] = Vector2.up; uv[v + 3] = Vector2.one;
                indices[k] = v; indices[k + 1] = v + 1; indices[k + 2] = v + 2;
                indices[k + 3] = v + 2; indices[k + 4] = v + 1; indices[k + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Soft plasma flow", vertices = points, uv = uv, triangles = indices };
            mesh.RecalculateBounds();
            return mesh;
        }

        void Update()
        {
            if (!plasma) return;
            float throttle = Mathf.Clamp01(Throttle);
            plasma.SetFloat("_Power", throttle <= .01f ? 0f : Mathf.Lerp(.35f, 1f, throttle));
            foreach (var jet in jets)
            {
                if (!jet) continue;
                if (Backpack) jet.gameObject.SetActive(throttle > .01f);
                var scale = jet.localScale;
                scale.z = length * (.32f + throttle * .95f + Mathf.Sin(Time.time * 32f) * .04f);
                jet.localScale = scale;
            }
        }

        void OnDestroy()
        {
            foreach (var jet in jets) if (jet) Destroy(jet.gameObject);
            if (plasma) Destroy(plasma);
            if (plume) Destroy(plume);
        }
    }
}
