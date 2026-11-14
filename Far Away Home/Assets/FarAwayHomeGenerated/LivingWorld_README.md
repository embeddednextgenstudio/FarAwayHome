# Living World NPCs — Phase 1

Open **Tools > Far Away Home > World > Install Living World NPCs** in Edit Mode.

1. Assign one or two compatible **character prefab assets** (including UMA prefabs if already configured).
2. Assign **Habitat / daytime location** and **Nightclub location** scene Transforms.
3. Choose NPC count and click **Build / Replace Living World**.
4. Inspect the generated `FAH_LivingWorld_NPCs` root and move its five zone markers onto accessible ground. The default markers are approximations only.
5. Bake a **Unity AI Navigation NavMesh** connecting destinations. No baked NavMesh means NPCs deliberately remain stationary, with a Console warning rather than walking through walls.
6. Press Play. The independent clock starts at 12:00 and advances at 0.5 in-game minutes per real second by default. At 19:00 NPCs begin preferring nightclub/social zones, returning to daytime/home/social zones at 07:00.
7. Save the scene after testing.

## Animation
- Each agent drives optional Animator parameters: `IsWalking` (bool), `Social` (trigger), and `Dance` (trigger). If the character's Animator Controller lacks those parameters, movement and social facing still function but no matching gestures are played.
- To see visible walking or social gestures, assign a compatible Animator Controller and states/transitions to the **source character prefab** or each generated NPC. The installer does not overwrite existing animation controllers.
- If a UMA avatar builds asynchronously, check the Animator and controller after UMA finishes generating.

## Safety and scope
- The installer creates only the removable `FAH_LivingWorld_NPCs` scene root. Rebuilding replaces only this root. Existing club dancers, Asuna, PHOENIX GT, missions, and FPS gameplay are untouched.
- The NPCs use a simple schedule-based zone preference and local proximity social encounters; this is not a full conversation/dialogue system.
- This clock does not alter the sky, weather, UI time, or other world systems.
- If your character prefab contains additional movement or gameplay scripts, inspect the generated instances and disable conflicting scripts as needed.
- **Performance:** start with 6–8 NPCs. Social checks currently scan agents periodically; keep crowd counts moderate.
- **Known limitation:** the installer does not automatically build NavMesh surfaces, generate UMA recipes, create animations, or determine door navigation. Club entry requires a connected NavMesh, accessible doorway, and suitable zone marker placement.
