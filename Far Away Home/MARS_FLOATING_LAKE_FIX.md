# Fix floating Mars lake

## Setup
1. Merge the PR, pull into Unity, and open `Main_Scene`.
2. Save or commit a backup of the scene.
3. Run **Tools > Far Away Home > World > Fix Floating Mars Lake - Carve Basin**.
4. Inspect the lake and shoreline in Scene view and Play Mode; save the scene.

## What it does
- Samples the current terrain elevation around the original 26-metre lake.
- Makes a **new terrain mesh asset** with a localized, smoothly blended depression; it does not overwrite the original Mars terrain asset.
- Updates the terrain MeshFilter and MeshCollider to use the carved copy.
- Lowers the existing water disk to just below the original lowest shoreline sample, and adjusts decorative fish swim height.
- Hides original shoreline rocks if still enabled. The V2 stones may need repositioning or hiding after excavation.
- Prevents accidental repeated carving with a marker on the oasis.

## Limitations
- The existing Mars mesh is relatively low resolution (192 subdivisions over 1.4 km). The basin may have angular shore edges; further mesh subdivision or a higher-resolution localized terrain patch would improve it.
- This is a geometry fix, not a water shader, physics, terrain painting, or a realistic hydrological simulation.
- If terrain and oasis have been moved independently or the terrain mesh has been replaced with another source, inspect the result carefully.
- To revert, restore the terrain MeshFilter and MeshCollider shared mesh to the original terrain asset and reset the lake surface height, or use Undo immediately after applying. The marker records the original mesh asset path.
- Unity Editor compilation and scene testing have not been performed remotely.
