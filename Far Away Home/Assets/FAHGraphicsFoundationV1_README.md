# Far Away Home — Graphics Foundation V1

A safe first step toward better materials and lighting across the sci-fi world. This tool is **opt-in** and does not automatically replace the entire city's materials, alter render-pipeline assets, or touch gameplay.

## Open
Unity Edit Mode → **Tools > Far Away Home > World > Visuals > Graphics Foundation V1**.

## Recommended first test
1. Make a scene backup or commit before editing.
2. Click **Create / Update Shared Material Library**. Seven reusable URP Lit materials are created under `Assets/FAHGraphicsFoundation/Materials`.
3. Select **one test building or a single wall mesh**. Choose the target and surface preset. If you select the whole building, note that **Include child renderers** applies the **same** preset to every child mesh, including window meshes; turn it off or select individual meshes for careful treatment.
4. Click **Apply Preset To Target**. Use Undo if the result isn't right.
5. Optionally select your building root and click **Add / Refresh Local Lighting** to create a baked reflection probe. A probe requires baking in Unity before its reflected environment becomes available.
6. Compare before/after in Game view and inspect performance before repeating.

## Custom textures
The **Create Custom Textured Material** button accepts optional albedo/base color, normal, metallic-smoothness and occlusion textures. It creates a separate URP Lit material asset and selects it in Project; **it does not automatically assign it**. Assign it manually or with Unity's Inspector.

URP Lit metallic-smoothness packing expects **metallic in R** and **smoothness in A**. Ambient occlusion typically uses the **G channel**. Import normal maps as Unity **Normal map** texture type. Texture sources are not bundled; you can use properly licensed assets from ambientCG or other libraries.

## Notes and boundaries
- Presets are reusable starter materials with solid colors and PBR controls, **not full photographic PBR texture sets**. Importing good texture maps is the next stage.
- Updating the shared material library intentionally resets those preset assets to the default palette; custom materials are separate.
- Optional fill lights are realtime and can affect performance. The tool deliberately avoids creating many lights by default.
- Reflection probes use baked mode and need a Unity lighting/reflection bake. For large environments, size and position the probe carefully.
- No automated lightmapping, LOD generation, mesh modification, post-processing volume, global fog, or scene-wide replacement is performed in V1. These require project-specific testing.
- Material assignment uses Undo. Generated lighting is in a removable `FAH_Graphics_LocalLighting` child group. No automatic scene save.
- **Not compiled or Play Mode tested in Unity**. Review Console output and visual results before saving.
