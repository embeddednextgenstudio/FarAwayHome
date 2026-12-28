# Ghosts of the Moon — progression review

Dr. Voss is a woman. The male doctor in the revision 02 concept illustrations is incorrect. She stays on Mars, guides the crew by radio and receives the evidence in person.

## What changed

* `FreeRoamSession.Moon.cs` previously stopped waiting for the campaign player after ten seconds. Keep the pending request through initialization, release the overlay if it takes too long and wait for eligible on-foot control.
* `MoonMission.cs` now restores the pilot at the fighter approach on a saved departure or retry. A normal acceptance still starts at the briefing. The active Interact binding controls boarding. The Voss reoffer and the lunar pad mesh collider already existed.
* `MoonMission.cs` and `MoonMission.Surface.cs` save the last hostile's defeat separately from terminal use. Market, freight mech, Kepler, Tycho and Faraday preserve cleared state. Rebuilding Tycho puts the pilot on the ground. Ascend again to use the transmitter. Existing saves without this field retain their old phase-start behavior.
* `FreeRoamSession.cs` identifies mission recovery in the defeat message. The earlier `LatticeCarbineFx.cs` change tints renderers without destroying a mesh shared by weapon clones.
* `FarAwayHomeCinematicIntro.cs`, `FreeRoamSession.Moon.cs` and `LunarApproach.shader` give one persistent lunar view ownership of the handoff. Dividing scene progress by 0.9 reached 100% before activation. The new view shows real status changes and rotates briefing notes. Unity can still stop drawing frames during blocking work.

## Evidence and limits

Unity Editor, 28 December 2026. `Assets/Editor/FAHMission3PlayModeQA.cs` runs with isolated save writes and virtual input devices. It can reposition the player, invoke registered interactions, aim aircraft, clear enemies by damage and use invulnerability. Watching this run will show abrupt jumps. It measures progression, not normal pacing or combat quality.

* [Progress replay](Logs/Mission3QA/results-20261228-024032.txt) passed 154 checks including the actual menu path, configured D-pad Down, apron crossing, powered doors, five cleared-sector rebuilds, Voss debrief and return to weapon control.
* [Loading capture](Logs/Mission3QA/lunar-loading.png). Editor log measured 23.19 s scene plus 2.80 s session. Previous run measured 27.61 plus 3.75 s. These two samples cannot establish a speedup.
* The earlier [two-route run](Logs/Mission3QA/results-20261228-023253.txt) registered two failures. The assumed Xbox X was unbound for Interact. One apron walk missed 30 m in 15 s before the EVA jump continued across the edge. The exact obstruction was not identified.
* Remaining checks include a fresh campaign from Mission 1, quitting the application between saves, death at each transition, physical Xbox input, a continuous unassisted playthrough, frame times and broader regressions. Silent dogfights, sparse freight scenery and the lunar skyline remain open.

## Follow-up evidence

* [Two-route audio and recovery run](Logs/Mission3QA/results-20261228-025500.txt) recorded 264 passes and two incorrect landing audio assertions. The tester sampled inside a combat loop on a leg with zero enemies. Both routes reached the debrief. One recreated the mission from a temporary JSON file using Capture, TryDecode and StartMoonMission in the same scene. The other killed the player at the apron, recovered, boarded with D-pad Down and fought the patrol.
* `MoonMission.Flight.cs` now plays the project's Interceptor, Cannon and Explosion clips via cockpit channels. Unity measured nonzero signal from engine, guns and kills in PatrolFight and both Escape encounters. The meter checks individual sources. Speaker balance, physical controller feel and the incoming-hit mix still need listening tests.
* In a failed pad crossing the diagnostic showed W released and zero velocity. Reasserting the synthetic hold produced two clean crossings. This does not rule out a separate collision in the player's recording. Near the touchdown pad, trying to move without progress for two seconds offers Interact to regain footing on the gate approach. That fallback was not triggered during the clean crossings.
* The intro Main Camera now clears dark navy at runtime in Awake. The saved scene was left alone. Its Edit Mode skybox is still visible. No standalone build was tested.
* Next travel and environment reviews should address the repeated wall banks and uniform landing disc in the cinematic, the handoff to the actual pad, directional regolith spray, service robots with visible work routes and large colony landmarks. Keep the newly approved orbital formation art direction.

## Manual retest on a separate save

1. Finish Mission 2 and speak to Voss. Decline, leave and return. Accept and approach the central fighter under the lunar projection. Use the displayed Interact control.
2. Separately start IntroMenu → Progress → Ghosts of the Moon. Check the formation, changing tips and handoff to Voss. Save after accepting, quit and load that save via Continue. Check that the fighter can be boarded directly. Repeat after dying on the apron.
3. Bluff on one run and fight on the other. On touchdown walk straight past the fighters without jumping. Cross the pad, approach the gate, enter the market and visit Naomi. Check that reloading does not duplicate the reward.
4. At each cleared sector listed above, save before using the terminal, reload and verify that the terminal still works and the wave stays cleared. Repeat with death before and after combat. Check the ledger at Kepler and the roof transmitter at Tycho.
5. Disable Faraday, board, escape and land at the Mars spaceport. Verify completion only after handing the ledger to Voss. Confirm normal movement, camera and firing afterward.
