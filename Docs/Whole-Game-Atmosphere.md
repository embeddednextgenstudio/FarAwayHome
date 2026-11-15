# Whole-game cinematic atmosphere

The runtime installer activates automatically in the active gameplay scene. The active build profile was tested with `Assets/Main_Scene.unity`, `Assets/Arcade_Level.unity`, `Assets/Arcade_Mini_Game.unity`, and `Assets/Space_Shooter_Arcade_Game.unity`. The installer also recognizes the legacy FPS and Hal arcade scenes if a build profile includes them. Menus and results screens keep their existing rendering.

In Main_Scene, one global grade fills gaps between 19 blended district zones. The zones cover the six settlements, Awat downtown, both player habitats, three hideouts, the elevated roads, the nightclub, the ship, the research station and the Mars oasis. Arcade and space-shooter grades use less bloom and preserve their existing scene lights.

The existing Mars weather controller blends a cool night key into the sun, with blue-gray distance fog and a lifted outdoor grade. Daytime shadows remain under the existing sun settings. The default and Low/Medium profiles suppress the night key's shadow map, while the generated High/Ultra profiles retain it. The nightclub's moving beams, lasers and dancers were visible in the Play Mode capture. Two district reflection probes reuse the existing V4 cubemap when present.

The runtime uses up to six new shadowless lights near the current camera on the default pipeline, out of 22 authored positions. At the test cameras, two rollout lights were active in Aurora, four in Helix and zero in the nightclub. Desktop Edit Mode can show all of the authored positions. Local box triggers exclude physics contacts, and street lamp meshes add no colliders.

Run **Tools → Far Away Home → World → Preview Whole-Game Atmosphere** to see the generated setup in Edit Mode. **Remove Whole-Game Atmosphere Preview** restores the previous local pilot. The preview objects are marked to stay out of scene saves. The shipped behavior is installed from source at scene load and requires no generated scene objects or scene save.

## Verification

- Started in Main_Scene, loaded each of the three enabled arcade scenes in Play Mode, and verified the expected profile and camera post-processing in each. Returning from arcade to Mars recreated exactly one atmosphere root.
- Reviewed fixed-camera nighttime captures in Aurora, Helix and the nightclub. The capture is a spot check rather than a traversal of all 19 districts. Shadows remain dark outside the lamp pools.
- The final 1280×720 Aurora editor test used 120 measured frames per condition on an RTX 3050 6 GB Laptop GPU with an i5-13450HX. The rollout disabled measured 34.03 ms mean (29.4 FPS), with 57.55 ms p95. The rollout enabled measured 30.74 ms mean (32.5 FPS), with 54.61 ms p95. This editor sample does not establish an FPS gain in gameplay or a standalone build.
- `Arcade_Level` reported a missing `WeaponController.WeaponRoot` at startup. The same error reproduced when the atmosphere root was disabled in `sceneLoaded`, before gameplay `Start`. Weapon assets and scripts were left as they were.
