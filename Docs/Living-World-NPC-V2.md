# Living World NPC V2

## Audit

Main_Scene has eight existing FAHLivingWorldAgents under FAH_LivingWorld_NPCs. They use two humanoid FBX character models, one shared clock, five named zones, and optional animator hooks. The V1 code chooses approximate day/night destinations and offers proximity greetings, but has no per-person timetable or conversation memory. The separately managed Mars UMA population, nightclub UMA dancers, and companion each have their own lifecycle and controls.

Neither of the existing baked NavMesh surfaces covered the five Living World markers. The pilot characters had humanoid avatars and no Animator Controllers. The initial Unity Console error count was zero. The original NavMeshes are left intact.

## Configure the pilot

1. In Main_Scene Edit Mode, open **Tools → Far Away Home → World → Living World NPC Manager**.
2. Choose **Configure three-civilian pilot**. This opts in Living NPC 01–03 and adds project-local pilot components and markers. The existing scene must be saved manually if you choose to keep the settings. Undo restores the scene changes.
3. Select an NPC to edit identity, profession, personality, locations, timed schedule entries, and behavior switches. Play Mode shows the current routine, location, and encounter counts.
4. The pilot uses the existing clock at its own pace. Assign the clock's optional World Time Source to follow the Mars controller's time without driving it.
5. Aim at a pilot civilian within 3 m and press E or gamepad X. Use arrows or the D-pad to choose a topic. Enter or gamepad A selects it. Escape or gamepad B closes it.

V2 extends the existing agent instead of replacing its component. An isolated pilot NavMesh uses existing terrain and nightclub colliders, with a bidirectional link through the actual door. The door treats walking V2 agents within range as additional visitors. Existing player detection and the club dancers stay in place. The other five living-world agents retain their original settings.

V2 uses complete NavMesh paths, registered nearby agents for social checks, cooldowns, and slower decisions beyond the viewer radius. Stable identity keys store player meetings, topic and activity history, and contact counts in local PlayerPrefs. Authored profession, home, workplace and schedules are inspector data. The simulation derives the active slot from the clock when play resumes. Opt-in agents can accept an existing seat marker, and work, shop, public, and social activities accept any assigned scene destination. Lift and teleport routes still require explicitly authored navigation and testing.

The interaction service listens to the player's equipped weapon event and damage notifications. The public event API also lets scene logic publish danger. Civilians seek home if reachable, and security roles try to investigate. The pilot does not change weapon or enemy behavior.

## Unity verification

- NavMesh preflight found complete routes from the residential marker to work (6.0 m), Public Social Space (70.2 m), and the nightclub dance floor (139.6 m).
- Mira Vale visited the public space. Ilan Moss traveled from the residential marker to work. Mira and Tavi Reed both traversed the live nightclub entrance link while the panels opened, entered the dance animation, and started a social pause together.
- All three entered the humanoid walk animation. At the evening clock change, all three returned to the residential marker.
- Unity's Input System dispatched E after a camera aim prompt. Tavi replied with their profession and current nightclub activity. An injected gunfire event put both club civilians in Sheltering.
- Tavi's saved player meeting and familiarity with Mira survived a Play Mode restart. The final test returned zero Console errors.
- The pilot used a controlled clock and accelerated Play Mode time. No broader population rollout, standalone benchmark, seating layout, or lift/teleport traversal was tested.

The PR contains the implementation and generator. The active scene and generated Animator Controller stay local until explicitly saved or regenerated.
