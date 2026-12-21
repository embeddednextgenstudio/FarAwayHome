# Far Away Home | baseline b3d8a930

Unity 6000.6.4f1, Windows Editor. No scene changes for the audit. MCP reported Default_PipelineAsset in Main_Scene. Forward, HDR, SRP Batcher on, GPU Resident Drawer off, depth texture off, 90 m shadows with three cascades. Generated City Atmosphere High is a different asset with 65 m and one cascade. Verify active pipeline before tuning. WorldCinematicAtmosphere already budgets street lights and MarsDayNightWeather owns weather and time.

## Scene inventory
Direct serialized components excluding prefab expansion unless marked live. Counts are potential casters, not measured passes. A dash means no capture. Game camera draw calls require a rendered frame in each location. Dynamic Moon and EarthDistrict cannot be inferred from their scene files.

|Scene|Draws|Mesh and skin renderers|Cast enabled|Particle systems|Animators|LOD groups|
|---|---:|---:|---:|---:|---:|---:|
|IntroMenu, WinScene, LoseScene each|–|0|0|0|0|0|
|FPS MainScene|–|124|124|0|9|0|
|Main_Scene active Editor inventory|14704|45201 including other renderer types|44386|27|–|–|
|Earth|–|270|269|3|2|0|
|ShipInterior|–|813|688|0|3|0|
|OrbitalPrison|–|359|359|0|0|0|
|Moon runtime|–|–|–|–|–|–|

Editor draws are one view sample, not player FPS. S5 and S6 show 10–39 FPS. No GPU attribution from screenshots. 78 gameplay source files use object searches. WorldPerformanceProbe enumerates cameras and scripts for diagnostics. Measure Update, UI rebuilds and GC in play before attributing cost. Target 16.67 ms at 60 Hz.

## Ranked gaps
1. At 00:20 and 00:35 of the supplied recording eyes and lips intersect nearby skin, with similar breakup at the collar. MoonMission builds skinned actors at (42000,20450,42000), where single precision spacing reaches 3.9 mm. Renderer visibility alone cannot validate geometry. Inspect close-up motion, local transforms and duplicate surfaces.
2. Shadow eligibility is almost universal. Check small props, particles, LODs, camera distance and script enumeration before higher cost effects. Keep baked visibility and probe data separate from runtime-created districts.
3. FreeRoamSession captures and serializes every eight seconds. Primary, backup, manual slots and checkpoint handoffs need ordered atomic writes. MoonMission, OrbitalPrisonWalkthrough and MarsInvasion manage separate objectives. Debrief can obscure unrelated activity.
4. PlayerCharacterController, Jetpack, PlayerWeaponsManager and InvasionTacticalCamera handle input, weapon and chase cameras. Check camera stacking, landing control handoff, first-person materials and shield feedback. WeaponController and Health route hits. MainHubGuard, EarthDistrict and MoonMission combat need consistent sight, cover checks and readable feedback. Scripted waves are distinct from patrols.
5. Imported humanoids and runtime suit rigs use Animator, companion following and ground correction. No OnAnimatorIK or TwoBoneIK match in FPS scripts. Check controller assignments on spawned actors. Hero eyes, suit seams and repeated civilian casts are risks.
6. FieldTerminal partials, mission IMGUI, world markers, canvas HUD and subtitle paths compete for screen space. AudioSource effects and MoonMission dialogue timing need speaker metadata kept separate from display names. Preserve voice lookup keys.
7. Earth ground, trees, silhouettes and Moon shadow-side panels lack material contrast. Avoid global replacements of transparent, particle, UI or UMA shaders.

## Sequence
Collect repeatable zone measurements with an F3 overlay. Isolate geometry and save defects, then objectives, names, UI and combat. Reuse weather and existing rendering ownership for tiered district lighting and materials. Compare the same Mars street, one hostile and a companion conversation at a fixed camera with effects disabled and enabled. Validate at 1080p, 1440p and ultrawide. Stop after Phase 1 and record remaining gaps.
