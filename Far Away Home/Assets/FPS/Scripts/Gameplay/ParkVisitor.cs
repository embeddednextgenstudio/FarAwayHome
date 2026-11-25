using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    /// <summary>Ambient activity within a park: a clear circuit or a fixed bench seat.</summary>
    public sealed class ParkVisitor : MonoBehaviour
    {
        public enum Activity { Walk, Jog, Sit }

        public Activity Routine;
        public Transform Park;
        public Vector2 PathRadii = new Vector2(10f, 8f);
        [Min(.1f)] public float Speed = 1.6f;
        [Range(0f, 360f)] public float StartAngle;
        public AnimationClip Motion;
        public Transform Seat;

        PlayableGraph graph;
        Animator animator;
        Avatar boundAvatar;
        bool originalFireEvents;
        Transform hips;
        float angle;
        float nextRigCheck;

        void Awake()
        {
            HeroCelLighting.Attach(gameObject);
            angle = StartAngle * Mathf.Deg2Rad;
            if (Routine != Activity.Sit && Park) PlaceOnPath();
        }

        void Update()
        {
            if (Time.time >= nextRigCheck)
            {
                nextRigCheck = Time.time + .25f;
                BindAnimation();
            }

            if (!graph.IsValid() || Routine == Activity.Sit || !Park) return;
            Vector3 tangent = Tangent();
            angle = Mathf.Repeat(angle + Speed * Time.deltaTime / Mathf.Max(.1f, tangent.magnitude), 2f * Mathf.PI);
            PlaceOnPath();
        }

        void BindAnimation()
        {
            if (graph.IsValid() && animator && animator.isActiveAndEnabled && animator.avatar == boundAvatar) return;
            var activeAnimator = GetComponentInChildren<Animator>();
            if (!activeAnimator || !activeAnimator.avatar || !activeAnimator.avatar.isValid ||
                !activeAnimator.isHuman || !Motion || !Motion.isHumanMotion) return;

            StopAnimation();
            animator = activeAnimator;
            boundAvatar = animator.avatar;
            originalFireEvents = animator.fireEvents;
            animator.fireEvents = false;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            animator.applyRootMotion = false;
            animator.cullingMode = Routine == Activity.Sit
                ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            graph = PlayableGraph.Create("Park visitor");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var playable = AnimationClipPlayable.Create(graph, Motion);
            playable.SetApplyFootIK(Routine != Activity.Sit);
            playable.SetTime(Motion.length * StartAngle / 360f);
            var output = AnimationPlayableOutput.Create(graph, "Activity", animator);
            output.SetSourcePlayable(playable);
            graph.Play();
        }

        Vector3 Tangent() => new Vector3(-Mathf.Sin(angle) * PathRadii.x, 0f, Mathf.Cos(angle) * PathRadii.y);

        void PlaceOnPath()
        {
            var point = new Vector3(Mathf.Cos(angle) * PathRadii.x, .025f, Mathf.Sin(angle) * PathRadii.y);
            transform.SetPositionAndRotation(Park.TransformPoint(point),
                Quaternion.LookRotation(Park.TransformDirection(Tangent()), Park.up));
        }

        void LateUpdate()
        {
            if (Routine != Activity.Sit || !Seat || !animator || !graph.IsValid()) return;
            if (!hips) return;
            // Position the posed pelvis over the bench while keeping the authored sit orientation.
            transform.position += Seat.position - hips.position;
        }

        void OnDisable() => StopAnimation();

        void StopAnimation()
        {
            if (graph.IsValid()) graph.Destroy();
            if (animator) animator.fireEvents = originalFireEvents;
            animator = null;
            hips = null;
        }
    }
}
