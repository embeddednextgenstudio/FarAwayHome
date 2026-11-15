# Far Away Home — Graphics V3 Detailed Facades

Inspired by the supplied silver-blue sci-fi wall reference, this **opt-in** editor tool builds more elaborate architectural surfaces than V2: original brushed titanium PBR PNG maps, chamfered plates, dark recessed backing, mechanical service vents, blue-steel trim, fasteners, cyan emissive strips, and optional subtle cyan point lights.

## Use

1. Merge and pull the PR. Open Unity in **Edit Mode**.
2. **Remove any existing V2 details** on the wall you plan to test (Silver-Blue V2 → Remove Generated Details From Target) so the two overlays don't intersect.
3. Select **one primitive Cube wall** in the Hierarchy.
4. Point the **Scene view camera** toward the exterior face of that wall.
5. Open **Tools → Far Away Home → World → Visuals → Graphics V3 Detailed Facades**.
6. Click **Use Selected Scene Object**, leave **Face Scene View Camera** and **Protect named doors / windows** enabled.
7. Click **Generate Original V3 PBR Materials**, then **Build Detailed Facade On Target**.
8. Inspect the facade, nearby entrances and windows in Scene and Game view. Adjust **Armor plate width** and reapply if necessary.
9. Revert using **Remove V3 Facades From Target** or Undo.

## Generated assets

The editor writes original 256/512/1024 PNG maps under `Assets/FAHGraphicsV3/`: titanium base color, normal, metallic/smoothness (R/A), and occlusion (G). It creates four ready-to-use URP Lit materials. These are stylized procedural textures, not photographic scans. Rerunning generation overwrites these specific generated PNGs.

## Safety and limitations

- V3 is **not a scene-wide automatic replacement**. It operates on selected Unity primitive Cube walls; optional child-wall traversal has a wall-count limit.
- Generated details are children named `FAH_V3_DetailedFacade` and have **no colliders**. Original wall meshes, colliders, scripts, NPCs, doors, windows, roads and existing material assignments are not modified.
- Named-door/window protection scans nearby sibling objects and conservatively skips panel cells that intersect their bounding volumes. **This is heuristic**: it cannot detect unnamed openings, openings cut directly into a mesh, or all custom door setups. Inspect the result before saving. For complex entrances, use V3 only on uninterrupted wall sections.
- Facades are attached to the cube face oriented toward the Scene view camera. If the wrong side is decorated, reposition the Scene camera and rerun.
- Many small objects and point lights can increase draw calls and affect performance. Begin with one wall and disable optional point lights when applying broadly.
- Existing V2 facade objects are not removed automatically; remove them manually to avoid visual overlap.
- No scene auto-save or render-pipeline changes. Not compiled or Play Mode tested in Unity.
