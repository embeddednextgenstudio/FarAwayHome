# Far Away Home — Sci-Fi Visual Upgrade (Phase 1)

This is a **reversible visual pass** over the existing vertical city. It was designed for the project's Universal Render Pipeline 17.6 package and does not alter gameplay.

## Installation

1. Merge the PR, pull, and open the world scene in **Edit Mode**.
2. Go to **Tools > Far Away Home > World > Visuals > Install Sci-Fi City Visual Upgrade**.
3. Optionally drag **one or two actual building GameObjects** from the Hierarchy into the facade fields. Avoid selecting a large world root or terrain; windows are generated on the *world -Z-facing bounding-box side* of each selected building.
4. Keep road panels, signs, architectural lights and post-processing enabled initially. For weaker hardware, turn off accent lights and reduce panel density.
5. Click **Install / Replace Visual Upgrade**. A new scene root named `FAH_SciFi_VisualUpgrade` is created.
6. Inspect placement of window overlays and billboards. You can move their generated children to align with your architecture.
7. In the active camera's URP camera settings, **enable Render Post-processing**. For luminous bloom, also enable **HDR** where supported. URP bloom may require a compatible renderer/camera setup.
8. Press Play and compare with/without the visual upgrade by toggling its root GameObject. Save the scene when satisfied.

## What it actually builds

- **Road surface detailing:** dark engineered panels, transverse seams, amber edge guides and cyan center dashes on the existing three-level road and ramps; small waypoint beacons on existing spline roads. All overlays are non-colliding and do not replace the original road colliders.
- **Building facade overlay:** optional modular ribs, window frames and patterned illuminated/dark windows on up to two selected building bounds. This is decorative geometry, not a true architectural remodel, and needs manual alignment on non-axis-aligned or irregular buildings.
- **Billboards:** PHOENIX GT and FAR AWAY HOME display props; the default placements are illustrative and should be adjusted to fit the scene.
- **Accent lights:** a small number of non-shadow-casting blue fill lights near elevated roads.
- **Optional atmospheric haze:** a sparse, low-opacity URP particle emitter for local distance softness; not true volumetric fog. You can disable its generated child if it obscures the view.\n- **Cinematic URP volume:** bloom, ACES tonemapping, contrast, cool color filter, restrained vignette and adjustable exposure/saturation. It uses its **own dedicated VolumeProfile asset** and does not edit the existing camera, lighting or URP renderer asset.

## Safety / removal

- The tool only adds/replaces `FAH_SciFi_VisualUpgrade`; it does **not** modify your existing building materials, geometry, road colliders, FPS controller, missions, NPCs, club, Asuna or PHOENIX GT.
- **Remove Visual Upgrade** deletes only the generated scene group; the reusable materials/profile assets remain in `Assets/FAHSciFiVisualAssets` for safety.
- The post-processing volume is global and can affect the appearance of the entire active scene, including the nightclub. Disable its generated child if you want to compare without it.
- If an effect is too bright, reduce Bloom intensity, adjust post exposure, or disable the corresponding child/group. The generated billboard placement and window overlays may require manual adjustment.
- This pass **does not implement real volumetric fog, ambient occlusion, reflection probes, physically based texture maps or bespoke building meshes**. SSAO requires a compatible URP Renderer Feature configured in your project; do not assume it is enabled.
- Generated materials use solid colors and metallic/smoothness values, not imported PBR texture assets. High-resolution tiling textures and atmospheric depth are suitable follow-up phases.
- **Not compiled or play-tested in Unity here.** Check the Console and performance on your target platform.
