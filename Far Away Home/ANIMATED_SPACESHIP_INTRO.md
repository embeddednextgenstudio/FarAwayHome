# Animation-based spaceship flythrough (no Recorder required to preview)

This replaces the spinning waypoint camera with a normal Unity **Animation Clip** and **Animator Controller**. The generated clip moves through the actual Hangar, Command Bridge, Central Atrium and Reactor Core via connected corridor centers, using fixed-horizon yaw-only rotations.

1. Merge this PR, pull the project and let Unity compile.
2. Open `Assets/Main_Scene.unity` with the existing `FAH Giant Spaceship - Generated` present.
3. Run **Tools > Far Away Home > Create Animation-Based Spaceship Intro**.
4. In the Hierarchy find **FAH Animated Intro Camera**. It starts **inactive** to avoid hijacking the FPS camera.
5. Enter Play Mode. Activate **FAH Animated Intro Camera** to preview the 21-second route. If the old flythrough object exists, leave it inactive.
6. To edit the camera movement, stop Play Mode, select the new camera and open **Window > Animation > Animation**. Choose `Spaceship Intro Camera`. Edit its position and Y rotation keyframes, or move to the desired time and adjust the camera in Scene view with recording enabled. Save the scene and clip.
7. The clip is saved at `Assets/FarAwayHomeGenerated/SpaceshipIntroCamera.anim`. The installer preserves an existing edited clip on reruns.

**Important:** This is a real-time animation **in the gameplay scene**. It does not automatically replace the separate `IntroMenu` scene or generate an MP4. To use footage behind the existing PRESS START menu, record the preview using Unity Recorder or a screen capture app and assign the resulting clip to the intro component's `Flythrough Video` field. A fully live intro in a separate scene would require loading/showing the spaceship scene as the intro backdrop; that is not part of this change.

The camera GameObject is inactive by default; it does not affect normal gameplay. Test it in Unity, especially the turns, which may need small keyframe adjustments to suit custom geometry.
