using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Exterior-only cyberpunk facade for "Tower core Beach Resort Building".
// The shell sits 45 cm outside the authored core, so the old window blocks are hidden inside it.
public class CyberResortTower : MonoBehaviour
{
    const string TargetName = "Tower core Beach Resort Building";
    const float Offset = .45f, Floor = 2.75f, Bay = 1.6f;

    sealed class Geo
    {
        public readonly List<Vector3> V = new(), N = new();
        public readonly List<Vector2> UV = new(), Cell = new();
        public readonly List<int> T = new();
        // right = the viewer's right when facing the quad.
        public void Quad(Vector3 c, Vector3 n, Vector3 right, Vector3 up, float w, float h, Vector2 uv0, Vector2 uv1, Vector2 cell)
        {
            int i = V.Count;
            Vector3 r = right * w * .5f, u = up * h * .5f;
            V.Add(c - r - u); V.Add(c - r + u); V.Add(c + r + u); V.Add(c + r - u);
            UV.Add(uv0); UV.Add(new Vector2(uv0.x, uv1.y)); UV.Add(uv1); UV.Add(new Vector2(uv1.x, uv0.y));
            for (int k = 0; k < 4; k++) { N.Add(n); Cell.Add(cell); }
            T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
    }

    readonly Dictionary<Material, Geo> geo = new();
    readonly List<Object> owned = new();
    Transform lift;
    Light beacon;
    float liftBottom, liftTop;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Main_Scene" || FindAnyObjectByType<CyberResortTower>()) return;
        new GameObject("Cyber resort tower facade").AddComponent<CyberResortTower>();
    }

