using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class ClubAssetDressing : MonoBehaviour
    {
        static readonly string[] ClubNames = { "ION VEIL", "RED SHIFT" };
        readonly HashSet<Transform> dressed = new();
        readonly List<Material> materials = new();
        readonly List<Renderer> replaced = new();
        readonly List<GameObject> decorations = new();
        int scans;
        GameObject tower, kit;
        Shader shader;
        float nextCheck;

        void Update()
        {
            if (dressed.Count == ClubNames.Length || scans >= 8 || Time.unscaledTime < nextCheck) return;
            scans++;
            nextCheck = Time.unscaledTime + 3f;
            foreach (var root in FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                string objectName = root.name;
                int club = string.Equals(objectName, ClubNames[0], StringComparison.OrdinalIgnoreCase) ? 0 :
                    string.Equals(objectName, ClubNames[1], StringComparison.OrdinalIgnoreCase) ? 1 : -1;
                if (club < 0 || root.gameObject.scene != gameObject.scene || dressed.Contains(root) ||
                    !root.GetComponent("MeridianNightclub")) continue;
                Dress(root, club == 0);
                dressed.Add(root);
            }
        }

        void Dress(Transform venue, bool ionVeil)
        {
            tower ??= Resources.Load<GameObject>("WorldAdditions/modern-night-building-game-ready");
            kit ??= Resources.Load<GameObject>("ClubKit/Club");
            shader ??= Shader.Find("Universal Render Pipeline/Lit");
            var existing = venue.GetComponentsInChildren<MeshRenderer>(true);
            var floor = existing.FirstOrDefault(r => r.name.Equals("Dance floor", StringComparison.OrdinalIgnoreCase));
            if (!floor) floor = existing.FirstOrDefault(r => r.name.Equals("Walkable Floor", StringComparison.OrdinalIgnoreCase));
            if (!floor) floor = existing.FirstOrDefault(r => r.name.Equals("Floor", StringComparison.OrdinalIgnoreCase));
            var decor = new GameObject("Imported club architecture").transform;
            decor.SetParent(venue, false);
            decorations.Add(decor.gameObject);
            if (floor) decor.gameObject.AddComponent<NightclubVenuePatrons>().Initialize(floor.bounds);

            if (tower)
            {
                var model = Instantiate(tower, decor);
                model.name = "Modern Night Building · roof lantern";
                model.transform.localScale *= ionVeil ? .32f : .26f;
                model.transform.localRotation = Quaternion.Euler(0f, ionVeil ? 0f : 45f, 0f);
                var shell = model.GetComponentsInChildren<Renderer>();
                if (shell.Length > 0)
                {
                    var bounds = shell[0].bounds;
                    foreach (var item in shell) bounds.Encapsulate(item.bounds);
                    var center = floor ? floor.bounds.center : venue.position;
                    float fallbackRoof = floor ? floor.bounds.max.y + 4.6f : center.y + 4.6f;
                    var roof = existing.Where(r => r.name.Equals("Roof", StringComparison.OrdinalIgnoreCase))
                        .Select(r => r.bounds.max.y).DefaultIfEmpty(fallbackRoof).Max();
                    var desired = new Vector3(center.x, roof - .12f, center.z);
                    model.transform.position += desired - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                }
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            }

            if (!kit || !shader) return;
            var prototypes = kit.GetComponentsInChildren<MeshFilter>(true);
            var upholstery = MakeMaterial("Interior", ionVeil ? new Color(.77f, .93f, 1f) : new Color(1f, .76f, .68f));
            foreach (var item in existing)
            {
                string part = item.name.ToLowerInvariant() switch
                {
                    "lounge sofa" => "Sofa_1",
                    "lounge table" => "Table_1",
                    "bar stool" => "BarChair1_1",
                    _ => null
                };
                if (part == null || !item.enabled) continue;
                var source = prototypes.FirstOrDefault(f => f.name == part);
                if (!source || !PlaceFurniture(source, item, decor, upholstery)) continue;
                item.enabled = false;
                replaced.Add(item);
            }

            var lightCenter = (floor ? floor.bounds.center : venue.position) + Vector3.up * 2.6f;
            var color = ionVeil ? new Color(.24f, .65f, 1f) : new Color(1f, .22f, .34f);
            AddLight(decor, lightCenter + venue.transform.right * 2.5f, color);
            AddLight(decor, lightCenter - venue.transform.right * 2.5f, color);
        }

        Material MakeMaterial(string texture, Color tint)
        {
            var material = new Material(shader) { color = tint, name = "Club kit upholstery" };
            var atlas = Resources.Load<Texture2D>("ClubKit/" + texture);
            if (atlas) material.SetTexture("_BaseMap", atlas);
            material.SetFloat("_Smoothness", .26f);
            materials.Add(material);
            return material;
        }

        static bool PlaceFurniture(MeshFilter source, MeshRenderer target, Transform parent, Material material)
        {
            var targetMesh = target.GetComponent<MeshFilter>();
            if (!source.sharedMesh || !targetMesh || !targetMesh.sharedMesh) return false;
            var desired = targetMesh.sharedMesh.bounds;
            Vector3 scale = target.transform.lossyScale;
            Vector3 targetSize = Vector3.Scale(desired.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            var basis = Matrix4x4.TRS(Vector3.zero, source.transform.rotation, source.transform.lossyScale);
            var src = source.sharedMesh.bounds;
            var bounds = new Bounds(basis.MultiplyPoint3x4(src.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                bounds.Encapsulate(basis.MultiplyPoint3x4(src.center + Vector3.Scale(src.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            if (bounds.size.x < .01f || bounds.size.y < .01f || bounds.size.z < .01f) return false;

            var footprint = new GameObject(target.name + " · Night Dance Club").transform;
            footprint.SetPositionAndRotation(target.transform.TransformPoint(desired.center), target.transform.rotation);
            Vector3 fitted = new(targetSize.x / bounds.size.x, targetSize.y / bounds.size.y, targetSize.z / bounds.size.z);
            footprint.localScale = fitted;
            footprint.SetParent(parent, true);
            var holder = new GameObject(source.name);
            holder.transform.SetParent(footprint, false);
            holder.transform.localPosition = -bounds.center;
            holder.transform.localRotation = source.transform.rotation;
            holder.transform.localScale = source.transform.lossyScale;
            holder.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            holder.AddComponent<MeshRenderer>().sharedMaterial = material;
            return true;
        }

        static void AddLight(Transform root, Vector3 position, Color color)
        {
            var accent = new GameObject("Club kit light").AddComponent<Light>();
            accent.transform.SetParent(root, false);
            accent.transform.position = position;
            accent.type = LightType.Point;
            accent.range = 6f;
            accent.color = color;
            accent.intensity = 1.8f;
            accent.shadows = LightShadows.None;
        }

        void OnDestroy()
        {
            foreach (var renderer in replaced)
                if (renderer) renderer.enabled = true;
            foreach (var decoration in decorations)
                if (decoration) Destroy(decoration);
            foreach (var material in materials)
                if (material) Destroy(material);
        }
    }

    internal sealed class NightclubVenuePatrons : MonoBehaviour
    {
        static readonly string[] Cast = { "Diana", "Freya", "Adventurer 1" };
        Bounds floor;
        GameObject crowd;
        MarsDayNightWeather clock;
        float next;

        internal void Initialize(Bounds danceFloor)
        {
            floor = danceFloor;
            clock = FindAnyObjectByType<MarsDayNightWeather>();
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + .75f;
            var view = Camera.main;
            float hour = clock ? clock.TimeOfDay : 22f;
            bool present = view && (hour >= 18f || hour < 5f) &&
                floor.SqrDistance(view.transform.position) < 45f * 45f;
            if (present && !crowd) Spawn();
            if (crowd && crowd.activeSelf != present) crowd.SetActive(present);
        }

        void Spawn()
        {
            var concert = Resources.Load<BeachConcert>("HelixBeachConcert");
            if (!concert || !concert.CrowdDances) return;
            crowd = new GameObject("Evening club patrons");
            crowd.transform.SetParent(transform, false);
            Vector3 center = floor.center;
            center.y = floor.max.y + .015f;
            for (int i = 0; i < Cast.Length; i++)
            {
                var prefab = ResortHumanMotion.ClothedModel(Cast[i]);
                if (!prefab) continue;
                Vector3 at = center + new Vector3(Mathf.Min(floor.extents.x * .58f, 3f) * (i - 1), 0f,
                    Mathf.Min(floor.extents.z * .55f, 2.8f) * (i == 1 ? -.5f : 1f));
                if (Physics.CheckCapsule(at + Vector3.up * .48f, at + Vector3.up * 1.34f, .26f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                var actor = new GameObject(Cast[i] + " · club patron");
                actor.transform.SetParent(crowd.transform, false);
                actor.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 25f + i * 103f, 0f));
                var model = Instantiate(prefab, actor.transform, false);
                ResortHumanMotion.PrepareVisual(model);
                var dance = actor.AddComponent<BeachConcertActor>();
                dance.Dances = concert.CrowdDances;
                dance.Seed = 729 + 83 * i;
                ResortHumanMotion.EnablePatronDialogue(actor, i, true);
            }
        }
    }
}
