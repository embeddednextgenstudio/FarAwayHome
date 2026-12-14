using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Batch = FarAwayHome.Gameplay.MeridianClothingStore.Batch;

namespace FarAwayHome.Gameplay
{
    public sealed class MeridianSkyPools : MonoBehaviour
    {
        const string District = "Glass Meridian World Sector/Glass Meridian City/Four districts";
        const string Venue = "Meridian Sky Pools";
        const float BridgeX = -12f;
        const int DrinkPrice = 4;
        static readonly string[] Buildings = { "Blackglass Works", "Silica Arcade", "Aster Systems" };
        static readonly string[] Bars = { "SOLSTICE", "LAGOON", "ZENITH" };
        readonly List<Object> owned = new();
        readonly List<Transform> counters = new();
        Material stone, steel, tile, glass, timber, light, water, bark, leaf, foliage, linen;
        Material[] accents;
        Transform street, upper;
        FieldTerminal terminal;
        PlayerCharacterController player;
        PlayerInputHandler input;
        string prompt, notice;
        float noticeUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode) => Build(scene);

        public static MeridianSkyPools Build(Scene scene, bool preview = false)
        {
            if (!scene.isLoaded || scene.path != "Assets/Main_Scene.unity") return null;
            Transform city = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Glass Meridian Integration") city = root.transform.Find(District);
            if (!city) return null;
            var existing = city.Find(Venue);
            if (existing) return existing.GetComponent<MeridianSkyPools>();

            var roofs = new Transform[Buildings.Length];
            float height = float.MinValue;
            for (int i = 0; i < roofs.Length; i++)
            {
                var cap = city.Find(Buildings[i] + "/Crown cap");
                if (!cap || !cap.gameObject.activeInHierarchy) return null;
                roofs[i] = cap;
                height = Mathf.Max(height, cap.position.y + cap.lossyScale.y * .5f);
            }

            var rootObject = new GameObject(Venue);
            if (preview) rootObject.hideFlags = HideFlags.DontSave;
            rootObject.transform.SetParent(city, false);
            var pools = rootObject.AddComponent<MeridianSkyPools>();
            pools.Palette();
            var center = roofs[1].position;
            center.y = height + 3.4f;
            pools.transform.position = center;
            for (int i = 0; i < roofs.Length; i++)
            {
                var local = pools.transform.InverseTransformPoint(roofs[i].position);
                pools.Deck(i, local.z, -local.y - roofs[i].lossyScale.y * .5f);
                if (i > 0) pools.Bridge(roofs[i-1].position.z - center.z + 17, local.z - 17);
            }
            var landing = roofs[1].parent.TransformPoint(new Vector3(6, -.18f, -21));
            pools.street = pools.Lift("Sky Pools lift", pools.transform.InverseTransformPoint(landing), false);
            pools.upper = pools.Lift("Street lift", new Vector3(13, 0, -14), true);
            return pools;
        }

        Transform Child(Transform parent, string label, Vector3 position)
        {
            var obj = new GameObject(label) { hideFlags = gameObject.hideFlags };
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            return obj.transform;
        }

