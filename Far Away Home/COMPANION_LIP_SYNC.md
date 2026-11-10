# Female companion MP3 lip sync

The companion dialogue now automatically adds `CompanionAudioLipSync` in Play Mode. It uses the **female** `CompanionDialogue.VoiceSource` and does not react to the separate male player voice source.

The `civilian_girl` prefab has a `jaw` transform, and its serialized skinned renderers have empty blendshape weight lists. The component therefore searches for a compatible mouth-open blendshape if one exists in the imported mesh, otherwise uses the jaw bone.

## Test
1. Merge the PR, pull changes and let Unity compile.
2. Enter Play Mode. Select `MainHub_FemaleSoldier_Companion` and check for `Companion Audio Lip Sync`.
3. Open **Talk** and select a topic with a female **Opening Voice** MP3, or choose a response with a female **Companion Voice** MP3.
4. Look at her face or ALLY CAM while she speaks. No voice clip means no mouth movement.
5. If the jaw rotates in the wrong direction, adjust `Jaw Local Axis` (e.g. X = -1). Tune `Max Jaw Degrees` (start around 8–12), `Audio Sensitivity`, and `Minimum Audible Level`.
6. If the mesh supports a mouth-open blendshape, set `Mouth Renderer` and `Mouth Blend Shape Name` explicitly for a better result.

## Notes
- Audio-reactive opening is **not phoneme-accurate**. For A/E/O/F/M mouth shapes, the character needs suitable blendshapes and a phoneme analysis system.
- Does not alter the existing animator controller, sleep, follow, doors, Xbox input or camera systems.
- The component is added at runtime by the existing dialogue component; no Editor menu command is required.
- This change has not been tested in Unity Play Mode or Xbox hardware.
