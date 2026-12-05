# ENX Studio intro video

The opening studio splash is now driven by the supplied **ENX_Studio_Intro.mp4** (12 seconds, 1280×720, H.264 with AAC audio), replacing both of the previous static logo screens.

## Install the video asset

Copy the supplied MP4 into the Unity project at:

```text
Far Away Home/Assets/StreamingAssets/Branding/ENX_Studio_Intro.mp4
```

Create the `Branding` directory if needed. Commit the MP4 to Git LFS when pushing the binary to the repository. **The video binary is not included in this PR.** Do not rename the MP4 unless you also change `StudioIntroFileName` in the `FarAwayHomeCinematicIntro` Inspector.

## Behavior

- Launch `Assets/FPS/Scenes/IntroMenu.unity`, the existing entry scene.
- The ENX movie plays full screen with its embedded audio, replacing both logos.
- After 12 seconds, playback continues through the pre-existing story cinematic (when configured) and then into the FAR AWAY HOME title and PRESS START menu.
- Enter, Space, controller A/Start can advance the startup sequence as before. The story cinematic keeps its own skip handling.
- If the MP4 is missing or fails to prepare, the existing static logo sequence is retained as a fallback.
- Returning straight to the chapter selection menu does not replay the studio intro.

## Test in Unity

1. Place the MP4 at the path above.
2. Open `IntroMenu.unity` and enter Play mode.
3. Confirm that the movie shows with sound and neither old static logo appears.
4. Let the intro complete and verify story/title/mode selection.
5. Retry with keyboard/controller skip and test after temporarily renaming the MP4.
6. Confirm in a built Windows player (Unity VideoPlayer URL playback can behave differently from the Editor).

The video was inspected outside Unity. **Runtime playback has not yet been verified in the Unity Editor or in a game build.**
