# Companion walking animation synchronization

The companion Animator Driver now updates in LateUpdate using the companion's **actual horizontal world displacement**, rather than the larger of NavMeshAgent velocity and measured movement. This avoids apparent walking-in-place when the agent is blocked or the player moves backward.

- Smooth transition from walking to idle (Speed Smoothing = 0.18 s).
- Ignore tiny movement noise (Idle Movement Threshold = 0.12 m/s).
- Ignore large position teleports (Teleport Distance = 2.5 m).
- Cap movement animation speed spikes.
- During fallback (non-NavMesh) movement, optionally turn toward travel direction; do not fight NavMeshAgent rotation.
- Keep existing CompanionShooting logic and reset on rover exit.
- No new animation assets or Animator Controller changes needed.

## Test
Merge PR, pull, restart Play Mode, and test **follow me** while walking forward, backing away, changing direction, stopping, and leaving the rover. Inspect the companion's MainHubCompanionAnimatorDriver for tuning.

**Important:** This assumes the current Animator Controller uses Speed/MotionSpeed as in the existing project. It does not add strafing/backward animations or a 2D blend tree. If you later import directional clips, we can add full directional blending.

Not tested in Unity Editor remotely.
