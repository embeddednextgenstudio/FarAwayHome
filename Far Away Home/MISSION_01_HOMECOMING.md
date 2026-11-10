# Mission 01: Homecoming — Foundation

First playable mission goal: wake on ship, brief with companion, prepare, depart, fight bots, retrieve research data core, return home, debrief.

## Install
1. Merge the PR, pull and compile Unity.
2. Open `Assets/Main_Scene.unity`.
3. Run **Tools > Far Away Home > Missions > Install Mission 01 - Homecoming**.
4. Select `FAH Mission 01 - Homecoming`. Assign **Player** and **Companion** if not auto-found. Reposition its five child markers in the Scene view to real reachable spots; the station is NOT built yet. Save scene.
5. Enter Play Mode. Use **E / Xbox X** near companion and the objective markers. Mission progress appears at top left. The airlock interaction arms deployment; then entering the station radius advances to combat.

## Current stages
Briefing (interact near companion) -> Prepare (interact at equipment marker) -> Deploy (interact at airlock, then enter station radius) -> ClearStation (count kills) -> RetrieveCore (interact near core marker) -> ReturnHome (interact near return marker) -> Debrief (interact near companion) -> Complete.

## Honest current limits
- **Mission foundation only**, not yet a finished 15–20-minute playable mission. No research-station environment, travel transition, data-core prop, enemy spawn wave, dialogue trigger, save-game persistence or rewards are created.
- `HostilesRequired` defaults to **0** for testing, so combat is skipped. To require kills, set a positive number AND have an enemy death handler call `HomecomingMission.ReportHostileDefeated()` for each qualifying death; that event integration is not yet implemented.
- Companion briefing/debrief currently use the separate mission interaction near the companion, not the companion dialogue UI.
- Marker positions are placeholders and might be outside walkable level geometry; **move them before testing**.
- Installer is repeat-safe and preserves marker positions after the first install. It does not delete existing level content.
- Controller/keyboard interactions use the project's Input System package.
- Unity compile and Play Mode testing remain necessary.

## Next build steps
Wire enemy deaths to mission progress, add a real research station and data-core pickup, make briefing/debrief flow through CompanionDialogue, add checkpoint/save persistence, then test the complete loop.
