using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.FPS.Gameplay;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class CarrierPrivateSuite : MonoBehaviour
    {
        readonly List<Material> materials = new();
        sealed class AquariumFish
        {
            internal Transform Body;
            internal Quaternion Upright;
            internal Mesh Mesh;
            internal Vector3[] Rest, Animated;
            internal float TailSign;

            internal void Swim(Vector3 position, Vector3 heading, float beat)
            {
                Body.SetLocalPositionAndRotation(position, Quaternion.LookRotation(heading, Vector3.up) *
                    Quaternion.Euler(1.7f * Mathf.Sin(beat * 2f), 5f * Mathf.Sin(beat), -7f + 4f * Mathf.Sin(beat)) * Upright);
                if (!Mesh) return;
                var bounds = Mesh.bounds;
                float length = bounds.size.y;
                float center = bounds.center.y;
                for (int i = 0; i < Rest.Length; i++)
                {
                    Vector3 vertex = Rest[i];
                    float aft = Mathf.Clamp01(.5f + TailSign * (vertex.y - center) / length);
                    float bend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.36f, 1f, aft));
                    vertex.x += length * .18f * bend * Mathf.Sin(beat - 2.4f * aft);
                    Animated[i] = vertex;
                }
                Mesh.SetVertices(Animated, 0, Animated.Length, MeshUpdateFlags.DontRecalculateBounds);
                Mesh.RecalculateNormals();
            }
        }

        readonly List<AquariumFish> fish = new();
        internal Transform MaximeBerth { get; private set; }
        internal static CarrierPrivateSuite Active { get; private set; }
        internal BoxCollider Mattress { get; private set; }
        internal CarrierSuiteShower Shower { get; private set; }
        internal BoxCollider Room { get; private set; }
        internal Transform GuestMark { get; private set; }
        internal CarrierSuiteAccess Access { get; private set; }

        internal static CarrierPrivateSuite Install(Transform ship, PlayerCharacterController traveler, bool applySaved = true, bool hideHull = true)
        {
            var crew = ship.Find("Crew Beds");
            if (!crew || !crew.Find("Outboard hull")) return null;
            var suite = new GameObject("Captain’s quarters").AddComponent<CarrierPrivateSuite>();
            suite.transform.SetParent(crew, false);
            suite.traveler = traveler;
            suite.briefingConversation = suite.gameObject.AddComponent<CarrierSuiteConversation>();
            suite.briefingConversation.Install(suite, traveler);
            suite.Build(traveler);
            if (traveler) Active = suite;
            if (hideHull) crew.Find("Outboard hull").gameObject.SetActive(false);
            if (applySaved) CarrierSuiteLayout.ApplySaved(suite.transform);
            return suite;
        }

        void Build(PlayerCharacterController traveler)
        {
            var bulkhead = Paint("Brushed blue-gray bulkhead", new Color(.22f, .29f, .35f), .59f, .45f);
            var trim = Paint("Graphite anodized trim", new Color(.06f, .09f, .12f), .56f, .52f);
            var deck = Paint("Graphite resilient deck", new Color(.11f, .15f, .18f), .34f);
            var ceramic = Paint("Satin bathroom ceramic", new Color(.53f, .64f, .72f), .42f);
            var cloth = Paint("Bedding", new Color(.77f, .82f, .85f), .12f);
            var duvet = Paint("Slate blue duvet", new Color(.19f, .28f, .41f), .18f);
            var amber = Paint("Warm cabin lighting", new Color(1f, .64f, .32f), .25f, glow: 2f);
            var ice = Paint("Ice blue task lighting", new Color(.40f, .77f, 1f), .25f, glow: 2.8f);

            Box("Private suite deck", new(-10.65f, -.10f, 0), new(12.1f, .23f, 10.8f), deck);
            Box("Private suite ceiling", new(-10.65f, 4.23f, 0), new(12.1f, .23f, 10.8f), trim);
            foreach (int side in new[] { -1, 1 })
            {
                Box("Outboard access bulkhead", new(-4.9f, 2.1f, side * 3.9f), new(.32f, 4.25f, 3.82f), bulkhead);
                Box("Suite side wall", new(-10.7f, 2.1f, side * 5.3f), new(12.3f, 4.25f, .25f), bulkhead);
                Box("Doorway luminous jamb", new(-4.71f, 1.5f, side * 1.96f), new(.06f, 3f, .055f), amber, false);
                Box("Perimeter light", new(-10.7f, 3.6f, side * 5.15f), new(11.62f, .025f, .04f), amber, false);
            }
            Box("Threshold", new(-4.78f, -.065f, 0), new(.68f, .16f, 3.9f), deck);
            Box("Doorway lintel", new(-4.9f, 3.63f, 0), new(.32f, 1.2f, 4f), bulkhead);
            Box("Suite back bulkhead", new(-16.58f, 2.1f, 0), new(.23f, 4.25f, 10.8f), bulkhead);
            Plaque("CAPTAIN’S QUARTERS", new(-4.715f, 3.33f, 0), -90f);
            var left = BuildDoorLeaf(-1, bulkhead, trim, ice);
            var right = BuildDoorLeaf(1, bulkhead, trim, ice);
            var scanner = Paint("Retinal scanner indicator", new Color(1f, .29f, .16f), .56f, glow: 2f);
            foreach (int side in new[] { -1, 1 })
                Box("Retinal scanner terminal", new(-4.90f + side * .24f, 1.49f, 2.07f),
                    new(.11f, .40f, .28f), trim, false);
            var lens = Box("Retinal scanner lens", new(-4.90f, 1.51f, 2.07f),
                new(.64f, .07f, .11f), scanner, false);
            Access = gameObject.AddComponent<CarrierSuiteAccess>();
            Access.Install(traveler, left, right, lens.transform, scanner);

            Box("King bed platform", new(-11.15f, .24f, -3.72f), new(2.68f, .46f, 2.58f), trim);
            Mattress = Box("King mattress", new(-11.15f, .51f, -3.72f), new(2.54f, .19f, 2.44f), cloth).GetComponent<BoxCollider>();
            Room = gameObject.AddComponent<BoxCollider>();
            Room.isTrigger = true;
            Room.center = new Vector3(-10.8f, 1.9f, 0f);
            Room.size = new Vector3(11.8f, 4.8f, 10.8f);
            GuestMark = new GameObject("Suite activity mark").transform;
            GuestMark.SetParent(transform, false);
            GuestMark.localPosition = new Vector3(-9.45f, .04f, .35f);
            GuestMark.localRotation = Quaternion.Euler(0, 90, 0);
            Box("Upholstered headboard", new(-11.15f, .94f, -5.02f), new(3.2f, 1.47f, .21f), duvet);
            Box("Duvet", new(-11.15f, .62f, -3.50f), new(2.55f, .08f, 1.77f), duvet, false);
            foreach (int side in new[] { -1, 1 })
            {
                Box("Pillow", new(-11.15f + side * .63f, .68f, -4.59f), new(.94f, .14f, .47f), cloth, false);
                Box("Bedside cabinet", new(-11.15f + side * 1.98f, .32f, -4.55f), new(.76f, .62f, .80f), trim);
                Box("Bedside reading lamp", new(-11.15f + side * 1.98f, 1.52f, -5.1f), new(.55f, .10f, .085f), amber, false);
            }
            MaximeBerth = new GameObject("Maxime’s side of the king bed").transform;
            MaximeBerth.SetParent(transform, false);
            MaximeBerth.localPosition = new Vector3(-11.8f, .61f, -3.78f);
            var intercom = Box("Private suite intercom", new(-8.66f, .84f, -4.54f), new(.21f, .13f, .24f), trim, false);
            intercomPoint = intercom.transform;
            Box("Private suite intercom light", new(-8.66f, .913f, -4.54f), new(.08f, .017f, .11f), ice, false);
            Box("Lounge seat base", new(-7.3f, .25f, 4.45f), new(2.66f, .44f, 1.05f), trim);
            Box("Lounge seat cushion", new(-7.3f, .49f, 4.45f), new(2.58f, .17f, 1f), duvet);
            Box("Lounge backrest", new(-7.3f, .89f, 4.92f), new(2.64f, .82f, .21f), duvet);
            LightAt("Warm bedroom fill", new(-10.2f, 3.45f, -2.01f), new Color(1f, .77f, .56f), 5f, 12f);

            BuildAquarium(trim, ice);
            BuildBathroom(bulkhead, trim, ceramic, ice);
            var toilet = transform.parent.parent.Find("Hygiene/Vacuum toilet");
            if (toilet)
            {
                var fixture = Instantiate(toilet.gameObject, transform, false);
                fixture.name = "En suite vacuum toilet";
                // Aft corner beside the bathroom partition, with the bowl facing the room.
                fixture.transform.SetLocalPositionAndRotation(new(-15.93f, .04f, 2.00f), Quaternion.identity);
            }
        }

        Transform BuildDoorLeaf(int side, Material metal, Material trim, Material light)
        {
            var leaf = Box("Biometric sliding door leaf", new(-4.9f, 1.50f, side * 1.02f),
                new(.24f, 3.02f, 2.04f), metal);
            foreach (int face in new[] { -1, 1 })
            {
                var inlay = Box("Door leaf recessed panel", Vector3.zero, Vector3.one, trim, false);
                inlay.transform.SetParent(leaf.transform, false);
                inlay.transform.localPosition = new Vector3(face * .51f, 0, 0);
                inlay.transform.localScale = new Vector3(.14f, .68f, .79f);
                var strip = Box("Door leaf light", Vector3.zero, Vector3.one, light, false);
                strip.transform.SetParent(leaf.transform, false);
                strip.transform.localPosition = new Vector3(face * .60f, .30f, -side * .39f);
                strip.transform.localScale = new Vector3(.06f, .016f, .17f);
            }
            return leaf.transform;
        }

        void BuildAquarium(Material trim, Material ice)
        {
            const string folder = "FamilyTowerAquarium/";
            var asset = Resources.Load<GameObject>(folder + "LivingRoomAquarium");
            if (!asset) return;

            var mount = Box("Inset aquarium lower sill", new(-16.01f, .48f, -1.32f), new(1f, .94f, 5.23f), trim);
            Box("Inset aquarium canopy", new(-16.01f, 3.13f, -1.32f), new(1f, .32f, 5.23f), trim);
            Box("Aquarium LED rail", new(-15.49f, 2.95f, -1.32f), new(.06f, .04f, 5.08f), ice, false);
            foreach (int side in new[] { -1, 1 })
                Box("Aquarium end column", new(-16f, 1.98f, -1.32f + side * 2.57f), new(1f, 2.17f, .12f), trim);
            Box("Deep blue tank backing", new(-16.48f, 1.96f, -1.32f), new(.06f, 2.28f, 5.07f),
                Paint("Aquarium deep blue", new Color(.035f, .18f, .42f), .25f, glow: .65f), false);

            var aquarium = Instantiate(asset, transform, false);
            aquarium.name = "Wall aquarium with swimming fish";
            aquarium.transform.SetLocalPositionAndRotation(new(-16.0f, .94f, -1.32f), Quaternion.Euler(0, 90, 0));
            aquarium.transform.localScale = new Vector3(3.25f, 2.03f, 1.04f);
            foreach (var collider in aquarium.GetComponentsInChildren<Collider>()) collider.enabled = false;

            var glass = Paint("Blue aquarium glazing", new Color(.23f, .62f, .93f, .10f), .85f);
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = (int)RenderQueue.Transparent;
            var sand = Paint("Aquarium substrate", new Color(.68f, .74f, .69f), .15f);
            var kelp = Paint("Aquatic fronds", new Color(.09f, .39f, .34f), .27f);
            var coral = Paint("Aquarium coral", new Color(.47f, .30f, .65f), .36f);
            var fishOne = Paint("Aquarium fish scales", Color.white, .34f);
            fishOne.mainTexture = Resources.Load<Texture2D>(folder + "fish1");
            var fishTwo = Paint("Aquarium fish stripes", Color.white, .34f);
            fishTwo.mainTexture = Resources.Load<Texture2D>(folder + "fish2");
            foreach (var mesh in aquarium.GetComponentsInChildren<MeshRenderer>())
            {
                mesh.sharedMaterial = mesh.name switch
                {
                    "Aquarium glazing" => glass,
                    "Sand bed" => sand,
                    "Violet coral" or "Blue fronds" or "Rose coral" => coral,
                    "Aquatic plants" or "Aquatic shrub" => kelp,
                    "Lamp strip" => ice,
                    "Fish 1" => fishOne,
                    "Fish 2" => fishTwo,
                    "Fish 3" => coral,
                    _ => trim
                };
                if (mesh.name == "Aquarium glazing") mesh.shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 1; i <= 3; i++)
            {
                var swimmer = aquarium.transform.Find("Fish " + i);
                if (!swimmer) continue;
                // The first fish was authored facing the opposite direction to the other two.
                var animator = new AquariumFish
                {
                    Body = swimmer,
                    Upright = (i == 1 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity) * swimmer.localRotation,
                    TailSign = i == 1 ? -1f : 1f
                };
                var filter = swimmer.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh && filter.sharedMesh.isReadable)
                {
                    animator.Mesh = Instantiate(filter.sharedMesh);
                    animator.Mesh.name = swimmer.name + " flexible swim mesh";
                    animator.Mesh.MarkDynamic();
                    animator.Rest = animator.Mesh.vertices;
                    animator.Animated = new Vector3[animator.Rest.Length];
                    var expanded = animator.Mesh.bounds;
                    expanded.Expand(new Vector3(expanded.size.y * .45f, 0f, 0f));
                    animator.Mesh.bounds = expanded;
                    filter.sharedMesh = animator.Mesh;
                }
                fish.Add(animator);
            }
            var barrier = mount.AddComponent<BoxCollider>();
            barrier.center = new Vector3(0, 1.70f, 0);
            barrier.size = new Vector3(1f, 2.42f, .97f);
            LightAt("Aquarium blue spill", new(-15.08f, 2.35f, -1.32f), new Color(.34f, .65f, 1f), 3f, 6f);
        }

        void BuildBathroom(Material panel, Material trim, Material ceramic, Material ice)
        {
            Box("En suite privacy wall", new(-13.65f, 2.08f, 1.65f), new(5.9f, 4.14f, .16f), panel);
            Box("En suite doorway return", new(-10.75f, 2.08f, 4.73f), new(.16f, 4.14f, 1.15f), panel);
            Box("En suite porcelain subfloor", new(-13.65f, .026f, 3.44f), new(5.65f, .025f, 3.46f), trim, false);
            for (int x = 0; x < 8; x++)
                for (int z = 0; z < 5; z++)
                    Box("Porcelain floor tile", new(-16.10f + x * .70f, .046f, 2.06f + z * .68f),
                        new(.688f, .018f, .668f), ceramic, false);
            Plaque("EN SUITE", new(-10.61f, 2.68f, 3.09f), -90f);

            Box("Floating vanity cabinet", new(-12.72f, .52f, 4.79f), new(2.16f, .56f, .75f), trim);
            Box("Vanity counter", new(-12.72f, .83f, 4.78f), new(2.28f, .10f, .84f), ceramic);
            Box("Washbasin inset", new(-12.72f, .895f, 4.71f), new(1.02f, .033f, .49f), trim, false);
            foreach (int side in new[] { -1, 1 })
            {
                Box("Washbasin rim", new(-12.72f + side * .53f, .925f, 4.71f), new(.075f, .065f, .57f), ceramic, false);
                Box("Washbasin rim", new(-12.72f, .925f, 4.71f + side * .27f), new(1.06f, .065f, .06f), ceramic, false);
            }
            Box("Faucet riser", new(-12.72f, 1.06f, 5.04f), new(.075f, .33f, .075f), panel, false);
            Box("Faucet spout", new(-12.72f, 1.20f, 4.92f), new(.075f, .075f, .27f), panel, false);
            Box("Mirror illuminated frame", new(-12.72f, 1.78f, 5.13f), new(1.95f, 1.12f, .09f), ice, false);
            var mirror = Box("Vanity mirror", new(-12.72f, 1.78f, 5.065f), new(1.87f, 1.04f, .025f), trim, false);
            mirror.AddComponent<ResortMirror>().ViewDistance = 7f;
            var shower = HomeCompanionShower.Create(transform, new Vector3(-15.53f, .01f, 4.27f), "Carrier shower", showSign: false);
            shower.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            if (traveler)
            {
                Shower = shower.gameObject.AddComponent<CarrierSuiteShower>();
                Shower.Install(this, traveler, shower);
            }
            LightAt("Bathroom light", new(-13.2f, 3.48f, 3.8f), new Color(.70f, .85f, 1f), 3.1f, 6f);
        }

        GameObject Box(string label, Vector3 position, Vector3 size, Material material, bool solid = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = label;
            box.transform.SetParent(transform, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            box.GetComponent<Collider>().enabled = solid;
            return box;
        }

        Material Paint(string label, Color color, float smoothness, float metallic = 0f, float glow = 0f)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label, color = color };
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (glow > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * glow);
            }
            materials.Add(material);
            return material;
        }

        void Plaque(string message, Vector3 position, float facing)
        {
            var text = new GameObject(message).AddComponent<TextMesh>();
            text.transform.SetParent(transform, false);
            text.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, facing, 0));
            text.text = message;
            text.anchor = TextAnchor.MiddleCenter;
            text.fontSize = 48;
            text.characterSize = .145f;
            text.color = new Color(.86f, .92f, .98f);
        }

        void LightAt(string label, Vector3 position, Color color, float intensity, float range)
        {
            var lamp = new GameObject(label).AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = position;
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.range = range;
        }

        void LateUpdate()
        {
            var view = Camera.main;
            if (fish.Count == 0 || !view || (view.transform.position - transform.position).sqrMagnitude > 25f * 25f) return;
            for (int i = 0; i < fish.Count; i++)
            {
                float time = Time.time;
                float speed = .68f + .11f * i;
                float beat = time * (10.8f + 1.7f * i) + i * 1.9f;
                float phase = time * speed + 2.13f * i + .16f * Mathf.Sin(time * .92f + i);
                float rise = time * (1.22f + .14f * i) + i * 1.4f;
                float width = .51f - .026f * i;
                float depth = .24f - .018f * i;
                float x = Mathf.Cos(phase), z = Mathf.Sin(phase);
                float y = .32f + i * .145f + .069f * Mathf.Sin(rise);
                float pace = speed + .1472f * Mathf.Cos(time * .92f + i);
                Vector3 heading = new(-z * width * pace, .069f * (1.22f + .14f * i) * Mathf.Cos(rise), x * depth * pace);
                fish[i].Swim(new Vector3(x * width, y, z * depth), heading, beat);
            }
        }

        static void DestroyGenerated(Object value)
        {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        void OnDestroy()
        {
            foreach (var swimmer in fish) if (swimmer.Mesh) DestroyGenerated(swimmer.Mesh);
            foreach (var material in materials) DestroyGenerated(material);
        }
    }
}
