# Ghosts of the Moon — playthrough review

Reviewed Mission 3.mp4 from the title through 06:42.6. Times refer to the recording. The player reaches Kepler with the signed manifest objective still active. The escape, return flight and debrief fall outside this recording. This is a visual review with a source inspection. Audio, frame rate, console errors and runtime causes remain unverified.

## Priority findings

| Time | What happens | What to check |
| --- | --- | --- |
| 02:13–02:54 | White haze builds during the spaceport fight. At 02:30 and 02:33 it washes out the action. At 02:40 and 02:51–02:54 it still obscures the player and route after control returns. The player eventually reaches the market. | Isolate each emitter and the camera fog. SpaceportPillar.cs ages ceramic dust using local speed. MoonMission.Lobby.cs restores speed at handoff. Check overlapping bursts, LunarVapor.shader opacity and any other effects that survive the cut. Compare the same camera angle before and after the handoff. |
| 01:41–01:46 | Large weapon barrels intrude into the exterior flight shot and cover part of the cockpit display. | Compare MoonMission.Flight.cs with the camera suspension order in MoonMission.Dialogue.cs. Check whether InvasionTacticalCamera.ReleaseCamera restores the weapon camera after flight hides it. Inspect the entire socket hierarchy. |
| 03:31–03:36, 04:54 | The cyan shield covers the aiming area. At 04:54 it fills almost the entire view. | Check shield geometry against the camera in both perspectives. Keep the shield edge visible while preserving a clear view of the target. |
| 04:35–04:39, 05:55–06:05, 06:31–06:41 | The camera intersects Maximus near freight cover and again during exterior movement. His shoulder, face or pack blocks the view. | Check the minimum camera distance in InvasionTacticalCamera.FramePlayer against the actual space behind the player. Test tight corners, looking down and flying. |
| 05:23–05:27 | The security walker goes from full health to destruction in roughly three seconds after boarding. The second and third phases flash by with little opportunity to respond. | Log damage by source, weak-point hits and phase durations in MoonMission.MechCombat.cs. Check whether the player can see and respond to each attack before the next phase. |

## Characters and continuity

- **01:30–01:38, 02:38, 03:36, 04:32–04:44, 05:16–05:23** — Maximus has a vivid magenta beard and hair edge in third person. The portrait at 03:42 looks different. Compare the live avatar's hair and beard material slots and shader support with the portrait model. Check InvasionTacticalCamera.ShowAvatar and MaximusLook.cs.
- **02:33–02:50** — Kai hangs above the floor near the wall with his legs dangling. The gap is especially clear at 02:43 and 02:49. Check the lobby handoff, the ground sample in MoonMission.Follow and the visible model's foot offset. At 02:45–02:49 green shots pass close to Kai. Check friendly-fire handling separately.
- **02:58, 03:11–03:17** — Naomi's and Maximus's hands appear separated from their rifles in several poses. Inspect palm contact and weapon attachment during recoil and transitions.
- **03:38–03:47, 03:57, 04:27, 05:08–05:11** — Naomi's mouth stays unusually wide with exposed teeth and tongue through pauses. Her fingers spread stiffly at chest height. Check jaw and lip reset between lines in CompanionAudioLipSync.cs and compare with the dialogue pose. The face lighting is harsh, Maximus's portrait is washed out at 03:42 and Naomi's forehead is cropped at 03:44.
- **03:03–03:08, 03:47–03:52, 04:31–05:23** — Kai and Maxime switch back into EVA gear indoors. Maximus's lower outfit looks incomplete and his pack remains prominent. Check the suit state across DressLobbyCrew, BuildParty and PoseFlight.
- **05:35–06:05** — The dark jetpack appears stacked over the white life-support unit and separates visually from the back during movement. Check Jetpack.cs attachment against the animated suit and inspect helmet coverage outdoors.

## Staging, environment and interface

- **00:32–00:38** — Unlock notices compete with Voss's briefing. **00:48** — The bike briefly appears empty during mounting. Check rider visibility during the camera change.
- **00:55–01:11, 01:30–01:37** — Dark blank surfaces and apparently suspended structures along the Mars route and launch slopes. Inspect terrain contact and distance-dependent mesh changes.
- **01:56–02:01** — The landing pad looks deserted. Dust appears as scattered pale spots beneath the jets. Ground operations and the scale of the port are hard to read.
- **02:04–02:17** — Pillars and a foreground wall obscure parts of the opening fight. The cyan bar and weapon slots remain over letterboxed shots here, at **02:57–03:29** and **05:05–05:28**. Check gameplay HUD ownership during cinematic transitions.
- **02:56–03:29** — The market reads as an empty industrial hall. The group stands in the open, guards hold position and long pauses interrupt the exchange. Check cover use, enemy reactions and the staging of the rescue.
- **03:57–04:15** — Abrupt changes between workshop, training and intel rooms make the route difficult to follow. The rooms look alike and the holographic targets read as solid drones.
- **04:36–04:46** — Close soldiers, thick beams and lingering bright marks crowd the sightline. Check tracer lifetime and whether enemies reposition when the player closes distance.
- **05:05–05:12, 05:26–05:28** — The breach lingers on a closed door. The walker falls partly out of frame and the clearance line follows almost immediately.
- **05:35–05:52, 06:27–06:42** — The exterior transition is abrupt. The route has broad bare terrain, repetitive buildings and little visible city activity. At 06:36 the dark structure and bright vents dominate the view.
- **06:18–06:23** — Kepler's entrance has bright trim against a very dark, sparsely furnished interior. The player turns back outside shortly after encountering enemies. The recording ends before the archive objective resolves.
