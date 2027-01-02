# FarAwayHome: Mission 1 findings

**Repo:** https://github.com/embeddednextgenstudio/FarAwayHome.git
**Source:** `mission_1_playtrhough_and_crash.mp4` (82.7 s, 980×572)

## Instructions for Codex

- Findings come from video frames only. The code was not inspected, so locate the responsible scripts and assets yourself.
- "Likely cause" and "Check" notes are hypotheses. Confirm them before changing anything.
- Work in order P0, P1, P2, P3. Reproduce each item in mission 1 before and after the fix.
- Audio was not reviewed.

## P0: Crash

### F01. Crash at the end of the session (cause unknown)
- **Time:** after 1:22
- **Seen:** The recording stops mid-combat. No error dialog, freeze or stack trace is visible. Last visible state: health 335/500, 11 ground troops, 90/90 residents, firing the Lattice Carbine at infantry near the hover vehicle.
- **Needed:** `Editor.log` (or `Player.log` for a build) from this run, plus any crash dump.
- **Do:** Read the log and find the first exception or native crash. Do not guess a fix from the video.

![F01 at 1:22](screenshots/F01_082.0s.jpg)

## P1: Gameplay and state

### F02. Resident total keeps rising
- **Time:** 0:39 to 1:21
- **Seen:** "Residents alive" goes 66/66, 73/73, 78/78, 83/83, 90/90.
- **Check:** Whether residents register late or repeatedly as they spawn. Also check for duplicate or unbounded spawning, which could be related to F01 (unconfirmed).
- **Expected:** A total fixed at mission start, or a deliberate, capped increase.

![F02 at 0:39](screenshots/F02_039.0s.jpg)

![F02 at 1:21](screenshots/F02_081.0s.jpg)

### F03. Player camera goes inside a parked car
- **Time:** 1:14 to 1:18
- **Seen:** The view passes through the white sports car and shows its interior. Health drops from 404 to 374 in this stretch.
- **Check:** Car colliders, player capsule and camera near clip plane.

![F03 at 1:16](screenshots/F03_076.5s.jpg)

### F04. Troops stacked on the hover vehicle
- **Time:** 1:12, 1:21 to 1:22
- **Seen:** Several soldiers are bunched and overlapping on one hover vehicle.
- **Expected:** One soldier per seat, no interpenetration.

![F04 at 1:21](screenshots/F04_081.6s.jpg)

### F05. Health falls while the shield timer is running
- **Time:** 1:10 to 1:21
- **Seen:** Health drops from 482 to 335 while the HUD shows an active shield countdown.
- **Check:** Whether the shield should absorb all, some or none of each damage type, including fire.

![F05 at 1:12](screenshots/F05_072.0s.jpg)

![F05 at 1:21](screenshots/F05_081.6s.jpg)

## P2: Cutscenes and UI

### F06. Mirrored placeholder-like text on the road
- **Time:** 0:42, 0:47 to 0:58
- **Seen:** Reversed cyan lettering, apparently "TITLE", lies in the scene.
- **Expected:** Remove it if it is a placeholder, otherwise fix its orientation.

![F06 at 0:48](screenshots/F06_048.0s.jpg)

### F07. Shield or explosion effect covers the view and cutscene
- **Time:** 0:43 to 0:44
- **Seen:** Near-white full-screen flash, then a wireframe dome with large solid green triangles that cross the cutscene camera.
- **Expected:** Softer flash, finished particle material, effect hidden from the cutscene camera.

![F07 at 0:43](screenshots/F07_043.1s.jpg)

![F07 at 0:43](screenshots/F07_043.1s.jpg)

### F08. Soldiers share one stiff pose
- **Time:** 0:44 to 0:59
- **Seen:** The squad holds near-identical half-crouch aiming poses with little movement.
- **Expected:** Varied idle and aim animations, offset timing, grounded feet.

![F08 at 0:45](screenshots/F08_045.5s.jpg)

### F09. Hostage shot is static for too long
- **Time:** 0:47 to 0:59
- **Seen:** Almost the same framing for about 12 s. A soldier's back fills much of the shot and civilians stand idle while pleading.
- **Expected:** Reframe or cut, and add civilian fear reactions.

![F09 at 0:53](screenshots/F09_053.0s.jpg)

### F10. Gameplay HUD stays on during cinematics
- **Time:** 0:06 to 0:31, 0:44 to 1:08
- **Seen:** Health and shield bars remain on screen. The weapon panel also shows in part of the second cutscene.
- **Expected:** Hide the gameplay HUD during cinematics.

![F10 at 0:46](screenshots/F10_046.0s.jpg)

### F11. Empty notification bars
- **Time:** 0:39 to 0:40
- **Seen:** Pickup notifications leave grey bars with no text while fading.
- **Expected:** Text and background fade together.

![F11 at 0:39](screenshots/F11_039.8s.jpg)

### F12. Crowded HUD when control starts
- **Time:** 0:32 to 0:35
- **Seen:** Objective, mission banner, pickups, vehicle prompts, weapon hint and subtitles appear at once. The same objective is shown at both top and bottom.
- **Expected:** Stagger messages and show the objective once.

![F12 at 0:33](screenshots/F12_033.5s.jpg)

### F13. Rocket hint with no visible jet
- **Time:** 0:33
- **Seen:** "Skybreaker: aim at an Earth jet" appears with no jet in view. "Jets down" stays 0 for the whole recording.
- **Check:** Whether the hint and jets are triggered at the right time.

![F13 at 0:33](screenshots/F13_033.0s.jpg)

### F18. Rocket camera panel is black
- **Time:** 0:37 to 0:38
- **Seen:** A "STINGER · LIVE" panel appears on the right with no picture in it.
- **Check:** The rocket camera and its render texture.
- **Expected:** A live view from the rocket, or no panel.

![F18 at 0:37](screenshots/F18_037.3s.jpg)

## P3: Visuals and performance

### F14. Ship renders as flat cyan
- **Time:** 0:06
- **Seen:** The large ship is a solid cyan silhouette.
- **Likely cause:** Unity Editor's placeholder while a shader compiles. Check in a player build before changing materials.

![F14 at 0:06](screenshots/F14_006.2s.jpg)

### F15. Shader compile during play
- **Time:** 0:38
- **Seen:** "Compiling shader" popup for `Universal Render Pipeline/Lit`, pass `ForwardLit`, with the picture nearly still for about 1 s.
- **Check:** Retest in a build. If it still stutters, prewarm shader variants.

![F15 at 0:38](screenshots/F15_038.2s.jpg)

### F16. Flat fire and hit effects
- **Time:** 1:03 to 1:05, 1:10 to 1:18
- **Seen:** Fire reads as large solid orange shapes, and hit effects as flat red strips.
- **Expected:** Soft, animated particles with transparency.

![F16 at 1:04](screenshots/F16_064.8s.jpg)

![F16 at 1:10](screenshots/F16_070.5s.jpg)

### F17. Placeholder-looking props and plain materials
- **Time:** throughout street combat
- **Seen:** Barriers are plain grey blocks, and the white car and road look flat compared with the soldier models.
- **Expected:** Detailed cover props and better car and road materials, toward the realistic city-driving target.

![F17 at 1:09](screenshots/F17_069.5s.jpg)

## Questions for the developer (do not change without an answer)

1. Is the Christmas tree in the middle of the road intentional?
2. Should the soldiers who fall in the 1:03 to 1:05 cutscene reduce the troop count? It still reads 14 at 1:09.
3. Did the crash happen in the Unity Editor or in a build?
