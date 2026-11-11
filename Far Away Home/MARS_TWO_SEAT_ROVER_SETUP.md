# Mars two-seat rover prototype

## Installation
1. Merge PR, pull into Unity 6, and open Main_Scene. Save a backup.
2. Select **Tools > Far Away Home > World > Add Two Seat Mars Rover**.
3. Select **FAH Mars Exploration Rover** in Hierarchy and inspect the rover on terrain. Move it onto a level, accessible area if necessary.
4. Press Play. Walk within 4 m and press **E** (gamepad **X / west button**) to board. **WASD** or left stick drives, **E** exits, **L** toggles headlights.
5. The companion automatically boards the passenger marker when available.

## What this first prototype includes
- Six-wheel armored sci-fi rover assembled from Unity primitives, cabin, roof solar strip, cargo module and headlights.
- Rigidbody-based simplified driving with acceleration, steering and braking; not a full wheel suspension simulation.
- Driver and companion passenger markers. Player FPS movement controller is temporarily disabled while driving, and restored on exit. Companion NavMeshAgent and follow controller are paused while aboard, then restored.
- Inspector-tunable speed, acceleration, steering, enter radius, wheel and seat transforms.
- Non-destructive installer, repeat-safe.

## Important prototype limitations
- The player uses their existing FPS camera while seated; **there is no third-person chase camera** yet.
- Boarding currently **teleports** the player and companion to seats; there are no door, sitting or boarding animations. The companion may appear standing in the passenger cabin until we add a seated animation.
- Companion exit requires a nearby baked NavMesh. If the NavMesh does not reach the exit location, manually reposition the rover or extend the NavMesh.
- Simplified rigidbody and a single body collider may behave poorly on steep slopes or large terrain steps; test on flat terrain first.
- Player-specific movement/input scripts other than `PlayerCharacterController` and `PlayerInputHandler` may require additional disabling during driving.
- No rover health, fuel, upgrades, inventory, mission objectives or multiplayer synchronization yet.
- This change has **not** been compiled or tested in Unity Play Mode remotely.
