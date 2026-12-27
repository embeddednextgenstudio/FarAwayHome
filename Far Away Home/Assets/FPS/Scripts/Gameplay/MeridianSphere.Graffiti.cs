using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianSphere
    {
        const float GraffitiSize = 2.6f;

        readonly List<(Vector3 point, Vector3 normal, float size)> graffitiSpots = new();

        // Keeps a painting only where the whole square lies flat on the same wall.
        void AddGraffitiSpot(BoxCollider wall, Vector3 point, Vector3 normal)
        {
            float size = Mathf.Min(GraffitiSize, wall.bounds.size.y * .8f);
            var right = Vector3.Cross(Vector3.up, normal).normalized;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    var corner = point + (right * x + Vector3.up * y) * size * .46f;
                    if (!wall.Raycast(new Ray(corner + normal, -normal), out var hit, 1.1f) ||
                        Mathf.Abs(Vector3.Dot(hit.point - point, normal)) > .02f) return;
                }
            foreach (var spot in graffitiSpots)
                if ((spot.point - point).sqrMagnitude < size * size) return;
            graffitiSpots.Add((point, normal, size));
        }

        // Every PNG in Resources/Graffiti is used, so new artwork needs no code changes.
        void PaintGraffiti()
        {
            var art = Resources.LoadAll<Texture2D>("Graffiti");
            var shader = Resources.Load<Shader>("GraffitiPaint");
            if (art.Length == 0 || !shader || !shader.isSupported) return;
            System.Array.Sort(art, (a, b) => string.CompareOrdinal(a.name, b.name));
            var paints = new Material[art.Length];
            for (int i = 0; i < art.Length; i++)
            {
                art[i].wrapMode = TextureWrapMode.Clamp;
                art[i].anisoLevel = 8;
                paints[i] = new Material(shader) { name = "Graffiti " + art[i].name };
                paints[i].SetTexture("_BaseMap", art[i]);
                finishes.Add(paints[i]);
            }

            // Fixed order, so each wall shows the same artwork on every visit.
            graffitiSpots.Sort((a, b) => a.point.x != b.point.x ? a.point.x.CompareTo(b.point.x) :
                a.point.z != b.point.z ? a.point.z.CompareTo(b.point.z) : a.point.y.CompareTo(b.point.y));

            var placed = new List<Vector3>[art.Length];
            for (int i = 0; i < art.Length; i++) placed[i] = new List<Vector3>();
            foreach (var (point, normal, size) in graffitiSpots)
            {
                // Pick the artwork whose nearest copy is farthest away; unused ones go first.
                int best = 0;
                float bestDistance = -1;
                for (int i = 0; i < art.Length; i++)
                {
                    float nearest = float.MaxValue;
                    foreach (var other in placed[i]) nearest = Mathf.Min(nearest, (other - point).sqrMagnitude);
                    if (nearest > bestDistance) { bestDistance = nearest; best = i; }
                }
                placed[best].Add(point);

                // A Unity quad faces -z, so its forward points into the wall.
                var mural = Part(transform, "Graffiti " + art[best].name, Vector3.zero, Vector3.one, paints[best], PrimitiveType.Quad);
                mural.SetPositionAndRotation(point + normal * .025f, Quaternion.LookRotation(-normal));
                var parentScale = transform.lossyScale;
                mural.localScale = new Vector3(size / parentScale.x, size / parentScale.y, 1);
                mural.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            graffitiSpots.Clear();
        }
    }
}
