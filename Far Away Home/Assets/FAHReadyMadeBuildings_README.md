# Ready-Made Sci-Fi Buildings

This replaces the cumbersome per-room workflow with **one-click, standalone buildings**.

## Unity steps
1. Merge/pull this PR, open your world scene in **Edit Mode**.
2. Open **Tools > Far Away Home > World > Buildings > Create Ready-Made Sci-Fi Building**.
3. Choose **PlayerHome** (recommended first), **ApartmentBlock**, or **StreetShop**.
4. Select a scene Transform near a clear, level building site and assign it to **Placement anchor**. Its rotation sets the building's front direction (front faces local -Z).
5. Optionally assign AudioClips for the doors and enable built-in furniture and lighting.
6. Click **Create Complete Building**. The new building root is selected automatically.
7. Inspect placement and collisions in Scene view; Undo and retry if necessary. Save the scene when satisfied.

## Included
- **PlayerHome:** standalone furnished one-story home with a bed, cabinet, sofa, table, illuminated screen, bedroom partition, two automatic sliding doors, a real exterior doorway, rear window and lighting.
- **StreetShop:** standalone shop with counter, shelves, bedroom/back room, entrance, window and lights.
- **ApartmentBlock:** three levels using the same modular interior template, external decks and simple access ramps. **Ramp landings are basic and may require manual alignment**. For a reliably playable first test, use PlayerHome.
- Functional door panels have colliders and open automatically when the Main Camera approaches. Optional 3D open/close audio is assigned through the editor window.
- Empty NPC home and furniture anchors are included for manual population.
- The original world, existing bed, roads, missions, NPCs, nightclub and other buildings are untouched. All generated building parts are children of the new root and can be moved or deleted together.
- No external prefabs or texture imports are needed. Materials are created in `Assets/FAHReadyMadeBuildingMaterials`.

## Limitations
- The buildings are procedural, stylized Unity primitives with emissive accents, not hand-authored detailed meshes or imported PBR textures.
- The original character's bed is **not moved** into the new building; the new home contains its own bed prop.
- No NPCs are spawned automatically. Existing NPC routines are not changed.
- Placement does **not** perform terrain or obstacle avoidance; choose a clear site.
- The upper-floor apartment access ramps are visual/basic and should be inspected and adjusted before use.
- No scene auto-save. Undo is supported.
- Unity compilation and Play Mode tests have **not** been run in this environment. Check the Console and door interactions before saving.
