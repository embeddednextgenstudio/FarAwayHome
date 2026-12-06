using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        static readonly HashSet<string> EarthSurfaceRoots = new()
        {
            "FAH Mars Planetary Surroundings", "Glass Meridian Integration", "Glass Meridian City",
            "Outer boroughs", "Lake Helix Recreation", "Meridional Ridge Tunnel", "Martian tunnel ground infill",
            "FAH Mars Environmental Details", "Distant continuous Martian landscape", "Mars aerial regolith infill",
            "Spaceport 2", "Meridian Communal Baths", "FAH_ReadyMade_PlayerHome", "Glass Meridian Player Home"
        };

        Material earthSky;
        static readonly int EarthBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color[] EarthBuildingColors =
        {
            new(.71f, .77f, .79f), new(.40f, .62f, .70f),
            new(.47f, .65f, .58f), new(.80f, .71f, .57f),
            new(.67f, .48f, .39f)
        };
        CameraClearFlags landingOrbitClear;

        IEnumerator<object> BuildEarthSurface()
        {
            var pad = GameObject.Find("Spaceport 2");
            // Surveyed center and top of the original Mars pad also work with the authored name unavailable.
            Vector3 sourcePad = new(1341.2f, 16.5f, -326.55f);
            Vector2 deckSize = new(100f, 100f);
            if (pad && pad.TryGetComponent<Renderer>(out var padRenderer))
            {
                var bounds = padRenderer.bounds;
                sourcePad = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                deckSize = new Vector2(bounds.size.x, bounds.size.z);
            }
            Vector3 offset = LunarTouchdown - Vector3.up * 2.8f - sourcePad;
            var terrain = new GameObject("Earth · Mars environment copy").transform;
            terrain.SetParent(lunarRoot.transform, false);

            // Snapshot only the render and collision components. The same geometry can be shared
            // while Mars actors, quests, triggers and save IDs retain a single owner.
            var renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var colliders = FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var propertyBlock = new MaterialPropertyBlock();
            int copied = 0, scanned = 0;
            foreach (var renderer in renderers)
            {
                if (++scanned % 1024 == 0) yield return null;
                if (!renderer || !renderer.enabled || renderer.forceRenderingOff ||
                    !IsEarthSurfaceSource(renderer.transform) ||
                    (!renderer.gameObject.activeInHierarchy && !(freeDust && renderer.transform.IsChildOf(freeDust.transform))) ||
                    !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;

                var duplicate = CopyEarthTransform(renderer.transform, terrain, offset, OrbitalLayer);
                duplicate.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var visual = duplicate.AddComponent<MeshRenderer>();
                visual.sharedMaterials = renderer.sharedMaterials;
                visual.shadowCastingMode = renderer.shadowCastingMode;
                visual.receiveShadows = renderer.receiveShadows;
                visual.renderingLayerMask = renderer.renderingLayerMask;
                renderer.GetPropertyBlock(propertyBlock);
                if (!propertyBlock.isEmpty) visual.SetPropertyBlock(propertyBlock);
                var materials = visual.sharedMaterials;
                int materialCount = materials.Length;
                bool buildingSurface = IsEarthBuildingSurface(renderer.transform);
                for (int material = 0; material < materialCount; material++)
                {
                    renderer.GetPropertyBlock(propertyBlock, material);
                    var originalMaterial = materials[material];
                    if (buildingSurface && CanTintEarthBuilding(originalMaterial))
                    {
                        Color original = propertyBlock.HasColor(EarthBaseColor)
                            ? propertyBlock.GetColor(EarthBaseColor) : originalMaterial.GetColor(EarthBaseColor);
                        int zone = Mathf.FloorToInt(renderer.transform.position.x / 72f) * 31 +
                            Mathf.FloorToInt(renderer.transform.position.z / 72f) * 7;
                        var tint = Color.Lerp(original, EarthBuildingColors[(int)((uint)zone % (uint)EarthBuildingColors.Length)], .76f);
                        tint.a = original.a;
                        propertyBlock.SetColor(EarthBaseColor, tint);
                    }
                    if (!propertyBlock.isEmpty) visual.SetPropertyBlock(propertyBlock, material);
                }
                if (++copied % 128 == 0) yield return null;
            }

            foreach (var collider in colliders)
            {
                if (++scanned % 1024 == 0) yield return null;
                if (!collider || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy ||
                    collider.attachedRigidbody || (pad && collider.transform.IsChildOf(pad.transform)) ||
                    !IsEarthSurfaceSource(collider.transform)) continue;
                if (collider is BoxCollider box)
                {
                    var duplicate = CopyEarthTransform(box.transform, terrain, offset, 0).AddComponent<BoxCollider>();
                    duplicate.center = box.center;
                    duplicate.size = box.size;
                }
                else if (collider is MeshCollider mesh && mesh.sharedMesh)
                {
                    var duplicate = CopyEarthTransform(mesh.transform, terrain, offset, 0).AddComponent<MeshCollider>();
                    duplicate.convex = mesh.convex;
                    duplicate.sharedMesh = mesh.sharedMesh;
                }
            }

            // Register a walkable deck even when the source pad's collision is absent or authored as a trigger.
            var runwayFloor = new GameObject("Earth landing deck");
            runwayFloor.transform.SetParent(terrain, false);
            runwayFloor.transform.position = LunarTouchdown - Vector3.up * 3.3f;
            earthLandingDeck = runwayFloor.AddComponent<BoxCollider>();
            earthLandingDeck.size = new Vector3(Mathf.Max(6f, deckSize.x), 1f, Mathf.Max(6f, deckSize.y));

            var shader = Resources.Load<Shader>("FAHEarthDaylight");
            if (shader && shader.isSupported)
            {
                earthSky = new Material(shader) { name = "Earth · Daylight and clouds" };
                var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dome.name = "Earth daylight sky";
                dome.layer = OrbitalLayer;
                dome.transform.SetParent(terrain, false);
                dome.transform.localScale = Vector3.one * 6400f;
                var collider = dome.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                var renderer = dome.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = earthSky;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            LunarLight("Earth daylight", new Vector3(43f, -37f, 0f), new Color(1f, .97f, .88f), 1.8f);
            LunarLight("Earth sky fill", new Vector3(28f, 143f, 0f), new Color(.55f, .68f, .91f), .55f);
        }

        static bool IsEarthBuildingSurface(Transform source)
        {
            string label = source.name;
            bool structural = Contains(label, "facade") || Contains(label, "roof") ||
                Contains(label, "wall") || Contains(label, "terrace") || Contains(label, "fins") ||
                Contains(label, "podium") || Contains(label, "housing") || Contains(label, "parapet");
            if (!structural) return false;
            for (var current = source.parent; current; current = current.parent)
                if (current.name is "Glass Meridian City" or "Outer boroughs" or "Glass Meridian Player Home")
                    return true;
            return false;
        }

        static bool CanTintEarthBuilding(Material material) =>
            material && material.HasProperty(EarthBaseColor) && material.renderQueue < 3000 &&
            !Contains(material.name, "glass") && !Contains(material.name, "window") &&
            !Contains(material.name, "emiss") && !Contains(material.name, "neon");

        static bool Contains(string value, string fragment) =>
            value.IndexOf(fragment, System.StringComparison.OrdinalIgnoreCase) >= 0;

        bool IsEarthSurfaceSource(Transform source)
        {
            if (source.gameObject.scene != gameObject.scene || source.GetComponentInParent<Rigidbody>()) return false;
            for (var current = source; current; current = current.parent)
                if (EarthSurfaceRoots.Contains(current.name)) return true;
            return false;
        }

        static GameObject CopyEarthTransform(Transform source, Transform parent, Vector3 offset, int layer)
        {
            var copy = new GameObject(source.name);
            copy.layer = layer;
            copy.transform.SetParent(parent, false);
            copy.transform.SetPositionAndRotation(source.position + offset, source.rotation);
            copy.transform.localScale = source.lossyScale;
            return copy;
        }

        static void ApplyEarthSky(Camera view)
        {
            if (!view) return;
            view.backgroundColor = new Color(.37f, .58f, .80f);
            view.clearFlags = CameraClearFlags.SolidColor;
        }
    }
}
