# Sci-Fi Architecture V2 — Far Away Home

## Use in Unity

1. Merge this pull request and open your existing city scene in Edit Mode.
2. In the Hierarchy, select one or more **individual buildings** (for example `Modular habitat 3-3` and `Modular habitat 3-2`). Avoid selecting terrain, the entire city, or an NPC.
3. Open **Tools > Far Away Home > World > Visuals > Sci-Fi Architecture V2**.
4. Click **Add Selected Buildings**. The selected buildings appear in the list.
5. Set **Window columns**, **Window floors**, **Facade clearance** and optional four-sided facades, balcony ledges, mechanical panels and neon.
6. Click **Build / Replace Architecture V2**.
7. Disable the *old* facade-overlay children inside `FAH_SciFi_VisualUpgrade` to avoid having both window systems visible simultaneously. **Do not delete the V1 root** if you want to keep its road details, lights, signs and post-processing.
8. Inspect the new windows, ledges and corners from all sides. Save the scene only when satisfied.

## Improvements over V1

- Layered dark recess panels and glass set behind projecting metallic window lintels, sills and jambs.
- Structural floor bands and vertical ribs for stronger architectural relief.
- Mixed blue, amber, white and dark windows instead of a uniform neon grid.
- Optional service balconies, ventilation units, cyan corner accents and amber floor highlights.
- Optional four-sided building treatment.
- Rebuildable, removable scene root: `FAH_SciFi_ArchitectureV2`.

## Limitations

- This is a **procedural geometry overlay**, not actual cut-out window openings in the original building meshes. Existing building walls remain intact and facade depth is simulated by layered surface geometry.
- Building bounds are world-axis-aligned. Rotated, L-shaped, irregular or deeply recessed buildings may need manual adjustments or a different facade system.
- The tool is intended for medium-size individual buildings; oversized and invalid selections are skipped.
- High window counts and four-sided detail create many GameObjects/draw calls. Start with two buildings and lower columns/floors if FPS drops.
- Generated objects are decorative and have no colliders. Original architecture, NPCs, missions, vehicles, terrain, and road collisions are unchanged.
- Removing Architecture V2 deletes only its generated scene group, leaving its reusable material assets under `Assets/FAHArchitectureV2Materials`.
- This change does **not** replace the V1 post-processing setup, create texture maps, or adjust global lighting.
- Not compiled or Play Mode tested in the Unity editor here. Please check the Console after merging.
