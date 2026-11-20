# Police VoiceGPT experiment

12 short English lines generated locally with the imported VoiceGPT 0.1.6 engine and its bundled Royce reference voice. Total audio: **33.10 seconds**. Four contexts, three variations each: patrol, warning, engage, and clear. No cloud voice generation is used.

## Try it

1. Open `Assets/Main_Scene.unity` and enter Play Mode.
2. Approach a blue-armored city police officer. Routine remarks are occasional, not continuous.
3. Police warning and combat dialogue follows the existing response to being shot or to nearby player fire. Hostility and damage rules are unchanged.
4. When the existing retaliation timer expires, an officer can announce a return to patrol.

Voice playback is positional, with a head-height emitter and subtitles. Shared cooldowns reduce overlapping police voices. Defeated officers stop speaking. Clips load on demand, and no Python or speech inference runs in the game.

## Edit or regenerate

- Profile: `Assets/Resources/PoliceVoiceGPT.asset`.
- Clips, scripts, and provenance: `Assets/Audio/Police/VoiceGPT/`.
- Edit the twelve entries in `lines.json`, retaining their IDs and contexts.
- Outside Play Mode, choose **Tools > Far Away Home > Audio > Bake Police Lines with VoiceGPT**.
- The bake runs in a hidden external Python process, using the project's local Python environment. Output and `generation.log` are under `Library/PoliceVoiceGPTBake`.
- On success, the tool imports the WAVs and updates the profile. Existing audio can be reinstalled using **Tools > Far Away Home > Audio > Install Police VoiceGPT Experiment**.
- `requirements-lock.txt` records the environment used. The local VoiceGPT wheel is referenced relative to the Unity project root.

## Python package compile fix

Unity Python Scripting 7.0.1's legacy `TwoPaneSplitView` referenced `IUxmlAttributes`, which failed to compile in Unity 6000.6.4f1. The package is now embedded in `Packages/com.unity.scripting.python`, with Unity 6 UXML registration migrated to the current attribute-based API. See that package's `UNITY6-COMPATIBILITY.md`. Regenerating PackageCache will not remove the fix.

## Verification

- C# compilation passed after the package migration and voice integration.
- Python initialized, and the Python editor's UXML layout cloned with one registered custom splitter.
- All twelve clips generated, imported, and passed duration/non-silent waveform checks. Output is mono 24 kHz, 16-bit PCM. Raw model peaks ranged from 0.758 to 0.873 before conservative gain/peak capping.
- Main_Scene Play Mode spawned ten actual police voice components, each with the twelve-line profile.
- A patrol line played on a nearby officer. Applying one point of damage through the existing Damageable path triggered the Warning context and audio. The existing combat logic subsequently produced Engage dialogue; expiration of its retaliation timer produced Clear dialogue.
- Example observed lines: “Routine patrol. Carry on.”, “Shots fired! Keep back.”, “Suspect in sight.”, and “No visual. Standing down.”
- Police subtitles visually checked in the Game view. Test changes were confined to Play Mode; no validation officer or temporary testing object was saved in the scene.
- No standalone build or exhaustive listening/transcription review was performed. This remains an experimental voice pack for review.
- Existing city navigation warnings and unrelated Blender/avatar/nested-weapon-prefab import errors were observed; this pass did not repair those systems.

## Compatibility notes

The bake adapter handles Windows UTF-8 output for phonetic characters and stores NLTK data in the project bake directory. VoiceGPT's supplied models and vendor files are unchanged. CPU PyTorch 2.2.2, torchaudio 2.2.2, NumPy 1.26.4, and transformers 4.36.2 were used to avoid incompatible dependency upgrades.
