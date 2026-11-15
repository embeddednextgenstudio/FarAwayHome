using System.Collections;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Reapplies the club animation after the UMA avatar becomes available.</summary>
    public sealed class FAHUMADanceAnimatorKeeper : MonoBehaviour
    {
        public RuntimeAnimatorController DanceController;
        public float PlaybackSpeed = 1f;
        public float StartDelaySeconds = .15f;
        public float RetrySeconds = .5f;
        public int MaxRetries = 20;
        public FAHClubDanceProfile DanceProfile;
        public int VariationSeed;

        Animator boundAnimator;
        Avatar boundAvatar;
        FAHClubDancePlayback playback;
        float nextRigCheck;
        bool initialized;
        bool binding;

        public AnimationClip CurrentPooledClip => playback?.Current;
        public int PoolTransitions => playback?.Changes ?? 0;

        void OnEnable()
        {
            if (initialized && DanceProfile) StartCoroutine(Bind());
        }

        IEnumerator Start()
        {
            initialized = true;
            return Bind();
        }

        IEnumerator Bind()
        {
            binding = true;
            if (StartDelaySeconds > 0f) yield return new WaitForSeconds(StartDelaySeconds);
            for (int attempt = 0; attempt < MaxRetries; attempt++)
            {
                Animator animator = GetComponentInChildren<Animator>(true);
                if (animator && animator.avatar && animator.avatar.isValid && DanceController)
                {
                    BindAnimator(animator);
                    binding = false;
                    yield break;
                }
                yield return new WaitForSeconds(Mathf.Max(.05f, RetrySeconds));
            }
            binding = false;
            Debug.LogWarning("[FAH UMA Dance] No valid Animator/Avatar became available. Check UMA generation, prefab and rig settings.", this);
        }

        void BindAnimator(Animator animator)
        {
            StopPool();
            boundAnimator = animator;
            boundAvatar = animator.avatar;
            animator.runtimeAnimatorController = DanceController;
            animator.enabled = true;
            animator.speed = PlaybackSpeed;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0f);
            if (!boundAvatar.isHuman || !FAHClubDancePlayback.CanPlay(DanceProfile)) return;
            animator.speed = 1f;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            playback = new FAHClubDancePlayback(animator, DanceProfile, VariationSeed != 0 ? VariationSeed : DefaultSeed(), Time.time);
        }

        void Update()
        {
            if (!DanceProfile || !initialized || binding) return;
            if (Time.time >= nextRigCheck)
            {
                nextRigCheck = Time.time + .5f;
                var current = GetComponentInChildren<Animator>(true);
                if (current && current.avatar && current.avatar.isValid && DanceController &&
                    (current != boundAnimator || current.avatar != boundAvatar || current.runtimeAnimatorController != DanceController))
                    BindAnimator(current);
            }
            playback?.Tick(Time.time);
        }

        int DefaultSeed()
        {
            unchecked
            {
                int seed = 17 + transform.GetSiblingIndex();
                foreach (char character in name) seed = seed * 31 + character;
                return seed;
            }
        }

        void StopPool()
        {
            if (playback == null) return;
            playback.Dispose();
            playback = null;
            if (!boundAnimator) return;
            boundAnimator.speed = PlaybackSpeed;
            boundAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        void OnDisable()
        {
            StopAllCoroutines();
            binding = false;
            StopPool();
            boundAnimator = null;
            boundAvatar = null;
        }
    }
}
