# DOOM-inspired enemy combat reactions (opt-in)

This addition targets FarAwayHome's existing Unity FPS enemy system, specifically `EnemyController` and `Unity.FPS.Game.Health`. It does not replace damage calculation, kill tracking, loot, mission objectives, or companion AI.

## Install
1. Pull the `feature/doom-style-enemy-reactions` branch or merge its PR.
2. Open Unity in Edit Mode. Select **Tools > Far Away Home > Combat > Install DOOM-Inspired Enemy Reactions**. This updates the existing `Enemy_HoverBot` and `Enemy_Turret` prefabs (back them up or use version control).
3. For other scene enemies, select them in the Hierarchy and choose **Tools > Far Away Home > Combat > Add Reactions To Selected Enemy**.
4. For each enemy with a humanoid Animator, add `Hit` and `Stagger` Trigger parameters and corresponding animation transitions, or rename the script fields to match existing parameters. Without clips, there is no visible animated flinch.
5. Assign a matching visual-only ragdoll prefab to **Death Visual Prefab**. A `Space_Soldier_Ragdoll_A` prefab exists in the project, but only assign it to a compatible soldier; do not attach it to robots. The prefab is spawned independently before the enemy root is destroyed.
6. Optionally assign **Robot Death Effect**, **Organic Death Effect**, and **Finisher Effect** prefabs (particle/spark effects). The existing EnemyController death VFX remains intact.
7. Playtest. Shoot a bot: the component fires `Hit` triggers, enters stagger at 25% HP, and shows **E - FINISH ENEMY** at close range. Finishing uses Health.TakeDamage, preserving existing game logic.

## Important limitations
- This is **combat logic and setup**, not authored animation clips or a complete cinematic finishing-move animation. Actual animation playback requires appropriate Animator controllers and imported clips.
- The finisher is an instant kill with optional VFX, **not** a synchronized player/enemy cinematic. Do not expect a DOOM-quality glory-kill sequence yet.
- Existing `EnemyController` may destroy the enemy immediately; the optional independently spawned death visual avoids losing the corpse with the original object.
- Ragdolls require a properly configured compatible prefab with Rigidbody/Collider joints. This script does not automatically generate a humanoid ragdoll.
- The existing training range disables enemy MonoBehaviours on its spawned practice targets; it is not automatically integrated into this feature.
- Unity compile, scene playtesting, animation quality and performance are not yet verified.

## Built-in procedural effects (additional update)

The installer now also adds `FAHProceduralCombatFX` to the HoverBot and Turret prefabs. It creates visible hit-recoil motion (when a suitable child visual pivot is found), a stagger tilt, runtime particle sparks, and physics-driven mesh wreckage on robot death. No imported animation clips or VFX prefabs are required for these effects. The existing `FAHEnemyCombatReactions` still handles low-health finisher prompts and damage logic. Existing robot meshes are reused for debris. Test each prefab: a visual child pivot is required for recoil; flat meshes may not look like full-body character animation.

Humanoid animation clips, skeletal ragdoll joints, synchronized player/enemy glory-kill cinematics, custom sounds, and polished effects are **not** auto-authored by this update. They require character-specific rigging and animation assets. Robot debris is an approximate effect and may be expensive for many simultaneous deaths. The changes have not been compiled or tested in Unity.
