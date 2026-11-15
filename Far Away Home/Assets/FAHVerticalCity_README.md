# Far Away Home — Vertical City Infrastructure (Phase 1)

This is an **opt-in infrastructure prototype** inspired by a multi-level sci-fi metropolis. It does not create skyscrapers, AI traffic, automated intersections, or a full city.

## Build

1. Open the target scene in Unity **Edit Mode**.
2. Optionally select a scene Transform to serve as a district anchor (the builder's anchor field).
3. Open **Tools > Far Away Home > World > Vertical City > Create Three-Level District**.
4. Adjust street, middle and skyway heights; road width; district length; bridge width; supports and lifts.
5. Click **Create / Replace Vertical District**. It creates the scene root `FAH_VerticalCity_Infrastructure`.
6. Inspect the district in Scene view. Move the **entire root** to a clear area if it intersects existing buildings or terrain. Check the ramp approaches and vehicle clearance before driving.
7. Press Play, drive PHOENIX GT on the road/ramp colliders, and test lift pads with the Player-tagged character using **E**.
8. Save the scene when satisfied.

## Generated geometry

- Three road levels (street, middle, skyway) with drivable ramps between them, using solid box colliders.
- Two upper pedestrian skybridges with rails and separate lift landing platforms.
- Cyan road edge accents and optional structural supports.
- Three cyclic teleport-style lift pads (ground → middle → upper → ground). These are **not animated elevator cabins**. They require the actor's collider to carry the Player tag and the player's movement system to tolerate teleportation.
- All content is parented under a single removable root; rebuilding or removing changes only that root. Materials are generated as reusable assets under `Assets/FAHVerticalCityMaterials`.

## Limitations / next phases

- Road widths and height transitions are configurable, but the generated network is a **fixed three-level example layout**, not a general-purpose road spline or automatic connection to existing buildings. For custom roads, use the separate Futuristic Road Builder.
- Ramp slopes depend on the chosen level heights and district length. Test the PHOENIX GT's ground clearance and wheel colliders. If a ramp is too steep, increase district length or reduce height difference.
- Pedestrian bridges have collision, but do not automatically bake navigation or create NPC links. Bake a connected NavMesh / off-mesh links as appropriate.
- No terrain deformation, no automatic supports-to-ground probing, no collision avoidance with existing buildings, no animated elevator, and no NPC traffic.
- The existing nightclub, habitat, Asuna, UMA dancers, missions, FPS controller, and PHOENIX GT scripts are not modified.
- The feature has not been compiled or tested inside the user's Unity project; verify after merging.
