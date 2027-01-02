# Codex brief: realistic city driving graphics for Far Away Home

Repo: https://github.com/embeddednextgenstudio/FarAwayHome.git
Audited at commit `9a66224` (2 January 2027). Project root: `Far Away Home/`.
Engine: Unity 6000.6.4f1, URP 17.6.0, Linear color space.

## 1. Goal

Make driving through the city in `Assets/Main_Scene.unity` look close to a modern realistic driving game: believable daylight, grounded cars, wet or worn asphalt, detailed facades, depth haze and a clear sense of speed.

**Target hardware:** RTX 3050 6 GB laptop, i5-13450HX, 16 GB RAM, 1920×1080, 60 FPS (from `Docs/PERFORMANCE_REPORT.md`).

**Visual references** (the owner should put them in `Docs/GraphicsReferences/`):

| Reference | Take from it |
| --- | --- |
| Black coupe at sunset | Warm low sun, layered haze, silhouetted skyline |
| Overcast street with traffic | Wet road, soft light, traffic variety, window glow |
| Downtown elevated highway (two shots) | Street density, building scale, long sight lines |
| Orange sports car | Clean car paint, contact shadow, motion blur on surroundings |
| Silver car, front view | Headlights, glass, reflections, golden-hour contrast |
| Silver coupe gameplay with HUD | **Primary in-game target** |

Some references look like Unreal Engine demos, photo-mode captures or concept art. Do not treat them as a promise of parity. Unreal's Nanite and Lumen have no drop-in URP equivalent. Keep the game's sci-fi design and borrow the rendering quality.

## 2. Rules

1. Work on a branch `graphics/realism-slice`. Do not rebuild the project or migrate to HDRP or Unreal.
2. Do all visual work first in a copy, `Assets/GraphicsSlice/GraphicsSlice.unity`: one street block, about 300 m of road, a few intersections. This brief authorizes saving that scene only. Ask before saving `Main_Scene`.
3. Follow `Far Away Home/AGENTS.md`.
4. Do not apply the Graphics V5 anime tools to the city. That is a different art direction.
5. Do not import Epic's City Sample or Matrix assets (their license limits them to Unreal). Record the source and license of every new asset. Use unbranded or licensed cars.
6. Ask the owner before buying assets or upgrading Unity.
7. Never report a visual or performance result you did not run in the Editor or a Windows build.

## 3. Findings from the repository

These come from reading files and code. `Main_Scene` is binary-serialized and was not opened, so confirm scene contents in the Editor.

| # | Finding | Where | Effect |
| --- | --- | --- | --- |
| F1 | Mission launches apply a low-memory profile when VRAM ≤ 6400 MB or RAM ≤ 16500 MB: texture mip limit 2, render scale ≤ 0.72, 1 cascade, 35 m shadows. The target laptop meets both conditions. | `InvasionGraphicsBudget.cs`, `FreeRoamSession.cs` | Quarter-resolution textures and a soft image in missions |
| F2 | Default tier is Medium: 45 m shadows, 1 cascade, Neutral tonemapping, reduced bloom | `FAHQuality.asset`, `IndustrialArtDirection.cs` | Distant buildings and cars lose shadows |
| F3 | Runtime grade uses saturation −18 and contrast +18 outdoors, with a cool filter toward night | `IndustrialArtDirection.cs` | Flat, grey-leaning color |
| F4 | MSAA is off; cameras with no anti-aliasing fall back to FXAA | pipeline assets, `IndustrialArtDirection.cs` | Shimmer and soft edges |
| F5 | `Assets/Main_Scene/` holds only NavMesh data: no lightmaps, baked reflection probes or probe volumes found | repository tree | Likely weak indirect light and reflections |
| F6 | City construction tools build architecture from cube primitives with plain URP Lit materials | `FAHVerticalCityBuilder.cs`, `FAHModularBuildingConstructor.cs`, `FAHCityWideSciFiBuilder.cs` | Boxy silhouettes, little surface depth |
| F7 | Road detail is generated at runtime | `CinderRoadSurface.cs` | No authored lane wear, cracks or puddles |
| F8 | Traffic variety relies largely on recoloring one sports car, plus a hover shell | `MeridianTrafficCar.cs` | Repetitive traffic |
| F9 | GPU Resident Drawer is disabled (`allowResidentDrawer: 0`) | `FAHQuality.asset` | Less headroom for dense streets |

