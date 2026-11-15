# Hyper-Realistic Materials V1 pilot review

## Read-only inventory

Unity 6000.6.4f1 used the Linear color space and the project's Default_PipelineAsset (URP 17.6.0). The inventory indexed 1,597 materials, 1,648 textures, 389 prefabs, 421 models, 95 scene files, 101 project shader files, and 18 Shader Graph files. Main_Scene contained 428 distinct material references across its loaded renderer hierarchy, including inactive children. The scan recorded 28 empty renderer slots. Scene dependency results are transitive, and a scene's model dependency can include several embedded materials. Prefab renderer slots and the loaded scene's renderer slots were inspected directly.

The inventory marked 1,166 materials for scoped review, 245 for preservation of transparency or character shading, 178 for preservation as existing materials, and eight as using a missing or Unity error shader. The eight were the three Armature materials and five tunnel or tunnel-emission materials. Among the 428 loaded-scene materials, 382 lacked a conventional normal-map binding and 352 lacked a conventional albedo binding. Procedural shaders, intentionally flat surfaces, and alternate shader properties can account for some of these findings. Material flags need a visual and semantic check before replacement.

The review located the existing V2 facade tools, V3 PBR generator, V4 facade generator, Graphics Foundation, and earlier procedural titanium panel library. Existing V2 geometry provided an example of why a background wall behind facade trim can be a poor upgrade candidate. The final pilot chose a visible player-home wall section with a known source slot. Global UV distortion and texel density are review items outside the five metered pilot faces.

## Seven source slots

| Renderer | Original material | Variant |
| --- | --- | --- |
| Player-home front right solid wall | Titanium Wall | Titanium armor |
| Level 2 engineered elevated-road surface | FAH_Engineered_Asphalt | Composite road |
| Player-home walkable floor | Graphite Floor | Anti-slip floor |
| Player-home left moving door armor | Sliding Door Armor | Brushed door |
| PHOENIX GT hood | Phoenix GT | Automotive finish |
| Female soldier companion shirt renderer | body | Woven textile |
| Nightclub left wall | DarkWall | Club graphite |

Five variants use original procedural base color, tangent normals, and a packed R metallic / G occlusion / B height / A smoothness map. The stock URP Lit shader samples metallic, occlusion and smoothness. The height channel is available as data for a later shader workflow. Directional grain, seams, fastener impressions, floor traction, road aggregate and fluted panels provide surface detail. Geometry, emissive trim, and existing lighting remain authored in the scene.

Hood and shirt variants keep their source albedo and normal maps. The hood also keeps the existing livery and metallic map. Their new detail normals add fine paint texture and a woven pattern respectively. The shirt variant is applied only to the separate opaque clothing renderer. No external texture assets were imported. Original procedural finishes were visually compared in Unity and are not photographic scans.

Architecture, road and floor use 2048×2048 maps. Door, hood, shirt and club use 1024×1024 maps. All 17 generated files have mipmaps. Five color textures use sRGB, and seven normal textures and five packed maps import as linear. Unity reported zero import mismatches. The inspected PC graphics formats were BC7. Unity's editor runtime-size API reported 123,049,600 bytes for the 17 maps. The estimated fully resident compressed GPU mip-chain payload is approximately 58.7 MiB. The two figures measure different things.

## Verification

Seven paired Unity camera captures used fixed framing, HDR post-processing and matching temporary comparison lighting. The review checked grain direction, lane-marking separation, a clearer metered exterior wall, the door leaf, floor traction, the vehicle livery, the separate shirt and the nightclub panels. Unity restored all seven original assignments in a controlled test. The hood and shirt reported their original base textures plus the appropriate detail map in Play Mode. The final Console error check after the pilot benchmark returned zero errors. Older sample assets produced legacy-serialization warnings during the inventory.

A fixed elevated-road camera at 1280×720 in Unity Editor Play Mode used a 120-frame sample per condition and an ABBA order on an RTX 3050 6 GB Laptop GPU. Only the road slot changed during this benchmark.

| Condition | Mean frame | Average FPS | Median frame | p95 frame |
| --- | ---: | ---: | ---: | ---: |
| Original | 28.46 ms | 35.1 | 27.23 ms | 36.44 ms |
| Pilot | 28.87 ms | 34.6 | 27.25 ms | 36.32 ms |

This is a short, fixed-camera editor sample. Whole-scene, other GPU, and standalone performance remain unmeasured.

## Review and restoration

Open **Tools → Far Away Home → Graphics → Hyper-Realistic Material Manager** to inspect selected renderer slots and create compatible variants. **Export Material Inventory** generates the material index, texture index, and pipeline metadata. **Restore Recorded Material Slots** applies the original slots if their local rollback records are available and the assigned variants still match. An editor that did not apply the pilot can manually reassign the original assets listed above. The original source assets are kept, and the pilot assignments are version-controlled. Unity's compatibility serialization updates were committed separately in the main checkout alongside the generated pilot assets.

Main already contains the generator, manager, 17 maps, seven variant materials and seven scene references at the time of review. This PR records the review findings. Coverage is limited to the seven pilot slots. Project-wide assignment, authored transparency variants, hero 4K textures, and further category expansion await visual approval.
