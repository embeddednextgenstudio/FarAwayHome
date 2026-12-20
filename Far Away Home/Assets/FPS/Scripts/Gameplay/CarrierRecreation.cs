using Unity.FPS.Gameplay;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(-100)]
    internal sealed class CarrierRecreation : MonoBehaviour
    {
        Transform poolCabinet;
        HomePoolGame pool;
        PlayerCharacterController player;
        Light[] danceLights;
        Material[] danceMaterials;
        Material[] swimmingMaterials;
        AudioSource danceMusic;
        Transform danceRoom;
        internal Transform DanceFloor { get; private set; }

        internal static void InstallOnShip(Transform ship, PlayerCharacterController traveler)
        {
            var recreation = ship.Find("Recreation");
            if (recreation && !recreation.TryGetComponent<CarrierRecreation>(out _))
                recreation.gameObject.AddComponent<CarrierRecreation>().Install(traveler);
        }

        void Install(PlayerCharacterController traveler)
        {
            player = traveler;
            HomeArcade source = null;
            foreach (var arcade in FindObjectsByType<HomeArcade>(FindObjectsInactive.Include))
                if (arcade && !arcade.RacingCabinet && arcade.Display && arcade.CameraPoint && arcade.Avatar)
                {
                    source = arcade;
                    break;
                }

            var staging = new GameObject("Playable Mars home games");
            staging.transform.SetParent(transform, false);
            staging.SetActive(false);
            if (source)
            {
                var shooter = CopyCabinet(source, staging.transform, "Stellar Run", new Vector3(-3.1f, 0f, -3.72f));
                var racing = CopyCabinet(source, staging.transform, "Redline Circuit", new Vector3(.65f, 0f, -3.72f));
                shooter.ConfigureCarrierCabinet(false, racing);
                racing.ConfigureCarrierCabinet(true, shooter);
                HideProp("Arcade cabinet 1");
                HideProp("Arcade cabinet 2");
            }

            var originalPool = FindAnyObjectByType<HomePoolGame>(FindObjectsInactive.Include);
            if (originalPool && originalPool.Balls?.Length == 16 && originalPool.PlayerSpot && originalPool.AllySpot)
            {
                pool = Instantiate(originalPool, staging.transform);
                pool.name = "Helios Eight-Ball";
                pool.transform.SetLocalPositionAndRotation(new Vector3(-.3f, .028f, 2.92f), Quaternion.identity);
                pool.transform.localScale = originalPool.transform.lossyScale;
                HideProp("Lounge sofa");
                HideProp("Lounge table");
                poolCabinet = transform.Find("Arcade cabinet 3");
                if (poolCabinet)
                {
                    poolCabinet.name = "Helios Eight-Ball cabinet";
                    poolCabinet.localPosition = new Vector3(3.77f, 0f, 3.8f);
                    poolCabinet.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }
            else
            {
                var loungeTable = transform.Find("Lounge table");
                if (loungeTable) loungeTable.localPosition = new Vector3(1.7f, .30f, 3.65f);
            }
            staging.SetActive(true);
            BuildDanceRoom();
        }

        void BuildDanceRoom()
        {
            var hull = transform.Find("Outboard hull");
            var wall = hull ? hull.GetComponentInChildren<MeshRenderer>()?.sharedMaterial : null;
            var floor = transform.Find("Room flooring")?.GetComponentInChildren<MeshRenderer>()?.sharedMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!wall || !floor || !shader) return;

            var cyan = new Material(shader) { color = new Color(.15f, .8f, 1f) };
            var violet = new Material(shader) { color = new Color(.67f, .28f, 1f) };
            danceMaterials = new[] { cyan, violet };
            var room = new GameObject("Carrier dance lounge").transform;
            room.SetParent(transform, false);
            room.localPosition = new Vector3(4.9f, 0f, 0f);
            danceRoom = room;

            void Panel(string name, Vector3 position, Vector3 size, Material material, bool solid = true)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = name;
                panel.transform.SetParent(room, false);
                panel.transform.localPosition = position;
                panel.transform.localScale = size;
                panel.GetComponent<MeshRenderer>().sharedMaterial = material;
                panel.GetComponent<Collider>().enabled = solid;
            }

            // Frame the five-meter opening into the lounge.
            foreach (int side in new[] { -1, 1 })
            {
                Panel("Recreation bulkhead", new Vector3(0f, 2.25f, side * 4.12f),
                    new Vector3(.36f, 4.5f, 3.24f), wall);
                Panel("Dance lounge side wall", new Vector3(4.45f, 2.25f, side * 4.35f),
                    new Vector3(8.9f, 4.5f, .28f), wall);
                Panel("Dance lounge entrance light", new Vector3(-.2f, 1.48f, side * 2.56f),
                    new Vector3(.075f, 2.95f, .10f), violet, false);
                Panel("Floor guide", new Vector3(2f, .024f, side * 1.48f),
                    new Vector3(10.4f, .008f, .045f), cyan, false);
            }
            Panel("Dance lounge header", new Vector3(0f, 3.57f, 0f), new Vector3(.36f, 1.86f, 5f), wall);
            Panel("Continuous dance lounge deck", new Vector3(2.77f, -.13f, 0f),
                new Vector3(12.32f, .30f, 8.7f), floor);
            Panel("Dance lounge ceiling", new Vector3(4.45f, 4.48f, 0f), new Vector3(8.9f, .25f, 8.7f), wall);
            Panel("Dance lounge back wall", new Vector3(8.82f, 2.25f, 0f), new Vector3(.28f, 4.5f, 8.7f), wall);
            Panel("DJ console", new Vector3(3.55f, .56f, 3.65f), new Vector3(1.05f, 1.12f, 1.1f), wall);
            Panel("Console channel indicator", new Vector3(3.01f, .89f, 3.65f),
                new Vector3(.035f, .09f, .8f), cyan, false);
            for (int i = 0; i < 5; i++)
                Panel("Ceiling light rail", new Vector3(1.9f + 1.22f * i, 4.28f, 0f),
                    new Vector3(.07f, .08f, 5.3f), i % 2 == 0 ? violet : cyan, false);

            danceLights = new Light[2];
            for (int i = 0; i < danceLights.Length; i++)
            {
                var lamp = new GameObject("Dance lounge wash").AddComponent<Light>();
                lamp.transform.SetParent(room, false);
                lamp.transform.localPosition = new Vector3(4.4f, 3.76f, i == 0 ? -2.05f : 2.05f);
                lamp.type = LightType.Point;
                lamp.range = 5.8f;
                lamp.intensity = 4f;
                lamp.color = i == 0 ? new Color(.28f,.61f,1f) : new Color(.78f,.37f,1f);
                danceLights[i] = lamp;
            }
            var sign = new GameObject("Dance Lounge sign").AddComponent<TextMesh>();
            sign.transform.SetParent(room, false);
            sign.transform.SetLocalPositionAndRotation(new Vector3(-.22f, 3.16f, 0f), Quaternion.Euler(0f, -90f, 0f));
            sign.text = "DANCE LOUNGE";
            sign.anchor = TextAnchor.MiddleCenter;
            sign.fontSize = 48;
            sign.characterSize = .24f;
            sign.color = new Color(.85f,.95f,1f);
            var exitSign = Instantiate(sign, room, false);
            exitSign.gameObject.name = "Recreation exit sign";
            exitSign.transform.SetLocalPositionAndRotation(new Vector3(.22f, 3.16f, 0f), Quaternion.Euler(0f, 90f, 0f));
            exitSign.text = "RECREATION";

            DanceFloor = new GameObject("Dance floor center").transform;
            DanceFloor.SetParent(room, false);
            DanceFloor.localPosition = new Vector3(2.35f, .045f, 0f);
            DanceFloor.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var settings = HomeAmbienceSettings.Current;
            if (settings && settings.DanceMusic)
            {
                var speaker = new GameObject("Dance lounge speaker");
                speaker.transform.SetParent(room, false);
                speaker.transform.localPosition = new Vector3(3.6f, 2.1f, 3.65f);
                danceMusic = SciFiSoundBank.Emitter(speaker, 1.4f, 8.5f);
                danceMusic.clip = settings.DanceMusic;
                danceMusic.loop = true;
                danceMusic.volume = .18f;
            }
            BuildSwimmingPool(room, cyan);
            hull.gameObject.SetActive(false);
        }

        void BuildSwimmingPool(Transform room, Material accent)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var waterShader = Shader.Find("Far Away Home/Communal Pool Water");
            if (!lit || !waterShader) return;

            var tile = new Material(lit) { name = "Carrier pool · porcelain", color = new Color(.30f, .56f, .64f) };
            tile.SetFloat("_Smoothness", .65f);
            var deck = new Material(lit) { name = "Carrier pool · nonslip deck", color = new Color(.14f, .22f, .26f) };
            deck.SetFloat("_Metallic", .25f);
            deck.SetFloat("_Smoothness", .30f);
            var water = new Material(waterShader) { name = "Carrier pool · animated water" };
            water.SetColor("_Shallow", new Color(.05f, .72f, .82f));
            water.SetColor("_Deep", new Color(.01f, .19f, .36f));
            swimmingMaterials = new[] { tile, deck, water };

            var basin = new GameObject("Carrier swimming pool").transform;
            basin.SetParent(room, false);
            basin.localPosition = new Vector3(6.7f, 0f, 0f);

            GameObject Box(string name, Vector3 position, Vector3 size, Material material, bool solid = true)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name;
                part.transform.SetParent(basin, false);
                part.transform.localPosition = position;
                part.transform.localScale = size;
                part.GetComponent<Renderer>().sharedMaterial = material;
                part.GetComponent<Collider>().enabled = solid;
                return part;
            }

            // Raised basin uses the existing carrier deck without cutting the pressure hull.
            const float rim = 1.78f;
            const float waterLevel = 1.60f;
            Box("Pool basin floor", new Vector3(0, .08f, 0), new Vector3(3.2f, .12f, 5.4f), tile);
            foreach (int side in new[] { -1, 1 })
            {
                Box("Sealed pool side", new Vector3(side * 1.87f, rim * .5f, 0), new Vector3(.54f, rim, 5.4f), deck);
                Box("Pool end walkway", new Vector3(0, rim * .5f, side * 3.22f), new Vector3(4.28f, rim, 1.04f), deck);
                Box("Porcelain side lining", new Vector3(side * 1.596f, .86f, 0), new Vector3(.02f, 1.65f, 5.4f), tile, false);
                Box("Porcelain end lining", new Vector3(0, .86f, side * 2.699f), new Vector3(3.2f, 1.65f, .02f), tile, false);
                Box("Illuminated rim", new Vector3(side * 1.61f, rim + .012f, 0), new Vector3(.055f, .025f, 5.4f), accent, false);
                Box("Pool safety rail", new Vector3(side * 2.12f, rim + .48f, 0), new Vector3(.07f, .86f, 5.4f), deck);
            }

            for (int step = 0; step < 8; step++)
            {
                float height = rim * (step + 1) / 8f;
                Box("Pool access stair", new Vector3(-4.20f + step * .30f, height * .5f, -3.22f),
                    new Vector3(.31f, height, 1.04f), deck);
                Box("Stair edge lighting", new Vector3(-4.33f + step * .30f, height + .014f, -3.22f),
                    new Vector3(.04f, .024f, .98f), accent, false);
                float submerged = rim - .22f * (step + 1);
                Box("Submerged entry step", new Vector3(0, submerged * .5f, -2.54f + step * .30f),
                    new Vector3(1.35f, submerged, .31f), tile);
            }
            for (int lane = -2; lane <= 2; lane++)
                Box("Basin floor lane marking", new Vector3(0, .145f, lane * .8f), new Vector3(2.6f, .01f, .045f), deck, false);

            var surface = GameObject.CreatePrimitive(PrimitiveType.Plane);
            surface.name = "Water surface";
            surface.transform.SetParent(basin, false);
            surface.transform.localPosition = Vector3.up * waterLevel;
            surface.transform.localScale = new Vector3(.32f, 1, .54f);
            surface.GetComponent<Renderer>().sharedMaterial = water;
            surface.GetComponent<Collider>().enabled = false;

            var swim = basin.gameObject.AddComponent<CommunalPool>();
            swim.WaterSize = new Vector2(3.2f, 5.4f);
            swim.Surface = waterLevel;
            swim.MinimumY = -.05f;
            swim.ViewDistance = 13f;
            swim.ExitPoint = new GameObject("Swimming pool exit").transform;
            swim.ExitPoint.SetParent(basin, false);
            swim.ExitPoint.localPosition = new Vector3(0, rim + .03f, -3.22f);
            Box("Swim invitation pedestal", new Vector3(-4.42f, .48f, -2.40f),
                new Vector3(.25f, .96f, .30f), deck);
            swim.InvitationPanel = Box("Swim invitation panel", new Vector3(-4.42f, 1.08f, -2.40f),
                new Vector3(.30f, .25f, .42f), accent).transform;

            var rack = new GameObject("Pool weapon storage rack").AddComponent<CarrierPoolWeaponRack>();
            rack.transform.SetParent(room, false);
            rack.transform.localPosition = new Vector3(1.7f, 1.65f, -4.13f);
            rack.Build(deck, accent);
            swim.WeaponRack = rack;

            var sign = new GameObject("Swimming pool sign").AddComponent<TextMesh>();
            sign.transform.SetParent(basin, false);
            sign.transform.SetLocalPositionAndRotation(new Vector3(-2.17f, 3.45f, 0), Quaternion.Euler(0, -90, 0));
            sign.text = "HYDROTHERAPY  /  SWIMMING POOL";
            sign.anchor = TextAnchor.MiddleCenter;
            sign.fontSize = 48;
            sign.characterSize = .14f;
            sign.color = new Color(.75f, .94f, 1f);

            foreach (float z in new[] { -1.8f, 1.8f })
            {
                var lamp = new GameObject("Pool overhead light").AddComponent<Light>();
                lamp.transform.SetParent(basin, false);
                lamp.transform.localPosition = new Vector3(0, 3.8f, z);
                lamp.type = LightType.Point;
                lamp.color = new Color(.65f, .90f, 1f);
                lamp.intensity = 2.4f;
                lamp.range = 5f;
            }
        }

        internal void SetDanceMusic(bool playing)
        {
            if (!danceMusic) return;
            if (playing && MarsScore.MusicEnabled && !danceMusic.isPlaying) danceMusic.Play();
            if (!playing) danceMusic.Stop();
        }

        void OnDestroy()
        {
            if (swimmingMaterials != null)
                foreach (var material in swimmingMaterials) if (material) Destroy(material);
            if (danceMaterials == null) return;
            foreach (var material in danceMaterials) if (material) Destroy(material);
        }

        HomeArcade CopyCabinet(HomeArcade source, Transform parent, string title, Vector3 position)
        {
            var cabinet = Instantiate(source, parent);
            cabinet.name = title;
            cabinet.Player = player;
            cabinet.transform.localScale = source.transform.lossyScale;
            cabinet.transform.localPosition = position;
            var forward = Vector3.ProjectOnPlane(cabinet.Display.transform.forward, Vector3.up);
            if (forward.sqrMagnitude > .01f)
                cabinet.transform.rotation = Quaternion.FromToRotation(forward, -transform.forward) * cabinet.transform.rotation;
            return cabinet;
        }

        void HideProp(string label)
        {
            var prop = transform.Find(label);
            if (prop) prop.gameObject.SetActive(false);
        }

        bool AtPoolCabinet => player && pool && poolCabinet &&
            (player.transform.position - poolCabinet.position).sqrMagnitude <= 4f;

        bool AtDanceExit
        {
            get
            {
                if (!danceRoom || !player || !player.isActiveAndEnabled || player.IsDead) return false;
                Vector3 local = danceRoom.InverseTransformPoint(player.transform.position);
                return local.x >= -.4f && local.x <= 1.5f && Mathf.Abs(local.z) <= 2.5f &&
                    local.y > -.65f && local.y < 3.8f;
            }
        }

        void Update()
        {
            if (danceLights != null)
                for (int i = 0; i < danceLights.Length; i++)
                    danceLights[i].intensity = 3.4f + .8f * Mathf.Sin(Time.time * 2.3f + i * Mathf.PI);
            if (danceMusic && danceMusic.isPlaying && !MarsScore.MusicEnabled) danceMusic.Stop();
            if (danceRoom && player && player.isActiveAndEnabled && !player.IsDead)
            {
                Vector3 local = danceRoom.InverseTransformPoint(player.transform.position);
                if (local.x > -1f && local.x < 9.3f && Mathf.Abs(local.z) < 4.8f &&
                    local.y < -.35f && local.y > -5.9f)
                {
                    ReturnToRecreation();
                    return;
                }
            }
            if (AtDanceExit && !PhotoMode.IsActive && !FieldTerminal.CapturesInput && Time.timeScale > 0f &&
                (Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true))
            {
                ReturnToRecreation();
                return;
            }
            if (!AtPoolCabinet || HomePoolGame.IsAnyActive || HomeArcade.IsActive || PhotoMode.IsActive ||
                FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
            if (Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true)
                pool.Begin();
        }

        void ReturnToRecreation()
        {
            var controller = player.GetComponent<CharacterController>();
            if (!controller || !controller.enabled) return;
            Vector3 position = danceRoom.TransformPoint(new Vector3(-3.43f, .065f, 0f));
            controller.enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-danceRoom.right));
            player.ResetEarthGrounding();
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        void OnGUI()
        {
            if (AtDanceExit && !PhotoMode.IsActive && !FieldTerminal.CapturesInput)
                ReadableGameText.DrawNotice("E / X · Return to Recreation", .81f);
            else if (AtPoolCabinet && !HomePoolGame.IsAnyActive && !PhotoMode.IsActive)
                ReadableGameText.DrawNotice("E / X · Helios Eight-Ball", .81f);
        }
    }

    internal sealed class CarrierPoolWeaponRack : MonoBehaviour
    {
        const int Capacity = 8;
        readonly Dictionary<Transform, GameObject> stored = new();
        readonly Transform[] holders = new Transform[Capacity];

        internal void Build(Material metal, Material indicator)
        {
            void Part(string label, Vector3 position, Vector3 scale, Material material)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = label;
                part.transform.SetParent(transform, false);
                part.transform.localPosition = position;
                part.transform.localScale = scale;
                part.GetComponent<Renderer>().sharedMaterial = material;
                part.GetComponent<Collider>().enabled = false;
            }
            Part("Armory wall panel", Vector3.zero, new Vector3(3.35f, 1.65f, .10f), metal);
            for (int rail = 0; rail < 7; rail++)
                Part("Horizontal mounting rail", new Vector3(0, -.68f + rail * .22f, .075f), new Vector3(3.20f, .055f, .08f), metal);
            for (int slot = 0; slot < Capacity; slot++)
            {
                float x = (slot - (Capacity - 1) * .5f) * .40f;
                var holder = new GameObject("Weapon cradle " + (slot + 1)).transform;
                holder.SetParent(transform, false);
                holder.localPosition = new Vector3(x, 0, .24f);
                holders[slot] = holder;
                Part("Weapon butt rest", new Vector3(x, -.68f, .19f), new Vector3(.32f, .10f, .30f), metal);
                Part("Weapon retainer", new Vector3(x, .35f, .16f), new Vector3(.32f, .065f, .23f), metal);
                Part("Cradle indicator", new Vector3(x, -.78f, .12f), new Vector3(.23f, .035f, .04f), indicator);
            }
            var sign = new GameObject("Weapon storage label").AddComponent<TextMesh>();
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = new Vector3(0, 1.02f, .10f);
            sign.transform.localRotation = Quaternion.Euler(0, 180, 0);
            sign.anchor = TextAnchor.MiddleCenter;
            sign.fontSize = 48;
            sign.characterSize = .13f;
            sign.color = Color.white;
            sign.text = "POOL  /  WEAPON STORAGE";
        }

        internal void Store(Transform owner, GameObject weapon)
        {
            if (!owner || !weapon || stored.ContainsKey(owner)) return;
            Transform holder = null;
            foreach (var candidate in holders)
                if (candidate && candidate.childCount == 0) { holder = candidate; break; }
            if (!holder) return;
            var display = new GameObject("Stored weapon · " + owner.name);
            display.transform.SetParent(holder, false);
            var source = weapon.transform;
            Bounds bounds = default;
            bool hasMesh = false;
            void CopyPart(Renderer renderer, Mesh mesh)
            {
                if (!mesh || renderer.name.StartsWith("hand", System.StringComparison.OrdinalIgnoreCase) ||
                    renderer.name.StartsWith("arm", System.StringComparison.OrdinalIgnoreCase)) return;
                var part = new GameObject(renderer.name);
                part.transform.SetParent(display.transform, false);
                part.transform.localPosition = Quaternion.Inverse(source.rotation) * (renderer.transform.position - source.position);
                part.transform.localRotation = Quaternion.Inverse(source.rotation) * renderer.transform.rotation;
                part.transform.localScale = renderer.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                var meshBounds = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var point = meshBounds.center + Vector3.Scale(meshBounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    point = display.transform.InverseTransformPoint(part.transform.TransformPoint(point));
                    if (!hasMesh) { bounds = new Bounds(point, Vector3.zero); hasMesh = true; }
                    else bounds.Encapsulate(point);
                }
            }
            foreach (var filter in weapon.GetComponentsInChildren<MeshFilter>(true))
                if (filter.TryGetComponent<MeshRenderer>(out var renderer)) CopyPart(renderer, filter.sharedMesh);
            if (!hasMesh)
                foreach (var renderer in weapon.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (renderer.name.IndexOf("weapon", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        renderer.name.IndexOf("gun", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        renderer.name.IndexOf("rifle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        CopyPart(renderer, renderer.sharedMesh);
            if (!hasMesh)
            {
                display.transform.SetParent(null);
                Destroy(display);
                return;
            }
            Vector3 size = bounds.size;
            Vector3 axis = size.z >= size.x && size.z >= size.y ? Vector3.forward : size.x >= size.y ? Vector3.right : Vector3.up;
            var rotation = Quaternion.FromToRotation(axis, Vector3.up);
            float scale = Mathf.Min(1f, 1.25f / Mathf.Max(.01f, Mathf.Max(size.x, size.y, size.z)));
            display.transform.localRotation = rotation;
            display.transform.localScale = Vector3.one * scale;
            display.transform.localPosition = -(rotation * (bounds.center * scale));
            stored.Add(owner, display);
        }

        internal void Retrieve(Transform owner)
        {
            if (ReferenceEquals(owner, null) || !stored.TryGetValue(owner, out var display)) return;
            stored.Remove(owner);
            if (display) Destroy(display);
        }
    }
}
