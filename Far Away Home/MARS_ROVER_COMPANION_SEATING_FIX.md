# Rover companion seating and exit fix

## Update existing rover
Merge PR, pull, open Main_Scene. Existing MarsTwoSeatRover component gets new inspector fields automatically. No need to delete or rebuild the rover.

## Sitting animation
1. Import a **looping, in-place sitting** animation compatible with the companion's humanoid avatar.
2. Select **FAH Mars Exploration Rover**.
3. Drag the animation clip into **Companion Sitting Clip**.
4. The rover temporarily replaces clips whose names contain **idle** in the companion's existing Animator Controller with this sitting clip while boarded, and restores the original controller on exit. If the controller has no matching idle clips, use an idle animation state/clip named accordingly or adapt the controller.
5. Adjust **Companion Seat Offset** (default Y -0.6) and **Companion Seat Euler** to align her hips and legs with the passenger seat. Verify in Play Mode.

## Grounded exits
- On exit, the companion is unparented and placed on nearby NavMesh (preferred) or projected onto the Mars terrain MeshCollider.
- NavMesh candidates more than 3 m above/below the intended exit are rejected.
- If no ground is found, the companion remains in the rover rather than being dropped in midair.
- If only terrain is available, companion following is paused rather than forcing an invalid NavMeshAgent onto unbaked terrain. Bake/extend NavMesh around rover routes for reliable follow behavior.

## Notes
This is a first-pass integration and has not been tested inside Unity. Depending on the companion Animator state machine, an idle override may not be enough to force a seated pose; we can add an explicit seated state if needed. Existing rover driving and F/Xbox A controls are unchanged.
