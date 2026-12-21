# AAA pass | review guide

Work is on aaa-polish. Baseline is [AAA_AUDIT.md](AAA_AUDIT.md). See [STORY_NOTES.md](STORY_NOTES.md) for continuity and [AAA_NAME_INVENTORY.md](AAA_NAME_INVENTORY.md) for pre-change references. No hand changes to existing GUIDs, prefab YAML or scene YAML. The comparison scene and new asset metadata came from Unity. Original pipeline and build scene list remain in place.

## Reproduce

Use **Tools > FAH AAA**. Start in Edit Mode. The profiling entries change Play Mode, use temporary startup scenes and restore the old startup scene. Let the run finish. Manually leaving Play Mode cancels the scene sequence. Scene profiling uses the existing campaign verification flag to suppress campaign writes. The replay guard separately snapshots mission preferences. The comparison scene has no campaign component.

|Menu entry|Action|
|---|---|
|Apply All|Create missing config, dedicated tier pipelines and comparison scene, then run validation. Does not launch Play Mode, scatter into an existing scene or overwrite the comparison scene.|
|Rendering / Create or inspect quality and cast|Create or ping Assets/FPS/Resources/FAHQuality.asset. Fill stock material references if missing.|
|Rendering / Build tier pipelines|Create missing project-local copies of the default URP renderer and pipeline under Assets/Rendering. Existing copies are reused.|
|Rendering / Scatter wear on selected surfaces|On selected scene meshes with colliders, raycast down and place up to three undoable, non-colliding surface marks. Creates shared wear materials as needed. Review before saving. No production scenes were scattered into.|
|Slice / Create comparison scene|Build Assets/FAHStreetSlice.unity once in a new additive scene, close it, restore original scene. Runtime geometry is created on Play.|
|Slice / Play comparison|Play the comparison scene alone. Click the moving patrol three times before shield loss, then E to speak, Enter to skip, R to reset. Tab compares dressing and budget, 1–4 change tiers. The comparison is a small interactive demonstration with its own hit test and timed shield. It does not duplicate full campaign AI or inventory.|
|Slice / Profile comparison and dialogue|Capture medium, baseline, high after shader compilation, and scripted hits plus conversation. See Logs/FAH-*.png.|
|Performance / Profile Mars Earth Prison and Slice|Start a guarded sequence at Main_Scene. Includes an Earth avenue test camera because the serialized camera starts disabled.|
|Performance / Profile Earth through Slice|Same sequence starting at Earth.|
|Missions / Replay Mission 03 with profiling|Use the actual title and Progress UI with synthetic controls. Includes scripted positioning, scripted damage to enemies, a controlled fall and close-ups under Logs/Mission3QA.|
|Saves / Verify isolated snapshot round trip|Exercise background write, backup rotation, invalid primary recovery and checkpoint fields under Temp/FAH-AAAPass.|
|Story / Check cast and speaker labels|Check player and companion separation, witness suffix and empty civilian fallback.|
|HUD / Check safe zones|Check marker rectangles against the objective and screen boundaries at 1920×1080, 2560×1440, 3440×1440.|
|Validate|Run layout, names, scratch saves, resource shaders, active scene script and material checks, literal subtitle scans and last captured p95 per zone. Findings are in Logs/FAH-validation.txt. It does not simulate every UI state or audit every serialized field.|

## Configuration and fallbacks

F3 toggles FPS, frame time, draw and allocation counters. With the overlay visible F4 cycles tier. The switch is session-only. Some generated materials and props are selected on creation and require re-entering an area to refresh. Missing config uses in-memory defaults. The original URP asset is restored on exit. Existing low-memory mission overrides take priority. A cold Editor shader variant can appear cyan while it compiles. The automated comparison waits for shader compilation.

|Tier|Shadow range and cascades|Per-emitter weather target|Bloom multiplier|Detail range parameter|
|---|---|---:|---:|---:|
|Low|25 m / 1|160|0|30|
|Medium (default)|45 m / 1|450|0.65|55|
|High|65 m / 2|900|1|85|
|Ultra|90 m / 3|1500|1.15|120|

