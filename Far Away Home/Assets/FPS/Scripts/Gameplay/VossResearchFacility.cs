using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class VossResearchFacility : MonoBehaviour
    {
        const float HalfWidth = 22.5f;
        const float WallHeight = 5.4f;
        const float WallThickness = .48f;
        readonly List<Object> owned = new();
        readonly Dictionary<Material, Material> convertedMaterials = new();
        ShadowsWorldAssets assets;
        Material ceramic, frame, signal;

        internal static VossResearchFacility Build(Transform site, ShadowsWorldAssets assets)
        {
            var facility = site.gameObject.AddComponent<VossResearchFacility>();
            facility.assets = assets;
            facility.Construct();
            return facility;
        }

        void Construct()
        {
            var door = transform.Find("Pressure door");
            foreach (Transform child in transform)
                if (child != door && child.name is not ("Briefing Anchor" or "Entrance Anchor"))
                    child.gameObject.SetActive(false);
            Physics.SyncTransforms();
            SeatAboveTerrain();
            Physics.SyncTransforms();
            ceramic = assets && assets.Concrete ? assets.Concrete : Finish("Voss ceramic", new Color(.37f, .40f, .41f));
            frame = assets && assets.OxideSteel ? assets.OxideSteel : Finish("Voss gunmetal", new Color(.12f, .16f, .19f));
            signal = Finish("Voss blue wayfinding", new Color(.23f, .75f, .86f), true);

            Box(transform, "Continuous lab deck", new Vector3(0f, -.26f, 0f), new Vector3(45.65f, .52f, 45.65f), ceramic);
            Box(transform, "Insulated roof deck", new Vector3(0f, WallHeight + .24f, 0f),
                new Vector3(45.7f, .48f, 45.7f), frame);
            BuildFoundations();
            BuildShell(door);
            Furnish();
            MarsInvasion.RepairOutpostMaterials(gameObject, convertedMaterials, owned.Add);
            Physics.SyncTransforms();
        }

        void SeatAboveTerrain()
        {
            float highest = transform.position.y;
            const int segments = 30;
            for (int x = 0; x <= segments; x++)
            for (int z = 0; z <= segments; z++)
            {
                float localX = Mathf.Lerp(-HalfWidth - .35f, HalfWidth + .35f, x / (float)segments);
                float localZ = Mathf.Lerp(-HalfWidth - .35f, HalfWidth + .35f, z / (float)segments);
                if (GroundAt(new Vector3(localX, 0f, localZ), out float grade))
                    highest = Mathf.Max(highest, grade);
            }
            transform.position = new Vector3(transform.position.x, highest + .22f, transform.position.z);
        }

        bool GroundAt(Vector3 local, out float grade)
        {
            bool hit = CityStreet.LocalGround(transform, transform.TransformPoint(local), 8f, 19f, out var world);
            grade = world.y;
            return hit;
        }

        void BuildFoundations()
        {
            const int count = 10;
            const float length = 45f / count;
            for (int segment = 0; segment < count; segment++)
            {
                float offset = -HalfWidth + length * (segment + .5f);
                Footing(new Vector3(offset, 0f, -HalfWidth), Vector3.right, Vector3.back);
                Footing(new Vector3(offset, 0f, HalfWidth), Vector3.right, Vector3.forward);
                Footing(new Vector3(-HalfWidth, 0f, offset), Vector3.forward, Vector3.left);
                Footing(new Vector3(HalfWidth, 0f, offset), Vector3.forward, Vector3.right);
            }

            void Footing(Vector3 middle, Vector3 along, Vector3 outside)
            {
                float lowest = transform.position.y - .43f;
                for (int i = -1; i <= 1; i++)
                    if (GroundAt(middle + outside * .62f + along * (i * length * .5f), out float grade))
                        lowest = Mathf.Min(lowest, grade - .12f);
                float depth = transform.position.y - lowest;
                var block = Box(transform, "Grade beam", middle - Vector3.up * (depth * .5f),
                    new Vector3(length + .04f, depth, .85f), ceramic);
                block.localRotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
            }
        }

        void BuildShell(Transform door)
        {
            float entry = door ? door.localPosition.x : -15f;
            Wall("Airlock frontage west", new Vector3(-HalfWidth, 0, -HalfWidth), new Vector3(entry - 1.52f, 0, -HalfWidth));
            Wall("Airlock frontage east", new Vector3(entry + 1.52f, 0, -HalfWidth), new Vector3(HalfWidth, 0, -HalfWidth));
            Wall("West research wall", new Vector3(-HalfWidth, 0, -HalfWidth), new Vector3(-HalfWidth, 0, HalfWidth));
            Wall("East service wall", new Vector3(HalfWidth, 0, -HalfWidth), new Vector3(HalfWidth, 0, HalfWidth));
            Wall("North research wall", new Vector3(-HalfWidth, 0, HalfWidth), new Vector3(HalfWidth, 0, HalfWidth));
            Box(transform, "Pressure-door lintel", new Vector3(entry, 4.44f, -HalfWidth), new Vector3(3.12f, 1.92f, .58f), frame);
            if (door)
            {
                FinishDoor(door);
                BuildRamp(door.localPosition);
                Sign(transform, "VOSS  /  RESEARCH", new Vector3(entry, 4.28f, -23.02f), Quaternion.identity, .48f);
            }
            foreach (float z in new[] { -16f, -4f, 8f, 19f })
            {
                Box(transform, "Ceiling service truss", new Vector3(0f, 5.19f, z), new Vector3(44.6f, .36f, .53f), frame);
                LightBay(new Vector3(0f, 4.95f, z));
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(transform, "Load-bearing rib", new Vector3(side * 22.08f, 2.64f, z),
                        new Vector3(.69f, 5.28f, .86f), frame);
                    LightBay(new Vector3(side * 13f, 4.95f, z));
                }
            }
        }

        void Wall(string title, Vector3 start, Vector3 end)
        {
            Vector3 direction = (end - start).normalized;
            Quaternion facing = Quaternion.LookRotation(Vector3.Cross(direction, Vector3.up));
            float distance = Vector3.Distance(start, end);
            int sections = Mathf.CeilToInt(distance / 4.5f);
            float width = distance / sections;
            for (int i = 0; i < sections; i++)
            {
                Vector3 center = start + direction * (width * (i + .5f)) + Vector3.up * (WallHeight * .5f);
                var panel = Box(transform, title, center, new Vector3(width + .025f, WallHeight, WallThickness),
                    frame, visible: !(assets && assets.VossWallPanel));
                panel.localRotation = facing;
                if (assets && assets.VossWallPanel)
                    Model(transform, assets.VossWallPanel, "Textured bulkhead panel", center,
                        new Vector3(width + .025f, WallHeight, WallThickness + .06f), facing, solid: false,
                        modelRotation: Quaternion.Euler(0f, 90f, 0f));
                var join = Box(transform, "Bulkhead joint trim", center - direction * (width * .5f),
                    new Vector3(.085f, WallHeight, WallThickness + .14f), frame, solid: false);
                join.localRotation = facing;
            }
        }

        void FinishDoor(Transform door)
        {
            MarsInvasion.ConfigureVossPressureDoor(door);
            foreach (string name in new[] { "Left pressure leaf", "Right pressure leaf" })
            {
                var leaf = door.Find(name);
                if (!leaf || !assets || !assets.VossDoorPanel) continue;
                foreach (var renderer in leaf.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
                Vector3 scale = leaf.localScale;
                Model(leaf, assets.VossDoorPanel, "Pressure-rated industrial door panel", Vector3.zero,
                    new Vector3(1.48f / scale.x, 3f / scale.y, .235f / scale.z), Quaternion.identity, solid: false);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Box(door, "Door status lighting", new Vector3(side * 1.6f, 1.94f, -.22f),
                    new Vector3(.04f, .71f, .045f), signal, solid: false);
                Box(door, "Door keypad", new Vector3(side * 1.78f, 1.24f, -.30f),
                    new Vector3(.16f, .27f, .10f), frame);
            }
        }

        // The arriving controller, landing craft and escorts may already be at the door.
        // Sample the landscape itself so their roofs cannot become the bottom landing.
        bool ApproachGrade(Vector3 probe, out float grade)
        {
            var top = transform.TransformPoint(probe) + Vector3.up*10;
            foreach (var hit in Physics.RaycastAll(top,Vector3.down,40,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if (hit.collider is TerrainCollider || hit.collider.name=="Mars Hills and Mountain Ring")
                {
                    grade=hit.point.y;
                    return true;
                }
            return GroundAt(probe,out grade);
        }

        void BuildRamp(Vector3 door)
        {
            Vector3 upper = door + Vector3.back * .10f;
            upper.y = .015f;
            Vector3 lower = upper;
            for (float run = 3f; run <= 24f; run += 1.5f)
            {
                var probe = upper + Vector3.back * run;
                if (!ApproachGrade(probe, out float grade)) continue;
                lower = new Vector3(probe.x, grade - transform.position.y - .045f, probe.z);
                if ((upper.y - lower.y) / run <= .28f) break;
            }
            if (lower == upper) return;
            Vector3 middle = (upper + lower) * .5f;
            Quaternion pitch = Quaternion.LookRotation(upper - lower);
            float length = Vector3.Distance(upper, lower);
            var ramp = Box(transform, "Airlock access ramp", middle - pitch * Vector3.up * .16f,
                new Vector3(3.10f, .32f, length + .04f), ceramic);
            ramp.localRotation = pitch;
            // Continuous ramp collider keeps traversal smooth under the individual treads.
            int steps = Mathf.CeilToInt((upper.y-lower.y)/.14f);
            for (int i=0;i<steps;i++)
            {
                float run=(upper.z-lower.z)/steps;
                var tread=Vector3.Lerp(lower,upper,(i+.5f)/steps);
                var plate=Box(transform,"Airlock stair tread",tread-Vector3.up*.03f,new Vector3(2.94f,.13f,run),frame);
                plate.GetComponent<Collider>().enabled=false;
                if (i%3==0)
                {
                    var strip=Box(transform,"Stair guide",tread+new Vector3(0,.041f,-run*.43f),
                        new Vector3(2.82f,.014f,.04f),signal);
                    strip.GetComponent<Collider>().enabled=false;
                }
            }
            int spans=Mathf.Max(5,Mathf.CeilToInt(length/2.5f));
            for (int i = 1; i < spans; i++)
            {
                Vector3 top = Vector3.Lerp(lower, upper, (float)i/spans) - Vector3.up * .20f;
                if (!ApproachGrade(top, out float grade)) continue;
                float depth = transform.position.y + top.y - grade + .12f;
                if (depth > .22f)
                    Box(transform, "Concrete ramp support", top - Vector3.up * depth * .5f,
                        new Vector3(2.94f, depth, .82f), ceramic);
                foreach (float side in new[] { -1f, 1f })
                    Box(transform, "Ramp rail post", top + new Vector3(side * 1.47f, .71f, 0f),
                        new Vector3(.11f, 1.07f, .12f), frame);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                var rail = Box(transform, "Ramp edge guard", middle + new Vector3(side * 1.47f, 1f, 0f),
                    new Vector3(.10f, .10f, length * .97f), frame);
                rail.localRotation = pitch;
            }
        }

        void Furnish()
        {
            Wall("Quarters privacy partition", new Vector3(9f, 0f, 8f), new Vector3(9f, 0f, HalfWidth));
            Wall("Quarters hallway west panel", new Vector3(9f, 0f, 8f), new Vector3(12.9f, 0f, 8f));
            Wall("Quarters hallway east panel", new Vector3(16.1f, 0f, 8f), new Vector3(HalfWidth, 0f, 8f));
            var sourceDoor = transform.Find("Pressure door");
            if (sourceDoor)
            {
                var cabinDoor = Instantiate(sourceDoor.gameObject, transform).transform;
                cabinDoor.name = "Voss quarters door";
                cabinDoor.localPosition = new Vector3(14.5f, 0f, 8f);
                var slider = cabinDoor.GetComponent<FAHModularSlidingDoor>();
                slider.triggerDistance = 2.4f;
                Box(transform, "Quarters door lintel", new Vector3(14.5f, 4.44f, 8f),
                    new Vector3(3.23f, 1.92f, .58f), frame);
            }
            Sign(transform, "DR. VOSS  /  PRIVATE QUARTERS", new Vector3(14.5f, 4.22f, 7.68f), Quaternion.identity, .36f);
            HangingSign("RESEARCH LAB", new Vector3(-14f, 3.9f, -2f));
            HangingSign("GALLEY", new Vector3(16f, 3.9f, -18f));
            if (!assets) return;

            Workstation(new Vector3(-14.6f, 0f, -.7f));
            Workstation(new Vector3(-19.1f, 0f, 3.7f));
            Workstation(new Vector3(-10.2f, 0f, 3.7f));
            Furniture(assets.VossBed, "Voss's bed", new Vector3(18.9f, 0f, 19f), new Vector3(2.35f, 1.03f, 1.20f));
            Furniture(assets.VossLocker, "Personal locker", new Vector3(10.2f, 0f, 18f), new Vector3(.66f, 1.95f, 1.19f));
            Furniture(assets.VossSink, "Galley sink", new Vector3(20.8f, 0f, -7.8f), new Vector3(.76f, 1.04f, 1.45f));
            Furniture(assets.VossStove, "Galley range", new Vector3(20.8f, 0f, -9.08f), new Vector3(.76f, 1.04f, 1.10f));
            Furniture(assets.VossFridge, "Galley refrigerator", new Vector3(20.8f, 0f, -10.37f), new Vector3(.82f, 1.90f, 1.13f));
            Furniture(assets.VossDiningTable, "Galley table", new Vector3(16.9f, 0f, -8.7f), new Vector3(1.70f, .79f, 1.70f));
            Furniture(assets.VossChair, "Galley seat", new Vector3(15.65f, 0f, -8.7f), new Vector3(.64f, 1f, .63f));
            Furniture(assets.VossChair, "Galley seat", new Vector3(18.15f, 0f, -8.7f), new Vector3(.64f, 1f, .63f), 180f);

            void Workstation(Vector3 floor)
            {
                Furniture(assets.VossDesk, "Research workbench", floor, new Vector3(.85f, .81f, 2.60f), 90f);
                Furniture(assets.VossScreen, "Analysis display", floor + new Vector3(-.57f, .81f, .15f),
                    new Vector3(.24f, .49f, .76f), 270f, solid: false);
                Furniture(assets.VossScreen, "Records display", floor + new Vector3(.49f, .81f, .15f),
                    new Vector3(.24f, .49f, .76f), 270f, solid: false);
                Furniture(assets.VossChair, "Research chair", floor + Vector3.back * 1.03f,
                    new Vector3(.66f, .97f, .63f), -90f);
                Box(transform, "Workbench keyboard", floor + new Vector3(0f, .828f, -.23f),
                    new Vector3(.53f, .035f, .17f), frame, solid: false);
            }
        }

        void Furniture(GameObject prefab, string title, Vector3 floor, Vector3 size, float yaw = 0f, bool solid = true) =>
            Model(transform, prefab, title, floor + Vector3.up * size.y * .5f, size,
                Quaternion.Euler(0f, yaw, 0f), solid);

        static void Model(Transform parent, GameObject prefab, string title, Vector3 center,
            Vector3 size, Quaternion facing, bool solid, Quaternion? modelRotation = null)
        {
            if (!prefab) return;
            var mount = new GameObject(title).transform;
            mount.SetParent(parent, false);
            mount.localPosition = center;
            var wrapper = new GameObject("Fitted mesh").transform;
            wrapper.SetParent(mount, false);
            var visual = Instantiate(prefab, wrapper, false);
            if (modelRotation.HasValue) visual.transform.localRotation = modelRotation.Value;
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            if (!MarsInvasion.TryGetModelBounds(wrapper, out var bounds))
            {
                Destroy(mount.gameObject);
                return;
            }
            Vector3 scale = new(size.x / Mathf.Max(.025f, bounds.size.x),
                size.y / Mathf.Max(.025f, bounds.size.y), size.z / Mathf.Max(.025f, bounds.size.z));
            visual.transform.localPosition -= bounds.center;
            wrapper.localScale = scale;
            mount.localRotation = facing;
            if (solid) mount.gameObject.AddComponent<BoxCollider>().size = size;
        }

        void LightBay(Vector3 at)
        {
            Box(transform, "Recessed lab luminaire", at + Vector3.up * .12f,
                new Vector3(4.6f, .08f, .22f), signal, solid: false);
            var lamp = new GameObject("Interior lighting").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.color = new Color(.79f, .91f, 1f);
            lamp.range = 13f;
            lamp.intensity = 4f;
        }

        void HangingSign(string title, Vector3 at)
        {
            Box(transform, "Wayfinding sign backing", at, new Vector3(3.35f, .52f, .12f), frame, solid: false);
            foreach (float side in new[] { -1f, 1f })
                Box(transform, "Wayfinding sign bracket", at + new Vector3(side * 1.28f, .80f, 0f),
                    new Vector3(.045f, 1.45f, .06f), frame, solid: false);
            Sign(transform, title, at + Vector3.back * .067f, Quaternion.identity, .38f);
        }

        static void Sign(Transform parent, string title, Vector3 local, Quaternion rotation, float size)
        {
            var sign = new GameObject(title).AddComponent<TextMeshPro>();
            sign.transform.SetParent(parent, false);
            sign.transform.SetLocalPositionAndRotation(local, rotation);
            sign.text = title;
            sign.alignment = TextAlignmentOptions.Center;
            sign.fontSize = size * 5f;
            sign.color = new Color(.77f, .95f, 1f);
            sign.rectTransform.sizeDelta = new Vector2(16f, 2f);
        }

        static Transform Box(Transform parent, string title, Vector3 at, Vector3 size, Material finish,
            bool solid = true, bool visible = true)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = title;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = at;
            part.transform.localScale = size;
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = finish;
            renderer.enabled = visible;
            part.GetComponent<Collider>().enabled = solid;
            return part.transform;
        }

        Material Finish(string title, Color color, bool emissive = false)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = title, color = color };
            material.SetFloat("_Smoothness", .32f);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * .8f);
            }
            owned.Add(material);
            return material;
        }

        internal static void FitUniform(Transform actor,List<Object> owned)
        {
            foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.name.Contains("casualsuit", System.StringComparison.OrdinalIgnoreCase) || !renderer.sharedMaterial)
                    continue;
                var ivory = UniformMaterial(owned,renderer.sharedMaterial, "Voss research jacket", new Color(.91f, .90f, .80f));
                var navy = UniformMaterial(owned,renderer.sharedMaterial, "Voss field trousers", new Color(.055f, .12f, .17f));
                var mesh = renderer.sharedMesh;
                if (!mesh || !mesh.isReadable || mesh.subMeshCount != 1)
                {
                    renderer.sharedMaterial = ivory;
                    continue;
                }
                var fitted = Instantiate(mesh);
                fitted.name = "Voss two-tone research uniform";
                owned.Add(fitted);
                var vertices = fitted.vertices;
                var triangles = fitted.GetTriangles(0);
                var upper = new List<int>();
                var lower = new List<int>();
                float waist = Mathf.Lerp(fitted.bounds.min.y, fitted.bounds.max.y, .46f);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float height = (vertices[triangles[i]].y + vertices[triangles[i + 1]].y + vertices[triangles[i + 2]].y) / 3f;
                    var target = height >= waist ? upper : lower;
                    target.Add(triangles[i]);
                    target.Add(triangles[i + 1]);
                    target.Add(triangles[i + 2]);
                }
                fitted.subMeshCount = 2;
                fitted.SetTriangles(upper, 0, false);
                fitted.SetTriangles(lower, 1, false);
                renderer.sharedMesh = fitted;
                renderer.sharedMaterials = new[] { ivory, navy };
            }
        }

        internal void DressVoss(Transform actor)
        {
            FitUniform(actor,owned);
            var animator = actor.GetComponentInChildren<Animator>();
            if (!animator || !animator.isHuman) return;
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) return;
            float badgeHeight = actor.InverseTransformPoint(chest.position).y + .06f;
            var badge = Box(actor, "Voss research credentials", new Vector3(.095f, badgeHeight, .146f),
                new Vector3(.078f, .103f, .012f), frame, solid: false);
            Box(actor, "Research badge blue stripe", new Vector3(.095f, badgeHeight + .026f, .154f),
                new Vector3(.066f, .019f, .006f), signal, solid: false).SetParent(badge, true);
            badge.SetParent(chest, true);
        }

        static Material UniformMaterial(List<Object> owned, Material source, string title, Color color)
        {
            var material = new Material(source) { name = title };
            foreach (string property in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                if (material.HasProperty(property)) material.SetTexture(property, null);
            foreach (string property in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                if (material.HasProperty(property)) material.SetColor(property, color);
            owned.Add(material);
            return material;
        }

        void OnDestroy()
        {
            foreach (var asset in owned)
                if (asset) Destroy(asset);
        }
    }
}
