# Far Away Home prioritized improvement backlog

## P0 · First milestone: verified Homecoming vertical slice

### Batch 1 · Establish the intended launch path

Trace the normal launch flow to its mode selection and reproduce the observed Homecoming gating with an isolated QA save profile. Choose a supported way for a player to start Homecoming. If the menu flow lacks one, make the smallest change at mode selection and mission activation. Keep the Free Roam and Penal Colony gates scoped to their own modes.

First inspection points within the Unity project are `Assets/scripts/FarAwayHomeCinematicIntro.cs`, `Assets/FPS/Scripts/Gameplay/FreeRoamSession.cs`, `Assets/FPS/Scripts/Gameplay/PenalColonyCampaign.cs`, `Assets/FPS/Scripts/Gameplay/HomecomingMission.cs`, and `Assets/FPS/Scripts/Gameplay/HomecomingWaypointHUD.cs`. The exact implementation diff depends on the reproduced launch path.

Expected result is a Homecoming briefing and waypoint reached from the normal launch flow without Inspector assistance. Main risks are accidentally starting Homecoming in existing modes, resuming the wrong save slot, and unlocking rewards in the working profile. Verify the three mode entry paths, original save isolation, and the briefing on keyboard and controller before extending the batch.

### Batch 2 · Verify and repair the playable route

Complete briefing, preparation, airlock, station traversal, three hostile kills, data-core recovery, return, and debrief from the approved entry path. Check objective and waypoint updates after each transition. Record traversal with the companion, recovery after death or retry, and the first reproducible blocker. Make targeted scene or code changes only where a failure warrants them.

### Batch 3 · Verify completion, persistence, and packaged play

Verify that rewards unlock once and survive restart. Define and test the intended behavior for restarting partway through the mission. Launch the packaged Windows build and replay the full slice against an isolated QA profile, including keyboard and controller interaction and a regression smoke pass in Free Roam and Penal Colony.

## After the first milestone

Prioritize confirmed save/load, mission-critical performance, and regression coverage findings. Schedule broader UI, architecture and presentation changes after the playable slice has a baseline.

## 25 November 2026 reprioritization

| Priority | Status | Next check |
| --- | --- | --- |
| P0 · Homecoming launch | Implemented in source. Playthrough pending. | From IntroMenu start Homecoming by mouse, keyboard and controller, then reach the first invasion objective. Start Free Roam separately with an isolated profile. |
| P0 · Main city mission route | Implemented in source. Objective input conflict fixed in this batch. | Stay in Glass Meridian. Verify ground fight, pursuit, launch, orbital combat, landing, holdouts, recorder and debrief. At the recorder and debrief, test E/X with another civilian nearby. |
| P0 · Death recovery and reward | Partially implemented. | Verify recovery during each combat phase and confirm the completion reward unlocks once. Define mid-mission restart behavior and slot isolation. |
| P0 · Build and regression | Planned. | Record effective build profile and hardware. Run a current Windows build against an isolated QA profile and automate the first reproducible mission regression. |
| P1 · Combat, companion, vehicles and UI | Partially implemented. | Address failures encountered in the P0 walkthrough. |
| P2 · Living City | Updated in source. Playthrough pending. | Check work and return trips, audible conversation, gunfire reactions, NPC theft and police pursuit in Free Roam. |
| P3 · Expansion | Planned. | Revisit after the opening, persistence and performance baseline are established. |
