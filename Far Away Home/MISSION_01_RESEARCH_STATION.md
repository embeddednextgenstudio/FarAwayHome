# Mission 01 — Research Station and Robot Encounter

This PR extends Mission 01 with a **three-room research-station blockout**, visible data core, and a safe way to place three instances of **your existing robot prefab**. It connects enemy `Health.OnDie` events to the mission kill counter.

## Setup in Unity
1. Merge this PR and pull. Open `Assets/Main_Scene.unity`.
2. If needed, run **Tools > Far Away Home > Missions > Install Mission 01 - Homecoming**.
3. Run **Tools > Far Away Home > Missions > Build Mission 01 Research Station**. It creates `FAH Mission 01 - Research Station` with entrance lobby, abandoned laboratory, data vault, and a glowing data core.
4. Move the station root into a suitable playable exterior area. The default location is an offset from the spaceship and may be disconnected from the terrain.
5. In the **Project** window, select a known-working **enemy robot prefab** with the FPS `Health` component.
6. Run **Tools > Far Away Home > Missions > Populate Station With Selected Enemy Prefab**. This creates 3 enemy instances and assigns their `HomecomingHostileObjective` trackers.
7. Verify enemy height, team/AI setup, line of sight and navigation; **bake/update NavMesh** if required. Move the mission's airlock/preparation/return markers to actual accessible points.
8. Save the scene and enter Play Mode. Complete briefing and preparation, interact at the airlock, travel to station, kill all 3 bots, interact near the data core, return and debrief.

## Notes and limits
- Existing ship, player, companion and other enemy prefabs are preserved.
- Installer runs are repeat-safe: station and enemy group are not duplicated. Existing positions remain editable.
- Enemy deaths are counted only while mission is in **ClearStation**. Avoid fighting mission bots before arriving; consider placing them deeper inside or using a mission-activated spawn wave later.
- The station is a simple modular blockout with primitive meshes, not a final art pass. Its floor and walls have colliders. Navigation is **not baked automatically**.
- The data core is a visual primitive. Mission interaction is handled by `HomecomingMission`; it is not a physical inventory item and remains visible after collection.
- There is no automated teleport/travel between ship and station, and the station may not be reachable without manually positioning it in your scene. No save/checkpoint or scripted voice/dialogue yet.
- The selected enemy prefab must already work in this project. This tool does not invent or replace AI behavior.
- Unity compilation and Play Mode have not been tested remotely.
