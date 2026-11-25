using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    public sealed class CityBillboardAdvertisements : MonoBehaviour
    {
        public Texture2D[] Atlases;
        public float[] Durations;

        const int Columns = 8, Rows = 6;
        const float SlotSeconds = 6f, VisibilityRange = 220f;
        static readonly string[] AnimeAds = { "Canteen", "Phoenix", "XR7", "HelixShores" };
        static readonly Vector3[] HelixMounts =
        {
            new(108f,-11.73f,-148f), new(76f,-11.73f,-168f), new(104f,-11.73f,-194f)
        };
        readonly List<Spot> screens = new();
        readonly List<Ad> playlist = new();
        Transform viewer;
        float nextRefresh, nextViewerCheck;
        Material standMaterial;
        int animeCount;

        sealed class Ad
        {
            public Material Surface;
            public float Duration;
            public int Frame = -1;
        }

        sealed class Spot
        {
            public Renderer Front, Back, AuthoredMount;
            public Vector3 Center;
            public int Offset, Slot = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main_Scene" || FindAnyObjectByType<CityBillboardAdvertisements>()) return;
            var prefab = Resources.Load<CityBillboardAdvertisements>("SecondCityAdvertisements");
            if (prefab)
            {
                var list = Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(list.gameObject, scene);
            }
            else
            {
                var controller = new GameObject("City anime billboards");
                SceneManager.MoveGameObjectToScene(controller, scene);
                controller.AddComponent<CityBillboardAdvertisements>();
            }
        }

        void Start()
        {
            name = "City movie billboards";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return;
            foreach (string ad in AnimeAds)
                Add(Resources.Load<Texture2D>("AnimeCityAds/" + ad), SlotSeconds, shader);
            animeCount = playlist.Count;
            if (Atlases != null)
                for (int index = 0; index < Atlases.Length; index++)
                    Add(Atlases[index], Durations != null && index < Durations.Length ? Durations[index] : 4.8f, shader);
            if (playlist.Count == 0) return;
            var city = Array.Find(gameObject.scene.GetRootGameObjects(), root => root.name == "Glass Meridian Integration");
            if (city) BindAuthored(city, 12);
            if (animeCount > 0)
            {
                standMaterial = new Material(shader) {name = "Anime billboard frame", color = new Color(.075f,.12f,.16f)};
                for (int index = 0; index < HelixMounts.Length; index++)
                    InstallHelixStand(HelixMounts[index], index);
            }
        }

        void Add(Texture2D atlas, float duration, Shader shader)
        {
            if (!atlas) return;
            var surface = new Material(shader) { name = "City ad · " + atlas.name };
            surface.SetTexture("_BaseMap", atlas);
            surface.SetTextureScale("_BaseMap", new Vector2(1f / Columns - 1f / atlas.width, 1f / Rows - 1f / atlas.height));
            playlist.Add(new Ad {Surface = surface, Duration = Mathf.Max(duration,.1f)});
            SetFrame(playlist[^1],0);
        }

        void BindAuthored(GameObject city, int limit)
        {
            var panels = new List<Renderer>();
            foreach (var renderer in city.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = renderer.name.ToLowerInvariant();
                if ((key.Contains("billboard") || key.Contains("advert") || key.Contains("ad panel")) &&
                    !key.Contains("frame") && !key.Contains("support") && !key.Contains("pole"))
                    panels.Add(renderer);
            }
            // Spread the selected panels through the district instead of filling one block first.
            panels.Sort((a,b) => a.bounds.center.x.CompareTo(b.bounds.center.x));
            int count = Mathf.Min(panels.Count,limit);
            for (int i = 0; i < count; i++)
            {
                var mount = panels[i * panels.Count / count];
                Bounds bounds = mount.bounds;
                float width = Mathf.Clamp(Mathf.Max(bounds.size.x,bounds.size.z),4f,12f);
                float height = width * .5625f;
                Vector3 center = bounds.center + Vector3.up * (height * .5f + 1);
                var direction = bounds.size.x > bounds.size.z ? Quaternion.identity : Quaternion.Euler(0,90,0);
                AddPanel(center,direction,width,i,mount);
            }
        }

        void InstallHelixStand(Vector3 location, int index)
        {
            if (!Physics.Raycast(location + Vector3.up * 4f,Vector3.down,out var ground,8f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) || ground.normal.y < .7f ||
                Mathf.Abs(location.y-ground.point.y)>2.5f) return;
            float width = 6.4f;
            Vector3 center = ground.point + Vector3.up * 4.1f;
            Quaternion facing = Quaternion.Euler(0,index==1 ? 10 : 105,0);
            BuildFrame("Anime billboard backing",center,facing,new Vector3(width+.26f,3.86f,.16f));
            for (int side = -1; side <= 1; side += 2)
                BuildFrame("Anime billboard stand",ground.point + Vector3.up*1.2f + facing*Vector3.right*(2.24f*side),
                    facing,new Vector3(.19f,2.4f,.17f));
            AddPanel(center,facing,width,index,null);
        }

        void BuildFrame(string label, Vector3 position, Quaternion rotation, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.transform.SetParent(transform,false);
            part.transform.SetPositionAndRotation(position,rotation);
            part.transform.localScale = size;
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<MeshRenderer>().sharedMaterial = standMaterial;
        }

        void AddPanel(Vector3 center, Quaternion facing, float width, int offset, Renderer anchor)
        {
            var panel = new Spot {Center = center, Offset = offset, AuthoredMount = anchor};
            panel.Front = CreateFace(center,facing,width);
            panel.Back = CreateFace(center,facing*Quaternion.Euler(0,180,0),width);
            screens.Add(panel);
            UpdateScreen(panel,0f,true);
        }

        Renderer CreateFace(Vector3 center, Quaternion facing, float width)
        {
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Anime billboard screen";
            screen.transform.SetParent(transform,false);
            screen.transform.SetPositionAndRotation(center - facing*Vector3.forward*.12f,facing);
            screen.transform.localScale = new Vector3(width,width*.5625f,1);
            screen.GetComponent<Collider>().enabled = false;
            var renderer = screen.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        void Update()
        {
            if (Time.unscaledTime < nextRefresh || screens.Count == 0) return;
            nextRefresh = Time.unscaledTime + .10f;
            if (!viewer || Time.unscaledTime >= nextViewerCheck)
            {
                var camera = Camera.main;
                viewer = camera ? camera.transform : null;
                nextViewerCheck = Time.unscaledTime + .5f;
            }
            if (!viewer) return;
            foreach (var screen in screens)
            {
                bool near = (viewer.position - screen.Center).sqrMagnitude < VisibilityRange * VisibilityRange;
                UpdateScreen(screen,Time.unscaledTime,near);
            }
        }

        void UpdateScreen(Spot screen, float clock, bool near)
        {
            bool visible = !screen.AuthoredMount || screen.AuthoredMount.gameObject.activeInHierarchy;
            screen.Front.enabled = screen.Back.enabled = visible;
            if (!near || !visible) return;
            int epoch = Mathf.FloorToInt(clock / SlotSeconds);
            int index = (epoch + screen.Offset) % playlist.Count;
            var ad = playlist[index];
            float elapsed = clock - epoch * SlotSeconds;
            int frame = Mathf.Min(Columns*Rows-1,Mathf.FloorToInt(elapsed / ad.Duration * Columns*Rows));
            SetFrame(ad,frame);
            if (screen.Slot == index) return;
            screen.Front.sharedMaterial = screen.Back.sharedMaterial = ad.Surface;
            screen.Slot = index;
        }

        static void SetFrame(Ad ad, int frame)
        {
            if (ad.Frame == frame) return;
            ad.Frame = frame;
            var atlas = ad.Surface.GetTexture("_BaseMap");
            ad.Surface.SetTextureOffset("_BaseMap",new Vector2(frame % Columns / (float)Columns + .5f/atlas.width,
                1f-(frame / Columns+1)/(float)Rows + .5f/atlas.height));
        }

        void OnDestroy()
        {
            foreach (var ad in playlist)
                if (ad.Surface) Destroy(ad.Surface);
            if (standMaterial) Destroy(standMaterial);
        }
    }
}
