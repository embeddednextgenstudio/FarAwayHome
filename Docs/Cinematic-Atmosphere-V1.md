# Cinematic Atmosphere V1

## Graphics audit

The Unity 6000.6.4f1 editor ran URP 17.6.0 in Linear color space. The active pipeline is `Default_PipelineAsset` with `Default_PipelineAsset_ForwardRenderer`, HDR, 1.0 render scale, a 50 m shadow distance, 1024 main shadow resolution, four additional lights per object, and reflection probe blending and box projection. The forward renderer's only enabled renderer feature is SSAO. The active configuration has no SSR feature or true volumetric fog.

The player camera enables HDR and post-processing on the Default volume layer. The weapon camera has post-processing off. Three global volumes already exist, including the priority-30 Mars volume with ACES, -0.12 EV, 0.12 bloom, and a warm grade. The priority-25 city profile had no serialized effect components at audit. The active edit-time skybox was MarsDustySky. The Mars day/night and sandstorm controller drives sky exposure, sun, ambient light and fog in Play Mode. Existing clouds, precipitation, nightclub beams and laser projectors remain independent. The V4 west wall has a valid custom cubemap. The other inspected baked probe lacked a texture. The audit and final Play Mode check returned zero Console errors.

## Previewing an area

1. Open **Tools → Far Away Home → World → Cinematic Atmosphere Manager** in Edit Mode.
2. Select City Night, Residential, Industrial, Neon Nightclub, or Daylight/Dawn. Use a scene object as an anchor, or leave it empty to preview the player-home exterior in Main_Scene.
3. Set the area and offset. Review the post-processing, fill, haze, and local reflection controls. Click **Apply or replace local preview**.
4. Click **Frame preview** to inspect the district. Use Undo or **Remove local preview** to restore the prior scene appearance. Save the scene manually if keeping the preview.

The prototype adds one priority-40 local Volume with a 7 m blend, two street lamp meshes and three non-shadow-casting lights at Medium. The lamp geometry has no colliders. A bounded URP depth-tested haze shader leaves the first 6 m clear and clips integration at opaque depth. The preset requires a camera depth texture when haze is enabled. Existing SSAO requests depth on the current renderer. The local reflection probe reuses the V4 cubemap when available and otherwise uses a valid custom environment cubemap if assigned.

ACES, bloom, grading, exposure, and vignette are adjustable independently. The local profile defaults to zero depth of field, grain, and chromatic aberration. The manager leaves the Mars environment, nightclub fixtures and world materials alone. The nightclub preset defaults to using its existing lights. The other presets were authored but have not been visually reviewed on their target districts.

## Quality and performance

Low, Medium, High and Ultra adjust the local light cap, bloom filtering, haze, and reflections. **Create URP quality copy** generates a separate pipeline and renderer with editable render scale, SSAO, shadow distance, and shadow resolution. **Create Standard Atmosphere Quality Assets** creates all four copies. Assign a copy manually in Project Settings → Quality if desired. The four copies were verified without changing the active pipeline.

| Quality | Render scale | Shadow distance | Main shadow resolution | Additional lights per object | SSAO |
| --- | --- | --- | --- | --- | --- |
| Low | 0.70 | 28 m | 512 | 2 | Off |
| Medium | 0.85 | 42 m | 1024 | 3 | On, downsampled |
| High | 1.00 | 65 m | 2048 | 4 | On |
| Ultra | 1.00 | 90 m | 4096 | 4 | On |

The performance test used a fixed 1280×720 HDR camera in Unity Editor Play Mode on a GeForce RTX 3050 6 GB Laptop GPU with an Intel Core i5-13450HX. Mars time was held at 19:00 for each comparison. The active pipeline stayed at render scale 1.0. VSync and the target FPS cap were temporarily disabled. The four alternating passes produced 150 measured frames per condition after warmup.

| Run | Baseline mean | City Night mean | Baseline p95 | City Night p95 |
| --- | --- | --- | --- | --- |
| Initial prototype | 37.05 ms / 27.0 FPS | 49.75 ms / 20.1 FPS | 63.48 ms | 64.21 ms |
| Refined lights and bloom | 38.42 ms / 26.0 FPS | 40.06 ms / 25.0 FPS | 61.81 ms | 61.93 ms |
| Final shadow grade | 31.83 ms / 31.4 FPS | 27.24 ms / 36.7 FPS | 60.71 ms | 44.49 ms |

Editor timing varied across runs. The final run does not establish an FPS improvement. This was a stationary environment preview and did not benchmark a player traversal or a standalone build. Unlit streets still become dark beyond the test area.

Scene view and paired night captures were reviewed. The applied scene preview was left open and unsaved. The feature branch contains reproducible setup code and documentation. Generated profiles, assets and active scene edits remain local.
