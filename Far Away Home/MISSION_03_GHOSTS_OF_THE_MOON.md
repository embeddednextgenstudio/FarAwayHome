# Mission 03 — Ghosts of the Moon

## Launch and campaign continuity

Mission 03 is implemented as a runtime-authored playable graybox in Main_Scene. Finish the Orbital Prison rescue, speak to Kai aboard the carrier and land at Dr. Voss's Mars research base. Talk to Voss after landing and accept the decoded lunar lead. Mission 03 also appears in the title-screen Progress menu and the in-game Player Menu > Progress.

The Orbital Prison completion flag unlocks the mission. Legacy Shadows of Earth saves with the MoonLead completion flag also qualify, independently of Orbital Prison completion. The previous mission's saved progress is compatible with the additional optional Mission 03 checkpoint field.

## Mission sequence

1. Voss briefs the party. Accept or return to free roam.
2. Walk to the marked launch apron and board the designated fighter.
3. Choose a salvage-crew bluff or fight the patrol. The bluff succeeds; combat increases the lunar alert. Both routes require landing.
4. Fly through the civilian or emergency docking beacon and investigate the industrial market.
5. Find Naomi, learn about Kron's arms purchase and accept three Hellraizers. The player's unlock is permanent. If the inventory is full, the weapon is stored in the backpack.
6. Test the weapon on practice targets or skip training. Obtain Naomi's sales ledger and suspicious shipment routing record. The resource-control agenda and alien rumor remain unverified intelligence.
7. Defeat private security guards, bots and the heavy security mech. The mech's power core has exposed and sealed intervals; the HUD reports its current state.
8. Restore pad power, board the fighters and defeat Kron's contract interceptors. Fly through the escape beacon and the Mars landing beacon.
9. Deliver the ledger to Voss. Campaign completion is awarded after the Mars debrief. Free roam resumes and Hellraizer remains available.

Flight controls are WASD or the right stick for steering, Space, mouse fire or RT for weapons, Shift or LT for boost, Esc or B for pause. Ground movement, combat and interaction use the existing gameplay bindings.

## Implementation and verification

- Campaign entry, progression and saves: FreeRoamSession.Moon.cs, FreeRoamSession.cs, FreeRoamSession.Progress.cs, PrisonVossOutpost.cs and the Progress menus.
- Mission flow, runtime spaces, character staging, encounters and flight: MoonMission.cs and MoonMission.Flight.cs.
- Hellraizer damage, weapon appearance and heat display: HellraizerPulse.cs, FAHArmoryPresentation.cs and AmmoCounter.cs.

The runtime implementation reuses the existing campaign player, player camera, weapon inventory, Voss base, fighter model, prison cast and Naomi's imported companion model. District geometry, flight encounters, subtitles and procedural weapon effects are playable graybox systems. Final authored lunar environments, full cinematic transitions, mission-specific recorded dialogue, advanced companion combat/navigation and production-quality mech/bot models require further iteration.

Unity's supplied C# compiler successfully compiled fps.Gameplay, fps.UI and Assembly-CSharp using the project's cached compiler references. Unity Play Mode was not changed and no scenes were saved or NavMeshes baked under the repository instructions.

## Play Mode acceptance checklist

- Complete Mission 02 and land at Voss's base. Inspect the new briefing and confirm that the locked title entry becomes available.
- Accept and decline the briefing separately. Verify departure and restoration of free roam.
- Play both patrol choices through to the lunar market. Confirm the different alert state and guard count.
- Test keyboard and gamepad flight, including pause, flight checkpoint retry and the two return beacons.
- Test standard combat, Hellraizer in a full inventory, repeat gift interaction, heat recovery, one-hit-per-target chaining, line-of-sight and friendly exclusion.
- Reload at departure, after touchdown, after the gift, after evidence acquisition, before launch and before debrief. Verify that phase, alert, reward and ledger state persist.
- Defeat the mech and complete the Mars debrief. Verify completion, retained weapon, archived-ledger message and ordinary Mars free roam.
- Regression-test Missions 01 and 02, prior saves, Vesper travel and existing menus before packaging a build.

## Production quality pass

The Mission 3 issues document and the 13-page storyboard define the playable sequence, visual direction and quality targets. The proposed 62–96 minute duration should be measured after the district and encounters are fully authored.

