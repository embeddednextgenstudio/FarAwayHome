# Expedition and mission performance verification

## Progression

Open Player Menu → Expedition. Select Maximus or Maxime with Left/Right, choose a node with Up/Down, then press Enter or A twice to confirm. Escape or B cancels. Purchases require a writable campaign save. They use the normal primary save and backup policy.

Run `& ./Tools/Test-Expedition.ps1` from the Unity project directory. It compiles Expedition.cs with Unity's bundled .NET SDK, then runs the isolated assertions under Temp. In Unity Edit Mode, `FarAwayHome.Gameplay.FreeRoamSession.CheckSaveCompatibility();` checks the actual Unity JSON serializer, scratch files, campaign migration, primary/backup precedence and duplicate receipts.

Maximus and Maxime share lifetime XP and colony standing. The active hero comes from tactical partner control. The cap is 99,412 XP. Existing saves without expedition data begin at rank 1 with no retroactive mission bonuses. The current finite reward set covers the first three missions, the opening assault and two Mars outposts. It supports the early campaign only. Standing is stored in hundredths. Additional faction, gear, shop and late-game progression still need authored sources and balance work. Field Circuit is disabled because there is no suit energy capacity stat.

## Standalone comparison

Use the Windows profile and the existing clean build workflow on a volume with enough room. Use an isolated Windows test profile with matching test saves, hardware, quality and resolution for both runs. Launch the same new executable twice, closing it between runs.

```powershell
& '.\Far Away Home.exe' -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -fahBenchmark -logFile "$PWD\baseline.log"
& '.\Far Away Home.exe' -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -fahBenchmark -fahSplitMissions -logFile "$PWD\split.log"
Select-String -Path baseline.log,split.log -SimpleMatch '[FAH benchmark]'
```

The split switch isolates disposable Mission 3 geometry in additive runtime scenes and suspends registered Mars scenery, local lights, eligible looping particles and selected street updates during remote gameplay. It keeps the campaign scene resident. Mission 2 already loads the prison and carrier separately. The comparison measures this bundle. Both runs include the weapon activation fixes.

Use identical street combat, flight, prisoner extraction, carrier and lunar routes. The frame meter warms up for two seconds and samples 120 frames per zone transition. A missing row indicates an incomplete sample. Record the quality tier, CPU and GPU alongside median and p95, main thread, draw calls, allocations, working set and errors. Missing GPU timings require a separate profiler capture. Check frame spikes during transitions separately. Verify lobby arrival, passenger transfer, death recovery, return lighting and unloading, repeat with sustained fire and reinforcements, then perform a longer stability run before enabling by default.

Editor inventory on 31 December 2026 counted 45,376 renderers on active objects, including 44,513 enabled shadow casters, 148 animators and 27 particle systems. Runtime batching and visibility change these numbers. No standalone improvement is inferred.
