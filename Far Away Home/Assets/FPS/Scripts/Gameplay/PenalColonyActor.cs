using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    internal sealed class PenalColonyActor : MonoBehaviour
    {
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable idle, walk, run;
        float weight;
        float footstepTimer, motion;
        AudioSource speaker;
        AudioClip footstep;
        Transform hips, leftSole, rightSole;
        float soleClearance;
        float groundCorrection;
        float nextGroundSample;
        float groundHeight;
        bool groundValid;

        void BindFooting(Animator animator)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var leftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            var rightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);
            bool hasToes = leftToe && rightToe;
            leftSole = hasToes ? leftToe : animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightSole = hasToes ? rightToe : animator.GetBoneTransform(HumanBodyBones.RightFoot);
            soleClearance = hasToes ? .024f : .065f;
        }

        void LateUpdate()
        {
            if (!hips || !leftSole || !rightSole) return;
            if(Time.time>=nextGroundSample)
            {
                nextGroundSample=Time.time+.10f;
                groundValid=CityStreet.LocalGround(transform,transform.position,.35f,.45f,out var floor);
                groundHeight=groundValid?floor.y-.025f:transform.position.y;
            }
            float difference=groundHeight+soleClearance-Mathf.Min(leftSole.position.y,rightSole.position.y);
            groundCorrection=Mathf.Lerp(groundCorrection,Mathf.Clamp(difference,-.35f,.35f),1f-Mathf.Exp(-Time.deltaTime*18f));
            hips.position+=Vector3.up*groundCorrection;
        }

        internal void Bind(Animator animator, AnimationClip stand, AnimationClip stride, AudioClip step, bool groundFeet = false)
        {
            if (animator && !animator.GetComponentInParent<HeroCelLighting>(true)) HeroCelLighting.Attach(animator.gameObject);
            if (!animator || !stand || !stride) return;
            if (animator.isHuman && (!stand.isHumanMotion || !stride.isHumanMotion))
            {
                var fallback = Resources.Load<CityLocomotionProfile>("CityLocomotion");
                if (fallback)
                {
                    if (!stand.isHumanMotion) stand = fallback.Idle;
                    if (!stride.isHumanMotion) stride = fallback.Run ? fallback.Run : fallback.Walk;
                }
                // Generic bone-position curves cannot be retargeted to another human skeleton.
                if (!stand || !stride || !stand.isHumanMotion || !stride.isHumanMotion) return;
            }
            if (groundFeet && animator.isHuman && animator.avatar && animator.avatar.isValid) BindFooting(animator);
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            // This graph owns footstep timing. Its shared locomotion clips may have player-only events.
            animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var locomotion = animator.isHuman ? Resources.Load<CityLocomotionProfile>("CityLocomotion") : null;
            var sprint = locomotion ? locomotion.Run : null;
            bool canRun = sprint && sprint.isHumanMotion;
            mixer = AnimationMixerPlayable.Create(graph, canRun ? 3 : 2);
            idle = AnimationClipPlayable.Create(graph, stand);
            walk = AnimationClipPlayable.Create(graph, stride);
            graph.Connect(idle, 0, mixer, 0);
            graph.Connect(walk, 0, mixer, 1);
            if (canRun)
            {
                run = AnimationClipPlayable.Create(graph, sprint);
                graph.Connect(run, 0, mixer, 2);
            }
            mixer.SetInputWeight(0, 1f);
            AnimationPlayableOutput.Create(graph, "Campaign animation", animator).SetSourcePlayable(mixer);
            footstep = step;
            if (step) speaker = PenalColonyCampaign.SpatialSound(gameObject);
            graph.Play();
        }

        internal void MoveTowards(Vector3 destination, float speed)
        {
            Vector3 delta = destination - transform.localPosition;
            delta.y = 0f;
            motion = delta.sqrMagnitude > .003f ? speed : 0f;
            if (motion == 0f) return;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation,
                Quaternion.LookRotation(delta), 330f * Time.deltaTime);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, destination, speed * Time.deltaTime);
        }

        internal void SetLocomotion(float speed) => motion = speed;

        internal void Hold() => SetLocomotion(0f);

        void Update()
        {
            if (!graph.IsValid()) return;
            weight = Mathf.MoveTowards(weight, motion > .05f ? 1f : 0f, Time.deltaTime * 5f);
            mixer.SetInputWeight(0, 1f - weight);
            float sprintWeight = run.IsValid() ? Mathf.InverseLerp(2.5f, 4.2f, motion) * weight : 0f;
            mixer.SetInputWeight(1, weight - sprintWeight);
            if (run.IsValid())
            {
                mixer.SetInputWeight(2, sprintWeight);
                Loop(run);
            }
            Loop(idle);
            walk.SetSpeed(Mathf.Clamp(motion/1.6f,.45f,1.65f));
            Loop(walk);
            if (!speaker || weight < .55f) { footstepTimer = .1f; return; }
            footstepTimer -= Time.deltaTime;
            if (footstepTimer > 0f) return;
            footstepTimer = Mathf.Clamp(.76f / motion, .29f, .85f);
            speaker.pitch = Random.Range(.88f, 1.04f);
            speaker.PlayOneShot(footstep, .52f);
        }

        static void Loop(AnimationClipPlayable clip)
        {
            if (clip.GetTime() >= clip.GetAnimationClip().length)
                clip.SetTime(clip.GetTime() % clip.GetAnimationClip().length);
        }

        void OnEnable() { if (graph.IsValid()) graph.Play(); }
        void OnDisable() { if (graph.IsValid()) graph.Stop(); }
        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
    }
}
