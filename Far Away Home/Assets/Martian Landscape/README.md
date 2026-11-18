# Martian Landscape

Original image-generated surfaces processed in Blender at 1024 × 1024. Regolith, basalt, ice and groundcover have base color, tangent-space normal and linear roughness maps. Water includes ripple height and normal maps for the lake shader. Relief is estimated from the generated images.

In Unity, use **Tools → Far Away Home → World → Create Martian Landscape Materials** to generate four URP Lit materials and four Terrain Layers. Assign the Lit materials to mesh renderers and adjust UV tiling to the scale of the existing terrain mesh. Terrain Layers are for objects using Unity Terrain. The starter materials use scalar smoothness. To use the roughness maps in a custom shader, invert roughness to obtain smoothness.

For the lake, use the ripple normal with two independently scrolling UV samples in a water shader. The current V4 lake's URP Unlit material will need a shader that supports normals to display the ripple detail. The vegetation is groundcover for terrain painting and can be paired with existing foliage meshes.

Importing the pack does not change scene assignments. Source descriptions are in Image prompts.md.
