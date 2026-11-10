# Mission waypoint indicators

Run **Tools > Far Away Home > Missions > Enable Mission Waypoint Indicators** in Main_Scene, then save the scene.

The component `HomecomingWaypointHUD` draws an on-screen objective marker and distance in metres, using the active main camera. The marker follows Homecoming's existing objective references: companion, preparation point, airlock, research station, data core, and return point. During combat it points toward the research station. The installer preserves existing objects and can be rerun.

This PR also moves the Homecoming HUD to the upper-right below the top compass and counts mission robot deaths even if they happen before ClearStation. Reaching ClearStation automatically advances when the required number has already been defeated.

**Check in Unity:** Ensure mission Player and Companion references are populated, and position the existing objective markers at reachable locations. If no waypoint appears, ensure the active FPS camera has the MainCamera tag. These are screen-space directions, not a route through walls; they do not calculate NavMesh paths.

The existing starter FPS 'Eliminate All Enemies' objective and its game-ending win behavior remain separate. This PR does **not** remove that win condition or implement Mission 02. Unity compile/Play Mode testing pending.
