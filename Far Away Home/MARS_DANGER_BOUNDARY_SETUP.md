# Mars invisible boundary + danger warning

1. Merge this PR and pull into Unity.
2. Open Main_Scene with **FAH Mars Planetary Surroundings** already generated.
3. Run **Tools > Far Away Home > World > Add Invisible Mars Boundary and Audio Warning**.
4. Select **FAH Mars Invisible Boundary** in the Hierarchy.
5. In **Mars Danger Boundary (Script)**, drag your spoken recording into **Warning Clip**. A WAV or imported AudioClip works. No audio asset is bundled.
6. Save the scene and enter Play Mode. Walk toward the edge of the mountain terrain.

## Behavior
- Four tall **BoxColliders**, with no MeshRenderer, form solid invisible walls around the terrain mesh's rectangular world-space bounds, inset by 3 metres.
- **Warning Distance** defaults to 35 metres from the wall. **Reset Distance** defaults to 55 metres. The warning fires once when entering the danger zone, then re-arms after moving back beyond reset distance.
- **Repeat Cooldown** defaults to 15 seconds; enable **Repeat While Near** if you want periodic reminders.
- **Warning Source** is a 2D AudioSource for a helmet/radio announcement, unaffected by spatial distance.
- If you leave **Warning Clip** empty, the barriers still work but no sound plays.
- The boundary root is repeat-safe. Re-running the menu selects it instead of duplicating walls.
- If you later reshape/resize/relocate the terrain, delete **FAH Mars Invisible Boundary** and rerun the tool to recalculate the perimeter.

## Important notes
- This is a rectangular collision perimeter around the **outer terrain mesh**, not a contour-following mountain ridge. It does not automatically fence interior cliffs, holes or inaccessible mountain slopes.
- The tool chooses the largest MeshRenderer under the terrain root; inspect the four colliders in Scene view to confirm placement, especially if your terrain hierarchy is unusual.
- The wall colliders are 500 metres high (or higher for tall terrain). Players with a custom movement controller that ignores physics collisions may still pass through them.
- Existing terrain, lake, atmosphere, missions, and navigation are not changed.
- Unity Editor and Play Mode testing remain to be done locally.
