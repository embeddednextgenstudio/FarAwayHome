# Cinematic Mars visual upgrade — Unity 6 URP

## Install
1. Merge the PR, pull the project, and open the main Mars scene (not in Play Mode).
2. Run **Tools > Far Away Home > World > Apply Cinematic Mars Visual Upgrade**.
3. Save the scene (Ctrl+S).
4. Confirm the active camera has **Render Post-processing** enabled (URP camera Inspector) and the URP renderer supports post-processing.
5. Enter Play Mode and compare noon, sunset, night, and sandstorm. Use Game view, not Scene view, for judging exposure.

## What it changes
- Creates one reusable global Volume called **FAH Cinematic Mars Look** with ACES tonemapping, restrained bloom, moderate contrast, less saturated reds, subtle white balance and vignette.
- Tunes **MarsDayNightWeather** daylight, ambient and fog colors for a muted industrial Mars look, without disabling its day/night or sandstorm logic.
- Adjusts the existing sun's soft shadows and disables **MarsAtmosphereController** competing distance haze if present.
- Does **not** replace rover materials, UMA assets, terrains, existing lights, meshes, scripts, or scene prefabs.

## Undo
Run **Tools > Far Away Home > World > Restore Previous Mars Visual Settings** and save the scene. The tool snapshots weather, atmosphere and sun shadow settings on first apply. It does not overwrite this backup on subsequent applications. A dedicated VolumeProfile asset remains on disk for later reuse; the Volume scene object is removed.

## Performance and caveats
- Designed for URP and RTX 3050-class baseline; post effects are deliberately subtle. Measure actual frame times with Unity Profiler and a standalone Development Build.
- URP Volume post-processing may be invisible unless the camera's post-processing option is enabled.
- Existing higher-priority volumes can override the look. Inspect Volume priority/weight if the change seems absent.
- ACES and grading affect the whole scene; skin, hair, emissive objects and UI should be checked.
- A **magenta** UMA hair material indicates a missing/incompatible shader, not a color-grading issue; this installer does not repair it.
- Dynamic weather controls fog and ambient lighting every frame; this installer deliberately tunes the weather controller rather than fighting its settings.
- No Unity Editor or Play Mode execution has been performed remotely.
