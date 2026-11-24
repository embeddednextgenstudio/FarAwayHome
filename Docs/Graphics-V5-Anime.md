# Graphics V5 — Anime Cinematic pilot

Target: original auburn-haired armored companion and brown-haired protagonist in tan jacket, warm Mars lighting, restrained dark outlines and anime lighting bands. Preserve original meshes, rigs, textures and gameplay.

## Try in Unity 6 URP
1. Check out the review branch and open a clean copy of the existing scene.
2. Select the character roots and optionally the hoverbike root in the Hierarchy.
3. Open Tools > Far Away Home > World > Visuals > Graphics V5 > Anime Pilot.
4. Enable outlines for characters; leave optional global lighting and grading off initially. Apply selected pilot.
5. Inspect generated materials and tune shadow tint, threshold, softness, rim and outline width. Enable camera post-processing if testing grading.
6. Compare Scene and Game views at the original camera angle. Use Undo before saving to restore scene assignments. Generated assets remain; remove unused generated assets manually only after checking references.

Only opaque non-cutout URP Lit slots are converted; transparent hair, eyes and custom shaders are skipped. Existing materials are not overwritten. Generated materials are independent copies of albedo/tint only, not full PBR equivalents. No scene is saved automatically. Optional sun and volume changes are scene-wide. Existing volumes or weather scripts may override them.

## Validation required before merge
- Check C# and shader compilation in Unity; inspect forward, outline, shadow and depth passes with Frame Debugger.
- Test skinned meshes, hair, eyes, shadows, fog, cameras, animation and bike motion.
- Compare with cinematic reference; verify outline thickness and performance.
- Verify Undo and prefab overrides, then save/reopen a test scene if approved.

This is an untested first rendering pilot, not a complete anime conversion. Face-specific shading, cutout hair, hand-painted environment textures, sky, dust and additional lights require subsequent work. No Unity Editor execution or visual validation performed remotely.
