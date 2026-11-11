# UMA clothed and animated Mars colonists

Run **Tools > Far Away Home > World > Configure Clothed Animated UMA Colonists** after importing UMA 3 and merging the repaired sample prefab from PR #102.

This creates:
- `Assets/FarAwayHomeGenerated/MarsUMAColonist.prefab` — standalone Mars civilian prefab based on the repaired UMA sample, with **Human Female 3.0** race and the three verified UMA 3 wardrobe recipes `colors_top_Recipe` (chest), `colors_top_bottom_Recipe` (legs), `shoe_low_white_Recipe` (feet).
- `Assets/FarAwayHomeGenerated/MarsUMAColonist.controller` — idle/walk blend tree using clips referenced by UMA's `Chal_Idle.controller` and `Chal_Walk.controller`, driven by the existing civilian `Speed` parameter.
- Automatically assigns the generated prefab to every MarsUmaPopulation component in the open scene.

**Steps:** Run the menu once, save `Main_Scene`, enter Play Mode, inspect an NPC's UMA avatar and Animator. Start with 3 NPCs and `Require Nav Mesh` off to confirm appearance; enable NavMesh and wandering after verifying. With NavMesh off the characters will animate idle but not walk.

**Limitations:** The recipes are basic sample clothing, not sci-fi armor. UMA must have registered the race and wardrobe recipes in its Global Library. The generated prefab is female only initially; more male/female outfit variations can be added later. The included sample animation clips must be humanoid-compatible with the generated UMA avatar. The generated controller does not move NPCs; NavMeshAgent moves them, and MarsUmaCivilian updates the Speed parameter. No Unity Editor or Play Mode validation has been performed remotely.

If the editor menu reports a missing clip, inspect UMA 3's animation sample controllers and provide working idle and walk clips. If clothes still do not show, verify the race reads `Human Female 3.0` (available) and that the three wardrobe recipes are indexed in UMA Global Library.