Two systems control rendering at runtime: `IndustrialArtDirection` swaps pipeline assets (`FAH Economy` / `FAH Clustered`) and adds a priority-150 volume, and `InvasionGraphicsBudget` overrides it. Editing `Default_PipelineAsset` or a scene volume alone may have no visible effect.

## 4. Work, in order

Finish one phase, capture it, and report before starting the next.

### Phase 0: baseline
- Add fixed camera bookmarks: chase cam, street level, elevated highway, car close-up.
- Capture 1080p screenshots and CPU/GPU frame time (median and 95th percentile), draw calls and VRAM, in a Windows build. Reuse `FAHFrameMeter` where useful.
- Log which pipeline asset, renderer, tier, mip limit and volumes are actually active.

**Done when:** `Docs/Audits/GRAPHICS_BASELINE.md` exists with numbers and images.

### Phase 1: image quality fixes
- Replace the F1 hardware test with a budget based on measured memory use. On a 6 GB GPU start at mip limit 0, enable texture streaming with a fixed budget, and fall back only on real low-memory events. Keep Mission 2 stable.
- Make the slice run at High: 120 m shadows, 4 cascades, 2048 shadow map, soft shadows.
- Use ACES or Neutral, whichever matches the references in side-by-side captures. Start saturation at 0 and contrast at 8.
- Compare TAA and STP against FXAA; check ghosting on wheels and traffic.

**Done when:** before/after captures show sharp textures and distant shadows, with no memory crash in Missions 1 and 2.

### Phase 2: lighting
- One sun and an HDRI or physically plausible sky. Make two presets: golden hour and wet overcast.
- Bake Adaptive Probe Volumes for indirect light. Add box-projected reflection probes along the road and at intersections.
- Add distance and height haze matched to the sky color.
- Tune SSAO for contact under cars and at building bases.
- Enable GPU Resident Drawer and GPU occlusion culling, and measure both on and off.

**Done when:** the slice reads as lit by one sky, and cars no longer look pasted onto the road.

### Phase 3: road and cars
- Tileable PBR asphalt (albedo, normal, mask) with decals for lane paint, cracks, manholes, patches and puddles.
- One hero car with real wheel wells, interior, glass, clear-coat paint, working head and tail lights, and 3 LODs.
- At least 6 distinct traffic models with LODs and shared materials.
- Contact shadows or a blob decal under every vehicle.

### Phase 4: city kit
- Replace cube facades in the slice with a modular kit: 4 to 6 building families with window depth, ledges, ground-floor storefronts and roof detail.
- Use trim sheets and atlases. Vary lit windows with emission masks instead of real lights.
- Add street props: lamps, signals, barriers, signs, trees.
- Add LOD groups and simplified skyline meshes for the far distance.

**Done when:** no bare box is visible from any camera bookmark.

### Phase 5: sense of speed and reflections
- Speed-based camera FOV, subtle camera shake and motion blur that keeps the hero car readable.
- Screen space reflections and GTAO are documented for URP in Unity 6.7 LTS. Propose that upgrade on a separate branch, test all packages and missions, and proceed only with the owner's approval.

### Phase 6: roll out
After the owner approves the slice, apply it to `Main_Scene` district by district through an idempotent editor tool with Undo support. Profile after each district.

## 5. Acceptance criteria

- 1080p, 60 FPS median on the target laptop; 95th percentile frame time reported, aim ≤ 20 ms.
- VRAM use stays under about 5 GB.
- Same-camera before/after captures for every bookmark.
- No new console errors; driving, traffic and both missions still work.
- The owner approves the look. Numbers alone do not pass a phase.

## 6. Report after each phase

State what changed, which files, what was tested and how, frame time and memory before and after, screenshots, and what remains unverified.

## First task

Do Phase 0 and Phase 1 only, then stop and show the results.
