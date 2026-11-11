# Cyber Explorer — angular Mars rover redesign

## Apply to your existing rover

1. Merge this PR and pull changes into Unity.
2. Open `Main_Scene` and save a scene backup.
3. Choose **Tools > Far Away Home > World > Upgrade Rover - Cyber Explorer Styling**.
4. Save the scene. Run again any time to regenerate the styling without stacking duplicate parts.

The tool adds a new `FAH Cyber Rover Styling` child beneath the existing `FAH Mars Exploration Rover`. It does **not** rebuild the rover or change its movement scripts, colliders, seats, camera, companion or physics.

## Visual upgrades

- Cybertruck-inspired flat angular titanium nose, dark graphite inset, body side cladding and roof rails.
- Metallic silver, midnight graphite, ceramic black, electric cyan and small copper/orange accents.
- Full-width cyan front light signature, side running lights, orange rear light bar.
- Extra armor seams, handles, roof spine, cargo ribs, wheel arch brow and suspension detail.
- Six wheel hubs with geometric spokes, parented to the original rotating wheel objects.
- Existing transparent windows remain, so the passenger stays visible.

## Materials and CGAxis

The new accent and cladding materials live in `Assets/FarAwayHomeGenerated/CyberRover/`. Existing CGAxis armor material is not deleted. This upgrade intentionally gives the major chassis panels a brighter metallic finish for contrast on Mars. You can manually assign `FAH Rover - Armor` (modern-blocky) to selected panels if you prefer more textured armor.

**Run this styling tool after the older PBR styling menu**, because that menu can reassign some original rover parts. The new styling child is left untouched by the older tool.

## Limitations

The shape remains a stylized procedural rover inspired by angular electric-truck design, not a replica of any commercial vehicle. The detail parts are cosmetic and have no colliders. Transparent windows and lighting depend on URP scene settings. This has not been compiled or tested in the Unity Editor remotely.
