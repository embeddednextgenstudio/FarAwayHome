# Far Away Home — code and asset health review (27 November 2026)

## Scope and limitations

Audited live `main` at baseline `3f5cbafaaf2abf2df77fec5f84b477cece54a317` through the connected GitHub repository. The recursive Git tree contains **38,327 entries**, including approximately **3,827 C# files** beneath Assets; this is a repository-wide asset manifest audit plus targeted source-level inspection, **not** a line-by-line review of all files. Inspected startup menu flow, video components, loading button, free-roam snapshots, Homecoming mission, build scene list, main project settings, existing audit reports and input audit. No Unity Editor or game build is accessible through this connector. Assertions below are static code findings, not gameplay results.

## Fixes in this branch

1. **High — startup scene script GUID missing from version control.** The current build's `Assets/FPS/Scenes/IntroMenu.unity` references `FarAwayHomeCinematicIntro` with GUID `e3eefb9abc8a2284ca9c37cf98b25a15`, but `Assets/Scripts/FarAwayHomeCinematicIntro.cs.meta` was absent from the checked-in tree. Added that metadata file with the exact existing scene GUID to prevent broken bindings in clean checkouts. **Do not regenerate this GUID.**
2. **Medium — cinematic startup could skip after 20 seconds despite successful preparation.** `FarAwayHomeCinematicIntro.Update` checked `VideoPlayer.frame < 0` even after `prepareCompleted`. Decoder delays on first frame could trigger an unintended skip. Timeout now applies only until preparation completes; `OnStoryPrepared` sets the state, and cleanup resets it.
3. **Medium — partial saved JSON could cause null-reference failures.** `FreeRoamSession.RestoreSaved` iterates or queries `weapons`, `vehicles`, `allies`, `collected` collections after deserializing. Unity `JsonUtility` can leave missing collection fields null. Added empty-list normalization after version validation. This is defensive restore behavior, **not** data migration or save backup.
4. **Low — menu input action might be missing.** `LoadSceneButton.Start/Update` dereferenced `InputSystem.actions.FindAction("UI/Submit")` without checking availability. Added guards, preventing an avoidable null exception when a scene uses a different input actions asset.

## Open findings requiring larger changes or runtime evidence

| Priority | Finding | Evidence and risk | Recommended follow-up |
|---|---|---|---|
| P0 | No reproducible clean-build/play-mode regression result for this branch | Existing `Docs/Audits/PROJECT_HEALTH_REPORT.md` and `TEST_RESULTS.md` document prior checks but do not validate this latest branch or the MP4 | Open Unity 6000.6.4f1, compile, launch from build scene 0, select both modes, test intro completion, skip, audio, pause, error path, Windows build |
| P0 | Save data lacks robust transactional recovery | `FreeRoamSession.Save` stores the entire snapshot in one PlayerPrefs string and overwrites it directly; corrupt JSON makes save read-only. Other systems separately write PlayerPrefs. | Add versioned file-backed atomic saves, backup rotation, migration and save-slot isolation behind tests |
| P1 | 12 more first-party C# files lack tracked `.cs.meta` | `Assets/Scripts/FarAwayHomeFlythrough.cs`, `SceneNavigationMenu.cs`, six SpaceShooter scripts and four SpaceTravel scripts. Missing metadata can result in regenerated GUIDs on other machines. | Restore original GUIDs from a known good Unity checkout (or resolve scene/prefab references before reassigning), then track metadata |
| P1 | Several intro implementations and scene loaders overlap | `FarAwayHomeCinematicIntro`, `OpeningVideoCinematic`, `StoryOpeningIntro`, `LoadSceneButton`. The current start menu intentionally disables the template `LoadSceneButton`. Independently activating multiple systems could play audio twice or advance scenes unexpectedly. | Choose one owned cinematic entry point; retain alternate components only when scenes explicitly need them; add PlayMode tests |
| P1 | Input ownership remains spread across many systems | `Docs/Audits/INPUT_SYSTEM_AUDIT.md` documents overlapping E/X, weapon-switch, UI and companion bindings; this targeted pass did not prove all handlers are migrated. | Complete a context-based input arbiter with automated UI / interaction tests |
| P1 | Homecoming mid-mission save and rewards need verification | `HomecomingMission` tracks stages in memory and writes a global PlayerPrefs reward flag; audit identified restart/isolation risks. | Persist checkpoints per save profile with explicit one-time reward and reload scenarios |
| P2 | Video preparation failure handling does not detect all post-prepare stalls | The patched timeout only protects preparation. If the decoded video never advances after prepared and no error is reported, startup can remain in video mode. | Add time-progress watchdog with generous thresholds, platform-specific codec testing, and user-visible retry/skip |
| P2 | Asset project is very large | 38,327 tracked tree entries and 3,827 C# source files under Assets; costs and duplicate ownership matter. | Use build reports and Unity Profiler to measure dependencies, memory, CPU/GPU, initialization time and redundant features |

## Repository metadata inventory

The recursive Git tree scan returned `truncated=false`. All tracked `.unity` scene and `.prefab` assets had corresponding tracked `.meta` files in this scan. The scan found 13 missing `.cs.meta` files including the startup controller resolved by this branch. Other missing/orphan `.meta` entries include asset packages, folder metadata and Blender source directories and require owner confirmation before cleanup. Never automatically delete orphan metadata or bulk-generate GUIDs because scene/prefab links may depend on older IDs.

## Static validation completed

- Confirmed the real build startup scene path from `ProjectSettings/EditorBuildSettings.asset`.
- Confirmed the startup cinematic component uses `OpeningStoryVideo` with `VideoPlayer`, and the MP4 has its own audio import enabled.
- Confirmed the project targets Unity `6000.6.4f1`.
- Confirmed modifications are restricted to startup script metadata, cinematic timeout guard, save-list guards, menu input null checks, and this report.
- **Not tested:** Unity compilation, imported asset validation, video decoder, scene transitions, keyboard/controller input, full game, performance, builds.

## Minimum next manual test sequence

Use a clean checkout and a copy of existing save data: compile, open `Assets/FPS/Scenes/IntroMenu.unity`, confirm zero Missing Script components, run the MP4 with sound, skip it using keyboard and controller, open Free Roam then Homecoming separately, verify the prologue and mission, load an existing save and a deliberately incomplete test JSON on an isolated profile, inspect console warnings, and make a Windows build with the effective active build profile.
