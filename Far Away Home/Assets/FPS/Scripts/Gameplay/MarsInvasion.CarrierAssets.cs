using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const string ImportedCarrierAssets = "WorldAdditions/InvasionCarrier/";
        Material importedHull, importedHullDetail;

        Transform MakeCarrierHull(Transform parent, float length) =>
            BuildCarrierHull(parent, length, GetCarrierSurface);

        Material GetCarrierSurface(Shader shader, string surface)
        {
            if (surface == "Detail")
            {
                if (!importedHullDetail) importedHullDetail = CarrierMetal(shader, surface);
                return importedHullDetail;
            }
            if (!importedHull) importedHull = CarrierMetal(shader, surface);
            return importedHull;
        }

        internal static Transform BuildCarrierHull(Transform parent, float length,
            System.Func<Shader, string, Material> getSurface)
        {
            var source = Resources.Load<GameObject>(ImportedCarrierAssets + "Spaceship4");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!source || !shader)
            {
                var legacy = Resources.Load<GameObject>("WorldAdditions/invasion-orbital-carrier");
                if (!legacy) return null;
                var fallback = Instantiate(legacy, parent, false).transform;
                if (TryGetModelBounds(fallback, out var bounds) && bounds.size.z > .01f)
                    fallback.localScale *= length / bounds.size.z;
                return fallback;
            }

            var root = new GameObject("Spaceship 4 · Earth carrier").transform;
            root.SetParent(parent, false);
            var shell = Instantiate(source, root, false).transform;
            OrientImportedModel(shell, "CarrierStern", "CarrierBow");
            if (TryGetModelBounds(root, out var shellBounds) && shellBounds.size.z > .01f)
                root.localScale = Vector3.one * (length / shellBounds.size.z);
            var hull = getSurface(shader, "Hull");
            var detail = getSurface(shader, "Detail");
            foreach (var renderer in shell.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = materials[i] && materials[i].name.ToLowerInvariant().Contains("misc")
                        ? detail : hull;
                renderer.sharedMaterials = materials;
            }
            return root;
        }

        Material CarrierMetal(Shader shader, string surface)
        {
            var material = CreateCarrierMetal(shader, surface);
            carrierSurfaces.Add(material);
            return material;
        }

        internal static Material CreateCarrierMetal(Shader shader, string surface)
        {
            var material = new Material(shader) { name = "Spaceship 4 " + surface, color = Color.white };
            material.SetTexture("_BaseMap", Resources.Load<Texture2D>(ImportedCarrierAssets + surface + "Base"));
            var normal = Resources.Load<Texture2D>(ImportedCarrierAssets + surface + "Normal");
            if (normal)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            var metal = Resources.Load<Texture2D>(ImportedCarrierAssets + surface + "MetalSmooth");
            if (metal)
            {
                material.SetTexture("_MetallicGlossMap", metal);
                material.SetFloat("_Metallic", 1f);
                material.SetFloat("_Smoothness", .78f);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            var emissive = Resources.Load<Texture2D>(ImportedCarrierAssets + surface + "Emission");
            if (emissive)
            {
                material.SetTexture("_EmissionMap", emissive);
                material.SetColor("_EmissionColor", Color.white * 1.25f);
                material.EnableKeyword("_EMISSION");
            }
            return material;
        }

        bool BuildImportedCorridor(Material deck, Material panels, Material lamp)
        {
            var prefab = Resources.Load<GameObject>(ImportedCarrierAssets + "CarrierCorridor");
            if (!prefab) return false;
            var visual = Instantiate(prefab, carrierDeck, false).transform;
            visual.name = "Sci-Fi Spaceship Corridor Interior";
            OrientImportedModel(visual, "CorridorEntry", "CorridorReactorEnd");
            // The authored main treads are 8.4 cm below the exported datum.
            visual.localPosition = new Vector3(0f, .084f, 57f);
            var recess = CarrierPaint("Corridor recessed trim", new Color(.081f, .11f, .15f));
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = (materials[i] ? materials[i].name : "") switch
                    {
                        "CorridorDeck" => deck,
                        "CorridorLight" => lamp,
                        "CorridorRecess" => recess,
                        _ => panels
                    };
                renderer.sharedMaterials = materials;
                // Collision is handled by the existing simple deck and wall boxes.
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return true;
        }

        static void OrientImportedModel(Transform visual, string back, string front)
        {
            var markers = visual.GetComponentsInChildren<Transform>(true);
            var start = System.Array.Find(markers, part => part.name == back);
            var end = System.Array.Find(markers, part => part.name == front);
            if (!start || !end) return;
            var forward = visual.parent.InverseTransformDirection(end.position - start.position);
            forward.y = 0f;
            if (forward.sqrMagnitude > .001f)
                visual.localRotation = Quaternion.FromToRotation(forward, Vector3.forward) * visual.localRotation;
        }

        internal static bool TryGetModelBounds(Transform root, out Bounds bounds)
        {
            bool found = false;
            bounds = default;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = renderer.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mesh.center + Vector3.Scale(mesh.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    corner = root.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                    if (found) bounds.Encapsulate(corner);
                    else bounds = new Bounds(corner, Vector3.zero);
                    found = true;
                }
            }
            return found;
        }
    }
}
