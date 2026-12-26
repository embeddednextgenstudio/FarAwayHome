using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Replaces the look of "Tower core Beach Resort Building" with a tall cyberpunk landmark.
// The generated shell carries its own collision above the occupied podium.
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
    Material glass, alloy, dark, cyan, orange;
    readonly List<Renderer> hidden = new();
    readonly List<Collider> replaced = new();
    Transform clubEffects;
    Vector3 originalEffectsPosition;
    [SerializeField] Light beacon;
    [SerializeField] bool baked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Main_Scene" || FindAnyObjectByType<CyberResortTower>()) return;
        new GameObject("Cyber resort tower").AddComponent<CyberResortTower>();
    }

    IEnumerator Start()
    {
        if (baked)
        {
            PositionClubEffects(transform.parent);
            yield break;
        }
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

    public void Build(Transform core, Bounds b)
    {
        var shader = Resources.Load<Shader>("CyberTowerGlass");
        if (!shader || !shader.isSupported) { Debug.LogError("[CyberTower] CyberTowerGlass.shader is missing from Assets/Resources."); return; }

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
        orange = Make("Universal Render Pipeline/Unlit", "Tower orange neon", new Color(3.4f, .9f, .08f));

        // The entire replacement starts above the occupied two-storey podium.
        float x = b.extents.x, z = b.extents.z;
        var bronze = Make("Universal Render Pipeline/Lit", "Helix bronze · glass frame", new Color(.52f,.29f,.14f));
        bronze.SetTexture("_BaseMap", panel);
        bronze.SetFloat("_Metallic", .62f);
        bronze.SetFloat("_Smoothness", .44f);
        glass.SetColor("_Tint", new Color(.065f,.15f,.21f));
        glass.SetFloat("_LitRatio", .31f);
        glass.SetFloat("_Glow", 1.65f);

        Loft(dark, Oct(0,0,x,z,4), 0, Oct(0,0,x,z,4), 1.6f);
        Loft(alloy, Oct(0,0,x-.2f,z-.2f,4), 1.6f, Oct(0,0,11.3f,9.2f,3), 14);
        Loft(glass, Oct(0,0,10.8f,8.7f,3), 14, Oct(0,0,9.3f,7.6f,2.4f), 76);
        Loft(dark, Oct(0,0,9.5f,7.8f,2.4f), 76, Oct(0,0,17.8f,14.4f,4.2f), 84);
        Loft(alloy, Oct(0,0,17.8f,14.4f,4.2f), 84, Oct(0,0,17.8f,14.4f,4.2f), 85.4f);
        Loft(glass, Oct(0,0,16.9f,13.5f,4), 85.4f, Oct(0,0,16.9f,13.5f,4), 94);
        Loft(dark, Oct(0,0,18.3f,14.8f,4.2f), 94, Oct(0,0,18.3f,14.8f,4.2f), 95.6f);

        // A recessed, illuminated band wraps the observation lounge.
        foreach (float y in new[]{85.5f,93.65f})
            Loft(orange, Oct(0,0,17.06f,13.66f,4), y, Oct(0,0,17.06f,13.66f,4), y+.15f, false);
        for (int i=0;i<3;i++)
        {
            float y=81.8f+i*.65f;
            float hx=16.5f+i*.52f, hz=13.2f+i*.44f;
            Loft(bronze, Oct(0,0,hx,hz,4), y, Oct(0,0,hx,hz,4), y+.23f);
        }

        foreach (int side in new[]{-1,1})
        {
            // Parallel load-bearing blades run from the flared base to the deck.
            foreach (int face in new[]{-1,1})
            {
                var heel = new Vector3(side*15.3f,1.3f,face*10.4f);
                var joint = new Vector3(side*9.1f,19,face*7.2f);
                var shoulder = new Vector3(side*8.15f,75,face*6.4f);
                Beam(dark, heel, joint, 2.8f, 2.4f);
                Beam(alloy, joint, shoulder, 2.6f, 2.1f);
                Beam(bronze, shoulder, new Vector3(side*14.8f,84,face*11.8f), 2.1f, 1.8f);
                Beam(bronze, heel+Vector3.right*side*1.6f, joint+Vector3.right*side*1.5f, .55f,.65f);
                Beam(orange, joint+Vector3.right*side*1.38f, shoulder+Vector3.right*side*1.38f, .13f,.26f);
                for (int j=0;j<5;j++)
                {
                    var p=Vector3.Lerp(joint,shoulder,(j+.35f)/5);
                    Box(dark,p,new Vector3(3.2f,.72f,2.55f));
                }
            }
            // Recessed service shafts and louvres on the narrow elevations.
            Beam(dark,new Vector3(side*10.7f,14,0),new Vector3(side*9.2f,76,0),1.3f,5.4f);
            for (int i=0;i<18;i++)
            {
                float y=17+i*3.2f;
                float px=side*Mathf.Lerp(11.45f,9.95f,(y-14)/62);
                Box(i%5==0?bronze:alloy,new Vector3(px,y,0),new Vector3(.35f,.48f,5.3f));
            }
            // Panoramic window mullions and recessed edge lights.
            for (int i=-4;i<=4;i++)
                Box(alloy,new Vector3(i*3.2f,89.7f,side*13.58f),new Vector3(.36f,8.6f,.46f));
            for (int i=-3;i<=3;i++)
                Box(alloy,new Vector3(side*16.98f,89.7f,i*3.15f),new Vector3(.46f,8.6f,.36f));
            for (int i=-4;i<=4;i++)
                Box(dark,new Vector3(i*3.5f,96.2f,side*14.36f),new Vector3(.23f,1.2f,.23f));
            Box(bronze,new Vector3(0,96.8f,side*14.36f),new Vector3(29,.16f,.2f));
            Box(bronze,new Vector3(side*17.84f,96.8f,0),new Vector3(.2f,.16f,21.5f));
            for (int i=-3;i<=3;i++)
                Box(dark,new Vector3(side*17.84f,96.2f,i*3.5f),new Vector3(.23f,1.2f,.23f));
        }

        // Offset upper tower, with a split crown visible from the lake.
        Loft(glass,Oct(-2,0,8.4f,7.2f,2),95.6f,Oct(-2,0,6.7f,5.8f,2),119);
        Loft(dark,Oct(-2,0,7,6,2),119,Oct(-2,0,7,6,2),120.6f);
        foreach (int side in new[]{-1,1})
        {
            float tip=side<0?137:128;
            Loft(alloy,Oct(-2+side*7.8f,0,1.75f,5.8f,1),95.6f,
                Oct(-2+side*6.4f,0,1.05f,3.8f,.55f),tip);
            Box(orange,new Vector3(-2+side*6.4f,tip+.14f,0),new Vector3(2,.28f,7.3f));
            Beam(bronze,new Vector3(-2+side*7.8f,96,-5.85f),new Vector3(-2+side*6.4f,tip,-3.85f),.65f,.7f);
            Beam(cyan,new Vector3(-2+side*7.8f,96,-6.23f),new Vector3(-2+side*6.4f,tip,-4.23f),.14f,.1f);
        }
        Box(dark,new Vector3(-2,126,0),new Vector3(1.2f,11,1.2f));
        Box(alloy,new Vector3(-2,137,0),new Vector3(.5f,12,.5f));
        Box(orange,new Vector3(-2,143.3f,0),new Vector3(.65f,.6f,.65f));

        // Continuous parapet and inset maintenance panels on the walkable roof.
        var railing = Oct(0,0,17.85f,14.36f,4.2f);
        var inset=Oct(0,0,17.63f,14.14f,4.1f);
        for (int i=0;i<railing.Length;i++)
        {
            int j=(i+1)%railing.Length;
            Vector2[] segment={railing[i],railing[j],inset[j],inset[i]};
            Loft(dark,segment,95.6f,segment,96.12f);
        }
        for (int i=0;i<railing.Length;i++)
        {
            var a=railing[i];
            var end=railing[(i+1)%railing.Length];
            if (Mathf.Abs(a.x-end.x)<.1f || Mathf.Abs(a.y-end.y)<.1f) continue;
            Vector2 middle=(a+end)*.5f;
            float length=Vector2.Distance(a,end);
            float angle=-Mathf.Atan2(end.y-a.y,end.x-a.x)*Mathf.Rad2Deg;
            var rail=Oct(0,0,length*.5f,.09f,.025f);
            for (int j=0;j<rail.Length;j++)
                rail[j]=middle+Rotate(rail[j],angle);
            Loft(bronze,rail,96.72f,rail,96.88f);
            Box(dark,new Vector3(a.x,96.2f,a.y),new Vector3(.23f,1.2f,.23f));
            Box(dark,new Vector3(end.x,96.2f,end.y),new Vector3(.23f,1.2f,.23f));
        }
        foreach(int side in new[]{-1,1})
        {
            for(int i=-3;i<=3;i++)
            {
                Box(alloy,new Vector3(i*3.3f,95.625f,side*11.9f),new Vector3(3.12f,.05f,2.4f));
                Box(orange,new Vector3(i*3.3f,95.66f,side*13.2f),new Vector3(1.03f,.06f,.09f));
            }
            for(int i=-3;i<=3;i++)
                Box(alloy,new Vector3(side*14.1f,95.625f,i*2.85f),new Vector3(2.4f,.05f,2.7f));
        }

        // The resort name faces the city and the lake.
        foreach (int side in new[]{-1,1})
        {
            Box(dark,new Vector3(0,89.5f,side*13.92f),new Vector3(23,3.2f,.32f));
            Text("HELIX   /   BEACH RESORT",new Vector3(0,89.5f,side*14.15f),
                new Vector2(22,2.65f),new Color(1f,.77f,.44f));
            if(side>0) transform.GetChild(transform.childCount-1).localRotation=Quaternion.Euler(0,180,0);
        }
        foreach (int side in new[]{-1,1})
        {
            var sign = new Vector3(side*11.62f,44,0);
            Box(dark,sign,new Vector3(.6f,27,5));
            Text("H\nE\nL\nI\nX",sign+Vector3.right*side*.37f,new Vector2(4,25),new Color(.44f,.98f,1f));
            transform.GetChild(transform.childCount-1).localRotation=Quaternion.Euler(0,-side*90,0);
        }

        foreach (var pair in geo) Attach(pair.Key,pair.Value);
        geo.Clear();
        beacon = Lamp("Roof beacon",new Vector3(-2,144,0),new Color(1,.14f,.08f),12);
        Lamp("Deck illumination",new Vector3(0,89,-15),new Color(1,.58f,.26f),15);

        PositionClubEffects(building);

        // Retire only the old shell. The podium, club, lifts and street remain active.
        foreach (Transform child in building)
        {
            if (child != core && child.name is not ("Crown cap" or "Batched facade" or
                "Tower structural frame" or "Roof plant" or "Louver bank" or "Illuminated crown")) continue;
            foreach (var renderer in child.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled) continue;
                hidden.Add(renderer);
                renderer.enabled=false;
            }
            foreach (var collider in child.GetComponentsInChildren<Collider>(true))
            {
                if (!collider.enabled) continue;
                replaced.Add(collider);
                collider.enabled=false;
            }
        }
    }

    void PositionClubEffects(Transform building)
    {
        if (!building || clubEffects) return;
        clubEffects = building.Find("RED SHIFT/Landmark lasers and dancer/Exterior visible effects");
        if (!clubEffects) return;
        originalEffectsPosition = clubEffects.localPosition;
        var core = building.Find(TargetName);
        if (core && core.TryGetComponent<Renderer>(out var shell))
            clubEffects.position += Vector3.up * (transform.position.y + 144f - shell.bounds.max.y);
    }

    static Vector2 Rotate(Vector2 p,float degrees)
    {
        float a=degrees*Mathf.Deg2Rad;
        return new Vector2(p.x*Mathf.Cos(a)+p.y*Mathf.Sin(a),p.y*Mathf.Cos(a)-p.x*Mathf.Sin(a));
    }

    void Beam(Material material, Vector3 bottom, Vector3 top, float width, float depth)
    {
        Vector2[] Section(Vector3 p) => Oct(p.x,p.z,width*.5f,depth*.5f,Mathf.Min(width,depth)*.12f);
        Loft(material,Section(bottom),bottom.y,Section(top),top.y);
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
        if (m != cyan && m != orange) part.AddComponent<MeshCollider>().sharedMesh = mesh;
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
        if (clubEffects) clubEffects.localPosition = originalEffectsPosition;
        foreach (var renderer in hidden) if (renderer) renderer.enabled = true;
        foreach (var collider in replaced) if (collider) collider.enabled = true;
        foreach (var o in owned) if (o) Destroy(o);
    }
}


