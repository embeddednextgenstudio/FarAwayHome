# Mars Environment Polish V2

This opt-in Editor pass improves the generated Mars oasis from PR #70 without touching mission scripts, spaceship, platforms, terrain meshes, or fish behavior.

## Run
1. Merge the PR and pull in Unity. Ensure the original Mars terrain and `FAH Mars Oasis and Vegetation` are in the scene.
2. Save or commit a backup of the scene.
3. Run **Tools > Far Away Home > World > Polish Mars Oasis V2**.
4. Inspect `FAH Mars Oasis and Vegetation/FAH Oasis V2 - Naturalistic Details` in the Hierarchy.
5. Save the scene after checking placement.

## Changes
- Hides (does not delete) original oversize mushroom-like vegetation and evenly distributed boulders.
- Adds smaller vertically layered tree canopies, sparse groves, low shrubs, dry grasses, irregular rocks and shoreline stones.
- Applies a muted blue-green water material to the existing lake surface. Fish are preserved.
- Uses seeded random placement and terrain MeshCollider sampling; rerunning won't duplicate details.

## Limitations
- The lake is still a flat surface mesh. No terrain excavation, depth simulation, water physics, or fish gameplay has been implemented.
- Vegetation is stylized primitive geometry, not scanned photorealistic assets. This pass does not adjust global lighting or the existing Mars terrain material; those require a separate material/lighting review.
- Existing terrain can intersect the lake. Verify in Scene view and manually adjust if necessary.
- If you want the original vegetation back, enable its `Trees and vegetation` and `Rocks and boulders` groups under the oasis. Delete the V2 child to remove the new details.
- Not tested inside the Unity Editor; report any compile errors or placement issues.
