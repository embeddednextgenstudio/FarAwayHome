using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Replaces the simple bottles baked into "Market sail Market hall" with wine bottles.
public static class LongwaveWineBottles
{
    const string Root = "Assets/Glass Meridian/Longwave Sphere";
    const string PrefabPath = Root + "/Longwave Sphere.prefab";
    const string Out = Root + "/Wine";
    const string Target = "Market sail Market hall";
    const int Segments = 40;

    // Bottle base positions and heights, measured from the original mesh.
    static readonly Vector4[] Spots =
    {
        new(-6.92f, 8.05f, -3.38f, .34f), new(5.88f, 8.05f, -3.38f, .34f),
        new(-6.92f, 8.05f, 1.22f, .34f), new(5.88f, 8.05f, 1.22f, .34f),
        new(-6.66f, 8.35f, 5.81f, .374f), new(-4.58f, 8.35f, 5.81f, .374f),
        new(-1.06f, 8.35f, 5.81f, .374f), new(1.02f, 8.35f, 5.81f, .374f),
        new(4.54f, 8.35f, 5.81f, .374f), new(6.62f, 8.35f, 5.81f, .374f)
    };

    [MenuItem("Far Away Home/Longwave/Upgrade Wine Bottles")]
    static void Run()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            MeshFilter filter = null;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                if (f.name == Target) filter = f;
            if (!filter)
            {
                Debug.LogError("Could not find " + Target + " in the prefab.");
                return;
            }

            if (!AssetDatabase.IsValidFolder(Out)) AssetDatabase.CreateFolder(Root, "Wine");
            bool capsRemoved = RemoveOldCaps(root);
            if (filter.sharedMesh.name.EndsWith("no bottles"))
            {
                if (capsRemoved) PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log("Bottles were already upgraded. Old caps removed: " + capsRemoved);
                return;
            }

            // Copy the mesh and drop only the low triangles (the bottles). The sails stay.
            var trimmed = Object.Instantiate(filter.sharedMesh);
            trimmed.name = Target + " no bottles";
            var vertices = trimmed.vertices;
            for (int s = 0; s < trimmed.subMeshCount; s++)
            {
                var source = trimmed.GetTriangles(s);
                var keep = new List<int>();
                for (int i = 0; i < source.Length; i += 3)
                    if (vertices[source[i]].y > 12f)
                        keep.AddRange(new[] { source[i], source[i + 1], source[i + 2] });
                trimmed.SetTriangles(keep, s);
            }
            trimmed.RecalculateBounds();
            AssetDatabase.CreateAsset(trimmed, Out + "/SailsOnly.asset");
            filter.sharedMesh = trimmed;

            // Profiles are (radius, height) for a bottle 1 unit tall.
            var glass = Lathe("Glass", new Vector2[] {
                new(0,.03f), new(.09f,0), new(.118f,.008f), new(.125f,.035f), new(.125f,.58f),
                new(.12f,.63f), new(.1f,.675f), new(.065f,.715f), new(.046f,.75f), new(.042f,.8f),
                new(.042f,.96f), new(.05f,.965f), new(.05f,.99f), new(0,.99f) }, 1);
            var label = Lathe("Label", new Vector2[] { new(.1262f,.19f), new(.1262f,.48f) }, 2);
            var foil = Lathe("Foil", new Vector2[] {
                new(.044f,.84f), new(.045f,.955f), new(.052f,.963f), new(.052f,.995f), new(0,1f) }, 1);

            var paper = Material("Label", Color.white, 0f, .25f, LabelTexture());
            var glasses = new[] {
                Material("Red wine glass", new Color(.025f,.055f,.025f), 0f, .94f),
                Material("White wine glass", new Color(.36f,.33f,.08f), 0f, .94f),
                Material("Rose wine glass", new Color(.55f,.17f,.15f), 0f, .94f) };
            var foils = new[] {
                Material("Burgundy foil", new Color(.23f,.015f,.035f), .7f, .6f),
                Material("Gold foil", new Color(.7f,.52f,.2f), .9f, .65f),
                Material("Black foil", new Color(.02f,.02f,.02f), .7f, .55f) };

