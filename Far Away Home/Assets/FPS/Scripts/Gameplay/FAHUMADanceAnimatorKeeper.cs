using System.Collections;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>Reapplies the selected dance controller after an UMA avatar finishes initializing.</summary>
    public sealed class FAHUMADanceAnimatorKeeper : MonoBehaviour
    {
        public RuntimeAnimatorController DanceController;
        public float PlaybackSpeed = 1f;
        public float StartDelaySeconds = .15f;
        public float RetrySeconds = .5f;
        public int MaxRetries = 20;

        IEnumerator Start()
        {
            if (StartDelaySeconds > 0f) yield return new WaitForSeconds(StartDelaySeconds);
            for (int attempt = 0; attempt < MaxRetries; attempt++)
            {
                Animator animator = GetComponentInChildren<Animator>(true);
                if (animator && animator.avatar && animator.avatar.isValid && DanceController)
                {
                    animator.runtimeAnimatorController = DanceController;
                    animator.enabled = true;
                    animator.speed = PlaybackSpeed;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    animator.Update(0f);
                    yield break;
                }
                yield return new WaitForSeconds(RetrySeconds);
            }
            Debug.LogWarning("[FAH UMA Dance] No valid Animator/Avatar became available. Check UMA generation, prefab and rig settings.",this);
        }
    }
}
