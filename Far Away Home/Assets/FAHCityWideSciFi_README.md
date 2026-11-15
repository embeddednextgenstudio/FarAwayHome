# Far Away Home — City-Wide Sci-Fi Architecture and Skyscrapers

## Why this update
The original Architecture V2 installer replaced the entire generated facade root every time it was run, making previously decorated buildings revert. This update changes the installer to **incremental add/update**: upgrading a new building keeps other V2 facades.

## Setup
1. Merge the PR and open the actual world scene in Unity Edit Mode.
2. **Tools > Far Away Home > World > Visuals > City-Wide Sci-Fi Builder**.
3. Set an optional **District center** Transform near the intended downtown. Without one, the tool uses the vertical-city root or the average of detected building positions.
4. Enable **Upgrade existing buildings**, **Generate new skyscrapers**, and/or **Neon storefront signs**.
5. Start small: **5–8 existing buildings**, **2–3 new towers**, **5 facade columns**, **8 floors**. High density generates many decorative GameObjects.
6. Click **Scan Buildings and Preview Skyscrapers**. Review the detected building list and cyan wireframe tower footprints in the Scene view.
7. Click **Apply City-Wide Upgrade**. Existing V2 facade sets remain, while matching buildings are updated. New skyscrapers are generated only where the tool finds supported ground and a clear collision footprint.
8. If a location is unsuitable, Undo the operation or remove the generated skyscraper group and retry with a different district center/radius. Save only after inspection.

## Reference-inspired streets
The optional neon street sign pass creates dark panels, glowing borders, and labels such as NOVA CAFE, OPEN 24H, STAR MARKET, NEON BAR and TECH SHOP on eligible building fronts. It is an initial street-atmosphere pass, **not** a complete prop/traffic/wet-road system. Signs are generated in a separate `FAH_Neon_Street_Signs` scene group and can be disabled independently.

## Placement constraints
- Building detection uses name patterns and renderer bounds in the active scene. It may miss buildings with unusual names or include non-building objects whose names look like buildings. Review the scan list.
- Towers are proposed on active Terrain or on colliders with names containing Ground, Terrain or Landscape. Without identifiable ground, **no towers are placed**. This is intentional.
- Tower footprints are checked against physics colliders, with a configurable clearance margin. **Visual-only geometry without colliders cannot be detected**; inspect previews before applying.
- New towers are simple original modular building cores with rooftop details and V2 facade overlays, not imported photorealistic models.
- All procedural towers are under `FAH_Procedural_Skyscraper_District`; use the **Remove Generated Skyscrapers** button to delete their geometry. Generated facade overlays for removed towers may remain until you remove them manually from `FAH_SciFi_ArchitectureV2`.
- Original buildings, road networks, NPCs, mission systems, terrain and PHOENIX GT are not modified. The builder does not automatically save the scene.
- Existing V1 facade overlays can visually overlap V2; disable only the old facade children in `FAH_SciFi_VisualUpgrade` while keeping its lighting, signs, roads and post-processing.
- **Unity compilation and runtime performance have not been verified here.** Check Console and frame rate; lower building counts if needed.
