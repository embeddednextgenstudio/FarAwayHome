# Graphics V4 player-home pilot

Open `Assets/Main_Scene.unity` in Unity 6 Edit Mode. Back up the scene or start from a clean working tree. Choose **Tools → Far Away Home → World → Visuals → Graphics V4 → Build Player Home Pilot**. The tool generates the material library and WestWall prefab under `Assets/FAHGraphicsV4`, then places a single prefab instance on the player home's solid west wall. Review the result before saving the scene. Re-running the build replaces the previous pilot instance.

**Frame Player Home Pilot** positions the Scene view for review. **Regenerate Procedural Maps** explicitly refreshes the generated V4 maps. Normal maps use Unity's normal-map import type. Albedo and emission use sRGB, while the packed metallic/smoothness and ambient occlusion maps are linear. The road, floor, and glass materials are available for future application. The glass is an opaque tinted architectural surface.

The pilot uses one renderer, four material slots, 1,862 triangles, one shadowless cool fill, and a local custom reflection probe. The geometry sits outside the original wall and adds no colliders. The installer disables the superseded V2 or V3 facade child on this wall when present. The front entrance and rear window are outside the pilot area. Undo the scene operation to restore the previous facade.

The review branch contains the generator. Unity creates the generated assets and scene instance on demand so the review can proceed independently of local scene edits. Scene view and Play Mode camera captures were checked in the running editor. City-wide application, global post-processing, and frame-rate benchmarking are outside the pilot.
