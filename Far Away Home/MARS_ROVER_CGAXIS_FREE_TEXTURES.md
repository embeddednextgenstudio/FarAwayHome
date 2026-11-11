# Mars rover — CGAxis free PBR materials

## Source and license
CGAxis free catalog: https://cgaxis.com/free/ and https://cgaxis.com/assets/free/
CGAxis advertises its free downloads as royalty-free for commercial games, with no attribution required. A **free CGAxis account** is required to download. Review the current license before distributing assets in your game.

Recommended *free-list* textures (search by exact name on the free page):
- **White Space Ship Wall Texture** — armored outer panels.
- **Metal Armor Plates PBR Texture** — alternate armored panels.
- **Scratched Metal PBR Texture** — chassis, suspension, structural parts.
- **Stained Patterned Metal PBR Texture** — mechanical accents.
- **Black Patterned Plastic PBR Texture** — wheels/tires.
- **Quilted Black Fabric PBR Texture** — seat/interior upholstery.
- **Space Station Foil PBR Texture** — solar/technical surface.

**Important:** CGAxis also sells many other sci-fi PBR materials. A texture appearing in the general Metal/Sci-Fi catalog does **not** mean it is free. Use the assets explicitly marked free.

## Install into Unity 6
1. Log into CGAxis with your own free account and download the maps for the selected **free** assets (color/albedo, normal, roughness, metalness, AO when provided).
2. Extract them into `Far Away Home/Assets/CGAxisFree/Rover/` (subfolders are fine). Keep descriptive filenames with the material name and map type, for example `White_Space_Ship_Wall_Color.png` and `White_Space_Ship_Wall_Normal.png`.
3. Merge this PR, pull the repo, and let Unity import the textures.
4. Open `Main_Scene`, choose **Tools > Far Away Home > World > Style Rover With CGAxis Free PBR**.
5. Save the scene. Generated URP Lit materials are stored in `Assets/FarAwayHomeGenerated/RoverPBR/`.

## What it does
- Creates and assigns PBR materials for armor, chassis, tires, upholstery, and technical foil.
- Loads matching albedo, normal and ambient-occlusion maps by filename; converts normals to Unity Normal Map import type.
- Preserves transparent windows, headlights, and luminous instruments.
- Works on an existing rover; does not regenerate it or alter driving/camera/AI.
- Can run again after importing more maps.

## Limitations
- **The actual CGAxis texture files are not included in the PR**, because they require your own CGAxis download/account. The editor tool uses neutral URP Lit fallback colors if files are missing.
- Standalone roughness and metalness maps are not automatically packed into URP's MetallicGlossMap. The tool uses physically plausible scalar metallic/smoothness values; for full texture-driven metallic/smoothness, pack smoothness into the alpha channel of the metallic map and assign manually.
- Filename detection depends on the original files containing material names and `Color`, `Albedo`, `Normal`, `AO`, etc. Rename extracted maps if necessary.
- The rover is still procedural low-poly geometry. Materials improve its appearance but cannot replace high-detail modeling, UV unwrapping or realistic tire treads.
- Not tested in Unity Editor remotely.
