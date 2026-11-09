# Giant Spaceship Level Builder

This is an initial **playable geometry blockout**, not a finished art-quality spaceship.

## Build the ship in Unity
1. Open the Unity scene where you want the spaceship.
2. Optionally select an empty GameObject to choose the ship's origin. Without a selection, the generator places the ship at world position (0, 0, 100) to reduce overlap with the existing Main Hub.
3. Choose **Tools > Far Away Home > Build Giant Spaceship Level**.
4. The generator creates **FAH Giant Spaceship - Generated** as a separate scene root. The existing scene is not deleted or replaced.
5. Move the player spawn inside the ship, ideally near the Central Atrium at local (36, 1, 36), and test collision.
6. Bake or rebuild your project's NavMesh for the generated floors so the female companion and enemies can traverse rooms and corridors. Do not assume the NavMesh is baked automatically.
7. Save the scene. Use Undo immediately after generation if you want to discard the new geometry.

## Room plan (each 24m square, 12m connecting corridors)

North (+Z):
- Armory | Command Bridge | Hangar
- Crew Quarters | Central Atrium | Medical Bay
- Engineering | Reactor Core | Cargo Bay

Every room has floor and ceiling, perimeter bulkheads with 6m openings only toward internal corridors, and the external perimeter is sealed. Corridor floors and walls use colliders. The 3x3 layout spans about 96m x 96m plus hull overhang.

## Notes
- Generated geometry uses standard Unity primitives and saved shared materials under Assets/FarAwayHomeGenerated.
- Room props are placeholder blocks. Replace them with production meshes and lights later.
- All rooms have connected routes; the outer hull has no open doorways.
- For Xbox, test frame rate and tune props, lighting, and visibility before shipping.
- The builder is an Editor menu command, not a runtime procedural generator.
- Unity compilation, scene playtesting, NavMesh bake, and Xbox hardware testing have not been performed.
