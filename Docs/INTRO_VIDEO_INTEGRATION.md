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

## Real menu integration (2026-11-27)

The actual first build scene is `Assets/FPS/Scenes/IntroMenu.unity` (see `ProjectSettings/EditorBuildSettings.asset`). This scene already contains `FarAwayHomeCinematicIntro`, which controls the menu's Free Roam and Homecoming modes and previously loaded gameplay directly. The `OpeningStoryVideo` field has now been assigned in that scene to `Assets/Intro story/intro_video_and_audio.mp4` (GUID `c5da18c97baf4e29a2e3b4c77e9f8512`). After selecting either game mode, the complete MP4 plays with embedded audio, then continues to the existing selected-mode path. Escape, controller Start or the on-screen Skip cinematic button bypass playback. The original splash logos, mode selection and Homecoming briefing remain.

The separate `OpeningVideoCinematic` component remains available but is **not** instantiated in the startup scene; do not add it in parallel. The old `LoadSceneButton` is disabled by the custom intro when the scene awakens, so its independent video feature does not overlap.

## Git Desktop error: untracked MP4 meta

If Git says `Assets/Intro story/intro_video_and_audio.mp4.meta` is an untracked working-tree file that would be overwritten by merge/pull: close Unity; copy that local `.meta` to a backup directory **outside** the repository, then delete or move only the original `.meta` file from `Assets/Intro story`. Retry Pull origin in GitHub Desktop. Git will restore the committed `.meta` with the GUID the scene references. Do not remove the MP4 itself and do not delete other Unity `.meta` files. Restart Unity afterward.

Unity compilation and video playback remain to be tested locally; this repository edit does not establish a passing play-mode test.

## First-person nuclear cutscene override

The startup menu now searches for `Assets/StreamingAssets/Intro story/15-second_fictional_AAA_game_cinematic__continuous_first-person_.mp4` before using its existing `OpeningStoryVideo` clip. Copy the MP4 to that location with the exact base filename, or edit the `Nuclear Cutscene File Name` property on `FarAwayHomeCinematicIntro` to match the actual MP4 file. The runtime video source is a StreamingAssets URL for the new clip; the old assigned VideoClip remains the fallback when the new file is not found.

The player preserves the existing studio-logo opening, skip controls, embedded audio playback, and transition into the normal menu. The smoke/fire and fade-to-black are expected to be inside the supplied video itself. The MP4 binary has not been committed by this change; place it in the path above and commit it separately (with Git LFS if large). Unity playback testing is still required.
