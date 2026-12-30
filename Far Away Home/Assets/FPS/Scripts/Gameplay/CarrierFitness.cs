using System;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal static class HelixFitnessEquipment
    {
        internal static void Strength(Vector3 at, Material fabric, Material metal, Material stone,
            Action<string, Vector3, Vector3, Material> part)
        {
            part("Exercise mat", at + new Vector3(0, .06f, 0), new Vector3(2f, .08f, 3f), fabric);
            foreach (int side in new[] { -1, 1 })
            {
                part("Dumbbell grip", at + new Vector3(side * .7f, .22f, 1f), new Vector3(.48f, .09f, .09f), metal);
                foreach (int end in new[] { -1, 1 })
                    part("Dumbbell weight", at + new Vector3(side * .7f + end * .23f, .22f, 1f),
                        new Vector3(.09f, .26f, .26f), stone);
            }
        }

        internal static void Cardio(Vector3 at, Material metal, Material fabric,
            Action<string, Vector3, Vector3, Material> part)
        {
            part("Treadmill belt", at + Vector3.up * .2f, new Vector3(1.4f, .3f, 3f), metal);
            part("Treadmill console", at + new Vector3(0f, 1.3f, -1f), new Vector3(1.35f, .2f, .4f), fabric);
        }
    }

    internal sealed class CarrierFitness : MonoBehaviour
    {
        Transform mat;
        MainHubFemaleSoldierCompanion companion;
        ResortHumanMotion exercise;
        MainHubCompanionAnimatorDriver driver;
        Unity.FPS.Gameplay.PlayerCharacterController player;
        float nextCheck, endAt;
        bool driverEnabled;

        internal void Install(Unity.FPS.Gameplay.PlayerCharacterController traveler)
        {
            player = traveler;
            mat = transform.Find("Companion exercise point");
            nextCheck = Time.time + 15f;
            if (!mat) return;

            var fabric = mat.GetComponentInChildren<Renderer>()?.sharedMaterial;
            var metal = transform.Find("Ceiling diffuser/Surface")?.GetComponent<Renderer>()?.sharedMaterial;
            if (!fabric || !metal) return;
            foreach (Transform child in transform)
                if (child.name.StartsWith("Treadmill") || child.name is "Weight" or "Weight bench" or "Weight shelf")
                    child.gameObject.SetActive(false);

            HelixFitnessEquipment.Strength(mat.localPosition, fabric, metal, fabric, BuildPart);
            HelixFitnessEquipment.Cardio(new Vector3(2.7f, 0f, -2.35f), metal, fabric, BuildPart);
        }

        void BuildPart(string label, Vector3 at, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.transform.SetParent(transform, false);
            part.transform.localPosition = at;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            if (label != "Treadmill belt") part.GetComponent<Collider>().enabled = false;
        }

        void Update()
        {
            if (!mat || !player) return;
            float distance = (player.transform.position - mat.position).sqrMagnitude;
            if (exercise)
            {
                if (Time.time >= endAt || distance > 196f || !companion || player.IsDead)
                {
                    if (companion && Time.time >= endAt) companion.RestoreStamina(12f);
                    EndExercise();
                }
                return;
            }
            if (Time.time < nextCheck || distance > 81f || PhotoMode.IsActive || DialogueCloseUp.IsActive) return;
            nextCheck = Time.time + 13f;
            foreach (var ally in FindObjectsByType<MainHubFemaleSoldierCompanion>())
            {
                if (!ally || !ally.isActiveAndEnabled || !MaximeVoice.IsMaxime(ally) ||
                    MarsInvasion.IsCarrierResident(ally.GetComponent<CompanionBedSleep>()) ||
                    (ally.transform.position - mat.position).sqrMagnitude > 23f ||
                    !ally.GetComponentInChildren<Animator>()) continue;

                companion = ally;
                driver = ally.GetComponent<MainHubCompanionAnimatorDriver>();
                driverEnabled = driver && driver.enabled;
                if (driverEnabled) driver.enabled = false;
                ally.ArriveWithPlayer(mat.position + Vector3.up * .1f, mat.rotation);
                ally.enabled = false;
                exercise = ally.gameObject.AddComponent<ResortHumanMotion>();
                exercise.Exercise = true;
                exercise.HandWeights = true;
                exercise.Phase = .7f;
                endAt = Time.time + 20f;
                return;
            }
        }

        void EndExercise()
        {
            if (exercise)
            {
                exercise.Restore();
                exercise.enabled = false;
                Destroy(exercise);
            }
            if (driver) driver.enabled = driverEnabled;
            if (companion) companion.enabled = true;
            exercise = null;
            companion = null;
            nextCheck = Time.time + 95f;
        }

        internal void Release() => EndExercise();
        void OnDisable() => EndExercise();
    }


    internal sealed class CarrierLeisure : MonoBehaviour
    {
        enum Activity { BridgeSeat, Arcade, Workout, Dance, Sleep }
        Transform interior, berth, seat, gym, recreation;
        CarrierRecreation lounge;
        CarrierSuiteAccess suiteAccess;
        CarrierPrivateSuite privateSuite;
        Unity.FPS.Gameplay.PlayerCharacterController player;
        MainHubFemaleSoldierCompanion companion;
        MainHubCompanionAnimatorDriver driver;
        Animator animator;
        ResortHumanMotion motion;
        ActivityClipPlayback sleep;
        HomeArcade arcade;
        Transform hips, leftFoot, rightFoot, bridgeAnchor;
        CompanionRinseMotion.Limb leftArm, rightArm;
        Vector3 activityAnchor, arcadeLeftContact, arcadeRightContact;
        Quaternion activityFacing;
        float startedAt, nextAt;
        Activity next;
        Activity? current;
        GameObject storedWeapon;
        bool driverEnabled, weaponWasVisible, animatorRootMotion, animatorWasEnabled;
        AnimatorCullingMode animatorCulling;
        SkinnedMeshRenderer[] bodyMeshes;
        bool[] updateOffscreen, bodyRenderingOff;

        internal void Install(Transform root, Unity.FPS.Gameplay.PlayerCharacterController traveler)
        {
            interior = root;
            player = traveler;
            privateSuite = CarrierPrivateSuite.Install(root, traveler);
            if (privateSuite) privateSuite.Leisure = this;
            suiteAccess = privateSuite ? privateSuite.Access : null;
            berth = privateSuite ? privateSuite.MaximeBerth : root.Find("Crew Beds/Bunk pad");
            seat = root.Find("Co-pilot seat collision");
            gym = root.Find("Fitness/Companion exercise point");
            recreation = root.Find("Recreation");
            if (recreation) lounge = recreation.GetComponent<CarrierRecreation>();
            if (seat)
            {
                bridgeAnchor = new GameObject("Co-pilot seating pose").transform;
                bridgeAnchor.SetParent(seat, false);
                bridgeAnchor.localPosition = new Vector3(0f, .09f, .07f);
            }
        }

        internal void StartLeisure(MainHubFemaleSoldierCompanion ally)
        {
            companion = ally;
            companion.gameObject.SetActive(true);
            companion.enabled = false;
            driver = ally.GetComponent<MainHubCompanionAnimatorDriver>();
            driverEnabled = driver && driver.enabled;
            if (driver) driver.enabled = false;
            PutWeaponAway();
            BindAvatar();
            if ((ally.transform.position - interior.position).sqrMagnitude > 10000f)
            {
                var arrival = interior.Find("Crew Arrival/Crew 1");
                if (arrival) ally.ArriveWithPlayer(arrival.position, arrival.rotation);
            }
            next = Activity.BridgeSeat;
            nextAt = Time.time + 3f;
        }

        bool BindAvatar()
        {
            if (animator) return animator.avatar && animator.avatar.isValid && animator.isHuman;
            var candidate = companion.GetComponentInChildren<Animator>();
            if (!candidate || !candidate.avatar || !candidate.avatar.isValid || !candidate.isHuman) return false;
            animator = candidate;
            animatorRootMotion = animator.applyRootMotion;
            animatorWasEnabled = animator.enabled;
            animatorCulling = animator.cullingMode;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bodyMeshes = companion.GetComponentsInChildren<SkinnedMeshRenderer>();
            updateOffscreen = new bool[bodyMeshes.Length];
            bodyRenderingOff = new bool[bodyMeshes.Length];
            for (int i = 0; i < bodyMeshes.Length; i++)
            {
                updateOffscreen[i] = bodyMeshes[i].updateWhenOffscreen;
                bodyRenderingOff[i] = bodyMeshes[i].forceRenderingOff;
                bodyMeshes[i].updateWhenOffscreen = true;
                if (bodyMeshes[i].enabled) bodyMeshes[i].forceRenderingOff = false;
            }
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            return true;
        }

        void PutWeaponAway()
        {
            var weapon = companion.VisibleWeapon;
            if (weapon != storedWeapon)
            {
                if (storedWeapon) storedWeapon.SetActive(weaponWasVisible);
                storedWeapon = weapon;
                weaponWasVisible = weapon && weapon.activeSelf;
            }
            if (storedWeapon && storedWeapon.activeSelf) storedWeapon.SetActive(false);
        }

        void Update()
        {
            if (!companion || !player) return;
            PutWeaponAway();
            if (privateSuite && privateSuite.IsHosting) return;
            if (player.IsDead || PhotoMode.IsActive || DialogueCloseUp.IsActive || Time.time < nextAt ||
                !BindAvatar()) return;

            var cabinet = recreation ? recreation.GetComponentInChildren<HomeArcade>() : null;
            var bedActivity = companion.GetComponent<CompanionBedSleep>();
            var sleepClip = bedActivity ? bedActivity.SleepingIdleClip : null;
            if (sleepClip && (!sleepClip.humanMotion || sleepClip.legacy)) sleepClip = null;
            int sleepState = Animator.StringToHash("Sleeping Idle");
            int danceState = Animator.StringToHash("Home Dance");
            Transform target = next switch
            {
                Activity.BridgeSeat => bridgeAnchor,
                Activity.Arcade => cabinet && cabinet.Display ? cabinet.transform : null,
                Activity.Workout => gym,
                Activity.Dance => lounge ? lounge.DanceFloor : null,
                _ => berth
            };
            bool unavailable = !target || (next == Activity.Arcade && HomeArcade.IsActive) ||
                (next == Activity.Sleep && (!hips || (!sleepClip && !animator.HasState(0, sleepState)))) ||
                (next == Activity.Dance && !animator.HasState(0, danceState));
            if (unavailable)
            {
                next = (Activity)(((int)next + 1) % 5);
                nextAt = Time.time + 1f;
                return;
            }

            Vector3 position = target.position;
            Quaternion rotation = target.rotation;
            if (next == Activity.Arcade)
            {
                Vector3 display = cabinet.Display.bounds.center;
                Vector3 outward = Vector3.ProjectOnPlane(cabinet.Display.transform.forward, Vector3.up).normalized;
                Vector3 intoRoom = recreation.position - display;
                if (outward.sqrMagnitude < .01f) outward = Vector3.ProjectOnPlane(intoRoom, Vector3.up).normalized;
                if (Vector3.Dot(outward, intoRoom) < 0f) outward = -outward;
                rotation = Quaternion.LookRotation(-outward);
                Vector3 right = rotation * Vector3.right;
                Vector3 controlDeck = display + outward * .28f - Vector3.up * .32f;
                arcadeLeftContact = controlDeck - right * .19f + Vector3.up * .07f;
                arcadeRightContact = controlDeck + right * .14f;

                float leftScore = float.PositiveInfinity, rightScore = float.PositiveInfinity;
                foreach (var mesh in cabinet.GetComponentsInChildren<MeshRenderer>())
                {
                    Bounds bounds = mesh.bounds;
                    if (Mathf.Max(bounds.size.x, bounds.size.z) > .20f ||
                        Mathf.Abs(bounds.center.y - controlDeck.y) > .25f) continue;
                    float side = Vector3.Dot(bounds.center - display, right);
                    float score = (bounds.center - controlDeck).sqrMagnitude;
                    Vector3 top = new(bounds.center.x, bounds.max.y, bounds.center.z);
                    if (side < -.07f && score < leftScore && bounds.size.y > .025f)
                    {
                        arcadeLeftContact = top;
                        leftScore = score;
                    }
                    if (side > .045f && score < rightScore && bounds.size.y < .10f)
                    {
                        arcadeRightContact = top;
                        rightScore = score;
                    }
                }
                if (cabinet.Joystick && cabinet.Joystick.IsChildOf(cabinet.transform))
                    arcadeLeftContact = cabinet.Joystick.position + cabinet.Joystick.up * .055f;

                position = (arcadeLeftContact + arcadeRightContact) * .5f + outward * .37f;
                position.y = recreation.position.y + .045f;
            }

            // Room changes happen off-camera. Keep the current activity if the player is watching.
            if (CanSee(companion.transform.position + Vector3.up) || CanSee(position + Vector3.up)) return;

            if (suiteAccess && suiteAccess.IsInside(companion.transform.position) != suiteAccess.IsInside(position))
            {
                bool inside = suiteAccess.IsInside(companion.transform.position);
                if (current.HasValue) StopPose();
                if (!suiteAccess.RequestAllyAccess(companion, inside)) return;
            }

            StopPose();
            companion.ArriveWithPlayer(position, rotation);
            activityAnchor = position;
            activityFacing = rotation;
            current = next;
            startedAt = Time.time;

            switch (next)
            {
                case Activity.BridgeSeat:
                    new MountedVehicleCrew().ApplyPose(animator, companion.transform, new VehicleSeatPose
                    {
                        Seat = bridgeAnchor, Lean = 4f,
                        LeftHand = new(-.175f, .085f, .30f), RightHand = new(.175f, .085f, .30f),
                        LeftFoot = new(-.18f, -.53f, .54f), RightFoot = new(.18f, -.53f, .54f)
                    }, restoreOnExit: true);
                    break;
                case Activity.Arcade:
                    arcade = cabinet;
                    arcade.CompanionPlaying = true;
                    leftArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperArm,
                        HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                    rightArm = new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperArm,
                        HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                    break;
                case Activity.Workout:
                    motion = companion.gameObject.AddComponent<ResortHumanMotion>();
                    motion.Exercise = true;
                    break;
                case Activity.Dance:
                    animator.Play(danceState, 0, 0f);
                    animator.Update(0f);
                    lounge.SetDanceMusic(true);
                    break;
                case Activity.Sleep:
                    activityAnchor += Vector3.up * .22f;
                    if (sleepClip)
                        sleep = new ActivityClipPlayback(animator, sleepClip);
                    else
                    {
                        animator.Play(sleepState, 0, 0f);
                        animator.Update(0f);
                    }
                    break;
            }
            nextAt = startedAt + (next == Activity.Sleep ? 46f : 24f);
            next = (Activity)(((int)next + 1) % 5);
        }

        void LateUpdate()
        {
            if (!companion || !animator || (privateSuite && privateSuite.IsHosting) ||
                PhotoMode.IsStaged(companion.GetComponent<CompanionBedSleep>())) return;
            if (current == Activity.BridgeSeat && hips && bridgeAnchor)
                companion.transform.position += bridgeAnchor.position - hips.position;
            else if (current == Activity.Sleep && hips)
            {
                companion.transform.SetPositionAndRotation(activityAnchor, activityFacing);
                sleep?.Sample(0, .35f);
                companion.transform.position += activityAnchor - hips.position;
            }
            else if (current is Activity.Arcade or Activity.Dance)
            {
                companion.transform.SetPositionAndRotation(activityAnchor, activityFacing);
                if (leftFoot && rightFoot)
                {
                    float lift = activityAnchor.y + .055f - Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                    companion.transform.position += Vector3.up * Mathf.Clamp(lift, -.45f, .45f);
                }
                if (arcade)
                {
                    leftArm?.Restore();
                    rightArm?.Restore();
                    Vector3 across = companion.transform.right;
                    Vector3 forward = companion.transform.forward;
                    leftArm?.Reach(arcadeLeftContact - forward * .055f + Vector3.up * .015f,
                        -across - Vector3.up, true, MountedVehicleCrew.HandOrientation(animator,
                            leftArm.End.Bone, true, forward, -Vector3.up));
                    rightArm?.Reach(arcadeRightContact - forward * .095f + Vector3.up * .04f,
                        across - Vector3.up, true, MountedVehicleCrew.HandOrientation(animator,
                            rightArm.End.Bone, false, forward, -Vector3.up));
                }
            }
        }

        bool CanSee(Vector3 position)
        {
            var view = player.PlayerCamera;
            if (!view) return false;
            var projected = view.WorldToViewportPoint(position);
            if (projected.z <= 0f || projected.x < -.08f || projected.x > 1.08f ||
                projected.y < -.12f || projected.y > 1.12f) return false;
            return !Physics.Linecast(view.transform.position, position, out var hit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(companion.transform);
        }

        void StopPose()
        {
            if (motion)
            {
                motion.Restore();
                motion.enabled = false;
                Destroy(motion);
            }
            motion = null;
            sleep?.Dispose();
            sleep = null;
            leftArm?.Restore();
            rightArm?.Restore();
            leftArm = rightArm = null;
            if (arcade) arcade.CompanionPlaying = false;
            arcade = null;
            if (current == Activity.Dance && lounge) lounge.SetDanceMusic(false);
            current = null;
            if (!animator || !animator.avatar || !animator.avatar.isValid) return;
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.Rebind();
            animator.Update(0f);
        }

        internal void PrepareSuiteArrival(MainHubFemaleSoldierCompanion ally)
        {
            if (companion == ally && current.HasValue) StopPose();
        }

        internal void Release(bool stow)
        {
            if (stow && privateSuite) privateSuite.EndVisit();
            StopPose();
            if (storedWeapon) storedWeapon.SetActive(weaponWasVisible);
            storedWeapon = null;
            if (bodyMeshes != null)
                for (int i = 0; i < bodyMeshes.Length; i++)
                    if (bodyMeshes[i])
                    {
                        bodyMeshes[i].updateWhenOffscreen = updateOffscreen[i];
                        bodyMeshes[i].forceRenderingOff = bodyRenderingOff[i];
                    }
            bodyMeshes = null;
            if (animator)
            {
                animator.applyRootMotion = animatorRootMotion;
                animator.cullingMode = animatorCulling;
                animator.enabled = animatorWasEnabled;
            }
            animator = null;
            if (driver) driver.enabled = driverEnabled;
            if (!companion) return;
            if (stow) MarsInvasion.StowCarrierResident(companion);
            else
            {
                var point = player.transform.position - player.transform.forward * 1.6f;
                if (Physics.Raycast(point + Vector3.up, Vector3.down, out var floor, 2.5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && floor.normal.y > .7f)
                    companion.ArriveWithPlayer(floor.point + Vector3.up * .05f, player.transform.rotation);
                companion.enabled = true;
            }
            companion = null;
        }

        void OnDisable()
        {
            if (companion) Release(stow: true);
        }
    }

}
