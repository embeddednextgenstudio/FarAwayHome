# Cinematic Spaceship Detail Pass

Adds an **optional, non-destructive** visual detail layer to the existing nine-room spaceship and its connecting passages.

## Apply
1. Merge the pull request and pull the latest files into Unity.
2. Open the scene with `FAH Giant Spaceship - Generated`. Exit Play Mode.
3. Select **Tools > Far Away Home > Add Cinematic Spaceship Detail**.
4. Expand **Central Atrium > Cinematic Sci-Fi Detail Pass** to inspect the new details.
5. Save the scene. Running the command again skips areas already upgraded.

## What's added
- Metallic PBR-inspired materials, inlaid deck tiles, structural ribs, ceiling beams, white/cyan illuminated strips, framed door portals
- Additional control stations and display surfaces, bridge navigation display, reactor warning strips, cargo guide lines
- Large geometric holographic navigation orb in the Central Atrium
- Corridor panels, illuminated guides and restrained realtime fill lights

## Safety and limitations
- All generated geometry in this pass is **decorative and has no colliders**, so existing door openings, player movement, and NavMesh paths are not physically blocked.
- Existing automatic doors, gameplay scripts, bed, companion and ALLY CAM are unchanged.
- The generated artwork is a detailed blockout, **not a faithful recreation** of the supplied reference artwork. High-end realism needs authored models, PBR textures, light baking, reflection probes and post-processing.
- The command does not change original scene walls, ceiling, or materials; those remain visible underneath the decorative layer.
- The hologram is static, not interactive.
- Decorative objects add draw calls; profile on Xbox before shipping. Consider static batching, mesh combining and baked lights for production.
- Unity compilation, Play Mode and Xbox hardware testing have not been performed.
