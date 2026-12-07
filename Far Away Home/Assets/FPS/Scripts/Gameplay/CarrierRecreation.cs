using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    internal sealed class CarrierRecreation : MonoBehaviour
    {
        Transform poolCabinet;
        HomePoolGame pool;
        PlayerCharacterController player;

        internal void Install(PlayerCharacterController traveler)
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
            staging.SetActive(true);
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

        void Update()
        {
            if (!AtPoolCabinet || HomePoolGame.IsAnyActive || HomeArcade.IsActive || PhotoMode.IsActive ||
                FieldTerminal.CapturesInput || Time.timeScale <= 0f) return;
            if (Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonWest.wasPressedThisFrame == true)
                pool.Begin();
        }

        void OnGUI()
        {
            if (AtPoolCabinet && !HomePoolGame.IsAnyActive && !PhotoMode.IsActive)
                ReadableGameText.DrawNotice("E / X · Helios Eight-Ball", .81f);
        }
    }
}
