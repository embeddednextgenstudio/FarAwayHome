
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FarAwayHome.Gameplay
{
    public sealed class LakeResortWildlife : MonoBehaviour
    {
        [Header("References")]
        public LakeWaves Lake;
        public bool Dolphin;
        public float Phase;
        public AnimationClip SwimClip;

        [Header("Dolphin Jumping")]
        public float MinJumpInterval = 8f;
        public float MaxJumpInterval = 20f;
        public float JumpHeight = 3.5f;
        public float JumpDuration = 1.8f;
        public float JumpPitch = 40f;

        bool running;
        Animator animator;
        Renderer[] surfaces;

        PlayableGraph graph;
        AnimationClipPlayable swim;

        float next;
        Transform viewer;

        float nextJump;
        float jumpStart;
        bool jumping;

        void Start()
        {
            surfaces = GetComponentsInChildren<Renderer>();

            animator = GetComponentInChildren<Animator>();

            if (!animator && transform.childCount > 0)
                animator = transform.GetChild(0)
                    .gameObject.AddComponent<Animator>();

            if (SwimClip && animator)
            {
                graph = PlayableGraph.Create("Lake wildlife swim");

                var output = AnimationPlayableOutput.Create(
                    graph, "Swim", animator);

                swim = AnimationClipPlayable.Create(graph, SwimClip);
                swim.SetTime(Phase);

                output.SetSourcePlayable(swim);
                graph.Play();
                running = true;
            }

            ScheduleNextJump();
        }

        void ScheduleNextJump()
        {
            nextJump = Time.time + Random.Range(
                Mathf.Max(0.1f, MinJumpInterval),
                Mathf.Max(MinJumpInterval, MaxJumpInterval));
        }

        void Update()
        {
            if (!Lake) return;

            // Refresh camera reference periodically.
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 1f;
                viewer = Camera.main
                    ? Camera.main.transform
                    : null;
            }

            float range = Dolphin ? 180f : 100f;

            bool near = !viewer ||
                (viewer.position - transform.position)
                .sqrMagnitude < range * range;

            // Distance-based animation culling.
            if (near != running && graph.IsValid())
            {
                if (near)
                {
                    animator.enabled = true;
                    graph.Play();
                }
                else
                {
                    graph.Stop();
                    animator.enabled = false;
                }

                running = near;
            }

            // Rendering culling works even without a clip.
            foreach (var surface in surfaces)
            {
                if (surface)
                    surface.forceRenderingOff = !near;
            }

            if (graph.IsValid())
            {
                graph.GetRootPlayable(0).SetSpeed(near ? 1 : 0);

                if (near && SwimClip)
                {
                    swim.SetTime(Mathf.Repeat(
                        Time.time + Phase,
                        Mathf.Max(0.01f, SwimClip.length)));
                }
            }

            if (!near) return;

            // Existing elliptical swimming movement.
            float t = Time.time *
                (Dolphin ? 0.085f : 0.14f) + Phase;

            float r = Dolphin ? 1f : 0.52f;

            Vector3 p = Lake.transform.position +
                new Vector3(
                    Mathf.Cos(t) * 44f * r,
                    0f,
                    Mathf.Sin(t) * 25f * r
                );

            float depth = Dolphin
                ? 0.75f + Mathf.Sin(t * 2f) * 0.22f
                : 1.25f + Mathf.Sin(t * 1.7f + Phase) * 0.4f;

            float waterHeight = Lake.HeightAt(p);

            p.y = waterHeight - depth;

            // Swimming direction.
            Vector3 forward = new Vector3(
                -Mathf.Sin(t) * 44f,
                0f,
                Mathf.Cos(t) * 25f
            ).normalized;

            Quaternion rotation = Quaternion.LookRotation(forward);

            // Dolphin jumping behavior.
            if (Dolphin)
            {
                if (!jumping && Time.time >= nextJump)
                {
                    jumping = true;
                    jumpStart = Time.time;
                }

                if (jumping)
                {
                    float duration = Mathf.Max(0.1f, JumpDuration);

                    float progress = Mathf.Clamp01(
                        (Time.time - jumpStart) / duration);

                    // Smooth arc: 0 -> 1 -> 0.
                    float arc = Mathf.Sin(progress * Mathf.PI);

                    // Rise above the water surface.
                    p.y = waterHeight
                        - depth * (1f - arc)
                        + arc * JumpHeight;

                    // Nose up during takeoff,
                    // nose down during landing.
                    float pitch = Mathf.Cos(
                        progress * Mathf.PI) * JumpPitch;

                    rotation *= Quaternion.Euler(-pitch, 0f, 0f);

                    if (progress >= 1f)
                    {
                        jumping = false;
                        ScheduleNextJump();
                    }
                }
            }

            transform.SetPositionAndRotation(p, rotation);
        }

        void OnDestroy()
        {
            if (graph.IsValid())
                graph.Destroy();
        }
    }
}
