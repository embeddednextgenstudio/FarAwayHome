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
        CompanionRinseMotion.Limb left, right;
        Transform head, mouthAnchor;
        CompanionAudioLipSync lips;
        GameObject microphone;
        bool singing;

        void Start()
        {
            if (!Animator || !Animator.isHuman || !Animator.avatar.isValid) { enabled = false; return; }
            Animator.applyRootMotion = false;
            Animator.fireEvents = false;
            // The entire small cast is already proximity-gated by the venue. Keep
            // poses current when the player turns toward the stage or takes a photo.
            Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            head = Animator.GetBoneTransform(HumanBodyBones.Head);
            foreach (var bone in Animator.GetComponentsInChildren<Transform>())
                if (bone.name == "lipLowerMiddle") { mouthAnchor = bone; break; }
            left = new CompanionRinseMotion.Limb(Animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            right = new CompanionRinseMotion.Limb(Animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            if (Singer)
            {
                lips = gameObject.AddComponent<CompanionAudioLipSync>();
                lips.VoiceSource = null;
                lips.AudioSensitivity = 4;
                lips.MaxJawDegrees = 9;
                microphone = Owner.CreateMicrophone(transform);
                if (lips.Jaw == null) foreach (var bone in GetComponentsInChildren<Transform>())
                    if (bone.name.ToLowerInvariant().Contains("jaw") && !bone.name.ToLowerInvariant().Contains("end")) { lips.Jaw = bone; break; }
            }
            BeginDance();
        }
        void BeginDance()
        {
            if (playback == null && Animator && FAHClubDancePlayback.CanPlay(Dances))
                playback = new FAHClubDancePlayback(Animator, Dances, Seed, Time.time);
        }
        void OnEnable() { if (Animator && left != null) BeginDance(); }
        void Update() { playback?.Tick(Time.time); }
        void LateUpdate()
        {
            if (!Owner || !head || left == null || right == null) return;
            left.Restore(); right.Restore();
            if (Singer)
            {
                bool lead = Owner.LeadSinger == SingerIndex && Owner.Music.isPlaying;
                if (lead != singing)
                {
                    singing = lead;
                    if (lips) { lips.VoiceSource = lead ? Owner.Music : null; if (lead) lips.NotifyVoiceStarted(Owner.Music, Owner.Music.clip); else lips.StopVoice(); }
                }
                Vector3 mouth = head.position + transform.forward * .11f - Vector3.up * .075f;
                if (lips && lips.Jaw) mouth = lips.Jaw.position + transform.forward * .07f + Vector3.up * .035f;
                if (mouthAnchor) mouth = mouthAnchor.position + transform.forward * .025f;
                Vector3 grip = mouth + transform.right * .14f - Vector3.up * .11f;
                right.Reach(grip, transform.right + transform.forward * .25f, true);
                if (microphone)
                {
                    Vector3 direction = (mouth - right.End.Bone.position).normalized;
                    microphone.transform.SetPositionAndRotation(right.End.Bone.position + direction * .075f, Quaternion.FromToRotation(Vector3.up, direction));
                }
            }
            else
            {
                float phase = Mathf.Repeat(Time.time + Seed * .37f, 22);
                if (phase > 16)
                {
                    // Alternating overhead cheers and actual hand-to-hand claps.
                    if (phase > 20)
                        right.Reach(head.position + Vector3.up * .4f + transform.right * .25f, transform.right, true);
                    else
                    {
                        float separation = .035f + Mathf.Pow(Mathf.Sin(Time.time * 5.4f + Seed), 2) * .17f;
                        Vector3 center = head.position - Vector3.up * .38f + transform.forward * .38f;
                        left.Reach(center - transform.right * separation, -transform.right, true);
                        right.Reach(center + transform.right * separation, transform.right, true);
                    }
                }
            }
        }
        void OnDisable()
        {
            left?.Restore(); right?.Restore(); playback?.Dispose(); playback = null;
            if (lips) { lips.StopVoice(); lips.VoiceSource = null; }
            singing = false;
        }
        void OnDestroy() { playback?.Dispose(); }
    }
}
