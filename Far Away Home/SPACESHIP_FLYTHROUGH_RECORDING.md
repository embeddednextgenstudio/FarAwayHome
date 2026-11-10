# Record your actual spaceship as the intro background

This feature creates a **22-second cinematic camera path through the actual generated spaceship**, not an invented/rendered video. The PR does not contain a pre-rendered MP4 because recording requires running the scene in your Unity Editor.

1. Merge this PR (and PR #52, if not yet merged), pull, and let Unity compile.
2. Open `Assets/Main_Scene.unity`. Ensure the `FAH Giant Spaceship - Generated` root exists.
3. Run **Tools > Far Away Home > Create Spaceship Cinematic Flythrough**.
4. Select `FAH Cinematic Flythrough` in the Hierarchy. It is **inactive by default** to avoid changing normal gameplay.
5. Inspect the child `Waypoints`. They visit Crew Quarters, Central Atrium, Reactor Core, Central Atrium, Command Bridge and Hangar. Move waypoints to avoid geometry or to frame better shots. The route is editable.
6. Enter Play Mode. Enable the Camera component on the inactive flythrough object, then activate the flythrough GameObject. The camera animates for 22 seconds. If the ship isn't in the current scene, the installer refuses to run.
7. To create the actual video, install **Unity Recorder** through Window > Package Manager if needed. Open **Window > General > Recorder > Recorder Window** (menu location can vary by version), configure Movie/MP4 recording from Game View at 1920×1080, and capture the flythrough. If Recorder isn't supported in your editor version, use a screen capture tool. Stop recording after 22 seconds.
8. Import the recorded MP4 into `Assets/Branding/`.
9. Open `Assets/FPS/Scenes/IntroMenu.unity`, select `FAH Cinematic Studio Intro` (installed with PR #52), and assign the imported video to **Flythrough Video**. The intro plays it behind the studio splashes, title and PRESS START. If no video is assigned, the original starfield remains.

**Performance:** Start at 1080p/30fps and turn down Scene view effects or other apps if Unity is under memory pressure. The flythrough is optional and never runs in the main scene until manually activated. The video is a background visual; it does not replace or alter the playable level. Test the final MP4 on Windows before shipping. Audio is muted by default.

**Limitations:** No MP4 is bundled; it must be recorded on your PC. This uses a camera moving through actual geometry, so the generated waypoint route may need manual adjustment to avoid walls/props. Unity Play Mode and recording were not tested remotely.
