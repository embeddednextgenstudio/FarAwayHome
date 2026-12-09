using Unity.FPS.Gameplay;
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
            Panel("DJ console", new Vector3(8f, .56f, 0f), new Vector3(1.05f, 1.12f, 2.8f), wall, false);
            Panel("Console channel indicator", new Vector3(7.46f, .89f, 0f),
                new Vector3(.035f, .09f, 2.2f), cyan, false);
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
            DanceFloor.localPosition = new Vector3(4.55f, .045f, 0f);
            DanceFloor.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var settings = HomeAmbienceSettings.Current;
            if (settings && settings.DanceMusic)
            {
                var speaker = new GameObject("Dance lounge speaker");
                speaker.transform.SetParent(room, false);
                speaker.transform.localPosition = new Vector3(7.4f, 2.1f, 0f);
                danceMusic = SciFiSoundBank.Emitter(speaker, 1.4f, 8.5f);
                danceMusic.clip = settings.DanceMusic;
                danceMusic.loop = true;
                danceMusic.volume = .18f;
            }
            hull.gameObject.SetActive(false);
        }

        internal void SetDanceMusic(bool playing)
        {
            if (!danceMusic) return;
            if (playing && MarsScore.MusicEnabled && !danceMusic.isPlaying) danceMusic.Play();
            if (!playing) danceMusic.Stop();
        }

        void OnDestroy()
        {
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
                return local.x >= -.4f && local.x <= 9.1f && Mathf.Abs(local.z) <= 4.5f &&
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
}
