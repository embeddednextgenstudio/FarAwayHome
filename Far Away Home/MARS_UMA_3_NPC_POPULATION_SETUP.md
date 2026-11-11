# UMA 3 Mars Colony NPC Population

## What this adds
An optional **UMA 3 civilian population** for the existing Mars world in Far Away Home:
- 12 civilians by default, adjustable from 1 to 35 in the installer (up to 40 in the component).
- Random terrain-grounded positions around the playable colony hub, with spacing, obstacle checks and a player exclusion zone.
- Civilian roles: Engineer, Scientist, Explorer, Settler, Technician (role metadata for future missions/dialogue).
- Lightweight idle / short wandering behavior when a baked NavMesh is available.
- Staggered spawning over multiple frames and deterministic random placement.
- Optional Animator Speed/MotionSpeed parameter updates if the avatar's Animator Controller supports them.
- No changes to enemies, player, companion, rover, mission systems or existing terrain.

**UMA's actual content is NOT bundled in this PR.** It uses the UMA 3 package you imported into Unity. This integration deliberately has no compile-time UMA reference so it will not break GitHub builds where UMA has not been committed.

## Before running the installer
1. In Unity, create or locate **a working UMA DynamicCharacterAvatar prefab** (from UMA samples or one you configured).
2. Set its race, wardrobe/outfit and Animator Controller. Test that the character generates correctly in Play Mode. Prefer an appropriately dressed Mars colonist, not a bare UMA base body.
3. If you want variety, create several configured UMA prefabs with different appearances, outfits or races.
4. Bake a **NavMesh** on walkable Mars terrain around the colony and avoid buildings/rover. This is strongly recommended for wandering NPCs.

## Install
1. Merge and pull this PR.
2. Open `Main_Scene`.
3. Open **Tools > Far Away Home > World > Populate Mars With UMA Civilians**.
4. Drag your configured UMA **prefab asset** into the window.
5. Choose population count (start with 8–12) and colony radius (start with 100–160 m).
6. Leave **Require Baked NavMesh** on if you have baked navigation. Turn it off to preview **stationary** NPCs without a NavMesh.
7. Click **Create / Update UMA Colony Population** and save the scene.
8. Press Play. Characters spawn around the colony. If no characters appear, inspect the Console and NavMesh overlay.

The installer creates a scene object `FAH Mars UMA Civilian Population`. Move this object to change the center of the population, and adjust the component in the Inspector.

## More varied NPCs
On `FAH Mars UMA Civilian Population > Mars Uma Population > Character Prefabs`, increase the array size and add multiple configured UMA prefabs (for example: engineer, scientist, explorer, settler). The spawner randomly picks one for each NPC. **Roles alone do not change UMA outfits or facial features**; configure those on the prefab/UMA recipe.

## Important limitations
- NPCs are currently **ambient civilians**, not combatants or quest givers. They do not speak, trade, or join the companion AI.
- Wandering requires a baked NavMesh. Without one, NPCs stay idle if `Require NavMesh` is disabled.
- UMA generates meshes at runtime; 12 characters may still cause a brief CPU/memory spike. Start with 6–8 and profile on your target PC/Xbox. Spawning is staggered but UMA generation itself has its own costs.
- The prefab must contain valid UMA races, recipes, wardrobe and runtime dependencies. This PR cannot configure unknown user-imported UMA content remotely.
- UMA 3 package compatibility depends on your exact Unity version and installed UMA release. Verify the UMA demo scene compiles before using the population tool.
- Character animations depend on the Animator Controller assigned to the UMA prefab. The script only sets optional `Speed` and `MotionSpeed` parameters and does not create new animation clips.
- No Unity Editor compile, Play Mode, or Xbox test has been performed remotely.

## Next iteration
After verifying that NPCs generate correctly, add job-specific idle stations (repairing solar panels, checking rover, working at terminals), simple dialogue, NPC LOD/distance culling and quest hooks.