            for (int i = 0; i < Spots.Length; i++)
            {
                var bottle = new GameObject("Wine bottle " + (i + 1));
                bottle.transform.SetParent(filter.transform, false);
                bottle.transform.localPosition = (Vector3)Spots[i];
                bottle.transform.localRotation = Quaternion.Euler(0, i * 47, 0);
                bottle.transform.localScale = Vector3.one * Spots[i].w;
                Part(bottle, glass, glasses[i % 3]);
                Part(bottle, label, paper);
                Part(bottle, foil, foils[i % 3]);
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Upgraded " + Spots.Length + " wine bottles.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // The old caps are baked into a second mesh, "Market copper Market hall".
    static bool RemoveOldCaps(GameObject root)
    {
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name != "Market copper Market hall" || filter.sharedMesh.name.EndsWith("no caps")) continue;
            var mesh = Object.Instantiate(filter.sharedMesh);
            mesh.name = filter.name + " no caps";
            var v = mesh.vertices;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var source = mesh.GetTriangles(s);
                var keep = new List<int>();
                for (int i = 0; i < source.Length; i += 3)
                    if (!(IsCap(v[source[i]]) && IsCap(v[source[i + 1]]) && IsCap(v[source[i + 2]])))
                        keep.AddRange(new[] { source[i], source[i + 1], source[i + 2] });
                mesh.SetTriangles(keep, s);
            }
            AssetDatabase.CreateAsset(mesh, Out + "/CopperWithoutCaps.asset");
            filter.sharedMesh = mesh;
            return true;
        }
        return false;
    }

    static bool IsCap(Vector3 p)
    {
        foreach (var s in Spots)
            if (Mathf.Abs(p.x - s.x) < .06f && Mathf.Abs(p.z - s.z) < .06f
                && p.y > s.y + s.w - .03f && p.y < s.y + s.w + .02f) return true;
        return false;
    }

    static void Part(GameObject parent, Mesh mesh, Material material)
    {
        var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent.transform, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static Mesh Lathe(string name, Vector2[] profile, float wraps)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>();
        var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i < profile.Length; i++)
        {
            var d = (profile[Mathf.Min(i + 1, profile.Length - 1)] - profile[Mathf.Max(i - 1, 0)]).normalized;
            for (int j = 0; j <= Segments; j++)
            {
                float u = j / (float)Segments, a = u * Mathf.PI * 2;
                v.Add(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x));
                n.Add(new Vector3(Mathf.Cos(a) * d.y, -d.x, Mathf.Sin(a) * d.y).normalized);
                uv.Add(new Vector2(u * wraps, i / (float)(profile.Length - 1)));
            }
        }
        for (int i = 0; i < profile.Length - 1; i++)
            for (int j = 0; j < Segments; j++)
            {
                int a = i * (Segments + 1) + j, b = a + Segments + 1;
                t.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        AssetDatabase.CreateAsset(mesh, Out + "/" + name + ".asset");
        return mesh;
    }

    static Material Material(string name, Color color, float metallic, float smooth, Texture map = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (map) m.SetTexture("_BaseMap", map);
        AssetDatabase.CreateAsset(m, Out + "/" + name + ".mat");
        return m;
    }

    // Cream paper with a gold border and a small grape cluster.
    static Texture2D LabelTexture()
    {
        const int w = 512, h = 256;
        var tex = new Texture2D(w, h);
        var grapes = new Vector2[] { new(220,160), new(256,160), new(292,160),
            new(238,129), new(274,129), new(256,98) };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = new Color(.91f, .86f, .72f) * (.95f + .08f * Mathf.PerlinNoise(x * .2f, y * .2f));
                int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                if (edge > 10 && edge < 18 || Mathf.Abs(y - 56) < 3 && x > 140 && x < 372)
                    c = new Color(.62f, .45f, .16f);
                foreach (var g in grapes)
                    if (Vector2.Distance(g, new Vector2(x, y)) < 19) c = new Color(.3f, .04f, .12f);
                c.a = 1;
                tex.SetPixel(x, y, c);
            }
        var path = Out + "/Wine label.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
