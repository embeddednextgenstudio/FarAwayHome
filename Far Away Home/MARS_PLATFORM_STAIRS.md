# Mars platform access stairs

This editor tool creates **separate editable stair flights** from selected elevated platform floor objects toward the Mars surrounding terrain. It preserves the existing playable plane, research station, ship, mission objects and generated terrain.

## Setup
1. Merge the PR and pull into Unity. Build the Mars surrounding terrain first via **Tools > Far Away Home > World > Build Mars Surrounding Terrain**.
2. In the **Hierarchy**, select the actual floor mesh of each elevated platform you want connected. Hold **Ctrl** to select multiple floor objects. Select floors, not entire building parent roots.
3. Run **Tools > Far Away Home > World > Add Stairs From Selected Platforms To Mars**.
4. Inspect the new `FAH Mars Platform Access Stairs` root in Scene view. Each generated flight contains individual collidable steps, and can be repositioned or adjusted.
5. Verify that the top step is accessible from the platform and the bottom step reaches the Mars ground. **Save the scene**. Rebuild/bake navigation if enemies or companions need to use the stairs.

## How it works and limits
- The tool locates the existing Mars terrain MeshCollider, calculates an outward direction from the Mars terrain centre, and searches for lower terrain near each selected floor.
- It generates collidable metal treads down to the terrain; no original platform geometry is removed.
- Supports multiple selected platform floors in one operation. It does **not** automatically detect every structure or generate stairs for unselected platforms.
- Intended for relatively flat rectangular floor meshes at least 4m wide. Complex/multi-mesh floors and terrain collisions may require manual adjustment.
- The stairs are **not** NavMesh links or automatically baked walkable geometry; companion AI may need updated navigation or a separate ramp/NavMeshLink.
- Unity compilation and Play Mode have not been tested remotely.
