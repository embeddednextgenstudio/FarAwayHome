# Mission 1 · Glass Meridian rescue entrance

**Status** Open · Cinematic continuity · 30 December 2026

[Playtest recording](<C:/Users/peywa/AppData/Local/Packages/Microsoft.ScreenSketch_8wekyb3d8bbwe/TempState/Recordings/20261230-1056-04.4954261.mp4>) · 43 seconds

## What the player sees

| Recording time | Observation |
| --- | --- |
| 00:15.5 | The camera cuts from the Kiln Service Tunnel to the marching guards. Maxime’s red top and hands fill the lower-right foreground. |
| 00:16.0 | Maximus is already standing beside the squad. Both heroes appear to be watching the roundup. |
| 00:20–00:31 | The guards hold two women against the wall. The women plead for help. |
| 00:32–00:34 | Maximus and Maxime run into the fight and fire in slow motion. This should be their first appearance in the cutscene. |
| 00:38–00:40 | The women leave the wall and the camera returns to the player. |

## Staging change

Keep the opening on the guards and the two women. Let the squad leader give the order. Cut to Maximus and Maxime rushing in from the street just as the guards raise their weapons. The first shot interrupts the execution. Keep the title intro’s running poses, pistol grip, recoil and bullet trails. Show both women getting clear before returning to gameplay.

In [MarsInvasion.SquadArrival.cs](<../Far Away Home/Assets/FPS/Scripts/Gameplay/MarsInvasion.SquadArrival.cs>), `TryBeginSquadArrival` calls `StageRescue` before the opening shot. That method places both hero models on the street while `rescueStarted` is still negative. The first camera move passes their starting positions.

Separate the residents’ staging from the heroes’ entrance. Keep both cinematic heroes outside the camera’s view until `TickRescue` starts. Keep the gameplay Maxime hidden during the sequence and restore her on completion, skip or interruption. Frame the first rescue shot so both heroes visibly enter from offscreen.

## Acceptance checks

- Replay the Street Battle chapter from the tunnel. Check the entire opening camera move, especially the lower-right corner. Neither hero should appear during the march or pleas.
- Confirm the pair arrives before any civilian is hit. Both women escape and all four guards go down.
- Skip during the march and again during the shootout using Enter or Xbox A. Both women survive, the player regains control and only one Maxime remains visible.
- Extend the existing **Tools → Far Away Home → QA → Mission 1 Meridian Rescue** check to capture the opening march as well as the shootout.

