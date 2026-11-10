# Exterior Spaceship Entrances

Apply to the existing generated spaceship, not a new ship.

1. Merge PR, pull Unity files and exit Play Mode.
2. Open the scene containing **FAH Giant Spaceship - Generated**.
3. Choose **Tools > Far Away Home > Add Exterior Airlock Entrances**.
4. Save scene. The generator replaces four selected sealed exterior bulkheads with wall segments, an open doorway, animated non-colliding sliding panels, glowing frame, and boarding platform.
5. Find entrances at **Engineering (West)**, **Cargo Bay (East)**, **Armory (South)** and **Hangar (North)**. Each has an **Exterior Airlock Entrance - ...** child.
6. Rebuild NavMesh to include the boarding platforms and interiors. Verify the exterior terrain/platform reaches each entrance; these 8m platforms do not automatically bridge arbitrary gaps to the Main Hub.
7. Optional: assign door open and close MP3 clips to each **Spaceship Sliding Door** component. Test from both sides in Play Mode.

The upgrade is repeat-safe: it skips an entrance if its generated root already exists. It does not change the existing internal doors, companion, ALLY CAM or gameplay.

**Important:** Exterior panels are visual-only (no colliders), intentionally preventing player/companion trapping. The static wall segments have colliders. These are not airtight or physically locking airlocks. If the ship is floating above the world, add stairs, ramps or a connecting bridge yourself.

Unity compilation, Play Mode and Xbox hardware testing have not been performed.