        void Palette()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Material Finish(string label, Color color, float shine = .35f, float glow = 0)
            {
                var mat = new Material(shader) { name = label, color = color };
                mat.SetFloat("_Smoothness", shine);
                if (glow > 0)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * glow);
                }
                owned.Add(mat);
                return mat;
            }
            stone = Finish("Pearl limestone", new Color(.86f,.86f,.79f));
            steel = Finish("Midnight steel", new Color(.07f,.14f,.19f), .68f);
            tile = Finish("Turquoise mosaic", new Color(.05f,.69f,.73f), .76f, .22f);
            timber = Finish("Teak", new Color(.58f,.32f,.16f));
            linen = Finish("Linen", new Color(.98f,.92f,.77f));
            light = Finish("Pool lights", new Color(.46f,.95f,1), .5f, 2f);
            bark = Finish("Palm trunks", new Color(.41f,.25f,.14f));
            leaf = Finish("Palm canopy", new Color(.07f,.35f,.17f));
            foliage = Finish("Sunlit fronds", new Color(.23f,.53f,.18f));
            accents = new[] { Finish("Coral",new Color(1,.33f,.18f),.42f,.38f),
                Finish("Lagoon",new Color(.02f,.72f,.71f),.42f,.38f),
                Finish("Saffron",new Color(1,.66f,.11f),.42f,.38f) };
            glass = Finish("Laminated glass", new Color(.35f,.85f,.95f,.25f), .92f);
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.renderQueue = (int)RenderQueue.Transparent;
            var waves = Shader.Find("Far Away Home/Communal Pool Water");
            water = new Material(waves ? waves : shader) { name = "Lagoon water" };
            if (waves)
            {
                water.SetColor("_Shallow", new Color(.09f,.89f,.88f));
                water.SetColor("_Deep", new Color(.01f,.43f,.58f));
            }
            else water.color = tile.color;
            owned.Add(water);
        }

        static void Solid(Transform parent, Vector3 center, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        void Label(Transform parent, string text, Vector3 position, float size, Color color, float yaw = 0)
        {
            var tmp = Child(parent, text, position).gameObject.AddComponent<TextMeshPro>();
            tmp.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            tmp.rectTransform.sizeDelta = new Vector2(12, 2);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.fontStyle = FontStyles.Bold;
            tmp.characterSpacing = 5;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.text = text;
        }

        void Deck(int index, float z, float drop)
        {
            var roof = Child(transform, Buildings[index] + " · " + Bars[index], new Vector3(0,0,z));
            var batch = new Batch(roof, owned);
            var palms = new Batch(roof, owned);
            var wind = Application.isPlaying ? roof.gameObject.AddComponent<MeridianPalmWind>() : null;
            Material accent = accents[index];
            // A common finished level keeps both bridges flat above the three staggered crowns.
            batch.Box(steel, new Vector3(0, -(drop+3)*.5f, 0), new Vector3(22,drop-3,14));
            batch.Box(steel, new Vector3(0,-2.87f,0), new Vector3(45,.46f,33));
            batch.Box(tile, new Vector3(0,-2.56f,0), new Vector3(34,.2f,18));
            Solid(roof, new Vector3(0,-2.56f,0), new Vector3(34,.2f,18));
            for (int side = -1; side <= 1; side += 2)
            {
                var end = new Vector3(20*side,-1.34f,0);
                var edge = new Vector3(0,-1.34f,13*side);
                batch.Box(stone,end,new Vector3(6,2.68f,18));
                batch.Box(stone,edge,new Vector3(46,2.68f,8));
                Solid(roof,end,new Vector3(6,2.68f,18));
                Solid(roof,edge,new Vector3(46,2.68f,8));
                batch.Box(steel,new Vector3(0,-.52f,side*17.02f),new Vector3(46,.65f,.14f));
                batch.Box(light,new Vector3(0,-.37f,side*17.11f),new Vector3(46,.07f,.05f));
                batch.Box(steel,new Vector3(side*23.02f,-.52f,0),new Vector3(.14f,.65f,34));
                batch.Box(light,new Vector3(side*23.11f,-.37f,0),new Vector3(.05f,.07f,34));
                batch.Box(tile,new Vector3(0,-1.31f,side*8.985f),new Vector3(34,2.3f,.04f));
                batch.Box(tile,new Vector3(side*16.985f,-1.31f,0),new Vector3(.04f,2.3f,18));
                batch.Box(light,new Vector3(0,-.33f,side*8.95f),new Vector3(34,.045f,.055f));
                batch.Box(light,new Vector3(side*16.95f,-.33f,0),new Vector3(.055f,.045f,18));
                Rail(roof,batch, new Vector3(side*22.9f,0,0),34,false);
                bool connecting = side < 0 ? index > 0 : index < Buildings.Length-1;
                if (connecting)
                {
                    Rail(roof,batch,new Vector3(-18.5f,0,side*16.9f),9,true);
                    Rail(roof,batch,new Vector3(6.5f,0,side*16.9f),33,true);
                }
                else Rail(roof,batch,new Vector3(0,0,side*16.9f),46,true);
                for (int i=0;i<10;i++)
                {
                    var step = new Vector3(side*(16.75f-i*.5f),-.22f*(i+1)-.12f,0);
                    batch.Box(stone,step,new Vector3(.51f,.24f,3.8f));
                    Solid(roof,step,new Vector3(.51f,.24f,3.8f));
                }
                for(int i=-8;i<=8;i++)
                    batch.Box(steel,new Vector3(i*2,.006f,9.3f*side),new Vector3(.13f,.01f,.48f));
                for (int i=0;i<4;i++)
                    Palm(roof,batch,palms,wind,new Vector3(side*20.8f,0,(i-1.5f)*8.8f),index*11+i+side*7);
            }
            for(int lane=-2;lane<=2;lane++)
            {
                batch.Box(steel,new Vector3(0,-2.45f,lane*3.4f),new Vector3(23,.012f,.105f));
                foreach(int side in new[]{-1,1})
                    batch.Box(steel,new Vector3(side*11.5f,-2.45f,lane*3.4f),new Vector3(.12f,.012f,1));
            }
            for(int i=0;i<8;i++) Lounger(roof,batch,new Vector3(-7.3f+i*2.15f,0,-12.3f),accent);
            Bar(roof,batch,index,accent);
            batch.Flush("Pool terrace");
            if (wind)
                palms.Flush("Wind animated palms", (part, mesh, material) =>
                    wind.Skin(part, mesh, material, material != bark));
            else
                palms.Flush("Palms");
            var pool = roof.gameObject.AddComponent<CommunalPool>();
            pool.WaterSize = new Vector2(34,18);
            pool.Surface = -.16f;
            pool.MinimumY = -2.8f;
            pool.ViewDistance = 26;
            var surface = new Batch(roof,owned);
            for(int x=-17;x<17;x++)
                for(int row=-9;row<9;row++)
                    surface.Floor(water,new Vector3(x+.5f,pool.Surface,row+.5f),1,1);
            surface.Flush("Water");
            if (Application.isPlaying)
                roof.gameObject.AddComponent<MeridianSkyPoolGuests>().Setup(pool, index, accent);
        }

        void Rail(Transform parent, Batch batch, Vector3 at, float length, bool alongX)
        {
            Vector3 Size(float width,float height) => alongX ? new Vector3(length,height,width) : new Vector3(width,height,length);
            batch.Box(glass,at+Vector3.up*.63f,Size(.07f,1.22f));
            Solid(parent,at+Vector3.up*.64f,Size(.12f,1.28f));
            batch.Box(steel,at+Vector3.up*1.25f,Size(.11f,.08f));
            batch.Box(light,at+Vector3.up*.09f,Size(.09f,.04f));
            int posts = Mathf.CeilToInt(length/3f);
            for (int i=0;i<=posts;i++)
            {
                var offset = (alongX ? Vector3.right : Vector3.forward)*length*(i/(float)posts-.5f);
                batch.Box(steel,at+offset+Vector3.up*.63f,new Vector3(.085f,1.26f,.085f));
            }
        }

        void Bridge(float start, float end)
        {
            var span = Child(transform,"Glass skywalk",new Vector3(BridgeX,0,(start+end)*.5f));
            var batch = new Batch(span,owned);
            float length = end-start;
            batch.Box(glass,new Vector3(0,-.08f,0),new Vector3(4,.16f,length));
            Solid(span,new Vector3(0,-.1f,0),new Vector3(4,.2f,length));
            for(int side=-1;side<=1;side+=2)
            {
                Rail(span,batch,new Vector3(side*1.96f,0,0),length,false);
                batch.Box(steel,new Vector3(side*1.88f,-.21f,0),new Vector3(.28f,.42f,length));
                batch.Box(light,new Vector3(side*1.71f,-.04f,0),new Vector3(.055f,.06f,length));
            }
            int panels = Mathf.CeilToInt(length/2.5f);
            for(int i=0;i<=panels;i++)
                batch.Box(steel,new Vector3(0,-.15f,length*(i/(float)panels-.5f)),new Vector3(4,.25f,.095f));
            batch.Flush("Glazed span");
        }

        void Palm(Transform roof, Batch batch, Batch palms, MeridianPalmWind wind, Vector3 at, int seed)
        {
            batch.Tube(stone,at,at+Vector3.up*.72f,.89f,.89f,1.1f,1.1f,16);
            batch.Tube(steel,at+Vector3.up*.72f,at+Vector3.up*.75f,1,1,1,1,16);
            Solid(roof,at+Vector3.up*.38f,new Vector3(1.75f,.76f,1.75f));
            float height = 5.6f+Mathf.Sin(seed*2.7f)*.85f;
            Vector3 Trunk(float t) => at+new Vector3(Mathf.Cos(seed)*t*t*.82f,.7f+height*t,Mathf.Sin(seed)*t*t*.62f);
            if (wind) wind.AddPalm(Trunk(0), Trunk(.55f), Trunk(1), seed);
            for(int i=0;i<16;i++)
            {
                float radius=.24f-i*.006f;
                palms.Tube(bark,Trunk(i/16f),Trunk((i+1)/16f),radius,radius,radius*.88f,radius*.88f,8);
            }
            for(int i=0;i<14;i++)
            {
                float angle = seed+i*2.4f;
                var dir = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var side = Vector3.Cross(dir,Vector3.up);
                float rise = .65f+1.9f*i/13f;
                float length = 3.25f-i*.093f;
                Vector3 Spine(float t) => Trunk(1)+dir*(t*length)+Vector3.up*(rise*t-2.25f*t*t+.75f*Mathf.Sin(t*Mathf.PI));
                for(int j=0;j<10;j++)
                {
                    float t = j*.1f;
                    var a = Spine(t);
                    var b = Spine(t+.1f);
                    palms.Tube(leaf,a,b,.032f,.032f,.024f,.024f,4);
                    float width = .12f+.42f*Mathf.Sin((t+.05f)*Mathf.PI);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var tip = (side*sign+dir*.72f-Vector3.up*.6f)*width;
                        palms.Leaf((i+j)%3==0 ? foliage : leaf,a,b,b+tip*.9f,a+tip+dir*.12f);
                    }
                }
            }
        }

        void Lounger(Transform roof, Batch batch, Vector3 at, Material accent)
        {
            batch.Box(timber,at+Vector3.up*.29f,new Vector3(.94f,.18f,2.25f));
            batch.Box(linen,at+new Vector3(0,.45f,.42f),new Vector3(.91f,.16f,1.4f));
            var tilt = Quaternion.Euler(32,0,0);
            batch.Box(linen,at+new Vector3(0,.68f,-.68f),new Vector3(.91f,.17f,1),tilt);
            batch.Box(accent,at+new Vector3(0,.95f,-.86f),new Vector3(.74f,.12f,.29f),tilt);
            foreach(int sign in new[]{-1,1})
                batch.Box(steel,at+new Vector3(0,.11f,sign*.84f),new Vector3(.79f,.22f,.13f));
            Solid(roof,at+Vector3.up*.29f,new Vector3(.94f,.58f,2.25f));
        }

        void Bar(Transform roof, Batch batch, int index, Material accent)
        {
            var at = new Vector3(1,0,12.25f);
            counters.Add(Child(roof,Bars[index]+" juice bar",at));
            batch.Box(timber,at+Vector3.up*.56f,new Vector3(10,1.12f,1));
            batch.Box(stone,at+Vector3.up*1.15f,new Vector3(10.4f,.12f,1.28f));
            Solid(roof,at+Vector3.up*.6f,new Vector3(10.4f,1.2f,1.28f));
            for(int i=-24;i<=24;i++)
                batch.Box(steel,at+new Vector3(i*.2f,.55f,-.51f),new Vector3(.03f,1,.05f));
            batch.Box(light,at+new Vector3(0,1.04f,-.54f),new Vector3(10,.035f,.04f));
            batch.Box(steel,at+new Vector3(0,1.45f,3.32f),new Vector3(10,2.9f,.24f));
            Solid(roof,at+new Vector3(0,1.45f,3.32f),new Vector3(10,2.9f,.24f));
            for(int i=0;i<3;i++)
            {
                float level = .93f+i*.54f;
                batch.Box(timber,at+new Vector3(0,level,2.94f),new Vector3(9.7f,.08f,.52f));
                batch.Box(light,at+new Vector3(0,level+.05f,2.86f),new Vector3(9.6f,.027f,.08f));
                for(int j=0;j<22;j++)
                {
                    var p=at+new Vector3((j-10.5f)*.4f,level+.05f,2.95f);
                    var color = accents[(j/3+i)%3];
                    float h = j%3==0 ? .22f : .28f;
                    batch.Tube(color,p,p+Vector3.up*h,.084f,.084f,.065f,.065f,8);
                    batch.Tube(color,p+Vector3.up*h,p+Vector3.up*(h+.13f),.036f,.036f,.031f,.031f,8);
                }
            }
            for(int i=-3;i<=3;i++)
            {
                var seat=at+new Vector3(i*1.35f,0,-1.23f);
                batch.Tube(steel,seat,seat+Vector3.up*.72f,.16f,.16f,.063f,.063f);
                batch.Tube(accent,seat+Vector3.up*.72f,seat+Vector3.up*.86f,.31f,.31f,.31f,.31f);
                var cup=at+new Vector3(i*1.35f,1.21f,-.21f);
                batch.Tube(linen,cup,cup+Vector3.up*.21f,.057f,.057f,.084f,.084f);
                batch.Tube(accent,cup+Vector3.up*.18f,cup+new Vector3(.05f,.32f,0),.012f,.012f,.012f,.012f,6);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var post=at+new Vector3(side*4.86f,0,.24f);
                batch.Tube(steel,post,post+Vector3.up*3.35f,.13f,.13f,.13f,.13f);
            }
            batch.Box(steel,at+new Vector3(0,3.26f,1.05f),new Vector3(11.6f,.48f,5.6f));
            batch.Box(accent,at+new Vector3(0,3.55f,1.05f),new Vector3(11.9f,.14f,5.9f));
            batch.Box(light,at+new Vector3(0,3,-1.65f),new Vector3(11.4f,.05f,.1f));
            Label(roof,Bars[index]+"   /   JUICE BAR",at+new Vector3(0,3.26f,-1.77f),3.7f,Color.white);
        }

        Transform Lift(string label, Vector3 position, bool toStreet)
        {
            var lift = Child(transform,label,position);
            var batch = new Batch(lift,owned);
            batch.Box(steel,new Vector3(0,1.58f,0),new Vector3(3.2f,3.16f,.56f));
            Solid(lift,new Vector3(0,1.58f,0),new Vector3(3.2f,3.16f,.56f));
            for(int side=-1;side<=1;side+=2)
            {
                batch.Box(timber,new Vector3(side*.61f,1.25f,-.31f),new Vector3(1.19f,2.5f,.07f));
                batch.Box(light,new Vector3(side*1.35f,1.28f,-.32f),new Vector3(.055f,2.56f,.08f));
            }
            batch.Box(steel,new Vector3(0,3.21f,-.68f),new Vector3(3.65f,.18f,2.2f));
            batch.Box(light,new Vector3(0,3.12f,-1.7f),new Vector3(3.55f,.08f,.095f));
            Label(lift,toStreet ? "SILICA  /  STREET" : "SKY POOLS",new Vector3(0,2.8f,-.31f),2.85f,Color.white);
            batch.Flush(label);
            return lift;
        }

        IEnumerator Start()
        {
            yield return null;
            while (!FieldTerminal.Instance) yield return new WaitForSecondsRealtime(.5f);
            terminal = FieldTerminal.Instance;
            var places = new List<FieldTerminal.Location>(terminal.Locations ?? System.Array.Empty<FieldTerminal.Location>());
            var entry = Child(street,"Sky Pools entrance",Vector3.back*1.8f);
            places.Insert(0,new FieldTerminal.Location { Name = Venue, Point = entry });
            terminal.Locations = places.ToArray();
        }

        void Update()
        {
            prompt = null;
            if (!player) player = FindAnyObjectByType<PlayerCharacterController>();
            if (!player || player.IsSwimming || Time.timeScale <= 0 || PhotoMode.CapturesInput || FieldTerminal.CapturesInput) return;
            if (!input) input = player.GetComponent<PlayerInputHandler>();
            if (!input || !input.CanProcessInput()) return;
            bool pressed = Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true;
            var position = player.transform.position;
            bool below = (position-street.position).sqrMagnitude < 9;
            if (below || (position-upper.position).sqrMagnitude < 9)
            {
                prompt = below ? "E / X   Lift to Sky Pools" : "E / X   Lift to Silica Arcade";
                if (pressed && player.TryGetComponent<CharacterController>(out var body) && body.enabled)
                {
                    var destination = below ? upper : street;
                    body.enabled = false;
                    player.transform.position = destination.TransformPoint(new Vector3(0,.1f,-1.65f));
                    player.CharacterVelocity = Vector3.zero;
                    body.enabled = true;
                }
                return;
            }
            foreach (var counter in counters)
            {
                var point = counter.InverseTransformPoint(position);
                if (Mathf.Abs(point.x)>5.2f || Mathf.Abs(point.y)>1.5f || Mathf.Abs(point.z)>2.6f) continue;
                prompt = "E / X   Fresh fruit juice  ·  " + DrinkPrice + " credits";
                var economy = FreeRoamEconomy.Instance;
                if (pressed && economy && Time.unscaledTime >= noticeUntil)
                {
                    noticeUntil = Time.unscaledTime + 2;
                    if (economy.Data.credits < DrinkPrice) notice = "Not enough credits";
                    else
                    {
                        economy.Data.credits -= DrinkPrice;
                        economy.EatFood(12, foodPurchased:true);
                        economy.Commit();
                        notice = "Juice served  ·  " + economy.Data.credits + " credits left";
                    }
                }
                return;
            }
        }

        void OnGUI()
        {
            if (prompt != null)
                GUI.Box(new Rect((Screen.width-360)*.5f,Screen.height*.75f,360,34),
                    Time.unscaledTime < noticeUntil ? notice : prompt);
        }

        void OnDestroy()
        {
            if (terminal && terminal.Locations != null)
                terminal.Locations = System.Array.FindAll(terminal.Locations, p => !p.Point || !p.Point.IsChildOf(transform));
            foreach (var item in owned)
                if (Application.isPlaying) Destroy(item);
                else DestroyImmediate(item);
        }
    }
}
