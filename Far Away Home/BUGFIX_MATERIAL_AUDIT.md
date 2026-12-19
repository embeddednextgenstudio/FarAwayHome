# Material shader audit

Invalid materials: 3. Scene/prefab containers checked: 1157.

## TMP_SDF-HDRP LIT
- Asset: `Assets/TextMesh Pro/Shaders/TMP_SDF-HDRP LIT.shadergraph`
- Shader: `TextMeshPro/SRP/TMP_SDF-HDRP LIT`
- Finding: HDRP shader
- Editable native material: False
- No scene/prefab dependency found (may be loaded by code).

## TMP_SDF-HDRP UNLIT
- Asset: `Assets/TextMesh Pro/Shaders/TMP_SDF-HDRP UNLIT.shadergraph`
- Shader: `TextMeshPro/SRP/TMP_SDF-HDRP UNLIT`
- Finding: HDRP shader
- Editable native material: False
- No scene/prefab dependency found (may be loaded by code).

## lambert1
- Asset: `Assets/ThirdParty/WorldAdditions/biped-robot-enemy/Environment.dae`
- Shader: `Standard`
- Finding: No URP pipeline tag
- Editable native material: False
- Scene/prefab dependency: `Assets/ThirdParty/WorldAdditions/Resources/WorldAdditions/invasion-commander.prefab`
