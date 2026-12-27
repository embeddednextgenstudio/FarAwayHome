# Far Away Home — Missions 1–3 playtest review

Reviewed the written audit and sampled the 33m48s recording in Docs/Playtest recordings/Playthrough test. This is a triage record. Open items below still need reproduction or acceptance testing.

## What the recording establishes

The file is captured at 30 fps. For each ten-second window, FFmpeg cropped the game view (960×450 at 250,135), scaled to 480×224 and removed near-duplicates with mpdecimate. Static shots and recording lag can reduce the counts. They measure visible change, not engine FPS.

| Start | View | Frames retained out of 300 |
|---|---|---:|
| 04:20 | Street combat | 128 |
| 06:00 | Street approach | 117 |
| 08:00 | Shield combat | 148 |
| 11:45 | Atmospheric flight | 63 |
| 12:32 | Orbital intercept | 64 |
| 13:15 | Space flight | 64 |
| 16:40 | Return sequence | 89 |
| 19:10 | Exterior plaza | 161 |
| 25:00 | Interior | 196 |
| 31:00 | Lunar apron | 191 |

At 12:32 the console shows destroyed mesh errors. The project Editor log contains 22,444 calls in exception stacks at LatticeCarbineFx.Tint. Weapon clones could destroy a shared effect mesh, and the tint code allocated vertex colors every frame. This explains the error flood. Its share of frame time is unmeasured.

At 32:10 the active objective is Kepler. Launch is gated by the signed record, roof transmission and jammer. At 33:38 the Mars replay instead shows a boarding objective inside the fighter silhouette. These require different tests.

## Verification and release risks

* The first automated run stopped at the patrol hail. The next passed the hail, landing, apron traversal, EVA jump and weapon training, then stopped at a retired ledger interaction. The runner counted the failed assertion and its exception separately. It had invoked boarding directly, so that run cannot establish keyboard boarding.
* Verify both patrol choices, manual approaches to each site, reloads from Progress, rescue failure and recovery, final debrief and restored free roam. The automated test moves the player between markers and injects damage. It cannot certify physical routes, enemy balance or mission pacing.
* Compare identical street, atmospheric and orbital encounters on the same graphics tier and resolution. Track p95 frame time, main thread, GPU, draw calls, allocations and shadow casters. Existing 990×550 Medium Mars samples include a 183.57 ms p95 with 5,513 draws and 1.19 MB allocated per frame. Old Mars samples do not isolate combat. Test with sustained firing and reinforcements.
* Recheck flicker during motion at the same time of day with and without gunfire. Separate muzzle lights from shadow atlas pressure, moving ground patterns and face exposure. Log warnings alone cannot identify the cause of every flash.

## Latest isolated Unity Play Mode run

255 checks passed and one failed. Both patrol choices reached the Voss debrief and restored free roam. Simulated E boarded the fighter twice. The revised test follows the signed record through Kepler, Tycho and Faraday. The first injected mouse press before the carrier handoff registered neither a mouse state nor a fire action during weapon draw. The gamepad alternate and seven later mouse checks passed. The mouse failure needs a focused reproduction. The carbine exception count stayed at 22,444 during testing. The run used the Thread Sidearm and Hellraizer, so this is not a sustained carbine test.

Editor, Medium, 2560×1440, 120 frames per window. Timings in milliseconds.

| Segment | Median | p95 | Mean main thread | Mean GPU |
|---|---:|---:|---:|---:|
| Mission 2 carrier handoff | 63.11 | 119.42 | 73.78 | 14.00 |
| Mission 3 first space window | 22.56 | 47.57 | 27.08 | 7.36 |
| Mission 3 first lunar window | 23.77 | 35.41 | 24.95 | 6.85 |
| Mission 3 second lunar window | 23.54 | 44.73 | 26.80 | 6.77 |

These are short samples with different workloads. The carrier is the strongest candidate for CPU profiling. The new encounter labels separate Mission 1 combat samples from the normal Mars category without changing the saved location or art direction. No fresh Mission 1 benchmark or full Mission 2 persuasion replay was completed.

## Remaining work from the audit

| Area | Acceptance check |
|---|---|
| Mission 1 | Civilians interrupt sports, swimming and drinking under fire. Allies identify factions, avoid firing through friendlies and disperse after combat. Check stuck truck, submerged cars, hover units clipping scenery and boss attack readability. |
| Flight | Verify cockpit sightlines, turning artifacts, transitions, planet seams, distinct enemy maneuvers and crash sounds. Confirm radio survives camera suppression. |
| Mission 2 | Check guard textures, Kai's neck and hands, prison dialogue legibility, passenger destinations after rescue, Voss staging and consistency of her base outside the story. |
| Characters | Test Maxime's grip through aim, fire and reload. Check foot contact, seated poses, head tracking, wardrobe, principal-character lip sync and repeated reaction audio. |
| World | Check home collision and roof falls, path wear, graffiti variety, foliage, skyline repetition, stadium, Helix materials, fire and screen content. |
| Presentation | Check arm meshes, weapon sounds and muzzle alignment, stray interaction prompts, objective overlap, subtitle size, cutscene framing and transition continuity. |
