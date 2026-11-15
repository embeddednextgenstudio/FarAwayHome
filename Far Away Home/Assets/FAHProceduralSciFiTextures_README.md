# Far Away Home — Original Sci-Fi PBR Textures

This editor tool **creates the actual PNG files on your computer from code**, rather than requiring purchased/downloaded textures. The source generator is committed to GitHub; generated PNGs are created in Unity when you click the button.

## Instructions
1. Merge/pull this PR, open Unity in Edit Mode.
2. Open **Tools > Far Away Home > World > Visuals > Generate Sci-Fi PBR Textures**.
3. Choose **512** or **1024** resolution and click **Generate All 4 PBR Texture Sets**.
4. Find the generated files in `Assets/FAHProceduralSciFiTextures`.
5. Each of the four styles creates four PNGs and a ready-to-use URP Lit material:
   - `FAH_TitaniumPanels_PBR.mat`
   - `FAH_IndustrialFloor_PBR.mat`
   - `FAH_RoadAsphalt_PBR.mat`
   - `FAH_TowerFacade_PBR.mat`
6. Select a single wall/floor/road mesh, choose the matching style, enable **Apply to selected mesh(es)**, then click **Generate Selected Texture Set**. Alternatively drag the generated material onto a renderer.
7. Inspect the result in Game view. If the texture appears stretched, check the mesh UVs and material tiling in the Inspector.

## Maps and channels
- Base color: sRGB PNG
- Normal: generated tangent-space RGB PNG, imported as Unity Normal Map
- Metallic/smoothness: metallic in **red**, smoothness in **alpha** (linear texture)
- Ambient occlusion: occlusion in **green** (linear texture)
- Textures use repeat wrapping, mipmaps and trilinear filtering.

## Scope
These are **original stylized procedural textures** with panel seams, rivet-like details, floor grids, road markings and illuminated window patterns. They are not photo-realistic scanned textures. All files are produced locally without a network connection, license purchase or third-party texture assets.

The tool does not modify the existing Graphics Foundation V1 assets, render pipeline settings, gameplay or NPCs. It does not auto-save scenes. Re-running overwrites previously generated PNGs of the same names; keep custom edits elsewhere. Material application to selected meshes is Undo-able.

**Not compiled or tested in the user's Unity project**. Check Console errors and visually validate UVs, material mapping and performance before applying widely.
