# Cinematic studio intro and Press Start

## Install in Unity
1. Merge the PR and pull the project. Let Unity compile.
2. Copy the two provided logo images into the Unity project, e.g. `Assets/Branding/LxtDjwpx_400x400.jpg` (EMBEDDED-NEXTGEN) and `Assets/Branding/NTS-1.png` (NOVA TRINITY SOLUTIONS). The GitHub change contains **code only**; the logo image files must be imported separately.
3. Run **Tools > Far Away Home > Install Cinematic Studio Intro + Press Start**. This edits `Assets/FPS/Scenes/IntroMenu.unity`, makes it the first enabled Build Settings scene and preserves other scenes.
4. In `IntroMenu`, select `FAH Cinematic Studio Intro`. Assign each imported logo texture to the corresponding Inspector field if auto-discovery did not find it.
5. Press Play in **IntroMenu** (not `Main_Scene`). Wait through the two studio logos and the title reveal, then press Enter, Space, controller A or controller Start. Clicking PRESS START also works.

The menu loads `Main_Scene` and does not change the gameplay scene. Each logo displays for ~3 seconds; title reveals over ~2 seconds. All durations are configurable.

**Note:** This is a functional lightweight first pass, not a rendered intro movie. There is no audio yet. Test scene loading and UI in the Editor and in a Windows build. The existing IntroMenu scene's Canvas elements are disabled by the installer to avoid overlapping its old menu; existing assets are not deleted. The installer saves the intro scene, so use version control to revert if needed.
