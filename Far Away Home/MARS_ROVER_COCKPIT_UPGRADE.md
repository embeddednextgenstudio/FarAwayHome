# Mars Rover cockpit and controls upgrade

## Upgrade an existing rover (do not delete it)
1. Merge PR and pull into Unity 6.
2. Open Main_Scene.
3. Choose **Tools > Far Away Home > World > Add Two Seat Mars Rover** again.
4. The installer detects your existing **FAH Mars Exploration Rover** and **upgrades it in place** with a cockpit, cockpit camera, terrain reference and corrected Rigidbody configuration.
5. Save the scene and test in Play Mode.

## Controls
- **PC F** / **Xbox A (south button)**: board when within 4 metres, or exit when driving.
- **WASD** / left stick: drive.
- **PC L**: headlights.
- **E** / Xbox X remain available for weapon switching outside the rover.

## Fixes
- No gravity-driven sinking: kinematic Rigidbody with terrain MeshCollider raycasts to maintain a constant ride height. This is an arcade prototype, **not realistic suspension**.
- New cockpit interior: dashboard, glowing instruments, steering wheel, seats, center console and windshield framing.
- Dedicated first-person cockpit camera becomes active while driving; normal player and weapon cameras are disabled and restored on exit. Audio listener switches with the view.
- Existing rover is updated without destroying or replacing it.

## Known limitations
- Existing weapon models rendered by nonstandard cameras or on world-visible layers might still be visible; those require prefab-specific handling.
- Cockpit is built from simple procedural primitives, not a custom modeled interior.
- Camera does not yet support free-look, seated animations or third-person toggle.
- Kinematic rover may pass through obstacles rather than react with full physical suspension; terrain-following only works when the Mars terrain MeshCollider is assigned.
- Test companion seating and exits near a baked NavMesh.
- Unity Editor compilation and Play Mode behavior have not been verified remotely.
