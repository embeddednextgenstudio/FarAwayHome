# Unified input and invasion test results

## Verified

| Check | Result |
| --- | --- |
| Development branch | Confirmed `feature/unified-gameplay-controls` is active at the original commit. |
| C# compilation | Compiled `fps.Gameplay`, `fps.UI` and `Assembly-CSharp` with the installed Unity compiler and the project's assembly references. All three exited successfully. The ship manager emitted a warning about a deprecated object search. |
| Imported Input System asset | Unity loaded all three action maps. All eight checked keyboard/Xbox pairs matched for interact, fire, reload, pause, destination confirmation, gadget, companion, and player menu. |
| Bridge geometry | Temporary editor fixture produced all four destination projections. All four sightlines from the boarding spot were clear. The approach had floor support and character capsule clearance. |
| Orbital station | The same fixture found floor support at ten of ten sampled dock, walkway and concourse positions. The galaxy material resolved and the catalog contained all four landing sites. |
| Visor dependencies | The active Mars scene exposed the weather controller, two directional lights and the anime sky shader. The player avatar is `Player UMA Field Rider`, which generates its representation at runtime. |
| Scene handling | The editor had unsaved changes before the fixtures. Temporary objects were removed. The session's Play Mode state was left in place and the scene was never saved. |

## Play Mode coverage still needed

- Walk, look, jump, aim, fire, reload, switch between keyboard and Xbox, and confirm that menus capture the correct device input.
- Test doors, nearby world objects, NPC dialogue, mission objectives, wildlife scanning, and social and family interactions.
- Test opening and closing both wheels, gadget selection, companion command completion, contextual menus, isolation of unrelated input, and controller navigation.
- Drive and dismount the Phoenix GT, XR-7, and legacy vehicles. Test shared seats, driver switches, manual flights, hologram arrival at all four destinations, and landing abort/retry.
- Verify save and load on a landable planet and the station, player death/recovery, local binding persistence, and capture/restore of input through pause and inventory.
- Play the opening and skip it early. Check the blackout, Maxime’s visor cue, first-person handoff, enemy projection, impact face reflection, and normal lighting after orbit launch or a cleared patrol.

No standalone build or Xbox hardware run was executed in this pass.

