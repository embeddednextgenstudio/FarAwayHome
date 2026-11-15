# Silver-Blue Sci-Fi Graphics V2

A first, **opt-in architectural detailing pass** based on the bright silver-blue/cyan visual direction. Adds actual layered facade geometry to selected Unity primitive cube walls: armor plates, graphite vent insets, cyan emissive strips, and metallic URP materials.

## Unity setup
1. Merge/pull this PR; open the scene in **Edit Mode**.
2. Select a **single building wall** made from a Unity primitive Cube. Do not select the nightclub or the entire city for the first test.
3. Open **Tools > Far Away Home > World > Visuals > Silver-Blue Graphics V2**.
4. Click **Use Selected Scene Object**, then **Create Silver-Blue Materials**.
5. Click **Apply Sci-Fi Wall Upgrade**.
6. Inspect both sides in Game/Scene view. The decorative panels appear on the **local negative-Z face** of each wall. If you see them on the wrong side, rotate the wall or choose another wall.
7. To revert, select the same wall and click **Remove Generated Details From Target** or use Undo.

## Scope and limitations
- Designed for box-shaped **Unity primitive Cube walls** with local X and Y scales of at least 1.5. Non-cube/imported meshes are skipped.
- Only decorates the **front (-Z)** of each qualifying cube; it does not automatically infer street-facing direction.
- Generated children have **no colliders**, so gameplay, doors and navigation remain unaffected.
- Existing wall materials and meshes are left untouched. Decorative geometry is removable via Undo or the remove button.
- Preset materials are solid-color URP Lit metallic/emissive materials. This PR adds real geometric depth, but **does not generate photorealistic PBR texture maps**; use the separate Procedural Sci-Fi PBR Textures generator (PR #183) for texture assets.
- Avoid applying this to glass windows, floors, or the nightclub. If a parent contains many cubes, choose a low **Maximum walls** and inspect results.
- Extra geometry adds draw calls. Test performance before widespread use. No scene auto-save.
- **Not compiled or Play Mode tested in Unity.** Check Console and inspect the selected wall before saving.
