# Far Away Home project health report

Initial audit, 22 November 2026

## Scope and evidence

Inspected the local checkout, Unity settings, Homecoming and mode-selection code, and the already-running Unity session. Local `main` was two commits ahead of the locally recorded `origin/main` and had working-tree changes. The remote branch was not refreshed. The open `Assets/Main_Scene.unity` was in Play Mode with unsaved changes. Findings from the Editor apply to that session.

## Confirmed findings

- The project pins Unity 6000.6.4f1 and URP 17.6.0. Enabled build scenes include IntroMenu, the win and lose scenes, and both `Assets/FPS/Scenes/MainScene.unity` and `Assets/Main_Scene.unity`. Scene registration does not establish which entry path reaches Homecoming.
- In the observed session, `FreeRoamSession` was active and the Homecoming mission and waypoint HUD were inactive. The mission had assigned player, companion, preparation, airlock, station, data-core, and return references, with three required hostiles. The HUD falls back to the main camera when no dedicated camera is assigned.
- `FreeRoamSession.Start` disables Homecoming and its HUD in the main scene when no campaign is attached. `PenalColonyCampaign` also mutes both when it installs. These are concrete runtime gates. A supported player-facing route to enable the staged mission remains unverified.
- `HomecomingMission` stores intermediate stage, deployment, hostile count and data-core state in memory. Its completion reward writes directly to PlayerPrefs. Free Roam and Penal Colony use separate save keys. Suspending Free Roam autosave does not by itself isolate the Homecoming reward.
- Package tests are present in the tracked tree. The initial search did not identify a Far Away Home gameplay test assembly or tracked GitHub Actions workflow.

## Validation status

Unity reported no active compilation during the inspection. No standalone build, tests, clean launch from the menu, or mission walkthrough were run in this audit. This pass did not edit gameplay or authoring assets, save scenes, change Play Mode, bake navigation, or write save data.

For a reproducible build baseline, open the nested Unity project with 6000.6.4f1 in a clean checkout, use the existing Windows build configuration and enabled scene list, and build to a fresh output directory. Record the commit, Editor version, build log, and whether the executable reaches IntroMenu and the intended game mode. Keep this baseline separate from the active Editor session.

## 25 November 2026 follow-up

Local `main`, the local `origin/main` ref, and GitHub's live `main` resolve to `6d755a86`. This audit also covers the current local working files and the open Editor scene, which was already dirty.

- Unity was in Edit Mode with `Assets/Main_Scene.unity` open. The hierarchy had one Homecoming mission with all seven authored object references assigned. The missing script count was zero in that scene hierarchy.
- The previous report's launch gate finding is superseded by the source now wiring **Mission 01 · Homecoming** through IntroMenu to the Homecoming launch request. Free Roam still gates that mission off in its own mode. The invasion sets up the current Glass Meridian crash site and recorder. The older research-station references serve the fallback route.
- The Editor's effective build entries included IntroMenu, Main_Scene and three arcade scenes. The global settings file lists a different set. Record the active build profile when making a reproducible build.
- The Homecoming scene uses a shared E/X input for objectives, civilian conversations, shops and theft. The handlers could independently accept the same action. The mission now reserves that input in reach and civilian encounters wait for the opening to finish.
- Homecoming reward storage remains a global PlayerPrefs flag and its intermediate stages remain in memory. Save slots, backup recovery and a cross-restart checkpoint remain open P0 work.
- Package test assemblies exist for third-party systems. The inspected tree did not show a first-party gameplay test assembly or a tracked GitHub Actions workflow.

An isolated launch from the menu, a complete Homecoming playthrough, current Windows build validation and performance measurements are still required.
