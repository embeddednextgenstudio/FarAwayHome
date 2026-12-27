using System.Collections;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianClothingStore
    {
        PlayerInputHandler shoppingInput;
        Transform checkoutInteraction, browserKiosk;
        Avatar clerkAvatar, shopperAvatar;
        Transform entranceDoor;
        CityLocomotionProfile cityMotion;

        void BuildShoppingAccess()
        {
            var fixtures = new Batch(this);
            Solid(fixtures, "Store browser kiosk", walnut, At(7.23f, .52f, 2.21f), At(.68f, .99f, .47f));
            fixtures.Box(oak, At(7.23f, 1.04f, 2.21f), At(.77f, .07f, .55f));
            fixtures.Box(charcoal, At(7.23f, 1.29f, 2.29f), At(.55f, .42f, .085f), Quaternion.Euler(12, 0, 0));
            fixtures.Box(screen, At(7.23f, 1.29f, 2.239f), At(.49f, .33f, .013f), Quaternion.Euler(12, 0, 0));
            Text("BROWSER", At(7.23f, 1.31f, 2.213f), .37f, Ink, bold: true);
            fixtures.Flush("In-store browsing terminal");
            checkoutInteraction = Child("Talk to shop clerk", At(-3.48f, 1.47f, 12.60f)).transform;
            browserKiosk = Child("Browse the kiosk", At(7.23f, 1.29f, 2.19f)).transform;
        }

        IEnumerator OpenForBusiness()
        {
            while (!FieldTerminal.Instance || !FieldTerminal.Instance.Player) yield return new WaitForSecondsRealtime(.25f);
            var player = FieldTerminal.Instance.Player;
            shoppingInput = player.GetComponent<PlayerInputHandler>();
            if (shoppingInput)
            {
                shoppingInput.RegisterContextInteraction(this, checkoutInteraction, "Shop with the Cut & Weave clerk", 3.2f, 63,
                    () => FieldTerminal.Instance && FreeRoamEconomy.Instance,
                    () => FieldTerminal.Instance?.OpenCommerceBrowser(atCounter: true), useOnPress: true);
                shoppingInput.RegisterContextInteraction(this, browserKiosk, "Browse the store computer", 2.65f, 64,
                    () => FieldTerminal.Instance && FreeRoamEconomy.Instance,
                    () => FieldTerminal.Instance?.OpenCommerceBrowser(openStore: true), useOnPress: true);
            }

            cityMotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            entranceDoor = transform.parent.Find("Passenger door");
            SpawnShopper("Cut & Weave clerk", "Amelia · streetwear", At(-3.45f, .03f, 12.72f),
                180f, ref clerkAvatar);
            yield return new WaitForSeconds(5);
            int visits = 0;
            while (player)
            {
                if ((player.transform.position - transform.position).sqrMagnitude < 48f * 48f &&
                    !MarsInvasion.PreventsRest(transform.position))
                    yield return VisitStore(player, visits++);
                yield return new WaitForSeconds(13);
            }
        }

        PenalColonyActor SpawnShopper(string label, string model, Vector3 position, float facing, ref Avatar avatar)
        {
            var prefab = ResortHumanMotion.ClothedModel(model);
            if (!prefab || !cityMotion) return null;
            var root = Child(label, position);
            root.transform.localRotation = Quaternion.Euler(0, facing, 0);
            var visual = Instantiate(prefab, root.transform, false);
            foreach (var shape in visual.GetComponentsInChildren<Collider>()) shape.enabled = false;
            if (!avatar && !visual.GetComponentInChildren<Animator>())
            {
                avatar = HelixResidentDialogue.BuildMakeHumanAvatar(visual, visual.GetComponentsInChildren<Transform>(true));
                if (avatar) owned.Add(avatar);
            }
            // Unity can return a missing-component object that still passes a CLR null check.
            if (!visual.TryGetComponent<Animator>(out var animator) || !animator)
                animator = visual.AddComponent<Animator>();
            if (avatar && avatar.isValid) animator.avatar = avatar;
            if (animator.isHuman && animator.avatar && animator.avatar.isValid)
            {
                ResortHumanMotion.FitStandingRig(animator, visual.transform);
                root.AddComponent<ShadowsGroundedVisual>().Bind(visual.transform);
            }
            var motion = root.AddComponent<PenalColonyActor>();
            motion.Bind(animator, cityMotion.Idle, cityMotion.Walk, null);
            CivilianMedicalResponse.Attach(root);
            return motion;
        }

        IEnumerator VisitStore(PlayerCharacterController player, int visit)
        {
            var motion = SpawnShopper("Cut & Weave customer", "Alleyana · streetwear",
                At(-2.2f, -.18f, -23.6f), 76f, ref shopperAvatar);
            if (!motion) yield break;
            float side = visit % 2 == 0 ? -1 : 1;
            Vector3 browse = At(side * 2.55f, .03f, 3.22f);
            Vector3 counter = At(-2.64f, .03f, 10.77f);
            Vector3 outside = At(0, -.008f, -21.65f);
            var route = new[]
            {
                outside, At(0, .006f, -18.95f), At(0, .03f, .74f), browse,
                At(0, .03f, 3.22f), At(0, .03f, 10.36f), counter,
                At(0, .03f, 10.36f), At(0, .03f, .74f), At(0, .006f, -18.95f),
                outside, At(2.2f, -.18f, -23.6f),
            };
            for (int i = 0; i < route.Length; i++)
            {
                if ((i == 1 || i == 10) && entranceDoor)
                    entranceDoor.SendMessage("OpenForStoreVisitor", SendMessageOptions.DontRequireReceiver);
                float deadline = Time.time + 22f;
                while (motion && (motion.transform.localPosition - route[i]).sqrMagnitude > .018f && Time.time < deadline)
                {
                    if (CivilianMedicalResponse.IsDowned(motion.transform))
                    {
                        deadline += Time.deltaTime;
                        yield return null;
                        continue;
                    }
                    if (player && (player.transform.position - motion.transform.position).sqrMagnitude < .58f * .58f)
                        motion.SetLocomotion(0);
                    else motion.MoveTowards(route[i], 1.42f);
                    yield return null;
                }
                if (!motion) yield break;
                if (Time.time >= deadline) break;
                if (i != 3 && i != 6) continue;
                motion.SetLocomotion(0);
                motion.transform.localRotation = Quaternion.Euler(0, i == 6 ? -21 : side * 90f, 0);
                yield return new WaitForSeconds(i == 3 ? 5.5f : 3.8f);
                while (motion && CivilianMedicalResponse.IsDowned(motion.transform)) yield return null;
            }
            if (motion) Destroy(motion.gameObject);
        }

        void OnGUI()
        {
            if (!shoppingInput || PhotoMode.IsActive || !shoppingInput.OwnsContextInteraction(this)) return;
            string key = shoppingInput.BindingName(UnifiedControl.Interact, shoppingInput.UsesGamepad);
            ReadableGameText.DrawNotice(key + " · Cut & Weave", .78f);
        }
    }
}
