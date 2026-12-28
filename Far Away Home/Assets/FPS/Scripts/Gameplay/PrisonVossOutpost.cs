using System.Collections.Generic;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.Gameplay
{
    internal sealed class PrisonVossOutpost : MonoBehaviour
    {
        static readonly Vector3 Origin = new(-179.6f, -13.2f, 93.77f);
        readonly Dictionary<Material, Material> convertedMaterials = new();
        readonly List<Material> ownedMaterials = new();
        Avatar vossAvatar;

        internal static Transform Build(Scene scene, PlayerCharacterController player, FreeRoamSession session)
        {
            var legacy = new List<GameObject>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var item in root.GetComponentsInChildren<Transform>())
            {
                if ((item.position - Origin).sqrMagnitude > 55f * 55f) continue;
                var existingDoor = item.Find("Pressure door");
                if (existingDoor && (item.TryGetComponent<PrisonVossOutpost>(out _) ||
                    (item.name == "Dr. Voss Research Base" && item.Find("Briefing Anchor/Dr. Voss"))))
                    return existingDoor;
                if (item.name is "Base_Wall_Dr_Voss" or "Dr. Voss Base" ||
                    (existingDoor && item.Find("Base_Wall_Dr_Voss")))
                    legacy.Add(item.gameObject);
            }

            var prefab = Resources.Load<GameObject>("WorldAdditions/dr-voss-base-mission02");
            if (!prefab)
            {
                Debug.LogError("Mars landing: Dr. Voss base prefab is missing.");
                return null;
            }
            var site = Instantiate(prefab, Origin, Quaternion.identity);
            site.name = "Dr. Voss Research Base";
            SceneManager.MoveGameObjectToScene(site, scene);
            foreach (var item in legacy) item.SetActive(false);
            site.AddComponent<PrisonVossOutpost>().SetUp(player, session);
            return site.transform.Find("Pressure door");
        }

        void SetUp(PlayerCharacterController player, FreeRoamSession session)
        {
            var assets = Resources.Load<ShadowsWorldAssets>("ShadowsWorldAssets");
            var facility = VossResearchFacility.Build(transform, assets);
            if (assets && assets.MarsMech)
            {
                PlaceMech(assets.MarsMech, "Mars defense mech 1", new Vector3(-22.5f, 0f, -25.5f));
                PlaceMech(assets.MarsMech, "Mars defense mech 2", new Vector3(-6.5f, 0f, -25.5f));
            }
            PlaceVoss(player, session, facility);
            Physics.SyncTransforms();
        }

        void PlaceMech(GameObject prefab, string title, Vector3 offset)
        {
            var foot = new Vector3(transform.position.x + offset.x, Origin.y, transform.position.z + offset.z);
            if (CityStreet.LocalGround(transform, foot, 3f, 7f, out var ground)) foot = ground;
            var stand = new GameObject(title).transform;
            stand.SetParent(transform, false);
            stand.position = foot;
            var visual = Instantiate(prefab, stand, false);
            var renderers = visual.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float scale = 4.2f / Mathf.Max(bounds.size.y, .1f);
            visual.transform.localScale *= scale;
            visual.transform.localPosition = (visual.transform.position -
                new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)) * scale;
            stand.rotation = Quaternion.LookRotation(Vector3.back);
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var hull = stand.gameObject.AddComponent<BoxCollider>();
            hull.center = Vector3.up * 2.1f;
            hull.size = bounds.size * scale;
            Repair(visual);
        }

        void PlaceVoss(PlayerCharacterController player, FreeRoamSession session, VossResearchFacility facility)
        {
            var model = Resources.Load<GameObject>("HelixResidents/Valentine");
            var briefing = transform.Find("Briefing Anchor");
            if (!model || !briefing) return;
            var voss = new GameObject("Dr. Voss").transform;
            voss.SetParent(briefing, false);
            voss.localRotation = Quaternion.LookRotation(Vector3.back);
            var visual = Instantiate(model, voss, false);
            vossAvatar = HelixResidentDialogue.BuildMakeHumanAvatar(visual, visual.GetComponentsInChildren<Transform>(true));
            var animator = visual.GetComponent<Animator>();
            if (!animator) animator = visual.AddComponent<Animator>();
            animator.avatar = vossAvatar;
            var locomotion = Resources.Load<CityLocomotionProfile>("CityLocomotion");
            if (animator.isHuman && animator.avatar.isValid)
            {
                ResortHumanMotion.FitStandingRig(animator, visual.transform);
                if (locomotion)
                    voss.gameObject.AddComponent<PenalColonyActor>().Bind(animator, locomotion.Idle, locomotion.Walk, null);
                voss.gameObject.AddComponent<ShadowsGroundedVisual>().Bind(visual.transform);
            }
            facility.DressVoss(voss);
            Repair(visual);
            if (player.TryGetComponent<PlayerInputHandler>(out var input))
            {
                var prompt = new GameObject("Voss conversation").transform;
                prompt.SetParent(voss, false);
                prompt.localPosition = Vector3.up * 1.35f;
                input.RegisterContextInteraction(voss, prompt, "Talk to Dr. Voss", 3.5f, 60,
                    () => voss && voss.gameObject.activeInHierarchy,
                    () =>
                    {
                        if (FreeRoamSession.MissionThreeComplete && !session.VossMeetingPending)
                            session.Notify("Dr. Voss: The signed ledger is secure. Engineering is tracing Kron’s shipments.");
                        else if (session.CanLaunchMoon)
                            session.MeetVossAtOutpost();
                        else session.Notify("Dr. Voss: Welcome back. I'll review Kai's files. The evacuees can get food and medical care here.");
                    },
                    requiresFocus: false, useOnPress: true);
            }
        }

        void Repair(GameObject target) => MarsInvasion.RepairOutpostMaterials(target, convertedMaterials, ownedMaterials.Add);

        void OnDestroy()
        {
            foreach (var material in ownedMaterials) Destroy(material);
            if (vossAvatar) Destroy(vossAvatar);
        }
    }
}
