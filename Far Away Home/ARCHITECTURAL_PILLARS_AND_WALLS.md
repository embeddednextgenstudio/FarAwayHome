# Structural pillars and sci-fi wall panels

Two non-destructive Unity Editor commands are provided:

## A. Platform supports
1. Open `Main_Scene` and ensure the Mars terrain has been generated.
2. Select the **floor mesh objects** of elevated platforms in the Hierarchy (Ctrl-click for multiple). Do not select whole building parents.
3. Run **Tools > Far Away Home > World > Add Pillars Under Selected Platforms**.
4. Inspect `FAH Structural Platform Supports` in the Hierarchy. The tool raycasts the Mars MeshCollider and builds four collidable load-bearing columns per selected rectangular floor where the terrain lies below it, including foundation pads, capitals and cyan accent strips.
5. Adjust the supports manually if they intersect other geometry, and save the scene.

This is architectural set dressing, not structural physics. The script does not detect every platform automatically. It skips floor objects without a Renderer, with small footprints or with no terrain below. Repeated use skips groups with the same floor name, so give same-named floor objects unique names if necessary.

## B. Sci-fi walls
1. Run **Tools > Far Away Home > World > Apply Sci-Fi Panels To Generated Walls**.
2. It finds wall/hull/bulkhead objects under `FAH Giant Spaceship - Generated` and `FAH Mission 01 - Research Station` and applies a procedural metallic panel material. The 512px generated tile has panel seams, grooves and cyan accents.
3. The texture and material are saved in `Assets/FarAwayHomeGenerated`. Inspect the result and save the scene.

This is **not** an exhaustive texture audit of every mesh or imported asset in the project. Imported models and custom multi-material meshes are deliberately not modified. The tool does not add real pipes, recessed meshes or emissive lighting; these can be added in a later geometry/detail pass. A procedural material cannot match the provided photorealistic corridor reference by itself.

**Note:** These are Editor tools, not runtime building mechanics. They require Unity compilation and visual testing; neither has been run remotely. Both are Undo-compatible at the scene object/material-assignment level. Before running broad wall material changes, save a backup scene or commit your work.
