# Mars atmosphere and clouds

## Installation
1. Merge this PR and pull in Unity 6.
2. Open `Main_Scene` with the generated Mars surroundings.
3. Select **Tools > Far Away Home > World > Add Mars Atmosphere and Clouds**.
4. Inspect `FAH Mars Atmosphere and Clouds` in the Hierarchy.
5. Enter Play Mode to preview drifting clouds and distance haze; save the scene if satisfied.

## Inspector controls
- **Enable Distance Haze**: toggle runtime fog.
- **Fog Color**: dusty red/orange default; experiment with muted peach or blue-grey.
- **Fog Density**: start at 0.0014. Lower it if the landscape is too hazy.
- **Wind Speed / Wind Direction**: drifting cloud movement.
- **Clouds Root**: contains 18 transparent cloud cards; adjust their size/height/placement.
- **Animate In Edit Mode**: disabled by default.

## Scope and limitations
- The tool **preserves the current skybox/starfield and directional lights**. It does not install a new day/night skybox, volumetric cloud renderer, or weather system.
- Clouds are low-cost textured transparent quads, not volumetric clouds; their appearance depends on camera angle, URP settings and scene lighting.
- Fog is applied **in Play Mode** and previous fog settings are restored when the component is disabled. Other scripts that change fog concurrently may conflict.
- This is a **visual atmosphere**, not oxygen, pressure, breathable zones, or physical weather.
- Existing terrain, lake, platforms, companion, mission scripts and navigation are untouched.
- Repeat-safe: running the menu twice selects the existing atmosphere rather than duplicating it.
- Unity compilation and Play Mode appearance have not been verified remotely.
