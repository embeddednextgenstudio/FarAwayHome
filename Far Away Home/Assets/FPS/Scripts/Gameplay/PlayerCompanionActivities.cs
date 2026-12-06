using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    [RequireComponent(typeof(PlayerCharacterController))]
    public sealed class PlayerCompanionActivities : MonoBehaviour
    {
        public GameObject Avatar;
        public AnimationClip SeatedClip, SleepClip;
        enum Activity { None, Dance, Sit, Sleep, SoloSleep }

        internal static bool IsActive { get; private set; }
        readonly List<AnimatorClipInfo> clips = new();
        readonly RaycastHit[] cameraHits = new RaycastHit[12];
        float nextPrompt;
        string prompt;
        Transform bedInteraction;
        bool bedNearby;
        Vector3 bedHeadDirection;
        bool Sleeping => current is Activity.Sleep or Activity.SoloSleep;
        PlayerCharacterController player;
        PlayerInputHandler input;
        PlayerWeaponsManager playerWeapons;
        Health playerHealth;
        float lastDamageAt = float.NegativeInfinity;
        internal bool CanUseLeisure => player && !player.IsDead && !MarsInvasion.CapturesInput &&
            !MarsInvasion.PreventsRest(transform.position) && Time.time - lastDamageAt > 6f &&
            (!playerWeapons || Time.time - playerWeapons.LastFiredAt > 4f);
        Camera view;
        CompanionBedSleep ally;
        Activity current;
        GameObject visual, weapons;
        Animator animator, allyAnimator;
        Transform hips;
        Transform head;
        CompanionRinseMotion.Limb leftLeg, rightLeg;
        bool floorSit;
        float floorHeight;
        static readonly float[] CameraYawOptions = { 0f, -45f, 45f, -90f, 90f, 180f };
        Vector3 anchor, cameraPosition, returnPosition;
        Quaternion facing, cameraRotation;
        bool weaponsVisible, playerEnabled;
        float enteredAt;
        PlayableGraph graph;
        AnimationClip currentClip;
        AnimationClipPlayable motion;

        void Awake()
        {
            player = GetComponent<PlayerCharacterController>();
            input = GetComponent<PlayerInputHandler>();
            playerWeapons = GetComponent<PlayerWeaponsManager>();
            playerHealth = GetComponent<Health>();
            if (playerHealth) playerHealth.OnDamaged += OnPlayerDamaged;
            view = player.PlayerCamera;
            if (input)
            {
                bedInteraction = new GameObject("Player sleep interaction").transform;
                bedInteraction.SetParent(transform, false);
                input.RegisterContextInteraction(this, bedInteraction, "Sleep", 2.2f, 20,
                    () => bedNearby && CanStartSoloSleep(), StartSoloSleep, requiresFocus: false);
            }
        }

        void Update()
        {
            if ((RoseyKissCutscene.IsActive || LakeRaceIntroduction.IsActive) || PhotoMode.CapturesInput || LeisureVenue.IsActive || HomeArcade.IsActive) return;
            var k = Keyboard.current;
            var pad = Gamepad.current;
            bool dance = k?.jKey.wasPressedThisFrame == true;
            bool sit = k?.kKey.wasPressedThisFrame == true;
            bool sleep = k?.uKey.wasPressedThisFrame == true;
            if (!CanUseLeisure)
            {
                prompt = null;
                bedNearby = false;
                if (current != Activity.None) Stop();
                return;
            }
            if (current != Activity.None)
            {
                if (player.IsDead || dance || sit || sleep ||
                    (pad != null && pad.buttonEast.wasPressedThisFrame) || (current != Activity.SoloSleep && !ally) ||
                    (current == Activity.Dance && !IsDancing(allyAnimator))) { Stop(); return; }
                if (current != Activity.Dance) player.RecoverFromCompanionRest(Time.deltaTime, Sleeping);
                return;
            }
            if (Time.unscaledTime >= nextPrompt)
            {
                nextPrompt = Time.unscaledTime + .5f;
                var nearby = FindNearbyAlly();
                prompt = nearby ? (IsDancing(nearby.GetComponent<Animator>()) ? "J · Dance together    " : "") +
                    "K · Sit and rest" + (nearby.IsInHomeBed ? "    U · Sleep beside ally" : "") : null;
                bedNearby = false;
                if (CanStartSoloSleep() && TryFindSoloBed(out _, out _, out var interactionPoint))
                {
                    bedNearby = true;
                    bedInteraction.position = interactionPoint;
                }
            }
            if ((!dance && !sit && !sleep) || !input || !input.CanProcessInput() || player.IsDead ||
                DialogueCloseUp.IsActive || CompanionBedSleep.IsRomanceActive) return;
            if (sleep && !dance && !sit && !(FindNearbyAlly() is { IsInHomeBed: true }))
                StartSoloSleep();
            else StartActivity(dance ? Activity.Dance : sit ? Activity.Sit : Activity.Sleep);
        }

        bool CanStartSoloSleep() => current == Activity.None && CanUseLeisure && bedInteraction && Avatar && SleepClip &&
            player.isActiveAndEnabled && player.IsGrounded && !player.PickupSeat && !player.IsSwimming &&
            view && view.isActiveAndEnabled && !FieldTerminal.CapturesInput && !PhotoMode.CapturesInput &&
            !DialogueCloseUp.IsActive && !CompanionBedSleep.IsRomanceActive && !RoseyKissCutscene.IsActive &&
            !LakeRaceIntroduction.IsActive && !LeisureVenue.IsActive && !HomeArcade.IsActive;

        void StartSoloSleep()
        {
            if (!CanStartSoloSleep() || !TryFindSoloBed(out anchor, out bedHeadDirection, out _)) return;
            ally = null;
            allyAnimator = null;
            floorSit = false;
            facing = Quaternion.LookRotation(bedHeadDirection);
            BeginActivity(Activity.SoloSleep);
        }

        bool TryFindSoloBed(out Vector3 sleepAnchor, out Vector3 headDirection, out Vector3 interactionPoint)
        {
            Vector3 position = transform.position;
            Vector3 approach = default, target = default, direction = default;
            float best = 2.05f * 2.05f;
            foreach (var bed in GameObject.FindGameObjectsWithTag("bed"))
            {
                if (bed.scene != gameObject.scene) continue;
                Consider(bed.transform, bed.GetComponentInChildren<BoxCollider>(), bed.transform.Find("SleepPoint"));
            }
            foreach (var resident in CompanionBedSleep.ActiveResidents)
            {
                if (!resident || resident.gameObject.scene != gameObject.scene || resident.IsInHomeBed) continue;
                var mattress = resident.ActivityMattress;
                if (mattress && mattress.gameObject.activeInHierarchy)
                    Consider(mattress.transform, mattress, null);
            }

            sleepAnchor = target;
            headDirection = direction;
            interactionPoint = approach;
            return direction.sqrMagnitude > .001f;

            void Consider(Transform bed, BoxCollider mattress, Transform point)
            {
                Vector3 contact = mattress ? mattress.ClosestPoint(position) : point ? point.position : bed.position;
                float distance = (contact - position).sqrMagnitude;
                if (distance >= best) return;
                Vector3 center = point ? point.position : mattress
                    ? mattress.transform.TransformPoint(mattress.center + Vector3.up * (mattress.size.y * .5f))
                    : bed.position;
                foreach (var resident in CompanionBedSleep.ActiveResidents)
                    if (resident && resident.IsInHomeBed &&
                        (resident.ActivityMattress == mattress && mattress ||
                            (resident.transform.position - center).sqrMagnitude < 1.7f * 1.7f)) return;
                Vector3 forward = point ? point.forward : mattress && mattress.size.x > mattress.size.z ? bed.right : bed.forward;
                forward = Vector3.ProjectOnPlane(forward, Vector3.up);
                if (forward.sqrMagnitude <= .001f) return;
                best = distance;
                approach = contact;
                target = center + Vector3.up * .20f;
                direction = forward;
            }
        }

        CompanionBedSleep FindNearbyAlly()
        {
            var candidate = CompanionBedSleep.CommandOwner;
            if (Near(candidate)) return candidate;
            CompanionBedSleep nearest = null;
            float distance = 16f;
            foreach (var companion in FindObjectsByType<CompanionBedSleep>())
            {
                if (!Near(companion)) continue;
                float candidateDistance = (companion.transform.position - transform.position).sqrMagnitude;
                if (candidateDistance >= distance) continue;
                distance = candidateDistance;
                nearest = companion;
            }
            return nearest;
        }

        internal void StartCompanionRest() => StartActivity(Activity.Sit);
        internal void StartCompanionDance() => StartActivity(Activity.Dance);
        internal void StartCompanionSleep() => StartActivity(Activity.Sleep);

        void StartActivity(Activity activity)
        {
            if (!CanUseLeisure || current != Activity.None || !Avatar || !view || !view.isActiveAndEnabled) return;
            ally = FindNearbyAlly();
            if (!ally) return;
            allyAnimator = ally.GetComponent<Animator>();
            if (activity == Activity.Dance && !IsDancing(allyAnimator)) return;
            if (activity == Activity.Sleep && (!SleepClip || !ally.IsInHomeBed)) return;
            if (activity == Activity.Sit && !SeatedClip) return;

            BoxCollider bed = ally.ActivityMattress;
            facing = Quaternion.Euler(0f, ally.transform.eulerAngles.y, 0f);
            anchor = transform.position;
            floorSit = false;
            if (activity == Activity.Sleep && bed)
            {
                Vector3 right = bed.transform.right;
                Transform allyHips = allyAnimator.GetBoneTransform(HumanBodyBones.Hips);
                Vector3 allyPosition = allyHips ? allyHips.position : ally.transform.position;
                float lane = Vector3.Dot(allyPosition - bed.bounds.center,right);
                float side = lane >= 0f ? -1f : 1f;
                Vector3 bedCenter = bed.bounds.center + right * (.47f * side);
                ally.SetSharedSleepShift(right * Mathf.Clamp(-side * .37f-lane,-.38f,.38f));
                float depth = allyHips ? Mathf.Clamp(allyHips.position.z, bed.bounds.min.z+.65f, bed.bounds.max.z-.65f) : bedCenter.z;
                anchor = new Vector3(bedCenter.x, bed.bounds.max.y + .20f, depth);
            }
            else if (activity == Activity.Sleep) return;
            else if (activity == Activity.Sit && bed && ally.IsInSeatedPose)
            {
                var bounds = bed.bounds;
                float side = ally.transform.position.x >= bounds.center.x ? -1f : 1f;
                anchor = new Vector3(bounds.center.x + .53f * side, bounds.max.y + .20f, bounds.min.z + .015f);
            }
            else if (activity == Activity.Sit)
            {
                floorSit = true;
                anchor = MountedVehicleCrew.Ground(ally.transform, anchor, transform);
                floorHeight = anchor.y;
                anchor.y += .18f;
            }
            else
            {
                Vector3 offset = transform.position - ally.transform.position;
                if (offset.sqrMagnitude < 1.3f * 1.3f) anchor = ally.transform.position + ally.transform.right * 1.45f;
                anchor = MountedVehicleCrew.Ground(ally.transform, anchor, transform);
            }

            BeginActivity(activity);
        }

        void BeginActivity(Activity activity)
        {
            current = activity;
            IsActive = true;
            enteredAt = Time.unscaledTime;
            returnPosition = transform.position;
            cameraPosition = view.transform.localPosition;
            cameraRotation = view.transform.localRotation;
            playerEnabled = player.enabled;
            player.enabled = false;
            var manager = GetComponent<PlayerWeaponsManager>();
            weapons = manager && manager.WeaponCamera ? manager.WeaponCamera.gameObject : null;
            weaponsVisible = weapons && weapons.activeSelf;
            if (weaponsVisible) weapons.SetActive(false);
            visual = Instantiate(Avatar, anchor, facing);
            HeroCelLighting.Attach(visual);
            visual.name = "Third-person player activity";
        }

        bool Near(CompanionBedSleep candidate) => candidate && candidate.isActiveAndEnabled &&
            candidate.HasCommandFocus && !candidate.VehicleSeated && !candidate.IsSeparated && !candidate.ActivityMenuOpen &&
            (candidate.transform.position - transform.position).sqrMagnitude <= 16f;

        internal static bool IsDancing(Animator candidate) => candidate && candidate.isInitialized &&
            candidate.GetCurrentAnimatorStateInfo(0).IsName("Home Dance");

        void LateUpdate()
        {
            if (current == Activity.None || !visual || PhotoMode.IsActive) return;
            if (!animator) animator = visual.GetComponentInChildren<Animator>();
            if (animator && animator.isHuman && animator.avatar && animator.avatar.isValid)
            {
                animator.applyRootMotion = false;
                var clip = Sleeping ? SleepClip : SeatedClip;
                float cycle = 0f;
                if (current == Activity.Dance)
                {
                    allyAnimator.GetCurrentAnimatorClipInfo(0, clips);
                    clip = clips.Count > 0 ? clips[0].clip : null;
                    cycle = allyAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                }
                if (clip && clip != currentClip) Play(clip, cycle);
                if (graph.IsValid())
                {
                    if (current == Activity.Dance && clip)
                        motion.SetTime(Mathf.Repeat(cycle,1f) * clip.length);
                    if (hips && current != Activity.Dance)
                    {
                        if (Sleeping) AlignSleepDirection();
                        visual.transform.position += anchor - hips.position;
                        if (floorSit)
                        {
                            GroundRestFoot(leftLeg, -visual.transform.right);
                            GroundRestFoot(rightLeg, visual.transform.right);
                        }
                    }
                    else visual.transform.SetPositionAndRotation(anchor,facing);
                }
            }
            else if (Time.unscaledTime - enteredAt > 7f) { Stop(); return; }

            Vector3 focus = anchor + Vector3.up * (current == Activity.Dance ? .98f :
                Sleeping ? .32f : .40f);
            Vector3 position = FindActivityCamera(focus);
            view.transform.SetPositionAndRotation(position,Quaternion.LookRotation(focus-position));
        }

        Vector3 FindActivityCamera(Vector3 focus)
        {
            Vector3 initial = facing * new Vector3(2.15f, 1.42f, 2.7f);
            Vector3 best = focus + initial;
            float bestClearance = 0f;
            foreach (float yaw in CameraYawOptions)
            {
                Vector3 offset = Quaternion.Euler(0f,yaw,0f) * initial;
                Vector3 direction = offset.normalized;
                float clearance = offset.magnitude;
                int hits = Physics.SphereCastNonAlloc(focus,.18f,direction,cameraHits,clearance,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                for (int i=0;i<hits;i++)
                {
                    var hit = cameraHits[i];
                    if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(ally.transform) ||
                        hit.transform.IsChildOf(visual.transform)) continue;
                    clearance = Mathf.Min(clearance, Mathf.Max(.15f,hit.distance-.20f));
                }
                if (clearance <= bestClearance) continue;
                bestClearance = clearance;
                best = focus + direction * clearance;
                if (clearance > 2.65f) break;
            }

            if (bestClearance >= 1.5f) return best;
            Vector3 original = view.transform.parent ? view.transform.parent.TransformPoint(cameraPosition) : cameraPosition;
            return Vector3.Distance(original,focus) >= 1.5f ? original : best;
        }

        void AlignSleepDirection()
        {
            if (!head || !hips) return;
            Vector3 direction = bedHeadDirection;
            if (current == Activity.Sleep)
            {
                if (!allyAnimator || !allyAnimator.isHuman) return;
                var allyHead = allyAnimator.GetBoneTransform(HumanBodyBones.Head);
                var allyHips = allyAnimator.GetBoneTransform(HumanBodyBones.Hips);
                if (!allyHead || !allyHips) return;
                direction = Vector3.ProjectOnPlane(allyHead.position - allyHips.position, Vector3.up);
            }
            Vector3 mine = Vector3.ProjectOnPlane(head.position - hips.position, Vector3.up);
            if (mine.sqrMagnitude < .06f || direction.sqrMagnitude < .06f) return;
            facing = Quaternion.AngleAxis(Vector3.SignedAngle(mine, direction, Vector3.up), Vector3.up) * visual.transform.rotation;
            visual.transform.rotation = facing;
        }

        void GroundRestFoot(CompanionRinseMotion.Limb leg, Vector3 outward)
        {
            if (leg == null || !leg.End.Bone) return;
            leg.Restore();
            Vector3 foot = leg.End.Bone.position;
            if (foot.y < floorHeight + .061f)
                leg.Reach(new Vector3(foot.x,floorHeight+.061f,foot.z),outward+Vector3.up,true);
        }

        void Play(AnimationClip clip, float cycle)
        {
            if (graph.IsValid()) graph.Destroy();
            graph = PlayableGraph.Create("Player companion activity");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            motion = AnimationClipPlayable.Create(graph,clip);
            motion.SetApplyFootIK(false);
            motion.SetTime(Mathf.Repeat(cycle,1f) * clip.length);
            if (current == Activity.Dance || current == Activity.Sit) motion.SetSpeed(0f);
            animator.fireEvents = false;
            MountedVehicleCrew.ConfigurePlayerVisual(visual);
            var output = AnimationPlayableOutput.Create(graph,"Activity",animator);
            output.SetSourcePlayable(motion);
            currentClip = clip;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (floorSit)
            {
                leftLeg = new CompanionRinseMotion.Limb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
                rightLeg = new CompanionRinseMotion.Limb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            }
            graph.Play();
            graph.Evaluate(0f);
        }

        internal void EndForRecovery() => Stop();

        void Stop()
        {
            if (current == Activity.None) return;
            if (current == Activity.Sleep && ally) ally.SetSharedSleepShift(Vector3.zero);
            current = Activity.None;
            IsActive = false;
            if (graph.IsValid()) graph.Destroy();
            if (visual) Destroy(visual);
            animator = null;
            hips = head = null;
            leftLeg = rightLeg = null;
            currentClip = null;
            if (view) view.transform.SetLocalPositionAndRotation(cameraPosition,cameraRotation);
            if (weaponsVisible && weapons) weapons.SetActive(true);
            transform.position = returnPosition;
            if (player) player.enabled = playerEnabled;
        }

        void OnPlayerDamaged(float amount, GameObject source) => lastDamageAt = Time.time;

        void OnDisable() => Stop();
        void OnDestroy()
        {
            if (playerHealth) playerHealth.OnDamaged -= OnPlayerDamaged;
        }

        void OnGUI()
        {
            if ((RoseyKissCutscene.IsActive || LakeRaceIntroduction.IsActive) || PhotoMode.IsActive || DialogueCloseUp.IsActive || HomePoolGame.IsAnyActive || !view || !view.isActiveAndEnabled) return;
            if (current == Activity.None && bedNearby && CanStartSoloSleep() && input.OwnsContextInteraction(this))
            {
                string key = input.BindingName(UnifiedControl.Interact, input.UsesGamepad);
                GUI.Box(new Rect((Screen.width - 320f) * .5f, Screen.height - 88f, 320f, 30f),
                    input.UsesGamepad ? $"{key} · Sleep" : $"{key} / U · Sleep");
            }
            else if (current == Activity.None && !string.IsNullOrEmpty(prompt) && !FieldTerminal.CapturesInput)
                GUI.Box(new Rect((Screen.width-630f)*.5f, Screen.height-88f,630f,30f), prompt);
            else if (current != Activity.None)
                GUI.Box(new Rect((Screen.width-350f)*.5f, Screen.height-88f,350f,30f),
                    Sleeping ? "U / Xbox B · Wake up" : "J / K / U or Xbox B · Finish");
        }
    }
}
