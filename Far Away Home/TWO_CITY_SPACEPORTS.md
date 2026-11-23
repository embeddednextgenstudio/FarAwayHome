# Two-city spaceports — first playable integration

This opt-in Unity feature adds two separate landing pads, a launch-and-land travel state machine, and usable ship interior / bridge interactions. It **does not** edit existing city scenes automatically, and it does not claim a completed space-flight simulator.

## Setup in Unity

1. Open the scene containing both city locations, or a combined hub scene containing both city anchors.
2. Build the existing nine-room ship first with **Tools > Far Away Home > Build Giant Spaceship Level** if it is not already present. Optionally apply **Upgrade Spaceship Interiors** and **Add Exterior Airlock Entrances**.
3. Create two empty transforms at flat, clear 34 × 34 m areas near City 1 and City 2. They must be at least 50 m apart.
4. Select **Tools > Far Away Home > Space Travel > Build Two City Spaceports** and assign both city anchors and the existing ship interior root. Optionally assign the existing exterior model, orbit anchor, player, and companion.
5. Click **Create Both Spaceports**. Review generated landing pads, collision, boarding terminal, and player arrival anchors in Scene view. Position the ship exterior model relative to the pad as needed.
6. Bake NavMesh covering all nine ship rooms and corridors, and landing arrivals as needed for your ally. Save the scene.
7. Play from the first city. At its terminal press **E** to board with the companion. Walk to **Command Bridge** and press **E** to launch. In orbit walk through the interior; return to the bridge, press **1** for City 1 or **2** for City 2; use the hangar disembark terminal (**E**) after landing.
8. For separate city scenes, configure shared scene loading, player/companion persistence, and scene handoffs; this prototype assumes both ports are loaded in one scene.

## Scope and limitations

- Flight is a timed takeoff/landing transition rather than physics-based piloting. Orbit is a distant static interior location; there is no star map or free-flight scene yet.
- Exterior ship model is optional and must be assigned explicitly, to avoid guessing assets. The existing interior is reused, not rebuilt. The pad is a geometry blockout, not a finished art spaceport.
- Player/companion are teleported together using CharacterController and NavMeshAgent-aware positioning. Check other custom movement controllers and state synchronization in Play Mode.
- The current generated giant ship geometry has a *sealed outer hull*. The hangar terminal acts as a docked disembark interaction; a physical walk-through airlock needs the separate airlock retrofit and scene-level alignment.
- For correct walkability ensure the existing interior floor/NavMesh is present; the builder does not bake it.
- No Unity compilation, playtest, terrain collision survey, Xbox test, or full flight-controller validation has been performed.
