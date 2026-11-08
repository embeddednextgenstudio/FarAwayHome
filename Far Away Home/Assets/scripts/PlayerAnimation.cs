using UnityEngine;

public class PlayerAnimation : MonoBehaviour
{
    public Animator animator;

    void Update()
    {
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");

        bool isWalking = horizontal != 0 || vertical != 0;

        animator.SetBool("isWalking", isWalking);
    }

    // Animation clips can call this method through an Animation Event.
    // Keep it public and parameterless to match the OnFootstep event.
    public void OnFootstep()
    {
        // Intentionally empty until footstep audio or effects are configured.
    }
}
