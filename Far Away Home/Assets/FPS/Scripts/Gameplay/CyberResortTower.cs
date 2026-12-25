using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Replaces the look of "Tower core Beach Resort Building" with a tall cyberpunk landmark.
// Only renderers are hidden; the authored colliders, podium and interiors stay as they are.
public class CyberResortTower : MonoBehaviour
{
    const string TargetName = "Tower core Beach Resort Building";
    const float Floor = 2.75f, Bay = 1.6f;

    sealed class Geo
    {
        public readonly List<Vector3> V = new(), N = new();
        public readonly List<Vector2> UV = new(), Cell = new();
        public readonly List<int> T = new();

        public void Vertex(Vector3 v, Vector3 n, Vector2 uv, Vector2 cell)
        {
            V.Add(v); N.Add(n); UV.Add(uv); Cell.Add(cell);
        }
    }

    readonly Dictionary<Material, Geo> geo = new();
    readonly List<Object> owned = new();
    Material glass, alloy, dark, cyan, magenta, orange;
    Light beacon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Main_Scene" || FindAnyObjectByType<CyberResortTower>()) return;
        new GameObject("Cyber resort tower").AddComponent<CyberResortTower>();
    }

    IEnumerator Start()
    {
        Debug.Log("[CyberTower] Script is running, looking for " + TargetName);
        GameObject core = null;
        for (int tries = 0; !core; tries++)
        {
            core = GameObject.Find(TargetName);
            if (core) break;
            if (tries == 5) Debug.LogWarning("[CyberTower] No active object called '" + TargetName + "' yet.");
            yield return new WaitForSecondsRealtime(2f);
        }
        var renderer = core.GetComponent<Renderer>();
        if (!renderer) { Debug.LogError("[CyberTower] The target has no Renderer."); yield break; }
        Build(core.transform, renderer.bounds);
    }

    Material Make(string shaderName, string name, Color color)
    {
        var m = new Material(Shader.Find(shaderName)) { name = name };
        m.SetColor("_BaseColor", color);
        owned.Add(m);
        return m;
    }

    Geo For(Material m)
    {
        if (!geo.TryGetValue(m, out var g)) geo.Add(m, g = new Geo());
        return g;
    }

    // Outline of a box with cut corners, ordered anticlockwise seen from above.
    static Vector2[] Oct(float x, float z, float hx, float hz, float cut)
    {
        cut = Mathf.Min(cut, Mathf.Min(hx, hz) * .8f);
        return new[] {
            new Vector2(x + hx, z - hz + cut), new Vector2(x + hx, z + hz - cut),
            new Vector2(x + hx - cut, z + hz), new Vector2(x - hx + cut, z + hz),
            new Vector2(x - hx, z + hz - cut), new Vector2(x - hx, z - hz + cut),
            new Vector2(x - hx + cut, z - hz), new Vector2(x + hx - cut, z - hz) };
    }

    static Vector2[] Circle(float x, float z, float r, int sides = 24)
    {
        var p = new Vector2[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            p[i] = new Vector2(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r);
        }
        return p;
    }

    // Faceted solid between two outlines with the same number of points.
    void Loft(Material m, Vector2[] low, float y0, Vector2[] high, float y1, bool caps = true)
    {
        var g = For(m);
        bool window = m == glass;
        float along = 0;
        for (int i = 0; i < low.Length; i++)
        {
            int j = (i + 1) % low.Length;
            Vector3 a = new(low[i].x, y0, low[i].y), b = new(high[i].x, y1, high[i].y);
            Vector3 c = new(high[j].x, y1, high[j].y), d = new(low[j].x, y0, low[j].y);
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            float width = (d - a).magnitude;
            float u0 = window ? along / Bay : along / 3f, u1 = window ? (along + width) / Bay : (along + width) / 3f;
            float v0 = window ? y0 / Floor : y0 / 3f, v1 = window ? y1 / Floor : y1 / 3f;
            var cell = new Vector2(Bay, Floor);
            int k = g.V.Count;
            g.Vertex(a, n, new Vector2(u0, v0), cell); g.Vertex(b, n, new Vector2(u0, v1), cell);
            g.Vertex(c, n, new Vector2(u1, v1), cell); g.Vertex(d, n, new Vector2(u1, v0), cell);
            g.T.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            along += width;
        }
        if (!caps) return;
        Cap(window ? dark : m, high, y1, Vector3.up);
        Cap(window ? dark : m, low, y0, Vector3.down);
    }

    void Cap(Material m, Vector2[] p, float y, Vector3 n)
    {
        var g = For(m);
        var mid = Vector2.zero;
        foreach (var v in p) mid += v / p.Length;
        int c = g.V.Count;
        g.Vertex(new Vector3(mid.x, y, mid.y), n, mid / 3f, Vector2.one);
        foreach (var v in p) g.Vertex(new Vector3(v.x, y, v.y), n, v / 3f, Vector2.one);
        for (int i = 0; i < p.Length; i++)
        {
            int a = c + 1 + i, b = c + 1 + (i + 1) % p.Length;
            g.T.AddRange(n.y > 0 ? new[] { c, b, a } : new[] { c, a, b });
        }
    }

    void Box(Material m, Vector3 c, Vector3 s)
    {
        var p = new[] {
            new Vector2(c.x + s.x * .5f, c.z - s.z * .5f), new Vector2(c.x + s.x * .5f, c.z + s.z * .5f),
            new Vector2(c.x - s.x * .5f, c.z + s.z * .5f), new Vector2(c.x - s.x * .5f, c.z - s.z * .5f) };
        Loft(m, p, c.y - s.y * .5f, p, c.y + s.y * .5f);
    }

    void Drum(Material m, float x, float z, float r, float y0, float y1) =>
        Loft(m, Circle(x, z, r), y0, Circle(x, z, r), y1);

    void Build(Transform core, Bounds b)
    {
        var shader = Resources.Load<Shader>("CyberTower/CyberTowerGlass");
        if (!shader) { Debug.LogError("[CyberTower] CyberTowerGlass.shader is missing from Assets/Resources/CyberTower."); return; }

        var building = core.parent;
        transform.SetParent(building, false);
        transform.SetPositionAndRotation(new Vector3(b.center.x, b.min.y, b.center.z), Quaternion.identity);
        var scale = building ? building.lossyScale : Vector3.one;
        transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);

        glass = new Material(shader) { name = "Cyber tower glass" };
        owned.Add(glass);
        // Names containing "glass" stay PBR: the anime restyle pass skips them.
        alloy = Make("Universal Render Pipeline/Lit", "Tower alloy · glass frame", new Color(.45f, .52f, .62f));
        dark = Make("Universal Render Pipeline/Lit", "Tower carbon · glass frame", new Color(.12f, .14f, .2f));
        var panel = PanelTexture();
        foreach (var m in new[] { alloy, dark })
        {
            m.SetTexture("_BaseMap", panel);
            m.SetFloat("_Metallic", .75f);
            m.SetFloat("_Smoothness", .6f);
        }
        cyan = Make("Universal Render Pipeline/Unlit", "Tower cyan neon", new Color(.1f, 2.6f, 3f));
        magenta = Make("Universal Render Pipeline/Unlit", "Tower magenta neon", new Color(3.2f, .2f, 2.2f));
        orange = Make("Universal Render Pipeline/Unlit", "Tower orange neon", new Color(3.4f, .9f, .08f));

        float X = b.extents.x, Z = b.extents.z, H = b.size.y;

        // Stepped base and shoulders.
        Loft(dark, Oct(0, 0, X + .5f, Z + .5f, 6), 0, Oct(0, 0, X + .5f, Z + .5f, 6), 1.4f);
        Loft(glass, Oct(0, 0, X * .9f, Z * .86f, 6), 1.4f, Oct(0, 0, X * .86f, Z * .82f, 6), H * .36f);
        Loft(alloy, Oct(0, 0, X * .9f, Z * .86f, 6), H * .36f, Oct(0, 0, X * .64f, Z * .66f, 5), H * .5f);
        Loft(cyan, Oct(0, 0, X * .91f, Z * .87f, 6), H * .36f, Oct(0, 0, X * .91f, Z * .87f, 6), H * .36f + .18f, false);

        // Central spine, narrowing in two steps.
        Loft(glass, Oct(0, 0, X * .46f, Z * .52f, 4), H * .5f, Oct(0, 0, X * .43f, Z * .48f, 4), H * 1.3f);
        Loft(alloy, Oct(0, 0, X * .48f, Z * .54f, 4), H * 1.3f, Oct(0, 0, X * .36f, Z * .4f, 4), H * 1.38f);
        Loft(glass, Oct(0, 0, X * .36f, Z * .4f, 3), H * 1.38f, Oct(0, 0, X * .33f, Z * .36f, 3), H * 1.72f);

        // Two unequal pylons with slanted tips.
        Pylon(-X * .57f, X * .13f, Z * .48f, H * 1.82f, magenta);
        Pylon(X * .52f, X * .14f, Z * .6f, H * 2.08f, cyan);

        // Sloped buttresses bracing the pylons.
        foreach (int side in new[] { -1, 1 })
        {
            Loft(dark, Oct(side * X * .82f, 0, X * .17f, Z * .5f, 1.5f), 1.4f,
                       Oct(side * X * .62f, 0, X * .05f, Z * .3f, .6f), H * .82f);
            // Short outer blades.
            Loft(alloy, Oct(side * X * .97f, Z * .35f, 1.3f, 2.6f, .6f), 1.4f,
                        Oct(side * X * .97f, Z * .35f, .7f, 1.6f, .4f), H * (side < 0 ? .72f : .58f));
            Box(magenta, new Vector3(side * X * .97f, H * .3f, Z * .35f - 2.65f), new Vector3(.22f, H * .42f, .1f));
        }

        // Front shaft: stacked drums with collars and light rings.
        float sx = -X * .08f, sz = -Z * .66f, r = X * .23f;
        Drum(glass, sx, sz, r, 1.4f, H * 1.42f);
        int ring = 0;
        for (float y = H * .14f; y < H * 1.42f; y += H * .16f, ring++)
        {
            Drum(alloy, sx, sz, r + .45f, y, y + 1.1f);
            var neon = ring % 3 == 0 ? magenta : ring % 3 == 1 ? orange : cyan;
            Loft(neon, Circle(sx, sz, r + .5f), y + .35f, Circle(sx, sz, r + .5f), y + .65f, false);
        }
        for (int i = -1; i <= 1; i += 2)
            Box(dark, new Vector3(sx + i * r * .75f, H * .72f, sz - r * .72f), new Vector3(.55f, H * 1.4f, .55f));
        Loft(alloy, Circle(sx, sz, r + .3f), H * 1.42f, Circle(sx, sz, r * .6f), H * 1.5f);
        Drum(cyan, sx, sz, r * .45f, H * 1.5f, H * 1.58f);
        Drum(alloy, sx, sz, r * .55f, H * 1.58f, H * 1.61f);

        // Rounded towers at the front corners of the base.
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * X * .74f, z = -Z * .7f, rr = X * .15f, top = H * (side < 0 ? .46f : .54f);
            Drum(glass, x, z, rr, 1.4f, top);
            Drum(dark, x, z, rr + .35f, top, top + 1.2f);
            Loft(orange, Circle(x, z, rr + .4f), top + .45f, Circle(x, z, rr + .4f), top + .7f, false);
            for (float y = H * .12f; y < top; y += H * .12f)
                Loft(magenta, Circle(x, z, rr + .08f), y, Circle(x, z, rr + .08f), y + .16f, false);
        }

        // Crown: glowing reactor inside a glass dome, held by ribs.
        float crown = H * 1.72f, cr = X * .31f;
        Drum(alloy, 0, 0, cr + .8f, crown, crown + 1.3f);
        Drum(cyan, 0, 0, cr * .28f, crown + 1.3f, crown + 10f);
        for (int i = 0; i < 4; i++)
        {
            float y = crown + 2.4f + i * 2.1f;
            Loft(alloy, Circle(0, 0, cr * .5f), y, Circle(0, 0, cr * .5f), y + .45f, false);
            Loft(cyan, Circle(0, 0, cr * .52f), y + .15f, Circle(0, 0, cr * .52f), y + .28f, false);
        }
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            Box(alloy, new Vector3(Mathf.Cos(a) * cr, crown + 5f, Mathf.Sin(a) * cr), new Vector3(.45f, 7.4f, .45f));
        }
        Drum(alloy, 0, 0, cr + .35f, crown + 8.6f, crown + 9.4f);
        Dome(0, 0, cr, crown + 1.3f, crown + 9.2f);

        // Orange sign strip of abstract glyphs on the tall pylon.
        float signX = X * .52f, front = -Z * .6f - .35f;
        float y0 = H * .56f, y1 = H * 1.78f;
        Box(dark, new Vector3(signX, (y0 + y1) * .5f, front + .1f), new Vector3(3.6f, y1 - y0 + 1f, .5f));
        foreach (int side in new[] { -1, 1 })
            Box(orange, new Vector3(signX + side * 1.95f, (y0 + y1) * .5f, front), new Vector3(.2f, y1 - y0 + 1f, .2f));
        var rng = new System.Random(2077);
        for (float y = y0 + 1.8f; y < y1 - 1.5f; y += 3.6f)
        {
            for (int row = 0; row < 4; row++)
                Box(orange, new Vector3(signX + (rng.Next(3) - 1) * .35f, y - 1.05f + row * .7f, front - .2f),
                    new Vector3(1.2f + rng.Next(3) * .55f, .24f, .12f));
            Box(orange, new Vector3(signX + (rng.Next(3) - 1) * .8f, y, front - .2f), new Vector3(.24f, 2.3f, .12f));
        }

        // Named signs.
        float leftFront = -Z * .48f - .5f;
        Text("H\nE\nL\nI\nX", new Vector3(-X * .57f, H * 1.05f, leftFront), new Vector2(X * .22f, H * .6f), new Color(.4f, 1f, 1f));
        var marquee = new Vector3(0, 6f, -(Z + .8f));
        Box(dark, marquee, new Vector3(X * 1.1f, 3f, .4f));
        Box(cyan, marquee + new Vector3(0, -1.6f, -.2f), new Vector3(X * 1.1f, .14f, .14f));
        Box(magenta, marquee + new Vector3(0, 1.6f, -.2f), new Vector3(X * 1.1f, .14f, .14f));
        Text("BEACH RESORT", marquee + Vector3.back * .25f, new Vector2(X, 2.4f), new Color(1f, .5f, .85f));

        foreach (var pair in geo) Attach(pair.Key, pair.Value);
        geo.Clear();

        beacon = Lamp("Roof beacon", new Vector3(X * .52f, H * 2.08f + 10f, 0), new Color(1f, .1f, .2f), 20f);
        Lamp("Crown glow", new Vector3(0, crown + 5f, 0), new Color(.15f, .9f, 1f), 28f);
        Lamp("Cyan wash", new Vector3(-X * .5f, 5f, -(Z + 4f)), new Color(.1f, .75f, 1f), 18f);
        Lamp("Magenta wash", new Vector3(X * .5f, 8f, -(Z + 4f)), new Color(1f, .15f, .65f), 18f);

        // Hide the old box and its window blocks, only after the new tower exists.
        int hidden = 0;
        foreach (var old in building.GetComponentsInChildren<Renderer>(true))
        {
            if (old.transform.IsChildOf(transform)) continue;
            var t = old.transform;
            if (t == core || t.name == "Crown cap" || t.parent && t.parent.name == "Batched facade")
            {
                old.enabled = false;
                hidden++;
            }
        }
        Debug.Log($"[CyberTower] Built the new tower and hid {hidden} old renderers.");
    }

    void Pylon(float x, float hx, float hz, float top, Material neon)
    {
        float shoulder = top - 6f;
        Loft(dark, Oct(x, 0, hx, hz, 1.6f), 1.4f, Oct(x, 0, hx * .86f, hz * .88f, 1.4f), shoulder);
        float side = Mathf.Sign(x);
        Loft(alloy, Oct(x, 0, hx * .86f, hz * .88f, 1.4f), shoulder, Oct(x + side * hx * .35f, 0, hx * .35f, hz * .5f, .6f), top);
        float height = shoulder - 1.4f;
        foreach (int f in new[] { -1, 1 })
        {
            Box(neon, new Vector3(x + side * (hx + .12f), 1.4f + height * .5f, f * hz * .45f), new Vector3(.16f, height, .22f));
            Box(alloy, new Vector3(x + side * (hx + .4f), 1.4f + height * .42f, f * hz * .15f), new Vector3(.8f, height * .84f, .35f));
        }
        for (float y = 6f; y < shoulder; y += 8.25f)
            Loft(alloy, Oct(x, 0, hx + .2f, hz + .2f, 1.7f), y, Oct(x, 0, hx + .2f, hz + .2f, 1.7f), y + .35f);
        Box(alloy, new Vector3(x + side * hx * .35f, top + 4.5f, 0), new Vector3(.3f, 9f, .3f));
        Box(neon, new Vector3(x + side * hx * .35f, top + 9f, 0), Vector3.one * .6f);
    }

    // See-through dome, using the same transparent particle shader as the tower steam.
    void Dome(float x, float z, float r, float y0, float y1)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!shader) return;
        var m = Make("Universal Render Pipeline/Particles/Unlit", "Tower dome glass", new Color(.2f, .85f, 1f, .2f));
        m.SetFloat("_Surface", 1);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        float wall = y0 + (y1 - y0) * .62f;
        Loft(m, Circle(x, z, r), y0, Circle(x, z, r), wall, false);
        const int steps = 6;
        for (int i = 0; i < steps; i++)
        {
            float a = i * Mathf.PI * .5f / steps, c = (i + 1) * Mathf.PI * .5f / steps;
            Loft(m, Circle(x, z, r * Mathf.Cos(a)), wall + (y1 - wall) * Mathf.Sin(a),
                    Circle(x, z, Mathf.Max(.05f, r * Mathf.Cos(c))), wall + (y1 - wall) * Mathf.Sin(c), false);
        }
    }

    void Attach(Material m, Geo g)
    {
        var mesh = new Mesh { name = m.name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(g.V); mesh.SetNormals(g.N);
        mesh.SetUVs(0, g.UV); mesh.SetUVs(1, g.Cell);
        var white = new Color32[g.V.Count];
        for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
        mesh.colors32 = white;
        mesh.SetTriangles(g.T, 0);
        mesh.RecalculateTangents(); mesh.RecalculateBounds();
        owned.Add(mesh);
        var part = new GameObject(m.name);
        part.transform.SetParent(transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = part.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        if (m.renderQueue >= (int)RenderQueue.Transparent) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    Light Lamp(string name, Vector3 at, Color color, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.localPosition = at;
        l.type = LightType.Point; l.color = color; l.range = range; l.intensity = 3f;
        l.shadows = LightShadows.None;
        return l;
    }

    void Text(string value, Vector3 at, Vector2 size, Color color)
    {
        var go = new GameObject("Tower sign text");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        var t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = size;
        t.text = value;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = FontStyles.Bold;
        t.color = color;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMin = 1; t.fontSizeMax = 80;
    }

    // Brushed metal with panel seams, rivets and streaks. One tile is 3 m.
    Texture2D PanelTexture()
    {
        const int n = 256;
        var t = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "Tower alloy panels", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
        var px = new Color[n * n];
        var rng = new System.Random(77);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float v = .72f + Mathf.PerlinNoise(x * .02f, y * .35f) * .18f + (float)rng.NextDouble() * .06f;
                v -= Mathf.PerlinNoise(x * .09f, y * .012f) * .2f;
                int sx = x % 128, sy = y % 85;
                if (sx < 3 || sy < 3) v *= .38f;
                else if (sx < 5 || sy < 5) v *= 1.22f;
                float dx = Mathf.Min(Mathf.Abs(sx - 11), Mathf.Abs(sx - 117)), dy = Mathf.Min(Mathf.Abs(sy - 11), Mathf.Abs(sy - 74));
                if (dx * dx + dy * dy < 7) v *= .5f;
                px[y * n + x] = new Color(v, v, v);
            }
        t.SetPixels(px);
        t.Apply(true, true);
        owned.Add(t);
        return t;
    }

    void Update()
    {
        if (beacon) beacon.enabled = Mathf.Repeat(Time.time, 1.6f) < .25f;
    }

    void OnDestroy()
    {
        foreach (var o in owned) if (o) Destroy(o);
    }
}
