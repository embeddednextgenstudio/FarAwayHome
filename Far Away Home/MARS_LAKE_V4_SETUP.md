# Mars Lake V4 — Terrain and Water Correction

This pass targets the two problems shown in the current game screenshot: pink water under strongly tinted lighting and a raised, flat shoreline.

## Install
1. Merge the PR, pull, and open `Main_Scene`.
2. **Save a backup of the scene** before applying. Ensure the original Mars terrain, oasis, and V3 lake are present.
3. Run **Tools > Far Away Home > World > Fix Mars Lake V4 - Terrain and Water**.
4. Inspect the new `FAH Mars Lake V4 - Corrected` under `FAH Mars Oasis and Vegetation/Oasis lake and fish`.
5. Check from player eye height and save if acceptable.

## What it changes
- Creates a separate terrain mesh asset with a locally sculpted, irregular lake depression; updates the existing terrain MeshFilter and MeshCollider to match.
- Replaces V3's lit/translucent pink-looking water with a controlled **opaque teal URP Unlit material**. This is intentional to remove the strong lighting color cast; it does not yet simulate transparent water.
- Generates a shoreline band sampled against the **updated** terrain collider, instead of a flat rim.
- Preserves fish movement, hides V3 without deleting it, and prevents accidental repeated application.

## Important limitations
- The Mars mesh is still coarse (192 subdivisions over 1.4 km). Shoreline may have faceted areas or imperfect intersections. A local high-resolution terrain patch is the next step if this remains visible.
- The V4 water is opaque by design; fish underneath may not be visible from above. It has no reflection, refraction, waves or physics.
- The shore band is still procedural geometry and can overlap existing pebbles or reeds from V2/V3.
- V4 does **not** alter global lighting, post-processing or the existing red terrain material.
- Unity compilation and visual testing have not been performed remotely.

## Revert
Immediately use Unity Undo if possible. Otherwise disable V4, re-enable V3, and restore both terrain MeshFilter and MeshCollider to the prior mesh asset. The V4 marker records the previous terrain asset path. Do not delete the prior terrain mesh asset.
