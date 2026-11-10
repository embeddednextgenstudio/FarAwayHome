# Mars Lake V3

## Install
1. Merge PR and pull in Unity. Open Main_Scene.
2. Back up/save your scene. Ensure the original oasis exists.
3. Choose **Tools > Far Away Home > World > Upgrade Mars Lake V3**.
4. Inspect **FAH Mars Oasis and Vegetation / Oasis lake and fish / FAH Mars Lake V3**.
5. Check in Game view and save if satisfactory.

## Changes
- Replaces visible circular water disk with a smaller, irregular shoreline and translucent blue-green URP water material.
- Adds subtle water bobbing, shoreline band, pebbles and reed tufts.
- Hides the old water GameObject without deleting it; original fish are preserved.
- Repeated runs don't duplicate the V3 lake.

## Limitations
- This is a **visual pass**, not a new terrain excavation. The V2 basin remains approximately circular, so steep terrain or low-resolution shore edges may intersect the new water/rim. Adjust scene placement or terrain as needed.
- Transparency depends on project rendering settings; the tool creates a URP Lit transparent material with Standard shader fallback.
- The shoreline band is a flat mesh and pebbles are primitive geometry. No buoyancy, water physics, or fish gameplay.
- Water movement is very subtle and only animates the water surface, not the fish or collider.
- To revert, disable the V3 group and re-enable the original `Shallow water surface (decorative)` object.
- Changes have not been compiled or visually tested in the Unity Editor.
