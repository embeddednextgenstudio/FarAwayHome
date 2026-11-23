using UnityEngine;

/// <summary>
/// Moves a rigged + animated snake across terrain.
/// - Wanders randomly around its start point
/// - Optionally chases/flees from a target (e.g. the player) when close
/// - Sticks to the ground and tilts with the slope
/// - Drives the Animator via a "Speed" float parameter
/// </summary>
[RequireComponent(typeof(Animator))]
public class SnakeController : MonoBehaviour
{
    [Header("Movement")]
    public float wanderSpeed = 1.2f;
    public float chaseSpeed = 3.0f;
    public float turnSpeed = 3f;
    public float wanderRadius = 15f;
    public float waitTimeMin = 1f;
    public float waitTimeMax = 4f;
    public float arriveDistance = 0.5f;

    [Header("Player Interaction (optional)")]
    public Transform target;            // drag the Player here
    public float detectRange = 8f;
    public bool fleeInsteadOfChase = false;

    [Header("Ground Snapping")]
    public LayerMask groundMask = ~0;   // set to your Terrain / ground layer
    public float groundOffset = 0.05f;
    public float rayHeight = 2f;
    public float slopeAlignSpeed = 8f;

    [Header("Animation")]
    public string speedParam = "Speed"; // Animator float parameter

    Animator anim;
    Vector3 startPos;
    Vector3 destination;
    float waitTimer;
    float currentSpeed;

    void Start()
    {
        anim = GetComponent<Animator>();
        startPos = transform.position;
        PickNewDestination();
    }

    void Update()
    {
        Vector3 moveDir;
        float desiredSpeed;

        bool targetNear = target != null &&
            Vector3.Distance(transform.position, target.position) < detectRange;

        if (targetNear)
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            moveDir = fleeInsteadOfChase ? -toTarget.normalized : toTarget.normalized;
            desiredSpeed = chaseSpeed;

            // Stop when close enough to the player (don't push into them)
            if (!fleeInsteadOfChase && toTarget.magnitude < 1.2f)
                desiredSpeed = 0f;
        }
        else if (waitTimer > 0f)
        {
            // Resting between wander points
            waitTimer -= Time.deltaTime;
            moveDir = transform.forward;
            desiredSpeed = 0f;
        }
        else
        {
            Vector3 toDest = destination - transform.position;
            toDest.y = 0f;

            if (toDest.magnitude <= arriveDistance)
            {
                waitTimer = Random.Range(waitTimeMin, waitTimeMax);
                PickNewDestination();
                moveDir = transform.forward;
                desiredSpeed = 0f;
            }
            else
            {
                moveDir = toDest.normalized;
                desiredSpeed = wanderSpeed;
            }
        }

        // Smooth speed changes so the animation blends nicely
        currentSpeed = Mathf.Lerp(currentSpeed, desiredSpeed, Time.deltaTime * 5f);

        // Rotate toward movement direction
        if (moveDir.sqrMagnitude > 0.001f && desiredSpeed > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        // Move forward along the snake's own facing direction
        transform.position += transform.forward * currentSpeed * Time.deltaTime;

        SnapToGround();

        if (anim != null)
            anim.SetFloat(speedParam, currentSpeed);
    }

    void PickNewDestination()
    {
        Vector2 circle = Random.insideUnitCircle * wanderRadius;
        destination = startPos + new Vector3(circle.x, 0f, circle.y);
    }

    void SnapToGround()
    {
        Vector3 origin = transform.position + Vector3.up * rayHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                            rayHeight * 3f, groundMask, QueryTriggerInteraction.Ignore))
        {
            // Stick to the ground
            Vector3 pos = transform.position;
            pos.y = hit.point.y + groundOffset;
            transform.position = pos;

            // Tilt with the slope while keeping the facing direction
            Quaternion slopeRot = Quaternion.FromToRotation(transform.up, hit.normal)
                                  * transform.rotation;
            transform.rotation = Quaternion.Slerp(
                transform.rotation, slopeRot, slopeAlignSpeed * Time.deltaTime);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(Application.isPlaying ? startPos : transform.position, wanderRadius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectRange);
    }
}
