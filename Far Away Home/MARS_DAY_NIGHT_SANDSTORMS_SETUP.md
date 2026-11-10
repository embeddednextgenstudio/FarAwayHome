# Mars Day/Night Cycle and Sandstorms

## Installation
1. Merge this PR and pull into Unity 6.
2. Open Main_Scene and save a backup.
3. If you installed **FAH Mars Atmosphere and Clouds** (PR #77), select it and **uncheck Enable Distance Haze** to avoid two scripts controlling fog at once. Its drifting clouds will continue to work.
4. Run **Tools > Far Away Home > World > Add Mars Day Night and Sandstorms**.
5. Select **FAH Mars Day Night and Sandstorms**. Press Play to preview.

## Inspector controls
- **Time Of Day** (0–24): 6 sunrise, 12 noon, 18 sunset, 0 midnight.
- **Advance Time**: uncheck to hold the sun at a chosen hour.
- **Full Day Seconds**: default 1200 seconds (20-minute complete cycle).
- **Sun Azimuth**, **Max Sun Intensity**, **Noon Sun Color**, **Sunset Sun Color**: directional sunlight.
- **Enable Sandstorms**: enable or disable visual weather.
- **Average Clear Seconds**: average wait between storms (default 240 seconds, randomized).
- **Storm Duration Seconds**: storm length (default 65 seconds).
- **Transition Seconds**: gradual fade-in/out (default 12 seconds).
- **Force Storm For Testing**: toggle in Play Mode to preview immediately (allow fade-in time).
- **Storm Fog Density**, **Storm Fog**, **Max Storm Strength**: dust visibility and color.
- **Dust Particles**: local windblown dust; automatically follows the main camera.

## What happens
- A dedicated directional sun changes angle, warmth and brightness over the day.
- Ambient light changes between daytime and night.
- If the current skybox supports the `_Exposure` shader property, the existing stars fade during daylight and return at night; otherwise the skybox remains unchanged. This does not install a new atmospheric scattering sky shader.
- Occasional sandstorms reduce visibility, darken sunlight, and emit camera-local drifting dust particles.
- All effects are visual. No player oxygen, damage, or AI penalties.
- Existing sun/fog/ambient/skybox settings are restored when the weather component is disabled in Play Mode.

## Important limitations
- Only one script should own RenderSettings fog at a time. Disable **Enable Distance Haze** on MarsAtmosphereController when this system is installed.
- The starfield may remain visible in daylight with a skybox shader that does not support `_Exposure`; a dedicated day/night sky shader would be a later upgrade.
- Clouds from PR #77 remain separate; no cloud shadows or volumetric atmosphere.
- The particle effect uses default Unity particle rendering and may need material tuning in your render pipeline.
- Not compiled or visually tested in Unity remotely. Check Console after merging.
