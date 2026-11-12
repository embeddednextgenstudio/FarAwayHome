# Mars Environmental Detail Pass

## Installation
1. Merge this PR and pull the Unity 6 project.
2. Exit Play Mode and open your Mars scene.
3. Run **Tools > Far Away Home > World > Add Mars Environmental Details**.
4. Save the scene (Ctrl+S) and test on foot and in the rover.

## What it does
- Adds roughly several thousand small procedural gravel pieces and angular stones to the **existing generated mountain-ring mesh**.
- Samples the real mountain MeshCollider for height and normal; avoids steep slopes and the central 215-meter gameplay zone.
- Batches rocks into up to 100 static mesh chunks, with 3 material submeshes per chunk. No physics colliders or individual rock GameObjects are created.
- Uses muted basalt, rusty stone and sandstone colors with nonmetallic, rough URP Lit materials.
- Adds a subtle, mipmapped/compressed procedural micro-normal map to the optional **MarsNaturalTerrain.mat** and **MarsNaturalFloor.mat** from the previous realism upgrade, if those materials exist.
- A lightweight **MarsDetailDistanceCulling** component disables chunks beyond 240 meters from the main camera (configurable in Inspector).

## Performance
- Begin with the default 240-meter detail distance. Lower to 120–180 meters for RTX 3050 performance tests if needed.
- The installer runs terrain raycasts only once in the Unity Editor. No per-stone raycasts run during gameplay.
- Rocks do not cast shadows and have no physics colliders.
- Chunk renderers are updated about every 0.75 seconds, not each frame.
- Compare Unity Profiler and standalone build frame times before/after.

## Undo
Run **Tools > Far Away Home > World > Remove Mars Environmental Details** and save the scene. This removes generated rock chunks but retains their reusable mesh/material assets in the project. If the previous realism materials were present, their added micro-normal texture stays assigned; you can clear the Normal Map field on those two materials to remove that effect.

## Notes
- The tool is repeat-safe: running it twice won't duplicate rocks.
- The mountain ring is generated terrain with no impact on mission geometry, vehicles, NPCs, water, or building colliders.
- Rocks are intentionally decorative, not obstacles. Larger collidable rocks would require a separate placement and collision-budget pass.
- Visual quality and performance must be checked in Unity; no local Editor Play Mode test was possible.
