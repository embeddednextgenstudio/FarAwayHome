# Mars-style Planetary Surroundings

This editor tool generates an **editable, non-destructive procedural Mars-like landscape** with red rocky texture, rolling hills, rugged distant mountains and a broad central basin. It is intended as a surrounding environment **below** the existing playable plane, not as a replacement for your gameplay floor.

## Installation
1. Merge the PR and pull the Unity project; wait for C# compilation.
2. Open `Main_Scene`. **Select your existing ground Plane in the Hierarchy** (the object whose MeshRenderer represents your current playable floor).
3. Run **Tools > Far Away Home > World > Build Mars Surrounding Terrain**.
4. A new root, `FAH Mars Planetary Surroundings`, appears in the Hierarchy. Its center is based on the selected floor's renderer bounds and its origin is placed 12m below the floor.
5. Inspect the Scene view, especially the edges of your existing plane. Adjust the new root's position and Y as needed so the mountains surround your level without intersecting buildings or the player.
6. Save the scene. The tool creates a generated Mesh asset, material and 512px tiled rocky texture in `Assets/FarAwayHomeGenerated/`.

## What it creates
- 1.4 km x 1.4 km mesh with 192 x 192 grid cells, MeshCollider, rocky procedural colour texture and distant mountains.
- Low central region within roughly 205m radius; hills rise toward the perimeter.
- Uses the project's URP Lit shader when available, otherwise Standard.
- Does not edit the existing floor, level structures, gameplay scripts, navigation, skybox, player or mission markers.
- Repeat-safe: invoking again selects the existing terrain instead of duplicating it.

## Limitations and future polish
- The terrain is a **visual/gameplay blockout**, not photogrammetry or realistic scanned Mars terrain. It uses procedural noise and a colour texture rather than high-resolution rock meshes, cliffs, terrain splat layers or atmospheric scattering.
- It does **not** create a skybox, stars, oxygen, gravity, weather or survival mechanics. Your current skybox is retained.
- The mesh collider can affect navigation or physics if you move the terrain up into your gameplay area. Keep the center beneath the existing plane.
- The landscape is a single mesh, not a streamed open world or Unity Terrain component. No LOD, occlusion or biome scattering yet.
- Unity Editor/Play Mode not tested remotely. If you see pink terrain, verify the project render pipeline shader and material.