### Critical fixes

| Area | Production requirement | Current progress |
| --- | --- | --- |
| Replay and loading | Profile the initial Mars scene load and runtime initialization, avoid visible city flashes during replay, and play a skippable launch or transit sequence while the next location prepares. | Loading and transit work remains. |
| Voss briefing | Face displays toward the research chair, show a single readable conversation, use verified voice and facial motion, and allow the player to decline and return to Voss naturally. | Display orientations, overlapping Mission 3 UI and transient interaction ownership have been addressed in code. Verify the briefing and lip sync in Play Mode. |
| Navigation | Use an unobtrusive directional HUD with a distance readout, ship boarding interactions, readable local signage and pressure doors. | Removed the departure cube and resident nameplates, separated the HUD distance from the world marker, changed interior objectives to nonphysical anchors, and reused the available airlock door visual on the settlement exterior. |
| Ground arrival | Real touchdown, safe disembark position, walkable pad edges and pressure-gate entrance. No stuck or trapped player. | Existing surface route and pad need a collision and arrival QA pass. The player grounding reset now clears the footstep counter and quiet ground reacquisition avoids a landing sound. |
| Party and wardrobe | Keep Kai and Maxime distinct, visible, grounded, independently moving and appropriately dressed. EVA equipment is mandatory outside pressurized areas. | The player requires a suit on lunar surface phases, Maxime requests the existing open-helmet suit fit, and companion following now checks terrain and clearance. Kai's wardrobe, suit fit, Maxime's suit fit and companion recovery require visual and navigation QA. |
| Naomi | A distinct, professionally dressed Black weapons engineer with her own model, believable workshop and readable facial performance. | A new compatible model, clothing, rig and tested facial animation remain required. |

### Environment and cinematic production

| Phase | Required experience |
| --- | --- |
| Mars departure | Briefing with Kai's encrypted module, rotating lunar route display, three visible jets and a cinematic launch using existing flight patterns. |
| Patrol | Detailed ships, formation camera, readable cockpit hail, civilian clearance or combat with different alert states. Keep combat in first person. |
| Lunar touchdown | Crater terrain with a natural distant horizon, landing approach, thruster dust, stable touchdown, helmeted companions and safe surface exploration. |
| Settlement | Multiple visible districts, interconnected pressure habitats, industrial freight access, detailed modular architecture, cargo and mining infrastructure, vehicles and distant traffic. Use scale, lighting and silhouettes to establish a functioning lunar city. |
| Market | Populated and pressurized industrial concourse, believable civilian routines, neutral patrols and an unobtrusive route through freight lifts to Naomi's workshop. |
| Workshop | Character-driven engineering space, tool handling, distinct localized dialogue, three individually presented Hellraizers and a holographic route display for the ledger. |
| Lockdown | Distinct connected freight arenas, security reinforcements motivated by the ledger transfer, civilians evacuating, drones and a heavy mech with readable weak-point windows. Restore pad power through a believable control system. |
| Escape | Surface launch, interceptor engagement, compressed transit to Mars, safe landing and final debrief. |

Earth and the lunar skyline need layered visual depth, including visible orbital traffic, moving spacecraft and subtle planetary shading. Industrial release effects should behave appropriately in a vacuum, using localized gas venting and thruster dust. Preserve first-person gameplay and reserve external character views for intentional cinematics.

### Acceptance gates for the production pass

- Replay from the title and enter naturally after Mission 2. Record loading times and verify decline, re-entry and checkpoint restoration.
- Complete both clearance and hostile patrol routes from departure through the Mars debrief. Confirm party, ledger, alert state and single Hellraizer reward survive checkpoint reloads.
- Walk, jump and approach the pad, airlock and every combat arena without collision traps. Assert both allies remain grounded and can recover after separation.
- Inspect each character and costume close up in pressurized and exposed locations. Verify faces, materials, animation, mouth movement and transitions.
- Verify first-person camera and input restoration after every cinematic, flight and dialogue. Check keyboard, mouse and gamepad at representative display resolutions.
- Capture footage of the full mission and compare each phase with the storyboard. Measure frame rate, loading time and encounter pacing with a representative build.
- Re-test the earlier missions and free roam before accepting the production pass.
