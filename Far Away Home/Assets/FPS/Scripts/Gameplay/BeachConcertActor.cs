using UnityEngine;

namespace FarAwayHome.Gameplay
{
    [DefaultExecutionOrder(200)]
    public sealed class BeachConcertActor : MonoBehaviour
    {
        public BeachConcert Owner;
        public FAHClubDanceProfile Dances;
        public Animator Animator;
        public bool Singer;
        public int SingerIndex, Seed;
        FAHClubDancePlayback playback;
        CompanionRinseMotion.Limb microphoneArm;
        Animator boundAnimator;
        Avatar boundAvatar;
        Transform head, mouthAnchor, leftFoot, rightFoot, leftToes, rightToes;
        Vector3 visualRest;
        float groundOffset;
        bool groundedPose;
        CompanionAudioLipSync lips;
        GameObject microphone;
        bool singing;
        float nextBind;

        void TryBind()
        {
            if (!ReadyRig(Animator))
            {
                foreach (var candidate in GetComponentsInChildren<Animator>())
                {
                    if (!ReadyRig(candidate)) continue;
                    Animator = candidate;
                    break;
                }
            }
            if (!ReadyRig(Animator)) return;
            if (playback != null && boundAnimator == Animator && boundAvatar == Animator.avatar && Animator.enabled &&
                !Animator.runtimeAnimatorController) return;

            // UMA can replace the avatar or restore a controller when it rebuilds a character.
            StopDance();
            Animator.runtimeAnimatorController = null;
            Animator.enabled = true;
            Animator.speed = 1f;
            Animator.applyRootMotion = false;
            Animator.fireEvents = false;
            // The entire small cast is already proximity-gated by the venue. Keep
            // poses current when the player turns toward the stage or takes a photo.
            Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Animator.Rebind();
            Animator.Update(0f); // Establish the imported humanoid rest pose before measuring its height.
            boundAnimator = Animator;
            boundAvatar = Animator.avatar;
            ResortHumanMotion.FitStandingRig(Animator, Animator.transform);
            head = Animator.GetBoneTransform(HumanBodyBones.Head);
            leftFoot = Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            leftToes = Animator.GetBoneTransform(HumanBodyBones.LeftToes);
            rightToes = Animator.GetBoneTransform(HumanBodyBones.RightToes);
            visualRest = Animator.transform.localPosition;
            if (Singer && Owner)
            {
                microphoneArm = new CompanionRinseMotion.Limb(Animator, HumanBodyBones.RightUpperArm,
                    HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                if (!lips)
                {
                    lips = gameObject.AddComponent<CompanionAudioLipSync>();
                    lips.VoiceSource = null;
                    lips.AudioSensitivity = 4;
                    lips.MaxJawDegrees = 9;
                }
                if (!microphone) microphone = Owner.CreateMicrophone(transform);
                mouthAnchor = null;
                lips.Jaw = null;
                foreach (var bone in Animator.GetComponentsInChildren<Transform>())
                {
                    if (bone.name == "lipLowerMiddle") mouthAnchor = bone;
                    if (!lips.Jaw && bone.name.IndexOf("jaw", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                        bone.name.IndexOf("end", System.StringComparison.OrdinalIgnoreCase) < 0) lips.Jaw = bone;
                }
            }
            BeginDance();
        }
        static bool ReadyRig(Animator body) =>
            body && body.gameObject.activeInHierarchy && body.avatar && body.avatar.isValid && body.isHuman;

        void BeginDance()
        {
            if (FAHClubDancePlayback.CanPlay(Dances))
                playback = new FAHClubDancePlayback(Animator, Dances, Seed, Time.time, applyFootIK: true);
        }

        void OnEnable() => nextBind = 0f;

        void Update()
        {
            // Restore the microphone adjustment before the animation system writes a new pose.
            microphoneArm?.Restore();
            if (Time.time >= nextBind)
            {
                nextBind = Time.time + .4f;
                TryBind();
            }
            playback?.Tick(Time.time);
        }
        void LateUpdate()
        {
            if (playback == null || !Animator || boundAvatar != Animator.avatar) return;
            GroundDance();
            if (Singer && Owner && head && microphoneArm != null)
            {
                bool lead = Owner.LeadSinger == SingerIndex && Owner.Music && Owner.Music.isPlaying;
                if (lead != singing)
                {
                    singing = lead;
                    if (lips) { lips.VoiceSource = lead ? Owner.Music : null; if (lead) lips.NotifyVoiceStarted(Owner.Music, Owner.Music.clip); else lips.StopVoice(); }
                }
                Vector3 mouth = head.position + transform.forward * .11f - Vector3.up * .075f;
                if (lips && lips.Jaw) mouth = lips.Jaw.position + transform.forward * .07f + Vector3.up * .035f;
                if (mouthAnchor) mouth = mouthAnchor.position + transform.forward * .025f;
                Vector3 grip = mouth + transform.right * .14f - Vector3.up * .11f;
                if (lead) microphoneArm.Reach(grip, transform.right + transform.forward * .25f, true);
                var hand = microphoneArm.End.Bone;
                if (microphone && hand)
                {
                    Vector3 direction = lead ? (mouth - hand.position).normalized : transform.up;
                    microphone.transform.SetPositionAndRotation(hand.position + direction * .075f,
                        Quaternion.FromToRotation(Vector3.up, direction));
                }
            }
        }
        void GroundDance()
        {
            if (!leftFoot || !rightFoot || Animator.transform == transform) return;
            var visual = Animator.transform;
            visual.localPosition = visualRest;
            float feet = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            if (leftToes) feet = Mathf.Min(feet, leftToes.position.y);
            if (rightToes) feet = Mathf.Min(feet, rightToes.position.y);
            float correction = Mathf.Clamp(transform.position.y + .03f - feet, -3f, 3f);
            groundOffset = groundedPose
                ? Mathf.Lerp(groundOffset, correction, 1f - Mathf.Exp(-19f * Time.deltaTime))
                : correction;
            // Follow the animation smoothly while keeping the lowest foot close to the floor.
            groundOffset = Mathf.Clamp(groundOffset, correction - .04f, correction + .04f);
            visual.position += Vector3.up * groundOffset;
            groundedPose = true;
        }

        void StopDance()
        {
            if (groundedPose && boundAnimator) boundAnimator.transform.localPosition = visualRest;
            groundedPose = false;
            microphoneArm?.Restore();
            playback?.Dispose();
            playback = null;
            if (lips) { lips.StopVoice(); lips.VoiceSource = null; }
            singing = false;
        }

        void OnDisable() => StopDance();
    }
}
