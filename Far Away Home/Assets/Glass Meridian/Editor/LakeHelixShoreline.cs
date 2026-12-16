using UnityEngine;

public static class LakeHelixShoreline
{
    const float WestTransition = 24f;
    const float OuterTransition = 33f;
    const float OuterRimHeight = -6.1f;
    const float SeamClearance = .12f;

    internal static float BaseHeight(float x, float z)
    {
        float radius = new Vector2(x / 105f, z / 75f).magnitude;
        float height = Mathf.Lerp(-4.2f, .36f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1f, radius)));
        if (radius > 1f) height += Mathf.Sin(x * .07f) * Mathf.Sin(z * .05f) * .13f;
        return height;
    }

    public static int BlendEdges(Mesh mesh, Transform shore, MeshCollider plateau)
    {
        var vertices = mesh.vertices;
        var bounds = mesh.bounds;
        Physics.SyncTransforms();
        int changed = 0;
        for (int i = 0; i < vertices.Length; i++)
        {
            var vertex = vertices[i];
            float west = vertex.x - bounds.min.x;
            float openEdge = Mathf.Min(bounds.max.x - vertex.x,
                Mathf.Min(vertex.z - bounds.min.z, bounds.max.z - vertex.z));
            if (west >= WestTransition && openEdge >= OuterTransition) continue;

            float original = BaseHeight(vertex.x, vertex.z);
            float height = original;
            if (west < WestTransition)
            {
                var edge = shore.TransformPoint(new Vector3(bounds.min.x, 0f, vertex.z));
                float rim = OuterRimHeight;
                float rayTop = plateau.bounds.max.y + 2f;
                if (plateau.Raycast(new Ray(new Vector3(edge.x, rayTop, edge.z), Vector3.down), out var hit,
                    rayTop - plateau.bounds.min.y + 2f))
                    rim = shore.InverseTransformPoint(hit.point - Vector3.up * SeamClearance).y;
                height = Taper(original, rim, west, WestTransition);
            }
            if (openEdge < OuterTransition)
                height = Mathf.Min(height, Taper(original, OuterRimHeight, openEdge, OuterTransition));

            // Existing sculpting can already be lower than the generated profile.
            if (vertex.y <= height + .0001f) continue;
            vertex.y = height;
            vertices[i] = vertex;
            changed++;
        }

        if (changed > 0) mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return changed;
    }

    static float Taper(float height, float rim, float distance, float width) =>
        Mathf.Lerp(Mathf.Min(height, rim), height, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distance / width)));
}
