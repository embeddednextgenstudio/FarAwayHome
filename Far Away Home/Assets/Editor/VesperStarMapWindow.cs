using System;
using System.IO;
using System.Linq;
using FarAwayHome.Gameplay;
using FarAwayHome.SpaceTravel;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Editor
{
    public sealed class VesperStarMapWindow : EditorWindow
    {
        StarMapCatalog catalog;
        StarMapView view;
        string[] labels;
        int selected;
        float yaw, pitch = 51f, zoom = 1f;

        [MenuItem("Tools/Far Away Home/Space Travel/Preview star map")]
        static void Open() => GetWindow<VesperStarMapWindow>("Vesper Navigation");

        void OnEnable()
        {
            catalog = StarMapCatalog.Load();
            var shader = Resources.Load<Shader>("MarsTravel/VesperStarMap");
            if (catalog == null || !shader) return;
            labels = catalog.bodies.Select(body => body.name).ToArray();
            selected = Mathf.Max(0, Array.FindIndex(catalog.bodies, body => body.id == "mars"));
            view = new StarMapView(catalog, shader);
        }

        void OnDisable()
        {
            view?.Dispose();
            view = null;
        }

        void OnGUI()
        {
            if (view == null) { EditorGUILayout.HelpBox("The navigation catalogue or shader could not be loaded.", MessageType.Error); return; }
            selected = EditorGUILayout.Popup("Celestial body", selected, labels);
            yaw = EditorGUILayout.Slider("Heading", yaw, -180f, 180f);
            pitch = EditorGUILayout.Slider("Inclination", pitch, 18f, 82f);
            zoom = EditorGUILayout.Slider("Zoom", zoom, .88f, 6f);
            var surface = GUILayoutUtility.GetAspectRect((float)view.Image.width / view.Image.height);
            if (Event.current.type == EventType.Repaint)
            {
                view.Render((float)EditorApplication.timeSinceStartup, Quaternion.Euler(pitch, yaw, 0f), zoom, selected, "meridian");
                GUI.DrawTexture(surface, view.Image);
            }
            if (Event.current.type == EventType.MouseDown && surface.Contains(Event.current.mousePosition))
            {
                int hit = view.Pick(Event.current.mousePosition, surface);
                if (hit >= 0) selected = hit;
            }

            var body = catalog.bodies[selected];
            EditorGUILayout.HelpBox(body.status + " · " + body.description + "\n" + body.environment, MessageType.Info);
            if (GUILayout.Button("Validate Navigation")) ValidateNavigation();
        }

        void Update() => Repaint();

        [MenuItem("Tools/Far Away Home/Space Travel/Validate star map")]
        public static void ValidateNavigation()
        {
            var catalog = StarMapCatalog.Load();
            Check(catalog != null, "Catalogue could not load.");
            Check(catalog.bodies.Length >= 30, "Celestial body entries are missing.");
            Check(catalog.FindBody("phobos")?.parent == "mars" && catalog.FindBody("europa")?.parent == "jupiter",
                "Expected moon orbits are missing.");
            Check(catalog.FindBody("earth")?.status == "Locked" && catalog.FindSite("earth") == null,
                "A locked route was incorrectly registered.");
            Check(catalog.sites.Length == 2 && catalog.FindSite("helix")?.body == "mars" &&
                catalog.FindSite("meridian")?.body == "mars", "Only the two authored Mars spaceports are connected.");
            foreach (var site in catalog.sites)
                Check(EditorBuildSettings.scenes.Any(s => s.enabled && Path.GetFileNameWithoutExtension(s.path) == site.scene),
                    site.name + " points to a disabled or missing build scene.");

            if (SceneManager.GetActiveScene().name == "Main_Scene")
            {
                var ship = UnityEngine.Object.FindAnyObjectByType<FAHSpaceTravelManager>(FindObjectsInactive.Include);
                Check(ship && ship.FirstSpaceport && ship.SecondSpaceport && ship.FirstSpaceport != ship.SecondSpaceport,
                    "Main_Scene Vesper route bindings are incomplete.");
                Check(ship.FirstSpaceport.LandingAnchor && ship.SecondSpaceport.LandingAnchor &&
                    ship.FirstSpaceport.PlayerArrival && ship.SecondSpaceport.PlayerArrival, "A registered spaceport is missing its anchors.");
            }

            var old = JsonUtility.FromJson<FreeRoamSession.ShipState>("{\"aboard\":true,\"inOrbit\":true,\"secondPort\":false}");
            Check(old.aboard && old.inOrbit && string.IsNullOrEmpty(old.plottedLanding), "An older snapshot cannot be read.");
            old.plottedLanding = "meridian";
            var restored = JsonUtility.FromJson<FreeRoamSession.ShipState>(JsonUtility.ToJson(old));
            Check(restored.inOrbit && restored.plottedLanding == "meridian", "The plotted route did not round-trip.");

            bool graphics = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (graphics) ValidateProjection(catalog);
            Debug.Log("Vesper star map checks passed. 30 bodies and two Mars sites. Saved routes round-trip." +
                (graphics ? " Rendered model and point picking verified." : " Graphics checks skipped on the headless device."));
        }

        static void ValidateProjection(StarMapCatalog catalog)
        {
            var shader = Resources.Load<Shader>("MarsTravel/VesperStarMap");
            Check(shader && shader.isSupported, "Navigation shader failed to load.");
            using var view = new StarMapView(catalog, shader);
            var mars = Array.FindIndex(catalog.bodies, body => body.id == "mars");
            var moon = Array.FindIndex(catalog.bodies, body => body.id == "phobos");
            var surface = new Rect(0f, 0f, view.Image.width, view.Image.height);
            view.Render(3f, Quaternion.Euler(51f, 17f, 0f), 4f, mars, "meridian");
            Vector2 marsPoint = view.ScreenPoint(mars, surface);
            Check(view.Pick(marsPoint, surface) == mars, "Mars could not be selected from the projected surface.");
            Vector2 moonPoint = view.ScreenPoint(moon, surface);
            Check(view.Pick(moonPoint, surface) == moon, "A moon could not be picked independently from its parent.");
            view.Render(3f, Quaternion.Euler(66f, 48f, 0f), 2.7f, mars, null);
            Check(Vector2.Distance(moonPoint, view.ScreenPoint(moon, surface)) > 2f, "Rotating and zooming did not move the projected moon.");
            var texture = new Texture2D(view.Image.width, view.Image.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = view.Image;
                texture.ReadPixels(surface, 0, 0);
                texture.Apply();
                Color center = texture.GetPixel(view.Image.width / 2, view.Image.height / 2);
                Color corner = texture.GetPixel(1, 1);
                Check(Mathf.Abs(center.r - corner.r) + Mathf.Abs(center.g - corner.g) + Mathf.Abs(center.b - corner.b) > .03f,
                    "The real navigation render target did not contain the centered Mars planet.");
            }
            finally
            {
                RenderTexture.active = previous;
                DestroyImmediate(texture);
            }
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