FAHQuality holds initial tier, enhancement switch, display names, tree prefab, road and pavement materials, Lit fallback and both pipelines. Detail chunks are capped at twice the detail parameter in metres. Low uses at most 78% render scale. Low and Medium use Forward with SSAO off. High and Ultra use Forward+ with the existing downsampled SSAO settings on compute-capable hardware. GPU Resident Drawer and GPU occlusion are opt-in for supported D3D12 configurations and remain off by default pending build testing. Do not change project-wide shader stripping to force them on. Grading integrates with IndustrialArtDirection and the existing Mars weather clock. Moon and space bypass Mars surface grading. High adds camera motion blur and Gaussian focus for supported conversation close-ups. Ultra adds grain. Shader resources provide equipment edge lighting, occluded signs, procedural stains, leak streaks, scorch and hazard markings. The scatter tool uses surface quads, so inspect sloped and curved surfaces.

## Gameplay changes

- The lunar district moved to a smaller coordinate range with a 2.4 km camera limit. This reduces world transform quantization at the eyes and lips. The anti-remote-damage filter stays outside Mars. World text now depth tests against actors. A larger seal covers the exposed Mara neck. Consecutive close-ups are required alongside renderer availability tests.
- Autosaves run at existing events and a 90-second periodic fallback. JSON capture remains on the game thread. Periodic disk work runs on a worker on desktop. Manual actions, checkpoints and teardown drain pending work to preserve ordering. Snapshots retain the original schema version with additive playtime, location and preview data. Previews are sampled during unobstructed gameplay, so they may be older than a manual save. Legacy saves may lack thumbnails or time. GPU readback, encoding and forced flushes can still stall. No guarantee of hitch-free playback.
- Witness captions use a cleaned display name. A share resolves its original author or uses neutral copy. Dismissal appears once per visible command page. Common caption requests are prioritized for one frame. Separate bespoke HUD paths still need manual overlap tests. Armory labels stop at 85 m. No dedicated remote armory tracking switch was introduced.
- Existing landing progression is preserved, with slow-motion timing correction. Ground pursuers try side steps when blocked. Patrol animation parameters are cached, distant ticks throttled and inactive views avoid some camera allocations. Timed first-hour tips reference existing optional activities. The slice dialogue is text-only.

## Evidence and budget

Unity Editor Game view, 990×550, Medium, 120 frames after two seconds of warm-up per zone. Each row is the latest full sample for that zone during development, not a simultaneous shipping build benchmark. Numbers in ms except counts. Draws use UnityStats in the Editor when the profiler draw counter returns zero. Batches unavailable. Shadow casters and particles are different counters. Particle systems and counts include other resident zones. Capture logs are local under Logs/FAH-frames.txt. Main and GPU are averages and include stalls. Editor startup and scene transitions skew them. The 16.67 ms target applies to the whole frame.

|Zone|Median|p95|Main|GPU|Update|Draws|Casters|GC bytes/frame|Particles/systems|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|Mars service tunnel|87.79|183.57|122.52|54.33|38.93|5513|208|1186265|10007/425|
|Earth landing avenue|8.61|25.14|55.56|0.66|0.51|420|32|1607609|0/2|
|Prison camera|8.27|12.71|8.42|1.09|0.31|69|0|26014|0/3|
|Moon exterior|27.97|68.83|33.76|7.11|3.83|714|23|209466|10285/432|
|Departure flight|109.23|192.42|120.40|24.04|21.19|71|0|1268387|10795/426|
|Return flight|21.69|52.41|23.86|5.05|2.70|46|0|150335|10069/430|
|Street comparison|8.82|74.11|72.58|3.20|0.19|418|196|1599264|0/0|

Canvas rebuild timing was around 0.01 ms on Mars and Moon. Other captures returned zero or unavailable. The comparison scene also measured 8.31 ms median and 12.81 ms p95 on a second launch. Significant cold-start variance warrants longer steady-state tests. On Mars the first pass measured 94.68 ms median and 166.22 ms p95. The later median improved but the tail worsened. The last Mars capture preceded the detail chunk range adjustment. The Earth sample used a test camera and no full travel sequence. No support for claiming target performance across devices.

