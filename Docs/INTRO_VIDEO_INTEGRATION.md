# Far Away Home — Intro video integration

The primary intro media is `Far Away Home/Assets/Intro story/intro_video_and_audio.mp4`, already present on `main`. The separate `speech_audio.wav` should **not** be assigned for the video player, because embedded MP4 audio is used.

## Unity setup

1. Open a main-menu scene, or the scene where New Game begins. Add an empty `Opening Cinematic` GameObject.
2. Add `OpeningVideoCinematic` component from `Assets/FPS/Scripts/Gameplay/OpeningVideoCinematic.cs`.
3. Drag `Assets/Intro story/intro_video_and_audio.mp4` from the Project window into the **Intro Video** field.
4. Disable **Play On Start** for the menu-driven approach. On the existing **New Game** button, invoke `OpeningVideoCinematic.PlayIntro()` rather than immediately loading a scene.
5. In **On Finished**, configure the existing game's New Game / character-creation / initial scene action. The script intentionally does not invent an unknown scene name or overwrite the game flow.
6. Ensure no `StoryOpeningIntro` component is also started, or two narrations may overlap.
7. In Play mode test full playback, embedded audio, Escape, controller Start, Skip cinematic, the completion callback and timescale restoration.

The component uses a screen-filling black backdrop and aspect-preserving render texture, with original media and embedded audio. It does **not** hard-wire itself into the menu scene. The project still requires Inspector assignment and wiring to make the intro appear in the actual game flow. Unity compilation and runtime are **not verified** here.
