using System;
using System.Linq;
using FarAwayHome.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FAH.Racing
{
    public sealed partial class HyperRace
    {
        const string RegistrarName = "ticket_office";
        const string MapName = "Hyper Racing · Glass Meridian";
        Transform registrar, entryMarker;
        float nextMapCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterVenueLoader()
        {
            SceneManager.sceneLoaded -= SceneReady;
            SceneManager.sceneLoaded += SceneReady;
        }

        static void SceneReady(Scene scene, LoadSceneMode _)
        {
            if (scene.name != "Main_Scene") return;
            var existing = FindRegistrar(scene);
            if (!existing) return;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<HyperRace>(true)) return;
            var venue = new GameObject("Hyper Racing venue controller");
            SceneManager.MoveGameObjectToScene(venue, scene);
            venue.transform.position = existing.position;
            venue.AddComponent<HyperRace>().registrar = existing;
        }

        static Transform FindRegistrar(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
                if (string.Equals(root.name, RegistrarName, StringComparison.OrdinalIgnoreCase)) return root.transform;
            foreach (var root in roots)
                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                    if (string.Equals(item.name, RegistrarName, StringComparison.OrdinalIgnoreCase)) return item;
            return null;
        }

        bool BuildAtRegistrar()
        {
            if (!registrar) registrar = FindRegistrar(gameObject.scene);
            if (!registrar) return false;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return false;

            world = new GameObject("HYPER RACING | Glass Meridian circuits");
            SceneManager.MoveGameObjectToScene(world, gameObject.scene);
            desk = registrar;
            Vector3 street = registrar.position;
            center = new Vector3(street.x, Mathf.Max(100f, street.y + 100f), street.z);
            var road = Mat(shader, new Color(.16f,.23f,.31f));
            var rails = Mat(shader, new Color(.11f,.78f,.91f));
            var marks = Mat(shader, new Color(1f,.58f,.18f));
            for (int i = 0; i < tracks.Length; i++) BuildCircuit(i, road, rails, marks);
            ready = true;
            return true;
        }

        void CreateEntranceMarker()
        {
            if (!desk || entryMarker) return;
            var heading = registrar ? Vector3.ProjectOnPlane(desk.forward, Vector3.up).normalized : Vector3.back;
            if (heading.sqrMagnitude < .01f) heading = Vector3.back;
            Vector3 target = desk.position + heading * 2.15f;
            var renderers = desk.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                float depth = Mathf.Abs(heading.x)*bounds.extents.x + Mathf.Abs(heading.z)*bounds.extents.z;
                target = bounds.center + heading * (depth + 1.1f);
                target.y = bounds.min.y;
            }
            if (Physics.Raycast(target + Vector3.up * 2f, Vector3.down, out var floorHit, 5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floorHit.normal.y >= .75f &&
                Mathf.Abs(desk.position.y - floorHit.point.y) < 1.6f) target = floorHit.point;

            entryMarker = new GameObject("Hyper Racing registration entrance").transform;
            entryMarker.SetParent(desk, true);
            entryMarker.position = target;
            if (!registrar) return;
            var sign = new GameObject("Hyper Racing wayfinding sign").AddComponent<TextMesh>();
            sign.transform.SetParent(entryMarker, true);
            sign.transform.position = target + Vector3.up * 2.2f;
            sign.transform.rotation = Quaternion.LookRotation(-heading, Vector3.up);
            sign.anchor = TextAnchor.MiddleCenter;
            sign.alignment = TextAlignment.Center;
            sign.characterSize = .095f;
            sign.fontSize = 52;
            sign.color = new Color(.29f,.91f,1f);
            sign.text = "HYPER RACING\nE-TICKETS  ·  R / Y";
        }

        void RegisterMapLocation()
        {
            var terminal = FieldTerminal.Instance;
            if (!terminal || !entryMarker) return;
            var places = terminal.Locations ?? Array.Empty<FieldTerminal.Location>();
            if (places.Any(place => place.Point == entryMarker)) return;
            terminal.Locations = places.Append(new FieldTerminal.Location { Name = MapName, Point = entryMarker }).ToArray();
        }

        void RemoveMapLocation()
        {
            var terminal = FieldTerminal.Instance;
            if (!terminal || !entryMarker || terminal.Locations == null) return;
            terminal.Locations = terminal.Locations.Where(place => place.Point != entryMarker).ToArray();
        }
    }
}
