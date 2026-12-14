using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    [DisallowMultipleComponent]
    public sealed partial class MeridianClothingStore : MonoBehaviour
    {
        const string ScenePath = "Assets/Main_Scene.unity";
        const string Store = "Cut & Weave";
        const string MapLabel = "Cut & Weave Clothing";
        const string ArcadePath = "Glass Meridian World Sector/Glass Meridian City/Four districts/Silica Arcade/Playable floor 1";
        const float HalfWidth = 8.75f;
        const float Back = 13.25f;
        const float Ceiling = 3.47f;
        static readonly Vector3 StoreOrigin = new(0, .008f, 3f);

        readonly List<Object> owned = new();
        FieldTerminal registeredMap;
        Transform mapEntrance;
        Material plaster, charcoal, oak, walnut, brass, paper, lamp, glass, screen, mirror, rug;
        Material[] flooring, fabrics;
        static readonly Color Ink = new(.13f, .10f, .08f);
        static readonly Color Ivory = new(.99f, .89f, .74f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode) => Build(scene);

        public static MeridianClothingStore Build(Scene scene, bool preview = false)
        {
            if (!scene.isLoaded || scene.path != ScenePath) return null;
            Transform floor = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Glass Meridian Integration") continue;
                floor = root.transform.Find(ArcadePath);
                break;
            }
            if (!floor) return null;
            var existing = floor.Find(Store);
            if (existing) return existing.GetComponent<MeridianClothingStore>();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return null;

            var store = new GameObject(Store);
            SceneManager.MoveGameObjectToScene(store, scene);
            store.transform.SetParent(floor, false);
            if (preview) store.hideFlags = HideFlags.DontSave;
            store.transform.localPosition = StoreOrigin;
            var shop = store.AddComponent<MeridianClothingStore>();
            shop.CreateMaterials(shader);
            shop.BuildShell();
            shop.BuildSalesFloor();
            shop.BuildFittingRooms();
            shop.BuildLighting();
            shop.BuildStreetMarker();
            shop.BuildShoppingAccess();
            return shop;
        }

        void BuildStreetMarker()
        {
            // Route to the walk outside the passenger door so its interaction is in reach.
            mapEntrance = Child("Cut & Weave street entrance", At(0, -.008f, -21.48f)).transform;
            var sign = new Batch(this);
            const float x = 2.45f, z = -21.48f;
            for (int side = -1; side <= 1; side += 2)
            {
                sign.Box(charcoal, At(x + side * .73f, .43f, z), At(.048f, 1.24f, .054f));
                sign.Box(charcoal, At(x + side * .73f, -.158f, z), At(.19f, .06f, .38f));
            }
            sign.Box(walnut, At(x, .59f, z), At(1.47f, .78f, .097f));
            sign.Box(brass, At(x, .37f, z - .054f), At(1.30f, .018f, .02f));
            sign.Flush("Cut & Weave street marker");
            Text("CUT & WEAVE", At(x, .79f, z - .058f), 1.39f, Ivory, bold: true);
            Text("CLOTHING INSIDE", At(x, .56f, z - .058f), .91f, Ivory);
            Text("OPEN DOOR  ·  E / X", At(x, .27f, z - .058f), .71f, Ivory);
        }

        IEnumerator Start()
        {
            // Other destinations populate the terminal in Start as the district loads.
            yield return null;
            while (!FieldTerminal.Instance) yield return new WaitForSecondsRealtime(.25f);
            RegisterMapLocation(FieldTerminal.Instance);
            yield return OpenForBusiness();
        }

        void RegisterMapLocation(FieldTerminal terminal)
        {
            if (!mapEntrance || !terminal) return;
            registeredMap = terminal;
            var places = new List<FieldTerminal.Location>(terminal.Locations ?? System.Array.Empty<FieldTerminal.Location>());
            if (places.Exists(place => place.Point == mapEntrance)) return;
            places.Insert(0, new FieldTerminal.Location { Name = MapLabel, Point = mapEntrance });
            terminal.Locations = places.ToArray();
        }

        void BuildShell()
        {
            var shell = new Batch(this);
            shell.Box(walnut, At(0, .007f, Back / 2), At(17.5f, .026f, Back));
            const float plankWidth = .195f;
            const float plankLength = 1.53f;
            for (int row = 0; row * plankWidth < Back; row++)
            {
                float depth = Mathf.Min(plankWidth, Back - row * plankWidth);
                float z = row * plankWidth + depth * .5f;
                int column = 0;
                for (float x = -HalfWidth - (row % 3) * .51f; x < HalfWidth; x += plankLength)
                {
                    float left = Mathf.Max(x, -HalfWidth);
                    float right = Mathf.Min(x + plankLength, HalfWidth);
                    int color = (row * 17 + column++ * 13 + row * column) % flooring.Length;
                    if (right - left > .008f && depth > .008f)
                        shell.Floor(flooring[color], At((left + right) * .5f, .022f, z),
                            right - left - .005f, depth - .004f);
                }
            }

            Solid(shell, "Left shop wall", plaster, At(-HalfWidth, Ceiling * .5f, Back / 2), At(.18f, Ceiling, Back));
            Solid(shell, "Right shop wall", plaster, At(HalfWidth, Ceiling * .5f, Back / 2), At(.18f, Ceiling, Back));
            shell.Box(plaster, At(0, 3.39f, Back / 2), At(17.5f, .08f, Back));
            shell.Box(plaster, At(0, 1.72f, Back), At(17.5f, 3.44f, .17f));
            shell.Box(walnut, At(0, .11f, Back - .12f), At(17.4f, .20f, .048f));
            shell.Box(walnut, At(0, 2.98f, -.035f), At(17.68f, .84f, .24f));
            shell.Box(brass, At(0, 2.54f, -.165f), At(17.55f, .027f, .024f));
            shell.Box(rug, At(0, .033f, .68f), At(2.42f, .021f, 1.23f));
            for (int side = -1; side <= 1; side += 2)
            {
                shell.Box(charcoal, At(side * 8.64f, 1.28f, 0), At(.24f, 2.56f, .21f));
                shell.Box(charcoal, At(side * 1.49f, 1.28f, 0), At(.10f, 2.56f, .16f));
                shell.Box(walnut, At(side * 5.09f, .14f, 0), At(7.17f, .29f, .19f));
                shell.Box(charcoal, At(side * 4.93f, 1.39f, -.012f), At(.055f, 2.22f, .13f));
                Solid(shell, "Shopfront glass", glass, At(side * 5.04f, 1.40f, 0), At(7f, 2.21f, .028f));
                shell.Box(walnut, At(side * 8.63f, .11f, Back / 2), At(.05f, .20f, Back - .2f));
            }
            shell.Flush("Oak floor and glazed storefront");
            Text("CUT & WEAVE", At(0, 3.00f, -.168f), 4.52f, Ivory, bold: true);
            Text("APPAREL", At(0, 2.707f, -.167f), 1.2f, Ivory);

            var guides = new Batch(this);
            guides.Box(walnut, At(5.5f, 2.32f, -20.024f), At(5.30f, .74f, .10f));
            guides.Box(brass, At(5.5f, 1.94f, -20.086f), At(5.3f, .025f, .028f));
            guides.Box(paper, At(3.66f, 2.06f, -17.68f), At(1.71f, .62f, .07f));
            guides.Flush("Arcade wayfinding");
            Text("CUT & WEAVE", At(5.5f, 2.40f, -20.087f), 2.58f, Ivory, bold: true);
            Text("CLOTHING  /  INSIDE SILICA ARCADE", At(5.5f, 2.12f, -20.087f), 1.10f, Ivory);
            Text("CUT & WEAVE\nSTRAIGHT AHEAD", At(3.66f, 2.05f, -17.723f), 1.04f, Ink, bold: true);
        }

        void BuildSalesFloor()
        {
            var display = new Batch(this);
            Window(display, -5.57f, 1.31f, -18f, 3, 5);
            Window(display, 5.64f, 1.33f, 20f, 2, 6);

            WallDisplay(display, -8.45f, 4.23f, 2.96f, 90f, 0, "EVERYDAY BASICS");
            WallDisplay(display, -8.45f, 7.67f, 2.96f, 90f, 2, "DENIM");
            WallDisplay(display, -8.45f, 11.15f, 2.96f, 90f, 3, "OUTERWEAR");
            WallDisplay(display, 8.45f, 4.37f, 3.0f, -90f, 3, "OUTERWEAR");
            WallDisplay(display, 8.45f, 7.85f, 3.0f, -90f, 1, "KNITWEAR");

            FloorRack(display, -4.12f, 4.40f, 90, 0, "COTTON TEES", "$28");
            FloorRack(display, 4.17f, 6.05f, 90, 3, "FIELD JACKETS", "$89");
            FloorRack(display, -4.16f, 9.16f, 90, 2, "STRAIGHT DENIM", "$64");
            FoldTable(display, -1.72f, 5.79f, 0);
            FoldTable(display, 2.89f, 8.72f, 4);
            Checkout(display);
            display.Flush("Clothes, display fixtures and checkout");
        }

        void BuildFittingRooms()
        {
            var fixtures = new Batch(this);
            fixtures.Box(walnut, At(4.44f, 2.93f, 10.74f), At(7.65f, .49f, .17f));
            Text("FITTING ROOMS", At(4.44f, 2.91f, 10.64f), 2.28f, Ivory, bold: true);
            for (int bay = 0; bay < 3; bay++)
            {
                float x = 1.87f + bay * 2.56f;
                Solid(fixtures, "Fitting room divider", plaster, At(x - 1.28f, 1.37f, 11.94f), At(.12f, 2.72f, 2.45f));
                fixtures.Box(rug, At(x, .033f, 12.02f), At(2.40f, .018f, 2.36f));
                fixtures.Box(walnut, At(x, 2.60f, 10.79f), At(2.54f, .12f, .11f));
                fixtures.Box(brass, At(x + .32f, 2.48f, 10.81f), At(1.76f, .031f, .032f));
                for (int fold = 0; fold < 10; fold++)
                {
                    float z = 10.81f + Mathf.Cos(fold * 1.31f) * .033f;
                    fixtures.Tube(fabrics[7], At(x + .59f + fold * .055f, .16f, z),
                        At(x + .57f + fold * .055f, 2.46f, z), .035f, .049f, .031f, .044f, 8);
                }
                fixtures.Box(charcoal, At(x + .16f, 1.40f, 13.12f), At(.92f, 1.94f, .055f));
                fixtures.Box(mirror, At(x + .16f, 1.40f, 13.087f), At(.82f, 1.84f, .023f));
                Solid(fixtures, "Fitting bench", oak, At(x - .83f, .24f, 12.65f), At(.48f, .45f, .74f));
                fixtures.Box(brass, At(x - .89f, 1.74f, 13.11f), At(.045f, .10f, .11f));
                Text((bay + 1).ToString("00"), At(x - .9f, 2.63f, 10.725f), .92f, Ivory, bold: true);
            }
            Solid(fixtures, "Fitting room end wall", plaster, At(8.27f, 1.37f, 11.94f), At(.12f, 2.72f, 2.45f));
            fixtures.Flush("Fitting rooms, pulled-back curtains and mirrors");
        }

        void BuildLighting()
        {
            var lightwork = new Batch(this);
            foreach (float x in new[] { -5.9f, 0f, 5.9f })
            {
                lightwork.Box(charcoal, At(x, 3.35f, 6.45f), At(.055f, .062f, 11.50f));
                foreach (float z in new[] { 1.1f, 4.5f, 8f, 11.72f })
                {
                    float aim = x == 0 ? 0 : Mathf.Sign(x) * 1.35f;
                    var mount = At(x, 3.31f, z);
                    var lens = mount + At(aim * .09f, -.146f, 0);
                    lightwork.Tube(charcoal, mount, lens, .075f, .075f, .081f, .081f);
                    lightwork.Tube(lamp, lens, lens + At(aim * .015f, -.017f, 0), .065f, .065f, .065f, .065f);
                    var fixture = Child("Warm track spotlight", lens);
                    fixture.transform.localRotation = Quaternion.LookRotation(At(aim, -2.35f, .26f));
                    var spot = fixture.AddComponent<Light>();
                    spot.type = LightType.Spot;
                    spot.range = 7.1f;
                    spot.spotAngle = 91;
                    spot.innerSpotAngle = 56;
                    spot.color = new Color(1f, .89f, .76f);
                    spot.intensity = x == 0 ? 3.8f : 5f;
                    spot.shadows = LightShadows.None;
                }
            }
            lightwork.Box(lamp, At(0, 2.55f, .235f), At(15.6f, .026f, .044f));
            lightwork.Flush("Ceiling tracks and illuminated fascia");
        }

        void CreateMaterials(Shader shader)
        {
            Material Surface(string label, Color color, float rough = .7f, float metal = 0, Texture tex = null)
            {
                var material = new Material(shader) { name = label, color = color, mainTexture = tex };
                material.SetFloat("_Smoothness", 1f - rough);
                material.SetFloat("_Metallic", metal);
                owned.Add(material);
                return material;
            }

            Material LitSign(string label, Color color, float emission)
            {
                var mat = Surface(label, color);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color.linear * emission);
                return mat;
            }

            var grain = Pattern("Oak grain", (x, y) => .87f + .13f * Mathf.PerlinNoise(x * 2.4f, y * 31f)
                + .06f * Mathf.Sin(y * 196f + Mathf.PerlinNoise(x * 3f, y * 11f) * 6f));
            var weave = Pattern("Cotton weave", (x, y) => .92f + .018f * (Mathf.Sin(x * 287f) + Mathf.Sin(y * 287f))
                + .065f * Mathf.PerlinNoise(x * 11f, y * 11f));
            plaster = Surface("Warm plaster", new Color(.83f, .79f, .71f));
            charcoal = Surface("Blackened steel", new Color(.13f, .126f, .116f), .52f, .19f);
            oak = Surface("Oiled oak fixtures", new Color(.64f, .44f, .28f), .62f, 0, grain);
            walnut = Surface("Smoked oak veneer", new Color(.34f, .235f, .164f), .61f, 0, grain);
            brass = Surface("Satin brass", new Color(.66f, .48f, .25f), .43f, .43f);
            paper = Surface("Stock tags and packaging", new Color(.89f, .82f, .70f));
            rug = Surface("Textured greige mats", new Color(.26f, .235f, .217f), .93f, 0, weave);
            mirror = Surface("Polished fitting mirror", new Color(.51f, .58f, .59f), .08f, .72f);
            lamp = LitSign("Warm white luminaire", new Color(1f, .88f, .72f), 3f);
            screen = LitSign("Till display", new Color(.32f, .49f, .51f), .85f);
            glass = Surface("Clear storefront glazing", new Color(.69f, .82f, .80f, .11f), .23f);
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetShaderPassEnabled("ShadowCaster", false);
            glass.renderQueue = (int)RenderQueue.Transparent;
            flooring = new Material[5];
            for (int i = 0; i < flooring.Length; i++)
                flooring[i] = Surface("Oak plank " + (i + 1), new Color(.71f, .53f, .37f) * (.86f + i * .041f), .66f, 0, grain);

            Color[] colors =
            {
                new(.82f,.81f,.72f), new(.54f,.25f,.19f), new(.30f,.42f,.34f), new(.70f,.51f,.28f),
                new(.60f,.43f,.51f), new(.22f,.33f,.49f), new(.39f,.48f,.57f), new(.23f,.23f,.25f),
                new(.37f,.28f,.22f), new(.64f,.35f,.29f), new(.74f,.72f,.60f), new(.26f,.39f,.41f),
            };
            fabrics = new Material[colors.Length];
            for (int i = 0; i < colors.Length; i++)
                fabrics[i] = Surface("Retail fabric " + (i + 1), colors[i], .85f, 0, weave);
        }

        Texture2D Pattern(string name, System.Func<float, float, float> value)
        {
            const int size = 128;
            var data = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                byte v = (byte)(Mathf.Clamp01(value(x / (float)size, y / (float)size)) * 255);
                data[y * size + x] = new Color32(v, v, v, 255);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, anisoLevel = 4 };
            texture.SetPixels32(data);
            texture.Apply(true, true);
            owned.Add(texture);
            return texture;
        }

        void Solid(Batch batch, string name, Material material, Vector3 position, Vector3 size)
        {
            batch.Box(material, position, size);
            Child(name, position).AddComponent<BoxCollider>().size = size;
        }

        GameObject Child(string name, Vector3 position)
        {
            var child = new GameObject(name) { layer = gameObject.layer, hideFlags = gameObject.hideFlags };
            child.transform.SetParent(transform, false);
            child.transform.localPosition = position;
            return child;
        }

        void Text(string content, Vector3 position, float size, Color color, float yaw = 0, bool bold = false)
        {
            var label = Child(content, position).AddComponent<TextMeshPro>();
            label.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            label.rectTransform.sizeDelta = new Vector2(9f, 2f);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = color;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.characterSpacing = bold ? 4 : 1;
            label.text = content;
        }

        void OnDestroy()
        {
            if (registeredMap && registeredMap.Locations != null)
                registeredMap.Locations = System.Array.FindAll(registeredMap.Locations, place => place.Point != mapEntrance);
            foreach (var resource in owned)
                if (Application.isPlaying) Destroy(resource);
                else DestroyImmediate(resource);
        }

        static Vector3 At(float x, float y, float z) => new(x, y, z);
    }
}
