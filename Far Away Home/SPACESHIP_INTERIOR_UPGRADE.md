# Spaceship Interior Upgrade

## Apply to the spaceship already in your scene

1. Merge the PR and pull the changes into Unity.
2. Open the scene containing **FAH Giant Spaceship - Generated**.
3. Select **Tools > Far Away Home > Upgrade Spaceship Interiors**.
4. Expand any of the nine rooms in the Hierarchy; each now has a **Sci-Fi Interior Upgrade** child containing decorations, lights and doors.
5. Save the scene. The command skips already upgraded rooms to avoid duplicate details.

This upgrade is additive: it does **not** rebuild, relocate, or delete the existing ship. It also does not change the player, female companion, camera, dialogue, bed or AI scripts.

## Features

- Metal bulkhead trim and panel accents, emissive cyan/amber strips, two non-shadow-casting point lights per room
- Bridge command chair and terminals; reactor warning lights; crew lockers; medical monitors; cargo/hangar floor guides; atrium wayfinding displays
- Proximity-based paired sliding panels at the interior room entrances, reacting to a Player-tagged object or the existing female companion component
- Decorative door panels deliberately **have no colliders** so they do not block NavMesh agents. Existing bulkhead walls and floors retain their original colliders.
- Materials are saved to `Assets/FarAwayHomeGenerated`

## Important setup and limitations

- This is an upgraded **blockout**, not finished AAA-quality assets or physically sealed working airlocks.
- Sliding doors are visual-only, not secure physical barriers. The player can pass through closed panels. Use a separate collider/AI door system if physical locking is required.
- The player must have the `Player` tag for automatic doors to detect them. The companion is detected by its `MainHubFemaleSoldierCompanion` component.
- A room's door animation opens as the player/companion approaches; door sound clips are not included.
- Generated lights add rendering cost. Adjust or remove lights on Xbox if performance is low.
- Bake/rebuild the NavMesh on the generated floors before expecting companion pathfinding in the ship.
- The upper hull and room ceilings can hide the interior in Scene view; temporarily disable them for inspection.
- Unity compilation, Play Mode, and Xbox hardware testing have not been performed.
