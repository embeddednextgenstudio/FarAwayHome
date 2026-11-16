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
        GameObject weaponCamera;
        bool weaponWasActive;
        Transform player;
        Transform subject;
        Transform head;
        MonoBehaviour owner;
        Vector3 savedPosition;
        Quaternion savedRotation;
        float savedFov;
        float lean;
        bool interacting;
        bool shoulderTouch;
        Transform shoulder;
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
        internal static Vector3 ViewOrigin(Camera camera)
        {
            if (active && active.view == camera)
            {
                Transform parent = camera.transform.parent;
                return parent ? parent.TransformPoint(active.savedPosition) : active.savedPosition;
            }
            return camera.transform.position;
        }

        internal static bool Begin(MonoBehaviour owner, Transform actor, bool gesture = false, bool touchShoulder = false, bool showTongue = false)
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
            shot.shoulder = null;
            shot.interacting = gesture;
            shot.shoulderTouch = touchShoulder;
            shot.interactionHands = gesture ? camera.GetComponent<FarAwayHomeRealHands>() : null;
            shot.player = controller.transform;
            shot.savedPosition = camera.transform.localPosition;
            shot.savedRotation = camera.transform.localRotation;
            shot.savedFov = camera.fieldOfView;
            shot.weaponCamera = weapons.WeaponCamera ? weapons.WeaponCamera.gameObject : null;
            shot.weaponWasActive = shot.weaponCamera && shot.weaponCamera.activeSelf;
            if (shot.weaponWasActive) shot.weaponCamera.SetActive(false);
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

            if (!head)
            {
                var animator = subject.GetComponentInChildren<Animator>();
                if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
                {
                    head = animator.GetBoneTransform(HumanBodyBones.Head);
                    if (shoulderTouch) shoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                }
            }

            Vector3 face = head ? head.position + Vector3.up * .04f : subject.position + Vector3.up * 1.58f;
            Vector3 look = face - Vector3.up * .12f;
            Vector3 front = Vector3.ProjectOnPlane(subject.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, front);
            Vector3 direction = (front + right * .15f).normalized;
            float distance = ClearDistance(face, direction);
            if (distance < .66f)
            {
                direction = (front - right * .65f).normalized;
                distance = ClearDistance(face, direction);
            }
            if (distance < .42f)
            {
                Restore();
                return;
            }

            if (interacting) distance = Mathf.Min(distance, 0.95f);
            float nearDistance = shoulderTouch ? 0.44f : 0.35f;
            Vector3 position = face + direction * Mathf.Lerp(distance, Mathf.Min(distance, nearDistance), lean);
            if (shoulderTouch && shoulder)
            {
                position -= Vector3.up * (.17f * lean);
                look = Vector3.Lerp(look, Vector3.Lerp(face, shoulder.position, .74f), lean);
            }
            view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position, Vector3.up));
            view.fieldOfView = interacting ? Mathf.Lerp(51f, 42f, mouthAmount) : 35f;
            UpdateMouth();
            if (interactionHands != null) PoseHands(direction, face);
        }

        void PoseHands(Vector3 direction, Vector3 face)
        {
            Vector3 right = view.transform.right;
            Vector3 chin = face - Vector3.up * .095f;
            Vector3 leftTarget = chin - right * .115f + direction * .035f;
            Vector3 rightTarget = chin + right * .115f + direction * .035f;
            if (shoulderTouch)
            {
                rightTarget = shoulder
                    ? shoulder.position + direction * .052f + Vector3.up * .035f
                    : chin + right * .17f - Vector3.up * .19f;
            }

            float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .77f, lean));
            interactionHands.PoseInteraction(leftTarget, rightTarget, reach, !shoulderTouch);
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
            active = null;
            RestoreMouth();
            if (interactionHands != null) interactionHands.HideInteraction();
            interactionHands = null;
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
