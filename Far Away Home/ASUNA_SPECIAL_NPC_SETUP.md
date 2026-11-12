# Asuna — special story NPC / future companion

Asuna begins as a **medical and field-support specialist** in the generated spaceship's **Medical Bay**. She is not part of the random UMA civilian population and should not be streamed out by MarsUmaStreaming.

## Place Asuna
1. Import the **Free Test Character Asuna** character package into your Unity project, if not already present.
2. Locate its usable character **prefab** in the Project window (not a model FBX, unless you first create a prefab from it). Ensure its required textures, materials, animator and scripts are imported.
3. Open the main Mars scene containing **FAH Giant Spaceship - Generated**, with a child named **Medical Bay**.
4. Exit Play Mode.
5. Run **Tools > Far Away Home > Characters > Place Asuna in Medical Bay**.
6. Drag the Asuna prefab asset into the **Asuna Character Prefab** field and click **Place / Update Asuna**.
7. Select **FAH Asuna - Special NPC** under the Medical Bay, inspect her feet and orientation. Adjust **Room Floor Offset** and **Facing (Y Degrees)** in the installer if needed, then save the scene.

The default placement is local position (4, 0.05, -3) in the room, away from the medical beds at z=+6. This is a staging position; exact placement may need adjustment based on prefab pivot and room furniture.

## Story and future companion hook
The placed NPC receives **MarsAsunaSpecialNpc**, with display name, introduction, and a state machine:
- MedicalBayResident (default): cannot be recruited
- CompanionUnlocked: future mission can call `UnlockCompanion()`
- Recruited: future mission can call `TryRecruit()`

**Important:** `TryRecruit()` currently changes the story state only. It does not attach the existing companion AI, navigation, follow behavior, combat, voice, or save-game persistence. Those will be integrated when her recruitment mission is implemented. There is no new interaction prompt or dialogue UI in this PR.

## Safety
- Repeat-safe: re-running the tool updates position of the same Asuna prefab instead of duplicating her.
- Existing character prefab materials, animation controller and scale are not modified.
- The installer refuses to replace an existing Asuna NPC made from a different prefab.
- The package asset is **not** in the GitHub repository at the time of this change, so you must assign the locally imported prefab.
- The generated spaceship must already exist; the installer does not create a replacement ship or Medical Bay.
- Not validated in Unity Editor or Play Mode remotely.