    IEnumerator Start()
    {
        // The city district can become active after the scene loads.
        GameObject core = null;
        while (!core)
        {
            core = GameObject.Find(TargetName);
            if (!core) yield return new WaitForSecondsRealtime(2f);
        }
        var renderer = core.GetComponent<Renderer>();
        if (renderer) Build(core.transform, renderer.bounds);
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

    // Box with UVs in metres, so the panel texture keeps the same scale on every part.
    void Box(Material m, Vector3 c, Vector3 s)
    {
        var g = For(m);
        void Face(Vector3 n, Vector3 r, Vector3 up, float w, float h, float d) =>
            g.Quad(c + n * d * .5f, n, r, up, w, h, Vector2.zero, new Vector2(w / 3f, h / 3f), Vector2.one);
        Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y, s.z);
        Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y, s.z);
        Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y, s.x);
        Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y, s.x);
        Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z, s.y);
        Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z, s.y);
    }

    void Build(Transform core, Bounds b)
    {
        var shader = Resources.Load<Shader>("CyberTower/CyberTowerGlass");
        if (!shader) { Debug.LogError("CyberTowerGlass shader not found in Resources/CyberTower."); return; }

        // Follow the building's active state without inheriting its non-uniform scale.
        transform.SetParent(core.parent, false);
        transform.SetPositionAndRotation(b.center, Quaternion.identity);
        var s = transform.parent ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);

        float x = b.extents.x + Offset, z = b.extents.z + Offset, h = b.extents.y;

        var glass = new Material(shader) { name = "Cyber tower glass" };
        owned.Add(glass);

        // Names containing "glass" stay PBR: the anime restyle pass skips them.
        var alloy = Make("Universal Render Pipeline/Lit", "Tower alloy · glass frame", new Color(.42f, .47f, .52f));
        var dark = Make("Universal Render Pipeline/Lit", "Tower carbon · glass frame", new Color(.14f, .16f, .19f));
        var panel = PanelTexture();
        foreach (var m in new[] { alloy, dark })
        {
            m.SetTexture("_BaseMap", panel);
            m.SetFloat("_Metallic", .8f);
            m.SetFloat("_Smoothness", .55f);
        }
        var cyan = Make("Universal Render Pipeline/Unlit", "Tower cyan neon", new Color(.1f, 2.4f, 3.2f));
        var magenta = Make("Universal Render Pipeline/Unlit", "Tower magenta neon", new Color(3.2f, .15f, 1.5f));
        var amber = Make("Universal Render Pipeline/Unlit", "Tower amber neon", new Color(3f, 1.1f, .15f));

        // Glass curtain wall, extended above the roof as a parapet.
        float top = h + 1.6f, height = top + h;
        float floors = Mathf.Max(1, Mathf.Round(height / Floor));
        var faces = new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
        for (int i = 0; i < 4; i++)
        {
            Vector3 n = faces[i], right = Vector3.Cross(n, Vector3.up);
            float width = 2 * (i % 2 == 0 ? x : z), depth = i % 2 == 0 ? z : x;
            float bays = Mathf.Max(2, Mathf.Round(width / Bay));
            var uv0 = new Vector2(i * 100, 0);
            For(glass).Quad(n * depth + Vector3.up * (top - h) * .5f, n, right, Vector3.up, width, height,
                uv0, uv0 + new Vector2(bays, floors), new Vector2(width / bays, height / floors));
        }

        // Corner pylons with paired light strips.
        foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                var c = new Vector3(sx * x, (top - h) * .5f, sz * z);
                Box(dark, c, new Vector3(1.1f, height + .3f, 1.1f));
                var neon = sx * sz > 0 ? cyan : magenta;
                Box(neon, c + new Vector3(sx * .57f, 0, 0), new Vector3(.06f, height, .12f));
                Box(neon, c + new Vector3(0, 0, sz * .57f), new Vector3(.12f, height, .06f));
                for (float y = -h + Floor; y < h; y += Floor * 2)
                    Box(alloy, new Vector3(sx * x, y, sz * z), new Vector3(1.35f, .22f, 1.35f));
            }

        // Sky decks: ledge, lit underside, balustrade and planters.
        foreach (float level in new[] { .34f, .68f })
        {
            float y = -h + Mathf.Round(floors * level) * (height / floors);
            foreach (var n in faces)
            {
                Vector3 r = Vector3.Cross(n, Vector3.up);
                bool front = Mathf.Abs(n.z) > .5f;
                float w = 2 * (front ? x : z) - 1.2f, d = front ? z : x;
                Vector3 Size(float along, float tall, float thick) => front ? new Vector3(along, tall, thick) : new Vector3(thick, tall, along);
                Box(alloy, n * (d + .65f) + Vector3.up * y, Size(w, .32f, 1.3f));
                Box(cyan, n * (d + 1.18f) + Vector3.up * (y - .19f), Size(w, .07f, .1f));
                Box(alloy, n * (d + 1.25f) + Vector3.up * (y + 1.15f), Size(w, .09f, .09f));
                for (float a = -w * .5f; a <= w * .5f; a += 1.6f)
                    Box(dark, n * (d + 1.25f) + r * a + Vector3.up * (y + .65f), new Vector3(.07f, 1f, .07f));
                for (float a = -w * .5f + 2f; a < w * .5f - 1f; a += 6.4f)
                {
                    Box(dark, n * (d + .5f) + r * a + Vector3.up * (y + .42f), Size(1.8f, .5f, .6f));
                    Box(amber, n * (d + .82f) + r * a + Vector3.up * (y + .42f), Size(1.6f, .06f, .05f));
                }
            }
        }

        // Asymmetric vertical fins give the flat box depth and shadow.
        foreach (float a in new[] { -.68f, -.3f, .22f })
        {
            foreach (int side in new[] { -1, 1 })
            {
                Box(alloy, new Vector3(a * x * side, 0, side * (z + .42f)), new Vector3(.22f, 2 * h, .84f));
                Box(dark, new Vector3(side * (x + .42f), 0, a * z), new Vector3(.84f, 2 * h, .22f));
            }
            Box(amber, new Vector3(-a * x, 0, -(z + .87f)), new Vector3(.05f, 2 * h, .05f));
        }

        // Base: machinery floor with louvres above the existing podium.
        Box(dark, new Vector3(0, -h + .65f, 0), new Vector3(2 * x + .9f, 1.3f, 2 * z + .9f));
        for (int k = 0; k < 4; k++)
            Box(alloy, new Vector3(0, -h + .25f + k * .28f, 0), new Vector3(2 * x + 1.15f, .09f, 2 * z + 1.15f));
        Box(cyan, new Vector3(0, -h + 1.36f, 0), new Vector3(2 * x + 1.2f, .07f, 2 * z + 1.2f));

        // Crown: roof deck, parapet rail, floating halo and antennae.
        Box(dark, new Vector3(0, h + .75f, 0), new Vector3(2 * x - .1f, .2f, 2 * z - .1f));
        foreach (int side in new[] { -1, 1 })
        {
            Box(alloy, new Vector3(0, top, side * z), new Vector3(2 * x + .5f, .35f, .5f));
            Box(alloy, new Vector3(side * x, top, 0), new Vector3(.5f, .35f, 2 * z + .5f));
            Box(magenta, new Vector3(0, top + 1.5f, side * z * .72f), new Vector3(1.44f * x, .16f, .16f));
            Box(magenta, new Vector3(side * x * .72f, top + 1.5f, 0), new Vector3(.16f, .16f, 1.44f * z));
            foreach (int other in new[] { -1, 1 })
                Box(dark, new Vector3(side * x * .72f, h + 2f, other * z * .72f), new Vector3(.25f, 2.6f, .25f));
        }
        var mast = new Vector3(-x * .35f, h + 5f, z * .25f);
        Box(alloy, mast, new Vector3(.35f, 8.5f, .35f));
        for (int k = 0; k < 4; k++)
            Box(dark, mast + Vector3.up * (k * 1.1f), new Vector3(2.8f - k * .55f, .1f, .1f));
        Box(magenta, mast + Vector3.up * 4.4f, Vector3.one * .4f);
        beacon = Lamp("Roof beacon", mast + Vector3.up * 4.8f, new Color(1f, .1f, .2f), 18f);

        // Blade sign on the front face.
        float signX = x * .66f, signH = Mathf.Min(22f, h * 1.2f);
        var sign = new Vector3(signX, h * .12f, -(z + 1.75f));
        Box(dark, sign, new Vector3(3.2f, signH, .35f));
        foreach (int side in new[] { -1, 1 })
        {
            Box(magenta, sign + new Vector3(side * 1.65f, 0, -.15f), new Vector3(.09f, signH + .2f, .09f));
            Box(alloy, sign + new Vector3(0, side * signH * .4f, .85f), new Vector3(.3f, .3f, 1.6f));
        }
        Text("H\nE\nL\nI\nX", sign + Vector3.back * .2f, new Vector2(3f, signH - 1f), new Color(.35f, .95f, 1f));
        var marquee = new Vector3(-x * .12f, -h + 3.2f, -(z + 1.25f));
        Box(dark, marquee, new Vector3(x * 1.15f, 2.4f, .3f));
        Box(cyan, marquee + new Vector3(0, -1.28f, -.12f), new Vector3(x * 1.15f, .1f, .1f));
        Box(magenta, marquee + new Vector3(0, 1.28f, -.12f), new Vector3(x * 1.15f, .1f, .1f));
        Text("BEACH RESORT", marquee + Vector3.back * .18f, new Vector2(x * 1.05f, 1.9f), new Color(1f, .45f, .8f));

        // Scenic lift on the side facing +X.
        foreach (int side in new[] { -1, 1 })
            Box(alloy, new Vector3(x + 1.45f, 0, z * .55f + side * 1.15f), new Vector3(.25f, 2 * h, .18f));
        for (float y = -h + 4f; y < h; y += 8.25f)
            Box(dark, new Vector3(x + .9f, y, z * .55f), new Vector3(1.1f, .18f, 2.5f));
        liftBottom = -h + 2.8f; liftTop = h - 1.6f;

        foreach (var pair in geo)
        {
            var mesh = new Mesh { name = pair.Key.name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(pair.Value.V); mesh.SetNormals(pair.Value.N);
            mesh.SetUVs(0, pair.Value.UV); mesh.SetUVs(1, pair.Value.Cell);
            mesh.SetTriangles(pair.Value.T, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            owned.Add(mesh);
            var part = new GameObject(pair.Key.name);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = part.AddComponent<MeshRenderer>();
            r.sharedMaterial = pair.Key;
            r.shadowCastingMode = ShadowCastingMode.Off; // the core behind already casts the shadow
        }
        geo.Clear();

        // Lift car is separate so it can move.
        lift = new GameObject("Scenic lift car").transform;
        lift.SetParent(transform, false);
        Box(glass, Vector3.zero, new Vector3(1.1f, 2.4f, 1.9f));
        var car = For(glass);
        for (int i = 0; i < car.Cell.Count; i++) car.Cell[i] = new Vector2(.9f, 2.4f);
        Attach(lift, glass, car);
        geo.Clear();
        Box(cyan, new Vector3(0, 1.3f, 0), new Vector3(1.25f, .18f, 2.05f));
        Box(cyan, new Vector3(0, -1.3f, 0), new Vector3(1.25f, .18f, 2.05f));
        Attach(lift, cyan, For(cyan));
        geo.Clear();
        lift.localPosition = new Vector3(x + 2.1f, liftBottom, z * .55f);

        Lamp("Cyan wash", new Vector3(-x * .5f, -h + 3f, -(z + 3f)), new Color(.1f, .75f, 1f), 16f);
        Lamp("Magenta wash", new Vector3(signX, -h + 6f, -(z + 3f)), new Color(1f, .15f, .65f), 16f);
    }

    void Attach(Transform parent, Material m, Geo g)
    {
        var mesh = new Mesh { name = "Lift " + m.name };
        mesh.SetVertices(g.V); mesh.SetNormals(g.N);
        mesh.SetUVs(0, g.UV); mesh.SetUVs(1, g.Cell);
        mesh.SetTriangles(g.T, 0); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        owned.Add(mesh);
        var part = new GameObject(mesh.name);
        part.transform.SetParent(parent, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = m;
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
        if (lift)
        {
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.PingPong(Time.time / 16f, 1.3f) - .15f));
            var p = lift.localPosition;
            p.y = Mathf.Lerp(liftBottom, liftTop, k);
            lift.localPosition = p;
        }
        if (beacon) beacon.enabled = Mathf.Repeat(Time.time, 1.6f) < .25f;
    }

    void OnDestroy()
    {
        foreach (var o in owned) if (o) Destroy(o);
    }
}
