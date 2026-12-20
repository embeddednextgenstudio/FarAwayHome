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
