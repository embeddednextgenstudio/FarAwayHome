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