Runtime inspection found materials on all seven particle slots reported as empty in Edit Mode. The six gas jets receive a vapor fallback and the weather controller supplies its own dust material. One unused trail slot is excluded for particle systems with trails disabled. Captures confirmed that high quality recovered from the cyan Editor shader placeholder once variants compiled. The comparison shot includes Maxime’s caption. New Mission 3 close-ups show stable eyes and mouths over four frames per actor, without cyan letters crossing the face or visible chest skin through the collar. This is a short test, not a guarantee across all animations. Hair aliasing and bright eyes are still visible.

Final menu replay completed 128 checks with zero failures, including the intentional unassisted drop. The isolated snapshot, HUD and cast tests passed. Main_Scene was clean in Edit Mode after testing, the temporary play-start override cleared, and the primary campaign save retained its previous size and modification time. The frame budget findings remain open. No build was shipped.

## Priority backlog and limits at the review stop

1. **Performance before wider rollout.** Mars exceeds budget substantially. Replay a fixed route in a standalone development build with the target GPU, warmed assets and VSync off. Separate the cold load from a five-minute walk. Record CPU Timeline, GC allocation stacks, GPU passes, overdraw and RenderDoc or Frame Debugger captures. Investigate geometry in the service tunnel, city simulations continuing during off-world play, and runtime material creation. The current counters cover Update and canvas timing but do not attribute every Find call, script, rebuild or GPU pass. Inactive offscreen particle counts are inventory, not GPU cost. Do not infer a 60 FPS guarantee from a short street test.
2. **Rendering coverage.** Adaptive Probe Volume data and occlusion bakes were not generated. No production scenes were saved. The slice has a street reflection probe. Production street and interior reflection coverage, full wet-road reflections, weather tiers across every emitter, and a production-wide migration of legacy shaders remain open. World fog and light zoning reuse the existing weather systems. GPU Resident Drawer is opt-in and unverified. Low/Ultra, device fallback and player builds still need hardware testing. Sky treatment uses existing stars and orbital Earth, procedural cloud cover and night lights. No new ship lens flare, HDR star panorama or universal engine-trail pass was verified.
3. **Environment art.** Commission an art-directed Meridian airport kit with authored shopfront interiors, road shoulders, transit shelters, curbs, modular service ducts, light housings, atlas signage and damaged concrete. Prioritize a tileable 2k asphalt and normal atlas, three authored tree LODs, low-overdraw leaf cards and terrain masks. Current foliage reuses Mini Nature Pack Tree 9. Paving and road use Glass Meridian. Plan a calibrated HDR sky panorama and an artist-authored water and city-light mask before treating orbital lights as geographically accurate.
4. **Gameplay and interface.** Test the save gallery with populated legacy slots and 100 forced checkpoint/load cycles. Verify frame pacing during thumbnail readback. Add location-specific unlock/reward flags, controller tutorial prompts and tracked distant shop routing. Finish priority migration of independent IMGUI panels and test in live 1080p, 1440p and ultrawide builds. Layout checks cover selected rectangles. The campaign combat pass improved target visibility and movement around blockers, not full cover, flanking, AI reactions or encounter balance on every route.
5. **Character and performance capture for later review.** Retain existing Mara and Kai cast IDs. Commission distinct head sculpts, fitted pressure collar meshes, corneal shells, teeth, LODs and compatible viseme shapes. Capture idle turns, low-gravity starts and stops, weapon transitions, eye lines and a two-person briefing. Use clean 48 kHz dialogue stems with approved pronunciation, separate radio processing, footsteps by surface, airlock and jetpack recordings, and adaptive exploration/combat music stems. No new voice, mocap or licensed media was purchased or generated.

Phase 2–4 work is paused. The new comparison is a review tool. Full art direction, hardware qualification and remaining Phase 0/1 items are still pending.
