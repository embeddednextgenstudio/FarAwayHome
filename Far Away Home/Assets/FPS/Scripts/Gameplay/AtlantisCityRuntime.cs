using System.Collections.Generic;
using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed class AtlantisCityRuntime : MonoBehaviour
    {
        internal const string CityName = "Atlantis City";
        internal const float LayoutScale = 1.55f;
        const float SectorHalfWidth = 91f;
        static readonly Vector3 PreviousCenter = new(1115f, 46f, 418f);
        internal static readonly Vector3 Center = new(2450f, 46f, 1700f);
        internal static readonly Vector3 Arrival = Center + new Vector3(-78f * LayoutScale, .1f, 0f);
        const string CityResource = "AtlantisCity/CityVisual";
        static AtlantisCityRuntime instance;
        GameObject city;
        Transform landing;
        AtlantisApartment apartment;
        Material foundation, deck, marker;
        PlayerCharacterController player;
        bool registered;
        float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        internal static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main_Scene" || FreeRoamSession.ShadowsLaunchRequested ||  instance) return;
            var sector = new GameObject("Atlantis sector streamer");
            SceneManager.MoveGameObjectToScene(sector, scene);
            instance = sector.AddComponent<AtlantisCityRuntime>();
        }

        internal static bool IsInSector(Vector3 position)
        {
            var delta = position - Center;
            return Mathf.Abs(delta.x) <= 420f && Mathf.Abs(delta.z) <= 420f &&
                delta.y >= -15f && delta.y <= 160f;
        }

        internal static Vector3 UpgradeSavedPosition(Vector3 position, bool scaled)
        {
            var offset = position - PreviousCenter;
            var oldHome = offset - new Vector3(-7f,73f,-82f);
            if (Mathf.Abs(oldHome.x) <= 16f && oldHome.z >= -25f && oldHome.z <= 1f &&
                oldHome.y >= -1f && oldHome.y <= 64f)
                return AtlantisApartment.SuiteOrigin + oldHome;
            if (!IsInOriginalSector(scaled ? offset/LayoutScale : offset)) return position;
            return Center + (scaled ? offset : offset * LayoutScale);
        }

        static bool IsInOriginalSector(Vector3 offset) =>
            Mathf.Abs(offset.x) <= SectorHalfWidth && Mathf.Abs(offset.z) <= 41f &&
            offset.y >= -4f && offset.y <= 96f;

        internal static bool EnsureReady()
        {
            if (!instance) return false;
            if (!instance.city && !instance.BuildCity()) return false;
            instance.city.SetActive(true);
            return true;
        }

        internal static bool EnsureApartment(Vector3 position) => EnsureReady() && instance.apartment &&
            (AtlantisApartment.ContainsSuitePosition(position) ? instance.apartment.EnsureSuite() :
                instance.apartment.EnsureTowerFloor(position));

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .6f;
            if (!player) player = FindAnyObjectByType<PlayerCharacterController>(FindObjectsInactive.Include);
            if (!player) return;
            var position = player.transform.position;
            Vector3 offset = position - Center;
            offset.y = 0f;
            float range = city && city.activeSelf ? 710f : 630f;
            bool nearby = offset.sqrMagnitude < range * range;
            if (nearby) EnsureReady();
            else if (city && city.activeSelf) city.SetActive(false);
            if (!registered && landing && FieldTerminal.Instance)
            {
                var terminal = FieldTerminal.Instance;
                var locations = new List<FieldTerminal.Location>(terminal.Locations ?? System.Array.Empty<FieldTerminal.Location>());
                if (!locations.Exists(place => place.Name == CityName))
                    locations.Add(new FieldTerminal.Location { Name = CityName, Point = landing });
                if (apartment && !locations.Exists(place => place.Name == AtlantisApartment.MapName))
                    locations.Add(new FieldTerminal.Location { Name = AtlantisApartment.MapName, Point = apartment.Entrance });
                terminal.Locations = locations.ToArray();
                registered = true;
            }
        }

        bool BuildCity()
        {
            var visual = Resources.Load<GameObject>(CityResource);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!visual || !shader) return false;
            city = new GameObject(CityName);
            city.transform.SetParent(transform, false);
            city.transform.position = Center;
            city.transform.localScale = Vector3.one * LayoutScale;
            AtlantisValley.Build(city.transform);
            var environment = Instantiate(visual, city.transform, false);
            foreach (var filter in environment.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || filter.GetComponent<Collider>()) continue;
                string id = filter.name.ToLowerInvariant();
                if (id.Contains("landscape") || id.Contains("street_level") || id.Contains("skyscraper") ||
                    id.Contains("metal_gray") || id.Contains("metal_black"))
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }

            foundation = new Material(shader) { name = "Atlantis retaining terrace", color = new Color(.34f,.20f,.16f) };
            deck = new Material(shader) { name = "Atlantis shuttle plaza", color = new Color(.19f,.23f,.27f) };
            marker = new Material(shader) { name = "Atlantis access lights", color = new Color(.16f,.64f,.70f) };
            marker.EnableKeyword("_EMISSION");
            marker.SetColor("_EmissionColor", new Color(.09f,.32f,.38f));
            // Support the licensed streets from below while preserving their curbs and authored surfaces.
            Box("Terrace", new Vector3(0,-26.1f,0), new Vector3(140f,50f,77f), foundation, true);
            Box("Shuttle plaza", new Vector3(-77f,-.35f,0), new Vector3(26f,.70f,17f), deck, true);
            Box("Street entry", new Vector3(-63.5f,-.39f,0), new Vector3(9f,.75f,8f), deck, true);
            Box("Plaza footing", new Vector3(-77f,-26.35f,0), new Vector3(26f,51.3f,17f), foundation, false);
            foreach (float side in new[] { -1f, 1f })
            {
                Box("Plaza edge", new Vector3(-77f,.44f,side*8.25f), new Vector3(25.2f,.88f,.18f), deck, true);
                Box("Shuttle lane marker", new Vector3(-75f,.008f,side*3.55f), new Vector3(20f,.018f,.10f), marker, false);
            }
            var sign = new GameObject(CityName + " arrival sign").AddComponent<TextMeshPro>();
            sign.transform.SetParent(city.transform, false);
            sign.transform.SetLocalPositionAndRotation(new Vector3(-70f,2.25f, -5.6f), Quaternion.Euler(0,-90f,0));
            sign.text = "ATLANTIS CITY\nSHUTTLE PLAZA";
            sign.alignment = TextAlignmentOptions.Center;
            sign.fontSize = 2.2f;
            sign.rectTransform.sizeDelta = new Vector2(8f,2f);
            sign.color = new Color(.68f,.92f,.95f);
            PlazaAdvert(new Vector3(-83f,1.95f,7.75f), Quaternion.identity,
                "TIDELINE OUTFITTERS", "GEAR FOR THE NEXT SOL", new Color(.74f,.93f,1f));
            PlazaAdvert(new Vector3(-72f,1.95f,-7.75f), Quaternion.Euler(0f,180f,0f),
                "VANTA REPAIR", "REPAIRS WHILE YOU WAIT", new Color(1f,.74f,.43f));
            PlazaAdvert(new Vector3(-87f,1.95f,-7.75f), Quaternion.Euler(0f,180f,0f),
                "MARS ATLAS", "M THEN G   |   LB + VIEW THEN X", new Color(.67f,.97f,.89f));
            landing = new GameObject("Atlantis arrival").transform;
            landing.SetParent(city.transform, false);
            landing.position = Arrival;
            apartment = AtlantisApartment.Install(city.transform,player);
            return true;
        }

        void PlazaAdvert(Vector3 position, Quaternion rotation, string title, string caption, Color color)
        {
            Box(title + " panel", position, new Vector3(5.6f,1.55f,.20f), deck, false);
            Box(title + " post", position-Vector3.up*.93f, new Vector3(.22f,2f,.22f), deck, false);
            Box(title + " light", position+Vector3.up*.78f, new Vector3(5.6f,.08f,.24f), marker, false);
            var label = new GameObject(title + " text").AddComponent<TextMeshPro>();
            label.transform.SetParent(city.transform, false);
            label.transform.SetLocalPositionAndRotation(position-rotation*Vector3.forward*.11f, rotation);
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(5.45f,1.45f);
            label.fontSize = 2.5f;
            label.color = color;
            label.text = title + "\n<size=64%>" + caption + "</size>";
        }

        void Box(string label, Vector3 position, Vector3 size, Material material, bool solid)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.transform.SetParent(city.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.GetComponent<Collider>().enabled = solid;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (foundation) Destroy(foundation);
            if (deck) Destroy(deck);
            if (marker) Destroy(marker);
        }
    }
}
