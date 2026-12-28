using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>A shared conversation shot using the existing player camera and its render stack.</summary>
    [DefaultExecutionOrder(250)]
    internal sealed class DialogueCloseUp : MonoBehaviour
    {
        static DialogueCloseUp active;
        readonly RaycastHit[] hits = new RaycastHit[16];
        Camera view;
        GameObject conversationHud;bool conversationHudWasActive;
        GameObject weaponCamera;
        bool weaponWasActive;
        Transform player;
        Transform subject;
        Transform head;
        Vector3 talkFront, talkOrigin, lastTalkPosition;
        Quaternion lastTalkRotation;
        bool followTalk, talkFramed;
        MonoBehaviour owner;
        Vector3 savedPosition;
        Quaternion savedRotation;
        float savedFov;
        float lean;
        bool interacting;
        bool shoulderTouch;
        bool fromBehind;
        CompanionMassageArea massageArea;
        Transform massageLeft;
        Transform massageRight;
        Transform massageTorso;
        Vector3 massageLocalForward, massageLocalUp;
        Transform shoulder;
        Vector3 headLocalRight, headLocalUp, headLocalForward;
        FarAwayHomeRealHands interactionHands;
        Transform jaw;
        Quaternion jawRest;
        Vector3 jawAxis;
        SkinnedMeshRenderer tongue;
        CompanionAudioLipSync lipSync;
        int extendShape, leftShape, rightShape, jawOpenShape;
        float extendRest, leftRest, rightRest, jawOpenRest;
        float mouthAmount, mouthTime;

        internal static bool HasInteraction => active && active.interacting;

        internal static bool IsActive => active;
        internal static float EyeDepth => active && active.head && active.view
            ? Mathf.Max(.35f,active.view.transform.InverseTransformPoint(active.head.position).z) : 1.8f;
        internal static bool OwnsView(Camera camera) => active && active.view == camera;
        internal static Vector3 ViewOrigin(Camera camera)
        {
            if (active && active.view == camera)
            {
                Transform parent = camera.transform.parent;
                return parent ? parent.TransformPoint(active.savedPosition) : active.savedPosition;
            }
            return camera.transform.position;
        }

        internal static bool Begin(MonoBehaviour owner, Transform actor, bool gesture = false,
            bool touchShoulder = false, bool showTongue = false, bool fromBehind = false,
            CompanionMassageArea massage = CompanionMassageArea.None)
        {
            if (!actor || active) return false;
            var weapons = FindAnyObjectByType<PlayerWeaponsManager>();
            var controller = weapons ? weapons.GetComponent<PlayerCharacterController>() : null;
            Camera camera = controller ? controller.PlayerCamera : null;
            if (!camera || !camera.isActiveAndEnabled || Camera.main != camera) return false;

            var shot = camera.GetComponent<DialogueCloseUp>();
            if (!shot) shot = camera.gameObject.AddComponent<DialogueCloseUp>();
            shot.view = camera;
            shot.owner = owner;
            shot.subject = actor;
            shot.head = null;
            shot.talkOrigin = actor.position;
            shot.talkFront = Vector3.ProjectOnPlane(camera.transform.position - actor.position, Vector3.up).normalized;
            shot.talkFramed = false;
            shot.followTalk = false;
            shot.shoulder = null;
            shot.interacting = gesture;
            shot.shoulderTouch = touchShoulder;
            shot.fromBehind = touchShoulder && fromBehind;
            shot.massageArea = massage;
            if (massage != CompanionMassageArea.None)
            {
                shot.fromBehind = fromBehind;
                shot.BindMassageTargets(actor);
            }
            shot.interactionHands = gesture ? camera.GetComponent<FarAwayHomeRealHands>() : null;
            shot.player = controller.transform;
            shot.savedPosition = camera.transform.localPosition;
            shot.savedRotation = camera.transform.localRotation;
            shot.savedFov = camera.fieldOfView;
            shot.weaponCamera = weapons.WeaponCamera ? weapons.WeaponCamera.gameObject : null;
            shot.weaponWasActive = shot.weaponCamera && shot.weaponCamera.activeSelf;
            if (shot.weaponWasActive) shot.weaponCamera.SetActive(false);
            shot.conversationHud=GameObject.Find("GameHUD");shot.conversationHudWasActive=shot.conversationHud&&shot.conversationHud.activeSelf;if(shot.conversationHud)shot.conversationHud.SetActive(false);
            shot.lean = 0f;
            active = shot;
            if (showTongue) shot.BindMouth(actor);
            return true;
        }

        internal static void SetLean(MonoBehaviour owner, float amount, float mouth = 0f, float time = 0f)
        {
            if (!active || active.owner != owner) return;
            active.lean = Mathf.Clamp01(amount);
            active.mouthAmount = Mathf.Clamp01(mouth);
            active.mouthTime = time;
        }

        internal static void End(MonoBehaviour owner)
        {
            if (active && active.owner == owner) active.Restore();
        }

        void BindMouth(Transform actor)
        {
            var animator = actor.GetComponentInChildren<Animator>();
            if (!animator || !animator.isHuman) return;
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = skin.sharedMesh;
                if (!mesh) continue;

                int customExtension = mesh.GetBlendShapeIndex("Kiss Tongue Extend");
                int builtInExtension = mesh.GetBlendShapeIndex("TongueOut");
                int builtInJaw = mesh.GetBlendShapeIndex("JawOpen");
                if (customExtension < 0 && (builtInExtension < 0 || builtInJaw < 0)) continue;

                jaw = customExtension >= 0 ? animator.GetBoneTransform(HumanBodyBones.Jaw) : null;
                if (!jaw && builtInJaw < 0) continue;

                tongue = skin;
                extendShape = customExtension >= 0 ? customExtension : builtInExtension;
                leftShape = mesh.GetBlendShapeIndex("Kiss Tongue Left");
                rightShape = mesh.GetBlendShapeIndex("Kiss Tongue Right");
                jawOpenShape = builtInJaw;
                break;
            }

            if (!tongue) return;
            lipSync = actor.GetComponent<CompanionAudioLipSync>();
            if (lipSync && lipSync.enabled) lipSync.enabled = false;
            else lipSync = null;

            extendRest = tongue.GetBlendShapeWeight(extendShape);
            leftRest = leftShape >= 0 ? tongue.GetBlendShapeWeight(leftShape) : 0f;
            rightRest = rightShape >= 0 ? tongue.GetBlendShapeWeight(rightShape) : 0f;
            jawOpenRest = jawOpenShape >= 0 ? tongue.GetBlendShapeWeight(jawOpenShape) : 0f;
            if (jaw)
            {
                jawRest = jaw.localRotation;
                jawAxis = jaw.InverseTransformDirection(actor.right);
            }
        }

        void UpdateMouth()
        {
            if (!tongue) return;
            float wave = Mathf.Sin(mouthTime * 7.5f);
            float extension = .87f + .13f * Mathf.Sin(mouthTime * 9f);
            if (jaw) jaw.localRotation = jawRest * Quaternion.AngleAxis(mouthAmount * 21f, jawAxis);
            else if (jawOpenShape >= 0)
                tongue.SetBlendShapeWeight(jawOpenShape, Mathf.Lerp(jawOpenRest, 65f, mouthAmount));
            tongue.SetBlendShapeWeight(extendShape, Mathf.Lerp(extendRest, 100f, mouthAmount * extension));
            if (leftShape >= 0) tongue.SetBlendShapeWeight(leftShape, Mathf.Lerp(leftRest, 100f, Mathf.Max(0f, -wave) * mouthAmount));
            if (rightShape >= 0) tongue.SetBlendShapeWeight(rightShape, Mathf.Lerp(rightRest, 100f, Mathf.Max(0f, wave) * mouthAmount));
        }

        void RestoreMouth()
        {
            if (tongue)
            {
                if (jaw) jaw.localRotation = jawRest;
                else if (jawOpenShape >= 0) tongue.SetBlendShapeWeight(jawOpenShape, jawOpenRest);
                tongue.SetBlendShapeWeight(extendShape, extendRest);
                if (leftShape >= 0) tongue.SetBlendShapeWeight(leftShape, leftRest);
                if (rightShape >= 0) tongue.SetBlendShapeWeight(rightShape, rightRest);
            }
            if (lipSync) lipSync.enabled = true;
            jaw = null;
            tongue = null;
            lipSync = null;
            mouthAmount = 0f;
            mouthTime = 0f;
        }

        void LateUpdate()
        {
            if (active != this) return;
            if (!subject || !owner || !owner.isActiveAndEnabled || Camera.main != view)
            {
                Restore();
                return;
            }

            if (massageArea != CompanionMassageArea.None)
            {
                FrameMassage();
                return;
            }

            if (!head)
            {
                var animator = subject.GetComponentInChildren<Animator>();
                if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
                {
                    head = animator.GetBoneTransform(HumanBodyBones.Head);
                    if (head)
                    {
                        headLocalRight = head.InverseTransformDirection(subject.right);
                        headLocalUp = head.InverseTransformDirection(subject.up);
                        headLocalForward = head.InverseTransformDirection(subject.forward);
                    }
                    if (shoulderTouch)
                        shoulder = animator.GetBoneTransform(fromBehind ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                }
            }

            Vector3 face = head ? head.position + Vector3.up * .04f : subject.position + Vector3.up * 1.58f;
            Vector3 look = face - Vector3.up * .12f;
            Vector3 front = Vector3.ProjectOnPlane(subject.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, front);
            Vector3 direction = fromBehind
                ? Vector3.ProjectOnPlane(player.position - subject.position, Vector3.up).normalized
                : (front + right * .15f).normalized;
            bool prisonConversation = owner is OrbitalPrisonWalkthrough;
            if (prisonConversation)
            {
                // Armored guard avatars can have an unusually low humanoid head pivot.
                // Use the visible body silhouette as a fallback for the helmet/eyes.
                float top = float.NegativeInfinity;
                foreach (var skin in subject.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (skin.enabled && !skin.forceRenderingOff) top = Mathf.Max(top, skin.bounds.max.y);
                if (!float.IsNegativeInfinity(top)) face.y = Mathf.Max(face.y, top - .18f);
            }
            bool streetConversation = owner is LivingWorld.FAHLivingWorldInteraction && !interacting;
            if (streetConversation)
            {
                if (!followTalk && (subject.position - talkOrigin).sqrMagnitude > .35f * .35f)
                    followTalk = true;
                direction = followTalk ? front : talkFront;
                if (direction.sqrMagnitude < .01f) direction = front;
            }
            float distance = ClearDistance(face, direction);
            if (!streetConversation && distance < .66f)
            {
                direction = fromBehind ? -front : (front - right * .65f).normalized;
                distance = ClearDistance(face, direction);
            }
            if (distance < .42f)
            {
                if (streetConversation)
                {
                    if (talkFramed) view.transform.SetPositionAndRotation(lastTalkPosition, lastTalkRotation);
                    return;
                }
                if (prisonConversation)
                {
                    // Keep the first-person position when there is no room for a close-up.
                    FramePrisonGuard(ViewOrigin(view), face, savedFov);
                    return;
                }
                Restore();
                return;
            }

            if (interacting) distance = Mathf.Min(distance, 0.95f);
            float nearDistance = shoulderTouch ? 0.44f : 0.35f;
            Vector3 position = face + direction * Mathf.Lerp(distance, Mathf.Min(distance, nearDistance), lean);
            if (prisonConversation)
            {
                FramePrisonGuard(position, face, 44f);
                return;
            }
            if (shoulderTouch && shoulder)
            {
                position -= Vector3.up * (.17f * lean);
                look = Vector3.Lerp(look, Vector3.Lerp(face, shoulder.position, .74f), lean);
            }
            if(!interacting&&owner is CompanionBedSleep)look-=right*.24f;
            Quaternion rotation = Quaternion.LookRotation(look - position, Vector3.up);
            if (streetConversation && talkFramed)
            {
                float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
                position = Vector3.Lerp(lastTalkPosition, position, blend);
                rotation = Quaternion.Slerp(lastTalkRotation, rotation, blend);
            }
            view.transform.SetPositionAndRotation(position, rotation);
            talkFramed = true;
            lastTalkPosition = position;
            lastTalkRotation = rotation;
            view.fieldOfView = interacting ? Mathf.Lerp(51f, 42f, mouthAmount) : 35f;
            UpdateMouth();
            if (interactionHands != null) PoseHands(direction, face);
        }

        void FramePrisonGuard(Vector3 cameraPosition, Vector3 face, float fov)
        {
            // Frame the eyes above the dialogue choices at the bottom of the screen.
            Vector3 toFace = face - cameraPosition;
            if (toFace.sqrMagnitude < .001f) return;
            float pitch = Mathf.Atan(.27f * Mathf.Tan(fov * .5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.LookRotation(toFace, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
            view.transform.SetPositionAndRotation(cameraPosition, rotation);
            view.fieldOfView = fov;
        }

        void PoseHands(Vector3 direction, Vector3 face)
        {
            Vector3 up = head ? head.TransformDirection(headLocalUp) : subject.up;
            Vector3 forward = head ? head.TransformDirection(headLocalForward) : subject.forward;
            Vector3 side = head ? head.TransformDirection(headLocalRight) : subject.right;
            if (Vector3.Dot(side, view.transform.right) < 0f) side = -side;
            Vector3 center = (head ? head.position : face) - up * .045f + forward * .01f;
            Vector3 leftTarget = center - side * .155f;
            Vector3 rightTarget = center + side * .155f;
            Vector3 leftPalm = side + forward * .20f;
            Vector3 rightPalm = -side + forward * .20f;
            Vector3 fingers = up - forward * .30f;
            if (shoulderTouch)
            {
                rightTarget = shoulder
                    ? shoulder.position + direction * .065f + subject.up * .065f
                    : center + side * .20f - subject.up * .21f;
                rightPalm = -subject.up - direction * .15f;
                fingers = -direction;
            }

            float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .77f, lean));
            interactionHands.PoseInteraction(leftTarget, rightTarget, reach, !shoulderTouch, leftPalm, rightPalm, fingers);
        }

        void BindMassageTargets(Transform actor)
        {
            massageLeft = null;
            massageRight = null;
            massageTorso = null;
            var animator = actor.GetComponentInChildren<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman) return;
            massageTorso = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (massageTorso)
            {
                massageLocalForward = massageTorso.InverseTransformDirection(actor.forward);
                massageLocalUp = massageTorso.InverseTransformDirection(actor.up);
            }
            var (left, right) = massageArea switch
            {
                CompanionMassageArea.Head => (HumanBodyBones.Head, HumanBodyBones.Neck),
                CompanionMassageArea.Shoulders => (HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
                CompanionMassageArea.UpperBack => (HumanBodyBones.Chest, HumanBodyBones.Chest),
                CompanionMassageArea.LowerBack => (HumanBodyBones.Spine, HumanBodyBones.Spine),
                CompanionMassageArea.Arms => (HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm),
                CompanionMassageArea.Hands => (HumanBodyBones.LeftHand, HumanBodyBones.RightHand),
                CompanionMassageArea.Legs => (HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg),
                _ => (HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot)
            };
            massageLeft = animator.GetBoneTransform(left);
            massageRight = animator.GetBoneTransform(right);
        }

        void FrameMassage()
        {
            Vector3 up = massageTorso ? massageTorso.TransformDirection(massageLocalUp) : subject.up;
            Vector3 forward = massageTorso ? massageTorso.TransformDirection(massageLocalForward) : subject.forward;
            if (fromBehind) forward = -forward;
            Vector3 side = Vector3.Cross(up, forward).normalized;
            float defaultHeight = massageArea switch
            {
                CompanionMassageArea.Head => 1.55f,
                CompanionMassageArea.Shoulders => 1.36f,
                CompanionMassageArea.UpperBack => 1.26f,
                CompanionMassageArea.LowerBack => 1.03f,
                CompanionMassageArea.Hands => .83f,
                CompanionMassageArea.Legs => .47f,
                CompanionMassageArea.Feet => .12f,
                _ => 1.02f
            };
            Vector3 center = subject.position + Vector3.up * defaultHeight;
            if (massageLeft && massageRight) center = (massageLeft.position + massageRight.position) * .5f;

            bool across = massageArea == CompanionMassageArea.Head || massageArea == CompanionMassageArea.UpperBack ||
                          massageArea == CompanionMassageArea.LowerBack || !massageLeft || !massageRight;
            Vector3 rightPoint = across ? center + side * .105f : massageRight.position;
            Vector3 leftPoint = across ? center - side * .105f : massageLeft.position;
            if (Vector3.Dot(rightPoint - leftPoint, side) < 0f)
                (leftPoint, rightPoint) = (rightPoint, leftPoint);

            Vector3 direction = (forward + Vector3.up * .24f).normalized;
            float clearance = ClearDistance(center, direction);
            if (clearance < .55f)
            {
                direction = (forward + side * .68f + Vector3.up * .24f).normalized;
                clearance = ClearDistance(center, direction);
            }
            if (clearance < .42f)
            {
                Restore();
                return;
            }

            float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .75f, lean));
            Vector3 position = center + direction * Mathf.Min(clearance, Mathf.Lerp(.92f, .65f, reach));
            view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(center - position, Vector3.up));
            view.fieldOfView = 55f;
            if (interactionHands != null)
            {
                float pressure = Mathf.Sin(mouthTime * 9f) * .033f * reach;
                float offset = massageArea == CompanionMassageArea.UpperBack || massageArea == CompanionMassageArea.LowerBack
                    ? .13f : .07f;
                bool shoulders = massageArea == CompanionMassageArea.Shoulders;
                Vector3 palm = shoulders ? -up - forward * .20f : -forward;
                Vector3 fingers = shoulders ? -forward + up * .15f : up;
                Vector3 wristOffset = shoulders ? up * .065f : Vector3.zero;
                interactionHands.PoseInteraction(leftPoint + forward * (offset + pressure) + wristOffset,
                    rightPoint + forward * (offset - pressure) + wristOffset, reach, true, palm, palm, fingers);
            }
            if (owner is CompanionBedSleep companion)
                companion.FrameShowerItem(rightPoint, forward, side, reach, mouthTime);
        }

        float ClearDistance(Vector3 origin, Vector3 direction)
        {
            const float desired = 1.55f;
            int count = Physics.SphereCastNonAlloc(origin, .13f, direction, hits, desired,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float distance = desired;
            for (int i = 0; i < count; i++)
            {
                Transform hit = hits[i].transform;
                if (hit.IsChildOf(subject) || (player && hit.IsChildOf(player))) continue;
                distance = Mathf.Min(distance, hits[i].distance - .05f);
            }
            return distance;
        }

        void OnDisable()
        {
            if (active == this) Restore();
        }

        void Restore()
        {
            if(conversationHud)conversationHud.SetActive(conversationHudWasActive);conversationHud=null;
            active = null;
            RestoreMouth();
            if (interactionHands != null) interactionHands.HideInteraction();
            interactionHands = null;
            massageArea = CompanionMassageArea.None;
            massageLeft = null;
            massageRight = null;
            if (view)
            {
                view.transform.localPosition = savedPosition;
                view.transform.localRotation = savedRotation;
                view.fieldOfView = savedFov;
            }
            if (weaponCamera && weaponWasActive) weaponCamera.SetActive(true);
            subject = null;
            head = null;
            owner = null;
        }
    }
}
