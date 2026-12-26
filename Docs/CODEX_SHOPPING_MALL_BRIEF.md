# Codex brief: Longwave Mall quality pass

## 1. Goal
Make Longwave Mall feel like a living place, using Star Wars Outlaws as the quality reference. Borrow the **techniques**, not the content: do not copy Lucasfilm or Ubisoft characters, names, dishes, models, audio, textures or layouts.

Engine: Unity 6000.6.4f1.

## 2. Read first
- `Docs/Shopping mall main issues and how to improve.docx` (images 1–4 are the Outlaws references)
- `CODEX_AAA_IMPROVEMENT_PLAN.md`, section 16 (working rules) and section 17 (reporting). Both apply here.
- `Far Away Home/Assets/FPS/Scripts/Gameplay/MeridianSphere.cs` (entrances, lift, shops)
- `.../Gameplay/LongwaveResidents.cs` (NPC spawning and conversations)
- `.../Gameplay/ResortHumanMotion.cs` (NPC posing; also used elsewhere, so check all callers before changing it)
- `Far Away Home/Assets/Glass Meridian/Longwave Sphere/Longwave Sphere.prefab`

## 3. Findings from a read-only review (not tested in play mode)
- Entering or leaving is a button press that teleports the player.
- Mall NPCs have no animator controller. Poses are driven by code using sine waves and leg IK.
- 16 NPCs use 5 models (`Gio` appears 5 times).
- One conversation system, two speakers, subtitles only.
- The prefab has no AudioSource, ReflectionProbe, LODGroup or ParticleSystem components. Check for ones added at runtime or in the scene.
- The lift moves a cabin with a gate; no shaft or mechanism was found.
- The grill sells "Grilled vegetables". No meat or fish was found.
- No editor script that generates the mall prefab was found. Confirm this before editing it by hand.

## 4. What to take from the Outlaws references
| Seen in the references | Apply in Longwave Mall |
|---|---|
| Image 1: sacks, crates and trays of produce around a shared table | Layer each stall with stock, containers and used tableware |
| Images 2–3: a counter under a canopy, ringed by stools, with lanterns and steam | Make each food stall a self-contained landmark with its own roof, seats, warm light and steam |
| Image 3: customers lean in and eat; an animal sits on the counter | Give every NPC a task with matching props and hand contact |
| Image 4: a cook area with flame, pots and tools behind a lit counter | Show food being prepared, with fire, sparks, smoke and a working cook |
| Image 2: a "Sit" prompt at the stall | Let the player sit, order and eat |

Outlaws also has a street food activity: the player sits at a vendor, pays, and shares a meal with a companion, with optional button prompts. For Longwave Mall, start with sit, pay and a short eating sequence with an ally. Do not add button prompts in the first version.

## 5. Tasks, in order
Finish and report one task before starting the next.

**T1. Entrances**
- One entrance per side. Find why two appear on one side.
- Doors open automatically for player and NPCs, and close afterwards.
- Replace the teleport with a walk-through, with the mall interior visible through the doorway. The old building interior and its NPCs must not be visible.
- Done when: all four sides can be walked through in both directions with keyboard and Xbox controller, with no fade, snag or fall.

**T2. NPC bodies**
- Fix the white material and the twisted legs and feet; find the root cause first.
- Use humanoid animation clips: at least 3 idles, sit, eat, drink, talk, walk and cook. Add foot IK only as a small correction.
- Done when: 5 minutes of observation shows no twisting, sliding, floating or synchronised gestures.

**T3. NPC variety**
- At least 12 visibly different people, with no identical pair in the same view.
- Remove the stereotyped outfit on the Black male NPC noted in the Docs. Choose clothing by the character's job and personality, never by race.

**T4. Food stall vertical slice**
- One grill stall with fish, pork and steak, visible fire and smoke, a vendor and two seated customers.
- Player can sit, order, pay once per order and stand up again.
- Get approval on screenshots and video before rolling this standard out to other stalls and the city street vendors.

**T5. Voice and sound**
- Vendor greetings and sales calls, customer conversations, crowd ambience, sizzling, doors and footsteps.
- 3D spatial audio with subtitles. No line repeats back to back.
- Use only audio the project is licensed to use. List any placeholder.

**T6. Materials and props**
- Separate materials for floor, walls, tables and lift, with normal and roughness detail and consistent texture scale.
- Replace primitive-looking cups, food, plates and counters near the player.

**T7. Lighting**
- Warm stall lights against a cooler atrium, reflection probes, baked or mixed lighting and ambient occlusion.

**T8. Lift**
- Visible shaft, guide rails, cables, counterweight, landing doors and cabin doors, with motor sound.
- Doors never open onto an empty shaft. The player cannot fall or clip while riding.

## 6. Performance and checks
- Record frame time, draw calls and memory at fixed camera spots before T1, and compare after each task.
- Ask the owner for the target hardware and frame rate.
- Add LODs and occlusion culling for new assets.
- Keep existing purchases, meals, posters and lift controls working.
- If you cannot run the Unity Editor, say so and do not report runtime results.

## 7. Needs the owner's decision
New character models, animation clips, voices and food models may need asset packs or generation tools. List options, cost and licence, and wait for approval before adding any.
