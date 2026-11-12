# Natural Mars terrain and sky

## Apply
1. Merge this PR, pull, and open the main Mars scene outside Play Mode.
2. Run **Tools > Far Away Home > World > Apply Realistic Mars Terrain and Sky**.
3. Save the scene (Ctrl+S). Enter Play Mode and inspect both the central ground and mountain ring.
4. Check morning, noon, night and sandstorms. The existing MarsDayNightWeather controller is preserved.

## What changes
- Creates a **new** natural rust/ochre/sand albedo texture with multi-scale noise, mipmaps and compression. Does not overwrite the original pink MarsTerrainAlbedo.png.
- Creates URP Lit materials with nonmetallic, high-roughness surface response and assigns them to **FAH Mars Planetary Surroundings** mountain MeshRenderer and, if present, the scene object named **Plane**.
- Replaces the skybox with a subdued dusty procedural sky (only if Unity's Skybox/Procedural shader is available). The existing day/night script can still adjust sky exposure.
- Captures original material and sky references in a MarsRealismRestore component attached to the Mars terrain root, only on first apply.
- Leaves geometry, mesh colliders, rover, NPCs, mission logic, lighting scripts and sandstorms intact.

## Restore
Run **Tools > Far Away Home > World > Restore Original Mars Terrain and Sky** and save the scene. Reapplying is repeat-safe and does not overwrite the initial material/sky backup.

## Troubleshooting and limits
- The tool targets the generated terrain root and an object exactly named **Plane**. If your visible central ground has a different name, it will not be recolored; inspect its MeshRenderer material separately.
- The skybox is visible only when the active camera clears to Skybox and does not have another camera/background override. The procedural sky is a first-pass approximation, not a physically based Martian atmospheric scattering simulation.
- White patches can come from textures, material properties, or lighting; this upgrade replaces the generated mountain material, but unrelated materials remain unchanged.
- The albedo is procedural color noise, not scanned PBR terrain. True photorealism will require rock normals, detail meshes, decals and texture blending.
- Test standalone build performance on the RTX 3050 baseline. Unity runtime has not been tested remotely.
